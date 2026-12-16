// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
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
public sealed class ScatterChartViewport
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
}

public sealed partial class ScatterChart
{
    /// <summary>Identifies the visible numeric bounds.</summary>
    public static readonly DependencyProperty ViewportProperty = DependencyProperty.Register(
        nameof(Viewport), typeof(ScatterChartViewport), typeof(ScatterChart), new PropertyMetadata(null, OnChartPropertyChanged));

    /// <summary>Identifies the pointer drag action.</summary>
    public static readonly DependencyProperty DragModeProperty = DependencyProperty.Register(
        nameof(DragMode), typeof(ScatterChartDragMode), typeof(ScatterChart), new PropertyMetadata(ScatterChartDragMode.None, OnChartPropertyChanged));

    /// <summary>Gets or sets the visible bounds. Null uses the configured axes and data.</summary>
    public ScatterChartViewport? Viewport
    {
        get => (ScatterChartViewport?)this.GetValue(ViewportProperty);
        set => this.SetValue(ViewportProperty, value);
    }

    /// <summary>Gets or sets the drag action. Selection requires Multiple or Extended selection.</summary>
    public ScatterChartDragMode DragMode
    {
        get => (ScatterChartDragMode)this.GetValue(DragModeProperty);
        set => this.SetValue(DragModeProperty, value);
    }

    /// <summary>Returns to the configured axes and data bounds.</summary>
    public void ResetViewport() => this.Viewport = null;
}

internal sealed partial class ScatterChartPresenter
{
    private CartesianPlotLayout? _layout;
    private readonly Rectangle _rectangle = new() { StrokeThickness = 1.5, IsHitTestVisible = false };
    private Pointer? _pointer;
    private Point _origin;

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
        if (this._pointer is not null || this._layout is not { } layout || this._owner.DragMode == ScatterChartDragMode.None
            || !current.Properties.IsLeftButtonPressed || !layout.Bounds.Contains(current.Position)
            || (this._owner.DragMode == ScatterChartDragMode.Select
                && ChartSelection.GetMode(this._owner) is not (ListViewSelectionMode.Multiple or ListViewSelectionMode.Extended))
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
        if (this._owner.DragMode == ScatterChartDragMode.Select && this._owner.IsEnabled
            && ChartSelection.GetMode(this._owner) is ListViewSelectionMode.Multiple or ListViewSelectionMode.Extended)
        {
            ChartSelection.TrySelectPointsByIndex(this._owner, this._points.Where(point => rect.Contains(point.Center))
                .Select(point => (point.SeriesIndex, point.SourceIndex)).ToArray());
        }
        else if (this._owner.DragMode == ScatterChartDragMode.Zoom)
        {
            var bounds = layout.Bounds;
            double X(double x) => Interpolate(layout.X, (x - bounds.Left) / bounds.Width);
            double Y(double y) => Interpolate(layout.Y, (bounds.Bottom - y) / bounds.Height);
            if (X(rect.Left) < X(rect.Right) && Y(rect.Bottom) < Y(rect.Top))
            {
                this._owner.Viewport = new ScatterChartViewport(X(rect.Left), X(rect.Right), Y(rect.Bottom), Y(rect.Top));
            }
        }

        static double Interpolate(ChartScale scale, double fraction) => scale.Minimum * (1 - fraction) + scale.Maximum * fraction;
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
