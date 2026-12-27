// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Charts;
using JPSoftworks.DesktopToolkit.Controls.Demo.Controls;
using JPSoftworks.DesktopToolkit.Controls.Demo.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Pages;

public sealed partial class ChartPalettesPage : Page
{
    private static readonly ChartAppearance Hollow = new() { FillMode = ChartFillMode.OutlineOnly, StrokeThickness = 2 };
    private static readonly ChartAppearance Filled = new() { FillMode = ChartFillMode.Filled };
    private static readonly ChartAppearance Contrast = new() { StrokeMode = ChartStrokeMode.Contrast };
    private readonly List<(Grid Panel, Control Second, TextBlock FirstName, TextBlock SecondName)> _pairs = [];
    private readonly List<(Control Chart, string Title)> _first = [];
    private readonly List<(Control Chart, string Title)> _second = [];
    private readonly Color[] _accents = [Color.FromArgb(255, 96, 74, 206), Color.FromArgb(255, 96, 74, 206)];
    private Control? _selectedChart;
    private bool? _stacked;
    private bool _syncing;

    public ChartPalettesPage()
    {
        this.InitializeComponent();
        this.SampleLayout.PageHeader.PreviewThemeTarget = this.SampleLayout.PreviewArea;
        this.FirstPalette.ItemsSource = this.SecondPalette.ItemsSource = ChartSampleOptions.PaletteNames;
        this.FirstPalette.SelectedItem = nameof(ChartPalette.Sunset);
        this.SecondPalette.SelectedItem = nameof(ChartPalette.Papaya);
        this.HoverEffect.ItemsSource = this.SelectionEffect.ItemsSource = ChartSampleOptions.Effects;
        this.HoverEffect.SelectedIndex = this.SelectionEffect.SelectedIndex = (int)ChartHighlightEffect.DimOthers;
        this.SelectionModeBox.ItemsSource = ChartSampleOptions.SelectionModes;
        this.MarkerShapeBox.ItemsSource = ChartSampleOptions.Names(
            "OptionDefault", "OptionCircle", "OptionSquare", "OptionDiamond", "OptionTriangle");
        this.SelectionModeBox.SelectedIndex = this.MarkerShapeBox.SelectedIndex = this.ScatterDrag.SelectedIndex = 0;
        this.CreateExamples();
        this.InitializeExplorer();
        this.UpdateInteractions();
        foreach (var picker in new[]
                 {
                     this.HoverEffect, this.SelectionEffect, this.SelectionModeBox, this.ScatterDrag, this.MarkerShapeBox
                 })
        {
            picker.SelectionChanged += this.OnInteractionChanged;
        }

        foreach (var option in new[]
                 {
                     this.PreviewSeries, this.SelectSeries, this.OutlineSelection, this.SelectPoints, this.ContrastBorders,
                     this.ToggleVisibility, this.ValueLabels, this.ThresholdTracks, this.ReduceMotion,
                 })
        {
            option.Checked += this.OnInteractionChanged;
            option.Unchecked += this.OnInteractionChanged;
        }

        this.UpdatePalettes();
        this.Loaded += (_, _) => this.UpdatePalettes();
        this.FirstPalette.SelectionChanged += (_, _) => this.ApplyPalette(this.FirstPalette, this.FirstColors, this._first);
        this.SecondPalette.SelectionChanged += (_, _) => this.ApplyPalette(this.SecondPalette, this.SecondColors, this._second);
        this.SampleLayout.PreviewArea.ActualThemeChanged += (_, _) =>
        {
            this.UpdateSwatches(this.FirstColors, ChartPalette.GetColors(this._first[0].Chart)!);
            this.UpdateSwatches(this.SecondColors, ChartPalette.GetColors(this._second[0].Chart)!);
            this.UpdateExplorer();
        };
    }

    private void CreateExamples()
    {
        var visitors = new BarChartData(
            ["Mon", "Tue", "Wed", "Thu", "Fri"], [
                new("Desktop", [56, 76, 62, 94, 72]) { Key = "desktop" }, new("Mobile", [37, 57, 84, 64, 86]) { Key = "mobile" },
                new("Tablet", [24, 38, 42, 33, 54]) { Key = "tablet" }
            ], ["mon", "tue", "wed", "thu", "fri"]);
        this.AddPair("BarChartPage.Title", 190, () => new BarChart { Data = visitors, Maximum = 100 });

        var trends = new LineChartData(
        [
            Trend("Desktop", "desktop", [38, 51, 47, 66, 72]),
            Trend("Mobile", "mobile", [24, 32, 40, 38, 52]),
            Trend("Tablet", "tablet", [15, 22, 19, 29, 34])
        ]);

        LineChartSeries Trend(string name, string key, double[] values)
        {
            return new(
                name, values.Select((value, i) => new LineChartPoint(i + 1, value) { Key = visitors.CategoryKeys![i] }).ToArray())
            {
                Key = key
            };
        }

        this.AddPair(
            "LineChartPage.Title", 200,
            () => new LineChart
            {
                Data = trends,
                AreaFillMode = ChartAreaFillMode.Zero,
                Interpolation = LineChartInterpolation.Monotone,
                XAxis = new ChartAxisOptions(1, 5)
                {
                    TickFormatter = value =>
                        value == (int)value && value is >= 1 and <= 5 ? visitors.Categories[(int)value - 1] : string.Empty,
                },
            });
        var hourly = LineChartPage.CreateRequestData(includeGaps: false);
        this.AddPair(
            "LineChartStackedExample.Header", 214,
            () => new LineChart
            {
                Data = hourly,
                Interpolation = LineChartInterpolation.Monotone,
                Mode = LineChartMode.StackedArea,
                XValueFormat = "HH:mm",
            });

        var folders = new HierarchyChartData(
            new HierarchyChartNode(
                "disk", "Disk", new("apps", "Apps", new("work", "Work", 26), new("games", "Games", 19)),
                new("media", "Media", new("video", "Video", 18), new("audio", "Audio", 12)),
                new("files", "Files", new("docs", "Docs", 16), new("other", "Other", 9))));
        this.AddPair("TreemapChartPage.Title", 220, () => new TreemapChart { Data = folders, TileCornerRadius = 5 });
        this.AddPair("IcicleChartPage.Title", 180, () => new IcicleChart { Data = folders });
        this.AddPair("SunburstChartPage.Title", 280, () => new SunburstChart { Data = folders });

        var stages = new FunnelChartData(new("Visits", 840), new("Trials", 550), new("Sales", 290));
        this.AddPair("FunnelChartPage.Title", 174, () => new FunnelChart { Data = stages, StageCornerRadius = 5, StageSpacing = 4 });

        var storage = CreateStorage(null);
        this.AddPair(
            "DoughnutGraphPage.Title", 220,
            () => new DoughnutGraph { Data = storage, ShowLegend = true, RingThickness = 28, SelectedOffset = 10 });
        this.AddPair(
            "DoughnutGraphPieExample.Header", 220,
            () => new DoughnutGraph
            {
                Data = storage, ShowLegend = true, Mode = DoughnutGraphMode.Pie, SelectedOffset = 10,
            });

        var requests = new ScatterChartData(
        [
            new("Desktop", [new(8, 24), new(12, 14), new(16, 29), new(28, 37), new(32, 30), new(44, 49), new(52, 33)]),
            new("Mobile", [new(4, 38), new(10, 54), new(18, 49), new(26, 73), new(34, 55), new(44, 69), new(60, 74)]),
            new("Tablet", [new(6, 70), new(12, 62), new(16, 84), new(28, 89), new(36, 76), new(48, 94), new(56, 86)])
        ]);
        this.AddPair("ScatterChartPage.Title", 200, () => new ScatterChart { Data = requests });

        var scores = new SpiderChartData(
            [new("Battery", 0, 10), new("Display", 0, 10), new("Speed", 0, 10), new("Ports", 0, 10), new("Weight", 0, 10)],
            [new("Travel", [9, 6, 4, 5, 9]), new("Work", [6, 9, 9, 7, 5]), new("Home", [4, 5, 6, 9, 4])]);
        this.AddPair("SpiderChartPage.Title", 260, () => new SpiderChart { Data = scores });

        var paths = new SankeyChartData(
            [new("web", "Web"), new("app", "App"), new("email", "Email"), new("store", "Store"), new("help", "Help")], [
                new("web", "store", 42), new("web", "help", 14), new("app", "store", 28), new("app", "help", 12),
                new("email", "store", 8), new("email", "help", 19)
            ]);
        this.AddPair("SankeyChartPage.Title", 220, () => new SankeyChart { Data = paths });

        var activity = new HeatmapChartData(
            new double?[,]
            {
                { 42, 38, 56, 61, 40, 26 }, { 48, 51, 72, 47, 39, 31 }, { 21, 25, 42, 77, 64, 39 }, { 39, 67, 73, 51, 48, 20 }
            }, ["East", "West", "North", "South"], ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat"]);
        this.AddPair("HeatmapChartPage.Title", 190, () => new HeatmapChart { Data = activity, ShowLegend = true });
        this.AddPair(
            "VerticalUsageBarPage.Title", 92, () => new VerticalUsageBar
            {
                Orientation = Orientation.Horizontal,
                Maximum = 100,
                Value = 84,
                ShowLegend = true,
                SegmentGap = 2,
                Data = new VerticalUsageBarData(
                [
                    new("Apps", new SolidColorBrush(SamplePalette.Blue)), new("Media", new SolidColorBrush(SamplePalette.Purple)),
                    new("Files", new SolidColorBrush(SamplePalette.Teal))
                ], [39, 28, 17]),
            });
        this.AddPair(
            "RadialGaugePage.Title", 194, () => new RadialGauge
            {
                Maximum = 100,
                Value = 76,
                StartAngle = 135,
                SweepAngle = 270,
                ArcThickness = 16,
                CenterContentPosition = ChartLabelPosition.Center,
                IndicatorColorMode = GaugeIndicatorColorMode.ActiveBand,
                ValueFormat = "0'%'",
                BandsSource =
                [
                    new(0, 35, SamplePalette.Blue, "Low"), new(35, 65, SamplePalette.Purple, "Medium"),
                    new(65, 100, SamplePalette.Teal, "High")
                ],
            });
        var now = DateTimeOffset.UtcNow;
        this.AddPair("LiveAreaGraphPage.Title", 180, () => CreateLiveGraph(now));
    }

    private static DoughnutGraphData CreateStorage(ChartAppearance? media)
    {
        return new(
        [
            new("Apps", SamplePalette.Blue) { Key = "apps" }, new("Media", SamplePalette.Purple) { Key = "media", Appearance = media },
            new("Files", SamplePalette.Teal) { Key = "files" }
        ], [45, 30, 25]);
    }

    private static LiveAreaGraph CreateLiveGraph(DateTimeOffset now)
    {
        var graph = new LiveAreaGraph
        {
            Interpolation = LiveGraphInterpolation.Smooth,
            TransitionDuration = TimeSpan.FromMilliseconds(160),
            SeriesSource = new LiveGraphSeriesCollection(
                new("Desktop", SamplePalette.Blue, SamplePalette.BlueFill),
                new("Mobile", SamplePalette.Purple, SamplePalette.PurpleFill),
                new("Tablet", SamplePalette.Teal, SamplePalette.TealFill)),
        };
        for (var t = -61d; t <= 0; t += 0.25)
        {
            graph.AppendSample(
                now.AddSeconds(t), 72 + 11 * Math.Sin(t * 0.25) + 6 * Math.Cos(t * 0.53),
                44 + 9 * Math.Cos(t * 0.3) + 4 * Math.Sin(t * 0.7), 20 + 6 * Math.Sin(t * 0.38) + 3 * Math.Cos(t * 0.82));
        }

        graph.IsPaused = true;
        return graph;
    }

    private void AddPair(string titleKey, double height, Func<Control> create)
    {
        var title = ChartStylingGuide.Strings.Get(titleKey);
        var heading = new TextBlock { Text = title, Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"] };
        AutomationProperties.SetHeadingLevel(heading, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level2);
        var pair = new Grid { ColumnSpacing = 16 };
        for (var i = 0; i < 4; i++)
        {
            pair.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }

        var row = new StackPanel { Spacing = 8, Children = { heading, pair } };
        AddChart(this._first, 0);
        var second = AddChart(this._second, 1);
        this._pairs.Add((pair, second, AddLabel(this.FirstPalette, 0), AddLabel(this.SecondPalette, 2)));
        this.Examples.Children.Add(row);

        TextBlock AddLabel(ComboBox picker, int labelRow)
        {
            var label = new TextBlock
            {
                Visibility = Visibility.Collapsed,
                Margin = new Thickness(0, labelRow == 0 ? 0 : 12, 0, 6),
                Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
            };
            label.SetBinding(
                TextBlock.TextProperty, new Microsoft.UI.Xaml.Data.Binding { Source = picker, Path = new PropertyPath("SelectedItem") });
            Grid.SetRow(label, labelRow);
            pair.Children.Add(label);
            return label;
        }

        Control AddChart(List<(Control Chart, string Title)> column, int index)
        {
            var chart = create();
            chart.Height = height;
            ChartPalette.SetOutlineThickness(chart, 2);
            column.Add((chart, title));
            ChartSelection.GetModel(chart).SelectionChanged += (_, _) => this.ShowDetails(chart, title);
            pair.ColumnDefinitions.Add(new ColumnDefinition());
            Grid.SetRow(chart, 1);
            Grid.SetColumn(chart, index);
            pair.Children.Add(chart);
            return chart;
        }
    }

    private void OnViewportChanged(object sender, SizeChangedEventArgs args)
    {
        var width = args.NewSize.Width;
        var stacked = width < 680;
        this.AppearanceLabel.Visibility = this.InteractionLabel.Visibility = width < 640 ? Visibility.Collapsed : Visibility.Visible;
        var compact = width < 420;
        Grid.SetColumnSpan(this.PaletteView, compact ? 2 : 1);
        Grid.SetColumn(this.RepeatColors, compact ? 0 : 1);
        Grid.SetRow(this.RepeatColors, compact ? 1 : 0);
        Grid.SetColumnSpan(this.RepeatColors, compact ? 2 : 1);
        var narrow = width < 680;
        this.PalettePickers.RowSpacing = narrow ? 8 : 0;
        Grid.SetColumnSpan(this.FirstPicker, narrow ? 2 : 1);
        Grid.SetColumnSpan(this.SecondPicker, narrow ? 2 : 1);
        Grid.SetColumn(this.SecondPicker, narrow ? 0 : 1);
        Grid.SetRow(this.SecondPicker, narrow ? 1 : 0);
        if (this._stacked == stacked)
        {
            return;
        }

        this._stacked = stacked;
        foreach (var (pair, second, firstName, secondName) in this._pairs)
        {
            pair.ColumnSpacing = stacked ? 0 : 16;
            pair.ColumnDefinitions[1].Width = stacked ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
            Grid.SetRow(second, stacked ? 3 : 1);
            Grid.SetColumn(second, stacked ? 0 : 1);
            firstName.Visibility = secondName.Visibility = stacked ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void OnInteractionChanged(object sender, RoutedEventArgs args)
    {
        if (this._syncing)
        {
            return;
        }

        this._syncing = true;
        try
        {
            if ((ReferenceEquals(sender, this.SelectPoints) && this.SelectPoints.IsChecked == true)
                || (ReferenceEquals(sender, this.ScatterDrag) && this.ScatterDrag.SelectedIndex == 2))
            {
                this.OutlineSelection.IsChecked = true;
            }

            this.RectangleSelect.IsEnabled = this.SelectSeries.IsChecked == true;
            if (ReferenceEquals(this.ScatterDrag.SelectedItem, this.RectangleSelect))
            {
                if (ReferenceEquals(sender, this.ScatterDrag) && this.RectangleSelect.IsEnabled)
                {
                    this.SelectPoints.IsChecked = true;
                    if (this.SelectionModeBox.SelectedIndex == 0)
                    {
                        this.SelectionModeBox.SelectedIndex = 2;
                    }
                }
                else if (!this.RectangleSelect.IsEnabled || this.SelectPoints.IsChecked != true || this.SelectionModeBox.SelectedIndex == 0)
                {
                    this.ScatterDrag.SelectedIndex = 0;
                }
            }
        }
        finally
        {
            this._syncing = false;
        }

        this.UpdateInteractions();
    }

    private void OnOpenInteractions(object sender, RoutedEventArgs args)
    {
        this.Frame?.Navigate(typeof(ChartInteractionsPage));
    }

    private void OnShowCode(object sender, RoutedEventArgs args)
    {
        this.CopyCode.Content = ChartStrings.Get("OptionCopyCode");
        this.PaletteCode.Width = Math.Clamp(this.ActualWidth - 80, 220, 450);
        this.PaletteCode.Text = this.GetPaletteCode();
    }

    internal string GetPaletteCode()
    {
        return $"firstChart.Palette = {this.GetPaletteExpression(this.FirstPalette, 0)};\n"
               + $"secondChart.Palette = {this.GetPaletteExpression(this.SecondPalette, 1)};"
               + (this.RepeatColors.IsChecked == true
                   ? "\nfirstChart.PaletteCycleMode = secondChart.PaletteCycleMode = ChartPaletteCycleMode.Repeat;"
                   : string.Empty);
    }

    private string GetPaletteExpression(ComboBox picker, int column)
    {
        var color = this._accents[column];
        var name = picker.SelectedIndex == ChartSampleOptions.Palettes.Length
            ? null
            : ChartSampleOptions.Palettes[Math.Max(0, picker.SelectedIndex)].Name;
        return name switch
        {
            null => $"ChartPalette.CreateGradientFromAccent(Windows.UI.Color.FromArgb(255, {color.R}, {color.G}, {color.B}), 3)",
            nameof(ChartPalette.CreateFromAccent) => "ChartPalette.CreateFromAccent(Windows.UI.Color.FromArgb(255, 96, 74, 206), 6)",
            nameof(ChartPalette.CreateGradientFromAccent) =>
                "ChartPalette.CreateGradientFromAccent(Windows.UI.Color.FromArgb(255, 96, 74, 206), 6)",
            _ => $"ChartPalette.{name}",
        };
    }

    private void OnCopyCode(object sender, RoutedEventArgs args)
    {
        var data = new DataPackage();
        data.SetText(this.PaletteCode.Text);
        this.CopyCode.Content = Clipboard.SetContentWithOptions(data, new ClipboardContentOptions())
            ? ChartStrings.Get("Copied")
            : ChartStrings.Get("CopyFailed");
    }

    private void OnReset(object sender, RoutedEventArgs args)
    {
        this._syncing = true;
        this.OnClearSelection(sender, args);
        this.OnResetViews(sender, args);
        this._accents[0] = this._accents[1] = Color.FromArgb(255, 96, 74, 206);
        this.RepeatColors.IsChecked = false;
        this.FirstPalette.ItemsSource = this.SecondPalette.ItemsSource = ChartSampleOptions.PaletteNames;
        this.FirstPalette.SelectedItem = nameof(ChartPalette.Sunset);
        this.SecondPalette.SelectedItem = nameof(ChartPalette.Papaya);
        this.FirstOutline.IsChecked = this.SecondOutline.IsChecked = this.MixFills.IsChecked = false;
        this.ToggleVisibility.IsChecked = this.ContrastBorders.IsChecked = this.ReduceMotion.IsChecked = false;
        this.OutlineSelection.IsChecked = this.SelectPoints.IsChecked = false;
        this.ValueLabels.IsChecked = this.ThresholdTracks.IsChecked = false;
        this.PreviewSeries.IsChecked = this.SelectSeries.IsChecked = true;
        this.HoverEffect.SelectedIndex = this.SelectionEffect.SelectedIndex = (int)ChartHighlightEffect.DimOthers;
        this.SelectionModeBox.SelectedIndex = this.MarkerShapeBox.SelectedIndex = this.ScatterDrag.SelectedIndex = 0;
        this._syncing = false;
        this.UpdatePalettes();
        this.OnInteractionChanged(sender, args);
    }

    private void OnResetViews(object sender, RoutedEventArgs args)
    {
        foreach (var (chart, _) in this._first.Concat(this._second))
        {
            if (chart is CartesianChartBase cartesian)
            {
                cartesian.ShowAllSeries();
            }

            (chart as ScatterChart)?.ResetViewport();
        }
    }

    private void UpdateInteractions()
    {
        var hover = this.PreviewSeries.IsChecked == true;
        var select = this.SelectSeries.IsChecked == true;
        this.OutlineSelection.IsEnabled = select;
        this.HoverEffect.IsEnabled = hover;
        this.SelectionEffect.IsEnabled = select;
        this.SelectionModeBox.IsEnabled = select;
        this.SelectPoints.IsEnabled = select;
        var borders = this.ContrastBorders.IsChecked == true;
        var markerAppearance = new ChartAppearance
        {
            StrokeMode = borders ? ChartStrokeMode.Contrast : null,
            MarkerShape = this.MarkerShapeBox.SelectedIndex > 0 ? (ChartMarkerShape)(this.MarkerShapeBox.SelectedIndex - 1) : null,
            LabelPosition = this.ValueLabels.IsChecked == true ? ChartLabelPosition.Above : null,
        };
        foreach (var (chart, _) in this._first.Concat(this._second))
        {
            var points = select
                         && this.SelectPoints.IsChecked == true
                         && chart is BarChart or LineChart or ScatterChart or HeatmapChart or TreemapChart or IcicleChart or SunburstChart;
            var dragSelect = select && chart is ScatterChart && this.ScatterDrag.SelectedIndex == 2;
            var mode = this.SelectionModeBox.SelectedIndex switch
            {
                1 => ListViewSelectionMode.Multiple,
                2 => ListViewSelectionMode.Extended,
                _ => ListViewSelectionMode.Single,
            };
            ChartMotion.SetMode(chart, this.ReduceMotion.IsChecked == true ? ChartAnimationMode.Never : ChartAnimationMode.System);
            if (chart is CartesianChartBase cartesian)
            {
                cartesian.LegendTapAction = this.ToggleVisibility.IsChecked == true
                    ? ChartLegendTapAction.ToggleVisibility
                    : ChartLegendTapAction.Auto;
            }

            if (chart is ScatterChart scatter)
            {
                scatter.DragMode = dragSelect ? ScatterChartDragMode.Select :
                    this.ScatterDrag.SelectedIndex == 1 ? ScatterChartDragMode.Zoom : ScatterChartDragMode.None;
            }

            if (chart is RadialGauge gauge)
            {
                gauge.BandPlacement = this.ThresholdTracks.IsChecked == true
                    ? RadialGaugeBandPlacement.Track
                    : RadialGaugeBandPlacement.Inner;
            }

            var appearance = chart is ScatterChart or LineChart or BarChart ? markerAppearance : borders ? Contrast : null;
            if (ChartPalette.GetAppearance(chart) != appearance)
            {
                ChartPalette.SetAppearance(chart, appearance);
            }

            var unit = points ? ChartSelectionUnit.DataPoint : ChartSelectionUnit.Series;
            if (ChartSelection.GetUnit(chart) != unit)
            {
                ChartSelection.SetUnit(chart, unit);
            }

            var preview = hover ? (ChartHighlightEffect)this.HoverEffect.SelectedIndex : ChartHighlightEffect.None;
            ChartSelection.SetHoverEffect(chart, preview);
            ChartLegend.SetHoverEffect(chart, preview);
            var effect = points ? ChartSelectionEffect.None : (ChartSelectionEffect)this.SelectionEffect.SelectedIndex;
            ChartSelection.SetSelectionEffect(
                chart, this.OutlineSelection.IsChecked == true ? effect | ChartSelectionEffect.Outline : effect);
            ChartPalette.SetOutlineThickness(chart, borders && ChartPalette.GetFillMode(chart) != ChartFillMode.OutlineOnly ? 1 : 2);
            ChartSelection.SetMode(chart, select ? mode : ListViewSelectionMode.None);
        }

        if (!select && this._selectedChart is { } chartToClear)
        {
            ChartSelection.Clear(chartToClear);
        }

        if (this._selectedChart is null)
        {
            this.UpdateSummary();
        }
    }

    private void UpdateSummary()
    {
        if (this._selectedChart is not null)
        {
            return;
        }

        var settings = new List<string>();
        if (this.FirstOutline.IsChecked == true || this.SecondOutline.IsChecked == true)
        {
            settings.Add(ChartStrings.Get("OptionOutlines"));
        }

        if (this.MixFills.IsChecked == true)
        {
            settings.Add(ChartStrings.Get("OptionMixed"));
        }

        if (this.ContrastBorders.IsChecked == true)
        {
            settings.Add(ChartStrings.Get("OptionBorders"));
        }

        if (this.ValueLabels.IsChecked == true)
        {
            settings.Add(ChartStrings.Get("OptionLabels"));
        }

        if (this.MarkerShapeBox.SelectedIndex > 0)
        {
            settings.Add(ChartStrings.Format("OptionShape", (string)this.MarkerShapeBox.SelectedItem));
        }

        if (this.ThresholdTracks.IsChecked == true)
        {
            settings.Add(ChartStrings.Get("OptionBands"));
        }

        if (this.ReduceMotion.IsChecked == true)
        {
            settings.Add(ChartStrings.Get("OptionNoMotion"));
        }

        if (this.SelectSeries.IsChecked != true)
        {
            settings.Add(ChartStrings.Get("OptionNoSelection"));
        }

        this.SelectionDetails.Text = settings.Count > 0 ? string.Join("  /  ", settings) : ChartStrings.Get("OptionChooseColor");
        ToolTipService.SetToolTip(this.SelectionDetails, this.SelectionDetails.Text);
    }

    private void OnClearSelection(object sender, RoutedEventArgs args)
    {
        if (this._selectedChart is { } chart)
        {
            ChartSelection.Clear(chart);
        }
    }

    private void ShowDetails(Control chart, string title)
    {
        var item = ChartSelection.GetSelectedItem(chart);
        if (item is null && this._selectedChart != chart)
        {
            return;
        }

        if (this._selectedChart is { } previous && previous != chart)
        {
            ChartSelection.Clear(previous);
        }

        this._selectedChart = item is null ? null : chart;
        this.ClearSelection.Visibility = item is null ? Visibility.Collapsed : Visibility.Visible;
        if (item is null)
        {
            this.UpdateSummary();
            return;
        }

        this.SelectionDetails.Text = item switch
        {
            { CategoryIndex: int column } => $"{title}  /  {ChartStrings.Format("OptionColumnNumber", (column + 1).ToString())}",
            { Point.Context: var point } => $"{title}  /  {point.Label}  /  {DescribePoint(point)}",
            _ => $"{title}  /  {Describe(chart, item.SeriesIndex!.Value)}",
        };
        var count = ChartSelection.GetSelectedItems(chart).Count;
        if (count > 1)
        {
            this.SelectionDetails.Text = $"{ChartStrings.Format("OptionCount", count.ToString())}  /  {this.SelectionDetails.Text}";
        }

        ToolTipService.SetToolTip(this.SelectionDetails, this.SelectionDetails.Text);
    }

    private static string DescribePoint(ChartContextValue point)
    {
        var label = point.Category ?? point.Timestamp?.ToString("g") ?? point.X?.ToString("G5");
        return label is null ? $"{point.Value:G5}" : $"{label}  /  {point.Value:G5}";
    }

    private static string Describe(Control chart, int index)
    {
        return chart switch
        {
            BarChart bar =>
                $"{bar.Data!.Series[index].Name}  /  {ChartStrings.Format("OptionTotal", bar.Data.Series[index].Values.Sum()?.ToString("N0") ?? string.Empty)}",
            LineChart line =>
                $"{line.Data!.Series[index].Name}  /  {ChartStrings.Format("OptionPeak", line.Data.Series[index].Points.Max(point => point.Y)?.ToString("N0") ?? string.Empty)}",
            TreemapChart tree => Branch(tree.Data!.Root.Children[index]),
            IcicleChart icicle => Branch(icicle.Data!.Root.Children[index]),
            SunburstChart sunburst => Branch(sunburst.Data!.Root.Children[index]),
            FunnelChart funnel => $"{funnel.Data!.Stages[index].Label}  /  {funnel.Data.Stages[index].Value:N0}",
            DoughnutGraph pie => $"{pie.Data!.Series[index].Name}  /  {pie.Data.Values[index]:N0}%",
            ScatterChart scatter =>
                $"{scatter.Data!.Series[index].Name}  /  {ChartStrings.Format("OptionSamples", scatter.Data.Series[index].Points.Count.ToString())}",
            SpiderChart spider =>
                $"{spider.Data!.Series[index].Name}  /  {ChartStrings.Format("OptionAverage", spider.Data.Series[index].Values.Average()?.ToString("N1") ?? string.Empty)}",
            SankeyChart sankey => sankey.Data!.Nodes[index].Label,
            HeatmapChart heatmap =>
                $"{heatmap.Data!.RowLabels[index]}  /  {ChartStrings.Format("OptionDays", heatmap.Data.ColumnCount.ToString())}",
            VerticalUsageBar meter => $"{meter.Data!.Series[index].Name}  /  {meter.Data.Values[index]:N0}%",
            RadialGauge gauge when index > 0 =>
                $"{gauge.Bands[index - 1].Label}  /  {gauge.Bands[index - 1].Minimum}-{gauge.Bands[index - 1].Maximum}%",
            RadialGauge gauge => $"{gauge.Value:N0}%",
            LiveAreaGraph live => live.Series[index].Name,
            _ => string.Empty,
        };

        static string Branch(HierarchyChartNode node)
        {
            return $"{node.Label}  /  {node.Value:N0}  /  {ChartStrings.Format("OptionFolders", node.Children.Count.ToString())}";
        }
    }

    private void UpdatePalettes()
    {
        this.ApplyPalette(this.FirstPalette, this.FirstColors, this._first);
        this.ApplyPalette(this.SecondPalette, this.SecondColors, this._second);
        this.ApplyOutline(this.FirstOutline);
        this.ApplyOutline(this.SecondOutline);
    }

    private void OnOutlineChanged(object sender, RoutedEventArgs args)
    {
        if (!this._syncing)
        {
            this.ApplyOutline(this.FirstOutline);
            this.ApplyOutline(this.SecondOutline);
            this.UpdateSummary();
        }
    }

    private void ApplyOutline(CheckBox toggle)
    {
        var hollow = toggle.IsChecked == true;
        var middle = this.MixFills.IsChecked == true ? (hollow ? Filled : Hollow) : null;
        foreach (var (chart, _) in toggle == this.FirstOutline ? this._first : this._second)
        {
            if (chart is BarChart or ScatterChart)
            {
                ChartPalette.SetAppearanceSelector(chart, middle is null ? null : value => value.SeriesIndex == 1 ? middle : null);
            }
            else if (chart is DoughnutGraph ring && ring.Data!.Series[1].Appearance != middle)
            {
                ring.Data = CreateStorage(middle);
            }

            if ((ChartPalette.GetFillMode(chart) == ChartFillMode.OutlineOnly) != hollow)
            {
                ChartPalette.SetOutlineThickness(chart, !hollow && this.ContrastBorders.IsChecked == true ? 1 : 2);
                ChartPalette.SetFillMode(chart, hollow ? ChartFillMode.OutlineOnly : ChartFillMode.Filled);
            }
        }
    }

    private void OnChooseAccent(object sender, RoutedEventArgs args)
    {
        var button = (Button)sender;
        var index = ReferenceEquals(button.Content, this.FirstColors) ? 0 : 1;
        var picker = index == 0 ? this.FirstPalette : this.SecondPalette;
        var colors = new ColorPicker { Color = this._accents[index], IsAlphaEnabled = false };
        var apply = new Button { Content = ChartStrings.Get("OptionGenerate"), HorizontalAlignment = HorizontalAlignment.Stretch };
        var flyout = new Flyout { Content = new StackPanel { Spacing = 12, Children = { colors, apply } } };
        apply.Click += (_, _) =>
        {
            flyout.Hide();
            this._accents[index] = colors.Color;
            picker.ItemsSource = (string[])[.. ChartSampleOptions.PaletteNames, ChartStrings.Get("OptionCustomGradient")];
            picker.SelectedIndex = ChartSampleOptions.Palettes.Length;
        };
        flyout.ShowAt(button);
    }

    private void ApplyPalette(ComboBox picker, StackPanel swatches, List<(Control Chart, string Title)> charts)
    {
        if (picker.SelectedIndex < 0)
        {
            return;
        }

        var palette = picker.SelectedIndex == ChartSampleOptions.Palettes.Length
            ? ChartPalette.CreateGradientFromAccent(this._accents[picker == this.FirstPalette ? 0 : 1], 3)
            : ChartSampleOptions.Palettes[picker.SelectedIndex].Colors ?? ChartPalette.Default;
        var first = picker == this.FirstPalette;
        (first ? this.FirstOutline : this.SecondOutline).Content = ChartStrings.Format(
            first ? "OptionFirst" : "OptionSecond", (string)picker.SelectedItem);
        this.UpdateSwatches(swatches, palette);

        foreach (var (chart, title) in charts)
        {
            AutomationProperties.SetName(chart, $"{picker.SelectedItem} - {title}");
            if (ChartPalette.GetColors(chart) != palette)
            {
                ChartPalette.SetColors(chart, palette);
            }
        }

        this.UpdateExplorer();
    }

    private void UpdateSwatches(StackPanel swatches, ChartColorSet palette)
    {
        swatches.Children.Clear();
        for (var index = 0; index < palette.Count; index++)
        {
            swatches.Children.Add(
                new Border
                {
                    Width = Math.Min(18, 96d / palette.Count),
                    Height = 18,
                    CornerRadius = new CornerRadius(5),
                    Background = palette.CreateBrush(index, this.SampleLayout.PreviewArea.ActualTheme),
                });
        }
    }
}
