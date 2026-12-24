// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Markup;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Creates a <see cref="ChartMarker"/> in XAML. Omitted settings inherit from the enclosing appearance.</summary>
/// <exception cref="ArgumentOutOfRangeException">XAML loading fails for an undefined shape or a size outside (0, 48].</exception>
[MarkupExtensionReturnType(ReturnType = typeof(ChartMarker))]
public sealed partial class MarkerExtension : MarkupExtension
{
    /// <summary>Gets or sets whether to draw the symbol. Defaults to true.</summary>
    public bool IsVisible { get; set; } = true;

    /// <summary>Gets or sets the symbol shape. Null inherits the shape or uses the target default.</summary>
    public ChartMarkerShape? Shape { get; set; }

    /// <summary>Gets or sets the diameter or side length in effective pixels, greater than zero and at most 48.</summary>
    public double? Size { get; set; }

    /// <summary>Gets or sets the marker fill, independent of the series area and line.</summary>
    public ChartBrush? Fill { get; set; }

    /// <summary>Gets or sets the pen for the border around the marker.</summary>
    public ChartPen? OutlinePen { get; set; }

    /// <inheritdoc/>
    protected override object ProvideValue()
    {
        return new ChartMarker
        {
            IsVisible = this.IsVisible,
            Shape = this.Shape,
            Size = this.Size,
            Fill = this.Fill,
            OutlinePen = this.OutlinePen,
        };
    }
}
