// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI.ViewManagement;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace JPSoftworks.DesktopToolkit.Charts;

internal sealed class RadialGaugePresenter
{
    private readonly RadialGauge _owner;
    private readonly Canvas _plot;
    private readonly FrameworkElement? _labels;
    private readonly TranslateTransform? _labelOffset;
    private readonly Path _track = CreatePath(PenLineCap.Round);
    private readonly Path _indicator = CreatePath(PenLineCap.Round);
    private readonly List<Path> _bandOutlines = [];
    private readonly Line _needleEdge = new() { StrokeThickness = 6, IsHitTestVisible = false };
    private readonly Line _needle = new() { StrokeThickness = 2, IsHitTestVisible = false };
    private readonly List<Path> _bands = [];
    private readonly List<BandMark> _bandMarks = [];
    private readonly ChartInspectorPresenter _inspector;
    private readonly AccessibilitySettings _accessibility;
    private Path? _indicatorOutline;
    private ChartPen? _indicatorOutlinePen;
    private Brush? _paletteIndicator;
    private int _highlightedSeries = -1;
    private SolidColorBrush? _activeBandBrush;
    private Point _center;
    private double _radius;
    private double _start;
    private double _sweep;
    private double _thickness;
    private double _hollowWidth;
    private double _bandRadius;
    private double _bandThickness;

    [WinRT.DynamicWindowsRuntimeCast(typeof(TranslateTransform))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    public RadialGaugePresenter(RadialGauge owner, Canvas plot, Popup? popup, FrameworkElement? labels, AccessibilitySettings accessibility)
    {
        this._owner = owner;
        this._accessibility = accessibility;
        this._plot = plot;
        if (labels?.RenderTransform is TranslateTransform offset)
        {
            this._labels = labels;
            this._labelOffset = offset;
            labels.SizeChanged += this.OnLabelsSizeChanged;
        }

        if (plot.Resources.TryGetValue("ChartGaugeIndicatorStyle", out var style) && style is Style indicatorStyle)
        {
            this._indicator.Style = indicatorStyle;
        }

        plot.Children.Add(this._track);
        plot.Children.Add(this._indicator);
        plot.Children.Add(this._needle);
        plot.SizeChanged += this.OnSizeChanged;
        this._inspector = new ChartInspectorPresenter(
            owner, plot, popup, () => this._bandMarks.Count + 1, this.HitTest, this.ReadItem, readContext: this.ReadContext,
            series: new(
                owner, () => owner.Bands.Count + 1, this.HighlightSeries, (hit, _) => hit == 0 ? 0 : this._bandMarks[hit - 1].Index + 1),
            markHitTest: this.HitTestMark);
    }

    public void Detach()
    {
        this._inspector.Detach();
        this._plot.SizeChanged -= this.OnSizeChanged;
        if (this._labels is not null)
        {
            this._labels.SizeChanged -= this.OnLabelsSizeChanged;
        }

        this._plot.Children.Remove(this._track);
        this.ClearIndicatorOutline();
        this._plot.Children.Remove(this._indicator);
        this._plot.Children.Remove(this._needleEdge);
        this._plot.Children.Remove(this._needle);
        this.ClearBands();
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        this.Render();
    }

    private void OnLabelsSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (this._owner.CenterLabels)
        {
            this.Render();
        }
    }

    public void Render()
    {
        this.ClearBands();
        var width = this._plot.ActualWidth;
        var height = this._plot.ActualHeight;
        var available = Math.Min(width / 2, height);
        var requested = this._owner.ArcThickness;
        this._thickness = double.IsFinite(requested) && requested > 0
            ? Math.Min(requested, available * 0.45)
            : Math.Min(14, available * 0.14);
        var inset = this._thickness / 2 + 4;
        this._start = this._owner.EffectiveStartAngle * (Math.PI / 180);
        this._sweep = this._owner.EffectiveSweepAngle * (Math.PI / 180);
        var centeredLabels = this._owner.CenterLabels ? this._labels : null;
        if (this._owner.UsesSemicircleLayout && centeredLabels is null)
        {
            this._radius = Math.Min(width / 2 - inset, height - 2 * inset);
            this._center = new Point(width / 2, (height + this._radius) / 2);
        }
        else
        {
            this.FitArc(width, height, inset, centeredLabels);
        }

        if (this._labelOffset is not null)
        {
            var position = this._owner.LabelPosition;
            var dx = position == ChartLabelPosition.Left ? -1 : position == ChartLabelPosition.Right ? 1 : 0;
            var dy = position == ChartLabelPosition.Above ? -1 : position == ChartLabelPosition.Below ? 1 : 0;
            var offset = Math.Max(0, this._radius - this._thickness / 2) / 3;
            this._labelOffset.X = centeredLabels is null
                ? 0
                : Math.Clamp(
                    this._center.X - centeredLabels.ActualWidth / 2 + dx * offset, 0, Math.Max(0, width - centeredLabels.ActualWidth));
            this._labelOffset.Y = centeredLabels is null
                ? 0
                : Math.Clamp(
                    this._center.Y - centeredLabels.ActualHeight / 2 + dy * offset, 0, Math.Max(0, height - centeredLabels.ActualHeight));
        }

        this._track.Stroke = this._owner.TrackBrush ?? this._owner.BorderBrush;
        this._hollowWidth = ChartPalette.GetHollowWidth(this._owner, this._accessibility.HighContrast);
        this._track.StrokeThickness = this._hollowWidth > 0 ? this._hollowWidth : this._thickness;
        this._track.Data = this._radius > 0 ? this.CreateArc(this._radius, 0, 1) : null;
        this._indicator.StrokeThickness = this._track.StrokeThickness;
        this.ClearIndicatorOutline();
        var outline = ChartPalette.GetOutline(this._owner, this._accessibility.HighContrast);
        var selected = ChartSelection.Outline(this._owner, 0, this._accessibility.HighContrast);
        if (selected is not null || outline.Brush is not null)
        {
            this._indicatorOutline = CreatePath(PenLineCap.Round);
            this._indicatorOutline.Stroke = selected ?? outline.Brush;
            this._indicatorOutlinePen = selected is null
                ? (ChartPalette.GetAppearance(this._owner)?.OutlinePen ?? ChartPen.Default) with { Thickness = outline.Width }
                : ChartSelection.Pen(this._owner, this._accessibility.HighContrast);

            this._plot.Children.Insert(this._plot.Children.IndexOf(this._indicator), this._indicatorOutline);
        }

        var indicatorStyle = ChartPalette.Resolve(this._owner, null);
        this._paletteIndicator = null;
        if (!this._accessibility.HighContrast && this._owner.IndicatorBrush is null)
        {
            this._paletteIndicator = indicatorStyle is { Fill: not null } or { FillColor: not null } or { Palette: not null }
                ? indicatorStyle.Fade(indicatorStyle.CreateBrush(ChartPalette.GetEffectiveColors(this._owner), 0, this._owner.ActualTheme))
                : ChartPalette.GetColors(this._owner)?.CreateBrush(0, this._owner.ActualTheme);
        }

        this._needle.Stroke = this._owner.Foreground;

        var onTrack = this._owner.BandPlacement == RadialGaugeBandPlacement.Track;
        this._bandThickness = onTrack ? this._thickness : Math.Min(6, this._thickness / 2);
        this._bandRadius = onTrack ? this._radius : this._radius - (this._thickness + this._bandThickness) / 2 - 5;
        if (this._bandRadius > 0 && this._owner.Maximum > this._owner.Minimum)
        {
            this.RenderBands();
        }

        this.UpdateValue();
        this.HighlightSeries(this._highlightedSeries);
        this._inspector.Refresh();
    }

    public void UpdateValue()
    {
        if (this._radius <= 0)
        {
            this._indicator.Data = null;
            this._plot.Children.Remove(this._needleEdge);
            this._needle.Visibility = Visibility.Collapsed;
            return;
        }

        var position = this.Normalize(this._owner.Value);
        var onTrack = this._owner.BandPlacement == RadialGaugeBandPlacement.Track && this._bands.Count > 0;
        var mode = this._owner.IndicatorMode;
        var progressRadius = onTrack ? this._radius - this._thickness / 2 - 5 : this._radius;
        var drawProgress = position > 0
                           && progressRadius > 0
                           && mode != RadialGaugeIndicatorMode.Needle
                           && (!onTrack || mode != RadialGaugeIndicatorMode.Auto);
        if (onTrack)
        {
            this._indicator.StrokeThickness = Math.Min(4, this._thickness);
        }

        if (this.GetIndicatorBrush() is { } brush)
        {
            this._indicator.Stroke = brush;
        }
        else
        {
            this._indicator.ClearValue(Shape.StrokeProperty);
        }

        this._indicator.Data = drawProgress ? this.CreateValueArc(progressRadius, 0, position) : null;
        this._needle.Stroke = this._owner.Foreground;
        this._needle.StrokeThickness = !drawProgress && this._indicatorOutline is not null ? 3 : 2;
        if (this._indicatorOutline is not null)
        {
            var arc = drawProgress ? this.CreateValueArc(progressRadius, 0, position) : null;
            ChartStrokeOutline.Apply(
                this._indicatorOutline, arc, this._indicator.StrokeThickness, this._indicatorOutlinePen, onTrack ? 1.5 : 2);
        }

        var extension = this._thickness / 2 + 2;
        var arcPosition = this.MapDirection(position);
        var inner = this.AtPosition(Math.Max(0, this._radius - extension), arcPosition);
        var outer = this.AtPosition(this._radius + extension, arcPosition);
        this._plot.Children.Remove(this._needleEdge);
        if (mode == RadialGaugeIndicatorMode.Progress)
        {
            this._needle.Visibility = Visibility.Collapsed;
            return;
        }

        if (onTrack && this._accessibility.HighContrast || !drawProgress && this._indicatorOutline is not null)
        {
            this._needleEdge.Stroke = this._accessibility.HighContrast
                ? new SolidColorBrush(new UISettings().UIElementColor(UIElementType.Window))
                : this._indicatorOutline!.Stroke;
            this._needleEdge.X1 = inner.X;
            this._needleEdge.Y1 = inner.Y;
            this._needleEdge.X2 = outer.X;
            this._needleEdge.Y2 = outer.Y;
            this._plot.Children.Insert(this._plot.Children.IndexOf(this._needle), this._needleEdge);
        }

        this._needle.X1 = inner.X;
        this._needle.Y1 = inner.Y;
        this._needle.X2 = outer.X;
        this._needle.Y2 = outer.Y;
        this._needle.Visibility = Visibility.Visible;
    }

    private void HighlightSeries(int index)
    {
        this._highlightedSeries = index;
        this._needleEdge.Opacity = this._needle.Opacity = this._indicator.Opacity = ChartSelection.Opacity(this._owner, 0, index);
        for (var band = 0; band < this._bands.Count; band++)
        {
            this._bands[band].Opacity = ChartSelection.Opacity(this._owner, this._bandMarks[band].Index + 1, index);
        }
    }

    private Brush? GetIndicatorBrush()
    {
        if (this._owner.IndicatorColorMode != GaugeIndicatorColorMode.ActiveBand
            || this._accessibility.HighContrast
            || this._owner.GetActiveBand() is not { } band)
        {
            return this._owner.IndicatorBrush ?? this._paletteIndicator ?? (this._indicator.Style is null ? this._owner.Foreground : null);
        }

        for (var index = 0; index < this._bandMarks.Count; index++)
        {
            if (this._bandMarks[index].Band == band)
            {
                return this._bands[index].Stroke;
            }
        }

        if (this._activeBandBrush?.Color != band.Color)
        {
            this._activeBandBrush = new SolidColorBrush(band.Color);
        }

        return this._activeBandBrush;
    }

    private void ClearIndicatorOutline()
    {
        if (this._indicatorOutline is not null)
        {
            this._plot.Children.Remove(this._indicatorOutline);
            this._indicatorOutline = null;
            this._indicatorOutlinePen = null;
        }
    }

    private void ClearBands()
    {
        foreach (var outline in this._bandOutlines)
        {
            this._plot.Children.Remove(outline);
        }

        this._bandOutlines.Clear();
        foreach (var path in this._bands)
        {
            this._plot.Children.Remove(path);
        }

        this._bands.Clear();
        this._bandMarks.Clear();
    }

    private void RenderBands()
    {
        var highContrast = this._accessibility.HighContrast;
        var palette = ChartPalette.GetAssignedColors(this._owner);
        var outline = ChartPalette.GetOutline(this._owner, highContrast);
        for (var index = 0; index < this._owner.Bands.Count; index++)
        {
            var band = this._owner.Bands[index];
            var start = this.Normalize(band.Minimum);
            var end = this.Normalize(band.Maximum);
            if (end <= start)
            {
                continue;
            }

            // Leave a small separation without consuming narrow bands.
            var gap = Math.Min(1 / (this._sweep * this._bandRadius), (end - start) / 4);
            var path = CreatePath(PenLineCap.Flat);
            var style = ChartPalette.Resolve(this._owner, band.Appearance);
            path.Stroke = highContrast ? this._owner.Foreground :
                style.Fill is { } fill ? fill.CreateBrush(style.Palette ?? palette, this._owner.ActualTheme) :
                style.FillColor is { } color ? new SolidColorBrush(color) :
                (style.Palette ?? palette)?.CreateBrush(
                    style.PaletteIndex ?? ChartPalette.Slot(this._owner, band.Key, index), this._owner.ActualTheme)
                ?? new SolidColorBrush(band.Color);
            if (!highContrast)
            {
                path.Stroke = style.Fade(path.Stroke);
            }

            path.StrokeThickness = this._hollowWidth > 0 ? Math.Min(this._hollowWidth, this._bandThickness / 3) : this._bandThickness;
            path.Data = this.CreateValueArc(this._bandRadius, start + gap, end - gap, band: true);
            if (highContrast && this._bands.Count % 2 != 0)
            {
                path.StrokeDashArray = new DoubleCollection { 2, 1.5 };
            }

            var selected = ChartSelection.Outline(this._owner, index + 1, highContrast);
            var pen = highContrast ? null : style.OutlinePen;
            if (selected is not null || outline.Brush is not null || pen is not null)
            {
                var border = CreatePath(PenLineCap.Flat);
                border.Stroke = selected
                                ?? pen?.Brush?.CreateBrush(style.Palette ?? palette, this._owner.ActualTheme)
                                ?? (pen?.Color is { } edge ? new SolidColorBrush(edge) : outline.Brush ?? this._owner.Foreground);
                var arc = this.CreateValueArc(this._bandRadius, start + gap, end - gap, band: true);
                var edgePen = selected is null ? pen : ChartSelection.Pen(this._owner, highContrast);
                var thickness = selected is not null ? 1.5 : outline.Width > 0 ? outline.Width : 1;
                ChartStrokeOutline.Apply(border, arc, path.StrokeThickness, edgePen, thickness);

                this._bandOutlines.Add(border);
                this._plot.Children.Insert(this._plot.Children.Count - 1, border);
            }

            this._bands.Add(path);
            this._bandMarks.Add(new BandMark(band, start + gap, end - gap, index));
            this._plot.Children.Insert(this._plot.Children.Count - 1, path);
        }
    }

    public void RefreshInspection()
    {
        this._inspector.Refresh();
    }

    // The full gauge body exposes the value for inspection and context menus.
    private int HitTest(Point point)
    {
        return this._radius > 0 && new Rect(0, 0, this._plot.ActualWidth, this._plot.ActualHeight).Contains(point)
            ? Math.Max(0, this.HitTestMark(point))
            : -1;
    }

    private int HitTestMark(Point point)
    {
        if (this._radius <= 0 || !new Rect(0, 0, this._plot.ActualWidth, this._plot.ActualHeight).Contains(point))
        {
            return -1;
        }

        var x = point.X - this._center.X;
        var y = point.Y - this._center.Y;
        var distance = Math.Sqrt(x * x + y * y);
        if (this._needle.Visibility == Visibility.Visible)
        {
            var needle = this.AtPosition(this._radius, this.MapDirection(this.Normalize(this._owner.Value)));
            if (Math.Abs(distance - this._radius) <= this._thickness / 2 + 3
                && distance > 0
                && Math.Abs(needle.X - this._center.X - x * this._radius / distance) <= 3
                && Math.Abs(needle.Y - this._center.Y - y * this._radius / distance) <= 3)
            {
                return 0;
            }
        }

        if (Math.Abs(distance - this._bandRadius) <= this._bandThickness / 2 + 3)
        {
            var arcPosition = this.OffsetFromStart(Math.Atan2(y, this._owner.IsMirrored ? -x : x)) / this._sweep;
            var position = this.MapDirection(arcPosition);
            var band = this._bandMarks.FindIndex(mark => position >= mark.Start && position <= mark.End);
            if (band >= 0)
            {
                return band + 1;
            }
        }

        var progressRadius = this._owner.BandPlacement == RadialGaugeBandPlacement.Track && this._bandMarks.Count > 0
            ? this._radius - this._thickness / 2 - 5
            : this._radius;
        if (this._indicator.Data is null || Math.Abs(distance - progressRadius) > this._indicator.StrokeThickness / 2 + 3)
        {
            return -1;
        }

        var angle = this.OffsetFromStart(Math.Atan2(y, this._owner.IsMirrored ? -x : x)) / this._sweep;
        return angle <= 1 && this.MapDirection(angle) <= this.Normalize(this._owner.Value) ? 0 : -1;
    }

    private ChartInspectionItem? ReadItem(int index)
    {
        if (this._radius <= 0)
        {
            return null;
        }

        if (index == 0)
        {
            var minimum = this._owner.FormatValue(this._owner.Minimum);
            var maximum = this._owner.FormatValue(this._owner.Maximum);
            var text = this._owner.DescribeIndicatorOrBand(0)!;
            return new ChartInspectionItem(
                this.AtPosition(this._radius, this.MapDirection(this.Normalize(this._owner.Value))),
                (ChartInspectionRow[])
                [new(text, this._indicator.Stroke), new(WinUIResourceStrings.FormatDefault("GaugeRangeFormat", minimum, maximum))]);
        }

        var mark = this._bandMarks[index - 1];
        return new ChartInspectionItem(
            this.AtPosition(this._bandRadius, this.MapDirection((mark.Start + mark.End) / 2)),
            this._owner.DescribeIndicatorOrBand(mark.Index + 1)!).WithSwatch(this._bands[index - 1].Stroke);
    }

    private ChartDataPoint[] ReadContext(int index)
    {
        if (index == 0)
        {
            return [this._owner.ValuePoint()];
        }

        var band = this._bandMarks[index - 1].Band;
        var label = string.IsNullOrWhiteSpace(band.Label) ? WinUIResourceStrings.Get("ThresholdLabel") : band.Label;
        return
        [
            new(ChartDataPointKind.GaugeBand, new ChartContextValue(label, null, band), this._bandMarks[index - 1].Index, null, band.Key)
        ];
    }

    private double Normalize(double value)
    {
        var minimum = this._owner.Minimum;
        var maximum = this._owner.Maximum;
        if (!double.IsFinite(minimum) || !double.IsFinite(maximum) || maximum <= minimum || double.IsNaN(value))
        {
            return 0;
        }

        var range = maximum - minimum;
        var bounded = Math.Clamp(value, minimum, maximum);
        return double.IsFinite(range) ? (bounded - minimum) / range : ((bounded / 2) - (minimum / 2)) / ((maximum / 2) - (minimum / 2));
    }

    private void FitArc(double width, double height, double inset, FrameworkElement? labels)
    {
        var left = 0d;
        var right = 0d;
        var top = 0d;
        var bottom = 0d;
        Include(this.UnitPoint(this._start));
        Include(this.UnitPoint(this._start + this._sweep));

        for (var quarter = 0; quarter < 4; quarter++)
        {
            var angle = quarter * (Math.PI / 2);
            if (this.OffsetFromStart(angle) <= this._sweep)
            {
                Include(this.UnitPoint(angle));
            }
        }

        var halfLabelWidth = labels is null ? 0 : Math.Min(width / 2, labels.ActualWidth / 2 + 4);
        var halfLabelHeight = labels is null ? 0 : Math.Min(height / 2, labels.ActualHeight / 2 + 4);
        this._radius = Math.Min(FitAxis(width, left, right, halfLabelWidth), FitAxis(height, top, bottom, halfLabelHeight));
        this._center = new Point(
            Math.Clamp((width - this._radius * (right + left)) / 2, halfLabelWidth, width - halfLabelWidth),
            Math.Clamp((height - this._radius * (bottom + top)) / 2, halfLabelHeight, height - halfLabelHeight));

        double FitAxis(double size, double min, double max, double labelHalf)
        {
            var available = Math.Max(0, size - 2 * inset);
            var radius = max > min ? available / (max - min) : available;
            var reach = Math.Max(-min, max);
            return labelHalf > 0 && reach > 0 ? Math.Min(radius, Math.Max(0, size - inset - labelHalf) / reach) : radius;
        }

        void Include(Point point)
        {
            left = Math.Min(left, point.X);
            right = Math.Max(right, point.X);
            top = Math.Min(top, point.Y);
            bottom = Math.Max(bottom, point.Y);
        }
    }

    private double OffsetFromStart(double angle)
    {
        var offset = (angle - this._start) % Math.Tau;
        return offset < 0 ? offset + Math.Tau : offset;
    }

    private Point UnitPoint(double angle)
    {
        return new((this._owner.IsMirrored ? -1 : 1) * Math.Cos(angle), Math.Sin(angle));
    }

    private Point AtPosition(double radius, double position)
    {
        var unit = this.UnitPoint(this._start + this._sweep * position);
        return new Point(this._center.X + radius * unit.X, this._center.Y + radius * unit.Y);
    }

    private double MapDirection(double position)
    {
        return this._owner.IsDirectionReversed ? 1 - position : position;
    }

    private PathGeometry CreateValueArc(double radius, double start, double end, bool band = false)
    {
        return this.CreateArc(radius, this.MapDirection(start), this.MapDirection(end), band);
    }

    private PathGeometry CreateArc(double radius, double start, double end, bool band = false)
    {
        var span = this._sweep * Math.Abs(end - start);
        var counterclockwise = this._owner.IsMirrored ^ (end < start);
        var full = span == Math.Tau;
        var half = band ? this._bandThickness / 2 : this._thickness / 2;
        var inset = this._hollowWidth > 0 ? Math.Min(radius * 0.95, half - Math.Min(half / 3, this._hollowWidth / 2)) : 0;
        var outer = radius + inset;
        var geometry = new PathGeometry();
        var figure = new PathFigure { StartPoint = this.AtPosition(outer, start), IsFilled = false, IsClosed = full || inset > 0 };
        geometry.Figures.Add(figure);
        AddArc(outer, end, counterclockwise);
        if (inset > 0)
        {
            var inner = radius - inset;
            if (full)
            {
                figure = new PathFigure { StartPoint = this.AtPosition(inner, end), IsClosed = true, IsFilled = false };
                geometry.Figures.Add(figure);
            }
            else
            {
                AddCap(this.AtPosition(inner, end));
            }

            AddArc(inner, start, !counterclockwise);
            if (!full)
            {
                AddCap(figure.StartPoint);
            }
        }

        return geometry;

        void AddArc(double r, double target, bool reverse)
        {
            if (span > Math.PI)
            {
                AddSegment(this.AtPosition(r, (start + end) / 2), r, reverse);
            }

            AddSegment(full ? figure.StartPoint : this.AtPosition(r, target), r, reverse);
        }

        void AddCap(Point point)
        {
            if (band)
            {
                figure.Segments.Add(new LineSegment { Point = point });
            }
            else
            {
                AddSegment(point, inset, counterclockwise);
            }
        }

        void AddSegment(Point endPoint, double r, bool reverse)
        {
            figure.Segments.Add(
                new ArcSegment
                {
                    Point = endPoint,
                    Size = new Size(r, r),
                    SweepDirection = reverse ? SweepDirection.Counterclockwise : SweepDirection.Clockwise,
                });
        }
    }

    private static Path CreatePath(PenLineCap cap)
    {
        return new()
        {
            Stretch = Stretch.None, StrokeStartLineCap = cap, StrokeEndLineCap = cap, IsHitTestVisible = false,
        };
    }

    private readonly record struct BandMark(RadialGaugeBand Band, double Start, double End, int Index);
}
