// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Charts;
using JPSoftworks.DesktopToolkit.Controls.Demo.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Pages;

public sealed partial class ChartsOverviewPage : Page
{
    private int _columns;

    public ChartsOverviewPage()
    {
        this.InitializeComponent();
        this.FirstChart.UseEmbeddedSource(typeof(Examples.FirstChartExample));
        this.AddGuides();

        this.AddRow(this.ChartIndex, "ChartTrends", (typeof(LineChartPage), "LineChart"), (typeof(LiveAreaGraphPage), "LiveAreaGraph"));
        this.AddRow(this.ChartIndex, "ChartComparisons", (typeof(BarChartPage), "BarChart"), (typeof(SpiderChartPage), "SpiderChart"));
        this.AddRow(
            this.ChartIndex, "ChartPatterns", (typeof(ScatterChartPage), "ScatterChart"), (typeof(HeatmapChartPage), "HeatmapChart"));
        this.AddRow(this.ChartIndex, "ChartShares", (typeof(DoughnutGraphPage), "Doughnut"));
        this.AddRow(this.ChartIndex, "ChartFlows", (typeof(FunnelChartPage), "FunnelChart"), (typeof(SankeyChartPage), "SankeyChart"));
        this.AddRow(
            this.ChartIndex, "ChartHierarchies", (typeof(TreemapChartPage), "Treemap"), (typeof(IcicleChartPage), "Icicle"),
            (typeof(SunburstChartPage), "Sunburst"));
        this.AddRow(this.ChartIndex, "ChartCapacity", (typeof(VerticalUsageBarPage), "UsageBar"), (typeof(RadialGaugePage), "RadialGauge"));
        this.AddRow(this.ChartIndex, "ChartLargeDatasets", (typeof(ChartPerformancePage), "ChartPerformance"));

        this.AddRow(
            this.ScenarioIndex, "ChartDashboards", (typeof(DashboardWidgetsPage), null), (typeof(SalesPerformancePage), "SalesPerformance"),
            (typeof(WebAnalyticsPage), "LineChart"));
        this.AddRow(
            this.ScenarioIndex, "ChartMonitoring", (typeof(SystemMonitorPage), "SystemMonitor"),
            (typeof(MemoryAnalysisPage), "MemoryAnalysis"));
    }

    private void AddGuides()
    {
        var bars = new BarChart
        {
            Data = new BarChartData(
                ["Mon", "Tue", "Wed", "Thu", "Fri"],
                [new("Web", [48, 65, 53, 78, 64]), new("App", [68, 42, 84, 55, 92]), new("API", [32, 54, 41, 64, 46])]),
            ShowLegend = false,
            Maximum = 100,
            SegmentCornerRadius = 3,
        };
        bars.Palette = ChartPalette.Sunset;
        this.AddGuide(typeof(ChartPalettesPage), bars, "OverviewPalettes", "ChartPalettes", 0);

        var trend = new LineChart
        {
            Data = new LineChartData(
            [
                new("Web", [new(0, 25), new(1, 58), new(2, 42), new(3, 74), new(4, 56), new(5, 90)]),
                new("App", [new(0, 8), new(1, 30), new(2, 16), new(3, 38), new(4, 26), new(5, 58)]),
            ]),
            XAxis = new ChartAxisOptions(0, 5),
            YAxis = new ChartAxisOptions(0, 100),
            GridLineVisibility = ChartGridLineVisibility.Collapsed,
            Interpolation = LineChartInterpolation.Monotone,
            AreaFillMode = ChartAreaFillMode.Zero,
            ShowLegend = true,
        };
        trend.Palette = ChartPalette.Papaya;
        this.AddGuide(typeof(ChartLegendsPage), trend, "OverviewLegends", "ChartLegends", 1);

        var points = new ScatterChart
        {
            Data = new ScatterChartData(
            [
                new("Web", [new(6, 9), new(14, 17), new(22, 38), new(32, 32), new(41, 49), new(54, 52), new(61, 70)]),
                new("App", [new(8, 41), new(16, 55), new(25, 50), new(36, 74), new(47, 64), new(51, 84), new(65, 88)]),
            ]),
            XAxis = new ChartAxisOptions(0, 70),
            YAxis = new ChartAxisOptions(0, 100),
            MarkerSize = 10,
            GridLineVisibility = ChartGridLineVisibility.Collapsed,
            ShowLegend = false,
        };
        points.Palette = ChartPalette.Papaya;
        points.SelectionMode = ListViewSelectionMode.Single;
        points.SelectionUnit = ChartSelectionUnit.DataPoint;
        points.SelectionEffect = ChartSelectionEffect.Outline;
        points.TrySelectPoint(0, 4);
        this.AddGuide(typeof(ChartInteractionsPage), points, "OverviewInteractions", "ChartInteractions", 2);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    private void AddGuide(Type page, CartesianChartBase preview, string descriptionKey, string iconName, int tintIndex)
    {
        var title = ChartStylingGuide.Strings.Get(page.Name + ".Title");
        var description = ChartStylingGuide.Strings.Get(descriptionKey);
        var icon = new SvgImageSource(new Uri($"ms-appx:///Assets/Icons/{iconName}.svg"));
        var tint = ChartPalette.Sunset.CreateBrush(tintIndex, ElementTheme.Dark, horizontal: true);

        preview.AxisPresentation = ChartAxisPresentation.Hidden;
        preview.IsHitTestVisible = false;
        preview.IsTabStop = false;
        preview.Background = null;
        preview.BorderThickness = new Thickness(0);
        preview.Padding = new Thickness(6);
        preview.MinHeight = 0;
        preview.Height = 124;
        AutomationProperties.SetAccessibilityView(preview, AccessibilityView.Raw);
        var button = new Button
        {
            Style = (Style)this.Resources["GuideStyle"], Content = new ChartGuide(title, description, icon, preview, tint),
        };
        this.Link(button, page, title);
        AutomationProperties.SetHelpText(button, description);
        this.Guides.Children.Add(button);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    private void AddRow(StackPanel index, string task, params (Type Page, string? Icon)[] links)
    {
        var row = new Grid { ColumnSpacing = 8, Padding = new Thickness(0, 4, 0, 4) };
        var label = new TextBlock
        {
            Text = ChartStylingGuide.Strings.Get(task),
            VerticalAlignment = VerticalAlignment.Center,
            Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"],
            TextWrapping = TextWrapping.Wrap,
        };
        row.Children.Add(label);
        foreach (var (page, icon) in links)
        {
            var title = ChartStylingGuide.Strings.Get(page.Name + ".Title");
            var symbol = icon is null
                ? new SymbolIcon(Symbol.ViewAll)
                : GalleryIcon.CreateIcon((DataTemplate)this.Resources[icon + "Icon"], 16);
            var text = new TextBlock { Text = title, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(text, 1);
            var link = new HyperlinkButton
            {
                Padding = new Thickness(4),
                Content = new Grid
                {
                    ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition() },
                    ColumnSpacing = 8,
                    Children = { symbol, text },
                },
            };
            this.Link(link, page, title);
            row.Children.Add(link);
        }

        index.Children.Add(row);
    }

    private void Link(ButtonBase link, Type page, string title)
    {
        AutomationProperties.SetName(link, title);
        AutomationProperties.SetAutomationId(link, page.Name);
        link.Click += (_, _) => this.Frame.Navigate(page);
    }

    private void OnInlineSourceClick(object sender, RoutedEventArgs args)
    {
        this.FirstChart.ShowSource();
    }

    private void OnSnapshotClick(object sender, RoutedEventArgs args)
    {
        this.Frame.Navigate(typeof(BarChartPage));
    }

    private void OnLiveClick(object sender, RoutedEventArgs args)
    {
        this.Frame.Navigate(typeof(LiveAreaGraphPage));
    }

    private void OnBodySizeChanged(object sender, SizeChangedEventArgs args)
    {
        var columns = args.NewSize.Width >= 780 ? 4 : args.NewSize.Width >= 440 ? 2 : 1;
        if (this._columns == columns)
        {
            return;
        }

        this._columns = columns;
        Arrange(this.Guides, columns == 4 ? 3 : 1, false);
        Arrange(this.Approaches, columns == 4 ? 3 : 1, false);
        foreach (var row in this.ChartIndex.Children.Concat(this.ScenarioIndex.Children).OfType<Grid>())
        {
            Arrange(row, columns, columns < 4);
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    private static void Arrange(Grid grid, int columns, bool headingAbove)
    {
        grid.ColumnDefinitions.Clear();
        grid.RowDefinitions.Clear();
        for (var i = 0; i < columns; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition());
        }

        for (var i = 0; i < grid.Children.Count; i++)
        {
            var cell = headingAbove && i > 0 ? i - 1 + columns : i;
            if (cell / columns >= grid.RowDefinitions.Count)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }

            var child = (FrameworkElement)grid.Children[i];
            Grid.SetRow(child, cell / columns);
            Grid.SetColumn(child, cell % columns);
            Grid.SetColumnSpan(child, headingAbove && i == 0 ? columns : 1);
        }
    }
}

public sealed record ChartGuide(string Title, string Description, SvgImageSource Icon, Control Preview, Brush Tint);
