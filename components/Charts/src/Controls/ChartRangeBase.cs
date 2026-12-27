// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Provides chart appearance and selection while retaining range and automation behavior.</summary>
public abstract partial class ChartRangeBase : RangeBase, INotifyPropertyChanged
{
    /// <summary>Occurs once after the chart commits an item selection change.</summary>
    public event EventHandler<ChartSelectionChangedEventArgs>? SelectionChanged
    {
        add => ChartSelection.GetModel(this).OwnerChanged += value;
        remove => ChartSelection.GetModel(this).OwnerChanged -= value;
    }

    /// <summary>Identifies the <see cref="InspectionFormatter"/> dependency property.</summary>
    public static readonly DependencyProperty InspectionFormatterProperty = DependencyProperty.Register(
        nameof(InspectionFormatter), typeof(ChartValueFormatter), typeof(ChartRangeBase), new PropertyMetadata(null));

    /// <summary>Identifies the <see cref="LegendValueFormatter"/> dependency property.</summary>
    public static readonly DependencyProperty LegendValueFormatterProperty = DependencyProperty.Register(
        nameof(LegendValueFormatter), typeof(ChartValueFormatter), typeof(ChartRangeBase), new PropertyMetadata(null));

    /// <summary>Identifies the <see cref="AutomationFormatter"/> dependency property.</summary>
    public static readonly DependencyProperty AutomationFormatterProperty = DependencyProperty.Register(
        nameof(AutomationFormatter), typeof(ChartValueFormatter), typeof(ChartRangeBase), new PropertyMetadata(null));

    /// <summary>Identifies the <see cref="DataLabel"/> dependency property.</summary>
    public static readonly DependencyProperty DataLabelProperty = DependencyProperty.Register(
        nameof(DataLabel), typeof(ChartLabel), typeof(ChartRangeBase), new PropertyMetadata(null, ChartLabel.OnDataLabelChanged));

    /// <summary>Identifies the <see cref="PaletteCycleMode"/> dependency property.</summary>
    public static readonly DependencyProperty PaletteCycleModeProperty = DependencyProperty.Register(
        nameof(PaletteCycleMode), typeof(ChartPaletteCycleMode), typeof(ChartRangeBase),
        ChartProperty.Metadata(ChartPaletteCycleMode.Adaptive, static _ => ChartPalette.CycleModeProperty));

    /// <summary>Identifies the <see cref="PaletteMap"/> dependency property.</summary>
    public static readonly DependencyProperty PaletteMapProperty = DependencyProperty.Register(
        nameof(PaletteMap), typeof(ChartPaletteMap), typeof(ChartRangeBase), ChartProperty.Metadata(null, static _ => ChartPalette.MapProperty));

    /// <summary>Identifies the <see cref="Palette"/> dependency property.</summary>
    public static readonly DependencyProperty PaletteProperty = DependencyProperty.Register(
        nameof(Palette), typeof(ChartColorSet), typeof(ChartRangeBase),
        ChartProperty.Metadata(null, static _ => ChartPalette.ColorsProperty));

    /// <summary>Identifies the <see cref="Appearance"/> dependency property.</summary>
    public static readonly DependencyProperty AppearanceProperty = DependencyProperty.Register(
        nameof(Appearance), typeof(ChartAppearance), typeof(ChartRangeBase),
        ChartProperty.Metadata(null, static _ => ChartPalette.AppearanceProperty));

    /// <summary>Identifies the <see cref="FillMode"/> dependency property.</summary>
    public static readonly DependencyProperty FillModeProperty = DependencyProperty.Register(
        nameof(FillMode), typeof(ChartFillMode), typeof(ChartRangeBase),
        ChartProperty.Metadata(ChartFillMode.Filled, static _ => ChartPalette.FillModeProperty));

    /// <summary>Identifies the <see cref="OutlineBrush"/> dependency property.</summary>
    public static readonly DependencyProperty OutlineBrushProperty = DependencyProperty.Register(
        nameof(OutlineBrush), typeof(SolidColorBrush), typeof(ChartRangeBase),
        ChartProperty.Metadata(null, static _ => ChartPalette.OutlineBrushProperty));

    /// <summary>Identifies the <see cref="OutlineThickness"/> dependency property.</summary>
    public static readonly DependencyProperty OutlineThicknessProperty = DependencyProperty.Register(
        nameof(OutlineThickness), typeof(double), typeof(ChartRangeBase),
        ChartProperty.Metadata(1d, static _ => ChartPalette.OutlineThicknessProperty));

    /// <summary>Identifies the <see cref="SelectionMode"/> dependency property.</summary>
    public static readonly DependencyProperty SelectionModeProperty = DependencyProperty.Register(
        nameof(SelectionMode), typeof(ListViewSelectionMode), typeof(ChartRangeBase),
        ChartProperty.Metadata(ListViewSelectionMode.None, static _ => ChartSelection.ModeProperty));

    /// <summary>Identifies the <see cref="SelectionUnit"/> dependency property.</summary>
    public static readonly DependencyProperty SelectionUnitProperty = DependencyProperty.Register(
        nameof(SelectionUnit), typeof(ChartSelectionUnit), typeof(ChartRangeBase),
        ChartProperty.Metadata(ChartSelectionUnit.Series, static _ => ChartSelection.UnitProperty));

    /// <summary>Identifies the <see cref="SelectedIndex"/> dependency property.</summary>
    public static readonly DependencyProperty SelectedIndexProperty = DependencyProperty.Register(
        nameof(SelectedIndex), typeof(int), typeof(ChartRangeBase),
        ChartProperty.Metadata(-1, static _ => ChartSelection.SelectedIndexProperty));

    /// <summary>Identifies the <see cref="SelectedItem"/> dependency property.</summary>
    public static readonly DependencyProperty SelectedItemProperty = DependencyProperty.Register(
        nameof(SelectedItem), typeof(ChartSelectionItem), typeof(ChartRangeBase),
        ChartProperty.Metadata(null, static _ => ChartSelection.SelectedItemProperty));

    /// <summary>Identifies the <see cref="SelectionEffect"/> dependency property.</summary>
    public static readonly DependencyProperty SelectionEffectProperty = DependencyProperty.Register(
        nameof(SelectionEffect), typeof(ChartSelectionEffect), typeof(ChartRangeBase),
        ChartProperty.Metadata(ChartSelectionEffect.DimOthers, static _ => ChartSelection.SelectionEffectProperty));

    /// <summary>Identifies the <see cref="SelectionOutlinePen"/> dependency property.</summary>
    public static readonly DependencyProperty SelectionOutlinePenProperty = DependencyProperty.Register(
        nameof(SelectionOutlinePen), typeof(ChartPen), typeof(ChartRangeBase),
        ChartProperty.Metadata(null, static _ => ChartSelection.OutlinePenProperty));

    /// <summary>Identifies the <see cref="SelectionOutlineBrush"/> dependency property.</summary>
    public static readonly DependencyProperty SelectionOutlineBrushProperty = DependencyProperty.Register(
        nameof(SelectionOutlineBrush), typeof(SolidColorBrush), typeof(ChartRangeBase),
        ChartProperty.Metadata(null, static _ => ChartSelection.OutlineBrushProperty));

    /// <summary>Identifies the <see cref="HoverEffect"/> dependency property.</summary>
    public static readonly DependencyProperty HoverEffectProperty = DependencyProperty.Register(
        nameof(HoverEffect), typeof(ChartHighlightEffect), typeof(ChartRangeBase),
        ChartProperty.Metadata(ChartHighlightEffect.None, static _ => ChartSelection.HoverEffectProperty));

    /// <summary>Identifies the <see cref="IsInspectionEnabled"/> dependency property.</summary>
    public static readonly DependencyProperty IsInspectionEnabledProperty = DependencyProperty.Register(
        nameof(IsInspectionEnabled), typeof(bool), typeof(ChartRangeBase),
        ChartProperty.Metadata(true, static _ => ChartInspection.IsEnabledProperty));

    /// <summary>Identifies the <see cref="InspectionTemplate"/> dependency property.</summary>
    public static readonly DependencyProperty InspectionTemplateProperty = DependencyProperty.Register(
        nameof(InspectionTemplate), typeof(DataTemplate), typeof(ChartRangeBase),
        ChartProperty.Metadata(null, static _ => ChartInspection.ContentTemplateProperty));

    /// <summary>Identifies the <see cref="InspectionHoverDelay"/> dependency property.</summary>
    public static readonly DependencyProperty InspectionHoverDelayProperty = DependencyProperty.Register(
        nameof(InspectionHoverDelay), typeof(TimeSpan), typeof(ChartRangeBase),
        ChartProperty.Metadata(TimeSpan.FromMilliseconds(200), static _ => ChartInspection.HoverDelayProperty));

    /// <summary>Identifies the <see cref="InspectorCardTransitionDuration"/> dependency property.</summary>
    public static readonly DependencyProperty InspectorCardTransitionDurationProperty = DependencyProperty.Register(
        nameof(InspectorCardTransitionDuration), typeof(TimeSpan), typeof(ChartRangeBase),
        ChartProperty.Metadata(TimeSpan.FromMilliseconds(90), static _ => ChartInspection.TransitionDurationProperty));

    /// <summary>Identifies the <see cref="AnimationMode"/> dependency property.</summary>
    public static readonly DependencyProperty AnimationModeProperty = DependencyProperty.Register(
        nameof(AnimationMode), typeof(ChartAnimationMode), typeof(ChartRangeBase),
        ChartProperty.Metadata(ChartAnimationMode.System, static _ => ChartMotion.ModeProperty));

    /// <summary>Identifies the <see cref="ContextMenuProvider"/> dependency property.</summary>
    public static readonly DependencyProperty ContextMenuProviderProperty = DependencyProperty.Register(
        nameof(ContextMenuProvider), typeof(IChartContextMenuProvider), typeof(ChartRangeBase),
        ChartProperty.Metadata(null, static _ => ChartContextMenu.ProviderProperty));

    internal Dictionary<DependencyProperty, DependencyProperty> PropertyMirrors { get; } = [];

    /// <summary>Formats a readout row for the inspector and context menu. Return null to retain the default text.</summary>
    public ChartValueFormatter? InspectionFormatter
    {
        get => (ChartValueFormatter?)this.GetValue(InspectionFormatterProperty);
        set => this.SetValue(InspectionFormatterProperty, value);
    }

    /// <summary>Formats visible legend values. Return null to retain the default text.</summary>
    public ChartValueFormatter? LegendValueFormatter
    {
        get => (ChartValueFormatter?)this.GetValue(LegendValueFormatterProperty);
        set => this.SetValue(LegendValueFormatterProperty, value);
    }

    /// <summary>Formats accessible readings. Keyboard announcements default to the inspection text. Return null to retain the default text.</summary>
    public ChartValueFormatter? AutomationFormatter
    {
        get => (ChartValueFormatter?)this.GetValue(AutomationFormatterProperty);
        set => this.SetValue(AutomationFormatterProperty, value);
    }

    /// <summary>Gets or sets the data labels. Null preserves the chart's own label settings.</summary>
    public ChartLabel? DataLabel
    {
        get => (ChartLabel?)this.GetValue(DataLabelProperty);
        set => this.SetValue(DataLabelProperty, value);
    }

    /// <summary>Gets or sets the chart color set. Null uses the default palette.</summary>
    public ChartColorSet? Palette
    {
        get => (ChartColorSet?)this.GetValue(PaletteProperty);
        set => this.SetValue(PaletteProperty, value);
    }

    /// <summary>Gets or sets the wrap behavior for built-in categorical palettes. Defaults to Adaptive.</summary>
    public ChartPaletteCycleMode PaletteCycleMode
    {
        get => (ChartPaletteCycleMode)this.GetValue(PaletteCycleModeProperty);
        set => this.SetValue(PaletteCycleModeProperty, value);
    }

    /// <summary>Gets or sets the shared key assignments for automatic palette colors. Null uses source order.</summary>
    public ChartPaletteMap? PaletteMap
    {
        get => (ChartPaletteMap?)this.GetValue(PaletteMapProperty);
        set => this.SetValue(PaletteMapProperty, value);
    }

    /// <summary>Gets or sets the appearance applied before series and item overrides.</summary>
    public ChartAppearance? Appearance
    {
        get => (ChartAppearance?)this.GetValue(AppearanceProperty);
        set => this.SetValue(AppearanceProperty, value);
    }

    /// <summary>Gets or sets the interior treatment for marks.</summary>
    public ChartFillMode FillMode
    {
        get => (ChartFillMode)this.GetValue(FillModeProperty);
        set => this.SetValue(FillModeProperty, value);
    }

    /// <summary>Gets or sets the default outline brush for marks.</summary>
    public SolidColorBrush? OutlineBrush
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
        get => (SolidColorBrush?)this.GetValue(OutlineBrushProperty);
        set => this.SetValue(OutlineBrushProperty, value);
    }

    /// <summary>Gets or sets the default mark outline width in DIPs.</summary>
    public double OutlineThickness
    {
        get => (double)this.GetValue(OutlineThicknessProperty);
        set => this.SetValue(OutlineThicknessProperty, value);
    }

    /// <summary>Gets or sets the input selection mode. None still allows programmatic selection.</summary>
    public ListViewSelectionMode SelectionMode
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewSelectionMode))]
        get => (ListViewSelectionMode)this.GetValue(SelectionModeProperty);
        set => this.SetValue(SelectionModeProperty, value);
    }

    /// <summary>Gets or sets the requested selection unit. Meters use series interaction for all units.</summary>
    public ChartSelectionUnit SelectionUnit
    {
        get => (ChartSelectionUnit)this.GetValue(SelectionUnitProperty);
        set => this.SetValue(SelectionUnitProperty, value);
    }

    /// <summary>Gets or sets the series index. Use ClearSelection to clear other selection units.</summary>
    public int SelectedIndex
    {
        get => (int)this.GetValue(SelectedIndexProperty);
        set => this.SetValue(SelectedIndexProperty, value);
    }

    /// <summary>Gets the last committed item, or null when the selection is empty.</summary>
    public ChartSelectionItem? SelectedItem => (ChartSelectionItem?)this.GetValue(SelectedItemProperty);

    /// <summary>Gets or sets the persistent selection effects. The default is DimOthers.</summary>
    public ChartSelectionEffect SelectionEffect
    {
        get => (ChartSelectionEffect)this.GetValue(SelectionEffectProperty);
        set => this.SetValue(SelectionEffectProperty, value);
    }

    /// <summary>Gets or sets the pen used to outline selected marks.</summary>
    public ChartPen? SelectionOutlinePen
    {
        get => (ChartPen?)this.GetValue(SelectionOutlinePenProperty);
        set => this.SetValue(SelectionOutlinePenProperty, value);
    }

    /// <summary>Gets or sets the fallback brush for selection outlines.</summary>
    public SolidColorBrush? SelectionOutlineBrush
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
        get => (SolidColorBrush?)this.GetValue(SelectionOutlineBrushProperty);
        set => this.SetValue(SelectionOutlineBrushProperty, value);
    }

    /// <summary>Gets or sets the effect for hovering over the plot. The default is None.</summary>
    public ChartHighlightEffect HoverEffect
    {
        get => (ChartHighlightEffect)this.GetValue(HoverEffectProperty);
        set => this.SetValue(HoverEffectProperty, value);
    }

    /// <summary>Gets or sets whether the chart can display its inspector.</summary>
    public bool IsInspectionEnabled
    {
        get => (bool)this.GetValue(IsInspectionEnabledProperty);
        set => this.SetValue(IsInspectionEnabledProperty, value);
    }

    /// <summary>Gets or sets the template for the inspector content.</summary>
    public DataTemplate? InspectionTemplate
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
        get => (DataTemplate?)this.GetValue(InspectionTemplateProperty);
        set => this.SetValue(InspectionTemplateProperty, value);
    }

    /// <summary>Gets or sets the delay before showing the inspector.</summary>
    public TimeSpan InspectionHoverDelay
    {
        get => (TimeSpan)this.GetValue(InspectionHoverDelayProperty);
        set => this.SetValue(InspectionHoverDelayProperty, value);
    }

    /// <summary>Gets or sets the time for the inspector card to move between anchors.</summary>
    public TimeSpan InspectorCardTransitionDuration
    {
        get => (TimeSpan)this.GetValue(InspectorCardTransitionDurationProperty);
        set => this.SetValue(InspectorCardTransitionDurationProperty, value);
    }

    /// <summary>Gets or sets the animation policy. The default is System.</summary>
    public ChartAnimationMode AnimationMode
    {
        get => (ChartAnimationMode)this.GetValue(AnimationModeProperty);
        set => this.SetValue(AnimationModeProperty, value);
    }

    /// <summary>Gets or sets the provider for the context menu of a chart mark.</summary>
    public IChartContextMenuProvider? ContextMenuProvider
    {
        get => (IChartContextMenuProvider?)this.GetValue(ContextMenuProviderProperty);
        set => this.SetValue(ContextMenuProviderProperty, value);
    }

    /// <summary>Gets the committed items in selection order.</summary>
    public IReadOnlyList<ChartSelectionItem> SelectedItems => ChartSelection.GetSelectedItems(this);

    /// <summary>Gets the last selected measurement, or null for a series selection.</summary>
    public ChartDataPoint? SelectedPoint => this.SelectedItem?.Point;

    private protected ChartRangeBase()
    {
        this.RegisterPropertyChangedCallback(StyleProperty, ChartProperty.OnStyleChanged);
    }

    /// <summary>Occurs when a selection snapshot changes.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    internal void NotifyAutomation<T>(AutomationProperty property, T oldValue, T newValue)
    {
        if (FrameworkElementAutomationPeer.FromElement(this) is { } peer)
        {
            peer.RaisePropertyChangedEvent(property, oldValue, newValue);
        }
    }

    internal void NotifySelectionChanged()
    {
        if (this.PropertyChanged is { } changed)
        {
            changed(this, new(nameof(this.SelectedItems)));
            changed(this, new(nameof(this.SelectedPoint)));
        }
    }

    /// <summary>Clears the committed item selection.</summary>
    public void ClearSelection()
    {
        ChartSelection.Clear(this);
    }

    /// <summary>Selects series by source index. Invalid or hidden indices leave selection unchanged.</summary>
    public bool TrySelectSeriesByIndex(params int[] indices)
    {
        return ChartSelection.TrySelectSeriesByIndex(this, indices);
    }

    /// <summary>Selects series by key. Missing or hidden keys leave selection unchanged.</summary>
    public bool TrySelectSeriesByKey(params string[] keys)
    {
        return ChartSelection.TrySelectSeriesByKey(this, keys);
    }
}
