// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Controls.Demo.Controls;
using JPSoftworks.DesktopToolkit.Controls.Demo.Pages;
using JPSoftworks.DesktopToolkit.Controls.Demo.Services;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using Windows.Graphics;

namespace JPSoftworks.DesktopToolkit.Controls.Demo;

public sealed partial class MainWindow : Window
{
    private static readonly (string Tag, string TitleKey, Type Page)[] Destinations =
    [
        ("overview", "ChartsOverviewPage.Title", typeof(ChartsOverviewPage)),
        ("line-chart", "LineChartPage.Title", typeof(LineChartPage)),
        ("live", "LiveAreaGraphPage.Title", typeof(LiveAreaGraphPage)),
        ("bar-chart", "BarChartPage.Title", typeof(BarChartPage)),
        ("scatter-chart", "ScatterChartPage.Title", typeof(ScatterChartPage)),
        ("spider-chart", "SpiderChartPage.Title", typeof(SpiderChartPage)),
        ("heatmap", "HeatmapChartPage.Title", typeof(HeatmapChartPage)),
        ("doughnut", "DoughnutGraphPage.Title", typeof(DoughnutGraphPage)),
        ("funnel", "FunnelChartPage.Title", typeof(FunnelChartPage)),
        ("sankey", "SankeyChartPage.Title", typeof(SankeyChartPage)),
        ("treemap", "TreemapChartPage.Title", typeof(TreemapChartPage)),
        ("icicle", "IcicleChartPage.Title", typeof(IcicleChartPage)),
        ("sunburst", "SunburstChartPage.Title", typeof(SunburstChartPage)),
        ("bar", "VerticalUsageBarPage.Title", typeof(VerticalUsageBarPage)),
        ("gauge", "RadialGaugePage.Title", typeof(RadialGaugePage)),
        ("palettes", "ChartPalettesPage.Title", typeof(ChartPalettesPage)),
        ("legends", "ChartLegendsPage.Title", typeof(ChartLegendsPage)),
        ("interactions", "ChartInteractionsPage.Title", typeof(ChartInteractionsPage)),
        ("chart-performance", "ChartPerformancePage.Title", typeof(ChartPerformancePage)),
        ("dashboard-widgets", "DashboardWidgetsPage.Title", typeof(DashboardWidgetsPage)),
        ("monitor", "SystemMonitorPage.Title", typeof(SystemMonitorPage)),
        ("memory-analysis", "MemoryAnalysisPage.Title", typeof(MemoryAnalysisPage)),
        ("sales-performance", "SalesPerformancePage.Title", typeof(SalesPerformancePage)),
        ("web-analytics", "WebAnalyticsPage.Title", typeof(WebAnalyticsPage)),
        ("settings", "DevSettingsHeadingText", typeof(SettingsPage)),
    ];

    public MainWindow()
    {
        this.InitializeComponent();
        this.ExtendsContentIntoTitleBar = true;
        this.SetTitleBar(this.AppTitleBar);
        this.AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        this.Root.ActualThemeChanged += (_, _) => TitleBarHelper.ApplySystemThemeToCaptionButtons(this, this.Root.ActualTheme);
        TitleBarHelper.ApplySystemThemeToCaptionButtons(this, this.Root.ActualTheme);
        this.AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico"));
        this.Root.Loaded += this.OnRootLoaded;
        this.NavigateTo("overview");
    }

    private void OnRootLoaded(object sender, RoutedEventArgs args)
    {
        this.Root.Loaded -= this.OnRootLoaded;
        var scale = this.Root.XamlRoot.RasterizationScale;
        var workArea = DisplayArea.GetFromWindowId(this.AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        var width = Math.Min((int)Math.Round(1440 * scale), workArea.Width);
        var height = Math.Min((int)Math.Round(900 * scale), workArea.Height);
        this.AppWindow.MoveAndResize(
            new RectInt32(workArea.X + (workArea.Width - width) / 2, workArea.Y + (workArea.Height - height) / 2, width, height));
    }

    internal void NavigateTo(string tag)
    {
        var destination = Destinations.Single(item => item.Tag == tag);
        if (this.ContentFrame.CurrentSourcePageType != destination.Page)
        {
            this.ContentFrame.Navigate(destination.Page);
        }
    }

    private void OnSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.IsSettingsSelected)
        {
            this.NavigateTo("settings");
        }
        else if (args.SelectedItem is NavigationViewItem { Tag: string tag })
        {
            this.NavigateTo(tag);
        }
    }

    private void OnItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        if (sender.DisplayMode != NavigationViewDisplayMode.Expanded)
        {
            sender.IsPaneOpen = false;
        }
    }

    private void OnTitleBarBackRequested(TitleBar sender, object args)
    {
        if (this.ContentFrame.CanGoBack)
        {
            this.ContentFrame.GoBack();
        }
    }

    private void OnPaneToggleRequested(TitleBar sender, object args)
    {
        this.Navigation.IsPaneOpen = !this.Navigation.IsPaneOpen;
    }

    private void OnSearchAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        this.SearchBox.Focus(FocusState.Keyboard);
        args.Handled = true;
    }

    private void OnNavigated(object sender, NavigationEventArgs args)
    {
        var destination = Destinations.Single(item => item.Page == args.SourcePageType);
        this.Navigation.SelectedItem = destination.Tag == "settings"
            ? this.Navigation.SettingsItem
            : this.Navigation.MenuItems.OfType<NavigationViewItem>().Single(item => (string)item.Tag == destination.Tag);
    }

    private void OnSearchTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput)
        {
            sender.ItemsSource = Destinations.Select(item => ChartStrings.Get(item.TitleKey))
                .Where(title => title.Contains(sender.Text, StringComparison.CurrentCultureIgnoreCase)).ToArray();
        }
    }

    private void OnSearchSubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        var query = (args.ChosenSuggestion as string ?? args.QueryText).Trim();
        if (query.Equals(ChartStrings.Get("DevSectionCharts"), StringComparison.CurrentCultureIgnoreCase)
            || query.Equals("Charts", StringComparison.OrdinalIgnoreCase)
            || query.Equals("Overview", StringComparison.OrdinalIgnoreCase))
        {
            this.NavigateTo("overview");
            sender.Text = string.Empty;
            return;
        }

        var matches = Destinations.Where(item => ChartStrings.Get(item.TitleKey).Equals(query, StringComparison.CurrentCultureIgnoreCase))
            .ToArray();
        if (matches.Length == 1)
        {
            this.NavigateTo(matches[0].Tag);
            sender.Text = string.Empty;
        }
    }
}
