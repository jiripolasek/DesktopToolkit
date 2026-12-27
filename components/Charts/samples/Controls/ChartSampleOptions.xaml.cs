// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Charts;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Controls;

public sealed partial class ChartSampleOptions : UserControl
{
    public static readonly DependencyProperty TargetProperty = DependencyProperty.Register(
        nameof(Target), typeof(Control), typeof(ChartSampleOptions),
        new PropertyMetadata(null, static (sender, _) => ((ChartSampleOptions)sender).UpdateFromTarget()));

    internal static readonly (string Name, ChartColorSet? Colors)[] Palettes =
    [
        ("Default", null),
        ("Vivid", ChartPalette.Vivid),
        ("Soft", ChartPalette.Soft),
        ("Earth", ChartPalette.Earth),
        ("Sunset", ChartPalette.Sunset),
        ("Papaya", ChartPalette.Papaya),
        (nameof(ChartPalette.Signal), ChartPalette.Signal),
        (nameof(ChartPalette.Prism), ChartPalette.Prism),
        (nameof(ChartPalette.Aurora), ChartPalette.Aurora),
        (nameof(ChartPalette.Tide), ChartPalette.Tide),
        (nameof(ChartPalette.Balance), ChartPalette.Balance),
        (nameof(ChartPalette.ActivityGreen), ChartPalette.ActivityGreen),
        (nameof(ChartPalette.CreateFromAccent), ChartPalette.CreateFromAccent(Color.FromArgb(255, 96, 74, 206), 6)),
        (nameof(ChartPalette.CreateGradientFromAccent), ChartPalette.CreateGradientFromAccent(Color.FromArgb(255, 96, 74, 206), 6)),
    ];

    private static readonly ListViewSelectionMode[] Modes =
        [ListViewSelectionMode.None, ListViewSelectionMode.Single, ListViewSelectionMode.Multiple, ListViewSelectionMode.Extended];

    private readonly (string Name, ChartColorSet? Colors)[] _palettes = Palettes;

    private DependencyProperty? _legendProperty;
    private DependencyProperty? _gridProperty;
    private bool _updating = true;

    internal static string[] PaletteNames => Palettes.Select(palette => palette.Name switch
    {
        nameof(ChartPalette.Default) => ChartStrings.Get("OptionDefault"),
        nameof(ChartPalette.CreateFromAccent) => ChartStrings.Get("OptionIndigo"),
        nameof(ChartPalette.CreateGradientFromAccent) => ChartStrings.Get("OptionIndigoGradient"),
        _ => palette.Name,
    }).ToArray();

    internal static string[] Effects => Names("OptionNone", "OptionDim", "OptionEmphasize", "OptionBothEffects");

    internal static string[] SelectionModes => Names("OptionSingle", "OptionMultiple", "OptionExtended");

    internal static string[] GridVisibilityOptions => Names("OptionAuto", "OptionVisible", "OptionHidden");

    internal static string[] AnimationOptions => Names("OptionSystem", "OptionAlways", "OptionNever");

    public Control? Target
    {
        get => (Control?)this.GetValue(TargetProperty);
        set => this.SetValue(TargetProperty, value);
    }

    public ChartSampleOptions()
    {
        this.InitializeComponent();
        this.PaletteBox.ItemsSource = PaletteNames;
        this.LegendHoverEffectBox.ItemsSource = this.HoverEffectBox.ItemsSource = this.SelectionEffectBox.ItemsSource = Effects;
        this.GridVisibilityBox.ItemsSource = GridVisibilityOptions;
        this.AnimationModeBox.ItemsSource = AnimationOptions;
        this._updating = false;
        this.Loaded += (_, _) => this.UpdateFromTarget();
    }

    internal ChartSampleOptions(string name, ChartColorSet palette)
        : this()
    {
        this._palettes = [.. Palettes, (name, palette)];
        this.PaletteBox.ItemsSource = PaletteNames.Append(name).ToArray();
    }

    internal static string[] Names(params string[] keys)
    {
        return Array.ConvertAll(keys, ChartStrings.Get);
    }

    internal void UpdateFromTarget()
    {
        if (this._updating || this.Target is not { } chart)
        {
            return;
        }

        this._updating = true;
        (this._legendProperty, this._gridProperty) = chart switch
        {
            BarChart => (BarChart.ShowLegendProperty, BarChart.GridLineVisibilityProperty),
            LineChart => (LineChart.ShowLegendProperty, LineChart.GridLineVisibilityProperty),
            ScatterChart => (ScatterChart.ShowLegendProperty, ScatterChart.GridLineVisibilityProperty),
            SpiderChart => (SpiderChart.ShowLegendProperty, null),
            HeatmapChart => (HeatmapChart.ShowLegendProperty, null),
            VerticalUsageBar meter => (VerticalUsageBar.ShowLegendProperty,
                meter.Presentation == UsageBarPresentation.Compact ? null : VerticalUsageBar.GridLineVisibilityProperty),
            DoughnutGraph => (DoughnutGraph.ShowLegendProperty, null),
            FunnelChart { Presentation: FunnelChartPresentation.Flow } => (FunnelChart.ShowLegendProperty, null),
            _ => (null, null),
        };
        var hasAxes = chart is BarChart or LineChart or ScatterChart or SpiderChart or HeatmapChart;
        var hasPalette = chart is not HeatmapChart { ColorScale: not null };
        this.OutlineSwitch.IsOn = ChartPalette.GetFillMode(chart) == ChartFillMode.OutlineOnly;
        this.AnimationModeBox.SelectedIndex = (int)ChartMotion.GetMode(chart);
        this.HoverEffectBox.SelectedIndex = (int)ChartSelection.GetHoverEffect(chart);
        this.SelectionModeBox.SelectedIndex = Array.IndexOf(Modes, ChartSelection.GetMode(chart));
        string[] units = chart switch
        {
            BarChart => Names("OptionSeries", "OptionBar", "OptionCategory"),
            HeatmapChart => Names("OptionRow", "OptionCell", "OptionColumn"),
            LineChart or ScatterChart => Names("OptionSeries", "OptionPoint"),
            SankeyChart => Names("OptionSourceNode", "OptionNodeOrLink"),
            IcicleChart or TreemapChart or SunburstChart => Names("OptionBranch", "OptionNode"),
            _ => [],
        };
        this.SelectionUnitBox.ItemsSource = units;
        this.SelectionUnitBox.Visibility = VisibilityFor(units.Length > 0);
        this.SelectionUnitBox.SelectedIndex = units.Length > 0 ? (int)ChartSelection.GetUnit(chart) : -1;
        this.UpdateSelectionOptions(chart);
        this.AxesBox.Visibility = VisibilityFor(hasAxes);
        this.SubtleAxesItem.Visibility = VisibilityFor(chart is not HeatmapChart);
        this.PaletteBox.Visibility = VisibilityFor(hasPalette);
        var hasLegend = this._legendProperty is not null;
        this.SelectionItem.Visibility = VisibilityFor(chart is not (TreemapChart or IcicleChart or SunburstChart));
        this.LegendItem.Visibility = VisibilityFor(hasLegend);
        if (this.Sections.SelectedItem is not { Visibility: Visibility.Visible })
        {
            this.Sections.SelectedItem = this.DisplayItem;
        }

        this.UpdateSections();

        this.LegendOptions.Visibility = VisibilityFor(hasLegend);
        var hasSeriesLegend = chart is not HeatmapChart;
        this.LegendLayoutBox.Visibility = VisibilityFor(hasSeriesLegend);
        this.LegendSpacingSlider.Visibility = VisibilityFor(hasSeriesLegend);
        this.LegendHoverEffectBox.Visibility = VisibilityFor(hasSeriesLegend);
        this.LegendValueBox.Visibility = VisibilityFor(hasSeriesLegend && chart is not SpiderChart);

        var axes = ChartAxisAppearance.GetPresentation(chart);
        this.AxesBox.SelectedIndex = (int)axes;
        this.UpdateGridVisibility(axes);
        this.GridVisibilityBox.SelectedIndex = this._gridProperty is { } grid ? (int)(ChartGridLineVisibility)chart.GetValue(grid) : -1;
        this.PaletteBox.SelectedIndex = Array.FindIndex(this._palettes, palette => palette.Colors == ChartPalette.GetColors(chart));
        this.LegendSwitch.IsOn = this._legendProperty is { } legend && (bool)chart.GetValue(legend);
        this.LegendLayoutBox.SelectedIndex = (int)ChartLegend.GetLayout(chart);
        this.LegendAlignmentBox.SelectedIndex = ChartLegend.GetAlignment(chart) switch
        {
            HorizontalAlignment.Center => 1,
            HorizontalAlignment.Right => 2,
            _ => 0,
        };
        this.LegendSpacingSlider.Value = ChartLegend.GetItemSpacing(chart);
        this.LegendValueBox.SelectedIndex = (int)ChartLegend.GetValueMode(chart);
        this.LegendHoverEffectBox.SelectedIndex = (int)ChartLegend.GetHoverEffect(chart);
        this.LegendToggleSwitch.Visibility = VisibilityFor(chart is BarChart or LineChart or ScatterChart);
        this.LegendToggleSwitch.IsOn = ChartSeriesVisibility.GetLegendTapAction(chart) == ChartLegendTapAction.ToggleVisibility;
        this.InspectorSwitch.IsOn = ChartInspection.GetIsEnabled(chart);
        this.HoverDelaySlider.Value = ChartInspection.GetHoverDelay(chart).TotalMilliseconds;
        this.SlideDurationSlider.Value = ChartInspection.GetTransitionDuration(chart).TotalMilliseconds;
        this._updating = false;
    }

    private void OnSectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (!this._updating)
        {
            this.UpdateSections();
        }
    }

    private void UpdateSections()
    {
        this.DisplaySection.Visibility = VisibilityFor(ReferenceEquals(this.Sections.SelectedItem, this.DisplayItem));
        this.LegendSection.Visibility = VisibilityFor(ReferenceEquals(this.Sections.SelectedItem, this.LegendItem));
        this.InspectorSection.Visibility = VisibilityFor(ReferenceEquals(this.Sections.SelectedItem, this.InspectorItem));
        this.SelectionSection.Visibility = VisibilityFor(ReferenceEquals(this.Sections.SelectedItem, this.SelectionItem));
    }

    private void OnAxesChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!this._updating && this.Target is { } chart && this.AxesBox.SelectedIndex >= 0)
        {
            var axes = (ChartAxisPresentation)this.AxesBox.SelectedIndex;
            ChartAxisAppearance.SetPresentation(chart, axes);
            this.UpdateGridVisibility(axes);
        }
    }

    private void OnOutlineToggled(object sender, RoutedEventArgs args)
    {
        if (!this._updating && this.Target is { } chart)
        {
            ChartPalette.SetFillMode(chart, this.OutlineSwitch.IsOn ? ChartFillMode.OutlineOnly : ChartFillMode.Filled);
        }
    }

    private void OnPaletteChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!this._updating && this.Target is { } chart && this.PaletteBox.SelectedIndex >= 0)
        {
            ChartPalette.SetColors(chart, this._palettes[this.PaletteBox.SelectedIndex].Colors);
        }
    }

    private void OnGridVisibilityChanged(object sender, SelectionChangedEventArgs args)
    {
        var index = this.GridVisibilityBox.SelectedIndex;
        if (!this._updating && this.Target is { } chart && this._gridProperty is { } grid && index >= 0)
        {
            chart.SetValue(grid, (ChartGridLineVisibility)index);
        }
    }

    private void OnLegendToggled(object sender, RoutedEventArgs args)
    {
        if (!this._updating && this.Target is { } chart && this._legendProperty is { } legend)
        {
            chart.SetValue(legend, this.LegendSwitch.IsOn);
        }
    }

    private void OnLegendLayoutChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!this._updating && this.Target is { } chart && this.LegendLayoutBox.SelectedIndex >= 0)
        {
            ChartLegend.SetLayout(chart, (ChartLegendLayout)this.LegendLayoutBox.SelectedIndex);
        }
    }

    private void OnLegendAlignmentChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!this._updating && this.Target is { } chart && this.LegendAlignmentBox.SelectedIndex >= 0)
        {
            ChartLegend.SetAlignment(
                chart, this.LegendAlignmentBox.SelectedIndex switch
                {
                    1 => HorizontalAlignment.Center,
                    2 => HorizontalAlignment.Right,
                    _ => HorizontalAlignment.Left,
                });
        }
    }

    private void OnLegendSpacingChanged(object sender, RangeBaseValueChangedEventArgs args)
    {
        if (!this._updating && this.Target is { } chart)
        {
            ChartLegend.SetItemSpacing(chart, args.NewValue);
        }
    }

    private void OnLegendValueChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!this._updating && this.Target is { } chart && this.LegendValueBox.SelectedIndex >= 0)
        {
            ChartLegend.SetValueMode(chart, (ChartLegendValueMode)this.LegendValueBox.SelectedIndex);
        }
    }

    private void OnAnimationModeChanged(object sender, SelectionChangedEventArgs args)
    {
        var index = this.AnimationModeBox.SelectedIndex;
        if (!this._updating && this.Target is { } chart && index >= 0)
        {
            ChartMotion.SetMode(chart, (ChartAnimationMode)index);
        }
    }

    private void OnLegendToggleChanged(object sender, RoutedEventArgs args)
    {
        if (!this._updating && this.Target is { } chart)
        {
            ChartSeriesVisibility.SetLegendTapAction(
                chart, this.LegendToggleSwitch.IsOn ? ChartLegendTapAction.ToggleVisibility : ChartLegendTapAction.Auto);
            if (!this.LegendToggleSwitch.IsOn)
            {
                ChartSeriesVisibility.ShowAll(chart);
            }
        }
    }

    private void OnHoverEffectChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!this._updating && this.Target is { } chart && this.HoverEffectBox.SelectedIndex >= 0)
        {
            ChartSelection.SetHoverEffect(chart, (ChartHighlightEffect)this.HoverEffectBox.SelectedIndex);
        }
    }

    private void OnSelectionOutlineToggled(object sender, RoutedEventArgs args)
    {
        if (!this._updating && this.Target is { } chart)
        {
            var effect = HasSelectionEffect(chart) ? ChartSelection.GetSelectionEffect(chart) : ChartSelectionEffect.None;
            ChartSelection.SetSelectionEffect(
                chart, this.SelectionOutlineSwitch.IsOn ? effect | ChartSelectionEffect.Outline : effect & ~ChartSelectionEffect.Outline);
        }
    }

    private void OnSelectionModeChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!this._updating && this.Target is { } chart && this.SelectionModeBox.SelectedIndex >= 0)
        {
            var mode = Modes[this.SelectionModeBox.SelectedIndex];
            ChartSelection.SetMode(chart, mode);
            if (mode == ListViewSelectionMode.None)
            {
                ChartSelection.Clear(chart);
            }

            this.UpdateSelectionOptions(chart);
        }
    }

    private void OnSelectionUnitChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!this._updating && this.Target is { } chart && this.SelectionUnitBox.SelectedIndex >= 0)
        {
            ChartSelection.SetUnit(chart, (ChartSelectionUnit)this.SelectionUnitBox.SelectedIndex);
            this.UpdateSelectionOptions(chart);
        }
    }

    private void OnSelectionEffectChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!this._updating && this.Target is { } chart && this.SelectionEffectBox.SelectedIndex >= 0)
        {
            var outline = ChartSelection.GetSelectionEffect(chart) & ChartSelectionEffect.Outline;
            ChartSelection.SetSelectionEffect(chart, (ChartSelectionEffect)this.SelectionEffectBox.SelectedIndex | outline);
        }
    }

    private static bool HasSelectionEffect(Control chart)
    {
        return chart is SankeyChart || ChartSelection.GetUnit(chart) == ChartSelectionUnit.Series;
    }

    private void UpdateSelectionOptions(Control chart)
    {
        var enabled = ChartSelection.GetMode(chart) != ListViewSelectionMode.None;
        var hasEffect = HasSelectionEffect(chart);
        this.SelectionUnitBox.IsEnabled = this.SelectionOutlineSwitch.IsEnabled = this.SelectionEffectBox.IsEnabled = enabled;
        this.HoverEffectBox.Visibility = VisibilityFor(ChartSelection.GetUnit(chart) == ChartSelectionUnit.Series);
        this.SelectionEffectBox.Visibility = VisibilityFor(hasEffect);
        var updating = this._updating;
        this._updating = true;
        var effect = ChartSelection.GetSelectionEffect(chart);
        this.SelectionEffectBox.SelectedIndex = (int)(effect & ChartSelectionEffect.EmphasizeAndDimOthers);
        this.SelectionOutlineSwitch.IsOn = (effect & ChartSelectionEffect.Outline) != 0
                                           || (!hasEffect && effect != ChartSelectionEffect.None);
        this._updating = updating;
    }

    private void OnLegendHoverEffectChanged(object sender, SelectionChangedEventArgs args)
    {
        var index = this.LegendHoverEffectBox.SelectedIndex;
        if (!this._updating && this.Target is { } chart && index >= 0)
        {
            ChartLegend.SetHoverEffect(chart, (ChartHighlightEffect)index);
        }
    }

    private void OnInspectorToggled(object sender, RoutedEventArgs args)
    {
        if (!this._updating && this.Target is { } chart)
        {
            ChartInspection.SetIsEnabled(chart, ((ToggleSwitch)sender).IsOn);
        }
    }

    private void OnHoverDelayChanged(object sender, RangeBaseValueChangedEventArgs args)
    {
        if (!this._updating && this.Target is { } chart)
        {
            ChartInspection.SetHoverDelay(chart, TimeSpan.FromMilliseconds(args.NewValue));
        }
    }

    private void OnSlideDurationChanged(object sender, RangeBaseValueChangedEventArgs args)
    {
        if (!this._updating && this.Target is { } chart)
        {
            ChartInspection.SetTransitionDuration(chart, TimeSpan.FromMilliseconds(args.NewValue));
        }
    }

    private void UpdateGridVisibility(ChartAxisPresentation axes)
    {
        this.GridVisibilityBox.Visibility = VisibilityFor(this._gridProperty is not null && axes == ChartAxisPresentation.Standard);
    }

    private static Visibility VisibilityFor(bool visible)
    {
        return visible ? Visibility.Visible : Visibility.Collapsed;
    }
}
