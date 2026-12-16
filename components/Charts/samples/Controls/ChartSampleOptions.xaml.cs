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
        (nameof(ChartPalette.CreateFromAccent), ChartPalette.CreateFromAccent(Color.FromArgb(255, 96, 74, 206), 6)),
        (nameof(ChartPalette.CreateGradientFromAccent), ChartPalette.CreateGradientFromAccent(Color.FromArgb(255, 96, 74, 206), 6)),
    ];

    internal static string[] PaletteNames => Palettes.Select(palette => palette.Name switch
    {
        nameof(ChartPalette.Default) => ChartStrings.Get("OptionDefault"),
        nameof(ChartPalette.CreateFromAccent) => ChartStrings.Get("OptionIndigo"),
        nameof(ChartPalette.CreateGradientFromAccent) => ChartStrings.Get("OptionIndigoGradient"),
        _ => palette.Name,
    }).ToArray();

    internal static string[] Effects => Names("OptionNone", "OptionDim", "OptionEmphasize", "OptionBothEffects");

    internal static string[] SelectionModes => Names("OptionSingle", "OptionMultiple", "OptionExtended");

    internal static string[] Names(params string[] keys) => Array.ConvertAll(keys, ChartStrings.Get);

    private static readonly ListViewSelectionMode[] Modes =
        [ListViewSelectionMode.None, ListViewSelectionMode.Single, ListViewSelectionMode.Multiple, ListViewSelectionMode.Extended];

    private DependencyProperty? _legendProperty;
    private DependencyProperty? _gridProperty;
    private bool _updating = true;

    public Control? Target
    {
        get => (Control?)this.GetValue(TargetProperty);
        set => this.SetValue(TargetProperty, value);
    }

    public ChartSampleOptions()
    {
        this.InitializeComponent();
        this.PaletteBox.ItemsSource = PaletteNames;
        this.HoverEffectBox.ItemsSource = this.SelectionEffectBox.ItemsSource = Effects;
        this._updating = false;
        this.Loaded += (_, _) => this.UpdateFromTarget();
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
            BarChart => (BarChart.ShowLegendProperty, BarChart.ShowGridProperty),
            LineChart => (LineChart.ShowLegendProperty, LineChart.ShowGridProperty),
            ScatterChart => (ScatterChart.ShowLegendProperty, ScatterChart.ShowGridProperty),
            SpiderChart => (SpiderChart.ShowLegendProperty, null),
            HeatmapChart => (HeatmapChart.ShowLegendProperty, null),
            VerticalUsageBar => (VerticalUsageBar.ShowLegendProperty, null),
            DoughnutGraph => (DoughnutGraph.ShowLegendProperty, null),
            FunnelChart { Presentation: FunnelChartPresentation.Flow } => (FunnelChart.ShowLegendProperty, null),
            _ => (null, null),
        };
        var hasAxes = chart is BarChart or LineChart or ScatterChart or SpiderChart or HeatmapChart;
        var hasPalette = chart is not HeatmapChart { ColorScale: not null };
        this.OutlineSwitch.IsOn = ChartPalette.GetIsOutlineOnly(chart);
        this.MotionSwitch.IsOn = ChartMotion.GetIsEnabled(chart);
        this.HoverEffectBox.SelectedIndex = ChartSelection.GetHighlightOnHover(chart) ? (int)ChartSelection.GetHoverEffect(chart) : 0;
        this.SelectionModeBox.SelectedIndex = Array.IndexOf(Modes, ChartSelection.GetMode(chart));
        string[] units = chart switch
        {
            BarChart => Names("OptionSeries", "OptionBar", "OptionCategory"),
            HeatmapChart => Names("OptionRow", "OptionCell", "OptionColumn"),
            LineChart or ScatterChart => Names("OptionSeries", "OptionPoint"),
            IcicleChart or TreemapChart or SunburstChart => Names("OptionBranch", "OptionNode"),
            _ => [],
        };
        this.SelectionUnitBox.ItemsSource = units;
        this.SelectionUnitBox.Visibility = VisibilityFor(units.Length > 0);
        this.SelectionUnitBox.SelectedIndex = units.Length > 0 ? (int)ChartSelection.GetUnit(chart) : -1;
        this.SelectionEffectBox.SelectedIndex = (int)ChartSelection.GetSelectionEffect(chart);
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
        this.LegendHighlightSwitch.Visibility = VisibilityFor(hasSeriesLegend);
        this.LegendValueBox.Visibility = VisibilityFor(hasSeriesLegend && chart is not SpiderChart);

        var axes = ChartAxisAppearance.GetPresentation(chart);
        this.AxesBox.SelectedIndex = (int)axes;
        this.UpdateGridVisibility(axes);
        this.GridSwitch.IsOn = this._gridProperty is { } grid && (bool)chart.GetValue(grid);
        this.PaletteBox.SelectedIndex = Array.FindIndex(Palettes, palette => palette.Colors == ChartPalette.GetColors(chart));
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
        this.LegendHighlightSwitch.IsOn = ChartLegend.GetHighlightOnHover(chart);
        this.LegendToggleSwitch.Visibility = VisibilityFor(chart is BarChart or LineChart or ScatterChart);
        this.LegendToggleSwitch.IsOn = ChartSeriesVisibility.GetToggleOnLegendTap(chart);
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
        this.ChangeToggle(ChartPalette.IsOutlineOnlyProperty, this.OutlineSwitch);
    }

    private void OnPaletteChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!this._updating && this.Target is { } chart && this.PaletteBox.SelectedIndex >= 0)
        {
            ChartPalette.SetColors(chart, Palettes[this.PaletteBox.SelectedIndex].Colors);
        }
    }

    private void OnGridToggled(object sender, RoutedEventArgs args)
    {
        this.ChangeToggle(this._gridProperty, (ToggleSwitch)sender);
    }

    private void OnLegendToggled(object sender, RoutedEventArgs args)
    {
        this.ChangeToggle(this._legendProperty, (ToggleSwitch)sender);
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

    private void OnMotionToggled(object sender, RoutedEventArgs args)
    {
        this.ChangeToggle(ChartMotion.IsEnabledProperty, this.MotionSwitch);
    }

    private void OnLegendToggleChanged(object sender, RoutedEventArgs args)
    {
        this.ChangeToggle(ChartSeriesVisibility.ToggleOnLegendTapProperty, this.LegendToggleSwitch);
        if (!this._updating && !this.LegendToggleSwitch.IsOn && this.Target is { } chart)
        {
            ChartSeriesVisibility.ShowAll(chart);
        }
    }

    private void OnHoverEffectChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!this._updating && this.Target is { } chart && this.HoverEffectBox.SelectedIndex >= 0)
        {
            ChartSelection.SetHoverEffect(chart, (ChartHighlightEffect)this.HoverEffectBox.SelectedIndex);
            ChartSelection.SetHighlightOnHover(chart, this.HoverEffectBox.SelectedIndex > 0);
        }
    }

    private void OnSelectionOutlineToggled(object sender, RoutedEventArgs args)
    {
        if (!this._updating && this.Target is { } chart && ChartSelection.GetUnit(chart) != ChartSelectionUnit.Series)
        {
            this.SelectionEffectBox.SelectedIndex = (int)ChartHighlightEffect.None;
        }

        this.ChangeToggle(ChartSelection.ShowOutlineProperty, this.SelectionOutlineSwitch);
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
                ChartSelection.SetUnit(chart, ChartSelectionUnit.Series);
            }
            else if (this.SelectionUnitBox.SelectedIndex >= 0)
            {
                ChartSelection.SetUnit(chart, (ChartSelectionUnit)this.SelectionUnitBox.SelectedIndex);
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
            ChartSelection.SetSelectionEffect(chart, (ChartHighlightEffect)this.SelectionEffectBox.SelectedIndex);
        }
    }

    private void UpdateSelectionOptions(Control chart)
    {
        var enabled = ChartSelection.GetMode(chart) != ListViewSelectionMode.None;
        var series = ChartSelection.GetUnit(chart) == ChartSelectionUnit.Series;
        this.SelectionUnitBox.IsEnabled = this.SelectionOutlineSwitch.IsEnabled = this.SelectionEffectBox.IsEnabled = enabled;
        this.HoverEffectBox.Visibility = this.SelectionEffectBox.Visibility = VisibilityFor(series);
        var updating = this._updating;
        this._updating = true;
        this.SelectionOutlineSwitch.IsOn = ChartSelection.GetShowOutline(chart)
            || (!series && ChartSelection.GetSelectionEffect(chart) != ChartHighlightEffect.None);
        this._updating = updating;
    }

    private void OnLegendHighlightToggled(object sender, RoutedEventArgs args)
    {
        this.ChangeToggle(ChartLegend.HighlightOnHoverProperty, (ToggleSwitch)sender);
    }

    private void ChangeToggle(DependencyProperty? property, ToggleSwitch toggle)
    {
        if (!this._updating && this.Target is { } chart && property is not null)
        {
            chart.SetValue(property, toggle.IsOn);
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
        this.GridSwitch.Visibility = VisibilityFor(this._gridProperty is not null && axes == ChartAxisPresentation.Standard);
    }

    private static Visibility VisibilityFor(bool visible)
    {
        return visible ? Visibility.Visible : Visibility.Collapsed;
    }
}
