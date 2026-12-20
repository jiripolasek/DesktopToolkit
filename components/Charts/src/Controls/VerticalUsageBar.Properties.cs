// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;

namespace JPSoftworks.DesktopToolkit.Charts;

public sealed partial class VerticalUsageBar
{
    /// <summary>Identifies the <see cref="LegendPlacement"/> dependency property.</summary>
    public static readonly DependencyProperty LegendPlacementProperty = DependencyProperty.Register(
        nameof(LegendPlacement), typeof(ChartLegendPlacement), typeof(VerticalUsageBar),
        ChartProperty.Metadata(ChartLegendPlacement.Auto, static _ => ChartLegend.PlacementProperty));

    /// <summary>Identifies the <see cref="LegendLayout"/> dependency property.</summary>
    public static readonly DependencyProperty LegendLayoutProperty = DependencyProperty.Register(
        nameof(LegendLayout), typeof(ChartLegendLayout), typeof(VerticalUsageBar),
        ChartProperty.Metadata(ChartLegendLayout.Auto, static _ => ChartLegend.LayoutProperty));

    /// <summary>Identifies the <see cref="LegendAlignment"/> dependency property.</summary>
    public static readonly DependencyProperty LegendAlignmentProperty = DependencyProperty.Register(
        nameof(LegendAlignment), typeof(HorizontalAlignment), typeof(VerticalUsageBar),
        ChartProperty.Metadata(HorizontalAlignment.Left, static _ => ChartLegend.AlignmentProperty));

    /// <summary>Identifies the <see cref="LegendItemSpacing"/> dependency property.</summary>
    public static readonly DependencyProperty LegendItemSpacingProperty = DependencyProperty.Register(
        nameof(LegendItemSpacing), typeof(double), typeof(VerticalUsageBar),
        ChartProperty.Metadata(12d, static _ => ChartLegend.ItemSpacingProperty));

    /// <summary>Identifies the <see cref="LegendItemTemplate"/> dependency property.</summary>
    public static readonly DependencyProperty LegendItemTemplateProperty = DependencyProperty.Register(
        nameof(LegendItemTemplate), typeof(DataTemplate), typeof(VerticalUsageBar),
        ChartProperty.Metadata(null, static _ => ChartLegend.ItemTemplateProperty));

    /// <summary>Identifies the <see cref="LegendHoverEffect"/> dependency property.</summary>
    public static readonly DependencyProperty LegendHoverEffectProperty = DependencyProperty.Register(
        nameof(LegendHoverEffect), typeof(ChartHighlightEffect), typeof(VerticalUsageBar),
        ChartProperty.Metadata(ChartHighlightEffect.None, static _ => ChartLegend.HoverEffectProperty));

    /// <summary>Identifies the <see cref="LegendValueMode"/> dependency property.</summary>
    public static readonly DependencyProperty LegendValueModeProperty = DependencyProperty.Register(
        nameof(LegendValueMode), typeof(ChartLegendValueMode), typeof(VerticalUsageBar),
        ChartProperty.Metadata(ChartLegendValueMode.Default, static _ => ChartLegend.ValueModeProperty));

    /// <summary>Identifies the <see cref="GridLinePen"/> dependency property.</summary>
    public static readonly DependencyProperty GridLinePenProperty = DependencyProperty.Register(
        nameof(GridLinePen), typeof(ChartPen), typeof(VerticalUsageBar),
        ChartProperty.Metadata(null, static _ => ChartAxisAppearance.GridLinePenProperty));

    /// <summary>Gets or sets the legend position. Auto uses Bottom for horizontal tracks and End for vertical tracks.</summary>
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

    /// <summary>Gets or sets how values appear in legend entries.</summary>
    public ChartLegendValueMode LegendValueMode
    {
        get => (ChartLegendValueMode)this.GetValue(LegendValueModeProperty);
        set => this.SetValue(LegendValueModeProperty, value);
    }

    /// <summary>Gets or sets the pen used for grid lines.</summary>
    public ChartPen? GridLinePen
    {
        get => (ChartPen?)this.GetValue(GridLinePenProperty);
        set => this.SetValue(GridLinePenProperty, value);
    }
}
