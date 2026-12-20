// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;

namespace JPSoftworks.DesktopToolkit.Charts;

public sealed partial class DoughnutGraph
{
    /// <summary>Identifies the <see cref="LegendValueMode"/> dependency property.</summary>
    public static readonly DependencyProperty LegendValueModeProperty = DependencyProperty.Register(
        nameof(LegendValueMode), typeof(ChartLegendValueMode), typeof(DoughnutGraph),
        ChartProperty.Metadata(ChartLegendValueMode.Default, static _ => ChartLegend.ValueModeProperty));

    /// <summary>Gets or sets how values appear in legend entries.</summary>
    public ChartLegendValueMode LegendValueMode
    {
        get => (ChartLegendValueMode)this.GetValue(LegendValueModeProperty);
        set => this.SetValue(LegendValueModeProperty, value);
    }
}
