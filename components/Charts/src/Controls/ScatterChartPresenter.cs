// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Numerics;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI.ViewManagement;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace JPSoftworks.DesktopToolkit.Charts;

internal sealed partial class ScatterChartPresenter
{
    private readonly ScatterChart _owner;
    private readonly Canvas _plot;
    private readonly ChartMark _markLabels;
    private readonly CartesianPlotPresenter _cartesian;
    private readonly ChartInspectorPresenter _inspector;
    private readonly AccessibilitySettings _accessibility = new();
    private readonly UISettings _settings = new();
    private readonly List<PlottedPoint> _points = [];
    private ScatterChartSeries? _uniformSeries;
    private Action? _projectPoints;
    private Action? _panProjection;
    private readonly List<ChartDrawingLayer> _layers = [];
    private readonly Ellipse _selectionOuter = new() { IsHitTestVisible = false, StrokeThickness = 4 };
    private readonly Ellipse _selectionInner = new() { IsHitTestVisible = false, StrokeThickness = 1.5 };
    private Path? _pointSelection;
    private double _radius;
    private double _markerReach;
    private DispatcherQueueTimer? _settle;
    private ScatterChartData? _extentData;
    private bool _autoNavigating;

    public ScatterChartPresenter(ScatterChart owner, Canvas plot, Panel? legend, Popup? popup, TextBlock? details)
    {
        this._owner = owner;
        this._plot = plot;
        this._markLabels = new ChartMark(plot, owner);
        this._cartesian = new CartesianPlotPresenter(owner, plot, legend, ChartLegendSwatch.Dot);
        this.AttachDrag();
        this._inspector = new ChartInspectorPresenter(
            owner, plot, popup, () => this.InspectionPoints.Count, this.HitTest, this.ReadPoint, this.Highlight, details,
            readContext: this.ReadContext,
            series: new(
                owner, () => owner.EffectiveData?.Series.Count ?? 0, this._cartesian.HighlightSeries,
                (hit, _) => this.InspectionPoints[hit].SeriesIndex,
                (hit, _) => ChartDataPoint.At(owner, this.InspectionPoints[hit].SeriesIndex, this.InspectionPoints[hit].SourceIndex)),
            linkedIndex: this.LinkedIndex);
        plot.SizeChanged += this.OnSizeChanged;
    }

    public void Detach()
    {
        this._plot.SizeChanged -= this.OnSizeChanged;
        this._settle?.Stop();
        this.DetachDrag();
        this._inspector.Detach();
        ChartDrawingFrame.Clear(this._plot, this._layers);
    }

    internal void RefreshPointSelection()
    {
        ChartSelection.UpdateMarkers(
            this._owner, this._plot, ref this._pointSelection, this._accessibility.HighContrast, this.SelectedMarkers);
        if (this._pointSelection is { } outline && this._layout is { } layout)
        {
            outline.Clip = new RectangleGeometry { Rect = layout.Bounds };
        }
    }

    private IEnumerable<(Point Center, double Radius, ChartMarkerShape? Shape)> SelectedMarkers(ChartSelectionModel model)
    {
        foreach (var point in this.InspectionPoints)
        {
            if (model.Contains(point.SeriesIndex, point.SourceIndex))
            {
                yield return (point.Center, point.Radius + 2, point.Shape);
            }
        }
    }

    public void ClearInspection()
    {
        this._inspector.Clear();
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        this.Render();
    }

    public void Render()
    {
        this.Render(keepDrag: false);
    }

    private void RestartSettle()
    {
        this._settle ??= ChartTimer.Create(this._owner.DispatcherQueue, this, static (owner, _, _) =>
        {
            if (owner._plot.IsLoaded)
            {
                owner.Render(keepDrag: true, settling: true);
            }
        });
        this._settle.Stop();
        this._settle.Interval = TimeSpan.FromMilliseconds(150);
        this._settle.IsRepeating = false;
        this._settle.Start();
    }

    private ScatterCacheMode GetCacheMode(ScatterChartData data, bool navigate)
    {
        // Auto starts caching only when the user navigates an existing snapshot.
        var preference = ChartRendering.GetPreference(this._owner);
        this._autoNavigating = preference == ChartRenderingPreference.Auto
                               && this._owner.VisibleViewport is not null && ReferenceEquals(data, this._extentData)
                               && (navigate || this._autoNavigating);
        // An explicit viewport can include points outside the pan cache's axis bounds.
        if (preference == ChartRenderingPreference.PreferMemory || !this.IsInsideExtent())
        {
            return ScatterCacheMode.Direct;
        }

        if (preference == ChartRenderingPreference.PreferPerformance)
        {
            return ScatterCacheMode.Performance;
        }

        if (this._autoNavigating && this._plot.IsLoaded)
        {
            var memory = GC.GetGCMemoryInfo();
            return ScatterChartDrawing.AutoCacheMode(memory.MemoryLoadBytes, memory.HighMemoryLoadThresholdBytes);
        }

        return ScatterCacheMode.Direct;
    }

    private bool IsInsideExtent()
    {
        return this._owner.VisibleViewport is { } view && this.Extent is { } extent
               && view.MinimumX >= extent.X.Minimum && view.MaximumX <= extent.X.Maximum
               && view.MinimumY >= extent.Y.Minimum && view.MaximumY <= extent.Y.Maximum;
    }

    private bool TryPan()
    {
        if (this._panProjection is null || this._owner.VisibleViewport is not { } viewport
            || this._layout is not { } previous || this._layers is not [ScatterChartDrawing layer]
            || this._pointSelection is not null || this._inspector.FocusedIndex >= 0
            || this._owner.EffectiveData is not { } data || !ReferenceEquals(data, this._extentData)
            || this._accessibility.HighContrast)
        {
            return false;
        }

        var x = ChartScale.ForViewport(viewport.MinimumX, viewport.MaximumX, 6);
        var y = ChartScale.ForViewport(viewport.MinimumY, viewport.MaximumY, 5);
        var next = new CartesianPlotLayout(previous.Bounds, x, y);
        if (!ScatterChartDrawing.SameZoom(previous, x, y)
            || !layer.TryPan(this._plot, next, this.GetCacheMode(data, navigate: true), this.RestartSettle))
        {
            return false;
        }

        if (this.DrawAxes(x, y, this._owner.EffectiveXAxis, this._owner.EffectiveYAxis, false, previous.Bounds, reuse: true) is null)
        {
            return false;
        }

        this._layout = next;
        this._points.Clear();
        this._projectPoints = this._panProjection;
        this._inspector.Refresh(deferHover: data.Series[0].Points.Count >= ScatterChartDrawing.MinimumAutoPoints);
        return true;
    }

    private CartesianPlotLayout? DrawAxes(ChartScale xScale, ChartScale yScale, ChartAxisOptions? xOptions,
        ChartAxisOptions? yOptions, bool highContrast, Rect? bounds, bool reuse = false, bool retain = false,
        bool settling = false)
    {
        return this._cartesian.DrawAxes(
            xScale, yScale,
            x => xOptions?.TickFormatter?.Invoke(x)
                 ?? ChartInspectorPresenter.FormatValue(x, xOptions?.TickLabelFormat ?? this._owner.XValueFormat),
            y => ChartInspectorPresenter.FormatValue(y, yOptions?.TickLabelFormat ?? this._owner.YValueFormat),
            this._owner.GridLineVisibility != ChartGridLineVisibility.Collapsed, xOptions, yOptions, highContrast,
            bounds, reuse, retain, yExtent: this.Extent?.Y,
            deferYLabelResize: !settling && yOptions?.TickFormatter is not null ? this.RestartSettle : null);
    }

    internal void Render(bool keepDrag, bool navigate = false, bool settling = false)
    {
        this._settle?.Stop();
        if (!keepDrag)
        {
            this.CancelDrag();
        }

        if (navigate && this.TryPan())
        {
            return;
        }

        this._panProjection = null;
        var restoreRectangle = keepDrag && this._rectangle.Parent is not null;
        this._projectPoints = null;
        var previousLayout = this._layout;
        var previousExtent = this.Extent;
        this._layout = null;
        this.Extent = null;
        this._markLabels.Reset();
        using var frame = new ChartDrawingFrame(this._plot, this._layers);
        this._pointSelection = null;
        this._cartesian.ClearSeriesVisuals();
        var focus = this._inspector.FocusedIndex;
        var previous = (uint)focus < (uint)this._points.Count ? this._points[focus] : (PlottedPoint?)null;
        this._points.Clear();
        var data = this._owner.EffectiveData;
        if (!ReferenceEquals(data, this._extentData))
        {
            this._uniformSeries = null;
        }

        if (data is null || data.Series.Count == 0)
        {
            this._extentData = null;
            this._cartesian.RebuildLegend(null, [], this._owner.ShowLegend);
            this.ClearInspection();
            return;
        }

        var highContrast = this._accessibility.HighContrast;
        var palette = ChartPalette.GetEffectiveColors(this._owner);
        var theme = this._owner.ActualTheme;
        var brushes = new Brush[data.Series.Count];
        var styles = data.Series.Select(item => ChartAppearance.MarkerStyle(this._owner, item.Appearance, item.Marker)).ToArray();
        var names = new string[data.Series.Count];
        for (var index = 0; index < data.Series.Count; index++)
        {
            var series = data.Series[index];
            names[index] = series.Name;
            styles[index] = styles[index].WithSeriesStroke(series.StrokeBrush);
            if (series.FillBrush is not null)
            {
                styles[index] = styles[index] with { Fill = null, FillColor = null };
            }

            brushes[index] = highContrast
                ?
                new SolidColorBrush(this._settings.UIElementColor(index % 2 == 0 ? UIElementType.WindowText : UIElementType.Highlight))
                : series.FillBrush is { } native
                    ? native
                    : styles[index].Marker is not null && styles[index].Fill is { } fill
                        ? fill.CreateBrush(styles[index].Palette ?? palette, theme)
                        : series.MarkerColor is { } color
                            ? new SolidColorBrush(color)
                            : styles[index].CreateBrush(palette, ChartPalette.Slot(this._owner, series.Key, index), theme);
        }

        this._cartesian.RebuildLegend(
            names, brushes, this._owner.ShowLegend,
            ChartLegend.GetValueMode(this._owner) == ChartLegendValueMode.Value ? ReadLegendValue : null, markerStyles: styles,
            highContrast: highContrast, markerStroke: index => data.Series[index].StrokeBrush);
        var width = this._plot.ActualWidth;
        var height = this._plot.ActualHeight;
        var moving = navigate && ReferenceEquals(data, this._extentData);
        var selector = highContrast ? null : ChartPalette.GetAppearanceSelector(this._owner);
        ChartAppearance?[][]? rules = null;
        this.Extent = (moving || settling) && previousExtent.HasValue
            ? previousExtent
            : this._owner.GetScales(data, width, height, out this._markerReach, out rules, width >= 20 && height >= 20 ? selector : null);
        var mode = this.GetCacheMode(data, navigate);
        this._extentData = data;
        if (this.Extent is not { } scales || width < 20 || height < 20)
        {
            this.ClearInspection();
            return;
        }

        this._plot.Clip = new RectangleGeometry { Rect = new Rect(0, 0, width, height) };
        var xOptions = this._owner.EffectiveXAxis;
        var yOptions = this._owner.EffectiveYAxis;
        var (xScale, yScale) = scales;
        if (this._owner.VisibleViewport is { } viewport)
        {
            xScale = ChartScale.ForViewport(viewport.MinimumX, viewport.MaximumX, 6);
            yScale = ChartScale.ForViewport(viewport.MinimumY, viewport.MaximumY, 5);
        }

        // Changing tick widths during a pan would scale the markers and move their hit targets.
        var translate = moving && previousLayout is { } prior && ScatterChartDrawing.SameZoom(prior, xScale, yScale);
        var pan = translate && this._layers.Count > 0 && data.Series.Any(s => ScatterChartDrawing.CanNavigate(mode, s.Points.Count));

        // Keep the settled axes ready for the first pan when the overlay can also be reused.
        var retain = !highContrast && data.Series.Count == 1 && this._owner.EffectiveMilestones is null
                     && ScatterChartDrawing.CanNavigate(mode, data.Series[0].Points.Count)
                     && xOptions is null or { ReferenceBands.Count: 0, ReferenceLines.Count: 0, TickFormatter: null }
                     && yOptions is null or { ReferenceBands.Count: 0, ReferenceLines.Count: 0, TickFormatter: null };
        if (this.DrawAxes(xScale, yScale, xOptions, yOptions, highContrast, translate || settling ? previousLayout?.Bounds : null,
                retain: retain, settling: settling) is not { } layout)
        {
            this.ClearInspection();
            return;
        }

        this._layout = layout;
        ChartReferenceBand.Draw(this._plot, this._owner, layout.Bounds, xScale, xOptions, true, highContrast, yScale);
        ChartReferenceBand.Draw(this._plot, this._owner, layout.Bounds, yScale, yOptions, false, highContrast, xScale);
        var size = this._owner.MarkerSize;
        this._radius = double.IsFinite(size) ? Math.Clamp(size, 1, 48) / 2 : 4;
        var candidates = new ScatterMarkerRange(layout, this._markerReach);
        for (var index = 0; index < data.Series.Count; index++)
        {
            var series = data.Series[index];
            if (series.Points.Count == 0 || !ChartSeriesVisibility.IsVisible(this._owner, index))
            {
                continue;
            }

            var style = styles[index];
            var groups = new List<(ChartAppearance Style, GeometryGroup Geometry, Brush Brush, Brush? Override)>();
            var selection = ChartSelection.Outline(this._owner, index, highContrast);
            if (!highContrast && selector is null && selection is null && frame.Count < 8
                && this.TryDrawMarkers(series, index, style, brushes[index], layout, frame, mode, moving, pan, retain))
            {
                continue;
            }

            var rings = selection is null ? null : new GeometryGroup { FillRule = FillRule.Nonzero };
            var outline = ChartPalette.GetOutlineThickness(this._owner);
            for (var sourceIndex = 0; sourceIndex < series.Points.Count; sourceIndex++)
            {
                var point = series.Points[sourceIndex];
                if (!candidates.Contains(point) || series.IsMissing(sourceIndex))
                {
                    continue;
                }

                var center = new Point(layout.MapX(point.X), layout.MapY(point.Y));
                var inside = xScale.Contains(point.X) && yScale.Contains(point.Y);
                var rule = rules is null
                    ? selector?.Invoke(new ChartContextValue(series.Name, point.Y, point, index, X: point.X))
                    : rules[index][sourceIndex];
                var local = ChartAppearance.Resolve(ChartAppearance.ForMarkers(rule), ChartAppearance.ForMarkers(point.Appearance));
                var appearance = ChartAppearance.Resolve(style, local);
                var radius = appearance.MarkerSize / 2 ?? this._radius;
                if (!inside)
                {
                    var reach = radius + (appearance.OutlineWidth ?? outline) / 2;
                    if (center.X < layout.Bounds.Left - reach || center.X > layout.Bounds.Right + reach
                        || center.Y < layout.Bounds.Top - reach || center.Y > layout.Bounds.Bottom + reach)
                    {
                        continue;
                    }
                }

                var pointFill = highContrast ? null : series.PointFills?[sourceIndex];
                if (groups.Count == 0 || groups[^1].Style != appearance || groups[^1].Override != pointFill)
                {
                    var fill = highContrast
                        ? brushes[index]
                        : pointFill
                          ?? (local is { Fill: not null } or { Palette: not null } or { FillColor: not null } or { PaletteIndex: not null }
                              ? ChartPalette.ApplyCycleMode(this._owner, appearance).CreateBrush(
                                  palette, ChartPalette.Slot(this._owner, series.Key, index), theme)
                              : brushes[index]);
                    groups.Add((appearance, new GeometryGroup { FillRule = FillRule.Nonzero }, fill, pointFill));
                }

                var group = groups[^1];
                if (appearance.Marker?.IsVisible != false)
                {
                    group.Geometry.Children.Add(ChartMark.Geometry(center, radius, appearance.MarkerShape));
                }

                rings?.Children.Add(ChartMark.Geometry(center, radius + (appearance.OutlineWidth ?? 1) / 2 + 1.5, appearance.MarkerShape));
                if (!inside)
                {
                    continue;
                }

                this._points.Add(
                    new PlottedPoint(
                        center, point, series.Name, index, this._points.Count, sourceIndex, group.Brush, radius, appearance.MarkerShape));
                var labels = this._owner.DataLabel;
                if (labels is { Visible: true } || appearance.LabelPosition is > ChartLabelPosition.None)
                {
                    var caption = labels is null
                        ? this.FormatY(point.Y)
                        : labels.Format(
                            point.Label ?? this.FormatX(point.X), point.Y, this._owner.YValueFormat,
                            labels.Formatter is null ? null : ChartDataPoint.At(this._owner, index, sourceIndex));
                    this._markLabels.Label(
                        labels, new Rect(center.X - radius, center.Y - radius, radius * 2, radius * 2), layout.Bounds, caption,
                        appearance.LabelPosition, ChartLabelPosition.Above);
                }
            }

            foreach (var group in groups)
            {
                if (group.Geometry.Children.Count == 0)
                {
                    continue;
                }

                var appearance = group.Style;
                var path = new Path
                {
                    Data = group.Geometry,
                    Clip = new RectangleGeometry { Rect = layout.Bounds },
                    Fill = group.Brush,
                    Stretch = Stretch.None,
                    IsHitTestVisible = false,
                    HighContrastAdjustment = highContrast ? ElementHighContrastAdjustment.None : ElementHighContrastAdjustment.Application,
                };
                if (!highContrast && appearance.PaintPath(this._owner, path, group.Brush, series.StrokeBrush) is { } interior)
                {
                    interior.Clip = new RectangleGeometry { Rect = layout.Bounds };
                    this._plot.Children.Add(interior);
                    this._cartesian.TrackSeriesVisual(interior, index);
                }

                this._plot.Children.Add(path);
                this._cartesian.TrackSeriesVisual(path, index);
            }

            if (rings is not null)
            {
                var halo = new Path { Data = rings, Stretch = Stretch.None, IsHitTestVisible = false };
                halo.Clip = new RectangleGeometry { Rect = layout.Bounds };
                ChartSelection.ApplyStroke(this._owner, halo, selection!, 1.5, highContrast);
                this._plot.Children.Add(halo);
            }
        }

        this._cartesian.DrawReferenceLines(layout, xOptions, yOptions, highContrast);
        ChartMilestoneRenderer.Draw(this._plot, this._owner, layout, this._owner.EffectiveMilestones, highContrast);

        this.SortPoints();

        this.RefreshPointSelection();

        this._selectionOuter.Stroke
            = highContrast ? new SolidColorBrush(this._settings.UIElementColor(UIElementType.Window)) : this._owner.Background;
        this._selectionInner.Stroke = highContrast
            ? new SolidColorBrush(this._settings.UIElementColor(UIElementType.WindowText))
            : this._owner.Foreground;
        this.Highlight(-1);
        this._plot.Children.Add(this._selectionOuter);
        this._plot.Children.Add(this._selectionInner);
        if (restoreRectangle)
        {
            this._plot.Children.Add(this._rectangle);
        }

        this._inspector.Refresh(
            previous is { } item
                ? this._points.FindIndex(point => point.SeriesIndex == item.SeriesIndex && point.SourceIndex == item.SourceIndex)
                : -1,
            deferHover: pan && this._projectPoints is not null && data.Series[0].Points.Count >= ScatterChartDrawing.MinimumAutoPoints);

        string? ReadLegendValue(int index)
        {
            var series = data.Series[index];
            var last = series.Points.Count - 1;
            while (last >= 0 && series.IsMissing(last))
            {
                last--;
            }

            if (last < 0)
            {
                return null;
            }

            var point = series.Points[last];
            var text = WinUIResourceStrings.FormatDefault(
                "ScatterPointFormat", ChartInspectorPresenter.FormatValue(point.X, this._owner.XValueFormat),
                ChartInspectorPresenter.FormatValue(point.Y, this._owner.YValueFormat));
            return this._owner.LegendValueFormatter?.Invoke(ChartDataPoint.At(this._owner, index, last)!, text) ?? text;
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
    private bool TryDrawMarkers(
        ScatterChartSeries series, int index, ChartAppearance style, Brush brush, CartesianPlotLayout layout, ChartDrawingFrame frame,
        ScatterCacheMode mode, bool moving, bool pan, bool retain)
    {
        if (series.Points.Count < 256 || !ChartDrawingLayer.Fits(this._plot)
            || series.FillBrush is not null || series.StrokeBrush is not null || series.PointFills is not null
            || this._owner.DataLabel is { Visible: true } || style.LabelPosition is > ChartLabelPosition.None
            || style.Marker is { IsVisible: false } || style.MarkerShape is not (null or ChartMarkerShape.Circle or ChartMarkerShape.Square)
            || style.Paint(this._owner, brush) is not { Fill: SolidColorBrush { Opacity: 1 } solid, Stroke: null }
            || solid.Color.A != 255 || (!ReferenceEquals(series, this._uniformSeries)
                && series.Points.Any(static point => point.Appearance is not null)))
        {
            return false;
        }

        var radius = style.MarkerSize / 2 ?? this._radius;
        var layer = frame.Acquire<ScatterChartDrawing>();
        this._uniformSeries = series;
        var cachedPan = layer.UpdateMarkers(this._plot, series, solid.Color, style.MarkerShape == ChartMarkerShape.Square,
            (float)radius, layout, this.Extent!.Value, mode, moving, pan, this.RestartSettle,
            interactive: !moving && mode == ScatterCacheMode.Direct && this._owner.DragMode == ScatterChartDragMode.Zoom
                         && this._extentData!.Series.Count == 1 && this.IsInsideExtent()
                         && !ScatterChartDrawing.SameZoom(layout, this.Extent.Value.X, this.Extent.Value.Y)
                         && ChartRendering.GetPreference(this._owner) == ChartRenderingPreference.Auto);
        var defer = this._inspector.FocusedIndex < 0 && this._extentData!.Series.Count == 1;
        if (retain && defer)
        {
            this._panProjection = ProjectAndSort;
        }

        // Drawing dense markers only needs centers. Build sorted hit targets on demand.
        if (defer && (cachedPan || series.Points.Count >= ScatterChartDrawing.MinimumAutoPoints))
        {
            if (!cachedPan)
            {
                layer.ProjectCenters();
            }

            this._projectPoints = this._panProjection ?? ProjectAndSort;
        }
        else
        {
            Project(includeCenters: true);
        }

        this._cartesian.TrackSeriesVisual(layer.Host, index);
        return true;

        void ProjectAndSort()
        {
            Project(includeCenters: false);
            this.SortPoints();
        }

        void Project(bool includeCenters)
        {
            var current = this._layout!.Value;
            var centers = includeCenters ? layer.Centers : null;
            centers?.Clear();
            var visible = new ScatterMarkerRange(current, includeCenters ? (float)radius : 0);
            var points = series.PointSpan;
            for (var i = 0; i < points.Length; i++)
            {
                ref readonly var point = ref points[i];
                if (!visible.Contains(point) || series.IsMissing(i))
                {
                    continue;
                }

                var center = new Point(current.MapX(point.X), current.MapY(point.Y));
                centers?.Add(new Vector2((float)center.X, (float)center.Y));
                if (includeCenters && (!current.X.Contains(point.X) || !current.Y.Contains(point.Y)))
                {
                    continue;
                }

                this._points.Add(new PlottedPoint(center, point, series.Name, index, this._points.Count, i, brush, radius, style.MarkerShape));
            }
        }
    }

    private List<PlottedPoint> InspectionPoints
    {
        get
        {
            var project = this._projectPoints;
            this._projectPoints = null;
            project?.Invoke();
            return this._points;
        }
    }

    private void SortPoints()
    {
        this._points.Sort(static (left, right) =>
        {
            var x = left.Source.X.CompareTo(right.Source.X);
            if (x != 0)
            {
                return x;
            }

            var y = left.Source.Y.CompareTo(right.Source.Y);
            return y != 0 ? y : left.DrawOrder.CompareTo(right.DrawOrder);
        });
    }

    private int LinkedIndex(ChartDataPoint point)
    {
        var x = point.Context.X;
        var points = this.InspectionPoints;
        var low = 0;
        var high = points.Count;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (points[middle].Source.X < x)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        for (var i = low; i < points.Count && points[i].Source.X == x; i++)
        {
            if (points[i].SeriesIndex == point.SeriesIndex && points[i].SourceIndex == point.Index)
            {
                return i;
            }
        }

        return -1;
    }

    private int HitTest(Point pointer)
    {
        if (this._layout is not { } layout || !layout.Bounds.Contains(pointer)
            || (this._pointer is not null && this._rectangle.Parent is not null))
        {
            return -1;
        }

        const double reach = 29;
        var points = this.InspectionPoints;
        var low = 0;
        var high = points.Count;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (points[middle].Center.X < pointer.X - reach)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        var selected = -1;
        var nearest = double.PositiveInfinity;
        for (var index = low; index < points.Count && points[index].Center.X <= pointer.X + reach; index++)
        {
            var point = points[index];
            var dx = pointer.X - point.Center.X;
            var dy = pointer.Y - point.Center.Y;
            var distance = dx * dx + dy * dy;
            if (ChartMark.HitRadius(point.Radius, point.Shape, dx, dy) > 5)
            {
                continue;
            }

            if (distance < nearest || (distance == nearest && (selected < 0 || point.DrawOrder > points[selected].DrawOrder)))
            {
                selected = index;
                nearest = distance;
            }
        }

        return selected;
    }

    private ChartInspectionItem? ReadPoint(int index)
    {
        var point = this.InspectionPoints[index];
        var title = string.IsNullOrWhiteSpace(point.Source.Label)
            ? point.Series
            : WinUIResourceStrings.FormatDefault("ScatterPointTitleFormat", point.Series, point.Source.Label);
        return new ChartInspectionItem(
            point.Center, (ChartInspectionRow[])
            [
                new(title, point.Brush), new(WinUIResourceStrings.FormatDefault("ScatterXReadout", this.FormatX(point.Source.X))),
                new(WinUIResourceStrings.FormatDefault("ScatterYReadout", this.FormatY(point.Source.Y)))
            ]);
    }

    private ChartDataPoint[] ReadContext(int index)
    {
        var point = this.InspectionPoints[index];
        return [ChartDataPoint.At(this._owner, point.SeriesIndex, point.SourceIndex)!];
    }

    private void Highlight(int index)
    {
        var visibility = index >= 0 ? Visibility.Visible : Visibility.Collapsed;
        this._selectionOuter.Visibility = this._selectionInner.Visibility = visibility;
        if (index < 0)
        {
            return;
        }

        var point = this.InspectionPoints[index];
        var center = point.Center;
        var radius = point.Radius + 3;
        var bounds = this._layout!.Value.Bounds;
        Position(this._selectionOuter);
        Position(this._selectionInner);

        void Position(Ellipse ellipse)
        {
            ellipse.Width = ellipse.Height = 2 * radius;
            ellipse.Clip = new RectangleGeometry
            {
                Rect = new Rect(bounds.Left - center.X + radius, bounds.Top - center.Y + radius, bounds.Width, bounds.Height),
            };
            Canvas.SetLeft(ellipse, center.X - radius);
            Canvas.SetTop(ellipse, center.Y - radius);
        }
    }

    private string FormatX(double value)
    {
        return ChartInspectorPresenter.FormatValue(value, this._owner.XValueFormat);
    }

    private string FormatY(double value)
    {
        return ChartInspectorPresenter.FormatValue(value, this._owner.YValueFormat);
    }

    private readonly record struct PlottedPoint(
        Point Center,
        ScatterChartPoint Source,
        string Series,
        int SeriesIndex,
        int DrawOrder,
        int SourceIndex,
        Brush Brush,
        double Radius,
        ChartMarkerShape? Shape);
}
