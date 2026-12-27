// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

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

internal sealed class SpiderChartPresenter
{
    private readonly SpiderChart _owner;
    private readonly Canvas _plot;
    private readonly ChartMark _markLabels;
    private readonly CartesianPlotPresenter _cartesian;
    private readonly ChartInspectorPresenter _inspector;
    private readonly AccessibilitySettings _accessibility = new();
    private readonly UISettings _settings = new();
    private readonly Line _selection = new() { IsHitTestVisible = false, StrokeThickness = 2 };
    private Point _center;
    private Point[] _spokes = [];
    private Brush[] _seriesBrushes = [];
    private double _radius;

    public SpiderChartPresenter(SpiderChart owner, Canvas plot, Panel? legend, Popup? popup, TextBlock? details)
    {
        this._owner = owner;
        this._plot = plot;
        this._markLabels = new ChartMark(plot, owner);
        this._cartesian = new CartesianPlotPresenter(owner, plot, legend);
        this._inspector = new ChartInspectorPresenter(
            owner, plot, popup, () => this._spokes.Length, this.HitTest, this.ReadAxis, this.Highlight, details,
            readContext: this.ReadContext,
            series: new(owner, () => owner.EffectiveData?.Series.Count ?? 0, this._cartesian.HighlightSeries, this.SeriesAt));
        plot.SizeChanged += this.OnSizeChanged;
    }

    public void Detach()
    {
        this._plot.SizeChanged -= this.OnSizeChanged;
        this._inspector.Detach();
    }

    public void ClearInspection()
    {
        this._inspector.Clear();
    }

    public void Render()
    {
        this._plot.Children.Clear();
        this._markLabels.Reset();
        this._cartesian.ClearSeriesVisuals();
        this._spokes = [];
        if (this._owner.EffectiveData is not { } data)
        {
            this._seriesBrushes = [];
            this._cartesian.RebuildLegend(null, [], false);
            return;
        }

        var highContrast = this._accessibility.HighContrast;
        var palette = ChartPalette.GetEffectiveColors(this._owner);
        var theme = this._owner.ActualTheme;
        var brushes = this._seriesBrushes = new Brush[data.Series.Count];
        var names = new string[data.Series.Count];
        var styles = data.Series.Select(item => ChartAppearance.MarkerStyle(this._owner, item.Appearance, item.Marker)).ToArray();
        var pens = new ChartPen[data.Series.Count];
        for (var index = 0; index < data.Series.Count; index++)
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
            brushes[index] = paint?.CreateBrush() ?? new SolidColorBrush(color);
            names[index] = series.Name;
            var hollow = appearance.HollowWidth(this._owner, highContrast);
            pens[index] = ChartPen.ResolveLine(
                resolvedPen, color, series.Pen?.Thickness ?? (hollow > 0 ? hollow : 2), ChartDashStyle.Solid, PenLineJoin.Miter,
                highContrast, index);
        }

        this._cartesian.RebuildLegend(
            names, brushes, this._owner.ShowLegend && names.Length > 0, pens: pens, markerStyles: styles, highContrast: highContrast);
        var width = this._plot.ActualWidth;
        var height = this._plot.ActualHeight;
        var axis = this._owner.EffectiveAxisOptions;
        var presentation = ChartAxisAppearance.GetPresentation(this._owner);
        var showLabels = presentation != ChartAxisPresentation.Hidden && axis?.ShowLabels != false;
        var labelWidth = showLabels ? Math.Min(width * 0.21, 140) : 0;
        var labelHeight = showLabels ? Math.Min(this._owner.FontSize * 1.5, height * 0.16) : 0;
        this._center = new Point(width / 2, height / 2);
        this._radius = Math.Min(width / 2 - labelWidth - 6, height / 2 - labelHeight - 7);
        if (this._radius < 8)
        {
            this.ClearInspection();
            return;
        }

        this._plot.Clip = new RectangleGeometry { Rect = new Rect(0, 0, width, height) };
        this._spokes = new Point[data.Axes.Count];
        for (var index = 0; index < this._spokes.Length; index++)
        {
            var angle = Math.Tau * index / this._spokes.Length;
            this._spokes[index] = new Point(Math.Sin(angle), -Math.Cos(angle));
        }

        var showRings = presentation == ChartAxisPresentation.Standard && axis?.ShowGridLines != false;
        var showSpokes = presentation == ChartAxisPresentation.Standard && axis?.ShowAxisLine != false;
        if (showRings || showSpokes)
        {
            this.DrawGrid(highContrast, showRings, showSpokes);
        }

        for (var index = 0; index < data.Series.Count; index++)
        {
            this.DrawSeries(data, index, brushes[index], pens[index], styles[index], highContrast);
        }

        if (showLabels)
        {
            this.DrawLabels(data, labelWidth, height, width, axis?.LabelOpacity ?? 1);
        }

        var crosshair = highContrast ? null : ChartInspection.GetCrosshairPen(this._owner);
        (crosshair ?? ChartPen.Default).Apply(this._selection, this._owner, this._owner.Foreground, 2);
        this.Highlight(-1);
        this._plot.Children.Add(this._selection);
        this._inspector.Refresh();
    }

    private void DrawGrid(bool highContrast, bool showRings, bool showSpokes)
    {
        var linePen = highContrast ? null : ChartAxisAppearance.GetLinePen(this._owner);
        var gridPen = highContrast ? null : ChartAxisAppearance.GetGridLinePen(this._owner);
        if (showRings && showSpokes && gridPen != linePen)
        {
            this.DrawGrid(highContrast, true, false);
            this.DrawGrid(highContrast, false, true);
            return;
        }

        var geometry = new PathGeometry();
        if (showRings)
        {
            var ringCount = Math.Clamp(this._owner.RingCount, 1, 12);
            var vertices = new Point[this._spokes.Length];
            for (var ring = 1; ring <= ringCount; ring++)
            {
                for (var axis = 0; axis < vertices.Length; axis++)
                {
                    vertices[axis] = this.Position(axis, this._radius * ring / ringCount);
                }

                geometry.Figures.Add(Polygon(vertices, filled: false));
            }
        }

        if (showSpokes)
        {
            for (var axis = 0; axis < this._spokes.Length; axis++)
            {
                geometry.Figures.Add(Segment(this._center, this.Position(axis, this._radius)));
            }
        }

        var lineBrush = highContrast ? this._owner.Foreground : ChartAxisAppearance.GetLineBrush(this._owner);
        var pen = showRings ? gridPen : linePen;
        var guide = new Path
        {
            Data = geometry,
            Opacity = lineBrush is null && pen?.Color is null && pen?.Brush is null ? 0.23 : 1,
            Stretch = Stretch.None,
            IsHitTestVisible = false,
        };
        (pen ?? ChartPen.Default).Apply(guide, this._owner, lineBrush ?? this._owner.Foreground, 1);
        this._plot.Children.Add(guide);
    }

    private void DrawSeries(SpiderChartData data, int index, Brush brush, ChartPen pen, ChartAppearance markerStyle, bool highContrast)
    {
        var series = data.Series[index];
        var vertices = new Point?[data.Axes.Count];
        var markers = new GeometryGroup();
        var complete = true;
        for (var axis = 0; axis < vertices.Length; axis++)
        {
            if (series.Values[axis] is not double value)
            {
                complete = false;
                continue;
            }

            var dimension = data.Axes[axis];
            var fraction = ChartScale.Normalize(value, dimension.Minimum, dimension.Maximum);
            var point = this.Position(axis, this._radius * fraction);
            vertices[axis] = point;
            if (this._owner.DataLabel is { Visible: true } labels)
            {
                var radius = (markerStyle.MarkerSize ?? 6) / 2;
                var bounds = new Rect(0, 0, this._plot.ActualWidth, this._plot.ActualHeight);
                this._markLabels.Label(
                    labels, new Rect(point.X - radius, point.Y - radius, 2 * radius, 2 * radius), bounds,
                    labels.Format(
                        dimension.Name, value, dimension.ValueFormat, labels.Formatter is null ? null : ReadPoint(data, axis, index)),
                    markerStyle.LabelPosition, ChartLabelPosition.Above);
            }

            if (markerStyle.Marker?.IsVisible != false)
            {
                markers.Children.Add(ChartMark.Geometry(point, (markerStyle.MarkerSize ?? 6) / 2, markerStyle.MarkerShape));
            }
        }

        var geometry = new PathGeometry { FillRule = FillRule.Nonzero };
        var appearance = ChartPalette.Resolve(this._owner, series.Appearance);
        var paletteIndex = appearance.PaletteIndex ?? ChartPalette.Slot(this._owner, series.Key, index);
        var hollow = appearance.HollowWidth(this._owner, highContrast);
        var fill = complete && !highContrast && hollow == 0;
        if (complete)
        {
            geometry.Figures.Add(Polygon(Array.ConvertAll(vertices, static point => point!.Value), fill));
        }
        else
        {
            for (var axis = 0; axis < vertices.Length; axis++)
            {
                if (vertices[axis] is { } start && vertices[(axis + 1) % vertices.Length] is { } end)
                {
                    geometry.Figures.Add(Segment(start, end));
                }
            }
        }

        var color = pen.Color!.Value;
        var path = new Path
        {
            Data = geometry,
            Stroke = hollow > 0 && series.Pen?.Brush is null && series.Pen?.Color is null && series.LineColor is null
                ? (appearance.Palette ?? ChartPalette.GetEffectiveColors(this._owner)).CreateBrush(
                    paletteIndex, this._owner.ActualTheme)
                : brush,
            StrokeThickness = pen.Thickness!.Value,
            Stretch = Stretch.None,
            IsHitTestVisible = false,
            Fill = fill
                ? appearance.GetAreaBrush(
                      this._owner, paletteIndex, series.Fill, series.FillBrush, series.FillColor, series.Pen, series.LineColor, 42d / 255)
                  ?? new SolidColorBrush(Color.FromArgb(42, color.R, color.G, color.B))
                : null,
            HighContrastAdjustment = highContrast ? ElementHighContrastAdjustment.None : ElementHighContrastAdjustment.Application,
        };
        pen.ApplyPattern(path);

        if (markers.Children.Count == 0
            && geometry.Figures.Count > 0
            && ChartSelection.Outline(this._owner, index, highContrast) is { } selection)
        {
            var halo = new Path { Stroke = selection, Stretch = Stretch.None, IsHitTestVisible = false };
            ChartStrokeOutline.Apply(
                halo, ChartGeometry.Copy(geometry), path.StrokeThickness, ChartSelection.Pen(this._owner, highContrast), 1.5);
            this._plot.Children.Add(halo);
        }

        if (path.Fill is not null && appearance.FillOpacity is < 1)
        {
            var interior = new Path
            {
                Data = ChartGeometry.Copy(geometry), Fill = path.Fill, Opacity = appearance.FillOpacity.Value, IsHitTestVisible = false,
            };
            path.Fill = null;
            this._plot.Children.Add(interior);
            this._cartesian.TrackSeriesVisual(interior, index);
        }

        this._plot.Children.Add(path);
        this._cartesian.TrackSeriesVisual(path, index);
        if (markers.Children.Count == 0)
        {
            return;
        }

        var markerPath = new Path
        {
            Data = markers,
            Fill = brush,
            Stretch = Stretch.None,
            IsHitTestVisible = false,
            HighContrastAdjustment = path.HighContrastAdjustment,
        };
        if (!highContrast)
        {
            var fillBrush = markerStyle.Marker is not null && markerStyle.Fill is { } paint
                ? paint.CreateBrush(markerStyle.Palette ?? ChartPalette.GetEffectiveColors(this._owner), this._owner.ActualTheme)
                : brush;
            markerStyle.PaintShape(this._owner, markerPath, fillBrush);
        }

        ChartSelection.ApplyOutline(this._owner, markerPath, index, highContrast);
        this._plot.Children.Add(markerPath);
        this._cartesian.TrackSeriesVisual(markerPath, index);
    }

    private void DrawLabels(SpiderChartData data, double labelWidth, double height, double width, double opacity)
    {
        for (var axis = 0; axis < this._spokes.Length; axis++)
        {
            var endpoint = this.Position(axis, this._radius + 6);
            var label = new TextBlock
            {
                Text = data.Axes[axis].Name,
                Foreground = ChartAxisAppearance.GetLabelBrush(this._owner) ?? this._owner.Foreground,
                FontFamily = this._owner.FontFamily,
                FontSize = this._owner.FontSize,
                TextTrimming = TextTrimming.CharacterEllipsis,
                IsHitTestVisible = false,
                MaxWidth = labelWidth,
                Opacity = opacity,
            };
            label.Measure(new Size(labelWidth, height));
            var size = label.DesiredSize;
            var direction = this._spokes[axis];
            var x = endpoint.X - size.Width * (direction.X < -0.15 ? 1 : direction.X > 0.15 ? 0 : 0.5);
            var y = endpoint.Y - size.Height * (direction.Y < -0.85 ? 1 : direction.Y > 0.85 ? 0 : 0.5);
            Canvas.SetLeft(label, Math.Clamp(x, 0, Math.Max(0, width - size.Width)));
            Canvas.SetTop(label, Math.Clamp(y, 0, Math.Max(0, height - size.Height)));
            this._plot.Children.Add(label);
        }
    }

    private int SeriesAt(int axis, Point pointer)
    {
        var data = this._owner.EffectiveData!;
        var dimension = data.Axes[axis];
        var dx = pointer.X - this._center.X;
        var dy = pointer.Y - this._center.Y;
        var radius = Math.Sqrt(dx * dx + dy * dy);
        var closest = -1;
        var distance = double.PositiveInfinity;
        for (var index = 0; index < data.Series.Count; index++)
        {
            if (data.Series[index].Values[axis] is double value)
            {
                var delta = Math.Abs(this._radius * ChartScale.Normalize(value, dimension.Minimum, dimension.Maximum) - radius);
                if (delta < distance)
                {
                    distance = delta;
                    closest = index;
                }
            }
        }

        return closest;
    }

    private int HitTest(Point pointer)
    {
        var dx = pointer.X - this._center.X;
        var dy = pointer.Y - this._center.Y;
        if (this._spokes.Length == 0 || dx * dx + dy * dy > (this._radius + 10) * (this._radius + 10))
        {
            return -1;
        }

        return ((int)Math.Round((Math.Atan2(dx, -dy) + Math.Tau) * this._spokes.Length / Math.Tau)) % this._spokes.Length;
    }

    private ChartInspectionItem? ReadAxis(int index)
    {
        if (index < 0 || index >= this._spokes.Length || this._owner.EffectiveData is not { } data)
        {
            return null;
        }

        var axis = data.Axes[index];
        var rows = new ChartInspectionRow[data.Series.Count + 1];
        rows[0] = new(axis.Name);
        for (var series = 0; series < data.Series.Count; series++)
        {
            var item = data.Series[series];
            var value = item.Values[index] is double sample
                ? ChartInspectorPresenter.FormatValue(sample, axis.ValueFormat)
                : WinUIResourceStrings.Get("NoData");
            rows[series + 1] = new(WinUIResourceStrings.FormatDefault("LabelValueFormat", item.Name, value), this._seriesBrushes[series]);
        }

        return new ChartInspectionItem(this.Position(index, this._radius), rows);
    }

    private ChartDataPoint[] ReadContext(int index)
    {
        var data = this._owner.EffectiveData!;
        return data.Series.Select((_, seriesIndex) => ReadPoint(data, index, seriesIndex)).ToArray();
    }

    private static ChartDataPoint ReadPoint(SpiderChartData data, int index, int seriesIndex)
    {
        var series = data.Series[seriesIndex];
        return new ChartDataPoint(
            ChartDataPointKind.SpiderValue,
            new ChartContextValue(series.Name, series.Values[index], series, seriesIndex, index, Category: data.Axes[index].Name), index,
            series.Key, null);
    }

    private void Highlight(int index)
    {
        this._selection.Visibility = index >= 0 && index < this._spokes.Length ? Visibility.Visible : Visibility.Collapsed;
        if (this._selection.Visibility == Visibility.Visible)
        {
            var end = this.Position(index, this._radius);
            this._selection.X1 = this._center.X;
            this._selection.Y1 = this._center.Y;
            this._selection.X2 = end.X;
            this._selection.Y2 = end.Y;
        }
    }

    private Point Position(int axis, double radius)
    {
        return new(this._center.X + this._spokes[axis].X * radius, this._center.Y + this._spokes[axis].Y * radius);
    }

    private static PathFigure Segment(Point start, Point end)
    {
        return new() { StartPoint = start, IsFilled = false, Segments = [new LineSegment { Point = end }] };
    }

    private static PathFigure Polygon(Point[] points, bool filled)
    {
        var figure = new PathFigure { StartPoint = points[0], IsClosed = true, IsFilled = filled };
        for (var index = 1; index < points.Length; index++)
        {
            figure.Segments.Add(new LineSegment { Point = points[index] });
        }

        return figure;
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs args)
    {
        this.Render();
    }
}
