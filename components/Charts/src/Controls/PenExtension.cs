// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Creates a <see cref="ChartPen"/> in XAML. Omitted settings inherit from the target.</summary>
/// <exception cref="FormatException">XAML loading fails for an unknown dash name or invalid pattern.</exception>
/// <exception cref="ArgumentOutOfRangeException">XAML loading fails for an invalid thickness, offset, cap or join.</exception>
[MarkupExtensionReturnType(ReturnType = typeof(ChartPen))]
public sealed partial class PenExtension : MarkupExtension
{
    /// <summary>Gets or sets the stroke brush. Takes precedence over <see cref="Color"/>.</summary>
    public ChartBrush? Brush { get; set; }

    /// <summary>Gets or sets the solid stroke color.</summary>
    public Color? Color { get; set; }

    /// <summary>Gets or sets the positive, finite stroke width in effective pixels.</summary>
    public double? Thickness { get; set; }

    /// <summary>Gets or sets a stroke pattern. See <see cref="ChartDashStyle.Parse"/> for preset names and custom lengths.</summary>
    public ChartDashStyle? DashStyle { get; set; }

    /// <summary>Gets or sets the cap for each dash. Null uses the pattern's cap.</summary>
    public PenLineCap? DashCap { get; set; }

    /// <summary>Gets or sets the join at stroke corners.</summary>
    public PenLineJoin? LineJoin { get; set; }

    /// <summary>Gets or sets the finite starting offset into the pattern in stroke widths.</summary>
    public double? DashOffset { get; set; }

    /// <inheritdoc/>
    protected override object ProvideValue()
    {
        return new ChartPen
        {
            Brush = this.Brush,
            Color = this.Color,
            Thickness = this.Thickness,
            DashStyle = this.DashStyle,
            DashCap = this.DashCap,
            LineJoin = this.LineJoin,
            DashOffset = this.DashOffset,
        };
    }
}
