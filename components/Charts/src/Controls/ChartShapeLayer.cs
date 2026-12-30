// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Windows.Foundation;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Charts;

// Keep shapes in plot coordinates and let the existing canvas own layout, input and clipping.
internal sealed class ChartShapeLayer
{
    private readonly ShapeVisual _visual;
    private readonly List<(CompositionRoundedRectangleGeometry Geometry, CompositionSpriteShape Shape)> _rectangles = [];
    private int _used;
    private readonly Dictionary<Color, CompositionColorBrush> _colors = [];

    public ChartShapeLayer(Canvas plot)
    {
        this.Host = new Grid { IsHitTestVisible = false };
        this.Compositor = ElementCompositionPreview.GetElementVisual(plot).Compositor;
        this._visual = this.Compositor.CreateShapeVisual();
        ElementCompositionPreview.SetElementChildVisual(this.Host, this._visual);
        this.Attach(plot);
    }

    public void Attach(Canvas plot)
    {
        this._used = 0;
        this._colors.Clear();
        this.Host.Width = plot.ActualWidth;
        this.Host.Height = plot.ActualHeight;
        this._visual.Size = new Vector2((float)plot.ActualWidth, (float)plot.ActualHeight);
        plot.Children.Add(this.Host);
    }

    public Grid Host { get; }

    public Compositor Compositor { get; }

    public CompositionColorBrush Brush(Color color)
    {
        if (!this._colors.TryGetValue(color, out var brush))
        {
            brush = this.Compositor.CreateColorBrush(color);
            this._colors.Add(color, brush);
        }

        return brush;
    }

    public CompositionSpriteShape Add(CompositionGeometry geometry, CompositionBrush? fill)
    {
        var shape = this.Compositor.CreateSpriteShape(geometry);
        shape.FillBrush = fill;
        this._visual.Shapes.Add(shape);
        return shape;
    }

    public CompositionSpriteShape Rectangle(Rect bounds, double radius, Color? fill, Color? stroke = null, double thickness = 0)
    {
        var inset = stroke is null ? 0 : Math.Min(thickness, Math.Min(bounds.Width, bounds.Height)) / 2;
        if (this._used == this._rectangles.Count)
        {
            var next = this.Compositor.CreateRoundedRectangleGeometry();
            this._rectangles.Add((next, this.Add(next, null)));
        }

        var (geometry, shape) = this._rectangles[this._used++];
        geometry.Offset = new Vector2((float)(bounds.X + inset), (float)(bounds.Y + inset));
        geometry.Size = new Vector2((float)(bounds.Width - 2 * inset), (float)(bounds.Height - 2 * inset));
        geometry.CornerRadius = new Vector2((float)radius);
        shape.FillBrush = fill is { } color ? this.Brush(color) : null;
        shape.StrokeBrush = stroke is { } edge ? this.Brush(edge) : null;
        shape.StrokeThickness = (float)thickness;

        return shape;
    }

    public void FinishRectangles()
    {
        while (this._rectangles.Count > this._used)
        {
            var last = this._rectangles.Count - 1;
            this._visual.Shapes.RemoveAt(last);
            this._rectangles.RemoveAt(last);
        }
    }
}
