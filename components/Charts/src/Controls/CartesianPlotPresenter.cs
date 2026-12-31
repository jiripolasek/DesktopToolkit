// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Charts;

internal sealed class CartesianPlotPresenter(Control owner, Canvas plot, Panel? legend, ChartLegendSwatch swatch = ChartLegendSwatch.Line)
{
    private readonly Control _owner = owner;
    private readonly Canvas _plot = plot;
    private readonly Panel? _legend = legend;
    private readonly ChartLegendHighlight _highlight = new() { Owner = owner };
    private ChartLegendHost? _legendHost;
    private AxisVisuals? _panAxes;

    private struct TickLabel(TextBlock element, string text, double opacity)
    {
        public TextBlock Element { get; } = element;
        public string Text = text;
        public Size Size;
        public double Opacity = opacity;
        public double Width = double.NaN;
        public double Left;
        public double Top;
        public TextAlignment Alignment;
        public bool Placed;
        private bool _hidden;

        public void SetHidden(bool hidden)
        {
            if (this.Placed && this._hidden != hidden)
            {
                this.Element.Visibility = hidden ? Visibility.Collapsed : Visibility.Visible;
                this._hidden = hidden;
            }
        }
    }

    private readonly record struct Guide(Line Element, double X1, double Y1, double X2, double Y2, bool Hidden = false);

    private sealed class AxisVisuals
    {
        public List<Guide> Guides { get; } = [];
        public bool Reusing;
        public TickLabel[] Labels = [];
        public int GuideIndex;
        public Dictionary<string, Size> Sizes { get; } = new(StringComparer.Ordinal);
    }

    public void HighlightSeries(int index)
    {
        this._highlight.Select(index);
    }

    internal double SeriesOpacity(int index) => this._highlight.GetOpacity(index);

    public void ClearSeriesVisuals()
    {
        this._panAxes = null;
        this._highlight.ClearMarks();
    }

    public void TrackSeriesVisual(UIElement visual, int index)
    {
        this._highlight.Add(visual, index);
    }

    public CartesianPlotLayout? DrawAxes(
        ChartScale xScale,
        ChartScale yScale,
        Func<double, string> formatX,
        Func<double, string> formatY,
        bool showGrid,
        ChartAxisOptions? xOptions,
        ChartAxisOptions? yOptions,
        bool highContrast,
        Rect? panBounds = null, bool reuse = false, bool retain = false, ChartScale? yExtent = null,
        Action? deferYLabelResize = null)
    {
        if (!reuse)
        {
            this._panAxes = retain ? new AxisVisuals() : null;
        }
        else if (this._panAxes is { } axes)
        {
            axes.Reusing = true;
            axes.GuideIndex = 0;
        }

        var width = this._plot.ActualWidth;
        var height = this._plot.ActualHeight;
        var presentation = ChartAxisAppearance.GetPresentation(this._owner);
        var showLabels = presentation != ChartAxisPresentation.Hidden;
        var showLines = presentation == ChartAxisPresentation.Standard;
        var xCount = !showLabels || xOptions?.ShowLabels == false ? 0 : xScale.TickSpan.Length;
        var yCount = !showLabels || yOptions?.ShowLabels == false ? 0 : yScale.TickSpan.Length;
        var count = xCount + yCount;
        var retained = this._panAxes;
        if (retained is not null && count > retained.Labels.Length)
        {
            Array.Resize(ref retained.Labels, count);
        }

        Span<TickLabel> labels = retained?.Labels ?? (count == 0 ? Array.Empty<TickLabel>() : new TickLabel[count]);
        var xLabels = labels[..xCount];
        var yLabels = labels.Slice(xCount, yCount);
        for (var i = 0; i < xCount; i++)
        {
            this.MeasureLabel(formatX(xScale.TickSpan[i]), xOptions, retained, ref xLabels[i]);
        }

        for (var i = 0; i < yCount; i++)
        {
            var y = yScale.TickSpan[i];
            this.MeasureLabel(yOptions?.TickFormatter?.Invoke(y) ?? formatY(y), yOptions, retained, ref yLabels[i]);
        }

        var showXGrid = showLines && (xOptions?.ShowGridLines ?? showGrid);
        var showYGrid = showLines && (yOptions?.ShowGridLines ?? showGrid);
        var showXAxis = showLines && xOptions?.ShowAxisLine != false;
        var showYAxis = showLines && yOptions?.ShowAxisLine != false;
        if (!showXGrid && !showYGrid && !showXAxis && !showYAxis && xLabels.Length == 0 && yLabels.Length == 0)
        {
            return new CartesianPlotLayout(new Rect(0, 0, width, height), xScale, yScale);
        }

        var xSize = LabelSize(xLabels);
        var ySize = LabelSize(yLabels);
        var labelHeight = Math.Max(xSize.Height, ySize.Height);
        var xLabelWidth = Math.Min(width * 0.3, xSize.Width);
        var yLimit = width * 0.23;
        var yLabelWidth = Math.Min(yLimit, ySize.Width);
        var gutter = yCount > 0 ? yLabelWidth + 8 : 2;
        if (yCount >= 2 && panBounds is null && yExtent is not null && yOptions?.TickFormatter is null
            && yScale.Maximum - yScale.Minimum < yExtent.Maximum - yExtent.Minimum)
        {
            gutter = Math.Max(gutter, this.MeasurePanLabels(yScale, yExtent, formatY, yLimit) + 8);
        }

        // Custom formatters only see visible ticks. Expand the gutter after the pan settles.
        if (panBounds is { } previous && yExtent is not null && yOptions?.TickFormatter is not null
            && gutter > previous.Left && gutter < previous.Right)
        {
            if (deferYLabelResize is not null)
            {
                deferYLabelResize();
            }
            else
            {
                panBounds = new Rect(gutter, previous.Top, previous.Right - gutter, previous.Height);
            }
        }

        var left = Math.Max(gutter, xLabelWidth / 2 + 2);
        var right = width - xLabelWidth / 2 - 2;
        var top = labelHeight / 2 + 2;
        var bottom = height - (xLabels.Length > 0 ? labelHeight + 8 : 2);
        if (right <= left || bottom <= top)
        {
            return null;
        }

        var layout = new CartesianPlotLayout(panBounds ?? new Rect(left, top, right - left, bottom - top), xScale, yScale);
        this.DrawAxes(
            layout, xLabels, yLabels, xLabelWidth, yLabelWidth, labelHeight, showXGrid, showYGrid, showXAxis, showYAxis, highContrast,
            panBounds.HasValue, width);
        if (reuse && retained is not null)
        {
            for (var i = retained.GuideIndex; i < retained.Guides.Count; i++)
            {
                var guide = retained.Guides[i];
                if (!guide.Hidden)
                {
                    guide.Element.Visibility = Visibility.Collapsed;
                    retained.Guides[i] = guide with { Hidden = true };
                }
            }

            for (var i = count; i < retained.Labels.Length; i++)
            {
                retained.Labels[i].SetHidden(true);
            }
        }

        return layout;
    }

    private double MeasurePanLabels(ChartScale scale, ChartScale extent, Func<double, string> format, double limit)
    {
        // Check the outer ticks and their neighbors, which may have more decimal places.
        var step = scale.TickSpan[1] - scale.TickSpan[0];
        var first = Math.Ceiling(extent.Minimum / step);
        var last = Math.Floor(extent.Maximum / step);
        var label = this.CreateLabel(string.Empty);
        var width = 0d;
        foreach (var index in (ReadOnlySpan<double>)[first, first + 1, last - 1, last])
        {
            var value = index * step;
            if (extent.Contains(value))
            {
                var text = format(value);
                // Rounding adjacent ticks to the same exponent can hide a longer mantissa.
                if (text == label.Text && text.AsSpan().ContainsAny('E', 'e'))
                {
                    return limit;
                }

                label.Text = text;
                label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                width = Math.Max(width, Math.Ceiling(label.DesiredSize.Width) + 1);
            }
        }

        return Math.Min(width, limit);
    }

    private static Size LabelSize(ReadOnlySpan<TickLabel> labels)
    {
        double width = 0, height = 0;
        foreach (ref readonly var label in labels)
        {
            width = Math.Max(width, GetTickLabelWidth(label));
            height = Math.Max(height, label.Size.Height);
        }

        return new Size(width, height);
    }

    private static double GetTickLabelWidth(in TickLabel label)
    {
        return Math.Ceiling(label.Size.Width) + 1;
    }

    private void DrawAxes(
        CartesianPlotLayout layout,
        Span<TickLabel> xLabels,
        Span<TickLabel> yLabels,
        double xWidth,
        double yWidth,
        double labelHeight,
        bool showXGrid,
        bool showYGrid,
        bool showXAxis,
        bool showYAxis,
        bool highContrast,
        bool panning,
        double plotWidth)
    {
        var bounds = layout.Bounds;
        var gridBrush = ChartAxisAppearance.GetGridLineBrush(this._owner) ?? this._owner.BorderBrush;
        var gridPen = highContrast ? null : ChartAxisAppearance.GetGridLinePen(this._owner);
        var axisPen = highContrast ? null : ChartAxisAppearance.GetLinePen(this._owner);
        gridBrush = gridPen?.GetBrush(this._owner, gridBrush) ?? gridBrush;
        if (showXGrid)
        {
            foreach (var x in layout.X.TickSpan)
            {
                var coordinate = layout.MapX(x);
                this.AddGuide(coordinate, bounds.Top, coordinate, bounds.Bottom, gridBrush, gridPen);
            }
        }

        if (showYGrid)
        {
            foreach (var y in layout.Y.TickSpan)
            {
                var coordinate = layout.MapY(y);
                this.AddGuide(bounds.Left, coordinate, bounds.Right, coordinate, gridBrush, gridPen);
            }
        }

        var axisBrush = ChartAxisAppearance.GetLineBrush(this._owner) ?? this._owner.Foreground;
        axisBrush = axisPen?.GetBrush(this._owner, axisBrush) ?? axisBrush;
        if (showYAxis)
        {
            this.AddGuide(bounds.Left, bounds.Top, bounds.Left, bounds.Bottom, axisBrush, axisPen, axis: true);
        }

        if (showXAxis)
        {
            this.AddGuide(bounds.Left, bounds.Bottom, bounds.Right, bounds.Bottom, axisBrush, axisPen, axis: true);
        }

        var lastX = double.NegativeInfinity;
        for (var index = 0; index < xLabels.Length; index++)
        {
            ref var label = ref xLabels[index];
            var width = Math.Min(xWidth, GetTickLabelWidth(label));
            var start = layout.MapX(layout.X.TickSpan[index]) - width / 2;
            if (panning)
            {
                start = Math.Clamp(start, 0, Math.Max(0, plotWidth - width - 2));
            }

            if (start >= lastX)
            {
                this.PlaceLabel(ref label, start, bounds.Bottom + 5, width, TextAlignment.Center);
                lastX = start + width + 6;
            }
            else if (panning)
            {
                label.SetHidden(true);
            }
        }

        var lastY = double.PositiveInfinity;
        for (var index = 0; index < yLabels.Length; index++)
        {
            var y = layout.MapY(layout.Y.TickSpan[index]);
            if (lastY - y >= labelHeight + 2)
            {
                var width = panning ? Math.Min(yWidth, Math.Max(0, bounds.Left - 2)) : yWidth;
                var x = bounds.Left - width - 8;
                this.PlaceLabel(ref yLabels[index], panning ? Math.Max(0, x) : x, y - labelHeight / 2, width, TextAlignment.Right);
                lastY = y;
            }
            else if (panning)
            {
                yLabels[index].SetHidden(true);
            }
        }
    }

    private void AddGuide(double x1, double y1, double x2, double y2, Brush brush, ChartPen? pen, bool axis = false)
    {
        if (this._panAxes is { Reusing: true } axes)
        {
            // The plot bounds and axis lines stay fixed throughout a pan.
            if (axis)
            {
                return;
            }

            var slot = axes.GuideIndex++;
            if (slot < axes.Guides.Count)
            {
                var previous = axes.Guides[slot];
                var line = previous.Element;
                if (previous.Hidden)
                {
                    line.Visibility = Visibility.Visible;
                }

                if (previous.X1 != x1)
                {
                    line.X1 = x1;
                }

                if (previous.Y1 != y1)
                {
                    line.Y1 = y1;
                }

                if (previous.X2 != x2)
                {
                    line.X2 = x2;
                }

                if (previous.Y2 != y2)
                {
                    line.Y2 = y2;
                }

                axes.Guides[slot] = new Guide(line, x1, y1, x2, y2);
                return;
            }
        }

        var guide = new Line
        {
            X1 = x1,
            Y1 = y1,
            X2 = x2,
            Y2 = y2,
            Stroke = brush,
            StrokeThickness = pen?.Thickness ?? 1,
            Opacity = pen?.Brush is null && pen?.Color is null ? 0.65 : 1,
            IsHitTestVisible = false,
        };
        pen?.ApplyPattern(guide);
        if (!axis)
        {
            this._panAxes?.Guides.Add(new Guide(guide, x1, y1, x2, y2));
        }

        if (this._panAxes is { Reusing: true })
        {
            this._plot.Children.Insert(0, guide);
        }
        else
        {
            this._plot.Children.Add(guide);
        }
    }

    public void DrawReferenceLines(
        CartesianPlotLayout layout,
        ChartAxisOptions? xOptions,
        ChartAxisOptions? yOptions,
        bool highContrast,
        long? timeOriginTicks = null)
    {
        var foreground = this._owner.Foreground;
        ChartReferenceLineRenderer.Draw(
            this._owner, this._plot, layout.Bounds, layout.Y, yOptions?.ReferenceLines, false, foreground, this._owner.FontFamily,
            highContrast);
        ChartReferenceLineRenderer.Draw(
            this._owner, this._plot, layout.Bounds, layout.X, xOptions?.ReferenceLines, true, foreground, this._owner.FontFamily,
            highContrast, timeOriginTicks);
    }

    public void RebuildLegend(
        string[]? names,
        Brush[] brushes,
        bool showLegend,
        Func<int, string?>? value = null,
        ChartPen[]? pens = null,
        ChartAppearance[]? markerStyles = null,
        bool highContrast = false,
        Func<int, Brush?>? markerStroke = null)
    {
        var entries = new ChartLegendEntry[names?.Length ?? 0];
        for (var index = 0; index < entries.Length; index++)
        {
            entries[index] = new(
                names![index], brushes[index], value?.Invoke(index), Pen: pens?[index],
                Marker: markerStyles?[index].GetMarker(
                    ChartPalette.GetEffectiveColors(this._owner), this._owner.ActualTheme, highContrast));
            if (!highContrast && markerStroke is not null && markerStyles is not null)
            {
                entries[index] = entries[index].WithPaint(this._owner, markerStyles[index], markerStroke(index));
            }
        }

        ChartLegendSource.For(this._owner).Update(swatch, entries, this._highlight.Select);
        if (this._legend is not null)
        {
            this._legendHost ??= new ChartLegendHost(this._owner, this._legend);
            this._legendHost.Update(showLegend);
        }
    }

    private TextBlock CreateLabel(string text)
    {
        return new()
        {
            Text = text,
            Foreground = this._owner.Foreground,
            FontFamily = this._owner.FontFamily,
            FontSize = this._owner.FontSize,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
        };
    }

    private void MeasureLabel(string text, ChartAxisOptions? options, AxisVisuals? axes, ref TickLabel tick)
    {
        var opacity = options?.LabelOpacity ?? 1;
        TextBlock label;
        if (axes is not null && tick.Element is not null)
        {
            label = tick.Element;
            if (tick.Opacity != opacity)
            {
                label.Opacity = opacity;
                tick.Opacity = opacity;
            }

            if (tick.Text == text)
            {
                return;
            }

            label.Text = text;
            tick.Text = text;
            if (axes.Sizes.TryGetValue(text, out var cached))
            {
                tick.Size = cached;
                return;
            }

            // Collapsed labels cannot report the natural size of a new string.
            tick.SetHidden(false);
            if (!double.IsNaN(tick.Width))
            {
                label.Width = double.NaN;
                tick.Width = double.NaN;
            }
        }
        else
        {
            label = this.CreateLabel(text);
            label.Foreground = ChartAxisAppearance.GetLabelBrush(this._owner) ?? this._owner.Foreground;
            label.Opacity = opacity;
            label.IsHitTestVisible = false;
            tick = new TickLabel(label, text, opacity);
        }

        label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        tick.Size = label.DesiredSize;
        // Bound retained text even during a long sweep with a custom numeric format.
        if (axes is not null && axes.Sizes.Count < 256 && text.Length <= 64)
        {
            axes.Sizes[text] = tick.Size;
        }
    }

    private void PlaceLabel(ref TickLabel tick, double x, double y, double width, TextAlignment alignment)
    {
        var label = tick.Element;
        tick.SetHidden(false);
        if (tick.Width != width)
        {
            label.Width = width;
            tick.Width = width;
        }

        if (!tick.Placed || tick.Alignment != alignment)
        {
            label.TextAlignment = alignment;
            tick.Alignment = alignment;
        }

        if (!tick.Placed || tick.Left != x)
        {
            Canvas.SetLeft(label, x);
            tick.Left = x;
        }

        if (!tick.Placed || tick.Top != y)
        {
            Canvas.SetTop(label, y);
            tick.Top = y;
        }

        if (!tick.Placed)
        {
            this._plot.Children.Add(label);
            tick.Placed = true;
        }
    }
}

internal readonly record struct CartesianPlotLayout(Rect Bounds, ChartScale X, ChartScale Y)
{
    public double MapX(double x)
    {
        return this.Bounds.Left + this.X.Project(x) * this.Bounds.Width;
    }

    public double MapY(double y)
    {
        return this.Bounds.Bottom - this.Y.Project(y) * this.Bounds.Height;
    }
}
