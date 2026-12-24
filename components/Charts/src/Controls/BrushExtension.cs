// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Creates a <see cref="ChartBrush"/> from a solid color, gradient colors, gradient stops or a palette index.</summary>
/// <exception cref="ArgumentException">Supply one complete brush source. Only a palette index accepts a palette.
/// A gradient needs at least two stops in nondecreasing order.</exception>
/// <exception cref="ArgumentOutOfRangeException">XAML loading fails for negative indices, nonfinite points,
/// or opacity or stop offsets outside zero to one.</exception>
[ContentProperty(Name = nameof(GradientStops))]
[MarkupExtensionReturnType(ReturnType = typeof(ChartBrush))]
public sealed partial class BrushExtension : MarkupExtension
{
    private GradientStopCollection? _gradientStops;

    /// <summary>Gets or sets the solid color, including its alpha channel.</summary>
    public Color? Color { get; set; }

    /// <summary>Gets or sets the first gradient color. Requires <see cref="EndColor"/>.</summary>
    public Color? StartColor { get; set; }

    /// <summary>Gets or sets the last gradient color. Requires <see cref="StartColor"/>.</summary>
    public Color? EndColor { get; set; }

    /// <summary>Gets or sets the WinUI gradient stops copied when XAML loads. Repeat an offset to form a hard edge.</summary>
    /// <exception cref="ArgumentNullException">The assigned collection is null.</exception>
    public GradientStopCollection GradientStops
    {
        get => this._gradientStops ??= new();
        set => this._gradientStops = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>Gets or sets the nonnegative palette index. Indices wrap within the palette.</summary>
    public int? PaletteIndex { get; set; }

    /// <summary>Gets or sets the palette for <see cref="PaletteIndex"/>. Null uses the target's palette.</summary>
    public ChartColorSet? Palette { get; set; }

    /// <summary>Gets or sets the relative gradient origin. Defaults to the top left.</summary>
    public Point StartPoint { get; set; }

    /// <summary>Gets or sets the relative gradient destination. Defaults to the bottom left.</summary>
    public Point EndPoint { get; set; } = new(0, 1);

    /// <summary>Gets or sets the opacity multiplier from zero to one. Defaults to one.</summary>
    public double Opacity { get; set; } = 1;

    /// <inheritdoc/>
    protected override object ProvideValue()
    {
        var stops = this._gradientStops is { Count: > 0 } ? this._gradientStops : null;
        var brush = (this.Color, this.StartColor, this.EndColor, stops, this.PaletteIndex, this.Palette) switch
        {
            ({ } color, null, null, null, null, null) => ChartBrush.Solid(color),
            (null, { } start, { } end, null, null, null) => ChartBrush.LinearGradient(start, end),
            (null, null, null, { } gradient, null, null) => ChartBrush.LinearGradient(
                gradient.Select(static stop => new ChartGradientStop(stop.Offset, stop.Color)).ToArray()),
            (null, null, null, null, { } index, var palette) => ChartBrush.FromPalette(index, palette),
            _ => throw new ArgumentException(
                "Supply Color, both StartColor and EndColor, GradientStops, or PaletteIndex with an optional Palette."),
        };

        return brush with { StartPoint = this.StartPoint, EndPoint = this.EndPoint, Opacity = this.Opacity };
    }
}
