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
    private readonly Dictionary<Color, CompositionColorBrush> _colors = [];

    public ChartShapeLayer(Canvas plot)
    {
        this.Host = new Grid { Width = plot.ActualWidth, Height = plot.ActualHeight, IsHitTestVisible = false };
        this.Compositor = ElementCompositionPreview.GetElementVisual(plot).Compositor;
        this._visual = this.Compositor.CreateShapeVisual();
        this._visual.Size = new Vector2((float)plot.ActualWidth, (float)plot.ActualHeight);
        ElementCompositionPreview.SetElementChildVisual(this.Host, this._visual);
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

    public void Rectangle(Rect bounds, double radius, Color? fill, Color? stroke = null, double thickness = 0)
    {
        var inset = stroke is null ? 0 : Math.Min(thickness, Math.Min(bounds.Width, bounds.Height)) / 2;
        var geometry = this.Compositor.CreateRoundedRectangleGeometry();
        geometry.Offset = new Vector2((float)(bounds.X + inset), (float)(bounds.Y + inset));
        geometry.Size = new Vector2((float)(bounds.Width - 2 * inset), (float)(bounds.Height - 2 * inset));
        geometry.CornerRadius = new Vector2((float)radius);
        var shape = this.Add(geometry, fill is { } color ? this.Brush(color) : null);
        if (stroke is { } edge)
        {
            shape.StrokeBrush = this.Brush(edge);
            shape.StrokeThickness = (float)thickness;
        }
    }
}
