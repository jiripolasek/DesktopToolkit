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
    private readonly List<RectangleState> _rectangles = [];

    private readonly record struct RectangleState(
        CompositionRoundedRectangleGeometry Geometry, CompositionSpriteShape Shape, Rect Bounds, float Radius, Color Fill);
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
        if (this._colors.Count > 256)
        {
            this._colors.Clear();
        }

        var width = plot.ActualWidth;
        var height = plot.ActualHeight;
        this.Host.Width = width;
        this.Host.Height = height;
        this._visual.Size = new Vector2((float)width, (float)height);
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

    public int Rectangle(Rect bounds, double radius, Color fill)
    {
        var index = this._used++;
        var corner = (float)radius;
        if (index == this._rectangles.Count)
        {
            var next = this.Compositor.CreateRoundedRectangleGeometry();
            next.Offset = new Vector2((float)bounds.X, (float)bounds.Y);
            next.Size = new Vector2((float)bounds.Width, (float)bounds.Height);
            next.CornerRadius = new Vector2(corner);
            this._rectangles.Add(new RectangleState(next, this.Add(next, this.Brush(fill)), bounds, corner, fill));
            return index;
        }

        var previous = this._rectangles[index];
        if (previous.Bounds.X != bounds.X || previous.Bounds.Y != bounds.Y)
        {
            previous.Geometry.Offset = new Vector2((float)bounds.X, (float)bounds.Y);
        }

        if (previous.Bounds.Width != bounds.Width || previous.Bounds.Height != bounds.Height)
        {
            previous.Geometry.Size = new Vector2((float)bounds.Width, (float)bounds.Height);
        }

        if (previous.Radius != corner)
        {
            previous.Geometry.CornerRadius = new Vector2(corner);
        }

        if (previous.Fill != fill)
        {
            previous.Shape.FillBrush = this.Brush(fill);
        }

        this._rectangles[index] = previous with { Bounds = bounds, Radius = corner, Fill = fill };
        return index;
    }

    public void SetFill(int index, Color color)
    {
        var previous = this._rectangles[index];
        if (previous.Fill != color)
        {
            previous.Shape.FillBrush = this.Brush(color);
            this._rectangles[index] = previous with { Fill = color };
        }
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
