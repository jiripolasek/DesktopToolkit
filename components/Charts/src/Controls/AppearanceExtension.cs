// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Markup;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Creates <see cref="ChartAppearance"/> overrides in XAML. Omitted settings inherit from the enclosing appearance.</summary>
/// <exception cref="ArgumentOutOfRangeException">XAML loading fails for an invalid marker size, palette index, fill opacity or stroke thickness.</exception>
[MarkupExtensionReturnType(ReturnType = typeof(ChartAppearance))]
public sealed partial class AppearanceExtension : MarkupExtension
{
    /// <summary>Gets or sets the point marker.</summary>
    public ChartMarker? Marker { get; set; }

    /// <summary>Gets or sets the point marker shape.</summary>
    public ChartMarkerShape? MarkerShape { get; set; }

    /// <summary>Gets or sets the marker size in effective pixels, greater than zero and at most 48.</summary>
    public double? MarkerSize { get; set; }

    /// <summary>Gets or sets the position of value labels relative to each mark.</summary>
    public ChartLabelPosition? LabelPosition { get; set; }

    /// <summary>Gets or sets the palette for this series or branch and its descendants.</summary>
    public ChartColorSet? Palette { get; set; }

    /// <summary>Gets or sets the nonnegative palette index. The default follows the series index.</summary>
    public int? PaletteIndex { get; set; }

    /// <summary>Gets or sets the fill brush. Takes precedence over <see cref="FillColor"/>.</summary>
    public ChartBrush? Fill { get; set; }

    /// <summary>Gets or sets a solid fill color.</summary>
    public Color? FillColor { get; set; }

    /// <summary>Gets or sets the fill opacity multiplier from zero to one.</summary>
    public double? FillOpacity { get; set; }

    /// <summary>Gets or sets the interior treatment.</summary>
    public ChartFillMode? FillMode { get; set; }

    /// <summary>Gets or sets the pen for mark outlines.</summary>
    public ChartPen? OutlinePen { get; set; }

    /// <summary>Gets or sets the edge treatment for filled marks.</summary>
    public ChartStrokeMode? StrokeMode { get; set; }

    /// <summary>Gets or sets the solid border color. Implies Custom when the mode is omitted.</summary>
    public Color? StrokeColor { get; set; }

    /// <summary>Gets or sets the nonnegative border width in effective pixels. Zero removes the border.</summary>
    public double? StrokeThickness { get; set; }

    /// <inheritdoc/>
    protected override object ProvideValue()
    {
        return new ChartAppearance
        {
            Marker = this.Marker,
            MarkerShape = this.MarkerShape,
            MarkerSize = this.MarkerSize,
            LabelPosition = this.LabelPosition,
            Palette = this.Palette,
            PaletteIndex = this.PaletteIndex,
            Fill = this.Fill,
            FillColor = this.FillColor,
            FillOpacity = this.FillOpacity,
            FillMode = this.FillMode,
            OutlinePen = this.OutlinePen,
            StrokeMode = this.StrokeMode,
            StrokeColor = this.StrokeColor,
            StrokeThickness = this.StrokeThickness,
        };
    }
}
