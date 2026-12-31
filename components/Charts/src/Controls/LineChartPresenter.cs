// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Diagnostics;
using System.Globalization;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.ViewManagement;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace JPSoftworks.DesktopToolkit.Charts;

internal sealed partial class LineChartPresenter
{
    private readonly LineChart _owner;
    private readonly Canvas _plot;
    private readonly ChartMark _markLabels;
    private readonly CartesianPlotPresenter _cartesian;
    private readonly TextBlock? _details;
    private readonly ChartInspectorPresenter _inspector;
    private readonly LineChartViewportInput _viewportInput;
    private readonly AccessibilitySettings _accessibility = new();
    private readonly UISettings _settings = new();
    private readonly List<PlottedPoint> _points = [];
    private readonly List<TraceSegment> _segments = [];
    private readonly List<LineChartDrawing> _drawings = [];
    private readonly List<ChartDrawingLayer> _layers = [];
    private readonly Dictionary<int, Path> _areas = [];
    private readonly List<int> _columns = [];
    private readonly List<(int Series, Path Trace, double Thickness)> _traces = [];

    private readonly Line _guide = new()
    {
        IsHitTestVisible = false, StrokeDashArray = new DoubleCollection { 3, 3 }, Visibility = Visibility.Collapsed,
    };

    private readonly TranslateTransform _guideOffset = new();
    private readonly DispatcherQueueTimer _guideTimer;
    private readonly Canvas _markers = new() { IsHitTestVisible = false };
    private readonly Grid _selectionOverlay = new() { IsHitTestVisible = false };
    private readonly Rectangle _selectionFill = new() { Opacity = 0.09 };
    private readonly Canvas _selectionFence = new();
    private readonly Line _selectionStart = new() { StrokeThickness = 1.5 };
    private readonly Line _selectionEnd = new() { StrokeThickness = 1.5 };
    private readonly Rectangle _startGrip = new() { RadiusX = 3, RadiusY = 3 };
    private readonly Rectangle _endGrip = new() { RadiusX = 3, RadiusY = 3 };
    private int[] _visibleSeries = [];
    private Path? _pointSelection;
    private LineChartViewport? _selectionPreview;
    private ChartScale? _renderedXAxis;
    private Rect _plotBounds;
    private LineChartData? _boundsData;
    private (double XMin, double XMax, double YMin, double YMax) _dataBounds;
    private bool _hasViewport;
    private bool _viewportRenderQueued;
    private bool _detached;
    private string? _plotMessage;
    private double _guideFrom;
    private double _guideTarget;
    private long _guideStartedAt;
    private TimeSpan _guideDuration;

    internal bool HasViewportGesture => this._viewportInput.IsInteracting || this._owner.SelectedRange is not null;

    public LineChartPresenter(LineChart owner, Canvas plot, Panel? legend, TextBlock? details, Popup? popup)
    {
        this._owner = owner;
        this._plot = plot;
        this._markLabels = new ChartMark(plot, owner);
        this._cartesian = new CartesianPlotPresenter(owner, plot, legend);
        this._details = details;
        this._guide.RenderTransform = this._guideOffset;
        Canvas.SetZIndex(this._selectionOverlay, 3);
        Canvas.SetZIndex(this._guide, 4);
        Canvas.SetZIndex(this._markers, 5);
        this._selectionOverlay.Children.Add(this._selectionFill);
        this._selectionOverlay.Children.Add(this._selectionFence);
        this._selectionFence.Children.Add(this._selectionStart);
        this._selectionFence.Children.Add(this._selectionEnd);
        this._selectionFence.Children.Add(this._startGrip);
        this._selectionFence.Children.Add(this._endGrip);
        this._guideTimer = ChartTimer.Create(
            owner.DispatcherQueue, this, static (presenter, timer, args) => presenter.OnGuideTick(timer, args));
        this._guideTimer.Interval = TimeSpan.FromMilliseconds(16);
        this._guideTimer.IsRepeating = true;
        plot.SizeChanged += this.OnSizeChanged;
        plot.Unloaded += this.OnPlotUnloaded;
        this._viewportInput = new LineChartViewportInput(
            owner, plot, () => this._plotBounds, this.ClearInspection, this.GetRangeBetween,
            () => this.GetSelectionBounds(this._owner.SelectedRange), owner.SetSelectionPreview);
        this._inspector = new ChartInspectorPresenter(
            owner, plot, popup, () => this.ColumnCount, this.HitTest, this.ReadColumn, this.HighlightColumn, details,
            readContext: this.ReadContext,
            series: new(
                owner, () => owner.EffectiveData?.Series.Count ?? 0, this.HighlightSeries, pointAt: this.PointAt,
                emphasize: this.Emphasize, traceHitTest: this.SeriesAt), linkedIndex: this.LinkedColumn);
    }

    public void Detach()
    {
        this._detached = true;
        this._viewportInput.Detach();
        this._plot.SizeChanged -= this.OnSizeChanged;
        this._plot.Unloaded -= this.OnPlotUnloaded;
        this.ReleaseExtrema();
        this._ordered = null;
        this._inspector.Detach();
        ChartDrawingFrame.Clear(this._plot, this._layers);
        this._drawings.Clear();
        this.HideGuide();
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        this.Render();
    }

    public void CancelGesture()
    {
        this._viewportInput.CancelGesture();
    }

    public void CancelSelectionDrag()
    {
        this._viewportInput.CancelSelectionDrag();
    }

    public void RefreshViewportInput()
    {
        this._viewportInput.RefreshCursor();
    }

    public void QueueViewportRender()
    {
        if (this._ordered is not null && this._hasViewport
            && this._viewportInput.IsInteracting && this._renderedXAxis is { } axis && this._boundsData is { } data
            && this._owner.VisibleViewport is { } viewport && this._owner.DataLabel is null)
        {
            var (first, last) = viewport.GetBounds(data.TimeOriginTicks);
            var scale = (axis.Maximum - axis.Minimum) / (last - first);
            var shift = (axis.Minimum - first) / (last - first) * this._plotBounds.Width;
            if (scale is > 0.5 and < 2 && Math.Abs(shift) < this._plotBounds.Width)
            {
                this._drawings[0].Preview(scale, this._plotBounds.Left * (1 - scale) + shift);
            }
        }

        if (!this._viewportRenderQueued)
        {
            this._viewportRenderQueued = this._owner.DispatcherQueue.TryEnqueue(
                DispatcherQueuePriority.Low, () =>
                {
                    if (this._viewportRenderQueued && !this._detached)
                    {
                        this.Render(keepSelectionDrag: false, viewportOnly: true);
                    }
                });
        }
    }

    public void Render()
    {
        this.Render(keepSelectionDrag: false);
    }

    internal void Render(bool keepSelectionDrag, bool viewportOnly = false)
    {
        if (!keepSelectionDrag)
        {
            this.CancelSelectionDrag();
        }

        var navigating = this._viewportRenderQueued;
        var previousAxis = this._renderedXAxis;
        var previousBounds = this._plotBounds;
        this._viewportRenderQueued = false;
        this._hasViewport = false;
        this._plotBounds = default;
        this._renderedXAxis = null;
        this._viewportInput.RefreshCursor();
        this.HideGuide();
        this._markLabels.Reset();
        using var frame = new ChartDrawingFrame(this._plot, this._layers);
        this._pointSelection = null;
        this._cartesian.ClearSeriesVisuals();
        var focus = this._inspector.FocusedIndex;
        var previous = (uint)focus < (uint)this.ColumnCount ? this.Sample(this.ColumnStart(focus)) : (PlottedPoint?)null;
        this._ordered = null;
        this._segments.Clear();
        this._areas.Clear();
        this._points.Clear();
        this._columns.Clear();
        this._traces.Clear();
        this._drawings.Clear();
        this._markers.Children.Clear();
        this._plotMessage = null;
        var data = this._owner.EffectiveData;
        var preference = ChartRendering.GetPreference(this._owner);
        if (preference == ChartRenderingPreference.PreferMemory)
        {
            this.ReleaseExtrema();
        }

        // Release large buffers when the data shrinks, but keep them during pan and zoom.
        if (this._boundsData != data && this._points.Capacity > 8192)
        {
            var count = data?.Series.Sum(series => (long)series.Points.Count) ?? 0;
            if (count < this._points.Capacity / 4)
            {
                this.TrimProjectionBuffers();
            }
        }

        var visible = ChartSeriesVisibility.VisibleIndices(this._owner, data?.Series.Count ?? 0);
        if (this._boundsData != data || !this._visibleSeries.SequenceEqual(visible))
        {
            this.ReleaseExtrema();
            this._aligned = null;
            this._visibleSeries = visible;
            this._boundsData = data;
            this._dataBounds = data is null ? default : GetBounds(data, visible);
        }

        var width = this._plot.ActualWidth;
        var height = this._plot.ActualHeight;
        if (data is null || data.Series.Count == 0)
        {
            this._cartesian.RebuildLegend(null, [], this._owner.ShowLegend);
            this.ClearInspection();
            return;
        }

        var highContrast = this._accessibility.HighContrast;
        var palette = ChartPalette.GetEffectiveColors(this._owner);
        var theme = this._owner.ActualTheme;
        var brushes = new Brush[data.Series.Count];
        var styles = data.Series.Select(item => ChartAppearance.MarkerStyle(this._owner, item.Appearance, item.Marker)).ToArray();
        var pens = new ChartPen[data.Series.Count];
        for (var index = 0; index < brushes.Length; index++)
        {
            var series = data.Series[index];
            var appearance = ChartPalette.Resolve(this._owner, series.Appearance);
            var resolvedPen = highContrast ? series.Pen : series.Pen?.ResolveBrush(appearance.Palette ?? palette, theme);
            var paint = highContrast ? null : resolvedPen?.Brush;
            var color = highContrast
                ? this._settings.UIElementColor(index % 2 == 0 ? UIElementType.WindowText : UIElementType.Highlight)
                : paint?.RepresentativeColor
                  ?? series.Pen?.Color
                  ?? series.LineColor ?? (appearance.Palette ?? palette).GetColor(
                      appearance.PaletteIndex ?? ChartPalette.Slot(this._owner, series.Key, index), theme);
            brushes[index] = (highContrast ? null : series.StrokeBrush) ?? paint?.CreateBrush() ?? new SolidColorBrush(color);
            var hollow = appearance.HollowWidth(this._owner, highContrast);
            pens[index] = ChartPen.ResolveLine(
                resolvedPen, color, series.Pen?.Thickness ?? (hollow > 0 ? hollow : series.StrokeThickness), ChartDashStyle.Solid,
                PenLineJoin.Round, highContrast, index);
        }

        this._cartesian.RebuildLegend(
            data.Series.Select(series => series.Name).ToArray(), brushes, this._owner.ShowLegend,
            ChartLegend.GetValueMode(this._owner) == ChartLegendValueMode.Value ? ReadLegendValue : null, pens, styles, highContrast);

        string? ReadLegendValue(int index)
        {
            var series = data.Series[index];
            for (var last = series.Points.Count - 1; last >= 0; last--)
            {
                if (series.Points[last].Y is double value)
                {
                    var text = FormatNumber(value, this._owner.ValueFormat);
                    return this._owner.LegendValueFormatter?.Invoke(ChartDataPoint.At(this._owner, index, series.SourceIndex(last))!, text)
                           ?? text;
                }
            }

            return null;
        }

        if (width < 20 || height < 20)
        {
            this.ClearInspection();
            return;
        }

        this._plot.Clip = new RectangleGeometry { Rect = new Rect(0, 0, width, height) };
        var stacked = this._owner.Mode == LineChartMode.StackedArea;
        var stack = stacked && visible.Length != 0
            ? visible.Length == data.Series.Count ? data.Stack : LineChartStack.CreateVisible(data, visible)
            : null;
        if (stacked && stack is null && visible.Length != 0)
        {
            this._plotMessage = WinUIResourceStrings.Get("StackedAreaNeedsMatchingCoordinates");
            this.ClearInspection();
            return;
        }

        var (xMin, xMax, yMin, yMax) = this._dataBounds;
        if (!double.IsFinite(xMin))
        {
            this.ClearInspection();
            return;
        }

        var xIntervals = (int)Math.Clamp(width / 88, 2, 7);
        var yIntervals = (int)Math.Clamp(height / 38, 2, 6);
        var xOptions = this._owner.EffectiveXAxis;
        var yOptions = this._owner.EffectiveYAxis;
        ChartScale xScale;
        if (this._owner.VisibleViewport is { } viewport)
        {
            var (first, last) = viewport.GetBounds(data.TimeOriginTicks);
            this._hasViewport = first < last;
            xScale = data.IsTimeBased
                ? ChartScale.ForTime(first, last, xIntervals)
                : ChartScale.ForViewport(first, last, xIntervals);
        }
        else
        {
            xScale = data.IsTimeBased ? ChartScale.ForTime(xMin, xMax, xIntervals) : ChartScale.ForAxis(xMin, xMax, xIntervals, xOptions);
        }

        var yScale = ChartScale.ForAxis(stack?.Minimum ?? yMin, stack?.Maximum ?? yMax, yIntervals, yOptions);
        var pan = viewportOnly && this._hasViewport && !data.IsTimeBased && previousAxis is not null
                  && ChartScale.SameSpan(previousAxis, xScale);
        if (this._cartesian.DrawAxes(
                xScale, yScale, x => this.FormatAxisX(data, x, xScale.Minimum, xScale.Maximum),
                y => FormatNumber(y, yOptions?.TickLabelFormat ?? this._owner.ValueFormat),
                this._owner.GridLineVisibility != ChartGridLineVisibility.Collapsed, xOptions, yOptions, highContrast,
                pan ? previousBounds : null) is not { } layout)
        {
            this.ClearInspection();
            return;
        }

        this._plotBounds = layout.Bounds;
        ChartReferenceBand.Draw(
            this._plot, this._owner, layout.Bounds, xScale, xOptions, true, highContrast, yScale,
            data.IsTimeBased ? data.TimeOriginTicks : null);
        ChartReferenceBand.Draw(
            this._plot, this._owner, layout.Bounds, yScale, yOptions, false, highContrast, data.IsTimeBased ? null : xScale);
        this._renderedXAxis = layout.X;
        if (stack is null && !highContrast)
        {
            this.TryDrawOrdered(data, layout, brushes, pens, styles, frame,
                preference == ChartRenderingPreference.PreferPerformance || navigating && preference == ChartRenderingPreference.Auto);
        }

        for (var slot = 0; this._ordered is null && slot < visible.Length; slot++)
        {
            var index = visible[slot];
            if (stack is null)
            {
                this.DrawSeries(data, index, brushes[index], pens[index], layout, highContrast, frame);
            }
            else
            {
                this.DrawStackedSeries(data.Series[index], stack.Layers[slot], index, brushes[index], pens[index], layout, highContrast);
            }
        }

        if (this._ordered is null)
        {
            this.ReleaseExtrema();
        }

        long? timeOriginTicks = data.IsTimeBased ? data.TimeOriginTicks : null;
        this._cartesian.DrawReferenceLines(layout, xOptions, yOptions, highContrast, timeOriginTicks);
        ChartMilestoneRenderer.Draw(this._plot, this._owner, layout, this._owner.EffectiveMilestones, highContrast, timeOriginTicks);

        // Each trace is already ordered by X and then by declaration order.
        if (visible.Length > 1)
        {
            this._points.Sort(static (left, right) =>
            {
                var order = left.Source.X is double x
                    ? x.CompareTo(right.Source.X!.Value)
                    : left.Source.Timestamp!.Value.CompareTo(right.Source.Timestamp!.Value);
                return order != 0 ? order :
                    left.Series != right.Series ? left.Series.CompareTo(right.Series) : left.SourceIndex.CompareTo(right.SourceIndex);
            });
        }

        this._columns.EnsureCapacity(this._points.Count);
        var individual = ChartSelection.EffectiveUnit(this._owner) == ChartSelectionUnit.DataPoint;
        for (var index = 0; index < this._points.Count; index++)
        {
            if (individual
                || index == 0
                || this._points[index].Source.X != this._points[index - 1].Source.X
                || this._points[index].Source.Timestamp != this._points[index - 1].Source.Timestamp)
            {
                this._columns.Add(index);
            }
        }

        var selector = highContrast ? null : ChartPalette.GetAppearanceSelector(this._owner);
        var labels = this._owner.DataLabel;
        var isolated = new GeometryGroup?[data.Series.Count];
        for (var i = 0; i < this._points.Count; i++)
        {
            var point = this._points[i];
            if (selector is null
                && labels is not { Visible: true }
                && !point.Isolated
                && !point.Trace.HasPointAppearance
                && styles[point.Series] is
                    { Marker: null, MarkerShape: null, MarkerSize: null, LabelPosition: null or ChartLabelPosition.None })
            {
                continue;
            }

            var rule = selector?.Invoke(ChartDataPoint.At(this._owner, point.Series, point.SourceIndex)!.Context);
            var style = ChartAppearance.Resolve(
                ChartAppearance.Resolve(styles[point.Series], ChartAppearance.ForMarkers(rule)),
                ChartAppearance.ForMarkers(point.Source.Appearance));
            var radius = (style.MarkerSize ?? 6) / 2;
            this._points[i] = point with { Radius = radius, Shape = style.MarkerShape, HideMarker = style.Marker?.IsVisible == false };
            var configured = style.Marker is not null
                             || style.MarkerShape.HasValue
                             || style.MarkerSize.HasValue
                             || rule is not null
                             || point.Source.Appearance is not null;
            if (point.Isolated && (!configured || style.Marker?.IsVisible == false))
            {
                var group = isolated[point.Series] ??= new GeometryGroup();
                group.Children.Add(ChartMark.Geometry(point.Coordinate, 2.5, null));
            }
            else if (configured && style.Marker?.IsVisible != false)
            {
                Brush fill = !highContrast
                             && (style.Fill is not null
                                 || style.FillColor.HasValue
                                 || style.Palette is not null
                                 || style.PaletteIndex.HasValue)
                    ? ChartPalette.ApplyCycleMode(this._owner, style).CreateBrush(
                        palette, ChartPalette.Slot(this._owner, point.Trace.Key, point.Series), theme)
                    : point.Brush;
                this._points[i] = this._points[i] with { Brush = fill, HasMarker = true };
                var marker = new Path
                {
                    Data = ChartMark.Geometry(point.Coordinate, radius, style.MarkerShape), Fill = fill, IsHitTestVisible = false
                };
                if (!highContrast && style.PaintPath(this._owner, marker, fill) is { } interior)
                {
                    Canvas.SetZIndex(interior, 3);
                    this._plot.Children.Add(interior);
                    this._cartesian.TrackSeriesVisual(interior, point.Series);
                }

                if (point.Isolated && ChartSelection.Outline(this._owner, point.Series, highContrast) is { } ringBrush)
                {
                    var extent = radius + (marker.Stroke is null ? 0 : marker.StrokeThickness / 2) + 1.5;
                    var ring = new Path { Data = ChartMark.Geometry(point.Coordinate, extent, style.MarkerShape) };
                    ChartSelection.ApplyStroke(this._owner, ring, ringBrush, 1.5, highContrast);
                    ring.IsHitTestVisible = false;
                    Canvas.SetZIndex(ring, 3);
                    this._plot.Children.Add(ring);
                }

                Canvas.SetZIndex(marker, 3);
                this._plot.Children.Add(marker);
                this._cartesian.TrackSeriesVisual(marker, point.Series);
            }

            if (labels is { Visible: true } || style.LabelPosition is > ChartLabelPosition.None)
            {
                var value = FormatNumber(point.Source.Y!.Value, labels?.ValueFormat ?? this._owner.ValueFormat);
                var caption = labels is null
                    ? value
                    : labels.Caption(
                        this.FormatX(point.Source), value,
                        labels.Formatter is null ? null : ChartDataPoint.At(this._owner, point.Series, point.SourceIndex));
                this._markLabels.Label(
                    labels, new Rect(point.Coordinate.X - radius, point.Coordinate.Y - radius, 2 * radius, 2 * radius), layout.Bounds,
                    caption, style.LabelPosition, ChartLabelPosition.Above);
            }
        }

        for (var index = 0; index < isolated.Length; index++)
        {
            if (isolated[index] is { } geometry)
            {
                var points = new Path { Data = geometry, Fill = brushes[index] };
                ChartPalette.ApplyOutline(this._owner, points, highContrast);
                if (ChartSelection.Outline(this._owner, index, highContrast) is { } selection)
                {
                    ChartSelection.ApplyStroke(this._owner, points, selection, 1.5, highContrast);
                }

                this.AddSeriesPath(points, 2, highContrast, index);
            }
        }

        this.RefreshPointSelection();
        this._guide.Y1 = this._plotBounds.Top;
        this._guide.Y2 = this._plotBounds.Bottom;
        var crosshair = highContrast ? null : ChartInspection.GetCrosshairPen(this._owner);
        (crosshair ?? ChartPen.Default).Apply(this._guide, this._owner, this._owner.Foreground, 1, ChartDashStyle.Crosshair);
        this._plot.Children.Add(this._guide);
        this._plot.Children.Add(this._markers);
        this.RefreshSelection();
        this.UpdateDetails(null);
        this._inspector.Refresh(previous is { } item ? this.FindColumn(item.Source, item.Series, item.SourceIndex) : -1);
    }

    private LineChartViewport? GetRangeBetween(double firstX, double lastX)
    {
        if (this._renderedXAxis is not { } axis || this._owner.EffectiveData is not { } data || this._plotBounds.Width <= 0)
        {
            return null;
        }

        var first = Math.Clamp((Math.Min(firstX, lastX) - this._plotBounds.Left) / this._plotBounds.Width, 0, 1);
        var last = Math.Clamp((Math.Max(firstX, lastX) - this._plotBounds.Left) / this._plotBounds.Width, 0, 1);
        if (first >= last)
        {
            return null;
        }

        if (!data.IsTimeBased)
        {
            return new LineChartViewport(axis.Minimum, axis.Maximum).Slice(first, last);
        }

        var start = GetTimestamp(data.TimeOriginTicks, axis.Minimum);
        var end = GetTimestamp(data.TimeOriginTicks, axis.Maximum);
        return start < end ? new LineChartViewport(start, end).Slice(first, last) : null;
    }

    private Rect? GetSelectionBounds(LineChartViewport? range)
    {
        if (range is null || this._owner.EffectiveData is not { } data || this._renderedXAxis is not { } axis)
        {
            return null;
        }

        var (minimum, maximum) = range.GetBounds(data.TimeOriginTicks);
        var left = this._plotBounds.Left + axis.Normalize(minimum) * this._plotBounds.Width;
        var right = this._plotBounds.Left + axis.Normalize(maximum) * this._plotBounds.Width;
        return right > left ? new Rect(left, this._plotBounds.Top, right - left, this._plotBounds.Height) : null;
    }

    public void ShowSelectionPreview(LineChartViewport? range)
    {
        this._selectionPreview = range;
        this.RefreshSelection();
    }

    public void RefreshSelection()
    {
        this._viewportInput.RefreshCursor();
        if (this.GetSelectionBounds(this._selectionPreview ?? this._owner.SelectedRange) is not { } bounds)
        {
            this._selectionOverlay.Visibility = Visibility.Collapsed;
            return;
        }

        this._selectionFill.Fill = this._owner.Foreground;
        PlaceFence(this._selectionStart, this._startGrip, 0);
        PlaceFence(this._selectionEnd, this._endGrip, bounds.Width);
        this._selectionOverlay.Width = bounds.Width;
        this._selectionOverlay.Height = bounds.Height;
        Canvas.SetLeft(this._selectionOverlay, bounds.X);
        Canvas.SetTop(this._selectionOverlay, bounds.Y);
        this._selectionOverlay.Visibility = Visibility.Visible;
        if (!this._plot.Children.Contains(this._selectionOverlay))
        {
            this._plot.Children.Add(this._selectionOverlay);
        }

        void PlaceFence(Line fence, Rectangle grip, double x)
        {
            fence.Stroke = grip.Fill = this._owner.Foreground;
            fence.X1 = fence.X2 = x;
            fence.Y2 = bounds.Height;
            grip.Width = Math.Min(6, bounds.Width / 2);
            grip.Height = Math.Min(22, bounds.Height);
            Canvas.SetLeft(grip, x - grip.Width / 2);
            Canvas.SetTop(grip, (bounds.Height - grip.Height) / 2);
        }
    }

    internal void RefreshPointSelection()
    {
        ChartSelection.UpdateMarkers(
            this._owner, this._plot, ref this._pointSelection, this._accessibility.HighContrast, this.SelectedMarkers);
    }

    private IEnumerable<(Point Center, double Radius, ChartMarkerShape? Shape)> SelectedMarkers(ChartSelectionModel model)
    {
        if (model.SelectedItems is [{ Point: { Context.Item: LineChartPoint sample, SeriesIndex: int series, Index: int index } }])
        {
            var column = this.FindColumn(sample, series, index);
            if (column >= 0)
            {
                for (var i = this.ColumnStart(column); i < this.GetEnd(column); i++)
                {
                    var point = this.Sample(i);
                    if (point.Series == series && point.SourceIndex == index)
                    {
                        yield return (point.Coordinate, point.Radius + 3, point.Shape);
                        break;
                    }
                }
            }

            yield break;
        }

        for (var i = 0; i < this.PointCount; i++)
        {
            var point = this.Sample(i);
            if (model.Contains(point.Series, point.SourceIndex))
            {
                yield return (point.Coordinate, point.Radius + 3, point.Shape);
            }
        }
    }

    public void ClearInspection()
    {
        this._inspector.Clear();
        this.UpdateDetails(this._plotMessage);
    }

    private void UpdateDetails(string? message)
    {
        if (this._details is not null)
        {
            this._details.Text = message ?? string.Empty;
            this._details.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    private int GetEnd(int column)
    {
        return column + 1 < this.ColumnCount ? this.ColumnStart(column + 1) : this.PointCount;
    }

    private string FormatX(LineChartPoint point)
    {
        return point.Timestamp is DateTimeOffset time
            ? FormatTime(time.ToUniversalTime(), this._owner.XValueFormat, "UtcTooltipTimeFormat")
            : FormatNumber(point.X!.Value, this._owner.XValueFormat);
    }

    private ChartInspectionItem? ReadColumn(int column)
    {
        var start = this.ColumnStart(column);
        var point = this.Sample(start);
        var x = this.FormatX(point.Source);
        var end = this.GetEnd(column);
        var rows = new ChartInspectionRow[end - start + 1];
        rows[0] = new(x);
        for (var index = start; index < end; index++)
        {
            var sample = this.Sample(index);
            var series = this._owner.EffectiveData!.Series[sample.Series];
            rows[index - start + 1] = new(
                WinUIResourceStrings.FormatDefault(
                    "LabelValueFormat", series.Name, FormatNumber(sample.Source.Y!.Value, this._owner.ValueFormat)), sample.Brush);
        }

        return new ChartInspectionItem(point.Coordinate, rows);
    }

    private ChartDataPoint[] ReadContext(int column)
    {
        var start = this.ColumnStart(column);
        var values = new ChartDataPoint[this.GetEnd(column) - start];
        for (var index = 0; index < values.Length; index++)
        {
            var point = this.Sample(start + index);
            values[index] = ChartDataPoint.At(this._owner, point.Series, point.SourceIndex)!;
        }

        return values;
    }

    private void HighlightColumn(int column)
    {
        this._markers.Children.Clear();
        if (column < 0)
        {
            this.HideGuide();
            return;
        }

        var start = this.ColumnStart(column);
        var end = this.GetEnd(column);
        this.MoveGuide(this.Sample(start).Coordinate.X);
        for (var index = start; index < end; index++)
        {
            var point = this.Sample(index);
            if (point.HideMarker)
            {
                continue;
            }

            var marker = new Path
            {
                Data = ChartMark.Geometry(point.Coordinate, Math.Max(4, point.Radius + 1), point.Shape),
                StrokeThickness = 1.5,
                Stroke = this._owner.Foreground,
                Fill = point.Brush,
            };
            this._markers.Children.Add(marker);
        }
    }

    private void MoveGuide(double target)
    {
        var visible = this._guide.Visibility == Visibility.Visible;
        if (visible && target == this._guideTarget)
        {
            return;
        }

        this._guideTarget = target;
        this._guideDuration = this._owner.InspectionGuideTransitionDuration;
        if (!visible
            || this._guideDuration <= TimeSpan.Zero
            || !this._owner.AnimationsEnabled
            || Math.Abs(this._guideOffset.X - target) < 0.5)
        {
            this.FinishGuideTransition();
        }
        else
        {
            this._guideFrom = this._guideOffset.X;
            this._guideStartedAt = Stopwatch.GetTimestamp();
            if (!this._guideTimer.IsRunning)
            {
                this._guideTimer.Start();
            }
        }

        this._guide.Visibility = Visibility.Visible;
    }

    private void OnGuideTick(DispatcherQueueTimer sender, object args)
    {
        if (!sender.IsRunning)
        {
            return;
        }

        var remaining = 1 - Stopwatch.GetElapsedTime(this._guideStartedAt) / this._guideDuration;
        if (remaining <= 0)
        {
            this.FinishGuideTransition();
            return;
        }

        this._guideOffset.X = this._guideTarget + (this._guideFrom - this._guideTarget) * remaining * remaining * remaining;
    }

    public void FinishGuideTransition()
    {
        this._guideTimer.Stop();
        this._guideOffset.X = this._guideTarget;
    }

    private void HideGuide()
    {
        this._guideTimer.Stop();
        this._guide.Visibility = Visibility.Collapsed;
    }

    private void Emphasize(int series)
    {
        foreach (var drawing in this._drawings)
        {
            drawing.Emphasize(ChartSelection.IsEmphasized(this._owner, drawing.Series));
        }

        foreach (var (index, trace, width) in this._traces)
        {
            trace.StrokeThickness = width + (ChartSelection.IsEmphasized(this._owner, index) ? 1.5 : 0);
        }
    }

    private int LinkedColumn(ChartDataPoint point)
    {
        return point.Context.Item is LineChartPoint sample && point.SeriesIndex is int series && point.Index is int index
            ? this.FindColumn(sample, series, index)
            : -1;
    }

    private int FindColumn(LineChartPoint sample, int series, int sourceIndex)
    {
        // Columns are ordered by X. Equal X values can occupy separate columns in point mode.
        var low = 0;
        var high = this.ColumnCount;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            var other = this.Sample(this.ColumnStart(middle)).Source;
            if (other.X < sample.X || other.Timestamp < sample.Timestamp)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        for (var column = low; column < this.ColumnCount; column++)
        {
            for (var i = this.ColumnStart(column); i < this.GetEnd(column); i++)
            {
                var match = this.Sample(i);
                if (match.Source.X != sample.X || match.Source.Timestamp != sample.Timestamp)
                {
                    return -1;
                }

                if (match.Series == series && match.SourceIndex == sourceIndex)
                {
                    return column;
                }
            }
        }

        return -1;
    }

    private ChartDataPoint? PointAt(int column, Point? pointer)
    {
        var hit = this.ColumnStart(column);
        var point = this.Sample(hit);
        if (pointer is { } position)
        {
            for (var index = hit + 1; index < this.GetEnd(column); index++)
            {
                if (Math.Abs(position.Y - this.Sample(index).Coordinate.Y) < Math.Abs(position.Y - point.Coordinate.Y))
                {
                    point = this.Sample(index);
                }
            }

            var x = point.Coordinate.X - position.X;
            var y = point.Coordinate.Y - position.Y;
            if (ChartMark.HitRadius(point.Radius, point.Shape, -x, -y) > 9)
            {
                return null;
            }
        }

        return ChartDataPoint.At(this._owner, point.Series, point.SourceIndex);
    }

    private int MarkerAt(Point position)
    {
        if (this._ordered is not null)
        {
            return -1;
        }

        // Points are sorted by X. The maximum marker diameter is 48.
        var (start, end) = FindVisibleRange(
            this._points, static point => point.Coordinate.X, position.X - 24, position.X + 24, neighbors: 0);
        for (var i = end - 1; i >= start; i--)
        {
            var point = this.Sample(i);
            if (point.HasMarker
                && ChartMark.HitRadius(point.Radius, point.Shape, position.X - point.Coordinate.X, position.Y - point.Coordinate.Y) <= 0)
            {
                return i;
            }
        }

        return -1;
    }

    private int SeriesAt(Point position)
    {
        if (this._viewportInput.IsInteracting)
        {
            return -1;
        }

        var marker = this.MarkerAt(position);
        if (marker >= 0)
        {
            return this.Sample(marker).Series;
        }

        if (!this._plotBounds.Contains(position))
        {
            return -1;
        }

        var closest = -1;
        var distance = double.PositiveInfinity;
        var filled = -1;
        foreach (var (start, end, from, to, series, controls) in this._ordered is null ? this._segments : this.Nearby(position.X))
        {
            if (position.X < start.X - 8 || position.X > end.X + 8)
            {
                continue;
            }

            var span = end.X - start.X;
            var t = span == 0 ? 0d : Math.Clamp((position.X - start.X) / span, 0, 1);
            var u = 1 - t;
            // Both cubic renderers place the X controls at one and two thirds.
            var y = span == 0 ? Math.Clamp(position.Y, Math.Min(start.Y, end.Y), Math.Max(start.Y, end.Y)) :
                controls is { } curve ? u * u * u * start.Y + 3 * u * t * (u * curve.First + t * curve.Second) + t * t * t * end.Y :
                start.Y + t * (end.Y - start.Y);
            var dx = position.X - (start.X + t * span);
            var dy = position.Y - y;
            var delta = dx * dx + dy * dy;
            if (delta <= 64 && delta < distance)
            {
                closest = series;
                distance = delta;
            }

            if (span > 0 && from is double first && to is double last && position.X >= start.X && position.X <= end.X)
            {
                var fraction = controls.HasValue ? t * t * (3 - 2 * t) : t;
                var baseline = first + fraction * (last - first);
                if (position.Y >= Math.Min(y, baseline) && position.Y <= Math.Max(y, baseline) && this.HasVisibleArea(series))
                {
                    filled = series;
                }
            }
        }

        return distance <= 4 || filled < 0 ? closest : filled;
    }

    private void TrackRun(List<Point> run, int series, List<Point>? baseline = null, double? zero = null, MonotoneSegment[]? curve = null)
    {
        var smoothStack = baseline is not null && this._owner.Interpolation == LineChartInterpolation.Monotone;

        for (var i = 0; i < (run.Count == 1 ? 1 : run.Count - 1); i++)
        {
            var next = Math.Min(i + 1, run.Count - 1);
            (double, double)? controls = smoothStack ? (run[i].Y, run[next].Y) :
                curve is not null ? (curve[i].Control1.Y, curve[i].Control2.Y) : null;
            this._segments.Add(new(run[i], run[next], baseline?[i].Y ?? zero, baseline?[next].Y ?? zero, series, controls));
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(GradientBrush))]
    private bool HasVisibleArea(int series)
    {
        foreach (var drawing in this._drawings)
        {
            if (drawing.Series == series)
            {
                return drawing.HasArea;
            }
        }

        if (!this._areas.TryGetValue(series, out var area) || area.Opacity == 0 || area.Fill is not { Opacity: > 0 } brush)
        {
            return false;
        }

        return brush switch
        {
            SolidColorBrush solid => solid.Color.A > 0,
            GradientBrush gradient => gradient.GradientStops.Any(stop => stop.Color.A > 0),
            _ => true,
        };
    }

    private int HitTest(Point position)
    {
        if (this._viewportInput.IsInteracting || this.ColumnCount == 0)
        {
            return -1;
        }

        var marker = this.MarkerAt(position);
        if (marker >= 0)
        {
            var match = this._columns.BinarySearch(marker);
            return match >= 0 ? match : ~match - 1;
        }

        if (!this._plotBounds.Contains(position))
        {
            return -1;
        }

        var low = 0;
        var high = this.ColumnCount - 1;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (this.Sample(this.ColumnStart(middle)).Coordinate.X < position.X)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        var column = low > 0
                     && position.X - this.Sample(this.ColumnStart(low - 1)).Coordinate.X
                     < this.Sample(this.ColumnStart(low)).Coordinate.X - position.X
            ? low - 1
            : low;
        if (ChartSelection.EffectiveUnit(this._owner) == ChartSelectionUnit.DataPoint)
        {
            var first = column;
            while (first > 0 && this.Sample(first - 1).Coordinate.X >= position.X - 33)
            {
                first--;
            }

            var distance = double.PositiveInfinity;
            for (var i = first; i < this.PointCount; i++)
            {
                var point = this.Sample(i);
                if (point.Coordinate.X > position.X + 33)
                {
                    break;
                }

                var dx = position.X - point.Coordinate.X;
                var dy = position.Y - point.Coordinate.Y;
                if (ChartMark.HitRadius(point.Radius, point.Shape, dx, dy) > 9)
                {
                    continue;
                }

                var delta = dx * dx + dy * dy;
                if (delta < distance)
                {
                    column = i;
                    distance = delta;
                }
            }
        }

        return column;
    }

    private (bool Filled, double Baseline) GetArea(LineChartSeries series, CartesianPlotLayout layout)
    {
        var mode = series.AreaFillMode ?? this._owner.AreaFillMode;
        if (mode == ChartAreaFillMode.None && series.AreaFillMode is null && this._owner.Data is null && series.FillBrush is not null)
        {
            mode = ChartAreaFillMode.Zero;
        }

        var filled = mode != ChartAreaFillMode.None;
        var baseline = layout.Bounds.Bottom
                       - layout.Bounds.Height
                       * ChartScale.FillFraction(mode, this._owner.AreaFillBaseline, layout.Y.Minimum, layout.Y.Maximum);
        return (filled, baseline);
    }

    private void DrawSeries(
        LineChartData data, int seriesIndex, Brush brush, ChartPen pen, CartesianPlotLayout layout, bool highContrast,
        ChartDrawingFrame frame)
    {
        var series = data.Series[seriesIndex];
        var selection = ChartSelection.Outline(this._owner, seriesIndex, highContrast);
        var (filled, baseline) = this.GetArea(series, layout);
        var first = 0;
        var end = series.Points.Count;
        if (this._hasViewport)
        {
            (first, end) = FindVisibleRange(series.Points, data.GetX, layout.X, neighbors: 2);
        }

        var drawing = !highContrast && selection is null && end - first >= 2048 && this._visibleSeries.Length <= 4
            ? this.CreateDrawing(series, seriesIndex, pen, filled, baseline)
            : null;
        var scale = this._plot.XamlRoot?.RasterizationScale ?? 1;
        var line = new PathGeometry();
        var outline = selection is null ? null : new PathGeometry();
        var fill = filled ? new PathGeometry() : null;
        var count = series.HasGaps ? 0 : end - first;
        if (count > 0)
        {
            this._points.EnsureCapacity(this._points.Count + count);
            this._segments.EnsureCapacity(this._segments.Count + count);
        }

        var run = new List<Point>(count);
        for (var index = first; index < end; index++)
        {
            var point = series.Points[index];
            if (point.Y is not double y)
            {
                FinishRun();
                continue;
            }

            var x = data.GetX(point);
            var coordinate = new Point(layout.MapX(x), layout.MapY(y));
            run.Add(coordinate);
            if (layout.X.Contains(x) && layout.Y.Contains(y))
            {
                this._points.Add(new PlottedPoint(coordinate, series, seriesIndex, brush, series.SourceIndex(index)));
            }
        }

        FinishRun();
        if (drawing is not null)
        {
            Attach(drawing);
        }
        else
        {
            this.AddSeriesVisuals(series, seriesIndex, brush, pen, line, fill, selection, outline, highContrast, stacked: false);
        }

        void Attach(LineChartDrawing layer)
        {
            this._drawings.Add(layer);
            layer.Attach(frame, this._cartesian, this.NeedsClip ? this._plotBounds : null,
                ChartSelection.IsEmphasized(this._owner, seriesIndex));
        }

        void FinishRun()
        {
            if (run.Count == 1)
            {
                this.TrackRun(run, seriesIndex);
                if (this._points.Count > 0 && this._points[^1].Series == seriesIndex && this._points[^1].Coordinate == run[0])
                {
                    this._points[^1] = this._points[^1] with { Isolated = true };
                }
            }
            else if (run.Count > 1)
            {
                var curve = this._owner.Interpolation == LineChartInterpolation.Monotone && run.Count > 2
                    ? MonotoneCurve.CreateSegments(run)
                    : null;
                this.TrackRun(run, seriesIndex, zero: fill is null ? null : baseline, curve: curve);
                if (drawing is not null)
                {
                    drawing.AddRun(run, scale);
                    run.Clear();
                    return;
                }

                AddRun(line, run, curve, baseline: null);
                if (outline is not null)
                {
                    AddRun(outline, run, curve, baseline: null);
                }

                if (fill is not null)
                {
                    AddRun(fill, run, curve, baseline);
                }
            }

            run.Clear();
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
    private LineChartDrawing? CreateDrawing(LineChartSeries series, int index, ChartPen pen, bool filled, double baseline)
    {
        if (this._owner.Interpolation != LineChartInterpolation.Linear || !ChartDrawingLayer.Fits(this._plot)
            || series.StrokeBrush is not null || series.FillBrush is not null || pen.Brush is not null
            || pen.DashStyle != ChartDashStyle.Solid || pen.Thickness is not > 0)
        {
            return null;
        }

        var style = ChartPalette.Resolve(this._owner, series.Appearance);
        if (style.HollowWidth(this._owner, false) > 0)
        {
            return null;
        }

        Color? area = null;
        if (filled)
        {
            var slot = style.PaletteIndex ?? ChartPalette.Slot(this._owner, series.Key, index);
            var brush = style.GetAreaBrush(this._owner, slot, series.Fill, null, series.FillColor, series.Pen, series.LineColor, 0.22)
                        ?? new SolidColorBrush(ChartColorSet.Fade(pen.Color!.Value, 0.22));
            var paint = (style with { FillOpacity = series.AreaOpacity ?? style.FillOpacity ?? 1 }).Paint(this._owner, brush);
            if (paint is not { Fill: SolidColorBrush solid, Stroke: null })
            {
                return null;
            }

            area = ChartColorSet.Fade(solid.Color, solid.Opacity);
        }

        return new LineChartDrawing(index, pen, area, baseline);
    }

    private void DrawStackedSeries(
        LineChartSeries series,
        StackedAreaLayer layer,
        int seriesIndex,
        Brush brush,
        ChartPen pen,
        CartesianPlotLayout layout,
        bool highContrast)
    {
        var line = new PathGeometry();
        var selection = ChartSelection.Outline(this._owner, seriesIndex, highContrast);
        var outline = selection is null ? null : new PathGeometry();
        var fill = new PathGeometry();
        var smooth = this._owner.Interpolation == LineChartInterpolation.Monotone;
        foreach (var run in layer.Runs)
        {
            var (first, end) = this._hasViewport ? FindVisibleRange(run, static point => point.X, layout.X, neighbors: 1) : (0, run.Count);
            if (end <= first)
            {
                continue;
            }

            var boundary = new List<Point>(end - first);
            var baseline = new List<Point>(end - first);
            for (var index = first; index < end; index++)
            {
                var point = run[index];
                var x = layout.MapX(point.X);
                boundary.Add(new Point(x, layout.MapY(point.Boundary)));
                baseline.Add(new Point(x, layout.MapY(point.Baseline)));
            }

            line.Figures.Add(CreateEdge());
            outline?.Figures.Add(CreateEdge());

            PathFigure CreateEdge()
            {
                var edge = new PathFigure { StartPoint = boundary[0], IsFilled = false };
                AddStackedBoundary(edge, boundary, smooth);
                return edge;
            }

            this.TrackRun(boundary, seriesIndex, baseline);
            var band = new PathFigure { StartPoint = boundary[0], IsClosed = true, IsFilled = true };
            AddStackedBoundary(band, boundary, smooth);
            baseline.Reverse();
            band.Segments.Add(new LineSegment { Point = baseline[0] });
            AddStackedBoundary(band, baseline, smooth);
            fill.Figures.Add(band);
        }

        var (start, last) = this._hasViewport
            ? FindVisibleRange(layer.Samples, static point => point.X, layout.X, neighbors: 0)
            : (0, layer.Samples.Count);
        for (var index = start; index < last; index++)
        {
            var sample = layer.Samples[index];
            if (!layout.X.Contains(sample.X) || !layout.Y.Contains(sample.Top))
            {
                continue;
            }

            var coordinate = new Point(layout.MapX(sample.X), layout.MapY(sample.Top));
            this._points.Add(new PlottedPoint(coordinate, series, seriesIndex, brush, sample.SourceIndex));
            if (sample.IsIsolated)
            {
                this._segments.Add(new(coordinate, coordinate, null, null, seriesIndex, null));
                this._points[^1] = this._points[^1] with { Isolated = true };
            }
        }

        this.AddSeriesVisuals(series, seriesIndex, brush, pen, line, fill, selection, outline, highContrast, stacked: true);
    }

    private static (int First, int End) FindVisibleRange<T>(IReadOnlyList<T> points, Func<T, double> getX, ChartScale axis, int neighbors)
    {
        return FindVisibleRange(points, getX, axis.Minimum, axis.Maximum, neighbors);
    }

    private static (int First, int End) FindVisibleRange<T>(
        IReadOnlyList<T> points,
        Func<T, double> getX,
        double minimum,
        double maximum,
        int neighbors)
    {
        if (points.Count == 0 || getX(points[0]) > maximum || getX(points[^1]) < minimum)
        {
            return (0, 0);
        }

        var first = FindBound(minimum, includeEqual: false);
        var end = FindBound(maximum, includeEqual: true);
        return (Math.Max(0, first - neighbors), Math.Min(points.Count, end + neighbors));

        int FindBound(double value, bool includeEqual)
        {
            var low = 0;
            var high = points.Count;
            while (low < high)
            {
                var middle = low + (high - low) / 2;
                var x = getX(points[middle]);
                if (x < value || (includeEqual && x == value))
                {
                    low = middle + 1;
                }
                else
                {
                    high = middle;
                }
            }

            return low;
        }
    }

    private static void AddStackedBoundary(PathFigure figure, List<Point> points, bool smooth)
    {
        if (!smooth)
        {
            AddLinearSegments(figure, points, baseline: null);
            return;
        }

        // Every band uses the same easing so a shared boundary cannot drift.
        for (var index = 1; index < points.Count; index++)
        {
            var first = points[index - 1];
            var last = points[index];
            var third = (last.X - first.X) / 3;
            figure.Segments.Add(
                third == 0
                    ? new LineSegment { Point = last }
                    : new BezierSegment
                    {
                        Point1 = new Point(first.X + third, first.Y), Point2 = new Point(last.X - third, last.Y), Point3 = last,
                    });
        }
    }

    private void AddSeriesVisuals(
        LineChartSeries series,
        int seriesIndex,
        Brush brush,
        ChartPen pen,
        PathGeometry line,
        PathGeometry? fill,
        Brush? selection,
        PathGeometry? outline,
        bool highContrast,
        bool stacked)
    {
        var appearance = ChartPalette.Resolve(this._owner, series.Appearance);
        var paletteIndex = appearance.PaletteIndex ?? ChartPalette.Slot(this._owner, series.Key, seriesIndex);
        var hollow = appearance.HollowWidth(this._owner, highContrast);
        if (hollow == 0 && fill is not null && fill.Figures.Count > 0)
        {
            var lineColor = pen.Color!.Value;
            var opacity = stacked ? 0.55 : 0.22;
            var area = highContrast
                ? new SolidColorBrush(Color.FromArgb(45, lineColor.R, lineColor.G, lineColor.B))
                : appearance.GetAreaBrush(
                      this._owner, paletteIndex, series.Fill, series.FillBrush, series.FillColor, series.Pen, series.LineColor, opacity,
                      stacked, series.StrokeBrush)
                  ?? new SolidColorBrush(ChartColorSet.Fade(lineColor, opacity));
            var areaPath = new Path { Data = fill, Fill = area };
            if (!highContrast)
            {
                var alpha = series.AreaOpacity ?? appearance.FillOpacity ?? 1;
                if (area == series.StrokeBrush && series.FillBrush is null)
                {
                    alpha *= opacity;
                }

                var areaStyle = appearance with { FillOpacity = alpha };
                if (areaStyle.PaintPath(this._owner, areaPath, area) is { } interior)
                {
                    this._areas[seriesIndex] = interior;
                    this.AddSeriesPath(interior, 1, highContrast, seriesIndex);
                }
            }

            if (areaPath.Fill is not null)
            {
                this._areas[seriesIndex] = areaPath;
            }

            this.AddSeriesPath(areaPath, 1, highContrast, seriesIndex);
        }

        if (line.Figures.Count > 0)
        {
            var stroke = new Path
            {
                Data = line,
                Stroke
                    = hollow > 0
                      && series.StrokeBrush is null
                      && series.Pen?.Brush is null
                      && series.Pen?.Color is null
                      && series.LineColor is null
                        ? (appearance.Palette ?? ChartPalette.GetEffectiveColors(this._owner)).CreateBrush(
                            paletteIndex, this._owner.ActualTheme, horizontal: true)
                        : brush,
                StrokeThickness = pen.Thickness!.Value,
            };
            pen.ApplyPattern(stroke);

            if (outline is not null)
            {
                var halo = new Path { Stroke = selection, StrokeLineJoin = PenLineJoin.Round };
                ChartStrokeOutline.Apply(halo, outline, stroke.StrokeThickness, ChartSelection.Pen(this._owner, highContrast), 1.5);
                this.AddSeriesPath(halo, 3, highContrast, seriesIndex, trackHighlight: false);
            }

            this._traces.Add((seriesIndex, stroke, stroke.StrokeThickness));
            if (ChartSelection.IsEmphasized(this._owner, seriesIndex))
            {
                stroke.StrokeThickness += 1.5;
            }

            this.AddSeriesPath(stroke, outline is null ? 2 : 3, highContrast, seriesIndex);
        }
    }

    private bool NeedsClip => this._hasViewport
                              || this._owner.EffectiveXAxis?.Minimum is not null
                              || this._owner.EffectiveXAxis?.Maximum is not null
                              || this._owner.EffectiveYAxis?.Minimum is not null
                              || this._owner.EffectiveYAxis?.Maximum is not null;

    private void AddSeriesPath(Path path, int layer, bool highContrast, int seriesIndex, bool trackHighlight = true)
    {
        path.Stretch = Stretch.None;
        path.IsHitTestVisible = false;
        if (this.NeedsClip)
        {
            path.Clip = new RectangleGeometry { Rect = this._plotBounds };
        }

        if (highContrast)
        {
            path.HighContrastAdjustment = ElementHighContrastAdjustment.None;
        }

        Canvas.SetZIndex(path, layer);
        this._plot.Children.Add(path);
        if (trackHighlight)
        {
            this._cartesian.TrackSeriesVisual(path, seriesIndex);
        }
    }

    private static void AddRun(PathGeometry geometry, List<Point> run, MonotoneSegment[]? curve, double? baseline)
    {
        var figure = new PathFigure
        {
            StartPoint = baseline is double y ? new Point(run[0].X, y) : run[0],
            IsClosed = baseline.HasValue,
            IsFilled = baseline.HasValue,
        };
        if (curve is null)
        {
            AddLinearSegments(figure, run, baseline);
        }
        else
        {
            AddSmoothSegments(figure, run[0], curve, baseline);
        }

        geometry.Figures.Add(figure);
    }

    private static void AddLinearSegments(PathFigure figure, List<Point> run, double? baseline)
    {
        var segment = new PolyLineSegment();
        if (baseline.HasValue)
        {
            segment.Points.Add(run[0]);
        }

        for (var index = 1; index < run.Count; index++)
        {
            segment.Points.Add(run[index]);
        }

        if (baseline is double bottom)
        {
            segment.Points.Add(new Point(run[^1].X, bottom));
        }

        figure.Segments.Add(segment);
    }

    private static void AddSmoothSegments(PathFigure figure, Point start, MonotoneSegment[] curve, double? baseline)
    {
        if (baseline.HasValue)
        {
            figure.Segments.Add(new LineSegment { Point = start });
        }

        foreach (var segment in curve)
        {
            figure.Segments.Add(
                segment.IsVertical
                    ? new LineSegment { Point = segment.End }
                    : new BezierSegment { Point1 = segment.Control1, Point2 = segment.Control2, Point3 = segment.End });
        }

        if (baseline is double bottom)
        {
            figure.Segments.Add(new LineSegment { Point = new Point(curve[^1].End.X, bottom) });
        }
    }


    private string FormatAxisX(LineChartData data, double x, double minimum, double maximum)
    {
        var tickFormat = this._owner.EffectiveXAxis?.TickLabelFormat ?? this._owner.XValueFormat;
        if (!data.IsTimeBased)
        {
            return this._owner.EffectiveXAxis?.TickFormatter?.Invoke(x) ?? FormatNumber(x, tickFormat);
        }

        var time = GetTimestamp(data.TimeOriginTicks, x);
        if (this._owner.EffectiveXAxis?.TimeTickFormatter is { } formatter)
        {
            return formatter(time);
        }

        var start = GetTimestamp(data.TimeOriginTicks, minimum);
        var end = GetTimestamp(data.TimeOriginTicks, maximum);
        var duration = maximum - minimum;
        var fallbackKey = start.Date == end.Date ? duration switch
            {
                < 0.001 => "SubMillisecondTickFormat",
                < 1 => "MillisecondTickFormat",
                < 3600 => "SecondTickFormat",
                _ => "MinuteTickFormat",
            } :
            duration < 7 * 86400 ? "DateAndTimeTickFormat" : "DateTickFormat";
        return FormatTime(time, tickFormat, fallbackKey);
    }

    private static DateTimeOffset GetTimestamp(long origin, double seconds)
    {
        var ticks = origin + (long)Math.Round(seconds * TimeSpan.TicksPerSecond);
        return new DateTimeOffset(Math.Clamp(ticks, DateTimeOffset.MinValue.Ticks, DateTimeOffset.MaxValue.Ticks), TimeSpan.Zero);
    }

    private static string FormatTime(DateTimeOffset time, string? format, string fallbackKey)
    {
        return WinUIResourceStrings.FormatDateTime(format, fallbackKey, time);
    }

    private static string FormatNumber(double value, string? format)
    {
        try
        {
            return value.ToString(format ?? "G6", CultureInfo.CurrentCulture);
        }
        catch (FormatException)
        {
            return value.ToString("G6", CultureInfo.CurrentCulture);
        }
    }

    private static (double XMin, double XMax, double YMin, double YMax) GetBounds(LineChartData data, int[] visible)
    {
        var xMin = double.PositiveInfinity;
        var xMax = double.NegativeInfinity;
        var yMin = double.PositiveInfinity;
        var yMax = double.NegativeInfinity;
        foreach (var sourceIndex in visible)
        {
            var series = data.Series[sourceIndex];
            if (series.Points.Count == 0)
            {
                continue;
            }

            xMin = Math.Min(xMin, data.GetX(series.Points[0]));
            xMax = Math.Max(xMax, data.GetX(series.Points[^1]));
            yMin = Math.Min(yMin, series.MinimumY);
            yMax = Math.Max(yMax, series.MaximumY);
        }

        return double.IsFinite(yMin) ? (xMin, xMax, yMin, yMax) : (xMin, xMax, 0, 1);
    }

    private readonly record struct TraceSegment(
        Point Start,
        Point End,
        double? From,
        double? To,
        int Series,
        (double First, double Second)? Controls);

    private readonly record struct PlottedPoint(
        Point Coordinate,
        LineChartSeries Trace,
        int Series,
        Brush Brush,
        int SourceIndex,
        double Radius = 3,
        ChartMarkerShape? Shape = null,
        bool Isolated = false,
        bool HideMarker = false,
        bool HasMarker = false)
    {
        public LineChartPoint Source => this.Trace.SelectionPoints[this.SourceIndex];
    }
}
