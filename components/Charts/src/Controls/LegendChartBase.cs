// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Provides legend settings for charts with a series legend.</summary>
public abstract partial class LegendChartBase : ChartBase
{
    /// <summary>Identifies the <see cref="LegendPlacement"/> dependency property.</summary>
    public static readonly DependencyProperty LegendPlacementProperty = DependencyProperty.Register(
        nameof(LegendPlacement), typeof(ChartLegendPlacement), typeof(LegendChartBase),
        ChartProperty.Metadata(ChartLegendPlacement.Auto, static _ => ChartLegend.PlacementProperty));

    /// <summary>Identifies the <see cref="LegendLayout"/> dependency property.</summary>
    public static readonly DependencyProperty LegendLayoutProperty = DependencyProperty.Register(
        nameof(LegendLayout), typeof(ChartLegendLayout), typeof(LegendChartBase),
        ChartProperty.Metadata(ChartLegendLayout.Auto, static _ => ChartLegend.LayoutProperty));

    /// <summary>Identifies the <see cref="LegendAlignment"/> dependency property.</summary>
    public static readonly DependencyProperty LegendAlignmentProperty = DependencyProperty.Register(
        nameof(LegendAlignment), typeof(HorizontalAlignment), typeof(LegendChartBase),
        ChartProperty.Metadata(HorizontalAlignment.Left, static _ => ChartLegend.AlignmentProperty));

    /// <summary>Identifies the <see cref="LegendItemSpacing"/> dependency property.</summary>
    public static readonly DependencyProperty LegendItemSpacingProperty = DependencyProperty.Register(
        nameof(LegendItemSpacing), typeof(double), typeof(LegendChartBase),
        ChartProperty.Metadata(12d, static _ => ChartLegend.ItemSpacingProperty));

    /// <summary>Identifies the <see cref="LegendItemTemplate"/> dependency property.</summary>
    public static readonly DependencyProperty LegendItemTemplateProperty = DependencyProperty.Register(
        nameof(LegendItemTemplate), typeof(DataTemplate), typeof(LegendChartBase),
        ChartProperty.Metadata(null, static _ => ChartLegend.ItemTemplateProperty));

    /// <summary>Identifies the <see cref="LegendHoverEffect"/> dependency property.</summary>
    public static readonly DependencyProperty LegendHoverEffectProperty = DependencyProperty.Register(
        nameof(LegendHoverEffect), typeof(ChartHighlightEffect), typeof(LegendChartBase),
        ChartProperty.Metadata(ChartHighlightEffect.None, static _ => ChartLegend.HoverEffectProperty));

    /// <summary>Gets or sets the position of the built-in legend.</summary>
    public ChartLegendPlacement LegendPlacement
    {
        get => (ChartLegendPlacement)this.GetValue(LegendPlacementProperty);
        set => this.SetValue(LegendPlacementProperty, value);
    }

    /// <summary>Gets or sets the arrangement of legend entries.</summary>
    public ChartLegendLayout LegendLayout
    {
        get => (ChartLegendLayout)this.GetValue(LegendLayoutProperty);
        set => this.SetValue(LegendLayoutProperty, value);
    }

    /// <summary>Gets or sets the alignment of legend content.</summary>
    public HorizontalAlignment LegendAlignment
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(HorizontalAlignment))]
        get => (HorizontalAlignment)this.GetValue(LegendAlignmentProperty);
        set => this.SetValue(LegendAlignmentProperty, value);
    }

    /// <summary>Gets or sets the spacing between legend entries in DIPs.</summary>
    public double LegendItemSpacing
    {
        get => (double)this.GetValue(LegendItemSpacingProperty);
        set => this.SetValue(LegendItemSpacingProperty, value);
    }

    /// <summary>Gets or sets the template used to display a legend entry.</summary>
    public DataTemplate? LegendItemTemplate
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
        get => (DataTemplate?)this.GetValue(LegendItemTemplateProperty);
        set => this.SetValue(LegendItemTemplateProperty, value);
    }

    /// <summary>Gets or sets the effect for hovering over a series legend entry. The default is None.</summary>
    public ChartHighlightEffect LegendHoverEffect
    {
        get => (ChartHighlightEffect)this.GetValue(LegendHoverEffectProperty);
        set => this.SetValue(LegendHoverEffectProperty, value);
    }

    private protected LegendChartBase()
    {
    }
}
