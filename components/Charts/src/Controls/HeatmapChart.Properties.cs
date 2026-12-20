// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Charts;

public sealed partial class HeatmapChart
{
    /// <summary>Identifies the <see cref="AppearanceSelector"/> dependency property.</summary>
    public static readonly DependencyProperty AppearanceSelectorProperty = DependencyProperty.Register(
        nameof(AppearanceSelector), typeof(ChartAppearanceSelector), typeof(HeatmapChart),
        ChartProperty.Metadata(null, static _ => ChartPalette.AppearanceSelectorProperty));

    /// <summary>Identifies the <see cref="AxisPresentation"/> dependency property.</summary>
    public static readonly DependencyProperty AxisPresentationProperty = DependencyProperty.Register(
        nameof(AxisPresentation), typeof(ChartAxisPresentation), typeof(HeatmapChart),
        ChartProperty.Metadata(ChartAxisPresentation.Standard, static _ => ChartAxisAppearance.PresentationProperty));

    /// <summary>Identifies the <see cref="AxisLabelBrush"/> dependency property.</summary>
    public static readonly DependencyProperty AxisLabelBrushProperty = DependencyProperty.Register(
        nameof(AxisLabelBrush), typeof(Brush), typeof(HeatmapChart),
        ChartProperty.Metadata(null, static _ => ChartAxisAppearance.LabelBrushProperty));

    /// <summary>Identifies the <see cref="LegendPlacement"/> dependency property.</summary>
    public static readonly DependencyProperty LegendPlacementProperty = DependencyProperty.Register(
        nameof(LegendPlacement), typeof(ChartLegendPlacement), typeof(HeatmapChart),
        ChartProperty.Metadata(ChartLegendPlacement.Auto, static _ => ChartLegend.PlacementProperty));

    /// <summary>Identifies the <see cref="LegendAlignment"/> dependency property.</summary>
    public static readonly DependencyProperty LegendAlignmentProperty = DependencyProperty.Register(
        nameof(LegendAlignment), typeof(HorizontalAlignment), typeof(HeatmapChart),
        ChartProperty.Metadata(HorizontalAlignment.Left, static _ => ChartLegend.AlignmentProperty));

    /// <summary>Identifies the <see cref="LegendItemTemplate"/> dependency property.</summary>
    public static readonly DependencyProperty LegendItemTemplateProperty = DependencyProperty.Register(
        nameof(LegendItemTemplate), typeof(DataTemplate), typeof(HeatmapChart),
        ChartProperty.Metadata(null, static _ => ChartLegend.ItemTemplateProperty));

    /// <summary>Gets or sets the rule for styling individual measurements.</summary>
    public ChartAppearanceSelector? AppearanceSelector
    {
        get => (ChartAppearanceSelector?)this.GetValue(AppearanceSelectorProperty);
        set => this.SetValue(AppearanceSelectorProperty, value);
    }

    /// <summary>Gets or sets how the axes are displayed.</summary>
    public ChartAxisPresentation AxisPresentation
    {
        get => (ChartAxisPresentation)this.GetValue(AxisPresentationProperty);
        set => this.SetValue(AxisPresentationProperty, value);
    }

    /// <summary>Gets or sets the axis label brush.</summary>
    public Brush? AxisLabelBrush
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(AxisLabelBrushProperty);
        set => this.SetValue(AxisLabelBrushProperty, value);
    }

    /// <summary>Gets or sets the position of the built-in legend.</summary>
    public ChartLegendPlacement LegendPlacement
    {
        get => (ChartLegendPlacement)this.GetValue(LegendPlacementProperty);
        set => this.SetValue(LegendPlacementProperty, value);
    }

    /// <summary>Gets or sets the alignment of legend content.</summary>
    public HorizontalAlignment LegendAlignment
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(HorizontalAlignment))]
        get => (HorizontalAlignment)this.GetValue(LegendAlignmentProperty);
        set => this.SetValue(LegendAlignmentProperty, value);
    }

    /// <summary>Gets or sets the template used to display a legend entry.</summary>
    public DataTemplate? LegendItemTemplate
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
        get => (DataTemplate?)this.GetValue(LegendItemTemplateProperty);
        set => this.SetValue(LegendItemTemplateProperty, value);
    }

    /// <summary>Selects a measurement by source indices.</summary>
    public bool TrySelectPoint(int seriesIndex, int pointIndex)
    {
        return ChartSelection.TrySelectPoint(this, seriesIndex, pointIndex);
    }

    /// <summary>Selects measurements by source indices in a single operation.</summary>
    public bool TrySelectPointsByIndex(params (int SeriesIndex, int PointIndex)[] points)
    {
        return ChartSelection.TrySelectPointsByIndex(this, points);
    }

    /// <summary>Selects a category by source index.</summary>
    public bool TrySelectCategory(int index)
    {
        return ChartSelection.TrySelectCategory(this, index);
    }

    /// <summary>Selects a category by key.</summary>
    public bool TrySelectCategory(string key)
    {
        return ChartSelection.TrySelectCategory(this, key);
    }

    /// <summary>Selects a cell by its unique key.</summary>
    public bool TrySelectCell(string key)
    {
        return ChartSelection.TrySelectCell(this, key);
    }
}
