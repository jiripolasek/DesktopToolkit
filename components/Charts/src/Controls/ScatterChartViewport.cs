// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.Foundation.Metadata;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Determines the purpose of a pointer drag on a scatter plot.</summary>
public enum ScatterChartDragMode
{
    /// <summary>Leave pointer drags to the host.</summary>
    None,

    /// <summary>Zoom to the rectangle.</summary>
    Zoom,

    /// <summary>Commit markers whose centers fall inside the rectangle.</summary>
    Select,
}

/// <summary>Numeric limits of a scatter plot viewport.</summary>
[CreateFromString(MethodName = nameof(Parse))]
[WinRT.GeneratedBindableCustomProperty]
public sealed partial record ScatterChartViewport
{
    /// <summary>Gets the left coordinate.</summary>
    public double MinimumX { get; }

    /// <summary>Gets the right coordinate.</summary>
    public double MaximumX { get; }

    /// <summary>Gets the lower coordinate.</summary>
    public double MinimumY { get; }

    /// <summary>Gets the upper coordinate.</summary>
    public double MaximumY { get; }

    /// <summary>Creates a viewport with increasing finite bounds.</summary>
    public ScatterChartViewport(double minimumX, double maximumX, double minimumY, double maximumY)
    {
        if (!double.IsFinite(minimumX))
        {
            throw new ArgumentOutOfRangeException(nameof(minimumX));
        }

        if (!double.IsFinite(maximumX) || minimumX >= maximumX)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumX));
        }

        if (!double.IsFinite(minimumY))
        {
            throw new ArgumentOutOfRangeException(nameof(minimumY));
        }

        if (!double.IsFinite(maximumY) || minimumY >= maximumY)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumY));
        }

        (this.MinimumX, this.MaximumX, this.MinimumY, this.MaximumY) = (minimumX, maximumX, minimumY, maximumY);
    }

    /// <summary>Parses the visible X and Y ranges of a scatter chart.</summary>
    /// <param name="text">Four comma-separated invariant numbers in the order MinimumX, MaximumX, MinimumY, MaximumY.</param>
    /// <returns>A viewport with finite, increasing bounds on each axis.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    /// <exception cref="FormatException">The bounds are missing, invalid or not increasing on either axis.</exception>
    public static ScatterChartViewport Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Split(',', StringSplitOptions.TrimEntries) is [var minimumX, var maximumX, var minimumY, var maximumY]
            && ChartValueParser.NumericBounds(minimumX, maximumX) is { } x
            && ChartValueParser.NumericBounds(minimumY, maximumY) is { } y)
        {
            return new ScatterChartViewport(x.Minimum, x.Maximum, y.Minimum, y.Maximum);
        }

        throw new FormatException(
            "Supply four comma-separated numbers (MinimumX, MaximumX, MinimumY, MaximumY) with increasing bounds on each axis.");
    }
}

public sealed partial class ScatterChart
{
    /// <summary>Raised after the visible bounds change, including navigation and reset.</summary>
    public event EventHandler? ViewportChanged;

    private static readonly PropertyChangedEventArgs VisibleViewportChangedArgs = new(nameof(VisibleViewport));

    /// <summary>Identifies the requested numeric bounds.</summary>
    public static readonly DependencyProperty ViewportProperty = DependencyProperty.Register(
        nameof(Viewport), typeof(ScatterChartViewport), typeof(ScatterChart),
        new PropertyMetadata(null, static (sender, args) => ((ScatterChart)sender).ApplyViewport((ScatterChartViewport?)args.NewValue)));

    /// <summary>Identifies the pointer drag action.</summary>
    public static readonly DependencyProperty DragModeProperty = DependencyProperty.Register(
        nameof(DragMode), typeof(ScatterChartDragMode), typeof(ScatterChart),
        new PropertyMetadata(ScatterChartDragMode.None, OnChartPropertyChanged));

    /// <summary>Gets or sets the requested bounds. Navigation leaves this property and its binding intact.</summary>
    public ScatterChartViewport? Viewport
    {
        get => (ScatterChartViewport?)this.GetValue(ViewportProperty);
        set
        {
            if (this.Viewport == value)
            {
                this.ApplyViewport(value);
            }
            else
            {
                this.SetValue(ViewportProperty, value);
            }
        }
    }

    /// <summary>Gets the visible bounds, or null when the chart fits its configured axes and data.</summary>
    public ScatterChartViewport? VisibleViewport { get; private set; }

    /// <summary>Gets or sets the drag action. Selection requires DataPoint and Multiple or Extended selection.</summary>
    public ScatterChartDragMode DragMode
    {
        get => (ScatterChartDragMode)this.GetValue(DragModeProperty);
        set => this.SetValue(DragModeProperty, value);
    }

    /// <summary>Fits the configured axes and data without replacing the requested viewport.</summary>
    public void ResetViewport()
    {
        this.ApplyViewport(null);
    }

    /// <summary>Zooms both axes around a relative position measured from the left and bottom.</summary>
    /// <param name="factor">A positive finite factor. Values greater than one zoom in.</param>
    /// <param name="anchorX">The horizontal anchor, from zero at the left to one at the right.</param>
    /// <param name="anchorY">The vertical anchor, from zero at the bottom to one at the top.</param>
    /// <returns>Whether the viewport changed.</returns>
    public bool ZoomBy(double factor, double anchorX = 0.5, double anchorY = 0.5)
    {
        if (!double.IsFinite(factor) || factor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(factor));
        }

        if (!double.IsFinite(anchorX) || anchorX is < 0 or > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(anchorX));
        }

        if (!double.IsFinite(anchorY) || anchorY is < 0 or > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(anchorY));
        }

        return factor != 1 && this.Navigate(factor, anchorX, anchorY, 0, 0);
    }

    /// <summary>Pans by fractions of the visible width and height. Positive values move toward larger coordinates.</summary>
    /// <returns>Whether the viewport changed.</returns>
    public bool PanBy(double fractionX, double fractionY)
    {
        if (!double.IsFinite(fractionX))
        {
            throw new ArgumentOutOfRangeException(nameof(fractionX));
        }

        if (!double.IsFinite(fractionY))
        {
            throw new ArgumentOutOfRangeException(nameof(fractionY));
        }

        return (fractionX != 0 || fractionY != 0) && this.Navigate(1, 0, 0, fractionX, fractionY);
    }

    internal bool ApplyViewport(ScatterChartViewport? viewport, bool navigate = true)
    {
        if (this.VisibleViewport == viewport)
        {
            return false;
        }

        this.VisibleViewport = viewport;
        this._presenter?.Render(keepDrag: false, navigate: navigate);
        this.NotifyPropertyChanged(VisibleViewportChangedArgs);
        this.ViewportChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private bool Navigate(double factor, double anchorX, double anchorY, double shiftX, double shiftY)
    {
        if (this.EffectiveData is not { } data
            || (this._presenter?.Extent ?? this.GetScales(data, this.ActualWidth, this.ActualHeight, out _, out _)) is not { } extent)
        {
            return false;
        }

        var current = this.VisibleViewport;
        var (left, right) = Move(extent.X, current?.MinimumX, current?.MaximumX, anchorX, shiftX);
        var (bottom, top) = Move(extent.Y, current?.MinimumY, current?.MaximumY, anchorY, shiftY);
        if (left >= right || bottom >= top)
        {
            return false;
        }

        var fit = left == extent.X.Minimum && right == extent.X.Maximum && bottom == extent.Y.Minimum && top == extent.Y.Maximum;
        return this.ApplyViewport(fit ? null : new ScatterChartViewport(left, right, bottom, top));

        (double, double) Move(ChartScale scale, double? minimum, double? maximum, double anchor, double shift)
        {
            if (factor == 1 && shift == 0 && minimum.HasValue && maximum.HasValue)
            {
                return (minimum.Value, maximum.Value);
            }

            // Measure the requested window before clipping it, halving only ranges that overflow.
            var first = minimum ?? scale.Minimum;
            var last = maximum ?? scale.Maximum;
            var divisor = double.IsFinite(last - first) && double.IsFinite(scale.Maximum - scale.Minimum) ? 1d : 2d;
            var lower = scale.Minimum / divisor;
            var upper = scale.Maximum / divisor;
            var start = first / divisor;
            var end = last / divisor;
            var span = end - start;
            var size = span / factor;
            if (size >= upper - lower)
            {
                return (scale.Minimum, scale.Maximum);
            }

            if (factor == 1)
            {
                start = Math.FusedMultiplyAdd(span, shift, start);
                end = Math.FusedMultiplyAdd(span, shift, end);
            }
            else
            {
                var pivot = ChartScale.Interpolate(start, end, anchor);
                start = pivot - size * anchor;
                end = pivot + size * (1 - anchor);
            }

            if (start < lower)
            {
                return (scale.Minimum, (lower + size) * divisor);
            }

            return end > upper ? ((upper - size) * divisor, scale.Maximum) : (start * divisor, end * divisor);
        }
    }

    internal (ChartScale X, ChartScale Y)? GetScales(ScatterChartData data, double width, double height,
        out double markerReach, out ChartAppearance?[][]? rules, ChartAppearanceSelector? selector = null)
    {
        var xOptions = this.EffectiveXAxis;
        var yOptions = this.EffectiveYAxis;
        rules = selector is null ? null : new ChartAppearance?[data.Series.Count][];
        var size = this.MarkerSize;
        var defaultSize = double.IsFinite(size) ? Math.Clamp(size, 1, 48) : 8;
        var outline = this.OutlineThickness;
        var defaultStroke = outline is > 0 and <= float.MaxValue ? outline : 0;
        var diameter = 0d;
        var maxStroke = defaultStroke;
        var xMin = double.PositiveInfinity;
        var xMax = double.NegativeInfinity;
        var yMin = double.PositiveInfinity;
        var yMax = double.NegativeInfinity;
        for (var index = 0; index < data.Series.Count; index++)
        {
            if (!ChartSeriesVisibility.IsNotHidden(this, index))
            {
                continue;
            }

            var series = data.Series[index];
            var style = ChartAppearance.MarkerStyle(this, series.Appearance, series.Marker);
            var seriesSize = style.MarkerSize ?? defaultSize;
            var stroke = style.OutlineWidth ?? defaultStroke;
            maxStroke = Math.Max(maxStroke, stroke);
            if (style.Marker is not { IsVisible: false })
            {
                diameter = Math.Max(diameter, seriesSize + stroke);
            }

            var points = series.PointSpan;
            // Share the selector result with this draw, including null overrides.
            if (rules is not null)
            {
                rules[index] = new ChartAppearance?[points.Length];
            }

            for (var i = 0; i < points.Length; i++)
            {
                if (!series.IsMissing(i))
                {
                    ref readonly var point = ref points[i];
                    var local = point.Appearance;
                    ChartAppearance? rule = null;
                    if (selector is not null)
                    {
                        rule = selector(new ChartContextValue(series.Name, point.Y, point, index, X: point.X));
                        rules![index][i] = rule;
                    }

                    if ((local is not null || rule is not null)
                        && (local?.Marker ?? rule?.Marker ?? style.Marker) is not { IsVisible: false })
                    {
                        var pointSize = local?.Marker?.Size ?? local?.MarkerSize
                                        ?? rule?.Marker?.Size ?? rule?.MarkerSize ?? seriesSize;
                        var pointStroke = local?.Marker?.OutlinePen?.Thickness ?? local?.OutlineWidth
                                          ?? rule?.Marker?.OutlinePen?.Thickness ?? rule?.OutlineWidth ?? stroke;
                        maxStroke = Math.Max(maxStroke, pointStroke);
                        diameter = Math.Max(diameter, pointSize + pointStroke);
                    }

                    xMin = Math.Min(xMin, point.X);
                    xMax = Math.Max(xMax, point.X);
                    yMin = Math.Min(yMin, point.Y);
                    yMax = Math.Max(yMax, point.Y);
                }
            }
        }

        // A selector can change marker size while panning. Stroke width has no small fixed limit.
        markerReach = (selector is null ? diameter : 48 + maxStroke) / 2;
        if (!double.IsFinite(xMin))
        {
            return null;
        }

        // Allow for the capped label gutters before the axes are measured.
        var labels = this.AxisPresentation != ChartAxisPresentation.Hidden;
        var xLabels = labels && xOptions?.ShowLabels != false;
        var yLabels = labels && yOptions?.ShowLabels != false;
        var xInset = xLabels ? width * 0.15 + 2 : 2;
        var yInset = yLabels ? width * 0.23 + 8 : 2;
        var plotWidth = width - Math.Max(xInset, yInset) - xInset;
        var plotHeight = height - (xLabels ? 3 * this.FontSize + 10 : yLabels ? this.FontSize + 4 : 4);
        return (ChartScale.ForScatter(xMin, xMax, (int)Math.Clamp(width / 88, 2, 7), xOptions, diameter / 2, plotWidth),
            ChartScale.ForScatter(yMin, yMax, (int)Math.Clamp(height / 38, 2, 6), yOptions, diameter / 2, plotHeight));
    }
}

internal sealed partial class ScatterChartPresenter
{
    private readonly Rectangle _rectangle = new() { StrokeThickness = 1.5, IsHitTestVisible = false };

    private CartesianPlotLayout? _layout;
    private Pointer? _pointer;
    private Point _origin;

    internal (ChartScale X, ChartScale Y)? Extent { get; private set; }

    private bool CanSelectRectangle => this._owner.IsEnabled
                                       && ChartSelection.EffectiveUnit(this._owner) == ChartSelectionUnit.DataPoint
                                       && ChartSelection.GetMode(this._owner) is ListViewSelectionMode.Multiple
                                           or ListViewSelectionMode.Extended;

    private void AttachDrag()
    {
        this._plot.PointerPressed += this.StartDrag;
        this._plot.PointerMoved += this.UpdateDrag;
        this._plot.PointerReleased += this.FinishDrag;
        this._plot.PointerCanceled += this.LostDrag;
        this._plot.PointerCaptureLost += this.LostDrag;
        this._owner.PreviewKeyDown += this.CancelKey;
    }

    private void DetachDrag()
    {
        this.CancelDrag();
        this._plot.PointerPressed -= this.StartDrag;
        this._plot.PointerMoved -= this.UpdateDrag;
        this._plot.PointerReleased -= this.FinishDrag;
        this._plot.PointerCanceled -= this.LostDrag;
        this._plot.PointerCaptureLost -= this.LostDrag;
        this._owner.PreviewKeyDown -= this.CancelKey;
    }

    private void CancelKey(object sender, KeyRoutedEventArgs args)
    {
        if (args.Key == VirtualKey.Escape && this._pointer is not null)
        {
            this.CancelDrag();
            args.Handled = true;
        }
    }

    private void StartDrag(object sender, PointerRoutedEventArgs args)
    {
        var current = args.GetCurrentPoint(this._plot);
        if (this._pointer is not null
            || this._layout is not { } layout
            || this._owner.DragMode == ScatterChartDragMode.None
            || !current.Properties.IsLeftButtonPressed
            || !layout.Bounds.Contains(current.Position)
            || (this._owner.DragMode == ScatterChartDragMode.Select && !this.CanSelectRectangle)
            || !this._plot.CapturePointer(args.Pointer))
        {
            return;
        }

        this._origin = current.Position;
        this._pointer = args.Pointer;
        this._owner.Focus(FocusState.Pointer);
    }

    private void UpdateDrag(object sender, PointerRoutedEventArgs args)
    {
        if (args.Pointer.PointerId != this._pointer?.PointerId || this._layout is not { } layout)
        {
            return;
        }

        var rect = this.DragBounds(layout, args.GetCurrentPoint(this._plot).Position);
        if (rect.Width < 4 && rect.Height < 4)
        {
            return;
        }

        if (this._rectangle.Parent is null)
        {
            this._rectangle.Stroke = this._owner.Foreground;
            this._plot.Children.Add(this._rectangle);
            Canvas.SetZIndex(this._rectangle, 9);
        }

        this._rectangle.Width = rect.Width;
        this._rectangle.Height = rect.Height;
        Canvas.SetLeft(this._rectangle, rect.Left);
        Canvas.SetTop(this._rectangle, rect.Top);
        args.Handled = true;
    }

    private Rect DragBounds(CartesianPlotLayout layout, Point to)
    {
        var bounds = layout.Bounds;
        return new Rect(this._origin, new Point(Math.Clamp(to.X, bounds.Left, bounds.Right), Math.Clamp(to.Y, bounds.Top, bounds.Bottom)));
    }

    private void FinishDrag(object sender, PointerRoutedEventArgs args)
    {
        if (args.Pointer.PointerId != this._pointer?.PointerId || this._layout is not { } layout)
        {
            return;
        }

        var rect = this.DragBounds(layout, args.GetCurrentPoint(this._plot).Position);
        this.CancelDrag();
        if (rect.Width >= 4 && rect.Height >= 4)
        {
            args.Handled = true;
            this.CommitRectangle(layout, rect);
        }
    }

    private void CommitRectangle(CartesianPlotLayout layout, Rect rect)
    {
        if (this._owner.DragMode == ScatterChartDragMode.Select && this.CanSelectRectangle)
        {
            ChartSelection.TrySelectPointsByIndex(
                this._owner,
                this.InspectionPoints.Where(point => rect.Contains(point.Center)).Select(point => (point.SeriesIndex, point.SourceIndex)).ToArray(),
                ChartSelectionChangeReason.UserInteraction);
        }
        else if (this._owner.DragMode == ScatterChartDragMode.Zoom && this._owner.IsEnabled)
        {
            var bounds = layout.Bounds;

            double X(double x)
            {
                return layout.X.Interpolate((x - bounds.Left) / bounds.Width);
            }

            double Y(double y)
            {
                return layout.Y.Interpolate((bounds.Bottom - y) / bounds.Height);
            }

            if (X(rect.Left) < X(rect.Right) && Y(rect.Bottom) < Y(rect.Top))
            {
                this._owner.ApplyViewport(new ScatterChartViewport(X(rect.Left), X(rect.Right), Y(rect.Bottom), Y(rect.Top)));
            }
        }
    }

    private void LostDrag(object sender, PointerRoutedEventArgs args)
    {
        if (args.Pointer.PointerId == this._pointer?.PointerId)
        {
            this.CancelDrag();
        }
    }

    private void CancelDrag()
    {
        if (this._pointer is { } pointer)
        {
            this._pointer = null;
            this._plot.Children.Remove(this._rectangle);
            this._plot.ReleasePointerCapture(pointer);
        }
    }
}
