// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Markup;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Specifies how to generate light and dark chart colors from an accent.</summary>
public enum ChartPaletteKind
{
    /// <summary>Distinct solid colors for categories or series.</summary>
    Categorical,

    /// <summary>Increasing intensities of one hue for ordered values.</summary>
    Ramp,

    /// <summary>Distinct two-stop gradients for categories or series.</summary>
    Gradient,
}

/// <summary>Generates a theme-aware <see cref="ChartColorSet"/> from an accent color.</summary>
/// <exception cref="ArgumentException">XAML loading requires an accent color.</exception>
/// <exception cref="ArgumentOutOfRangeException">XAML loading fails for a nonpositive count or undefined kind.</exception>
[MarkupExtensionReturnType(ReturnType = typeof(ChartColorSet))]
public sealed partial class PaletteExtension : MarkupExtension
{
    /// <summary>Gets or sets the required seed color. Generated colors are opaque.</summary>
    public Color? Accent { get; set; }

    /// <summary>Gets or sets the number of generated entries per theme. Defaults to six.</summary>
    public int Count { get; set; } = 6;

    /// <summary>Gets or sets the generation method. Defaults to categorical solids.</summary>
    public ChartPaletteKind Kind { get; set; } = ChartPaletteKind.Categorical;

    /// <inheritdoc/>
    protected override object ProvideValue()
    {
        var accent = this.Accent ?? throw new ArgumentException("Supply an accent color.", nameof(this.Accent));
        return this.Kind switch
        {
            ChartPaletteKind.Categorical => ChartPalette.CreateFromAccent(accent, this.Count),
            ChartPaletteKind.Ramp => ChartPalette.CreateRamp(accent, this.Count),
            ChartPaletteKind.Gradient => ChartPalette.CreateGradientFromAccent(accent, this.Count),
            _ => throw new ArgumentOutOfRangeException(nameof(this.Kind)),
        };
    }
}
