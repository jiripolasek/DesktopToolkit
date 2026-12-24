// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Markup;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Creates a <see cref="ChartAxis"/> in XAML. Use a ChartAxis element for bindings to individual settings.</summary>
/// <exception cref="ArgumentException">XAML loading fails if the minimum is greater than or equal to the maximum.</exception>
/// <exception cref="ArgumentOutOfRangeException">XAML loading fails for a bound that leaves no room for a finite range or a label opacity outside [0, 1].</exception>
[MarkupExtensionReturnType(ReturnType = typeof(ChartAxis))]
public sealed partial class AxisExtension : MarkupExtension
{
    /// <summary>Gets or sets the lower bound. The default, NaN, selects an automatic bound.</summary>
    public double Minimum { get; set; } = double.NaN;

    /// <summary>Gets or sets the upper bound. The default, NaN, selects an automatic bound.</summary>
    public double Maximum { get; set; } = double.NaN;

    /// <summary>Gets or sets how to calculate bounds. Defaults to Automatic.</summary>
    public ChartAxisBoundsMode BoundsMode { get; set; } = ChartAxisBoundsMode.Automatic;

    /// <summary>Gets or sets the tick format. Null follows the chart format.</summary>
    public string? LabelFormat { get; set; }

    /// <summary>Gets or sets tick label opacity from zero to one. Defaults to one.</summary>
    public double LabelOpacity { get; set; } = 1;

    /// <summary>Gets or sets whether to show tick labels. Defaults to Visible.</summary>
    public Visibility LabelVisibility { get; set; } = Visibility.Visible;

    /// <summary>Gets or sets whether to show the baseline. Defaults to Visible.</summary>
    public Visibility AxisLineVisibility { get; set; } = Visibility.Visible;

    /// <summary>Gets or sets grid line visibility. The default, Auto, follows the chart.</summary>
    public ChartGridLineVisibility GridLineVisibility { get; set; } = ChartGridLineVisibility.Auto;

    /// <summary>Gets or sets the optional reference lines and bands for this axis.</summary>
    public ChartAxisReferences? References { get; set; }

    /// <inheritdoc/>
    protected override object ProvideValue()
    {
        ChartAxisOptions.ValidateBounds(double.IsNaN(this.Minimum) ? null : this.Minimum, double.IsNaN(this.Maximum) ? null : this.Maximum);

        return new ChartAxis
        {
            Minimum = this.Minimum,
            Maximum = this.Maximum,
            BoundsMode = this.BoundsMode,
            LabelFormat = this.LabelFormat,
            LabelOpacity = ChartAxisOptions.ValidateLabelOpacity(this.LabelOpacity),
            LabelVisibility = this.LabelVisibility,
            AxisLineVisibility = this.AxisLineVisibility,
            GridLineVisibility = this.GridLineVisibility,
            References = this.References,
        };
    }
}
