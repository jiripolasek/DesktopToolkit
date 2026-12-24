// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Markup;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Creates a <see cref="ChartLabel"/> in XAML. Use a ChartLabel element for bindings to individual settings.</summary>
/// <exception cref="ArgumentOutOfRangeException">XAML loading fails for a font size outside (0, 4096] other than NaN.</exception>
[MarkupExtensionReturnType(ReturnType = typeof(ChartLabel))]
public sealed partial class LabelExtension : MarkupExtension
{
    /// <summary>Gets or sets whether to show labels. Defaults to true.</summary>
    public bool IsVisible { get; set; } = true;

    /// <summary>Gets or sets what to show on each mark. Defaults to Value.</summary>
    public ChartLabelMode Mode { get; set; } = ChartLabelMode.Value;

    /// <summary>Gets or sets the caption placement. Defaults to Auto.</summary>
    public ChartLabelPosition Position { get; set; } = ChartLabelPosition.Auto;

    /// <summary>Gets or sets the numeric format. Null uses the chart's value format.</summary>
    public string? ValueFormat { get; set; }

    /// <summary>Gets or sets a text size in (0, 4096] effective pixels. The default, NaN, inherits the chart font size.</summary>
    public double FontSize { get; set; } = double.NaN;

    /// <summary>Gets or sets the label contrast strategy. Defaults to Auto.</summary>
    public ChartLabelContrastMode ContrastMode { get; set; } = ChartLabelContrastMode.Auto;

    /// <inheritdoc/>
    protected override object ProvideValue()
    {
        if (!double.IsNaN(this.FontSize) && !ChartLabel.IsValidFontSize(this.FontSize))
        {
            throw new ArgumentOutOfRangeException(nameof(this.FontSize));
        }

        return new ChartLabel
        {
            IsVisible = this.IsVisible,
            Mode = this.Mode,
            Position = this.Position,
            ValueFormat = this.ValueFormat,
            FontSize = this.FontSize,
            ContrastMode = this.ContrastMode,
        };
    }
}
