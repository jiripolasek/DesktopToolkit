// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Numerics;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace JPSoftworks.DesktopToolkit.Charts;

internal sealed class SankeyRibbonShape
{
    private readonly ChartShapeLayer _layer;
    private readonly CompositionSpriteShape _shape;
    private readonly CompositionPathGeometry _path;
    private Color _color;

    public Path Overlay { get; } = new() { IsHitTestVisible = false };

    public RectangleGeometry Bounds { get; } = new();

    public SankeyRibbonShape(ChartShapeLayer layer)
    {
        this._layer = layer;
        this._path = layer.Compositor.CreatePathGeometry();
        this._shape = layer.Add(this._path, null);
    }

    public void Update(SankeyRibbon ribbon, SolidColorBrush fill)
    {
        this.Overlay.Data = this.Bounds;
        this.Overlay.Stroke = null;
        this.Overlay.StrokeThickness = 0;
        this._color = ChartColorSet.Fade(fill.Color, fill.Opacity);
        if (this.Ribbon == ribbon)
        {
            return;
        }

        this.Ribbon = ribbon;
        this.Bounds.Rect = ribbon.Bounds;
        var third = (ribbon.TargetX - ribbon.SourceX) / 3;
        var first = ribbon.SourceX + third;
        var last = ribbon.TargetX - third;
        var sourceBottom = ribbon.SourceTop + ribbon.Thickness;
        var targetBottom = ribbon.TargetTop + ribbon.Thickness;
        using var builder = new CanvasPathBuilder(null);
        builder.BeginFigure(At(ribbon.SourceX, ribbon.SourceTop));
        builder.AddCubicBezier(At(first, ribbon.SourceTop), At(last, ribbon.TargetTop), At(ribbon.TargetX, ribbon.TargetTop));
        builder.AddLine(At(ribbon.TargetX, targetBottom));
        builder.AddCubicBezier(At(last, targetBottom), At(first, sourceBottom), At(ribbon.SourceX, sourceBottom));
        builder.EndFigure(CanvasFigureLoop.Closed);
        using var geometry = CanvasGeometry.CreatePath(builder);
        this._path.Path = new CompositionPath(geometry);

        static Vector2 At(double x, double y) => new((float)x, (float)y);
    }

    public SankeyRibbon Ribbon { get; private set; }

    public void SetOpacity(double opacity)
    {
        this._shape.FillBrush = this._layer.Brush(ChartColorSet.Fade(this._color, opacity));
    }
}
