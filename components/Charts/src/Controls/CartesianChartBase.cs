// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Provides axes, point selection and series visibility for bar, line and scatter charts.</summary>
public abstract partial class CartesianChartBase : LegendChartBase
{
    /// <summary>Occurs after the set of hidden series changes.</summary>
    public event EventHandler<ChartSeriesVisibilityChangedEventArgs>? SeriesVisibilityChanged
    {
        add => ChartSeriesVisibility.GetModel(this).OwnerChanged += value;
        remove => ChartSeriesVisibility.GetModel(this).OwnerChanged -= value;
    }

    /// <summary>Identifies the <see cref="AppearanceSelector"/> dependency property.</summary>
    public static readonly DependencyProperty AppearanceSelectorProperty = DependencyProperty.Register(
        nameof(AppearanceSelector), typeof(ChartAppearanceSelector), typeof(CartesianChartBase),
        ChartProperty.Metadata(null, static _ => ChartPalette.AppearanceSelectorProperty));

    /// <summary>Identifies the <see cref="AxisPresentation"/> dependency property.</summary>
    public static readonly DependencyProperty AxisPresentationProperty = DependencyProperty.Register(
        nameof(AxisPresentation), typeof(ChartAxisPresentation), typeof(CartesianChartBase),
        ChartProperty.Metadata(ChartAxisPresentation.Standard, static _ => ChartAxisAppearance.PresentationProperty));

    /// <summary>Identifies the <see cref="AxisLabelBrush"/> dependency property.</summary>
    public static readonly DependencyProperty AxisLabelBrushProperty = DependencyProperty.Register(
        nameof(AxisLabelBrush), typeof(Brush), typeof(CartesianChartBase),
        ChartProperty.Metadata(null, static _ => ChartAxisAppearance.LabelBrushProperty));

    /// <summary>Identifies the <see cref="AxisLineBrush"/> dependency property.</summary>
    public static readonly DependencyProperty AxisLineBrushProperty = DependencyProperty.Register(
        nameof(AxisLineBrush), typeof(Brush), typeof(CartesianChartBase),
        ChartProperty.Metadata(null, static _ => ChartAxisAppearance.LineBrushProperty));

    /// <summary>Identifies the <see cref="AxisLinePen"/> dependency property.</summary>
    public static readonly DependencyProperty AxisLinePenProperty = DependencyProperty.Register(
        nameof(AxisLinePen), typeof(ChartPen), typeof(CartesianChartBase),
        ChartProperty.Metadata(null, static _ => ChartAxisAppearance.LinePenProperty));

    /// <summary>Identifies the <see cref="GridLineBrush"/> dependency property.</summary>
    public static readonly DependencyProperty GridLineBrushProperty = DependencyProperty.Register(
        nameof(GridLineBrush), typeof(Brush), typeof(CartesianChartBase),
        ChartProperty.Metadata(null, static _ => ChartAxisAppearance.GridLineBrushProperty));

    /// <summary>Identifies the <see cref="GridLinePen"/> dependency property.</summary>
    public static readonly DependencyProperty GridLinePenProperty = DependencyProperty.Register(
        nameof(GridLinePen), typeof(ChartPen), typeof(CartesianChartBase),
        ChartProperty.Metadata(null, static _ => ChartAxisAppearance.GridLinePenProperty));

    /// <summary>Identifies the <see cref="LegendTapAction"/> dependency property.</summary>
    public static readonly DependencyProperty LegendTapActionProperty = DependencyProperty.Register(
        nameof(LegendTapAction), typeof(ChartLegendTapAction), typeof(CartesianChartBase),
        ChartProperty.Metadata(
            ChartLegendTapAction.Auto, static _ => ChartSeriesVisibility.LegendTapActionProperty, OnLegendToggleChanged));

    /// <summary>Identifies the <see cref="LegendValueMode"/> dependency property.</summary>
    public static readonly DependencyProperty LegendValueModeProperty = DependencyProperty.Register(
        nameof(LegendValueMode), typeof(ChartLegendValueMode), typeof(CartesianChartBase),
        ChartProperty.Metadata(ChartLegendValueMode.Default, static _ => ChartLegend.ValueModeProperty));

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

    /// <summary>Gets or sets the default axis line brush.</summary>
    public Brush? AxisLineBrush
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(AxisLineBrushProperty);
        set => this.SetValue(AxisLineBrushProperty, value);
    }

    /// <summary>Gets or sets the pen for axis lines.</summary>
    public ChartPen? AxisLinePen
    {
        get => (ChartPen?)this.GetValue(AxisLinePenProperty);
        set => this.SetValue(AxisLinePenProperty, value);
    }

    /// <summary>Gets or sets the grid line brush.</summary>
    public Brush? GridLineBrush
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(GridLineBrushProperty);
        set => this.SetValue(GridLineBrushProperty, value);
    }

    /// <summary>Gets or sets the pen used for grid lines.</summary>
    public ChartPen? GridLinePen
    {
        get => (ChartPen?)this.GetValue(GridLinePenProperty);
        set => this.SetValue(GridLinePenProperty, value);
    }

    /// <summary>Gets or sets the action of built-in and detached legend entries.</summary>
    public ChartLegendTapAction LegendTapAction
    {
        get => (ChartLegendTapAction)this.GetValue(LegendTapActionProperty);
        set => this.SetValue(LegendTapActionProperty, value);
    }

    /// <summary>Gets or sets how values appear in legend entries.</summary>
    public ChartLegendValueMode LegendValueMode
    {
        get => (ChartLegendValueMode)this.GetValue(LegendValueModeProperty);
        set => this.SetValue(LegendValueModeProperty, value);
    }

    /// <summary>Gets the hidden series indices in source order.</summary>
    public IReadOnlyList<int> HiddenSeriesIndices => ChartSeriesVisibility.GetHiddenIndices(this);

    private protected CartesianChartBase()
    {
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(CartesianChartBase))]
    private static void OnLegendToggleChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (sender is CartesianChartBase chart)
        {
            ChartSelection.Invalidate(chart);
        }
    }

    /// <summary>Restores visibility of all series.</summary>
    public bool ShowAllSeries()
    {
        return ChartSeriesVisibility.ShowAll(this);
    }

    /// <summary>Gets whether the specified source series is visible.</summary>
    public bool IsSeriesVisible(int index)
    {
        return ChartSeriesVisibility.IsVisible(this, index);
    }

    /// <summary>Changes series visibility in this chart without mutating its data.</summary>
    public bool SetSeriesVisible(int index, bool visible)
    {
        return ChartSeriesVisibility.SetVisible(this, index, visible);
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

    /// <summary>Selects a measurement by series and measurement key.</summary>
    public bool TrySelectPoint(string seriesKey, string pointKey)
    {
        return ChartSelection.TrySelectPoint(this, seriesKey, pointKey);
    }

    /// <summary>Selects measurements by key in a single operation.</summary>
    public bool TrySelectPointsByKey(params (string SeriesKey, string PointKey)[] points)
    {
        return ChartSelection.TrySelectPointsByKey(this, points);
    }
}
