// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Brushes;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Reusable stroke overrides. Unset properties inherit the target's settings.</summary>
public sealed record ChartPen
{
    private readonly double? _thickness;
    private readonly double? _dashOffset;
    private readonly PenLineCap? _dashCap;
    private readonly PenLineJoin? _lineJoin;

    internal static ChartPen Default { get; } = new();

    /// <summary>Gets the stroke brush. Takes precedence over Color.</summary>
    public ChartBrush? Brush { get; init; }

    /// <summary>Gets the solid stroke color. Contrast themes can substitute system colors.</summary>
    public Color? Color { get; init; }

    /// <summary>Gets the positive, finite stroke width in effective pixels.</summary>
    public double? Thickness
    {
        get => this._thickness;
        init => this._thickness = value is null || (float)value > 0 && value <= float.MaxValue
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>Gets the stroke pattern. Use ChartDashStyle.Solid to override a dashed default.</summary>
    public ChartDashStyle? DashStyle { get; init; }

    /// <summary>Gets the cap for each dash. Null uses the pattern's cap.</summary>
    public PenLineCap? DashCap
    {
        get => this._dashCap;
        init => this._dashCap = value is null || Enum.IsDefined(value.Value) ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>Gets the join at corners of the stroke.</summary>
    public PenLineJoin? LineJoin
    {
        get => this._lineJoin;
        init =>
            this._lineJoin = value is null || Enum.IsDefined(value.Value) ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>Gets the finite starting offset into the pattern in multiples of the thickness.</summary>
    public double? DashOffset
    {
        get => this._dashOffset;
        init => this._dashOffset
            = value is null || float.IsFinite((float)value) ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    internal ChartPen ResolveBrush(ChartColorSet? palette, Microsoft.UI.Xaml.ElementTheme theme)
    {
        return this.Brush?.PaletteIndex is null ? this : this with { Brush = this.Brush.Resolve(palette, theme) };
    }

    internal static ChartPen ResolveLine(
        ChartPen? pen,
        Color color,
        double width,
        ChartDashStyle pattern,
        PenLineJoin join,
        bool highContrast = false,
        int index = 0)
    {
        var style = highContrast ? (index % 2 == 1 ? ChartDashStyle.Dashed : ChartDashStyle.Solid) : pen?.DashStyle ?? pattern;
        return new ChartPen
        {
            Brush = highContrast ? null : pen?.Brush,
            Color = color,
            Thickness = width,
            DashStyle = style,
            DashCap = highContrast ? style.DashCap : pen?.DashCap ?? style.DashCap,
            DashOffset = highContrast ? 0 : pen?.DashOffset ?? 0,
            LineJoin = pen?.LineJoin ?? join,
        };
    }

    internal Brush GetBrush(Control owner, Brush fallback)
    {
        return this.Brush?.CreateBrush(ChartPalette.GetEffectiveColors(owner), owner.ActualTheme)
               ?? (this.Color is { } color ? new SolidColorBrush(color) : fallback);
    }

    internal void Apply(Shape shape, Control owner, Brush fallback, double thickness, ChartDashStyle? pattern = null)
    {
        shape.Stroke = this.GetBrush(owner, fallback);
        shape.StrokeThickness = this.Thickness ?? thickness;
        this.ApplyPattern(shape, pattern);
    }

    internal void ApplyPattern(Shape shape, ChartDashStyle? fallback = null)
    {
        var style = this.DashStyle ?? fallback ?? ChartDashStyle.Solid;
        shape.StrokeDashArray = style == ChartDashStyle.Solid ? null : [.. style.Dashes];
        shape.StrokeDashCap = this.DashCap ?? style.DashCap;
        shape.StrokeDashOffset = this.DashOffset ?? 0;
        if (this.LineJoin is { } join)
        {
            shape.StrokeLineJoin = join;
        }
    }

    internal ICanvasBrush CreateCanvasBrush(ICanvasResourceCreator device, Rect bounds, Color fallback)
    {
        return this.Brush?.CreateCanvasBrush(device, bounds) ?? new CanvasSolidColorBrush(device, this.Color ?? fallback);
    }

    internal CanvasStrokeStyle CreateCanvasStyle()
    {
        var style = this.DashStyle ?? ChartDashStyle.Solid;
        var stroke = new CanvasStrokeStyle
        {
            DashOffset = (float)(this.DashOffset ?? 0),
            DashCap = (this.DashCap ?? style.DashCap) switch
            {
                PenLineCap.Round => CanvasCapStyle.Round,
                PenLineCap.Square => CanvasCapStyle.Square,
                PenLineCap.Triangle => CanvasCapStyle.Triangle,
                _ => CanvasCapStyle.Flat,
            },
            LineJoin = this.LineJoin switch
            {
                PenLineJoin.Round => CanvasLineJoin.Round,
                PenLineJoin.Bevel => CanvasLineJoin.Bevel,
                _ => CanvasLineJoin.Miter,
            },
        };
        if (style != ChartDashStyle.Solid)
        {
            stroke.CustomDashStyle = style.Dashes.Select(static length => (float)length).ToArray();
        }

        return stroke;
    }
}
