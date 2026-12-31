// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;
using System.IO;
using System.Numerics;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using JPSoftworks.DesktopToolkit.Charts;
using JPSoftworks.DesktopToolkit.Localization;
using RangePicker = JPSoftworks.DesktopToolkit.Controls.CalendarDateRangePicker;
using JPSoftworks.DesktopToolkit.Controls.Demo.Pages;
using JPSoftworks.DesktopToolkit.Controls.Demo.Controls;
using JPSoftworks.DesktopToolkit.Controls.Demo.Services;
using JPSoftworks.DesktopToolkit.Gallery.UI;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.Storage.Streams;
using Windows.UI;
using ChartPath = Microsoft.UI.Xaml.Shapes.Path;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Diagnostics;

// Linked only when EnableSmokeTests=true. No test types are shipped in the library
// or compiled into the ordinary demo.
internal static partial class PackageSmokeTests
{
    private static readonly List<string> Checks = [];

    private static string? _checkFailure;

    private const string ChartCatalog = "JPSoftworks.DesktopToolkit.Controls.Charts/JPSoftworks.DesktopToolkit.Charts";
    private static GalleryStrings? _chartText;

    private static GalleryStrings ChartText => _chartText ??= new(ChartCatalog);

    internal static async Task RunAsync(MainWindow window, string resultPath)
    {
        Environment.ExitCode = 1;
        try
        {
            _checkFailure = await RunChecksAsync(window);
            if (await CompleteAsync(resultPath, _checkFailure, () => CleanUpAsync(window)))
            {
                Environment.ExitCode = 0;
            }
        }
        catch (Exception error)
        {
            TraceShutdown($"Cannot complete smoke report: {error}");
        }
        finally
        {
            TraceShutdown("Requesting application exit");
            Application.Current.Exit();
        }
    }

    private static async Task<bool> CompleteAsync(string path, string? failure, Func<Task> cleanup)
    {
        // A crash or hang during cleanup must leave a readable, unsuccessful report.
        try
        {
            WriteReport(path, failure ?? "Smoke host cleanup is pending.");
        }
        catch (Exception error)
        {
            // Still detach the pages and try to save the final report.
            TraceShutdown($"Cannot save smoke checkpoint: {error}");
        }

        try
        {
            await cleanup();
        }
        catch (Exception error)
        {
            failure = failure is null ? error.ToString() : $"{failure}{Environment.NewLine}Cleanup failed: {error}";
        }

        WriteReport(path, failure);
        return failure is null;
    }

    internal static void ReportUnhandledError(string path, Exception error, string message)
    {
        var failure = _checkFailure is null ? error.ToString() : $"{_checkFailure}{Environment.NewLine}Unhandled: {error}";
        WriteReport(path, failure, message);
    }

    private static void WriteReport(string path, string? failure, string? message = null)
    {
        object report = failure is null
            ? new { Passed = true, Checks }
            : new { Passed = false, Checks, Error = failure, Message = message };
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    private static void TraceShutdown(string stage)
    {
        try
        {
            if (Environment.GetEnvironmentVariable("TOOLKIT_TEST_TRACE") != "off"
                && Environment.GetEnvironmentVariable("TOOLKIT_TEST_TRACE_FILE") is { Length: > 0 } file)
            {
                File.AppendAllText(file, $"{DateTime.UtcNow:O} PID {Environment.ProcessId} {stage}{Environment.NewLine}");
            }
        }
        catch (Exception error)
        {
            Console.Error.WriteLine($"Cannot save smoke trace: {error.Message}");
        }
    }

    private static async Task CleanUpAsync(MainWindow window)
    {
        TraceShutdown("Detaching pages");
        await DetachPagesAsync(window);
        await WaitForLowPriorityAsync(window.Content);

        // Releases dispatched to the UI thread can make more pages collectible.
        for (var pass = 1; pass <= 2; pass++)
        {
            TraceShutdown($"Draining finalizers, pass {pass}");
            GC.Collect();
            TraceShutdown($"Collection returned, pass {pass}");
            await Task.Run(GC.WaitForPendingFinalizers);
            TraceShutdown($"Waiting for the dispatcher, pass {pass}");
            await WaitForLowPriorityAsync(window.Content);
        }
    }

    private static async Task DetachPagesAsync(MainWindow window)
    {
        var frame = Descendants(window.Content).OfType<Frame>().Single();
        frame.BackStack.Clear();
        frame.ForwardStack.Clear();
        var page = frame.Content as Page;
        frame.Content = null;
        await WaitForAsync(() => page is null || !page.IsLoaded);
        Assert(frame.Content is null && !frame.CanGoBack && !frame.CanGoForward, "The smoke host unloads its pages before shutdown");
    }

    private static async Task<string?> RunChecksAsync(MainWindow window)
    {
        try
        {
            await Task.Delay(300);
            await VerifyContractsAsync();
            await VerifyShutdownReportAsync();
            VerifyLocalizedResources();
            VerifyMalformedChartFormats();
            VerifyFlowChartAutomationNames();
            VerifyReferenceLineOptions();
            VerifyMilestoneContracts();
            VerifyLinkedViewports();
            var root = (FrameworkElement)window.Content;
            var frame = Descendants(root).OfType<Frame>().Single();
            var titleBar = Descendants(root).OfType<TitleBar>().Single();
            Assert(
                titleBar.IsPaneToggleButtonVisible && titleBar.Content is AutoSuggestBox,
                "Custom title bar contains pane toggle and search");
            var navigation = Descendants(root).OfType<NavigationView>().Single();
            Assert(
                navigation.DisplayMode != NavigationViewDisplayMode.Expanded || navigation.IsPaneOpen,
                "Expanded navigation starts with its pane open");
            Assert(!frame.CanGoBack && !titleBar.IsBackButtonVisible, "The initial overview has no back navigation");
            Assert(
                frame.Content is ChartsOverviewPage && navigation.SelectedItem is NavigationViewItem { Tag: "overview" },
                "The shared Charts overview is selected on startup");
            var menu = navigation.MenuItems.OfType<NavigationViewItem>().Select(item => (string)item.Tag).ToArray();
            Assert(
                menu[0] == "overview"
                && Array.IndexOf(menu, "palettes") > Array.IndexOf(menu, "gauge")
                && menu.Skip(15).Take(3).SequenceEqual(new[] { "palettes", "legends", "interactions" }),
                "Controls sit between the overview and the three guides in the Charts list");
            await VerifyChartResilienceAsync((Grid)root);
            await VerifyInitiallyPausedGraphAsync(root);
            await VerifyCompactSparklineAsync(root);
            VerifyFilledPieRenderer();
            VerifySelectionContracts();
            VerifyScatterNavigation();
            await VerifyAxisContractsAsync((Grid)root);
            await VerifySelectionFallbackAsync((Grid)root);
            VerifyKeyedSelectionAndVisibility();
            VerifyVisibleNavigation();
            VerifyRangeVisibility();
            await VerifyInlineBarsAsync((Grid)root);
            await VerifyInlineLinesAsync((Grid)root);
            await VerifyInlineScatterAsync((Grid)root);
            await VerifySharedMarkLifetimeAsync();
            await VerifyInlineMarksAsync((Grid)root);
            await VerifyInlineDoughnutAsync((Grid)root);
            await VerifyInlineLiveGraphAsync((Grid)root);
            await VerifyInlineFamiliesAsync((Grid)root);
            await VerifyHierarchyLabelContrastAsync((Grid)root);
            await VerifySankeyInteractionsAsync((Grid)root);
            await VerifyInteractiveRefreshAsync((Grid)root);
            await VerifySourceHoverRefreshAsync((Grid)root);
            await VerifyGaugeBrushPrecedenceAsync((Grid)root);
            await VerifyGaugeLabelTemplateAsync((Grid)root);
            await VerifyChartLifetimeAsync((Grid)root);
            await VerifyResponsiveDoughnutLegendAsync(root);
            foreach (var theme in new[] { ElementTheme.Light, ElementTheme.Dark })
            {
                root.RequestedTheme = theme;
                foreach (var tag in new[]
                         {
                             "overview", "live", "line-chart", "scatter-chart", "spider-chart", "heatmap", "sankey", "funnel",
                             "treemap", "icicle", "sunburst", "bar-chart", "bar", "gauge", "doughnut", "legends", "palettes",
                             "interactions", "dashboard-widgets", "monitor", "memory-analysis", "sales-performance", "web-analytics",
                             "chart-performance", "settings", "live", "doughnut"
                         })
                {
                    window.NavigateTo(tag);
                    var page = (Page)frame.Content;
                    if (!page.IsLoaded)
                    {
                        var loaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                        void OnLoaded(object sender, RoutedEventArgs args) => loaded.TrySetResult();
                        page.Loaded += OnLoaded;
                        try
                        {
                            await loaded.Task.WaitAsync(TimeSpan.FromSeconds(15));
                        }
                        catch (TimeoutException error)
                        {
                            throw new TimeoutException($"{theme}: {tag} did not load.", error);
                        }
                        finally
                        {
                            page.Loaded -= OnLoaded;
                        }
                    }

                    await Task.Delay(200);
                    Assert(page.IsLoaded && ReferenceEquals(frame.Content, page), $"{theme}: {tag} page loaded");
                    var viewport = tag == "settings" ? (ScrollViewer)page.FindName("PageScroll") : ((GalleryPageLayout)page.Content).Scroll;
                    Assert(
                        frame.Margin.Right == 0 && viewport.ActualWidth > 0 && Math.Abs(viewport.ActualWidth - frame.ActualWidth) <= 1,
                        $"{theme}: {tag} uses the full width of the frame for scrolling");
                    if (tag != "settings")
                    {
                        await VerifySampleLayoutAsync((GalleryPageLayout)page.Content, tag);
                    }

                    var controls = GetSampleControls((DependencyObject)frame.Content);
                    if (theme == ElementTheme.Light)
                    {
                        VerifyStylingGuide((Page)frame.Content);
                    }

                    if (tag is "live" or "line-chart" or "scatter-chart" or "spider-chart" or "heatmap" or "treemap" or "icicle"
                        or "sunburst" or "bar-chart" or "bar" or "gauge" or "doughnut" or "sankey" or "funnel")
                    {
                        VerifySampleCustomization(controls.OfType<ChartSampleOptions>().First());
                    }

                    foreach (var control in controls.Where(item => item is BarChart or LineChart or ScatterChart or TreemapChart
                                 or IcicleChart or SunburstChart or LiveAreaGraph or VerticalUsageBar or RadialGauge or DoughnutGraph
                                 or SpiderChart or HeatmapChart or SankeyChart or FunnelChart))
                    {
                        if (tag == "web-analytics" && control is (BarChart or HeatmapChart or FunnelChart))
                        {
                            continue;
                        }

                        Assert(
                            control.Template != null && control.ActualWidth > 0 && control.ActualHeight > 0,
                            $"{theme}: {tag} {control.GetType().Name} template and layout");
                        if (control is VerticalUsageBar)
                        {
                            Assert(Descendants(control).OfType<Canvas>().Any(), $"{theme}: {tag} meter visuals");
                        }
                        else if (control is LiveAreaGraph)
                        {
                            Assert(Descendants(control).OfType<CanvasAnimatedControl>().Any(), $"{theme}: {tag} animated canvas created");
                        }
                        else if (control is DoughnutGraph)
                        {
                            Assert(Descendants(control).OfType<CanvasControl>().Any(), $"{theme}: {tag} canvas created");
                        }
                    }

                    if (controls.Any(item => item.Name == "InlineChart"))
                    {
                        await VerifyInlineExampleAsync(controls);
                    }

                    if (tag is "treemap" or "icicle" or "sunburst" or "sankey" or "spider-chart" or "gauge")
                    {
                        VerifyPaletteExample(tag, controls);
                    }

                    if (tag is "treemap" or "icicle" or "sunburst")
                    {
                        var modes = controls.OfType<ComboBox>().Single(box => box.Name == "FolderMode");
                        var folder = controls.Single(chart => chart.Name == "Folders");
                        Assert(ChartSelection.GetMode(folder) == ListViewSelectionMode.None, "Folders open in browse mode");
                        modes.SelectedIndex = 1;
                        Assert(
                            ChartSelection.TrySelectNode(folder, "packages")
                            && ChartSelection.GetSelectionEffect(folder) == ChartSelectionEffect.Outline
                            && Descendants(page).OfType<TextBlock>().Single(text => text.Name == "FolderHint").Text
                                .Contains("40 GB", StringComparison.Ordinal), "A node reports its size without dimming siblings");
                        modes.SelectedIndex = 0;
                        Assert(
                            ChartSelection.GetSelectedItem(folder) is null && ChartSelection.GetMode(folder) == ListViewSelectionMode.None,
                            "Returning to browse clears selection before navigation");
                    }

                    if (tag == "overview")
                    {
                        await VerifyChartsOverviewAsync(page, controls);
                    }
                    else if (tag == "chart-performance")
                    {
                        await VerifyPerformanceExampleAsync(page);
                    }
                    else if (tag == "bar-chart")
                    {
                        await VerifyInlineGalleryAsync(controls);
                        VerifyBarChartGallery(controls);
                    }
                    else if (tag == "line-chart")
                    {
                        VerifySharedSampleHeader((Page)frame.Content);
                        await VerifyLineChartGalleryAsync(controls);
                        await VerifyLineLegendAsync(controls);
                    }
                    else if (tag == "scatter-chart")
                    {
                        await VerifyScatterChartGalleryAsync(controls);
                    }
                    else if (tag == "spider-chart")
                    {
                        await VerifySpiderGalleryAsync(controls);
                    }
                    else if (tag == "heatmap")
                    {
                        await VerifyHeatmapGalleryAsync(controls);
                    }
                    else if (tag == "sankey")
                    {
                        VerifySankeyGallery(controls);
                        await VerifySankeyFeedbackAsync(controls);
                    }
                    else if (tag == "funnel")
                    {
                        VerifyFunnelGallery(controls);
                    }
                    else if (tag == "treemap")
                    {
                        await VerifyTreemapGalleryAsync(controls);
                    }
                    else if (tag == "icicle")
                    {
                        await VerifyIcicleGalleryAsync(controls);
                    }
                    else if (tag == "sunburst")
                    {
                        await VerifySunburstGalleryAsync(controls);
                    }
                    else if (tag == "monitor")
                    {
                        await VerifySystemMonitorAsync(controls);
                    }
                    else if (tag == "memory-analysis")
                    {
                        VerifyMemoryAnalysis(controls);
                    }
                    else if (tag == "dashboard-widgets")
                    {
                        VerifyDashboardWidgets(controls);
                    }
                    else if (tag == "sales-performance")
                    {
                        VerifySalesPerformance(controls);
                    }
                    else if (tag == "web-analytics")
                    {
                        await VerifyWebAnalyticsAsync((Page)frame.Content);
                        var reportBottom = viewport.TransformToVisual(root).TransformPoint(new Point(0, viewport.ActualHeight)).Y;
                        Assert(
                            frame.Margin.Bottom == 0 && Math.Abs(reportBottom - root.ActualHeight) <= 1,
                            "The Web analytics scrolling viewport reaches the bottom of the gallery");
                    }
                    else if (tag == "bar")
                    {
                        VerifyHorizontalMeterLayout(controls.OfType<VerticalUsageBar>().Single(bar => bar.Name == "HorizontalStackedBar"));
                        await VerifyCompactSegmentedMeterAsync(controls);
                    }
                    else if (tag == "gauge")
                    {
                        controls.OfType<Expander>().Single(item => item.Name == "GaugeAppearance").IsExpanded = true;
                        page.UpdateLayout();
                        await VerifyRadialGaugeGalleryAsync(GetSampleControls(page));
                    }
                    else if (tag == "live")
                    {
                        await VerifyLiveGraphLegendsAsync((Page)frame.Content);
                        var sparkline = controls.OfType<LiveAreaGraph>()
                            .Single(graph => graph.Presentation == LiveGraphPresentation.Sparkline);
                        Assert(
                            Near(sparkline.ActualHeight, 56)
                            && sparkline.Series.Count == 1
                            && sparkline.AreaFillMode == ChartAreaFillMode.Minimum
                            && sparkline.MarkerPlacement == ChartMarkerPlacement.Last,
                            $"{theme}: the dashboard tile displays a compact CPU sparkline with fill and marker");
                    }
                    else if (tag == "doughnut")
                    {
                        var charts = controls.OfType<DoughnutGraph>().Where(chart => chart.ShowLegend && chart.Data is not null).ToArray();
                        Assert(
                            charts.Length == 2
                            && charts.Any(chart => chart.Mode == DoughnutGraphMode.Doughnut)
                            && charts.Any(chart => chart.Mode == DoughnutGraphMode.Pie),
                            $"{theme}: the gallery shows both slice presentations with legends");
                        Assert(
                            charts.All(chart => chart.SelectedOffset > 0 && ChartSelection.GetMode(chart) == ListViewSelectionMode.Single),
                            "Both slice examples allow selecting and offsetting a slice");
                        var available = controls.OfType<CheckBox>().Single(box => box.Name == "OutlineAvailable");
                        var offset = controls.OfType<CheckBox>().Single(box => box.Name == "OffsetAvailable");
                        var pie = charts.Single(chart => chart.Mode == DoughnutGraphMode.Pie);
                        var pieCard = controls.OfType<ExampleCard>().Single(card => card.Name == "PieExample");
                        Assert(
                            charts.All(chart => chart.Data!.Series.All(series => series.Appearance?.FillMode != ChartFillMode.OutlineOnly)),
                            "Storage charts start filled");
                        offset.IsChecked = true;
                        Assert(
                            ChartSelection.GetSelectedIndex(pie) == -1
                            && pie.Data!.Series[2].Offset == 10
                            && charts.Single(chart => chart != pie).Data!.Series[2].Offset == 0
                            && pieCard.CSharp.Contains("Offset = 10", StringComparison.Ordinal),
                            "A fixed offset moves Available on the pie without requiring selection or affecting the ring");
                        available.IsChecked = true;
                        Assert(
                            pie.Data!.Series[2].Offset == 10
                            && pieCard.CSharp.Contains("FillMode = ChartFillMode.OutlineOnly", StringComparison.Ordinal),
                            "The fixed offset combines with the available space outline");
                        offset.IsChecked = false;
                        Assert(
                            pie.Data!.Series[2].Offset == 0 && !pieCard.CSharp.Contains("Offset =", StringComparison.Ordinal),
                            "Clearing the fixed offset restores selection-only movement and the matching snippet");
                        Assert(
                            charts.All(chart =>
                                chart.Data!.Series[2].Appearance is { FillMode: ChartFillMode.OutlineOnly, StrokeThickness: 2 }
                                && chart.Data.Series.Take(2).All(series => series.Appearance?.FillMode != ChartFillMode.OutlineOnly)),
                            "Only available space is outlined in the storage examples");
                        available.IsChecked = false;
                        Assert(charts.All(chart => chart.Data!.Series[2].Appearance is null), "Disabling the override restores both fills");
                        var slider = controls.OfType<Slider>().Single(item => item.Name == "SliceOffset");
                        slider.Value = 4;
                        offset.IsChecked = true;
                        foreach (var chart in charts)
                        {
                            ChartSelection.SetSelectedIndex(chart, 2);
                        }

                        Assert(
                            pie.SelectedOffset == 4
                            && pie.Data!.Series[2].Offset == 10
                            && pieCard.Xaml.Contains("SelectedOffset=\"4\"", StringComparison.Ordinal),
                            "The sample exports separate selected and persistent offsets");
                        var reset = controls.OfType<Button>().Single(item => item.Name == "ResetStorage");
                        var invoke = (IInvokeProvider)FrameworkElementAutomationPeer.CreatePeerForElement(reset)!.GetPattern(
                            PatternInterface.Invoke)!;
                        invoke.Invoke();
                        await WaitForAsync(() => offset.IsChecked == false);
                        Assert(
                            pie.SelectedOffset == 12
                            && charts.All(chart => ChartSelection.GetSelectedIndex(chart) == -1 && chart.Data!.Series[2].Offset == 0),
                            "Reset removes both selection and fixed offsets");
                        Assert(
                            charts.All(chart =>
                                GetLegendShares(GetDoughnutLegend(chart)).SequenceEqual(new[] { Share(0.42), Share(0.26), Share(0.32) })),
                            $"{theme}: the gallery legends report the same storage shares");
                    }
                    else if (tag == "legends")
                    {
                        await VerifyLegendPlacementAsync(controls);
                    }
                    else if (tag == "palettes")
                    {
                        await VerifyPaletteComparisonAsync((Page)frame.Content, controls, theme);
                    }
                    else if (tag == "interactions")
                    {
                        VerifyLinkedExample((Page)frame.Content, controls);
                    }

                    foreach (var canvas in Descendants((DependencyObject)frame.Content).OfType<CanvasControl>())
                    {
                        await WaitForDrawAsync(canvas);
                        Assert(true, $"{theme}: {tag} Win2D draw");
                    }

                    foreach (var canvas in Descendants((DependencyObject)frame.Content).OfType<CanvasAnimatedControl>())
                    {
                        var draws = 0;
                        void OnDraw(ICanvasAnimatedControl sender, CanvasAnimatedDrawEventArgs args) => Interlocked.Increment(ref draws);
                        canvas.Draw += OnDraw;
                        try
                        {
                            canvas.Invalidate();
                            await WaitForAsync(() => Volatile.Read(ref draws) > 0);
                            Assert(true, $"{theme}: {tag} animated Win2D draw");
                        }
                        finally
                        {
                            canvas.Draw -= OnDraw;
                        }
                    }
                }
            }

            window.AppWindow.Resize(new Windows.Graphics.SizeInt32(720, 900));
            window.NavigateTo("overview");
            await WaitForAsync(() => frame.Content is ChartsOverviewPage { IsLoaded: true, ActualWidth: > 0 });
            var home = (ChartsOverviewPage)frame.Content;
            var guides = (Grid)home.FindName("Guides");
            var approaches = (Grid)home.FindName("Approaches");
            Assert(
                ((GalleryPageLayout)home.Content).Scroll.ScrollableWidth == 0
                && (home.ActualWidth >= 780 || (guides.RowDefinitions.Count == 3 && approaches.RowDefinitions.Count == 3)),
                "Overview guides and data choices stack at narrow widths");
            var sourceLink = Descendants(approaches).OfType<HyperlinkButton>().First();
            var source
                = (IInvokeProvider)FrameworkElementAutomationPeer.CreatePeerForElement(sourceLink)!.GetPattern(PatternInterface.Invoke)!;
            source.Invoke();
            var starter = (ExampleCard)home.FindName("FirstChart");
            await WaitForAsync(() => ((Expander)starter.FindName("SourceExpander")).IsExpanded);
            Assert(
                ReferenceEquals(((SelectorBar)starter.FindName("SourceLanguage")).SelectedItem, starter.FindName("XamlSourceItem"))
                && ((Button)starter.FindName("CopySource")).IsEnabled, "View XAML opens the copyable starter source");
            var legends = Descendants(guides).OfType<Button>()
                .Single(item => AutomationProperties.GetAutomationId(item) == nameof(ChartLegendsPage));
            var open = (IInvokeProvider)FrameworkElementAutomationPeer.CreatePeerForElement(legends)!.GetPattern(PatternInterface.Invoke)!;
            open.Invoke();
            await WaitForAsync(() => frame.Content is ChartLegendsPage { IsLoaded: true });
            Assert(
                navigation.SelectedItem is NavigationViewItem { Tag: "legends" }, "Opening a guide selects the matching navigation item");
            frame.GoBack();
            await WaitForAsync(() => frame.Content is ChartsOverviewPage { IsLoaded: true });
            Assert(navigation.SelectedItem is NavigationViewItem { Tag: "overview" }, "Back from a guide returns to Charts overview");
            window.NavigateTo("palettes");
            await WaitForAsync(() => frame.Content is ChartPalettesPage { IsLoaded: true } palettes
                                     && Descendants(palettes).OfType<BarChart>().Count(chart => chart.ActualWidth > 0) == 2);
            var comparison = (Page)frame.Content;
            var scroll = ((GalleryPageLayout)comparison.Content).Scroll;
            var pair = GetSampleControls(comparison).OfType<BarChart>().ToArray();
            Assert(
                scroll.ScrollableWidth == 0
                && Math.Abs(scroll.ActualWidth - frame.ActualWidth) <= 1
                && (comparison.ActualWidth >= 680 || Grid.GetRow(pair[1]) > Grid.GetRow(pair[0])),
                "The compact palette view stacks comparisons without horizontal scrolling");
            comparison.Width = 320;
            await Task.Delay(150);
            Assert(
                ((ComboBox)comparison.FindName("FirstPalette")).ActualWidth >= 140
                && ((ComboBox)comparison.FindName("SecondPalette")).ActualWidth >= 140
                && scroll.ScrollableWidth == 0, "Both palette pickers remain readable at phone width");
            comparison.ClearValue(FrameworkElement.WidthProperty);
            window.NavigateTo("icicle");
            await WaitForAsync(() => frame.Content is IcicleChartPage { IsLoaded: true } icicle
                                     && Descendants(icicle).OfType<IcicleChart>()
                                         .Any(chart => chart.Name == "Folders" && chart.ActualWidth > 0));
            var folders = (IcicleChartPage)frame.Content;
            var depth = ((IcicleChart)folders.FindName("Folders")).MaxDepth;
            Assert(depth == (folders.ActualWidth < 600 ? 2 : 3), "The initial icicle depth follows the available width");
            window.NavigateTo("line-chart");
            await WaitForAsync(() => frame.Content is LineChartPage { IsLoaded: true } lines
                                     && Descendants(lines).OfType<LineChart>().Count(chart => chart.ActualWidth > 0) >= 4);
            await VerifyLineChartGalleryAsync(GetSampleControls((DependencyObject)frame.Content));
            window.NavigateTo("bar-chart");
            await WaitForAsync(() => frame.Content is BarChartPage { IsLoaded: true } bars
                                     && Descendants(bars).OfType<BarChart>().Count(chart => chart.ActualWidth > 0) >= 7);
            VerifyBarChartGallery(GetSampleControls((DependencyObject)frame.Content));
            window.NavigateTo("gauge");
            await WaitForAsync(() => frame.Content is RadialGaugePage { IsLoaded: true } gauges
                                     && Descendants(gauges).OfType<Slider>()
                                         .Any(slider => slider.Name == "Saved" && slider.ActualWidth > 0));
            var savings = (ExampleCard)((Page)frame.Content).FindName("SavingsExample");
            var savingsSidebar = (Border)savings.FindName("SampleSidebar");
            Assert(
                Grid.GetRow(savingsSidebar) == 1
                && Grid.GetColumn(savingsSidebar) == 0
                && savingsSidebar.ActualWidth <= savings.ActualWidth, "The savings sidebar stacks below the gauge in a narrow window");
            window.NavigateTo("bar");
            await WaitForAsync(() => frame.Content is VerticalUsageBarPage { IsLoaded: true } meters
                                     && Descendants(meters).OfType<VerticalUsageBar>().Any(chart => chart.ActualWidth > 0));
            foreach (var example in Descendants((DependencyObject)frame.Content).OfType<ExampleCard>())
            {
                var sidebar = (Border)example.FindName("SampleSidebar");
                var options = (Button)example.FindName("OptionsButton");
                Assert(
                    sidebar.Visibility == Visibility.Visible
                    && Grid.GetColumn(sidebar) == 0
                    && Grid.GetRow(sidebar) == 1
                    && sidebar.ActualWidth <= example.ActualWidth,
                    $"{example.Header}: sample controls stack below the chart in a narrow window");
                Assert(
                    options.Visibility == (example.Options is null ? Visibility.Collapsed : Visibility.Visible) && options.Flyout is Flyout,
                    $"{example.Header}: the sidebar offers the options flyout when the example has options");
                example.ShowSource();
                Assert(((Expander)example.FindName("SourceExpander")).IsExpanded, $"{example.Header}: sample source expands");
            }

            return null;
        }
        catch (Exception error)
        {
            return error.ToString();
        }
    }

    private static async Task VerifyShutdownReportAsync()
    {
        var path = System.IO.Path.GetTempFileName();
        try
        {
            foreach (var failure in new string?[] { null, "Earlier check failed" })
            {
                string? checkpoint = null;
                var passed = await CompleteAsync(path, failure, () =>
                {
                    checkpoint = File.ReadAllText(path);
                    throw new InvalidOperationException("Simulated cleanup failure");
                });
                using var pending = JsonDocument.Parse(checkpoint!);
                using var final = JsonDocument.Parse(File.ReadAllText(path));
                var error = final.RootElement.GetProperty("Error").GetString()!;
                Assert(!pending.RootElement.GetProperty("Passed").GetBoolean()
                    && pending.RootElement.GetProperty("Checks").GetArrayLength() == Checks.Count
                    && (failure is null || pending.RootElement.GetProperty("Error").GetString() == failure)
                    && !passed && !final.RootElement.GetProperty("Passed").GetBoolean()
                    && error.Contains("Simulated cleanup failure", StringComparison.Ordinal)
                    && (failure is null || error.Contains(failure, StringComparison.Ordinal)),
                    failure is null
                        ? "The smoke report remains unsuccessful when cleanup fails"
                        : "The smoke report preserves completed checks and the original failure across cleanup");
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static async Task VerifySampleLayoutAsync(GalleryPageLayout layout, string tag)
    {
        var header = layout.PageHeader;
        var scroll = layout.Scroll;
        var description = (TextBlock)layout.FindName("Description");
        var divider = (Border)header.FindName("HeaderDivider");
        var picker = (DropDownButton)header.FindName("ExamplesButton");
        var hasExamples = tag == "palettes" || layout.Body.Children.OfType<ExampleCard>().Count() > 1;
        var expected = hasExamples ? Visibility.Visible : Visibility.Collapsed;
        Assert(Math.Abs(header.ActualWidth - layout.Body.ActualWidth) <= 1, $"{tag} keeps the header as wide as the examples");
        Assert(
            description.ActualHeight > 0
            && description.Text == header.Description
            && picker.Visibility == expected
            && divider.Visibility == Visibility.Collapsed, $"{tag} opens with its description and matching example menu");

        if (scroll.ScrollableHeight <= description.ActualHeight + 1)
        {
            return;
        }

        var top = header.TransformToVisual(layout).TransformPoint(default).Y;
        scroll.ChangeView(null, description.ActualHeight + 1, null, disableAnimation: true);
        double DescriptionBottom() => description.TransformToVisual(scroll).TransformPoint(new Point(0, description.ActualHeight)).Y;
        await WaitForAsync(() => divider.Visibility == Visibility.Visible && DescriptionBottom() <= 1);
        Assert(
            Math.Abs(header.TransformToVisual(layout).TransformPoint(default).Y - top) <= 1
            && picker.Visibility == expected
            && DescriptionBottom() <= 1, $"{tag} pins the compact header and scrolls the description away");
        scroll.ChangeView(null, 0, null, disableAnimation: true);
        await WaitForAsync(() => divider.Visibility == Visibility.Collapsed && scroll.VerticalOffset == 0);
        Assert(scroll.VerticalOffset == 0 && picker.Visibility == expected, $"{tag} restores the expanded header at the top");
    }

    private static async Task VerifyHeaderOverflowAsync(GalleryPageLayout layout)
    {
        var header = layout.PageHeader;
        var bar = (CommandBar)header.FindName("ResourceLinks");
        var buttons = bar.PrimaryCommands.Cast<AppBarButton>().ToArray();
        Assert(buttons.Length == 4, "Web analytics exposes all four header commands");

        static TextBlock? VisibleLabel(AppBarButton button) => Descendants(button).OfType<TextBlock>()
            .FirstOrDefault(text => text.Text == button.Label && text.Visibility == Visibility.Visible && text.ActualWidth > 0);

        header.Width = 240;
        try
        {
            await WaitForAsync(() => header.ActualWidth == 240);
            var overflow = buttons.Where(button => button.IsInOverflow).ToArray();
            Assert(overflow.Length >= 2, "A narrow header moves multiple commands into the menu");
            bar.IsOpen = true;
            await WaitForAsync(() => overflow.All(button => button.IsLoaded && VisibleLabel(button) != null));
            foreach (var button in overflow)
            {
                var label = VisibleLabel(button)!;
                Assert(
                    !label.IsTextTrimmed
                    && double.IsNaN(button.Width)
                    && Math.Abs(button.ActualWidth - overflow[0].ActualWidth) <= 1
                    && Math.Abs(button.ActualHeight - label.ActualHeight) <= 1,
                    $"{button.Label} uses a full-width, compact overflow row with a visible label");
            }
        }
        finally
        {
            bar.IsOpen = false;
            header.ClearValue(FrameworkElement.WidthProperty);
        }

        layout.Width = 1126;
        await WaitForAsync(() => bar.DefaultLabelPosition == CommandBarDefaultLabelPosition.Right
                                 && buttons.All(button => !button.IsInOverflow && button.IsLoaded && VisibleLabel(button) != null));
        foreach (var button in buttons)
        {
            var label = VisibleLabel(button)!;
            var textCenter = label.TransformToVisual(button).TransformPoint(new Point(0, label.ActualHeight / 2));
            var icon = button.Icon;
            var iconCenter = icon.TransformToVisual(button).TransformPoint(new Point(0, icon.ActualHeight / 2));
            Assert(Math.Abs(textCenter.Y - iconCenter.Y) <= 1, $"{button.Label} returns from overflow aligned with its icon");
        }
    }

    private static void VerifySharedSampleHeader(Page page)
    {
        var header = Descendants(page).OfType<GalleryPageHeader>().Single();
        var info = (Button)header.FindName("ApiInformationButton");
        var toggle = (ToggleButton)header.FindName("PreviewThemeToggle");
        var previews = Descendants(page).OfType<ExampleCard>().Select(card => (Border)card.FindName("PreviewBorder")).ToArray();

        Assert(
            info.Flyout is Flyout
            && header.ApiNamespace == "JPSoftworks.DesktopToolkit.Charts"
            && !string.IsNullOrWhiteSpace(header.ApiNotes), "The shared header shows the chart API information");
        Assert(
            previews.Length > 1 && toggle.IsChecked == false && previews.All(preview => preview.RequestedTheme == ElementTheme.Default),
            "Sample previews follow the gallery theme by default");
        Assert(
            !Descendants(page).OfType<Grid>().Any(grid => grid.Name == "SetupBlock"),
            "Samples without a setup command do not create the command panel");

        var galleryTheme = header.ActualTheme;
        var alternate = galleryTheme == ElementTheme.Dark ? ElementTheme.Light : ElementTheme.Dark;
        toggle.IsChecked = true;
        Assert(
            previews.All(preview => preview.RequestedTheme == alternate) && header.ActualTheme == galleryTheme,
            "The shared theme toggle switches every sample preview and leaves the page header theme alone");
        toggle.IsChecked = false;
        Assert(
            previews.All(preview => preview.RequestedTheme == ElementTheme.Default),
            "Turning the shared theme toggle off restores inherited themes");
    }

    private static void VerifyStylingGuide(Page page)
    {
        var header = Descendants(page).OfType<SamplePageHeader>().SingleOrDefault();
        if (header?.StylingControl is not { } control)
        {
            return;
        }

        var guide = ChartStylingGuide.Get(control);
        Assert(
            guide is { Entries.Length: 4, Xaml.Length: > 0 } && header.StylingExample is { } name && page.FindName(name) is ExampleCard,
            $"{control} links to its styling guide and a live preview");

        var dictionary = (ResourceDictionary)Microsoft.UI.Xaml.Markup.XamlReader.Load(
            $$"""
              <ResourceDictionary
                  xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                  xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                  xmlns:charts="using:JPSoftworks.DesktopToolkit.Charts">
                  {{guide!.Xaml}}
              </ResourceDictionary>
              """);
        Assert(
            dictionary.Values.OfType<Style>().Single().TargetType.Name == control,
            $"{control} styling example loads as a keyed XAML style");
    }

    private static async Task VerifyPerformanceExampleAsync(Page page)
    {
        var card = (ExampleCard)page.FindName("PerformanceCard");
        var example = Descendants(card).OfType<Examples.ChartPerformanceExample>().Single();
        var plot = (Grid)example.FindName("Plot");
        var navigation = (TextBlock)example.FindName("NavigationHint");
        var run = (Button)example.FindName("Run");
        var preference = (ComboBox)example.FindName("Preference");
        var kind = (ComboBox)example.FindName("ChartKind");
        var size = (ComboBox)example.FindName("DatasetSize");
        var rate = (TextBlock)example.FindName("Rate");
        var gap = (TextBlock)example.FindName("Gap");
        var apply = (TextBlock)example.FindName("ApplyTime");
        await WaitForAsync(() => run.IsEnabled && plot.Children.Count == 1);
        var scatter = (ScatterChart)plot.Children.Single();
        var data = scatter.Data!;
        Assert(data.Series[0].Points.Count == 100_000 && apply.Text.EndsWith(" ms", StringComparison.Ordinal),
            "The performance page starts with 100k scatter points and reports layout time");
        Assert(navigation.Visibility == Visibility.Visible && !scatter.IsInspectionEnabled && scatter.DragMode == ScatterChartDragMode.Zoom,
            "The scatter example offers mouse navigation without hover work during the benchmark");
        Assert(scatter.GridLineBrush is not null && scatter.AxisLineBrush is not null && scatter.GridLineBrush != scatter.AxisLineBrush,
            "The performance chart distinguishes the axes from the grid");
        preference.SelectedIndex = 1;
        Assert(ReferenceEquals(scatter.Data, data) && ChartRendering.GetPreference(scatter) == ChartRenderingPreference.PreferPerformance,
            "Changing preference preserves the measured data");
        Click(run);
        await WaitForAsync(() => rate.Text != "-" && scatter.VisibleViewport is { MinimumX: > 375 });
        Click(run);
        await WaitForAsync(() => (string)run.Content == "Run pan at 4x");
        Assert(gap.Text.EndsWith(" ms", StringComparison.Ordinal), "The pan reports intervals between UI updates");
        Assert(scatter.ZoomBy(1.35) && scatter.PanBy(-0.1, 0.1), "Manual navigation can resume after the test pan");
        Click((Button)example.FindName("Fit"));
        await WaitForAsync(() => scatter.VisibleViewport is null);
        Click((Button)example.FindName("Refresh"));
        await WaitForAsync(() => !ReferenceEquals(scatter.Data, data) && run.IsEnabled);
        kind.SelectedIndex = 1;
        await WaitForAsync(() => run.IsEnabled && plot.Children.Single() is LineChart);
        var line = (LineChart)plot.Children.Single();
        Assert(line.Data!.Series.Count == 4 && line.Data.Series.All(series => series.Points.Count == 25_000),
            "The line example splits the point count across four channels");
        Assert(navigation.Visibility == Visibility.Visible && !line.IsInspectionEnabled && line.ZoomBy(1.35) && line.PanBy(0.1),
            "The line example supports horizontal navigation without hover inspection");
        size.SelectedIndex = 0;
        await WaitForAsync(() => line.Data!.Series[0].Points.Count == 2500);
        preference.SelectedIndex = 2;
        Assert(ChartRendering.GetPreference(line) == ChartRenderingPreference.PreferMemory, "The line example supports memory mode");
        preference.SelectedIndex = 0;
        kind.SelectedIndex = 2;
        await WaitForAsync(() => run.IsEnabled && plot.Children.Single() is SunburstChart);
        var ring = (SunburstChart)plot.Children.Single();
        Assert(ring.Data!.Root.Children.Count == 10_000, "The sunburst example includes ten thousand leaves");
        Assert(navigation.Visibility == Visibility.Collapsed, "The rotation example hides pan and zoom instructions");
        Click(run);
        await WaitForAsync(() => ring.StartAngle > -90 && rate.Text != "-");
        Click((Button)example.FindName("Fit"));
        await WaitForAsync(() => ring.StartAngle == -90);
        card.ShowSource();
        await WaitForAsync(() => ((Expander)card.FindName("SourceExpander")).IsExpanded);
        TraceShutdown($"Performance source viewer: {((ContentPresenter)card.FindName("SourceHost")).Content.GetType().FullName}");
        var source = typeof(ExampleCard).GetField("_displayedSource", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var tabs = (SelectorBar)card.FindName("SourceLanguage");
        var copy = (Button)card.FindName("CopySource");
        await WaitForAsync(() => copy.IsEnabled && source.GetValue(card) is string xaml && xaml.Contains("DatasetSize", StringComparison.Ordinal));
        tabs.SelectedItem = (SelectorBarItem)card.FindName("CSharpSourceItem");
        await WaitForAsync(() => source.GetValue(card) is string text && text.Contains("ChartRendering.SetPreference", StringComparison.Ordinal));
        Assert(copy.IsEnabled, "The performance example displays its copyable XAML and C# source");

        static void Click(Button button)
        {
            var peer = FrameworkElementAutomationPeer.CreatePeerForElement(button)!;
            ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)!).Invoke();
        }
    }

    private static async Task VerifyChartsOverviewAsync(Page page, Control[] controls)
    {
        var guides = (Grid)page.FindName("Guides");
        var cards = guides.Children.OfType<Button>().ToArray();
        Assert(
            cards.Select(AutomationProperties.GetAutomationId).SequenceEqual(
                new[] { nameof(ChartPalettesPage), nameof(ChartLegendsPage), nameof(ChartInteractionsPage) })
            && cards.All(item => AutomationProperties.GetName(item).Length > 0 && item.IsTabStop),
            "The overview exposes three named, keyboard-accessible guide buttons");
        Assert(
            cards.All(card =>
                Descendants(card).OfType<ImageIcon>().Any(icon =>
                    icon.Source is SvgImageSource source
                    && File.Exists(System.IO.Path.Combine(AppContext.BaseDirectory, source.UriSource.AbsolutePath.TrimStart('/'))))
                && Descendants(card).OfType<TextBlock>().Any(label => label.Text == AutomationProperties.GetName(card))),
            "Each overview guide displays its gallery icon and title");
        var previews = Descendants(guides).OfType<Control>().Where(item => item is BarChart or LineChart or ScatterChart).ToArray();
        Assert(
            previews.Length == 3
            && previews.All(item => !item.IsTabStop && !item.IsHitTestVisible)
            && ChartSelection.GetSelectedPoint(previews.OfType<ScatterChart>().Single()) is not null,
            "Guide previews illustrate the features without intercepting input");
        var choices = Descendants((StackPanel)page.FindName("ChartIndex")).OfType<HyperlinkButton>().ToArray();
        var scenarios = Descendants((StackPanel)page.FindName("ScenarioIndex")).OfType<HyperlinkButton>().ToArray();
        Assert(
            choices.Length == 15
            && scenarios.Length == 5
            && choices.Any(item => AutomationProperties.GetAutomationId(item) == nameof(ChartPerformancePage))
            && choices.Concat(scenarios).Select(AutomationProperties.GetAutomationId).Distinct().Count() == 20,
            "The overview links to each chart and scenario once");
        var card = controls.OfType<ExampleCard>().Single();
        var approaches = (Grid)page.FindName("Approaches");
        var links = Descendants(approaches).OfType<HyperlinkButton>().ToArray();
        Assert(
            links.Length == 3
            && links.All(link => link.IsTabStop && link.Content is TextBlock { Text.Length: > 0 })
            && approaches.TransformToVisual(page).TransformPoint(default).Y
            >= card.TransformToVisual(page).TransformPoint(default).Y + card.ActualHeight,
            "The starter chart is followed by links to inline XAML, snapshot binding and live data");
        var first = Descendants(card).OfType<BarChart>().Single();
        var resources = page.GetType().Assembly.GetManifestResourceNames();
        Assert(
            first.Data is null
            && first.Series.Count == 1
            && first.Series[0].Items.Count == 5
            && GetChartBars(first).Length == 5
            && resources.Contains("ExampleSource.FirstChartExample.xaml")
            && resources.Contains("ExampleSource.FirstChartExample.xaml.cs"),
            "The starter chart renders five bars declared entirely in the embedded XAML");
        var toggle = (ToggleButton)controls.OfType<GalleryPageHeader>().Single().FindName("PreviewThemeToggle");
        toggle.IsChecked = true;
        await WaitForAsync(() => first.ActualTheme != page.ActualTheme);
        var command = (TextBlock)card.FindName("CommandText");
        var setup = (Grid)card.FindName("SetupBlock");
        Assert(
            command.IsTextSelectionEnabled
            && command.Text == "dotnet add package JPSoftworks.DesktopToolkit.Controls.Charts --prerelease"
            && command.ActualTheme == page.ActualTheme
            && setup.Children.OfType<Button>().Single().IsEnabled
            && setup.TransformToVisual(card).TransformPoint(default).Y + setup.ActualHeight
            < first.TransformToVisual(card).TransformPoint(default).Y,
            "The copyable install command stays in its own gallery-themed block above the starter chart");
        Assert(
            cards.All(item => item.ActualTheme == page.ActualTheme) && previews.All(item => item.ActualTheme == page.ActualTheme),
            "The overview theme toggle changes the starter chart and leaves all guide buttons in the gallery theme");
        toggle.IsChecked = false;
        await WaitForAsync(() => first.ActualTheme == page.ActualTheme);
    }

    private static IReadOnlyList<object> LiveSamples(LiveAreaGraph graph) =>
        (IReadOnlyList<object>)typeof(LiveAreaGraph).GetField("_samples", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(
            graph)!;

    private static bool HasCpuSample(LiveAreaGraph graph, double value)
    {
        var samples = LiveSamples(graph);
        return samples.Count > 0
               && samples[^1] is { } last
               && last.GetType().GetProperty("TargetValues")!.GetValue(last) is double[] values
               && values.Length == 1
               && values[0] == value;
    }

    private static async Task VerifyInlineExampleAsync(Control[] controls)
    {
        VerifyEmbeddedExample(controls, "Inline");
        var chart = controls.Single(item => item.Name == "InlineChart");
        var input = controls.OfType<Slider>().Single(slider => slider.Name == "Input");
        var read = typeof(ChartSelection).GetMethod("Data", BindingFlags.Static | BindingFlags.NonPublic)!;

        bool Updated(double value) => read.Invoke(null, [chart]) switch
        {
            SpiderChartData spider => spider.Axes.Count == 5 && spider.Series[0].Values[0] == value,
            HeatmapChartData heat => heat[0, 1]?.Value == value && heat[1, 3]?.Appearance?.FillColor is not null,
            SankeyChartData sankey => sankey.Links[0].Value == value && sankey.Nodes.Count == 3,
            FunnelChartData funnel => funnel.Stages[^1].Value == value,
            HierarchyChartData tree => tree.Root.Children.SelectMany(child => child.Children).Any(child => child.Value == value),
            DoughnutGraphData ring => ring.Values[0] == value && ring.Series[^1].Offset == 4,
            VerticalUsageBarData usage => usage.Values[0] == value && usage.Series.Count == 3,
            IReadOnlyList<RadialGaugeBand> bands => bands.Count == 3 && ((RadialGauge)chart).Value == value,
            IReadOnlyList<LiveGraphSeries> live => live.Count == 1
                                                   && live[0].Key == "cpu"
                                                   && chart is LiveAreaGraph { ValueRange: { Minimum: 0, Maximum: 100 } } graph
                                                   && HasCpuSample(graph, value),
            _ => false,
        };

        await WaitForAsync(() => Updated(68));
        Assert(Updated(68), $"The inline {chart.GetType().Name} example loads its data and styles");
        input.Value = 53;
        await WaitForAsync(() => Updated(53));
        input.Value = 68;
        await WaitForAsync(() => Updated(68));
        Assert(Updated(68), $"The inline {chart.GetType().Name} example responds to slider changes");
    }

    private static void VerifyEmbeddedExample(Control[] controls, string name)
    {
        var card = controls.OfType<ExampleCard>().Single(item => item.Name == name + "Example");
        if (name is "Inline" or "Feedback" or "Styles" or "Markers" or "Fills" or "Labels")
        {
            Assert(
                card.SampleControls is not null
                && card.Example is DependencyObject example
                && !Descendants(example).Any(item => item is Slider or ToggleSwitch or ComboBox),
                $"The {name} example hosts its inputs in the sample sidebar");
        }

        var preview = card.Example!.GetType();
        var resources = preview.Assembly.GetManifestResourceNames();
        Assert(
            card.Header.Length > 0
            && card.Description.Length > 0
            && resources.Contains($"ExampleSource.{preview.Name}.xaml")
            && resources.Contains($"ExampleSource.{preview.Name}.xaml.cs"), $"The localized {name} example includes both source files");
    }

    private static void VerifyPaletteExample(string tag, Control[] controls)
    {
        var (name, palette) = tag switch
        {
            "sunburst" => ("Listening", ChartPalette.Sunset),
            "icicle" => ("Schedule", ChartPalette.Papaya),
            "treemap" => ("Budget", ChartPalette.Sunset),
            "sankey" => ("Energy", ChartPalette.Papaya),
            "spider-chart" => ("Builds", ChartPalette.Sunset),
            "gauge" => ("Savings", ChartPalette.Papaya),
            _ => throw new ArgumentOutOfRangeException(nameof(tag)),
        };
        VerifyEmbeddedExample(controls, name);
        var chart = controls.Single(item => item.Name == name + "Chart");
        var plot = Descendants(chart).OfType<Canvas>().Single(canvas => canvas.Name == "PART_Plot");
        Assert(
            ChartPalette.GetColors(chart) == palette
            && ChartPalette.GetFillMode(chart) != ChartFillMode.OutlineOnly
            && (new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast
                || plot.Children.OfType<Shape>().Any(shape => chart is RadialGauge
                    ? shape.Stroke is LinearGradientBrush
                    : shape.Fill is LinearGradientBrush)), $"{name} renders the assigned gradient palette");

        if (chart is RadialGauge gauge)
        {
            var slider = controls.OfType<Slider>().Single(item => item.Name == "Saved");
            var card = controls.OfType<ExampleCard>().Single(item => item.Name == "SavingsExample");
            var sidebar = (Border)card.FindName("SampleSidebar");
            Assert(
                ReferenceEquals(card.SampleControls, slider)
                && Descendants(sidebar).Contains(slider)
                && slider.Value == 750
                && gauge.Value == 750
                && slider.StepFrequency == 25, "The monthly savings slider starts in the sample sidebar at 750 dollars");
            var status = Descendants(gauge).OfType<TextBlock>().Single(item => item.Name == "PART_StatusLabel");
            slider.Value = 1100;
            Assert(
                gauge.Value == 1100
                && gauge.BandPlacement == RadialGaugeBandPlacement.Track
                && gauge.IndicatorMode == RadialGaugeIndicatorMode.Needle
                && status.Text == "Goal reached", "The savings slider crosses the goal on the track");
            slider.Value = 750;
        }
        else if (chart is SunburstChart or TreemapChart)
        {
            Assert(
                ChartSelection.TrySelectNode(chart, chart is SunburstChart ? "ember" : "rail")
                && ChartSelection.GetSelectionEffect(chart) == ChartSelectionEffect.Outline,
                $"{name} allows outlining an individual leaf without fading siblings");
        }
        else
        {
            ChartSelection.SetSelectedIndex(chart, 1);
            Assert(ChartSelection.GetSelectedIndex(chart) == 1, $"{name} supports persistent selection");
        }
    }

    private static void VerifySampleCustomization(ChartSampleOptions options)
    {
        var chart = options.Target ?? throw new InvalidOperationException("The sample options need a chart target.");
        var inspector = (ToggleSwitch)options.FindName("InspectorSwitch");
        var delay = (Slider)options.FindName("HoverDelaySlider");
        var motion = (Slider)options.FindName("SlideDurationSlider");
        var originalDelay = delay.Value;
        var originalMotion = motion.Value;
        var originalInspection = inspector.IsOn;
        Assert(
            TimeSpan.FromMilliseconds(originalDelay) == ChartInspection.GetHoverDelay(chart)
            && TimeSpan.FromMilliseconds(originalMotion) == ChartInspection.GetTransitionDuration(chart)
            && originalInspection == ChartInspection.GetIsEnabled(chart),
            "Gallery options start at the chart's effective inspection settings");
        delay.Value = 350;
        motion.Value = 0;
        inspector.IsOn = false;
        Assert(
            !ChartInspection.GetIsEnabled(chart)
            && ChartInspection.GetHoverDelay(chart) == TimeSpan.FromMilliseconds(350)
            && ChartInspection.GetTransitionDuration(chart) == TimeSpan.Zero,
            "The shared gallery inspector settings write through to the chart");
        inspector.IsOn = originalInspection;
        delay.Value = originalDelay;
        motion.Value = originalMotion;

        var axes = (ComboBox)options.FindName("AxesBox");
        if (axes.Visibility == Visibility.Visible)
        {
            var plot = Descendants(chart).OfType<Canvas>().Single(item => item.Name == "PART_Plot");
            var originalIndex = axes.SelectedIndex;
            Assert(plot.Children.OfType<TextBlock>().Any(), "The standard preview displays axis labels");
            if (chart is BarChart or LineChart or ScatterChart)
            {
                axes.SelectedIndex = 1;
                Assert(
                    plot.Children.OfType<TextBlock>().Any()
                    && !plot.Children.OfType<Line>().Any(line => line.Visibility == Visibility.Visible && line.Clip is null),
                    "The labels-only preset removes Cartesian grid and axis lines");
            }

            axes.SelectedIndex = 2;

            static IEnumerable<string?> Labels(ChartAxis? definition, ChartAxisOptions? options)
            {
                if (definition is { References: null })
                {
                    return definition.ReferenceItems.Where(mark => mark.IsVisible).Select(mark => mark.Label);
                }

                var lines = definition?.References?.Lines ?? options?.ReferenceLines ?? [];
                var bands = definition?.References?.Bands ?? options?.ReferenceBands ?? [];
                return lines.Select(line => line.Label).Concat(bands.Select(band => band.Label));
            }

            IEnumerable<string?> referenceLabels = chart switch
            {
                BarChart bar => Labels(bar.ValueAxisDefinition, bar.ValueAxis),
                LineChart line => Labels(line.XAxisDefinition, line.XAxis).Concat(Labels(line.YAxisDefinition, line.YAxis)),
                ScatterChart scatter => Labels(scatter.XAxisDefinition, scatter.XAxis)
                    .Concat(Labels(scatter.YAxisDefinition, scatter.YAxis)),
                _ => [],
            };
            Assert(
                ChartAxisAppearance.GetPresentation(chart) == ChartAxisPresentation.Hidden
                && plot.Children.OfType<TextBlock>().All(label => referenceLabels.Contains(label.Text)),
                "The common axes picker hides tick labels while allowing reference captions");
            axes.SelectedIndex = originalIndex;
            Assert(plot.Children.OfType<TextBlock>().Any(), "Restoring the axis preset redraws the labels");
        }
    }

    private static void VerifyMalformedChartFormats()
    {
        var previous = ToolkitLocalization.StringResourceLoader;
        var loader = new ChartStringLoader();
        var gauge = new RadialGauge { Maximum = 100, BandsSource = [new(0, 100, default, "Normal")] };
        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(gauge)!;
        try
        {
            ToolkitLocalization.StringResourceLoader = loader;
            foreach (var pattern in new[] { "{99}", "{" })
            {
                loader.Strings["ListPairFormat"] = pattern;
                ToolkitLocalization.InvalidateStringResources();
                gauge.Value = 1;
                var exceptions = CountFormattingExceptions(() =>
                {
                    for (var value = 2; value <= 100; value++)
                    {
                        gauge.Value = value;
                    }
                });

                Assert(
                    exceptions == 0 && peer.GetItemStatus() == "100, Normal",
                    $"Repeated gauge updates skip the invalid format {pattern} and display the fallback status");
            }

            loader.Strings["ListPairFormat"] = "{{literal}}";
            ToolkitLocalization.InvalidateStringResources();
            Assert(
                peer.GetItemStatus() == "{literal}",
                "A stationary gauge refreshes its accessible status using the replacement literal format");
        }
        finally
        {
            ToolkitLocalization.StringResourceLoader = previous;
        }
    }

    private static void VerifyMalformedDateTickFormats(LineChart chart, DateTimeOffset start)
    {
        var previousLoader = ToolkitLocalization.StringResourceLoader;
        var previousCulture = CultureInfo.CurrentCulture;
        var previousFormat = chart.XValueFormat;
        var previousGrid = chart.GridLineVisibility;
        var loader = new ChartStringLoader();
        try
        {
            loader.Strings["MinuteTickFormat"] = "HH:mm '";
            ToolkitLocalization.StringResourceLoader = loader;
            chart.XValueFormat = "Q";
            var exceptions = CountFormattingExceptions(() =>
            {
                for (var redraw = 0; redraw < 4; redraw++)
                {
                    chart.GridLineVisibility = chart.GridLineVisibility == ChartGridLineVisibility.Collapsed
                        ? ChartGridLineVisibility.Visible
                        : ChartGridLineVisibility.Collapsed;
                }
            });
            Assert(
                HasTickLabels("HH:mm") && exceptions == 0,
                $"Redrawing with invalid override and resource date patterns uses the fallback ticks ({exceptions} format exceptions)");

            const string translation = "HH:mm:ss 'UTC'";
            loader.Strings["MinuteTickFormat"] = translation;
            ToolkitLocalization.InvalidateStringResources();
            Assert(HasTickLabels(translation), "A stationary chart refreshes its visible tick labels on invalidation");

            const string custom = "yyyy-MM-dd HH:mm";
            chart.XValueFormat = custom;
            Assert(HasTickLabels(custom), "A valid date override takes precedence over the translated tick format");

            var culture = (CultureInfo)previousCulture.Clone();
            culture.DateTimeFormat.TimeSeparator = "~";
            CultureInfo.CurrentCulture = culture;
            chart.GridLineVisibility = chart.GridLineVisibility == ChartGridLineVisibility.Collapsed
                ? ChartGridLineVisibility.Visible
                : ChartGridLineVisibility.Collapsed;
            Assert(HasTickLabels(custom), "A cached date pattern uses the current culture for each tick");
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
            ToolkitLocalization.StringResourceLoader = previousLoader;
            chart.XValueFormat = previousFormat;
            chart.GridLineVisibility = previousGrid;
        }

        bool HasTickLabels(string pattern)
        {
            var labels = GetLinePlot(chart).Children.OfType<TextBlock>().Select(label => label.Text).ToArray();
            return labels.Contains(start.ToString(pattern, CultureInfo.CurrentCulture))
                   && labels.Contains(start.AddHours(1).ToString(pattern, CultureInfo.CurrentCulture));
        }
    }

    private static void VerifyCalendarRangeTickFormats(LineChart chart)
    {
        var previousCulture = CultureInfo.CurrentCulture;
        var previousData = chart.Data;
        var previousFormat = chart.XValueFormat;
        var previousGrid = chart.GridLineVisibility;
        try
        {
            var culture = new CultureInfo("ar-SA", useUserOverride: false);
            culture.DateTimeFormat.Calendar = new UmAlQuraCalendar();
            CultureInfo.CurrentCulture = culture;
            const string format = "yyyy-MM-dd HH:mm";
            chart.XValueFormat = format;
            foreach (var year in new[] { 1890, 2100, 2026 })
            {
                var start = new DateTimeOffset(year, 1, 1, 12, 0, 0, TimeSpan.Zero);
                var end = start.AddHours(1);
                var exceptions = CountFormattingExceptions(() =>
                {
                    chart.Data = new LineChartData([new("Series", [new(start, 1), new(end, 2)])]);
                    chart.GridLineVisibility = chart.GridLineVisibility == ChartGridLineVisibility.Collapsed
                        ? ChartGridLineVisibility.Visible
                        : ChartGridLineVisibility.Collapsed;
                });
                var expectedCulture = year == 2026 ? culture : CultureInfo.InvariantCulture;
                var labels = GetLinePlot(chart).Children.OfType<TextBlock>().Select(label => label.Text).ToArray();
                Assert(
                    exceptions == 0
                    && labels.Contains(start.ToString(format, expectedCulture))
                    && labels.Contains(end.ToString(format, expectedCulture)),
                    $"Year {year} uses the applicable calendar across redraws ({exceptions} formatting exceptions)");
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
            chart.Data = previousData;
            chart.XValueFormat = previousFormat;
            chart.GridLineVisibility = previousGrid;
        }
    }

    private static int CountFormattingExceptions(Action action)
    {
        var thread = Environment.CurrentManagedThreadId;
        var exceptions = 0;
        AppDomain.CurrentDomain.FirstChanceException += OnException;
        try
        {
            action();
        }
        finally
        {
            AppDomain.CurrentDomain.FirstChanceException -= OnException;
        }

        return exceptions;

        void OnException(object? sender, FirstChanceExceptionEventArgs args)
        {
            if (Environment.CurrentManagedThreadId == thread && args.Exception is FormatException or ArgumentOutOfRangeException)
            {
                exceptions++;
            }
        }
    }

    private static void VerifyLocalizedResources()
    {
        var resources = new Microsoft.Windows.ApplicationModel.Resources.ResourceManager();
        var czech = resources.CreateResourceContext();
        czech.QualifierValues["Language"] = "cs-CZ";
        var controls = resources.MainResourceMap.GetSubtree(ChartCatalog);
        var samples = resources.MainResourceMap.GetSubtree("JPSoftworks.DesktopToolkit.Controls.Charts.Samples/Resources");
        Assert(
            controls.GetValue("NoData", czech).ValueAsString != ChartText.English("NoData")
            && controls.GetValue("SelectionCleared", czech).ValueAsString != ChartText.English("SelectionCleared")
            && controls.GetValue("FunnelChartName", czech).ValueAsString == samples.GetValue("FunnelChartPage/Title", czech).ValueAsString
            && controls.GetValue("MinuteTickFormat", czech).ValueAsString == ChartText.English("MinuteTickFormat"),
            "The Charts package localizes control and selection text, matches the sample name and preserves the tick format");
    }

    private static void VerifyFlowChartAutomationNames()
    {
        var previous = ToolkitLocalization.StringResourceLoader;
        var loader = new ChartStringLoader();
        try
        {
            ToolkitLocalization.StringResourceLoader = loader;
            var funnel = new FunnelChart();
            var funnelPeer = FrameworkElementAutomationPeer.CreatePeerForElement(funnel)!;
            var sankeyPeer = FrameworkElementAutomationPeer.CreatePeerForElement(new SankeyChart())!;
            Assert(
                funnelPeer.GetName() == ChartText.Get("FunnelChartName") && sankeyPeer.GetName() == ChartText.Get("SankeyChartName"),
                "Flow-chart automation peers expose their default names");

            loader.Strings["FunnelChartName"] = "Trichterdiagramm";
            loader.Strings["SankeyChartName"] = "Sankey-Diagramm";
            ToolkitLocalization.InvalidateStringResources();
            Assert(
                funnelPeer.GetName() == "Trichterdiagramm" && sankeyPeer.GetName() == "Sankey-Diagramm",
                "Existing funnel and Sankey automation peers resolve the new translations");

            AutomationProperties.SetName(funnel, "Checkout stages");
            loader.Strings.Clear();
            ToolkitLocalization.InvalidateStringResources();
            Assert(
                funnelPeer.GetName() == "Checkout stages" && sankeyPeer.GetName() == ChartText.Get("SankeyChartName"),
                "An explicit flow-chart name is preserved when the built-in names are restored");
        }
        finally
        {
            ToolkitLocalization.StringResourceLoader = previous;
        }
    }

    private sealed class ChartStringLoader : IStringResourceLoader
    {
        public Dictionary<string, string> Strings { get; } = [];

        public string? GetString(string catalogName, string key) => this.Strings.GetValueOrDefault(key);
    }

    private static async Task VerifyContractsAsync()
    {
        VerifyChartBase();
        VerifyLineChartDataContracts();
        VerifyViewportContracts();
        VerifyPenContracts();
        VerifyBrushContracts();
        VerifyMarkerContracts();
        VerifyChartValueParsing();
        VerifyMarkupExtensions();
        VerifyScatterChartDataContracts();
        await VerifyBindableMetersAsync();
        VerifyMatrixAndSpiderData();
        VerifyChartPalettes();
        VerifyNetworkCounters();
        VerifyHierarchyChartData();
        VerifyTreemapLayouts();
        VerifyRadialGaugeBandContracts();
        VerifyLiveSmoothing();
        VerifyLiveSmoothing(disableMotion: true);
        VerifyLiveHistoryBoundaries();
        var blue = Color.FromArgb(255, 0, 120, 212);
        var values = new double?[] { 12, -6, null };
        var series = new BarChartSeries("Net change", values);
        var labels = new[] { "A", "B", "C" };
        var data = new BarChartData(labels, [series]);
        values[0] = 99;
        labels[0] = "Other";
        Assert(
            data.Categories[0] == "A" && data.Series[0].Values[0] == 12 && data.Series[0].Values[2] is null,
            "BarChartData snapshots the source arrays and preserves missing values");
        Throws<ArgumentException>(
            () => new BarChartSeries("Invalid", [double.PositiveInfinity]), "BarChartSeries rejects non-finite values");
        Throws<ArgumentException>(() => new BarChartData(["A"], [series]), "BarChartData requires one value per category per series");

        var graph = new LiveAreaGraph();
        Throws<InvalidOperationException>(() => graph.AppendSample(1), "A graph requires series");
        graph.AddSeries("CPU", blue, blue);
        Throws<ArgumentException>(() => graph.AddSeries("CPU", blue, blue), "Graph series names are unique");
        Throws<ArgumentException>(() => graph.AppendSample(double.NaN), "Non-finite graph values are rejected");
        Throws<ArgumentException>(() => graph.AppendSample(1, 2), "Graph value counts must match series");
        var now = DateTimeOffset.UtcNow;
        graph.AppendSample(now, 42);
        Throws<ArgumentOutOfRangeException>(() => graph.AppendSample(now.AddSeconds(-1), 50), "Out-of-order timestamps are rejected");
        graph.IsPaused = true;
        Throws<InvalidOperationException>(() => graph.AppendSample(42), "Appending while paused is rejected");
        graph.IsPaused = false;
        await Task.Run(() => graph.AppendSample(55));
        graph.Clear();
        Assert(graph.Series.Count == 1, "Clearing graph history preserves series");

        var bar = new VerticalUsageBar { Minimum = 0, Maximum = 100, Value = 37 };
        bar.AddSeries("Used", new SolidColorBrush(blue));
        bar.AddSeries("Free", new SolidColorBrush(blue));
        bar.SetValues(42, 58);
        Assert(bar.Value == 37, "Stacked contributions preserve the accessible headline value");
        Throws<ArgumentOutOfRangeException>(() => bar.SetValues(-1, 2), "Negative meter contributions are rejected");
        Throws<ArgumentException>(() => bar.SetValues(1), "Meter value counts must match series");
        Throws<InvalidOperationException>(() => bar.AddSeries("Late", new SolidColorBrush(blue)), "Meter series freeze after values");
        await Task.Run(() => bar.SetValues(80, 20));
        await Task.Delay(100);
        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(bar);
        var range = peer?.GetPattern(PatternInterface.RangeValue) as IRangeValueProvider;
        Assert(range is { IsReadOnly: true, Value: 37 }, "Meter exposes read-only range automation");

        var doughnut = new DoughnutGraph();
        doughnut.AddSeries("Used", blue);
        doughnut.AddSeries("Free", blue);
        Throws<ArgumentOutOfRangeException>(() => doughnut.SetValues(1, double.PositiveInfinity), "Infinite slice values are rejected");
        Throws<ArgumentOutOfRangeException>(() => doughnut.SetValues(-1, 1), "Negative slices are rejected");
        Throws<ArgumentException>(() => doughnut.SetValues(1), "Slice counts must match series");
        doughnut.SetValues(double.MaxValue, double.MaxValue);
        doughnut.SetValues(0, 0);
        await Task.Run(() => doughnut.SetValues(40, 60));
        await Task.Delay(100);
        doughnut.Clear();
        Assert(doughnut.Series.Count == 2, "Large, zero, producer-thread and clear updates preserve slices");
    }

    private static void VerifyLineChartDataContracts()
    {
        var points = new LineChartPoint[] { new(-5, 5), new(10, null), new(10, -2) };
        var series = new LineChartSeries("Numeric", points);
        var seriesSource = new[] { series };
        var data = new LineChartData(seriesSource);
        points[0] = new(99, 99);
        seriesSource[0] = new LineChartSeries("Replacement", []);
        Assert(
            !data.IsTimeBased
            && data.Series[0].Name == "Numeric"
            && series.Points[0].X == -5
            && series.Points[1].Y is null
            && series.Points[2].Y == -2, "LineChartData snapshots ordered numeric points, including equal X values and gaps");
        Throws<ArgumentOutOfRangeException>(() => new LineChartPoint(double.NaN, 0), "LineChartPoint rejects non-finite X");
        Throws<ArgumentOutOfRangeException>(() => new LineChartPoint(0, double.PositiveInfinity), "LineChartPoint rejects non-finite Y");
        Throws<ArgumentException>(
            () => new LineChartSeries("Unordered", [new(2, 2), new(1, 1)]), "LineChartSeries rejects descending coordinates");
        var start = new DateTimeOffset(2026, 1, 12, 9, 0, 0, TimeSpan.Zero);
        var timed = new LineChartSeries("Timed", [new(start.ToOffset(TimeSpan.FromHours(2)), 1), new(start.AddMinutes(2), 2)]);
        Assert(new LineChartData([timed]).IsTimeBased, "LineChartSeries orders timestamps by instant across offsets");
        Throws<ArgumentException>(
            () => new LineChartSeries("Mixed", [new(0, 0), new(start, 0)]), "LineChartSeries rejects mixed axis types");
        Throws<ArgumentException>(() => new LineChartData([series, timed]), "LineChartData rejects mixed axis types across series");
    }

    private static void VerifyMarkerContracts()
    {
        Throws<ArgumentOutOfRangeException>(() => new ChartMarker { Shape = (ChartMarkerShape)42 }, "Unknown marker shapes are rejected");
        Throws<ArgumentOutOfRangeException>(() => new ChartMarker { Size = 0 }, "Zero marker size is rejected");
        Throws<ArgumentOutOfRangeException>(() => new ChartMarker { Size = double.NaN }, "Nonfinite marker sizes are rejected");
        Throws<ArgumentOutOfRangeException>(() => new ChartMarker { Size = 49 }, "Oversized markers are rejected");
        var marker = new ChartMarker { Size = 12, Shape = ChartMarkerShape.Diamond, Fill = ChartBrush.FromPalette(1) };
        var line = new LineChartData([new("Load", [new(0, 4)]) { Marker = marker }]);
        var scatter = new ScatterChartData([new ScatterChartSeries("Load", [new(0, 4)]) { Marker = marker }]);
        Assert(
            line.AppendPoints(0, new LineChartPoint(1, 2)).Series.Single().Marker == marker
            && scatter.AppendPoints(0, new ScatterChartPoint(1, 2)).Series.Single().Marker == marker,
            "Line and scatter snapshots retain marker overrides when appending");
        Assert(
            marker.IsVisible && !ChartMarker.None.IsVisible && (marker with { Size = 20 }).Size == 20 && marker.Size == 12,
            "Markers can be hidden or resized without changing shared definitions");
    }

    private static void VerifyBrushContracts()
    {
        var blue = Microsoft.UI.Colors.SteelBlue;
        var orange = Microsoft.UI.Colors.Orange;
        var stops = new ChartGradientStop[] { new(0, blue), new(0.5, blue), new(0.5, orange), new(1, orange) };
        var paint = ChartBrush.LinearGradient(stops) with { EndPoint = new(1, 0) };
        stops[0] = new(0, orange);
        var faded = paint with { Opacity = 0.5 };
        var gradient = (LinearGradientBrush)faded.CreateBrush();
        Assert(
            gradient.Opacity == 0.5
            && paint.Opacity == 1
            && gradient.EndPoint == new Point(1, 0)
            && gradient.GradientStops[0].Color == blue
            && gradient.GradientStops[1].Offset == gradient.GradientStops[2].Offset,
            "Chart brushes snapshot their stops and preserve hard edges");
        var diagonal = ChartBrush.FromPalette(0, ChartPalette.Sunset) with { StartPoint = new(1, 0), EndPoint = new(0, 1) };
        Assert(
            diagonal.CreateBrush() is LinearGradientBrush angled
            && angled.StartPoint == new Point(1, 0)
            && angled.EndPoint == new Point(0, 1), "Palette references retain arbitrary gradient coordinates");
        Throws<ArgumentOutOfRangeException>(() => _ = paint with { StartPoint = new(double.NaN, 0) }, "Reject nonfinite gradient points");
        gradient.GradientStops.Clear();
        Assert(paint.CreateBrush() is LinearGradientBrush fresh && fresh.GradientStops.Count == 4, "Each WinUI brush owns its stops");
        var colors = new ChartColorSet([blue], [orange]);
        Assert(
            ChartBrush.FromPalette(2).CreateBrush(colors, ElementTheme.Dark) is SolidColorBrush dark
            && dark.Color == orange
            && ChartBrush.FromPalette(1, colors).CreateBrush(ChartPalette.Sunset, ElementTheme.Light) is SolidColorBrush light
            && light.Color == blue, "Palette references cycle and use the explicit palette or the target theme");
        Throws<ArgumentException>(() => ChartBrush.LinearGradient([new(0, blue)]), "A gradient needs two stops");
        Throws<ArgumentException>(() => ChartBrush.LinearGradient([new(1, blue), new(0, orange)]), "Gradient stops must be ordered");
        Throws<ArgumentOutOfRangeException>(() => new ChartGradientStop(double.NaN, blue), "NaN stop offsets are rejected");
        Throws<ArgumentOutOfRangeException>(() => new ChartGradientStop(1.1, blue), "Out of range stop offsets are rejected");
        Throws<ArgumentOutOfRangeException>(() => ChartBrush.FromPalette(-1), "Palette references require a nonnegative slot");
        Throws<ArgumentOutOfRangeException>(() => _ = paint with { Opacity = double.NaN }, "NaN brush opacity is rejected");
        Throws<ArgumentOutOfRangeException>(() => _ = paint with { Opacity = -1 }, "Negative brush opacity is rejected");
        var line = new LineChartData([new("Load", [new(0, 4)]) { Fill = faded, Pen = new ChartPen { Brush = paint } }]);
        var trace = line.AppendPoints(0, new LineChartPoint(1, 8)).Series.Single();
        var bars = new BarChartData(["Monday"], [new("Load", [4]) { Fill = paint }]);
        Assert(
            trace.Fill == faded && trace.Pen?.Brush == paint && bars.WithValue(0, 0, 8).Series.Single().Fill == paint,
            "Immutable data updates retain chart brushes");
    }

    private static void VerifyGradientStops(Func<MarkupExtension, object> provide)
    {
        var first = new GradientStop { Offset = 0, Color = Microsoft.UI.Colors.Teal };
        var last = new GradientStop { Offset = 1, Color = Microsoft.UI.Colors.OrangeRed };
        var source = new BrushExtension { GradientStops = { first } };
        Throws<ArgumentException>(() => provide(source), "A gradient needs at least two stops");
        source.GradientStops.Add(last);
        var brush = (ChartBrush)provide(source);
        first.Offset = 0.75;
        last.Offset = 0.25;
        Throws<ArgumentException>(() => provide(source), "Gradient stops must be in order");
        first.Offset = -0.5;
        Throws<ArgumentOutOfRangeException>(() => provide(source), "Markup rejects offsets outside zero to one");
        first.Offset = 0;
        first.Color = Microsoft.UI.Colors.Blue;
        var stops = source.GradientStops;
        Throws<ArgumentException>(
            () => provide(new BrushExtension { GradientStops = stops, Color = first.Color }), "Stops exclude a solid color");
        Throws<ArgumentException>(
            () => provide(new BrushExtension { GradientStops = stops, StartColor = first.Color, EndColor = last.Color }),
            "Stops exclude a gradient color pair");
        Throws<ArgumentException>(
            () => provide(new BrushExtension { GradientStops = stops, PaletteIndex = 0 }), "Stops exclude a palette index");
        Throws<ArgumentException>(
            () => provide(new BrushExtension { GradientStops = stops, Palette = ChartPalette.Sunset }), "Stops exclude a palette");
        stops.Clear();
        Assert(
            brush.GradientStops is [{ Offset: 0 } start, { Offset: 1 } end]
            && start.Color == Microsoft.UI.Colors.Teal
            && end.Color == Microsoft.UI.Colors.OrangeRed, "A chart brush keeps a snapshot of the WinUI gradient stops");
    }

    private static void VerifyMarkupExtensions()
    {
        // Exercise invalid inputs without aborting XAML loading for the whole test page.
        var provide = typeof(MarkupExtension).GetMethod("ProvideValue", BindingFlags.Instance | BindingFlags.NonPublic, Type.EmptyTypes)!
            .CreateDelegate<Func<MarkupExtension, object>>();
        Assert(
            (ChartPen)provide(new PenExtension()) == new ChartPen()
            && (ChartMarker)provide(new MarkerExtension()) == new ChartMarker()
            && (ChartAppearance)provide(new AppearanceExtension()) == new ChartAppearance(),
            "Empty chart extensions preserve inherited settings");
        Assert(provide(new MarkerExtension { IsVisible = false }) is ChartMarker { IsVisible: false }, "Marker markup can hide a symbol");
        var style = ChartDashStyle.Parse("5 2 1");
        Assert(
            provide(new PenExtension { DashStyle = style }) is ChartPen pen
            && ReferenceEquals(pen.DashStyle, style)
            && style.Dashes is [5, 2, 1, 5, 2, 1], "A pen preserves the parsed pattern and repeats odd lists twice");
        Assert(
            provide(new AxisExtension()) is ChartAxis { Minimum: double.NaN, Maximum: double.NaN, LabelOpacity: 1 }
            && provide(new AxisExtension { Minimum = 0, LabelOpacity = 0 }) is ChartAxis
            {
                Minimum: 0, Maximum: double.NaN, LabelOpacity: 0
            }
            && provide(new AxisExtension { Maximum = 0 }) is ChartAxis { Minimum: double.NaN, Maximum: 0 },
            "Axis markup accepts automatic bounds on either side and both opacity endpoints");
        Throws<ArgumentException>(() => provide(new AxisExtension { Minimum = 100, Maximum = 0 }), "Axis markup rejects reversed bounds");
        Throws<ArgumentException>(() => provide(new AxisExtension { Minimum = 1, Maximum = 1 }), "Axis markup rejects equal bounds");
        Throws<ArgumentOutOfRangeException>(
            () => provide(new AxisExtension { Minimum = double.PositiveInfinity }), "Axis markup rejects infinite minima");
        Throws<ArgumentOutOfRangeException>(
            () => provide(new AxisExtension { Maximum = double.MinValue }), "An automatic minimum needs space below the maximum");
        foreach (var opacity in new[] { -0.01, 1.01, double.NaN, double.PositiveInfinity })
        {
            Throws<ArgumentOutOfRangeException>(
                () => provide(new AxisExtension { LabelOpacity = opacity }), $"Axis markup rejects label opacity {opacity}");
        }

        VerifyGradientStops(provide);
        Throws<ArgumentException>(() => provide(new BrushExtension()), "A brush needs a paint source");
        Throws<ArgumentException>(
            () => provide(new BrushExtension { StartColor = Microsoft.UI.Colors.Red }), "A gradient needs both colors");
        Throws<ArgumentException>(
            () => provide(new BrushExtension { Color = Microsoft.UI.Colors.Red, PaletteIndex = 0 }), "Brush sources are exclusive");
        Throws<ArgumentOutOfRangeException>(
            () => provide(new BrushExtension { PaletteIndex = -1 }), "Brush markup validates the palette index");
        Throws<ArgumentOutOfRangeException>(() => provide(new PenExtension { Thickness = 0 }), "Pen markup validates thickness");
        Throws<ArgumentOutOfRangeException>(() => provide(new MarkerExtension { Size = 49 }), "Marker markup validates the size");
        Throws<ArgumentOutOfRangeException>(
            () => provide(new AppearanceExtension { FillOpacity = 2 }), "Appearance markup validates opacity");

        Assert(
            provide(new ReferenceLineExtension { Value = 0 }) is ChartAxisReferences
            {
                Lines: [{ Value: 0, Label: null, Pen: null }], Bands.Count: 0
            }
            && provide(new ReferenceBandExtension { Start = -1, End = 0 }) is ChartAxisReferences
            {
                Lines.Count: 0, Bands: [{ Label: null, Fill: null }]
            }, "Numeric references accept zero and preserve the chart's default styling");
        Assert(
            provide(new MilestoneExtension { X = 0, Label = "Start" }) is ChartMilestones
            {
                Items: [{ X: 0, Y: null, Marker: null, Fill: null }]
            }, "Omitting Y places a milestone at the top of the plot");
        Throws<ArgumentOutOfRangeException>(() => provide(new ReferenceLineExtension()), "A reference line needs a coordinate");
        Throws<ArgumentOutOfRangeException>(
            () => provide(new ReferenceBandExtension { Start = 4, End = 4 }), "A reference band needs a positive width");
        Throws<ArgumentOutOfRangeException>(
            () => provide(new ReferenceBandExtension { End = 4 }), "A reference band needs both coordinates");
        Throws<ArgumentException>(() => provide(new MilestoneExtension { X = 1, Label = " " }), "A milestone needs a nonblank label");
        Throws<ArgumentOutOfRangeException>(() => provide(new MilestoneExtension { Label = "Start" }), "A milestone needs an X coordinate");
        Throws<ArgumentOutOfRangeException>(
            () => provide(new MilestoneExtension { X = 1, Y = double.PositiveInfinity, Label = "Start" }), "Milestone Y must be finite");
        VerifyMarkerAndLabelValues(provide);
        VerifyTimeMarks(provide);
        VerifyPaletteMarkup(provide);
    }

    private static void VerifyMarkerAndLabelValues(Func<MarkupExtension, object> provide)
    {
        foreach (var shape in Enum.GetValues<ChartMarkerShape>())
        {
            var marker = ChartMarker.Parse(shape.ToString());
            Assert(marker.IsVisible && marker.Shape == shape && marker.Size is null, $"The {shape} shorthand sets only the marker shape");
        }

        Assert(ChartMarker.Parse("None") == ChartMarker.None && ChartMarker.Parse("none") == ChartMarker.None, "None hides a symbol");
        Assert(
            ChartMarker.Parse("diamond").Shape == ChartMarkerShape.Diamond
            && ChartLabel.Parse("labelAndValue").Mode == ChartLabelMode.LabelAndValue, "Marker and label names ignore case");
        foreach (var mode in Enum.GetValues<ChartLabelMode>())
        {
            var label = ChartLabel.Parse(mode.ToString());
            label.IsVisible = false;
            Assert(
                label.Mode == mode && ChartLabel.Parse(mode.ToString()) is { IsVisible: true, Position: ChartLabelPosition.Auto },
                $"The {mode} shorthand creates independent labels");
        }

        Throws<ArgumentNullException>(() => ChartMarker.Parse(null!), "A null marker is rejected");
        Throws<ArgumentNullException>(() => ChartLabel.Parse(null!), "A null label is rejected");
        foreach (var text in new[] { "", "Unknown", "1", "Square,Triangle", "Value,Label" })
        {
            Throws<FormatException>(() => ChartMarker.Parse(text), $"Invalid marker '{text}' is rejected");
            Throws<FormatException>(() => ChartLabel.Parse(text), $"Invalid label mode '{text}' is rejected");
        }

        Assert(
            provide(new LabelExtension()) is ChartLabel { IsVisible: true, FontSize: double.NaN }
            && provide(new LabelExtension { FontSize = 4096, IsVisible = false }) is ChartLabel { IsVisible: false, FontSize: 4096 },
            "Label markup supports inherited size, the largest fixed size and independent visibility");
        foreach (var size in new[] { -1d, 0, 4096.1, double.PositiveInfinity, double.NegativeInfinity })
        {
            Throws<ArgumentOutOfRangeException>(
                () => provide(new LabelExtension { FontSize = size }), $"Label markup rejects font size {size}");
        }
    }

    private static void VerifyTimeMarks(Func<MarkupExtension, object> provide)
    {
        const string start = "2026-12-21T09:00Z";
        var instant = new DateTimeOffset(2026, 12, 21, 9, 0, 0, TimeSpan.Zero);
        Assert(
            provide(new TimestampExtension { Value = "2026-12-21T03:30:00.1234567-05:30" }) is DateTimeOffset timestamp
            && timestamp.EqualsExact(instant.AddTicks(1234567)), "Timestamp markup converts an offset to UTC with tick precision");
        Throws<FormatException>(() => provide(new TimestampExtension()), "A timestamp needs a value");
        Throws<FormatException>(() => provide(new TimestampExtension { Value = "2026-12-21T09:00" }), "A timestamp needs an offset");
        var line = (ChartAxisReferences)provide(new ReferenceLineExtension { Timestamp = "2026-12-21T03:30:00.1234567-05:30" });
        Assert(
            line.Lines is [{ Value: null, Timestamp: { } time }] && time.EqualsExact(instant.AddTicks(1234567)),
            "A time reference preserves fractional seconds and converts the offset to UTC");
        var band = (ChartAxisReferences)provide(
            new ReferenceBandExtension
            {
                StartTimestamp = start, EndTimestamp = "2026-12-21T10:15+01:00", CrossMinimum = -5, CrossMaximum = 0,
            });
        Assert(
            band.Bands is [var window]
            && window.Start.Timestamp == instant
            && window.End.Timestamp == instant.AddMinutes(15)
            && window.CrossRange == (-5d, 0d), "A time band can be limited to a range on the numeric Y axis");
        var mark = (ChartMilestones)provide(new MilestoneExtension { Timestamp = start, Label = "Deploy" });
        Assert(
            mark.Items is [{ X: null, Y: null, Label: "Deploy" } deploy] && deploy.Timestamp == instant,
            "A UTC milestone can sit at the top of a time plot");

        foreach (var text in new[]
                 {
                     "", "2026-12-21", "2026-12-21T09:00", "2026-02-29T09:00Z", "2026-12-21T09:00:00.Z",
                     "2026-12-21T09:00:00.12345678Z", "2026-12-21T09:00+0100", "2026-12-21T09:00+15:00",
                 })
        {
            Throws<FormatException>(
                () => provide(new ReferenceLineExtension { Timestamp = text }), $"Invalid timestamp '{text}' is rejected");
        }

        Throws<ArgumentException>(
            () => provide(new ReferenceLineExtension { Timestamp = start, Value = 0 }), "A reference line cannot also specify a number");
        Throws<ArgumentException>(
            () => provide(new MilestoneExtension { Timestamp = start, X = 0, Label = "Deploy" }),
            "A milestone accepts only one X coordinate");
        Throws<ArgumentException>(
            () => provide(new ReferenceBandExtension { StartTimestamp = start, End = 10 }), "Both band ends must use the same axis type");
        Throws<ArgumentException>(() => provide(new ReferenceBandExtension { EndTimestamp = start }), "A time band needs both timestamps");
        foreach (var end in new[] { "2026-12-21T10:00+01:00", "2026-12-21T10:00+02:00" })
        {
            Throws<ArgumentOutOfRangeException>(
                () => provide(new ReferenceBandExtension { StartTimestamp = start, EndTimestamp = end }),
                "Band times must increase in UTC");
        }

        Throws<ArgumentException>(
            () => provide(new ReferenceBandExtension { Start = 0, End = 1, CrossMinimum = 2 }), "A cross minimum needs a maximum");
        Throws<ArgumentException>(
            () => provide(new ReferenceBandExtension { Start = 0, End = 1, CrossMaximum = 2 }), "A cross maximum needs a minimum");
        foreach (var upper in new[] { -1d, 0, double.NaN, double.PositiveInfinity })
        {
            Throws<ArgumentOutOfRangeException>(
                () => provide(new ReferenceBandExtension { Start = 0, End = 1, CrossMinimum = 0, CrossMaximum = upper }),
                "Cross bounds must be finite and increasing");
        }
    }

    private static void VerifyPaletteMarkup(Func<MarkupExtension, object> provide)
    {
        var accent = Microsoft.UI.Colors.Teal;
        Verify(new PaletteExtension { Accent = accent }, ChartPalette.CreateFromAccent(accent, 6));
        Verify(new PaletteExtension { Accent = accent, Count = 3, Kind = ChartPaletteKind.Ramp }, ChartPalette.CreateRamp(accent, 3));
        Verify(
            new PaletteExtension { Accent = accent, Count = 2, Kind = ChartPaletteKind.Gradient },
            ChartPalette.CreateGradientFromAccent(accent, 2));
        Throws<ArgumentException>(() => provide(new PaletteExtension()), "A generated palette requires an accent color");
        Throws<ArgumentOutOfRangeException>(() => provide(new PaletteExtension { Accent = accent, Count = 0 }), "A palette needs entries");
        Throws<ArgumentOutOfRangeException>(
            () => provide(new PaletteExtension { Accent = accent, Kind = (ChartPaletteKind)99 }), "Unknown palette kinds are rejected");

        void Verify(PaletteExtension extension, ChartColorSet expected)
        {
            var actual = (ChartColorSet)provide(extension);
            Assert(
                actual.HasGradients == expected.HasGradients
                && actual.LightColors.SequenceEqual(expected.LightColors)
                && actual.DarkColors.SequenceEqual(expected.DarkColors),
                $"The {extension.Kind} palette matches its factory in both themes");
        }
    }

    private static void VerifyChartValueParsing()
    {
        Assert(
            ChartDashStyle.Parse("Solid") == ChartDashStyle.Solid
            && ChartDashStyle.Parse("Dashed") == ChartDashStyle.Dashed
            && ChartDashStyle.Parse("Dotted") == ChartDashStyle.Dotted
            && ChartDashStyle.Parse("DashDot") == ChartDashStyle.DashDot
            && ChartDashStyle.Parse("DashDotDot") == ChartDashStyle.DashDotDot, "XAML dash names resolve to the shared patterns");
        Assert(
            ChartColorSet.Parse("Default") == ChartPalette.Default
            && ChartColorSet.Parse("Vivid") == ChartPalette.Vivid
            && ChartColorSet.Parse("Soft") == ChartPalette.Soft
            && ChartColorSet.Parse("Earth") == ChartPalette.Earth
            && ChartColorSet.Parse("Sunset") == ChartPalette.Sunset
            && ChartColorSet.Parse("Papaya") == ChartPalette.Papaya
            && ChartColorSet.Parse("ActivityGreen") == ChartPalette.ActivityGreen, "XAML palette names preserve the shared theme colors");
        Assert(
            ChartBrush.Parse("Teal") == ChartBrush.Solid(Microsoft.UI.Colors.Teal)
            && ChartBrush.Parse("Transparent").Color == Microsoft.UI.Colors.Transparent
            && ChartBrush.Parse("#299AB3").Color == Color.FromArgb(255, 41, 154, 179)
            && ChartBrush.Parse("#80299AB3").Color == Color.FromArgb(128, 41, 154, 179),
            "Solid chart brushes accept XAML names, RGB and ARGB");
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR", useUserOverride: false);
            Assert(
                ChartColorSet.Parse("VIVID") == ChartPalette.Vivid
                && ChartColorSet.Parse("activitygreen") == ChartPalette.ActivityGreen
                && ChartDashStyle.Parse("dashed") == ChartDashStyle.Dashed
                && ChartDashStyle.Parse("dashDot") == ChartDashStyle.DashDot,
                "Palette and dash names ignore case independently of the current culture");
            Assert(ChartDashStyle.Parse(" 0  2.5, 1 4 ").Dashes is [0, 2.5, 1, 4], "Dash lengths use invariant decimal points");
            Assert(LiveGraphRange.Parse("-1.5, 2.5") is { Minimum: -1.5, Maximum: 2.5 }, "Live ranges use an invariant separator");
            Assert(
                LineChartViewport.Parse(" -1.5, 2.5 ") == new LineChartViewport(-1.5, 2.5),
                "Numeric viewports use invariant decimal points");
            Assert(
                ScatterChartViewport.Parse(" -1.5, 2.5, -12, 0.5 ") == new ScatterChartViewport(-1.5, 2.5, -12, 0.5),
                "Scatter viewports parse two independent invariant ranges in constructor order");
            var instant = new DateTimeOffset(2026, 1, 12, 9, 0, 0, TimeSpan.Zero);
            var window = LineChartViewport.Parse("2026-01-12T10:00+01:00, 2026-01-12T09:00:00.0000001Z");
            Assert(
                window.Start == instant && window.Start?.Offset == TimeSpan.Zero && window.End == instant.AddTicks(1),
                "Time viewports compare offsets in UTC and retain tick precision");
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }

        Throws<ArgumentNullException>(() => ChartDashStyle.Parse(null!), "A null dash pattern is rejected");
        Throws<ArgumentNullException>(() => ChartColorSet.Parse(null!), "A null palette name is rejected");
        Throws<ArgumentNullException>(() => ChartBrush.Parse(null!), "A null color is rejected");
        Throws<ArgumentNullException>(() => LineChartViewport.Parse(null!), "A null line viewport is rejected");
        Throws<ArgumentNullException>(() => ScatterChartViewport.Parse(null!), "A null scatter viewport is rejected");
        Throws<ArgumentNullException>(() => LiveGraphRange.Parse(null!), "A null live range is rejected");
        var paletteError = Throws<FormatException>(() => ChartColorSet.Parse("Ocean"), "An unknown palette is rejected");
        string[] palettes = ["Default", "Vivid", "Soft", "Earth", "Sunset", "Papaya", "Prism", "Signal", "Aurora", "Tide", "Balance", "ActivityGreen"];
        Assert(
            paletteError.Message.Contains("Unknown chart palette 'Ocean'", StringComparison.Ordinal)
            && palettes.All(name => paletteError.Message.Contains(name, StringComparison.Ordinal)),
            "An unknown palette reports the input and all built-in names");
        Throws<FormatException>(() => ChartBrush.Parse("NotAColor"), "An unknown color is rejected");
        Throws<FormatException>(() => ChartBrush.Parse("#12G"), "Malformed hex colors are rejected");
        var error = Throws<FormatException>(() => ChartDashStyle.Parse("Dashd"), "An unknown dash preset is rejected");
        var presets = new[] { "Solid", "Dashed", "Dotted", "DashDot", "DashDotDot" };
        Assert(
            error.Message.Contains("Unknown chart dash style 'Dashd'", StringComparison.Ordinal)
            && presets.All(name => error.Message.Contains(name, StringComparison.Ordinal)),
            "An unknown dash style reports the input and the valid presets");
        foreach (var pattern in new[] { "", "4 bad", "3,,2", "1,", "-1 2", "0 0", "NaN 2", "1e90 1" })
        {
            Throws<FormatException>(() => ChartDashStyle.Parse(pattern), $"Invalid dash pattern '{pattern}' is rejected");
        }

        foreach (var range in new[] { "", "1", ",1", "1,2,3", "5,5", "400,200", "NaN,10", "0,Infinity" })
        {
            Throws<FormatException>(() => LiveGraphRange.Parse(range), $"Invalid graph range '{range}' is rejected");
            Throws<FormatException>(() => LineChartViewport.Parse(range), $"Invalid viewport '{range}' is rejected");
        }

        foreach (var range in new[]
                 {
                     "", "1,2", "1,2,3", "1,2,3,4,5", "1,,3,4", "1,2,3,", "1,1,3,4", "2,1,3,4", "1,2,4,4", "1,2,4,3", "NaN,2,3,4",
                     "1,2,3,Infinity", "1,2,2026-01-12T09:00Z,2026-01-12T10:00Z",
                 })
        {
            Throws<FormatException>(() => ScatterChartViewport.Parse(range), $"Invalid scatter viewport '{range}' is rejected");
        }

        foreach (var range in new[]
                 {
                     "1,2026-01-12T09:00Z", "2026-01-12T09:00Z,1", "2026-01-12T09:00,2026-01-12T10:00Z",
                     "2026-01-12T09:00Z,2026-01-12T10:00+01:00", "2026-01-12T09:00Z,2026-01-12T10:00+02:00",
                 })
        {
            Throws<FormatException>(() => LineChartViewport.Parse(range), $"Invalid time viewport '{range}' is rejected");
        }
    }

    private static void VerifyPenContracts()
    {
        var lengths = new[] { 5d, 2, 1 };
        var style = ChartDashStyle.Custom(lengths);
        lengths[0] = 9;
        Assert(style.Dashes.SequenceEqual(new double[] { 5, 2, 1, 5, 2, 1 }), "Custom patterns snapshot and normalize odd arrays");
        Throws<ArgumentException>(() => ChartDashStyle.Custom(), "Empty patterns are rejected");
        Throws<ArgumentException>(() => ChartDashStyle.Custom(0, 0), "All-zero patterns are rejected");
        Throws<ArgumentException>(() => ChartDashStyle.Custom(1, -2), "Negative dash lengths are rejected");
        Throws<ArgumentException>(() => ChartDashStyle.Custom(double.NaN, 2), "Nonfinite dash lengths are rejected");
        Throws<ArgumentOutOfRangeException>(() => new ChartPen { Thickness = 0 }, "Zero pen thickness is rejected");
        Throws<ArgumentOutOfRangeException>(
            () => new ChartPen { DashOffset = double.PositiveInfinity }, "Infinite dash offset is rejected");
        var pen = new ChartPen { DashStyle = style, Thickness = 3 };
        var data = new LineChartData([new("Load", [new(0, 10)]) { Pen = pen }]);
        Assert(data.AppendPoints(0, new LineChartPoint(1, 20)).Series[0].Pen == pen, "Appending points preserves the pen");

        var graph = new LiveAreaGraph();
        var series = new LiveGraphSeries("Used", default, default) { Key = "cpu", Pen = pen };
        Assert(graph.AddSeries(series) == series && graph.Series.Single().Pen == pen, "AddSeries accepts a configured edge");
        Throws<ArgumentException>(
            () => graph.AddSeries(new LiveGraphSeries("Free", default, default) { Key = "cpu" }),
            "Configured live series require unique keys");
        Assert(graph.Series.Count == 1, "An invalid series leaves the live graph unchanged");
    }

    private static void VerifyScatterChartDataContracts()
    {
        var points = new ScatterChartPoint[] { new(8, 24), new(2, 12), new(8, 31, "Retry") };
        var series = new ScatterChartSeries("Latency", points);
        var source = new[] { series };
        var data = new ScatterChartData(source);
        source[0] = new ScatterChartSeries("Replacement", []);
        points[0] = new(1, 1);
        Assert(
            data.Series[0] == series
            && series.Points[0] == new ScatterChartPoint(8, 24)
            && series.Points[2] == new ScatterChartPoint(8, 31, "Retry"),
            "Scatter data snapshots unsorted points with duplicate X coordinates and optional labels");
        Throws<ArgumentOutOfRangeException>(() => new ScatterChartPoint(double.NaN, 0), "Scatter X coordinates must be finite");
        Throws<ArgumentOutOfRangeException>(
            () => new ScatterChartPoint(0, double.PositiveInfinity), "Scatter Y coordinates must be finite");
    }

    private static void VerifyNetworkCounters()
    {
        var previous = new NetworkCounterSample(
            0,
            new Dictionary<string, AdapterCounters>
            {
                ["active"] = new(10000, 2000), ["reset"] = new(5000, 3000), ["removed"] = new(3000, 1500),
            });
        var current = new NetworkCounterSample(
            System.Diagnostics.Stopwatch.Frequency * 2,
            new Dictionary<string, AdapterCounters>
            {
                ["active"] = new(14096, 4048), ["reset"] = new(1000, 1000), ["new"] = new(7000, 5000),
            });
        Assert(
            current.GetRatesSince(previous) == new NetworkRates(2, 1),
            "Network rates use elapsed time and skip reset, new, and removed adapters");
        Assert(
            current.GetRatesSince(null) is null && previous.GetRatesSince(current) is null,
            "Network throughput requires a baseline with an earlier timestamp");
    }

    private static async Task VerifySystemMonitorAsync(Control[] controls)
    {
        var graph = controls.OfType<LiveAreaGraph>().Single(item => item.Name == "History");
        var section = controls.OfType<Expander>().Single(item => item.Name == "NetworkSection");
        var network = ((Panel)section.Content).Children.OfType<LiveAreaGraph>().Single();
        var pause = controls.OfType<Button>().Single(item => item.Name == "PauseButton");
        var window = controls.OfType<ComboBox>().Single(item => item.Name == "HistoryBox");
        Assert(!graph.IsPaused && network.IsPaused && !section.IsExpanded, "The system monitor only samples network on demand");
        section.IsExpanded = true;
        await WaitForAsync(() => !network.IsPaused);
        Assert(
            network.Series.Select(item => item.Name).SequenceEqual((string[])["Receive", "Send"]),
            "Expanding the network panel enables both transfer histories");
        window.SelectedIndex = 2;
        await WaitForAsync(() => graph.HistoryDuration == TimeSpan.FromMinutes(2) && network.HistoryDuration == graph.HistoryDuration);
        var action = (IInvokeProvider)FrameworkElementAutomationPeer.CreatePeerForElement(pause)!.GetPattern(PatternInterface.Invoke)!;
        action.Invoke();
        await WaitForAsync(() => graph.IsPaused && network.IsPaused);
        Assert((string)pause.Content == "Resume", "Pausing the monitor freezes both graphs together");
        action.Invoke();
        await WaitForAsync(() => !graph.IsPaused && !network.IsPaused);
        section.IsExpanded = false;
        Assert(network.IsPaused && !graph.IsPaused, "Collapsing network leaves the CPU and memory chart running");
    }

    private static void VerifyViewportContracts()
    {
        var chart = new LineChart { Data = new LineChartData([new("Numeric", [new(0, 1), new(100, 2)])]), };
        Assert(
            chart.Data.Extent == new LineChartViewport(0, 100)
            && chart.ZoomBy(2, 0.25)
            && chart.VisibleViewport == new LineChartViewport(12.5, 62.5), "Zoom holds the chosen point within the visible numeric range");
        Assert(
            chart.PanBy(1) && chart.VisibleViewport == new LineChartViewport(50, 100) && !chart.PanBy(1),
            "Panning clamps at the final sample");
        Assert(chart.ZoomBy(0.5) && chart.VisibleViewport is null, "Zooming out fits the full range");
        Throws<ArgumentException>(() => new LineChartViewport(2, 2), "A numeric viewport must have a positive span");
        Throws<ArgumentOutOfRangeException>(() => chart.ZoomBy(double.NaN), "Zoom rejects an invalid factor");

        var start = new DateTimeOffset(2026, 1, 1, 10, 30, 0, TimeSpan.FromHours(2));
        var end = start.AddMinutes(2);
        chart.Data = new LineChartData([new("Time", [new(start, 1), new(end, 2)])]);
        chart.Viewport = new LineChartViewport(0, 40);
        Assert(
            chart.Data.Extent?.Start == start.ToUniversalTime()
            && chart.VisibleViewport is null
            && chart.ZoomBy(2, 1)
            && chart.VisibleViewport == new LineChartViewport(start.AddMinutes(1), end),
            "Time navigation uses the UTC data extent and ignores numeric viewport requests");
    }

    private static void VerifyLinkedViewports()
    {
        var group = new LineChartViewportGroup();
        var first = new LineChart { ViewportGroup = group, Data = CreateData(0, 60) };
        var second = new LineChart { ViewportGroup = group, Data = CreateData(40, 100) };
        Assert(
            first.VisibleViewport == new LineChartViewport(0, 100) && second.VisibleViewport == first.VisibleViewport,
            "Linked numeric charts fit their combined extent");
        Assert(
            second.ZoomBy(2, 0)
            && first.VisibleViewport == new LineChartViewport(0, 50)
            && second.VisibleViewport == first.VisibleViewport
            && first.Viewport is null
            && second.Viewport is null,
            "Zooming from either member shares absolute X bounds without changing the requested viewport properties");
        second.Data = CreateData(50, 120);
        Assert(
            first.VisibleViewport == new LineChartViewport(0, 50) && second.VisibleViewport == first.VisibleViewport,
            "Replacing a member's data preserves the shared window");
        first.ResetViewport();
        Assert(
            first.VisibleViewport == new LineChartViewport(0, 120) && second.VisibleViewport == first.VisibleViewport,
            "Fitting a linked chart includes the updated sample range");
        var timeChart = new LineChart { ViewportGroup = group };
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        timeChart.Data = new LineChartData([new("Time", [new(start, 1), new(start.AddMinutes(2), 3)])]);
        Assert(
            timeChart.ZoomBy(2, 1)
            && timeChart.VisibleViewport == new LineChartViewport(start.AddMinutes(1), start.AddMinutes(2))
            && first.VisibleViewport == new LineChartViewport(0, 120), "An incompatible X axis navigates independently");
        second.ViewportGroup = null;
        Assert(
            first.VisibleViewport == new LineChartViewport(0, 60) && second.VisibleViewport is null,
            "Unlinking restores independent bounds and removes the member from the shared extent");

        static LineChartData CreateData(double start, double end) => new([new("Numeric", [new(start, 1), new(end, 3)])]);
    }

    private static void VerifyMemoryAnalysis(Control[] controls)
    {
        var line = controls.OfType<LineChart>().Single(chart => chart.Name == "HeapHistory");
        var buffers = controls.OfType<LineChart>().Single(chart => chart.Name == "BufferHistory");
        var bar = controls.OfType<BarChart>().Single();
        var sunburst = controls.OfType<SunburstChart>().Single();
        var interval = controls.OfType<ComboBox>().Single(item => item.Name == "IntervalBox");
        var overview = controls.OfType<LineChartOverview>().Single();
        var track = Descendants(overview).OfType<Canvas>().Single(canvas => canvas.Name == "PART_Track");
        var trace = track.Children.OfType<ChartPath>().ToArray();
        var window = track.Children.OfType<Rectangle>().Last();
        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(overview)!;
        var range = (IRangeValueProvider)peer.GetPattern(PatternInterface.RangeValue)!;
        var data = line.Data;
        Assert(
            line.Mode == LineChartMode.StackedArea
            && line.Data is { IsTimeBased: true }
            && line.Data.Series.Count == 5
            && line.Data.Series.All(series => series.Points.Count == 49),
            "Memory replay renders five heap generations on the same time axis");
        Assert(
            ReferenceEquals(overview.Target, line)
            && trace.Length == 5
            && range.IsReadOnly
            && track.ActualWidth > 0
            && Near(window.Width, track.ActualWidth), "The overview starts with all five series and a full-width window");
        var comparison = bar.Data;
        var extent = line.Data!.Extent!;
        Assert(
            line.ViewportGroup is not null
            && ReferenceEquals(line.ViewportGroup, buffers.ViewportGroup)
            && buffers.Data?.Extent == extent
            && buffers.Data.Series[0].Points.Count == 49
            && line.VisibleViewport == extent
            && buffers.VisibleViewport == extent, "Memory replay opens with the heap and buffers fitted to the same time range");
        var timeSelection = SelectRange(line, 0.75, 0.25);
        Assert(
            timeSelection == new LineChartViewport(extent.Start!.Value.AddSeconds(24), extent.End!.Value.AddSeconds(-24))
            && buffers.SelectedRange == timeSelection
            && line.VisibleViewport == extent
            && buffers.VisibleViewport == extent, "A reversed drag selects the same absolute time range on both timelines");
        buffers.IsRangeSelectionEnabled = false;
        buffers.ClearRangeSelection();
        Assert(
            buffers.SelectedRange is null && line.SelectedRange == timeSelection && buffers.VisibleViewport == line.VisibleViewport,
            "Disabling selection on a linked chart preserves the shared selection and viewport for the group");
        buffers.IsRangeSelectionEnabled = true;
        Assert(buffers.SelectedRange == timeSelection, "Re-enabling synchronized selection restores the current shared range");
        buffers.ClearRangeSelection();
        Assert(line.SelectedRange is null && buffers.SelectedRange is null, "Clearing a linked range clears both timelines");
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
        var preview = typeof(LineChart).GetMethod("SetSelectionPreview", fields)!;
        var bufferPresenter = typeof(LineChart).GetField("_presenter", fields)!.GetValue(buffers)!;
        var bufferOverlay = (FrameworkElement)bufferPresenter.GetType().GetField("_selectionOverlay", fields)!.GetValue(bufferPresenter)!;
        preview.Invoke(line, [timeSelection]);
        Assert(
            buffers.SelectedRange is null && bufferOverlay.Visibility == Visibility.Visible,
            "A drag preview appears on the linked chart before committing");
        buffers.IsRangeSelectionEnabled = false;
        Assert(bufferOverlay.Visibility == Visibility.Collapsed, "Disabling selection hides the linked drag preview");
        buffers.IsRangeSelectionEnabled = true;
        preview.Invoke(line, [null]);
        Assert(bufferOverlay.Visibility == Visibility.Collapsed, "Canceling the drag removes the linked preview");
        SelectRange(buffers, 0.25, 0.75);
        Assert(
            line.ZoomToRangeSelection()
            && line.VisibleViewport == timeSelection
            && line.SelectedRange is null
            && buffers.SelectedRange is null
            && buffers.VisibleViewport == timeSelection
            && ReferenceEquals(bar.Data, comparison),
            "Zooming to a selection updates the buffer chart and preserves the heap comparison interval");
        interval.SelectedIndex = 1;
        var peakPayload = sunburst.Data!.Root.Value;
        Assert(
            line.VisibleViewport?.End - line.VisibleViewport?.Start == TimeSpan.FromSeconds(44)
            && ReferenceEquals(line.Data, data)
            && bar.Data!.Series[0].Values[3] > 0, "The import interval narrows the timeline and shows large object heap growth");
        interval.SelectedIndex = 2;
        Assert(
            line.VisibleViewport?.End - line.VisibleViewport?.Start == TimeSpan.FromSeconds(38)
            && bar.Data!.Series[0].Values[3] < 0
            && sunburst.Data!.Root.Value < peakPayload, "Cleanup updates the timeline, signed heap delta, and retained buffers together");
        var selectedDelta = bar.Data;
        var previousStart = line.VisibleViewport!.Start;
        Assert(
            !range.IsReadOnly
            && Near(range.Value, 100)
            && Near(window.Width, track.ActualWidth * 38 / 96)
            && Near(Canvas.GetLeft(window), track.ActualWidth * 58 / 96),
            "The overview highlights the selected portion of the full session");
        range.SetValue(0);
        Assert(
            line.VisibleViewport!.Start < previousStart
            && line.VisibleViewport.Start == data!.Extent!.Start
            && line.VisibleViewport.End - line.VisibleViewport.Start == TimeSpan.FromSeconds(38)
            && Near(Canvas.GetLeft(window), 0)
            && trace.SequenceEqual(track.Children.OfType<ChartPath>())
            && buffers.VisibleViewport == line.VisibleViewport
            && ReferenceEquals(selectedDelta, bar.Data),
            "Panning the overview moves both charts and preserves the zoom span, preview geometry, and heap comparison");
        Assert(
            buffers.PanBy(0.5)
            && line.VisibleViewport?.Start == extent.Start!.Value.AddSeconds(19)
            && buffers.VisibleViewport == line.VisibleViewport
            && Near(Canvas.GetLeft(window), track.ActualWidth * 19 / 96),
            "Panning the buffer chart updates both the heap chart and overview");
        line.ResetViewport();
        Assert(
            range.IsReadOnly
            && line.VisibleViewport == extent
            && buffers.VisibleViewport == extent
            && Near(window.Width, track.ActualWidth), "Fitting the timeline resets the overview window");
        var resize = typeof(LineChartOverview).GetMethod("SetWindow", fields)!;
        Assert(
            resize.Invoke(overview, [0.25, 1d]) is true
            && line.VisibleViewport == new LineChartViewport(extent.Start.Value.AddSeconds(24), extent.End.Value)
            && buffers.VisibleViewport == line.VisibleViewport
            && Near(window.Width, track.ActualWidth * 0.75),
            "Resizing the full overview window changes the shared span and keeps the opposite end fixed");
        line.ResetViewport();
        var numeric = new LineChart { Data = new LineChartData([new("Samples", [new(0, 1), new(100, 2)])]) };
        overview.Target = numeric;
        numeric.ZoomBy(2);
        range.SetValue(100);
        Assert(
            numeric.VisibleViewport == new LineChartViewport(50, 100)
            && line.VisibleViewport == extent
            && track.Children.OfType<ChartPath>().Count() == 1,
            "Retargeting an overview switches the preview and navigation to a numeric chart");
        overview.Target = null;
        Assert(range.IsReadOnly && track.Children.Count == 0, "Clearing the overview target removes its trace and window");
    }

    private static void VerifyDashboardWidgets(Control[] controls)
    {
        var composition = controls.OfType<BarChart>().Single(chart => chart.Name == "MemorySplit");
        var memory = controls.OfType<LineChart>().Single(chart => chart.Name == "MemoryHistory");
        var latency = controls.OfType<LineChart>().Single(chart => chart.Name == "LatencyHistory");
        var requests = controls.OfType<LineChart>().Single(chart => chart.Name == "RequestsHistory");
        var plot = Plot(composition);
        var marks = GetChartBars(composition);
        Assert(
            composition.Mode == BarChartMode.Stacked100
            && composition.Orientation == Orientation.Horizontal
            && composition.Data?.Categories.Count == 1
            && marks.Length == 4
            && marks.All(mark => mark.Height > 0 && Canvas.GetTop(mark) == Canvas.GetTop(marks[0]))
            && Near(Canvas.GetLeft(marks[0]), 0)
            && Near(Canvas.GetLeft(marks[^1]) + marks[^1].Width, plot.ActualWidth)
            && !plot.Children.OfType<TextBlock>().Any()
            && !plot.Children.OfType<Line>().Any(), "The memory composition is one full-width stack with no axis lines or labels");
        Assert(
            marks.Zip(marks.Skip(1)).All(pair => Near(Canvas.GetLeft(pair.Second) - Canvas.GetLeft(pair.First) - pair.First.Width, 3))
            && marks[0].CornerRadius.Equals(new CornerRadius(4, 0, 0, 4))
            && marks[1..^1].All(mark => mark.CornerRadius.Equals(new CornerRadius(0)))
            && marks[^1].CornerRadius.Equals(new CornerRadius(0, 4, 4, 0)),
            "The memory widget rounds only the stack ends and keeps consistent internal gaps");
        var gap = new Point(Canvas.GetLeft(marks[1]) - 1.5, Canvas.GetTop(marks[1]) + marks[1].Height / 2);
        Assert(ReadChartContext(composition, gap) is null, "The space between segments does not hit a bar");
        var labelBrush = ChartAxisAppearance.GetLabelBrush(latency);
        var timeLabels = Plot(latency).Children.OfType<TextBlock>().ToArray();
        Assert(
            !Plot(memory).Children.OfType<TextBlock>().Any()
            && !Plot(memory).Children.OfType<Line>().Any(line => line.Visibility == Visibility.Visible)
            && labelBrush is not null
            && !ReferenceEquals(latency.Foreground, labelBrush)
            && timeLabels.Length > 0
            && timeLabels.All(label => Math.Abs(label.Opacity - 0.62) < 0.001 && ReferenceEquals(label.Foreground, labelBrush))
            && !Plot(latency).Children.OfType<Line>().Any(line => line.Visibility == Visibility.Visible),
            "Memory history hides both axes and latency keeps only dimmed time labels");
        var requestsPlot = Plot(requests);
        var area = (PathGeometry)requestsPlot.Children.OfType<ChartPath>().Single(path => path.Fill is not null).Data;
        var fill = area.Figures.Single();
        Assert(
            fill.StartPoint == new Point(0, requestsPlot.ActualHeight)
            && ((LineSegment)fill.Segments.Last()).Point == new Point(requestsPlot.ActualWidth, requestsPlot.ActualHeight)
            && !requestsPlot.Children.OfType<TextBlock>().Any(),
            "The docked request trend fills both sides and reaches the bottom of the tile");

        var weekly = controls.OfType<BarChart>().Single(chart => chart.Name == "WeeklyJobs");
        var weeklyPlot = Plot(weekly);
        var columns = GetChartBars(weekly);
        Assert(
            columns.Length == 7
            && Near(Canvas.GetLeft(columns[0]), 0)
            && Near(Canvas.GetLeft(columns[^1]) + columns[^1].Width, weeklyPlot.ActualWidth)
            && columns.All(column => Near(Canvas.GetTop(column) + column.Height, weeklyPlot.ActualHeight))
            && columns.Zip(columns.Skip(1))
                .All(pair => Near(Canvas.GetLeft(pair.Second) - Canvas.GetLeft(pair.First) - pair.First.Width, 2))
            && !weekly.ShowLegend
            && !weeklyPlot.Children.OfType<TextBlock>().Any()
            && !weeklyPlot.Children.OfType<Line>().Any(),
            "The weekly jobs tile docks seven columns to the plot edges with two DIPs between them");
        var sunday = columns[^1];
        var sundayPoint = new Point(Canvas.GetLeft(sunday) + sunday.Width / 2, Canvas.GetTop(sunday) + sunday.Height / 2);
        Assert(
            ReadChartContext(weekly, sundayPoint) is [{ Category: "Sunday", Label: "Completed jobs", Value: 137 }],
            "The weekly tile exposes the day and exact count with its axes hidden");

        var (barText, barColors) = Inspect(composition);
        Assert(
            barText.StartsWith("Installed memory", StringComparison.Ordinal)
            && barText.Contains("Standby", StringComparison.Ordinal)
            && marks.Select(mark => mark.Background).SequenceEqual(barColors),
            "The memory inspector matches each series swatch to the rendered segment and preserves the text readout");
        var (lineText, lineColors) = Inspect(memory);
        Assert(
            lineText.Contains("Used memory", StringComparison.Ordinal)
            && Plot(memory).Children.OfType<ChartPath>().Any(path => path.Stroke is not null && lineColors.SequenceEqual([path.Stroke])),
            "The history inspector swatch matches the plotted series stroke");

        static Canvas Plot(Control chart) => Descendants(chart).OfType<Canvas>().Single(canvas => canvas.Name == "PART_Plot");

        static (string Text, Brush?[] Colors) Inspect(Control chart)
        {
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            var presenter = chart.GetType().GetField("_presenter", fields)!.GetValue(chart)!;
            var inspector = presenter.GetType().GetField("_inspector", fields)!.GetValue(presenter)!;
            var show = inspector.GetType().GetMethod("TryShow", fields)!;
            if (show.Invoke(inspector, [0, null, true, false]) is not true)
            {
                throw new InvalidOperationException("The widget inspector did not open.");
            }

            var card = (ContentControl)inspector.GetType().GetField("_card", fields)!.GetValue(inspector)!;
            var readout = Descendants(card).OfType<ContentPresenter>().Single(item => item.Name == "PART_InspectorReadout");
            var rows = (StackPanel)readout.Content;
            return ((string)card.Content,
                rows.Children.OfType<Grid>().Select(row => row.Children.OfType<Rectangle>().Single().Fill).ToArray());
        }
    }

    private static void VerifySalesPerformance(Control[] controls)
    {
        var revenue = controls.OfType<LineChart>().Single();
        var variance = controls.OfType<BarChart>().Single();
        var returns = controls.OfType<HeatmapChart>().Single();
        var region = controls.OfType<ComboBox>().Single(item => item.Name == "RegionBox");
        var quarter = controls.OfType<ComboBox>().Single(item => item.Name == "PeriodBox");
        Assert(
            revenue.Data?.Series[0].Points.Count == 12
            && variance.Data?.Series.Count == 3
            && returns.Data is { RowCount: 3, ColumnCount: 12 }, "The retail dashboard opens with a full year for all regions");
        Assert(
            ChartSelection.TrySelectCategory(variance, 5) && ChartSelection.GetSelectedItem(returns)?.CategoryIndex == 5,
            "The same month is highlighted on the returns heatmap");
        region.SelectedIndex = 3;
        quarter.SelectedIndex = 1;
        Assert(
            ChartSelection.GetSelectedItem(variance) is null && ChartSelection.GetSelectedItem(returns) is null,
            "Filtering clears the previous month on both plots");
        Assert(
            revenue.Data!.Series.All(item => item.Points.Count == 3)
            && variance.Data!.Series is [{ Name: "Asia Pacific" }]
            && returns.Data!.ColumnCount == 3
            && returns.Data[2, 0] is null, "The region and quarter filters update all retail charts and preserve the unopened channel gap");
        for (var month = 0; month < 3; month++)
        {
            var expected = revenue.Data.Series[0].Points[month].Y!.Value - revenue.Data.Series[1].Points[month].Y!.Value;
            Assert(
                Math.Abs(variance.Data!.Series[0].Values[month]!.Value - expected) < 0.000001,
                "The signed retail variance agrees with the revenue and plan series");
        }

        quarter.SelectedIndex = 2;
        Assert(returns.Data![2, 0] is not null, "Retail returns appear in the first month after launch");
        Assert(
            ChartSelection.TrySelectCategory(returns, 1) && ChartSelection.GetSelectedItem(variance)?.CategoryKey == "4",
            "The heatmap maps a filtered month back to the original variance key");
        quarter.SelectedIndex = 0;
        region.SelectedIndex = 0;
        Assert(returns.Data!.ColumnCount == 12 && variance.Data!.Series.Count == 3, "Resetting filters restores the full report");
    }

    private static async Task VerifyWebAnalyticsAsync(Page page)
    {
        var tabs = Part<SelectorBar>("ReportTabs");
        var overview = Part<SelectorBarItem>("OverviewTab");
        var acquisition = Part<SelectorBarItem>("AcquisitionTab");
        var engagement = Part<SelectorBarItem>("EngagementTab");
        var purchase = Part<SelectorBarItem>("PurchaseTab");
        var trend = Part<LineChart>("SessionHistory");
        var channels = Part<BarChart>("SessionChannels");
        var checkout = Part<FunnelChart>("CheckoutJourney");
        var hours = Part<HeatmapChart>("VisitorHours");
        var device = Part<ComboBox>("AnalyticsDeviceBox");
        var channel = Part<ComboBox>("AnalyticsChannelBox");
        var picker = Part<RangePicker>("ReportDates");
        var start = PickerPart<CalendarView>("_startCalendar");
        var end = PickerPart<CalendarView>("_endCalendar");
        var compare = Part<ToggleSwitch>("ComparePreviousPeriod");
        var presets = PickerPart<ComboBox>("_presets");
        var error = PickerPart<TextBlock>("_error");
        var rangeSummary = PickerPart<TextBlock>("_rangeSummary");
        var comparisonSummary = Part<TextBlock>("PreviousPeriodSummary");
        var header = PickerPart<ContentPresenter>("_flyoutHeader");
        var footer = PickerPart<ContentPresenter>("_flyoutFooter");

        var source = new RangePicker { Selection = picker.Selection };
        picker.SetBinding(
            RangePicker.SelectionProperty,
            new Binding { Source = source, Path = new PropertyPath(nameof(RangePicker.Selection)), Mode = BindingMode.TwoWay, });

        Assert(
            tabs.SelectedItem == overview && trend.Data!.Series[0].Points.Count == 28 && !Descendants(page).OfType<ExampleCard>().Any(),
            "Web analytics opens as a report workspace without sample cards");
        var metricGrid = Part<Grid>("MetricGrid");
        var tileTrends = Descendants(metricGrid).OfType<LineChart>().ToArray();
        Assert(
            tileTrends.Length == 4
            && tileTrends.All(chart => chart.Data!.Series[0].Points.Count == 28 && !chart.IsHitTestVisible && !chart.ShowLegend),
            "The KPI tiles show lightweight daily trends");
        VerifyTileEdges();
        Assert(
            Part<TextBlock>("SessionsDelta").Style == (Style)page.Resources["MetricGain"]
            && Part<TextBlock>("PurchaseRateDelta").Style == (Style)page.Resources["MetricLoss"],
            "KPI deltas distinguish gains and losses");
        var legend = Descendants(trend).OfType<Grid>().Single(grid => grid.Name == "PART_Legend");
        var swatches = Descendants(legend).OfType<Line>().ToArray();
        Assert(
            swatches.Length == 2
            && (swatches[0].StrokeDashArray?.Count ?? 0) == 0
            && swatches[1].StrokeDashArray.SequenceEqual(new[] { 3d, 2d }), "The line chart legend distinguishes solid and dashed traces");
        Assert(
            metricGrid.Children.OfType<ToggleButton>().Select(item => (Grid.GetRow(item), Grid.GetColumn(item))).Distinct().Count() == 4,
            "Each overview metric occupies its own grid cell");
        var workspace = Part<GalleryPageLayout>("Workspace");
        foreach (var width in new[] { 610, 345 })
        {
            workspace.Width = 1126;
            workspace.UpdateLayout();

            // Collect after the first narrow measure, before the header recomputes overflow.
            var collected = false;

            void CollectOnShrink(object sender, SizeChangedEventArgs args)
            {
                if (!collected && args.NewSize.Width < args.PreviousSize.Width)
                {
                    collected = true;
                    GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
                }
            }

            workspace.PageHeader.SizeChanged += CollectOnShrink;
            try
            {
                workspace.Width = width;
                await WaitForAsync(() => Grid.GetRow(Part<Border>("DeviceSurface")) == 1);
                Assert(
                    collected && metricGrid.ColumnDefinitions.Count == 2 && Grid.GetRow(Part<ToggleButton>("PurchaseRateMetric")) == 1,
                    $"The overview reflows metrics and stacks charts at {width} after collection during resize");
                VerifyTileEdges();
            }
            finally
            {
                workspace.PageHeader.SizeChanged -= CollectOnShrink;
            }
        }

        await VerifyHeaderOverflowAsync(workspace);
        workspace.ClearValue(FrameworkElement.WidthProperty);
        workspace.UpdateLayout();
        Part<ToggleButton>("EngagementMetric").IsChecked = true;
        await WaitForAsync(() => trend.ValueFormat == "0.#'%'");
        Assert(
            Part<ToggleButton>("SessionsMetric").IsChecked == false && Part<TextBlock>("TrendHeading").Text == "Daily engagement rate",
            "The KPI toggle selects a percentage trend and clears the previous metric");
        Part<ToggleButton>("SessionsMetric").IsChecked = true;
        await WaitForAsync(() => trend.ValueFormat == "N0");
        var allDevices = await VerifyReportsAsync(28);

        var rangeEnd = new DateTimeOffset(new DateTime(2026, 6, 28, 0, 0, 0, DateTimeKind.Local));
        var original = picker.Selection;
        var pickerButton = PickerPart<DropDownButton>("_button");
        pickerButton.Flyout.ShowAt(pickerButton);
        var interiorDay = rangeEnd.AddDays(-14);
        await WaitForAsync(() =>
            FindDay(start, interiorDay)?.Background == picker.RangeHighlightBrush
            && FindDay(end, interiorDay)?.Background == picker.RangeHighlightBrush);
        Assert(
            header.Visibility == Visibility.Collapsed && footer.Visibility == Visibility.Visible && Descendants(footer).Contains(compare),
            "The flyout displays the supplied footer and collapses an empty header");
        var customHeader = new TextBlock { Text = "Report date options" };
        picker.FlyoutHeader = customHeader;
        await WaitForAsync(() => Descendants(header).Contains(customHeader));
        Assert(header.Visibility == Visibility.Visible, "Adding header content to the open flyout shows it");
        picker.FlyoutHeader = null;
        Assert(header.Content is null && header.Visibility == Visibility.Collapsed, "Clearing header content collapses it");
        Assert(
            FindDay(start, rangeEnd.AddDays(-27))?.Background == picker.RangeEndpointBrush
            && FindDay(end, rangeEnd)?.Background == picker.RangeEndpointBrush
            && end.TransformToVisual(start).TransformPoint(new Point()).X >= start.ActualWidth,
            "The two visible calendars highlight the range and its endpoints side by side");
        Assert(
            rangeSummary.Visibility == Visibility.Visible
            && rangeSummary.Text == $"{rangeEnd.AddDays(-27):d} - {rangeEnd:d} (Days: 28)"
            && comparisonSummary.Visibility == Visibility.Visible
            && comparisonSummary.Text == $"Compared with {rangeEnd.AddDays(-55):d} - {rangeEnd.AddDays(-28):d}",
            "The picker summarizes the dates and inclusive count alongside the previous period");

        presets.SelectedIndex = 0;
        Assert(
            start.SelectedDates.Single().ToLocalTime().Date == rangeEnd.AddDays(-6).Date
            && picker.Selection == original
            && FindDay(start, interiorDay) is { } cleared
            && cleared.Background != picker.RangeHighlightBrush
            && FindDay(end, interiorDay) is { } mirrored
            && mirrored.Background != picker.RangeHighlightBrush, "A preset refreshes both calendars without committing the draft");
        Assert(
            rangeSummary.Text == $"{rangeEnd.AddDays(-6):d} - {rangeEnd:d} (Days: 7)"
            && comparisonSummary.Text == $"Compared with {rangeEnd.AddDays(-13):d} - {rangeEnd.AddDays(-7):d}",
            "The live summary reflects the preset before Apply");
        compare.IsOn = false;
        InvokePickerAction("OnCancel", picker);
        InvokePickerAction("OnOpening", picker);
        Assert(
            start.SelectedDates.Single().ToLocalTime().Date == rangeEnd.AddDays(-27).Date
            && picker.Selection == original
            && compare.IsOn
            && comparisonSummary.Visibility == Visibility.Visible,
            "Reopening after cancellation restores the committed dates and the footer switch");

        SelectDay(start, rangeEnd);
        SelectDay(end, rangeEnd.AddDays(-6));
        InvokePickerAction("OnApply", start);
        Assert(
            rangeSummary.Visibility == Visibility.Collapsed && comparisonSummary.Visibility == Visibility.Collapsed,
            "The picker clears the summary for an inverted range");
        Assert(
            error.Visibility == Visibility.Visible && picker.Selection == original && trend.Data!.Series[0].Points.Count == 28,
            "An inverted date range leaves the current report intact");

        presets.SelectedIndex = 0;
        EventHandler<JPSoftworks.DesktopToolkit.Controls.DateRangeSelectionApplyingEventArgs> reject = (_, args) =>
            args.ErrorMessage = "Choose a different reporting range.";
        picker.SelectionApplying += reject;
        InvokePickerAction("OnApply", start);
        Assert(
            picker.Selection == original && error.Visibility == Visibility.Visible && error.Text == "Choose a different reporting range.",
            "A supplied validation error prevents commit and appears in the flyout");
        picker.SelectionApplying -= reject;
        InvokePickerAction("OnApply", start);
        await WaitForAsync(() => source.Selection == picker.Selection && source.Selection?.Range.DayCount == 7);
        Assert(
            trend.Data!.Series[0].Points.Count == 7
            && picker.Selection?.ComparisonRange?.DayCount == 7
            && tileTrends.All(chart => chart.Data!.Series[0].Points.Count == 7),
            "Applying a range and comparison updates the bound value, report, and tiles together");

        device.SelectedIndex = 1;
        var mobile = await VerifyReportsAsync(7);
        Assert(
            checkout.Data!.Series is [{ Label: "Mobile" }] && mobile > 0 && mobile < allDevices,
            "The device filter applies across reports and narrows the checkout cohort");

        tabs.SelectedItem = acquisition;
        channel.SelectedIndex = 3;
        Assert(
            channels.Data!.Categories is ["Paid search"] && Part<ListView>("ChannelsTable").Items.Count == 1,
            "A channel filter narrows the acquisition chart and detail table");
        tabs.SelectedItem = overview;
        var filtered = trend.Data!.Series[0].Points.Sum(point => point.Y!.Value);
        Assert(
            filtered == channels.Data!.Series[0].Values.Sum() && filtered < mobile,
            "Channel and device filters persist across report navigation");

        compare.IsOn = false;
        Assert(
            comparisonSummary.Visibility == Visibility.Collapsed
            && rangeSummary.Visibility == Visibility.Visible
            && picker.Selection?.ComparisonRange is not null
            && trend.Data!.Series.Count == 2, "Turning off comparison hides its draft summary while the committed report still compares");
        InvokePickerAction("OnApply", compare);
        await WaitForAsync(() => trend.Data!.Series.Count == 1);
        Assert(
            source.Selection == picker.Selection
            && picker.Selection?.ComparisonRange is null
            && trend.Data!.Series[0].Name == "Selected period", "Applying only the switch change removes the previous series");
        tabs.SelectedItem = engagement;
        var search = Part<TextBox>("LandingSearch");
        search.Text = "page-that-does-not-exist";
        await WaitForAsync(() => Part<ListView>("LandingTable").Items.Count == 0);
        Assert(
            Part<TextBlock>("NoLandingPages").Visibility == Visibility.Visible,
            "The landing-page report shows an empty state for unmatched searches");

        SelectDay(start, rangeEnd);
        SelectDay(end, rangeEnd);
        Assert(rangeSummary.Text == $"{rangeEnd:d} (Days: 1)", "A single date uses the same count format as a longer range");
        InvokePickerAction("OnApply", start);
        Assert(
            Enumerable.Range(0, hours.Data!.RowCount).Count(row => hours.Data[row, 0] is not null) == 1,
            "The heatmap leaves weekdays without observations blank in a one-day range");

        var previousTemplate = picker.Template;
        var alternateTemplates = (ResourceDictionary)Microsoft.UI.Xaml.Markup.XamlReader.Load(
            """
            <ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                                xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                                xmlns:dates="using:JPSoftworks.DesktopToolkit.Controls">
                <ControlTemplate x:Key="AlternateRange" TargetType="dates:CalendarDateRangePicker">
                    <DropDownButton x:Name="PART_Button">
                        <DropDownButton.Flyout>
                            <Flyout>
                                <StackPanel>
                                    <CalendarDatePicker x:Name="PART_StartDate" />
                                    <CalendarDatePicker x:Name="PART_EndDate" />
                                    <Button x:Name="PART_Apply" Content="Commit dates" />
                                </StackPanel>
                            </Flyout>
                        </DropDownButton.Flyout>
                    </DropDownButton>
                </ControlTemplate>
            </ResourceDictionary>
            """);
        picker.Template = (ControlTemplate)alternateTemplates["AlternateRange"];
        picker.ApplyTemplate();
        Assert(
            PickerPart<DropDownButton>("_button").Content is string { Length: > 0 }
            && PickerPart<CalendarDatePicker>("_start").Date?.ToLocalTime().Date == rangeEnd.Date,
            "The replacement picker template receives the committed range");
        PickerPart<CalendarDatePicker>("_start").Date = rangeEnd.AddDays(-1);
        InvokePickerAction("OnApply", picker);
        await WaitForAsync(() => picker.Selection?.Range.DayCount == 2 && source.Selection == picker.Selection);
        Assert(PickerPart<DropDownButton>("_button").Content is string, "A minimal replacement template can commit and display a range");
        picker.Template = previousTemplate;
        picker.ApplyTemplate();
        var restoredButton = PickerPart<DropDownButton>("_button");
        var restoredFooter = PickerPart<ContentPresenter>("_flyoutFooter");
        restoredButton.Flyout.ShowAt(restoredButton);
        await WaitForAsync(() => Descendants(restoredFooter).Contains(compare));
        Assert(footer.Content is null, "Reapplying the template moves the footer content to the new presenter");
        restoredButton.Flyout.Hide();

        static CalendarViewDayItem? FindDay(CalendarView calendar, DateTimeOffset date) =>
            Descendants(calendar).OfType<CalendarViewDayItem>().FirstOrDefault(item => item.Date.ToLocalTime().Date == date.Date);

        static void SelectDay(CalendarView calendar, DateTimeOffset date)
        {
            calendar.SelectedDates.Clear();
            calendar.SelectedDates.Add(date);
        }

        void VerifyTileEdges()
        {
            foreach (var tile in metricGrid.Children.OfType<ToggleButton>())
            {
                var chart = Descendants(tile).OfType<LineChart>().Single();
                var origin = chart.TransformToVisual(tile).TransformPoint(new Point());
                var border = tile.BorderThickness;
                Assert(
                    Math.Abs(origin.X - border.Left) <= 1
                    && Math.Abs(tile.ActualWidth - origin.X - chart.ActualWidth - border.Right) <= 1
                    && Math.Abs(tile.ActualHeight - origin.Y - chart.ActualHeight - border.Bottom) <= 1,
                    "Each tile trend reaches the side and bottom edges inside its border");
            }
        }

        T Part<T>(string name)
            where T : class => (T)page.FindName(name);

        T PickerPart<T>(string name)
            where T : class => (T)typeof(RangePicker).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(picker)!;

        void InvokePickerAction(string name, object sender) =>
            typeof(RangePicker).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(
                picker, [sender, new RoutedEventArgs()]);

        async Task<double> VerifyReportsAsync(int days)
        {
            tabs.SelectedItem = overview;
            var lineData = trend.Data!;
            var total = lineData.Series[0].Points.Sum(point => point.Y!.Value);
            Assert(
                lineData.IsTimeBased
                && lineData.Series.All(series => series.Points.Count == days)
                && lineData.Series[0].Points.Select(point => point.Timestamp)
                    .SequenceEqual(lineData.Series[1].Points.Select(point => point.Timestamp)),
                "The trend aligns the selected and comparison periods by day");

            tabs.SelectedItem = acquisition;
            await WaitForAsync(() => channels.ActualWidth > 0);
            Assert(
                channels.Data!.Series[0].Values.Sum() == total
                && channels.Data.Series[1].Values.Sum() == lineData.Series[1].Points.Sum(point => point.Y!.Value),
                "Channel totals agree with both periods in the overview");

            tabs.SelectedItem = purchase;
            await WaitForAsync(() => checkout.ActualWidth > 0);
            Assert(
                checkout.Data!.Stages[0].Value == total
                && checkout.Data.Series.All(series => series.Values.Zip(series.Values.Skip(1)).All(pair => pair.First >= pair.Second)),
                "Checkout reconciles to the overview and each stage retains only continuing sessions");

            tabs.SelectedItem = engagement;
            await WaitForAsync(() => hours.ActualWidth > 0);
            var averageWeek = 0d;
            for (var row = 0; row < hours.Data!.RowCount; row++)
            {
                for (var column = 0; column < hours.Data.ColumnCount; column++)
                {
                    averageWeek += hours.Data[row, column]!.Value.Value;
                }
            }

            Assert(averageWeek * (days / 7) == total, "The weekday activity heatmap reconciles to the overview");
            tabs.SelectedItem = overview;
            return total;
        }
    }


    private static Line[] GetReferenceLines(Canvas plot) =>
        plot.Children.OfType<Line>().Where(line => line.Clip is RectangleGeometry).ToArray();

    private static async Task WaitForLowPriorityAsync(DependencyObject target)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!target.DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => completion.TrySetResult()))
        {
            throw new InvalidOperationException("The dispatcher stopped before processing queued UI work.");
        }

        await completion.Task.WaitAsync(TimeSpan.FromSeconds(15));
    }

    private static void VerifyReferenceLineOptions()
    {
        var references = new[] { new ChartReferenceLine(80, "Budget") };
        var bands = new[] { new ChartReferenceBand(10, 30) };
        var axis = new ChartAxisOptions { ReferenceLines = references };
        var marks = new ChartAxisReferences(references, bands);
        references[0] = new ChartReferenceLine(20);
        bands[0] = new ChartReferenceBand(40, 60);
        Assert(
            marks.Lines.Single().Value == 80 && marks.Bands is [{ Start.Value: 10, End.Value: 30 }],
            "A bindable axis reference snapshot copies the source collections");
        Throws<ArgumentException>(() => new ChartAxisReferences((ChartReferenceLine[])[null!]), "Null axis reference lines are rejected");
        Throws<ArgumentException>(
            () => new ChartAxisReferences(bands: (ChartReferenceBand[])[null!]), "Null axis reference bands are rejected");
        Assert(
            axis.ReferenceLines.Single() is { Value: 80, Label: "Budget", Pen: null, StrokeThickness: 1 },
            "Reference lines are copied into axis options with a dashed stroke by default");
        Throws<ArgumentOutOfRangeException>(() => new ChartReferenceLine(double.NaN), "Reference coordinates must be finite");
        Throws<ArgumentOutOfRangeException>(
            () => new ChartReferenceLine(80) { StrokeThickness = 0 }, "Reference stroke thickness must be positive");
    }

    private static Canvas? GetMilestoneLayer(Canvas plot) =>
        plot.Children.OfType<Canvas>().SingleOrDefault(layer => layer.Name == "MilestoneLayer");

    private static void VerifyMilestoneContracts()
    {
        var timestamp = new DateTimeOffset(2026, 1, 12, 10, 15, 0, TimeSpan.FromHours(1));
        var source = new[] { new ChartMilestone(timestamp, "Firmware rollout") };
        var milestones = new ChartMilestones(source);
        source[0] = new ChartMilestone(0, "Replacement");
        Assert(
            milestones.Items.Single() is { X: null, Y: null, Timestamp: { } utc, Label: "Firmware rollout" }
            && utc.Offset == TimeSpan.Zero
            && utc.Hour == 9, "Milestone snapshots copy the supplied marks and normalize timestamp coordinates to UTC");
        Throws<ArgumentOutOfRangeException>(() => new ChartMilestone(double.NaN, "Invalid"), "A numeric milestone X must be finite");
        Throws<ArgumentOutOfRangeException>(
            () => new ChartMilestone(1, "Invalid", double.PositiveInfinity), "A numeric milestone Y must be finite when supplied");
    }

    private static async Task VerifyDataLabelsAsync(Control[] controls)
    {
        VerifyEmbeddedExample(controls, "Labels");
        var chart = controls.OfType<ScatterChart>().Single(item => item.Name == "RegionalLatency");
        var modes = controls.OfType<ComboBox>().Single(box => box.Name == "LabelModeBox");
        var positions = controls.OfType<ComboBox>().Single(box => box.Name == "LabelPositionBox");
        var canvas = Descendants(chart).OfType<Canvas>().Single(item => item.Name == "PART_Plot");

        TextBlock? Find(string text) => canvas.Children.OfType<TextBlock>()
            .FirstOrDefault(item => Canvas.GetZIndex(item) == 3 && item.Text == text);

        const string combined = "Berlin\n40 ms";
        await WaitForAsync(() => Find(combined) is not null);
        Assert(
            modes.Items.Count == 4
            && positions.Items.Count == 6
            && chart.DataLabel is
            {
                Mode: ChartLabelMode.LabelAndValue, Position: ChartLabelPosition.Auto, FontSize: 13,
                ContrastMode: ChartLabelContrastMode.Auto
            }, "ChartLabel starts with automatic placement and both lines of text");
        var slider = controls.OfType<Slider>().Single(item => item.Name == "LatencyLimitSlider");
        Assert(
            chart.YAxisDefinition is { Maximum: 100, BoundsMode: ChartAxisBoundsMode.Exact } && Find("Prague\n62 ms !") is not null,
            "The sample uses a bound axis and only flags slow readings");
        slider.Value = 140;
        await WaitForAsync(() => chart.YAxisDefinition?.Maximum == 140);
        slider.Value = 100;
        await WaitForAsync(() => chart.YAxisDefinition?.Maximum == 100);
        var original = chart.DataLabel!.Formatter;
        chart.DataLabel.Formatter = (point, text) =>
            point is { Kind: ChartDataPointKind.ScatterPoint, Index: 2, Context.X: 48 } ? text + "*" : null;
        await WaitForAsync(() => Find(combined + "*") is not null && Find("Prague\n62 ms") is not null);
        chart.DataLabel.Formatter = original;
        await WaitForAsync(() => Find(combined) is not null);
        modes.SelectedIndex = (int)ChartLabelMode.Label;
        await WaitForAsync(() => Find("Berlin") is not null && Find(combined) is null);
        var above = Canvas.GetTop(Find("Berlin")!);
        positions.SelectedIndex = 2;
        await WaitForAsync(() => chart.DataLabel?.Position == ChartLabelPosition.Below && Canvas.GetTop(Find("Berlin")!) > above);
        positions.SelectedIndex = 4;
        await WaitForAsync(() => chart.DataLabel?.Position == ChartLabelPosition.Left);
        var left = Canvas.GetLeft(Find("Berlin")!);
        positions.SelectedIndex = 5;
        await WaitForAsync(() => chart.DataLabel?.Position == ChartLabelPosition.Right && Canvas.GetLeft(Find("Berlin")!) > left);
        positions.SelectedIndex = 3;
        modes.SelectedIndex = (int)ChartLabelMode.Value;
        await WaitForAsync(() => chart.DataLabel?.Position == ChartLabelPosition.Center && Find("40 ms") is not null);
        modes.SelectedIndex = (int)ChartLabelMode.None;
        await WaitForAsync(() => Find("40 ms") is null);
        positions.SelectedIndex = 0;
        modes.SelectedIndex = (int)ChartLabelMode.LabelAndValue;
        await WaitForAsync(() => Find(combined) is { IsHitTestVisible: false });
        Assert(chart.Data is null && chart.Series.Count == 1, "The sidebar moves and hides inline labels without replacing the data");
    }

    private static async Task VerifyScatterChartGalleryAsync(Control[] controls)
    {
        await VerifyDataLabelsAsync(controls);
        VerifyEmbeddedExample(controls, "Inline");
        var inline = controls.OfType<ScatterChart>().Single(view => view.Name == "LatencyChart");
        var latency = controls.OfType<Slider>().Single(view => view.Name == "RetryLatency");
        var size = controls.OfType<Slider>().Single(view => view.Name == "CachedSize");
        var inlinePlot = Descendants(inline).OfType<Canvas>().Single(canvas => canvas.Name == "PART_Plot");
        Assert(
            inline.Viewport == new ScatterChartViewport(0, 140, 0, 180) && inline.VisibleViewport == inline.Viewport,
            "The scatter example loads both axis ranges from XAML");
        Assert(
            inline.YAxisDefinition is
            {
                References: null,
                ReferenceItems:
                [
                    ReferenceBandItem { Start: 80, End: 180, Fill: LinearGradientBrush { GradientStops.Count: 3 } },
                    ReferenceLineItem { Value: 80 }
                ]
            }
            && GetReferenceLines(inlinePlot) is [{ IsHitTestVisible: false }]
            && inlinePlot.Children.OfType<TextBlock>().Any(label => label.Text == "Over budget" && !label.IsHitTestVisible),
            "The scatter example draws a budget line and band on the same axis without blocking point selection");

        bool HasRadius(double radius) => inlinePlot.Children.OfType<ChartPath>().Any(path =>
            path.Data is GeometryGroup group && group.Children.OfType<EllipseGeometry>().Count(ellipse => ellipse.RadiusX == radius) == 8);

        Assert(
            inline.Data is null
            && inline.Series.Count == 2
            && HasRadius(5)
            && ChartSelection.TrySelectPoint(inline, "uncached", "retry")
            && ChartSelection.GetSelectedPoint(inline)?.Context.Value == 108,
            "The scatter sample plots two inline series with a bound retry point");
        latency.Value = 49;
        size.Value = 16;
        await WaitForAsync(() => ChartSelection.GetSelectedPoint(inline)?.Context.Value == 49 && HasRadius(8));
        Assert(
            inline.Series[1].Points[^1].Marker?.Shape == ChartMarkerShape.Triangle
            && inline.Series[1].Marker?.Shape == ChartMarkerShape.Diamond
            && inline.VisibleViewport == inline.Viewport
            && inline.Series[0].MarkerSize == 16, "Compiled bindings update scatter coordinates and series styling independently");
        ChartSelection.Clear(inline);
        latency.Value = 108;
        size.Value = 10;
        await WaitForAsync(() => HasRadius(5));

        var chart = controls.OfType<ScatterChart>().Single(item => item.Name == "Requests");
        var drag = controls.OfType<ComboBox>().Single(box => box.Name == "DragBox");
        var options = controls.OfType<ChartSampleOptions>().Single(item => item.Target == chart);
        var mode = (ComboBox)options.FindName("SelectionModeBox");
        Assert(
            chart.DragMode == ScatterChartDragMode.Select
            && ChartSelection.GetMode(chart) == ListViewSelectionMode.Extended
            && ChartSelection.GetUnit(chart) == ChartSelectionUnit.DataPoint
            && (ChartSelection.GetSelectionEffect(chart) & ChartSelectionEffect.Outline) != 0,
            "The scatter gallery opens with visible rectangle selection");
        var grid = (ComboBox)options.FindName("GridVisibilityBox");
        var previousGrid = chart.GridLineVisibility;
        grid.SelectedIndex = (int)ChartGridLineVisibility.Collapsed;
        Assert(chart.GridLineVisibility == ChartGridLineVisibility.Collapsed, "The Gallery grid picker can hide the scatter grid");
        grid.SelectedIndex = (int)previousGrid;
        var pointOutline = (ToggleSwitch)options.FindName("SelectionOutlineSwitch");
        pointOutline.IsOn = false;
        Assert(
            ChartSelection.GetSelectionEffect(chart) == ChartSelectionEffect.None
            && ((ComboBox)options.FindName("SelectionEffectBox")).Visibility == Visibility.Collapsed,
            "The point outline switch controls the complete point indicator");
        pointOutline.IsOn = true;
        var toggleSeries = (ToggleSwitch)options.FindName("LegendToggleSwitch");
        toggleSeries.IsOn = true;
        ChartSeriesVisibility.SetVisible(chart, 0, false);
        toggleSeries.IsOn = false;
        Assert(ChartSeriesVisibility.IsVisible(chart, 0), "Disabling legend toggling restores hidden series");
        mode.SelectedIndex = 1;
        Assert(drag.SelectedIndex == 0 && chart.DragMode == ScatterChartDragMode.None, "Single selection disables rectangle selection");
        drag.SelectedIndex = 1;
        Assert(chart.DragMode == ScatterChartDragMode.Zoom, "Scatter drag can switch to zoom");
        var zoom = controls.OfType<Button>().Single(item => item.Name == "ZoomInButton");
        var pan = controls.OfType<Button>().Single(item => item.Name == "PanRightButton");
        Assert(!pan.IsEnabled, "Scatter pan starts disabled while the plot fits");
        ((IInvokeProvider)FrameworkElementAutomationPeer.CreatePeerForElement(zoom)!.GetPattern(PatternInterface.Invoke)!).Invoke();
        await WaitForAsync(() => chart.VisibleViewport is not null && pan.IsEnabled);
        var left = chart.VisibleViewport!.MinimumX;
        ((IInvokeProvider)FrameworkElementAutomationPeer.CreatePeerForElement(pan)!.GetPattern(PatternInterface.Invoke)!).Invoke();
        await WaitForAsync(() => chart.VisibleViewport?.MinimumX > left);
        chart.ResetViewport();
        Assert(!pan.IsEnabled && chart.Viewport is null, "Scatter sidebar navigation leaves the requested viewport unchanged");
        drag.SelectedIndex = 2;
        Assert(
            ChartSelection.TrySelectPointsByIndex(chart, [(0, 0), (1, 0)]) && ChartSelection.GetSelectedItems(chart).Count == 2,
            "Choosing rectangle selection restores multi-point input");
        ChartSelection.Clear(chart);
        var subtle = controls.OfType<ScatterChart>().Single(item => item.Name == "SubtleRequests");
        var subtleLabels = Descendants(subtle).OfType<Canvas>().Single(canvas => canvas.Name == "PART_Plot").Children.OfType<TextBlock>()
            .ToArray();
        Assert(
            ReferenceEquals(subtle.Data, chart.Data)
            && subtle.GridLineVisibility == ChartGridLineVisibility.Collapsed
            && ChartAxisAppearance.GetPresentation(subtle) == ChartAxisPresentation.Subtle
            && subtleLabels.Length > 0
            && subtleLabels.All(label => label.Opacity < 1),
            "The compact scatter sample shares the data and opens with subtle axes and no gridlines");
        var slider = controls.OfType<Slider>().Single(control => control.Name == "MarkerSizeSlider");
        var plot = Descendants(chart).OfType<Canvas>().Single(canvas => canvas.Name == "PART_Plot");
        var data = chart.Data;
        var originalX = chart.XAxisDefinition;
        var originalY = chart.YAxisDefinition;
        var references = GetReferenceLines(plot);
        Assert(
            references is [{ IsHitTestVisible: false } horizontal, { IsHitTestVisible: false } vertical]
            && originalY?.References?.Lines.Single().Pen?.DashStyle == ChartDashStyle.Dashed
            && Near(horizontal.Y1, horizontal.Y2)
            && Near(vertical.X1, vertical.X2)
            && plot.Children.OfType<TextBlock>().Any(label => label.Text == "64 KB target"),
            "Scatter renders a horizontal budget and vertical target over the plot without taking pointer input");
        var geometries = plot.Children.OfType<ChartPath>().Select(path => (GeometryGroup)path.Data).ToArray();
        var cached = geometries[0].Children.OfType<EllipseGeometry>().ToArray();
        Assert(
            data?.Series.Count == 2
            && geometries.Length == 2
            && geometries.All(group => group.Children.Count == 11)
            && Near(cached[0].Center.X, cached[3].Center.X)
            && cached[0].Center.Y < cached[3].Center.Y, "Scatter draws independent markers for repeated X values in both series");
        var milestoneLayer = GetMilestoneLayer(plot)!;
        var coldStart = milestoneLayer.Children.OfType<Polygon>().Single();
        var coldStartPoint = ((EllipseGeometry)geometries[1].Children[3]).Center;
        Assert(
            !milestoneLayer.IsHitTestVisible
            && coldStart.Fill is null
            && Near(Canvas.GetLeft(milestoneLayer) + Canvas.GetLeft(coldStart) + coldStart.Points[0].X, coldStartPoint.X)
            && Near(Canvas.GetTop(milestoneLayer) + Canvas.GetTop(coldStart) + coldStart.Points[1].Y, coldStartPoint.Y)
            && milestoneLayer.Children.OfType<TextBlock>().Single().Text == "Cold start",
            "Scatter outlines the annotated data point without taking input from the inspector");
        var labels = plot.Children.OfType<TextBlock>().Select(label => label.Text).ToArray();
        Assert(
            labels.Any(text => text.EndsWith(" KB", StringComparison.Ordinal))
            && labels.Any(text => text.EndsWith(" ms", StringComparison.Ordinal)), "Scatter axes format both numeric dimensions");

        slider.Value = 12;
        await WaitForAsync(() => chart.MarkerSize == 12);
        Assert(
            plot.Children.OfType<ChartPath>().SelectMany(path => ((GeometryGroup)path.Data).Children.OfType<EllipseGeometry>())
                .All(marker => marker.RadiusX == 6 && marker.RadiusY == 6), "The bound marker size updates both scatter series");
        var source = new ScatterChart
        {
            XAxis = new ChartAxisOptions(12, 100, "0' ticks'")
            {
                ReferenceLines = (ChartReferenceLine[])
                    [new(64) { Pen = new ChartPen { DashStyle = ChartDashStyle.Solid }, StrokeThickness = 2 }, new(101)],
            },
        };
        chart.XAxisDefinition = null;
        chart.YAxisDefinition = null;
        BindTo(chart, ScatterChart.XAxisProperty, source, nameof(ScatterChart.XAxis));
        chart.YAxis = new ChartAxisOptions(showLabels: false, showGridLines: false);
        await WaitForAsync(() => chart.XAxis?.Minimum == 12);
        var clipped = plot.Children.OfType<ChartPath>().Sum(path => ((GeometryGroup)path.Data).Children.Count);
        var fixedLabels = plot.Children.OfType<TextBlock>().Select(label => label.Text).ToArray();
        Assert(
            clipped == 14 && fixedLabels.Contains("12 ticks") && fixedLabels.All(text => text.EndsWith(" ticks", StringComparison.Ordinal)),
            "Bound scatter axes crop points and can independently format or hide labels");
        Assert(
            GetReferenceLines(plot) is [{ StrokeThickness: 2 } solid]
            && solid.StrokeDashArray is null or { Count: 0 }
            && solid.Clip is RectangleGeometry clip
            && Near(solid.X1, clip.Rect.Left + clip.Rect.Width * (64 - 12) / (100 - 12)),
            "Scatter uses the fixed axis for bound reference lines and omits out-of-range values");
        chart.ClearValue(ScatterChart.XAxisProperty);
        chart.ClearValue(ScatterChart.YAxisProperty);
        chart.XAxisDefinition = originalX;
        chart.YAxisDefinition = originalY;
        chart.Data = null;
        Assert(!plot.Children.OfType<ChartPath>().Any(), "Clearing scatter data removes the marks");
        chart.Data = data;
        slider.Value = 8;
    }

    private static async Task VerifyBindableMetersAsync()
    {
        var color = Color.FromArgb(255, 0, 120, 212);
        var ring = new DoughnutGraph();
        ring.AddSeries("Streaming", color);
        Task.Run(() => ring.SetValues(40)).GetAwaiter().GetResult();
        var ringSource = new DoughnutGraph { Data = new DoughnutGraphData([new("Bound", color)], [17]) };
        BindTo(ring, DoughnutGraph.DataProperty, ringSource, nameof(DoughnutGraph.Data));
        await WaitForAsync(() => ring.Series.FirstOrDefault()?.Name == "Bound");
        await Task.Delay(30);
        var raw = (double[])typeof(DoughnutGraph).GetField("_rawValues", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(ring)!;
        Assert(raw.SequenceEqual([17d]), "A queued producer value cannot overwrite a bound doughnut snapshot");
        ringSource.Data = null;
        await WaitForAsync(() => ring.Series.Count == 0);
        ring.AddSeries("Streaming again", color);
        ring.SetValues(30);
        Assert(ring.Series.Count == 1, "Clearing a bound doughnut restores imperative mode");

        var values = new[] { 26d };
        var usageSource = new VerticalUsageBar { Data = new VerticalUsageBarData([new("Storage", new SolidColorBrush(color))], values) };
        var usage = new VerticalUsageBar { Maximum = 100, Value = 20 };
        BindTo(usage, VerticalUsageBar.DataProperty, usageSource, nameof(VerticalUsageBar.Data));
        values[0] = 50;
        Assert(
            usage.Data?.Values[0] == 26 && usage.Series.Count == 1 && usage.Value == 20,
            "Bound usage bars snapshot their contributions without changing the range value");
        usageSource.Data = null;
        await WaitForAsync(() => usage.Series.Count == 0);
        Assert(usage.Value == 20, "Clearing stacked usage data reveals the single bound value");

        var gauge = new RadialGauge();
        var gaugeSource = new RadialGauge { BandsSource = [new(0, 1, color, "Normal")] };
        BindTo(gauge, RadialGauge.BandsSourceProperty, gaugeSource, nameof(RadialGauge.BandsSource));
        await WaitForAsync(() => gauge.Bands.Count == 1);
        gaugeSource.BandsSource = null;
        await WaitForAsync(() => gauge.Bands.Count == 0);
        Assert(gauge.BandsSource is null, "Gauge threshold bands can be bound, replaced and cleared");

        var graph = new LiveAreaGraph();
        var graphSource = new LiveAreaGraph { HistoryDuration = TimeSpan.FromSeconds(20), ValueRange = new(200, 400) };
        BindTo(graph, LiveAreaGraph.HistoryDurationProperty, graphSource, nameof(LiveAreaGraph.HistoryDuration));
        BindTo(graph, LiveAreaGraph.ValueRangeProperty, graphSource, nameof(LiveAreaGraph.ValueRange));
        BindTo(graph, LiveAreaGraph.IsPausedProperty, graphSource, nameof(LiveAreaGraph.IsPaused));
        graphSource.IsPaused = true;
        await WaitForAsync(() => graph.IsPaused && graph.HistoryDuration == TimeSpan.FromSeconds(20));
        Assert(graph.Minimum == 200 && graph.Maximum == 400, "Both live graph bounds update atomically through binding");
        graphSource.ValueRange = null;
        graphSource.IsPaused = false;
        await WaitForAsync(() => !graph.IsPaused && graph.Maximum == 100);
        Assert(graph.Minimum == 0, "Clearing a bound live range restores its defaults");

        BindTo(graph, LiveAreaGraph.SeriesSourceProperty, graphSource, nameof(LiveAreaGraph.SeriesSource));
        var definitions = new LiveGraphSeries[] { new("CPU", color, color), new("Memory", color, color) };
        graphSource.SeriesSource = new(definitions);
        definitions[0] = new("Replaced", color, color);
        await WaitForAsync(() => graph.Series.Count == 2);
        Assert(graph.Series[0].Name == "CPU", "A bound live series snapshot owns its column definitions");
        await Task.Run(() => graph.AppendSample(42, 68));
        var samples = LiveSamples(graph);
        Assert(samples.Count == 1, "A producer can append to bound live series");
        graphSource.SeriesSource = new(new("CPU", color, color, 3), new("Memory", color, color));
        await WaitForAsync(() => graph.Series[0].EdgeLineThickness == 3);
        Assert(samples.Count == 1, "Restyling the same live columns retains samples");
        graphSource.SeriesSource = new(new("Memory", color, color), new("CPU", color, color));
        await WaitForAsync(() => graph.Series[0].Name == "Memory");
        Assert(samples.Count == 0, "Changing live column order discards incompatible samples");
        graphSource.SeriesSource = null;
        await WaitForAsync(() => graph.Series.Count == 0);
        graph.AddSeries("Imperative", color, color);
        Assert(graph.Series.Count == 1, "Clearing a bound live schema restores imperative series setup");
    }

    private static void BindTo(FrameworkElement target, DependencyProperty property, object source, string path) =>
        target.SetBinding(property, new Binding { Source = source, Path = new PropertyPath(path), Mode = BindingMode.OneWay });

    private static void VerifyMatrixAndSpiderData()
    {
        var values = new double?[,] { { -4, null }, { 0, 7 } };
        var labels = new string?[] { "Start", "End" };
        var matrix = new HeatmapChartData(values, columnLabels: labels);
        values[0, 0] = 55;
        labels[0] = "Changed";
        Assert(
            matrix[0, 0]?.Value == -4 && matrix[0, 1] is null && matrix[1, 0]?.Value == 0 && matrix.ColumnLabels[0] == "Start",
            "Heatmap snapshots signed values, zero, missing cells and labels");
        Throws<ArgumentOutOfRangeException>(
            () => new HeatmapChartData(new double?[,] { { double.NaN } }), "Heatmap rejects nonfinite measurements");
        var low = Color.FromArgb(255, 0, 0, 0);
        var high = Color.FromArgb(255, 200, 100, 50);
        var stops = new HeatmapColorStop[] { new(0, low), new(4, high) };
        var stepped = new HeatmapColorScale(stops, interpolation: ChartColorInterpolationMode.Stepped);
        var nearest = new HeatmapColorScale(stops, ChartColorInterpolationMode.Nearest);
        Assert(
            nearest.GetColor(1.9) == low && nearest.GetColor(2) == high && nearest.GetColor(10) == high,
            "Nearest heatmap colors choose the higher stop at the midpoint");
        var linear = new HeatmapColorScale(stops);
        stops[0] = new(0, high);
        Assert(
            stepped.GetColor(0) == low && stepped.GetColor(3) == low && stepped.GetColor(4) == high && linear.GetColor(2).R == 100,
            "Heatmap colors interpolate or change at the configured threshold");

        var axes = new SpiderChartAxis[] { new("A"), new("B"), new("C", 0, 5) };
        var profile = new double?[] { 50, null, 3 };
        var data = new SpiderChartData(axes, [new("Profile", profile)]);
        profile[0] = 17;
        Assert(
            data.Series[0].Values.SequenceEqual((double?[])[50, null, 3]) && data.Axes[2].Maximum == 5,
            "Spider snapshots keep ordered axes, per-axis ranges, and gaps");
        Throws<ArgumentException>(
            () => new SpiderChartData(axes, [new("Incomplete shape", [1, 2])]), "Spider series must contain one entry per axis");
    }

    private static void VerifyChartPalettes()
    {
        var blue = Color.FromArgb(255, 0, 102, 180);
        var red = Color.FromArgb(255, 190, 50, 35);
        var light = new[] { blue };
        var dark = new[] { red };
        var custom = new ChartColorSet(light, dark);
        light[0] = red;
        dark[0] = blue;
        Assert(
            custom.GetColor(2, ElementTheme.Light) == blue && custom.GetColor(2, ElementTheme.Dark) == red,
            "A palette snapshots both variants and cycles by index");
        Assert(
            ChartPalette.Default.GetColor(0) == blue
            && ChartPalette.Default.GetColor(0, ElementTheme.Dark) == Color.FromArgb(255, 99, 174, 244),
            "The default palette preserves the original theme colors");
        foreach (var name in new[] { "Default", "Vivid", "Soft", "Earth", "Signal", "Prism", "Sunset", "Papaya", "Aurora" })
        {
            var palette = ChartColorSet.Parse(name.ToLowerInvariant());
            var count = palette.Count;
            Assert(count == (name == "Prism" ? 8 : 6), $"{name} exposes its complete base pass");
            foreach (var theme in new[] { ElementTheme.Light, ElementTheme.Dark })
            {
                var colors = theme == ElementTheme.Light ? palette.LightColors : palette.DarkColors;
                for (var index = 0; index < count; index++)
                {
                    var second = palette.GetColor(count + index, theme);
                    var third = palette.GetColor(2 * count + index, theme);
                    Assert(
                        palette.GetColor(index, theme) == colors[index]
                        && second != colors[index] && third != colors[index] && second != third
                        && palette.GetColor(3 * count + index, theme) == colors[index],
                        $"{name} {theme} slot {index} repeats after two distinct lightness variations");
                    if (palette.HasGradients)
                    {
                        var brush = (LinearGradientBrush)palette.CreateBrush(count + index, theme);
                        Assert(
                            brush.GradientStops[0].Color != brush.GradientStops[1].Color
                            && brush.GradientStops[theme == ElementTheme.Dark ? 0 : 1].Color == second,
                            $"{name} {theme} slot {index} keeps gradients and matching solid marks in sync");
                    }
                }
            }
        }

        var paired = ChartPalette.CreateGradient(custom, new ChartColorSet([red], [blue]));
        Assert(
            paired.HasGradients
            && !custom.HasGradients
            && paired.CreateBrush(1, ElementTheme.Dark, true) is LinearGradientBrush pair
            && pair.GradientStops[0].Color == red
            && pair.GradientStops[1].Color == blue
            && pair.EndPoint == new Point(1, 0), "Custom gradients pair exact theme stops and honor direction");
        var accent = ChartPalette.CreateGradientFromAccent(red, 6);
        Assert(
            accent.Count == 6
            && accent.HasGradients
            && accent.CreateBrush(0, ElementTheme.Light) is LinearGradientBrush generatedBrush
            && generatedBrush.GradientStops[1].Color == accent.GetColor(0)
            && accent.GetColor(0) != accent.GetColor(0, ElementTheme.Dark),
            "Generated gradients provide matching solid colors in both themes");
        Throws<ArgumentException>(() => ChartPalette.CreateGradient(custom, accent), "Gradient sets require matching counts");
        Throws<ArgumentException>(() => new ChartColorSet([blue], [red, blue]), "Theme variants require the same number of colors");
        Throws<ArgumentOutOfRangeException>(
            () => ChartPalette.CreateFromAccent(blue, 0), "Generating a palette requires at least one color");

        var generated = ChartPalette.CreateFromAccent(red, 8);
        var repeated = ChartPalette.CreateFromAccent(red, 8);
        Assert(
            generated.LightColors.SequenceEqual(repeated.LightColors)
            && generated.DarkColors.SequenceEqual(repeated.DarkColors)
            && generated.LightColors.Distinct().Count() == generated.Count
            && generated.DarkColors.Distinct().Count() == generated.Count
            && generated.LightColors[0] != generated.DarkColors[0]
            && generated.LightColors[0] != ChartPalette.CreateFromAccent(blue, 1).LightColors[0],
            "Accent generation produces stable, distinct theme variants from the requested hue");

        var neutral = Color.FromArgb(255, 128, 128, 128);
        var ramp = ChartPalette.CreateRamp(neutral, 5);
        Assert(
            ramp.LightColors.Zip(ramp.LightColors.Skip(1)).All(pair => pair.First.R > pair.Second.R)
            && ramp.DarkColors.Zip(ramp.DarkColors.Skip(1)).All(pair => pair.First.R < pair.Second.R),
            "Generated ramps increase intensity on both light and dark backgrounds");
        var thresholds = new[] { 0d, 1d, 3d, 5d, 8d };
        var scale = HeatmapColorScale.FromPalette(
            ChartPalette.ActivityGreen, thresholds, ElementTheme.Dark, interpolation: ChartColorInterpolationMode.Stepped);
        thresholds[2] = 2;
        Assert(
            scale.GetColor(2) == ChartPalette.ActivityGreen.DarkColors[1] && scale.GetColor(3) == ChartPalette.ActivityGreen.DarkColors[2],
            "The activity scale maps the requested thresholds to dark colors");
        Throws<ArgumentException>(
            () => HeatmapColorScale.FromPalette(ramp, [0, 1]), "A palette-based heatmap scale requires one stop per color");
        foreach (var palette in new[] { generated, accent, ramp, ChartPalette.Tide, ChartPalette.Balance, ChartPalette.ActivityGreen })
        {
            Assert(palette.GetColor(palette.Count) == palette.GetColor(0), "Generated and ordered colors repeat exactly");
        }

        VerifyThemedScales(scale);
        VerifyPaletteMap();
    }

    private static void VerifyThemedScales(HeatmapColorScale fixedScale)
    {
        var tide = ChartColorSet.Parse("tide");
        var sequential = HeatmapColorScale.Sequential(tide, 0, 120);
        var balance = ChartColorSet.Parse("BALANCE");
        var diverging = HeatmapColorScale.Diverging(balance, -8, 0, 24);
        var values = new double[] { 0, 1, 3, 5, 8 };
        var bands = HeatmapColorScale.FromThemedPalette(ChartPalette.ActivityGreen, values, ChartColorInterpolationMode.Stepped);
        values[2] = 2;
        Assert(
            fixedScale.ForTheme(ElementTheme.Light) == fixedScale
            && sequential.Stops.Select(stop => stop.Value).SequenceEqual(new[] { 0d, 20, 40, 60, 80, 100, 120 })
            && diverging.Stops.Select(stop => stop.Value).SequenceEqual(new[] { -8d, -4, 0, 12, 24 }),
            "Themed factories space stops on each side of the midpoint and preserve fixed scales");
        foreach (var theme in new[] { ElementTheme.Light, ElementTheme.Dark })
        {
            var steps = bands.ForTheme(theme);
            Assert(
                sequential.ForTheme(theme).GetColor(60) == tide.GetColor(3, theme)
                && diverging.ForTheme(theme).GetColor(0) == balance.GetColor(2, theme)
                && steps.GetColor(-1) == ChartPalette.ActivityGreen.GetColor(0, theme)
                && steps.GetColor(2) == ChartPalette.ActivityGreen.GetColor(1, theme)
                && steps.GetColor(3) == ChartPalette.ActivityGreen.GetColor(2, theme)
                && steps.GetColor(10) == ChartPalette.ActivityGreen.GetColor(4, theme),
                $"{theme} scales use their own midpoint and copy stepped thresholds");
        }

        Throws<ArgumentException>(() => HeatmapColorScale.Sequential(tide, 1, 1), "Empty ranges are invalid");
        Throws<ArgumentException>(() => HeatmapColorScale.Sequential(tide, 0, double.NaN), "Scale endpoints must be finite");
        Throws<ArgumentException>(() => HeatmapColorScale.Diverging(balance, 0, 1, 1), "The midpoint must be inside the range");
        Throws<ArgumentException>(() => HeatmapColorScale.Diverging(ChartPalette.Signal, 0, 1, 2), "Diverging scales need a middle color");
    }

    private static void VerifyPaletteMap()
    {
        var keys = new[] { "web", "Mobile" };
        var map = new ChartPaletteMap(keys);
        keys[1] = "changed";
        Assert(
            map.TryGetIndex("Mobile", out var index) && index == 1
            && !map.TryGetIndex("mobile", out _) && !map.TryGetIndex(null, out _) && !map.TryGetIndex("changed", out _),
            "Palette keys use an ordinal snapshot");
        Throws<ArgumentException>(() => new ChartPaletteMap(["web", "web"]), "Color keys cannot repeat");
        Throws<ArgumentException>(() => new ChartPaletteMap([" "]), "Color keys cannot be blank");
        var chart = new BarChart { PaletteMap = map };
        ChartPalette.SetCycleMode(chart, ChartPaletteCycleMode.Repeat);
        Assert(ChartPalette.GetMap(chart) == map && chart.PaletteCycleMode == ChartPaletteCycleMode.Repeat,
            "Direct and attached palette settings stay synchronized");
        ChartPalette.SetMap(chart, null);
        chart.PaletteCycleMode = ChartPaletteCycleMode.Adaptive;
        Assert(chart.PaletteMap is null && ChartPalette.GetCycleMode(chart) == ChartPaletteCycleMode.Adaptive,
            "Clearing a palette map restores source order");
    }

    private static async Task VerifySpiderGalleryAsync(Control[] controls)
    {
        VerifyEmbeddedExample(controls, "Activity");
        var activity = controls.OfType<SpiderChart>().Single(item => item.Name == "ActivityChart");
        var activityPlot = Descendants(activity).OfType<Canvas>().Single(item => item.Name == "PART_Plot");
        Assert(
            activity is
            {
                ShowLegend: false, FillMode: ChartFillMode.Filled,
                AxisDefinition: { GridLineVisibility: ChartGridLineVisibility.Collapsed, LabelVisibility: Visibility.Collapsed }
            }
            && activity.Data!.Axes.Select(axis => axis.Name).SequenceEqual(new[] { "Code review", "Issues", "Pull requests", "Commits" })
            && activity.Data.Axes.Select(axis => axis.Maximum).Distinct().Count() == 1
            && activity.Data.Series.Single().Values.Sum() == 200,
            "The activity chart compares four types of contributions on a shared scale without grid rings");
        var card = controls.OfType<ExampleCard>().Single(item => item.Name == "ActivityExample");
        var labels = Descendants(card).OfType<TextBlock>().Select(text => text.Text).ToArray();
        Assert(
            labels.Contains($"Commits\n{0.4:0%}")
            && labels.Contains($"Code review\n{0.26:0%}")
            && labels.Contains($"Issues\n{0.12:0%}")
            && labels.Contains($"Pull requests\n{0.22:0%}"), "The activity labels show each share of the total contribution count");
        Assert(
            ReadChartContext(activity, new Point(activityPlot.ActualWidth / 4, activityPlot.ActualHeight / 2)) is
                [{ Category: "Commits", Value: 80 }], "Inspecting the left spoke returns the contribution count");
        Assert(
            ReadChartPoints(activity, new Point(activityPlot.ActualWidth / 4, activityPlot.ActualHeight / 2)) is
                [{ Kind: ChartDataPointKind.SpiderValue, CategoryIndex: not null, SeriesIndex: 0 }],
            "A series-only chart exposes the inspected axis and series independently of selection");

        var chart = controls.OfType<SpiderChart>().Single(item => item.Name == "ComparisonChart");
        var plot = Descendants(chart).OfType<Canvas>().Single(canvas => canvas.Name == "PART_Plot");
        var toggle = controls.OfType<ToggleSwitch>().Single(control => control.Name == "FillToggle");
        Assert(
            chart.Data?.Axes.Count == 6
            && plot.Children.OfType<TextBlock>().Count() == 6
            && plot.Children.OfType<ChartPath>().Count(path => path.Data is PathGeometry && path.Fill is not null) == 2,
            "Spider renders the two filled profiles and six spoke labels");
        toggle.IsOn = false;
        await WaitForAsync(() => chart.FillMode == ChartFillMode.OutlineOnly);
        Assert(
            !plot.Children.OfType<ChartPath>().Any(path => path.Data is PathGeometry && path.Fill is not null),
            "The bound Spider fill switch clears polygon fills");
        var original = chart.Data!;
        var pen = new ChartPen
        {
            Brush = ChartBrush.FromPalette(0, ChartPalette.Sunset), DashStyle = ChartDashStyle.DashDot, Thickness = 3
        };
        var source = new SpiderChart
        {
            Data = new SpiderChartData(
                original.Axes.ToArray(), [
                    new("Gap", [15, null, 5, 6, 3, 2])
                    {
                        Pen = pen,
                        Marker = new ChartMarker { Shape = ChartMarkerShape.Square, Size = 12 },
                        Appearance = new ChartAppearance { OutlinePen = pen with { DashStyle = ChartDashStyle.Dotted, Thickness = 1 } },
                    },
                ]),
        };
        toggle.IsOn = true;
        BindTo(chart, SpiderChart.DataProperty, source, nameof(SpiderChart.Data));
        await WaitForAsync(() => chart.FillMode == ChartFillMode.Filled && chart.Data?.Series.Count == 1);
        var gaps = plot.Children.OfType<ChartPath>().Where(path => path.Data is PathGeometry).Last();
        Assert(
            gaps.Fill is null && ((PathGeometry)gaps.Data).Figures.Count == 4,
            "Replacing bound Spider data leaves a gap on both sides of a missing measurement");
        var markers = plot.Children.OfType<ChartPath>().Single(path => path.Data is GeometryGroup);
        Assert(
            ((GeometryGroup)markers.Data).Children.All(item => item is RectangleGeometry square && square.Rect.Width == 12),
            "Spider marker geometry follows the series marker and skips missing values");
        Assert(
            gaps.Stroke is LinearGradientBrush
            && markers.Stroke is LinearGradientBrush
            && gaps.StrokeThickness == 3
            && gaps.StrokeDashArray.SequenceEqual(pen.DashStyle.Dashes)
            && markers.StrokeThickness == 1
            && markers.StrokeDashArray.SequenceEqual(ChartDashStyle.Dotted.Dashes),
            "Spider profiles and marker outlines use independent pens");
        source.Data = null;
        await WaitForAsync(() => chart.Data is null);
        Assert(plot.Children.Count == 0, "Clearing bound Spider data clears the plot");
    }

    private static async Task VerifyHeatmapGalleryAsync(Control[] controls)
    {
        var temperature = controls.OfType<HeatmapChart>().Single(item => item.Name == "Temperature");
        Assert(
            temperature is { ShowLegend: true, ColorScale: { Interpolation: ChartColorInterpolationMode.Linear, Stops.Count: 7 } scale }
            && scale.GetColor(-12).B > scale.GetColor(-12).R
            && scale.GetColor(36).R > scale.GetColor(36).B
            && scale.GetColor(0) != scale.GetColor(-4)
            && scale.GetColor(0) != scale.GetColor(4), "Temperature colors interpolate from cold blue to hot red");
        Assert(
            ChartSelection.GetUnit(temperature) == ChartSelectionUnit.DataPoint
            && (ChartSelection.GetSelectionEffect(temperature) & ChartSelectionEffect.Outline) != 0
            && ChartSelection.TrySelectPoint(temperature, 5, 6)
            && ChartSelection.GetSelectedPoint(temperature)?.Context.Value == 36,
            "The temperature sample keeps the selected cell outlined");
        ChartSelection.Clear(temperature);
        var chart = controls.OfType<HeatmapChart>().Single(item => item.Name == "Calendar");
        var matrix = controls.OfType<HeatmapChart>().Single(item => item.Name == "Latency");
        var options = controls.OfType<ChartSampleOptions>().Single(item => ReferenceEquals(item.Target, matrix));
        var alignment = (ComboBox)options.FindName("LegendAlignmentBox");
        var originalAlignment = alignment.SelectedIndex;
        alignment.SelectedIndex = 2;
        Assert(
            alignment.Visibility == Visibility.Visible && ChartLegend.GetAlignment(matrix) == HorizontalAlignment.Right,
            "The heatmap exposes its color key alignment in the gallery");
        alignment.SelectedIndex = originalAlignment;
        var tiles = controls.OfType<HeatmapChart>().Single(item => item.Name == "LatencyTiles");
        Assert(
            ReferenceEquals(tiles.Data, matrix.Data)
            && tiles.ShowLegend
            && ChartAxisAppearance.GetPresentation(tiles) == ChartAxisPresentation.Hidden,
            "The latency tiles share the data and retain their color scale with axis labels hidden");
        await VerifyHeatmapLabelsAsync(controls, tiles);
        var data = chart.Data!;
        var dates = new List<DateTimeOffset>();
        for (var column = 0; column < data.ColumnCount; column++)
        {
            for (var row = 0; row < data.RowCount; row++)
            {
                if (data[row, column]?.Timestamp is { } time)
                {
                    dates.Add(time);
                }
            }
        }

        Assert(
            data.RowCount == 7 && data.ColumnCount is 52 or 53 && dates.Count == 365 && dates[^1] - dates[0] == TimeSpan.FromDays(364),
            "The contribution heatmap maps 365 days into week columns");
        var plot = Descendants(chart).OfType<Canvas>().Single(canvas => canvas.Name == "PART_Plot");
        var surface = plot.Children.OfType<CanvasControl>().Single();
        await WaitForDrawAsync(surface);
        Assert(
            plot.Children.Count < 25 && chart.ColorScale is { Interpolation: ChartColorInterpolationMode.Stepped },
            "A continuous surface draws the calendar cells with few XAML visuals");
        var presenter = typeof(HeatmapChart).GetField("_presenter", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(chart)!;
        var move = presenter.GetType().GetMethod("Move", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var read = presenter.GetType().GetMethod("ReadContext", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var index = 2 * data.ColumnCount + 20;
        var nextRow = (int)move.Invoke(presenter, [index, Windows.System.VirtualKey.Down])!;
        var nextWeek = (int)move.Invoke(presenter, [index, Windows.System.VirtualKey.Right])!;
        var cellPoint = ((ChartDataPoint[])read.Invoke(presenter, [index])!).Single();
        Assert(
            cellPoint is { Kind: ChartDataPointKind.HeatmapCell, RowIndex: 2, ColumnIndex: 20 },
            "Calendar inspection exposes typed cell coordinates");
        var context = cellPoint.Context;
        Assert(
            nextRow == index + data.ColumnCount
            && nextWeek == index + 1
            && context.Timestamp == data[2, 20]?.Timestamp
            && context.Value == data[2, 20]?.Value, "Calendar navigation moves across days and weeks and exposes the raw date and value");
        var source = new HeatmapChart { Data = new HeatmapChartData(new double?[,] { { 0, null, 6 }, { 3, 4, 5 } }) };
        BindTo(chart, HeatmapChart.DataProperty, source, nameof(HeatmapChart.Data));
        await WaitForAsync(() => chart.Data?.ColumnCount == 3);
        Assert(
            (int)move.Invoke(presenter, [0, Windows.System.VirtualKey.Right])! == 2,
            "Heatmap keyboard navigation skips missing cells within a row");
        VerifyOpenHeatmapReadoutRefreshes(presenter);
        source.Data = null;
        await WaitForAsync(() => chart.Data is null);
        Assert(plot.Children.Count == 2, "Clearing a bound Heatmap leaves its blank surface and hidden selection");
    }

    private static async Task VerifyHeatmapLabelsAsync(Control[] controls, HeatmapChart tiles)
    {
        VerifyEmbeddedExample(controls, "Labels");
        var card = controls.OfType<ExampleCard>().Single(item => item.Name == "LabelsExample");
        var picker = (ComboBox)card.SampleControls!;
        var chart = controls.OfType<HeatmapChart>().Single(item => item.Name == "ServerLoad");
        var plot = Descendants(chart).OfType<Canvas>().Single(item => item.Name == "PART_Plot");
        var surface = plot.Children.OfType<CanvasControl>().Single();
        Assert(
            tiles.DataLabel is null
            && picker.Items.Count == 4
            && picker.SelectedIndex == 3
            && chart.DataLabel?.Mode == ChartLabelMode.LabelAndValue
            && chart.ValueFormat == "0'%'",
            "The heatmap sidebar starts with both labels and values while existing charts have no cell text");
        foreach (var mode in Enum.GetValues<ChartLabelMode>())
        {
            picker.SelectedIndex = (int)mode;
            await WaitForAsync(() => chart.DataLabel?.Mode == mode);
            Assert(
                surface.IsLoaded
                && plot.Children.Count == 2
                && chart.TrySelectPoint(2, 3)
                && chart.SelectedPoint?.Context is { Label: "C04", Value: 0 },
                $"Heatmap {mode} preserves cell inspection and draws without per-cell XAML");
            chart.ClearSelection();
        }

        VerifyHeatmapLabelPixels(tiles);
    }

    private static void VerifyHeatmapLabelPixels(HeatmapChart chart)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var presenter = typeof(HeatmapChart).GetField("_presenter", flags)!.GetValue(chart)!;
        var draw = presenter.GetType().GetMethod("DrawCells", flags)!;
        var plot = Descendants(chart).OfType<Canvas>().Single(item => item.Name == "PART_Plot");
        var width = (int)Math.Ceiling(plot.ActualWidth);
        var height = (int)Math.Ceiling(plot.ActualHeight);
        using var target = new CanvasRenderTarget(CanvasDevice.GetSharedDevice(), width, height, 96);
        var original = chart.Data;
        var format = chart.ValueFormat;
        var options = new ChartLabel();
        try
        {
            chart.Data = new HeatmapChartData(new HeatmapChartCell?[,] { { new(0, "A"), new(99, "B"), new(5), null }, });
            chart.ValueFormat = "0";
            chart.DataLabel = options;
            var empty = Render(ChartLabelMode.None);
            var labels = Render(ChartLabelMode.Label);
            var values = Render(ChartLabelMode.Value);
            var both = Render(ChartLabelMode.LabelAndValue);
            Assert(
                Math.Sign(TextDelta(empty, labels, 0)) * Math.Sign(TextDelta(empty, labels, 1)) == -1,
                "Low and high heatmap values use opposite text contrast");
            Assert(
                !Changed(empty, labels, 2) && !Changed(empty, both, 3), "The heatmap never synthesizes labels for missing text or cells");
            Assert(
                Changed(empty, values, 0)
                && Changed(values, labels, 0)
                && Changed(labels, both, 0)
                && Changed(values, both, 0)
                && !Changed(values, both, 2), "A zero value renders, both lines fit, and a missing label leaves the formatted value");
            options.Position = ChartLabelPosition.Left;
            var moved = Render(ChartLabelMode.LabelAndValue);
            Assert(!moved.SequenceEqual(both) && Changed(empty, moved, 0), "Moving the shared label redraws text inside its heatmap cell");
            options.Position = ChartLabelPosition.Auto;
            chart.ClearValue(ChartBase.DataLabelProperty);
            Assert(Render(ChartLabelMode.Value).SequenceEqual(empty), "Clearing DataLabel restores the unlabeled heatmap");
            chart.DataLabel = options;
            chart.ValueFormat = "0.0";
            Assert(Changed(values, Render(ChartLabelMode.Value), 0), "ValueFormat updates heatmap cell text");
            chart.Data = chart.Data!.WithCell(0, 0, new HeatmapChartCell(0, new string('W', width)));
            Assert(!Changed(empty, Render(ChartLabelMode.Label), 0), "An oversized label is omitted instead of spilling across cells");
            chart.Data = new HeatmapChartData(new double?[1, width]).WithCell(0, 0, new HeatmapChartCell(7, "A"));
            Assert(
                Render(ChartLabelMode.None).SequenceEqual(Render(ChartLabelMode.LabelAndValue)),
                "Tiny cells retain their colors without labels");
        }
        finally
        {
            chart.ClearValue(ChartBase.DataLabelProperty);
            chart.ValueFormat = format;
            chart.Data = original;
        }

        Color[] Render(ChartLabelMode mode)
        {
            options.Mode = mode;
            using (var session = target.CreateDrawingSession())
            {
                session.Clear(Microsoft.UI.Colors.Transparent);
                draw.Invoke(presenter, [session]);
            }

            return target.GetPixelColors();
        }

        bool Changed(Color[] before, Color[] after, int column) => TextDelta(before, after, column) != 0;

        int TextDelta(Color[] before, Color[] after, int column)
        {
            var strongest = 0;
            for (var y = 0; y < height; y++)
            {
                for (var x = width * column / 4; x < width * (column + 1) / 4; x++)
                {
                    var fill = before[y * width + x];
                    var ink = after[y * width + x];
                    var delta = ink.R + ink.G + ink.B - fill.R - fill.G - fill.B;
                    if (Math.Abs(delta) > Math.Abs(strongest))
                    {
                        strongest = delta;
                    }
                }
            }

            return strongest;
        }
    }

    private static void VerifyOpenHeatmapReadoutRefreshes(object presenter)
    {
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
        var inspector = presenter.GetType().GetField("_inspector", fields)!.GetValue(presenter)!;
        var popup = (Popup)inspector.GetType().GetField("_popup", fields)!.GetValue(inspector)!;
        var card = (ContentControl)popup.Child;
        var previous = ToolkitLocalization.StringResourceLoader;
        var loader = new ChartStringLoader();
        try
        {
            loader.Strings["HeatmapRowFormat"] = "R{0}";
            loader.Strings["HeatmapColumnFormat"] = "C{0}";
            loader.Strings["ListPairFormat"] = "First {0}/{1}";
            ToolkitLocalization.StringResourceLoader = loader;
            inspector.GetType().GetMethod("TryShow", fields)!.Invoke(inspector, [2, null, false, false]);
            Assert(
                popup.IsOpen && card.Content is string first && first.StartsWith("First R1/C3", StringComparison.Ordinal),
                "The open heatmap readout shows the translated cell coordinates");
            loader.Strings["ListPairFormat"] = "Second {1}/{0}";
            ToolkitLocalization.InvalidateStringResources();
            Assert(
                popup.IsOpen && card.Content is string second && second.StartsWith("Second C3/R1", StringComparison.Ordinal),
                "An open heatmap readout refreshes the same cell without pointer or keyboard input");
        }
        finally
        {
            ToolkitLocalization.StringResourceLoader = previous;
        }
    }

    private static void VerifySankeyLinkFills(Control[] controls, SankeyChart chart, Canvas plot)
    {
        var defaults = new SankeyChart();
        Assert(
            defaults.NodeLabelPlacement == SankeyNodeLabelPlacement.OutsidePlot
            && defaults.LinkFillMode == SankeyLinkFillMode.Source
            && defaults.LinkOpacity == 0.46
            && defaults.LinkOpacityMode == SankeyLinkOpacityMode.Uniform, "Sankey defaults preserve source fills and uniform opacity");
        Throws<ArgumentOutOfRangeException>(() => defaults.LinkOpacity = double.NaN, "Sankey rejects NaN opacity");
        Throws<ArgumentOutOfRangeException>(() => defaults.LinkOpacity = -0.01, "Sankey rejects negative opacity");
        Throws<ArgumentOutOfRangeException>(() => defaults.LinkOpacity = 1.01, "Sankey rejects opacity above one");

        var fill = controls.OfType<ComboBox>().Single(item => item.Name == "LinkFillBox");
        var mode = controls.OfType<ComboBox>().Single(item => item.Name == "LinkOpacityModeBox");
        var slider = controls.OfType<Slider>().Single(item => item.Name == "LinkOpacitySlider");
        ChartPath Ribbon(int index = 0) => plot.Children.OfType<ChartPath>().Where(path => path.Data is PathGeometry).ElementAt(index);
        Brush Node(int index) => plot.Children.OfType<ChartPath>().Where(path => path.Data is RectangleGeometry).ElementAt(index).Fill;

        Assert(
            chart.LinkFillMode == SankeyLinkFillMode.Gradient
            && chart.LinkOpacityMode == SankeyLinkOpacityMode.FadeMiddle
            && Ribbon().Opacity == 1
            && Ribbon().Fill is LinearGradientBrush { GradientStops.Count: 3 } fade
            && fade.GradientStops[0].Color.A == 165
            && fade.GradientStops[2].Color.A == 165
            && fade.GradientStops[1].Offset == 0.5
            && fade.GradientStops[1].Color.A == 63, "The Gallery starts with a visible step from each node and a lighter center");
        var endpoint = controls.OfType<Slider>().Single(item => item.Name == "EndpointSlider");
        endpoint.Value = 1;
        Throws<ArgumentOutOfRangeException>(() => defaults.LinkEndpointOpacity = double.NaN, "Reject NaN endpoint opacity");
        slider.Value = 0;
        Assert(
            Ribbon().Fill is LinearGradientBrush clear && clear.GradientStops[1].Color.A == 0 && clear.GradientStops[0].Color.A == 255,
            "Zero middle opacity preserves the attachment colors");
        mode.SelectedIndex = 0;
        slider.Value = 0.25;
        Assert(
            Ribbon().Opacity == 0.25 && Ribbon().Fill is LinearGradientBrush { GradientStops.Count: 2 },
            "Uniform opacity applies once to the whole gradient");
        fill.SelectedIndex = 1;
        Assert(ReferenceEquals(Ribbon().Fill, Node(3)), "Target fills reuse the destination node brush");
        fill.SelectedIndex = 0;
        ChartPalette.SetColors(chart, ChartPalette.Sunset);
        Assert(
            Node(0) is LinearGradientBrush && ReferenceEquals(Ribbon().Fill, Node(0)),
            "Sunset Sankey links share the source node gradient");
        fill.SelectedIndex = 2;
        Assert(
            Ribbon().Fill is LinearGradientBrush gradient
            && gradient.GradientStops[0].Color == ((LinearGradientBrush)Node(0)).GradientStops[1].Color
            && gradient.GradientStops[1].Color == ((LinearGradientBrush)Node(3)).GradientStops[0].Color,
            "Gradient links use the facing edges of horizontal palette gradients");
        ChartPalette.SetColors(chart, null);

        var original = chart.Data;
        var red = Color.FromArgb(200, 200, 0, 0);
        var green = Color.FromArgb(200, 0, 200, 0);
        var blue = Color.FromArgb(200, 0, 0, 200);
        var vertical = ChartBrush.LinearGradient([new(0, red), new(0.5, green), new(1, blue)]) with { Opacity = 0.5 };
        var custom = new SolidColorBrush(blue) { Opacity = 0.5 };
        chart.Data = new SankeyChartData(
            [new("a", "A") { Fill = vertical }, new("b", "B", custom), new("c", "C") { Fill = vertical }],
            [new("a", "b", 1), new("a", "c", 1)]);
        Assert(
            Ribbon().Fill is LinearGradientBrush upper
            && Ribbon(1).Fill is LinearGradientBrush lower
            && upper.GradientStops[0].Color == Color.FromArgb(100, 100, 100, 0)
            && lower.GradientStops[0].Color == Color.FromArgb(100, 0, 100, 100)
            && upper.GradientStops[1].Color == Color.FromArgb(100, 0, 0, 200)
            && lower.GradientStops[1].Color == Color.FromArgb(100, 0, 200, 0),
            "Each ribbon samples the midpoint of its own vertical contact and retains brush alpha");
        var image = new ImageBrush();
        chart.Data = new SankeyChartData(
            [new("a", "A", custom), new("b", "B", image)],
            [new("a", "b", 1), new("a", "b", 1, image), new("a", "b", 1, image) { Fill = ChartBrush.Solid(red) }]);
        Assert(
            ReferenceEquals(Ribbon().Fill, custom)
            && ReferenceEquals(Ribbon(1).Fill, image)
            && Ribbon(2).Fill is SolidColorBrush paint
            && paint.Color == red, "Unavailable endpoint colors fall back to source and explicit link paints take priority");
        mode.SelectedIndex = 1;
        Assert(
            Ribbon().Fill is LinearGradientBrush { Opacity: 0.5 } solidFade
            && solidFade.GradientStops[1].Color.A == 50
            && custom.Color == blue
            && custom.Opacity == 0.5
            && ReferenceEquals(Ribbon(1).Fill, image)
            && Ribbon(1).Opacity == 0.25, "Fading preserves the original brush and keeps unsupported fills at uniform opacity");
        var accent = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 0),
            GradientStops = { new GradientStop { Offset = 0.25, Color = red }, new GradientStop { Offset = 0.75, Color = blue } },
        };
        chart.Data = new SankeyChartData([new("a", "A"), new("b", "B")], [new("a", "b", 1, accent)]);
        Assert(
            Ribbon().Fill is LinearGradientBrush { GradientStops.Count: 5 } multi
            && multi.GradientStops[0].Color == red
            && multi.GradientStops[4].Color == blue
            && multi.GradientStops[1].Color.A == 125
            && multi.GradientStops[2].Color == Color.FromArgb(50, 100, 0, 100)
            && accent.GradientStops.Count == 2
            && accent.GradientStops[0].Color == red,
            "An explicit gradient keeps its interior color stops and gains independent opacity anchors");
        slider.Value = 1;
        Assert(ReferenceEquals(Ribbon().Fill, accent) && Ribbon().Opacity == 1, "Full opacity preserves the supplied brush");
        mode.SelectedIndex = 0;
        chart.SetValue(SankeyChart.LinkOpacityProperty, double.NaN);
        Assert(Math.Abs(Ribbon().Opacity - 0.46) < 0.0001, "A nonfinite bound opacity falls back to the default");
        mode.SelectedIndex = 1;
        chart.Data = original;
        slider.Value = 0.25;
        endpoint.Value = 0.65;
    }

    private static void VerifySankeyGallery(Control[] controls)
    {
        ComboBox SelectionUnitBox(SankeyChart sample)
        {
            var options = controls.OfType<ChartSampleOptions>().Single(item => item.Target == sample);
            return (ComboBox)options.FindName("SelectionUnitBox");
        }

        foreach (var sample in controls.OfType<SankeyChart>())
        {
            var picker = SelectionUnitBox(sample);
            var expected = sample.Name == "EnergyChart" ? ChartSelectionUnit.Series : ChartSelectionUnit.DataPoint;
            Assert(
                picker.Visibility == Visibility.Visible
                && picker.IsEnabled
                && picker.Items.Count == 2
                && picker.SelectedIndex == (int)expected
                && sample.SelectionUnit == expected
                && ChartSelection.GetUnit(sample) == expected,
                $"{sample.Name} offers both selection units (expected {expected}, chart {sample.SelectionUnit}, picker {picker.SelectedIndex})");
        }

        var chart = controls.OfType<SankeyChart>().Single(item => item.Name == "Diagram");
        Assert(
            chart.ReadLocalValue(ChartBase.SelectionUnitProperty) == DependencyProperty.UnsetValue,
            "The acquisition sample uses the Sankey style's DataPoint default");
        chart.SelectionUnit = ChartSelectionUnit.Series;
        Assert(ChartSelection.GetUnit(chart) == ChartSelectionUnit.Series, "An explicit source selection overrides the Sankey style");
        chart.ClearValue(ChartBase.SelectionUnitProperty);
        Assert(
            chart.SelectionUnit == ChartSelectionUnit.DataPoint && ChartSelection.GetUnit(chart) == ChartSelectionUnit.DataPoint,
            "Clearing a local selection unit restores the Sankey default for both APIs");
        ChartSelection.SetUnit(chart, ChartSelectionUnit.Series);
        Assert(chart.SelectionUnit == ChartSelectionUnit.Series, "The attached selection unit still enables source selection");
        chart.ClearValue(ChartSelection.UnitProperty);
        Assert(
            chart.SelectionUnit == ChartSelectionUnit.DataPoint && ChartSelection.GetUnit(chart) == ChartSelectionUnit.DataPoint,
            "Clearing the attached selection unit also restores individual ribbon selection");

        var options = controls.OfType<ChartSampleOptions>().Single(item => item.Target == chart);
        var mode = (ComboBox)options.FindName("SelectionModeBox");
        var effect = (ComboBox)options.FindName("SelectionEffectBox");
        var outline = (ToggleSwitch)options.FindName("SelectionOutlineSwitch");
        mode.SelectedIndex = 0;
        Assert(
            chart.SelectionUnit == ChartSelectionUnit.DataPoint && !SelectionUnitBox(chart).IsEnabled,
            "Disabling selection preserves the configured Sankey unit");
        mode.SelectedIndex = 1;
        Assert(
            chart.SelectionUnit == ChartSelectionUnit.DataPoint
            && effect.Visibility == Visibility.Visible
            && effect.IsEnabled
            && outline.IsOn == ((chart.SelectionEffect & ChartSelectionEffect.Outline) != 0),
            "Re-enabling node and link selection exposes separate effect and outline controls");
        outline.IsOn = !outline.IsOn;
        outline.IsOn = !outline.IsOn;
        Assert(
            chart.SelectionEffect == ChartSelectionEffect.EmphasizeAndDimOthers, "Toggling a Sankey outline preserves the dimming effect");
        outline.IsOn = true;
        effect.SelectedIndex = (int)ChartSelectionEffect.DimOthers;
        Assert(
            chart.SelectionEffect == (ChartSelectionEffect.DimOthers | ChartSelectionEffect.Outline),
            "Changing a Sankey effect preserves the outline flag");
        outline.IsOn = false;
        Assert(chart.SelectionEffect == ChartSelectionEffect.DimOthers, "The Sankey point effect picker controls dimming");
        effect.SelectedIndex = (int)ChartSelectionEffect.EmphasizeAndDimOthers;

        var nodeSwitch = controls.OfType<ToggleSwitch>().Single(item => item.Name == "LabelsSwitch");
        var linkSwitch = controls.OfType<ToggleSwitch>().Single(item => item.Name == "LinkLabelsSwitch");
        var plot = Descendants(chart).OfType<Canvas>().Single(canvas => canvas.Name == "PART_Plot");
        var card = controls.OfType<ExampleCard>().Single(item => item.Name == "FlowExample");
        var details = Descendants(card).OfType<TextBlock>().Single(item => item.Name == "RouteDetails");
        var fill = controls.OfType<ComboBox>().Single(item => item.Name == "LinkFillBox");
        double FillTop() => fill.TransformToVisual(card).TransformPoint(default).Y;
        var initial = (card.ActualHeight, Plot: plot.ActualHeight, Top: FillTop(), details.Text);

        void VerifyStableLayout()
        {
            card.UpdateLayout();
            Assert(
                Near(card.ActualHeight, initial.ActualHeight) && Near(plot.ActualHeight, initial.Plot) && Near(FillTop(), initial.Top),
                $"Sankey selection keeps the card, plot and controls stable (plot {initial.Plot} to {plot.ActualHeight})");
        }

        Assert(
            chart.TrySelectNode("product") && details.Text.Contains("Browse only", StringComparison.Ordinal),
            "Selecting the product page lists its three routes");
        VerifyStableLayout();
        Assert(
            chart.TrySelectLink("search", "product") && details.Text.Contains("490", StringComparison.Ordinal),
            "Selecting a ribbon replaces the route list with its share");
        VerifyStableLayout();
        chart.ClearSelection();
        VerifyStableLayout();
        Assert(details.Text == initial.Text, "Clearing Sankey selection restores the prompt");

        var shapes = plot.Children.OfType<ChartPath>().ToArray();
        var nodes = shapes.Select(shape => shape.Data).OfType<RectangleGeometry>().ToArray();
        var ribbons = shapes.Select(shape => shape.Data).OfType<PathGeometry>().ToArray();
        Assert(
            nodes.Length == 8 && ribbons.Length == 12 && nodes.Select(node => node.Rect.Left).Distinct().Count() == 3,
            "The acquisition Sankey lays out eight nodes and twelve ribbons over three columns");
        var node = nodes[0].Rect;
        var first = ribbons[0].Figures.Single();
        var top = (BezierSegment)first.Segments[0];
        var edge = (LineSegment)first.Segments[1];
        var mid = new Point((first.StartPoint.X + top.Point3.X) / 2, (first.StartPoint.Y + top.Point3.Y + edge.Point.Y - top.Point3.Y) / 2);
        Assert(
            ReadChartContext(chart, new Point(node.Left + node.Width / 2, node.Top + node.Height / 2)) is
                [{ Label: "Search", Value: 640, Item: SankeyChartNode }]
            && ReadChartContext(chart, mid) is [{ Label: "Search to Product page", Value: 490, Item: SankeyChartLink }],
            "Sankey inspection resolves both a node total and the weighted link under its ribbon");

        var inside = controls.OfType<ComboBox>().Single(item => item.Name == "PlacementBox");
        var search = plot.Children.OfType<TextBlock>().Single(label => label.Text == "Search");
        var trial = plot.Children.OfType<TextBlock>().Single(label => label.Text == "Trial");
        var destination = nodes[5].Rect;
        Assert(
            chart.NodeLabelPlacement == SankeyNodeLabelPlacement.BetweenNodes
            && node.Left <= 4
            && destination.Right >= plot.ActualWidth - 4
            && Canvas.GetLeft(search) > node.Right
            && Canvas.GetLeft(search) + search.DesiredSize.Width < nodes[3].Rect.Left
            && Canvas.GetLeft(trial) > nodes[3].Rect.Right
            && Canvas.GetLeft(trial) + trial.DesiredSize.Width < destination.Left,
            "Inside node labels face the flows and leave both outer columns at the plot edges");
        inside.SelectedIndex = 0;
        var outside = plot.Children.OfType<ChartPath>().Select(path => path.Data).OfType<RectangleGeometry>().ToArray();
        search = plot.Children.OfType<TextBlock>().Single(label => label.Text == "Search");
        trial = plot.Children.OfType<TextBlock>().Single(label => label.Text == "Trial");
        Assert(
            chart.NodeLabelPlacement == SankeyNodeLabelPlacement.OutsidePlot
            && outside[0].Rect.Left > node.Left
            && outside[5].Rect.Right < destination.Right
            && Canvas.GetLeft(search) + search.DesiredSize.Width < outside[0].Rect.Left
            && Canvas.GetLeft(trial) > outside[5].Rect.Right, "Switching back to outside labels restores the margins");
        inside.SelectedIndex = 2;
        var wide = plot.Children.OfType<ChartPath>().Select(path => path.Data).OfType<RectangleGeometry>().First().Rect;
        search = plot.Children.OfType<TextBlock>().Single(label => label.Text == "Search");
        Assert(
            chart.NodeLabelPlacement == SankeyNodeLabelPlacement.InNode
            && Canvas.GetLeft(search) >= wide.Left
            && Canvas.GetLeft(search) + search.DesiredSize.Width <= wide.Right, "In-node labels fit inside the rectangle");
        chart.Appearance = new ChartAppearance { FillMode = ChartFillMode.OutlineOnly };
        search = plot.Children.OfType<TextBlock>().Single(label => label.Text == "Search");
        Assert(
            ReferenceEquals(search.Foreground, chart.Foreground)
            && plot.Children.OfType<ChartPath>().First(path => path.Data is RectangleGeometry).Fill is null,
            "In-node contrast honors a hollow appearance even on a filled chart");
        chart.Appearance = null;
        controls.OfType<Slider>().Single(item => item.Name == "NodeWidthSlider").Value = 16;
        Assert(!plot.Children.OfType<TextBlock>().Any(label => label.Text == "Search"), "Narrow nodes omit oversized captions");
        inside.SelectedIndex = 1;
        VerifySankeyLinkFills(controls, chart, plot);
        Assert(
            chart.TrySelectLink("search", "product")
            && chart.SelectedPoint is { Kind: ChartDataPointKind.SankeyLink, SourceKey: "search", TargetKey: "product", Context.Value: 490 }
            && chart.SelectedIndex == -1, "Exact link selection does not select the whole source");
        var paths = plot.Children.OfType<ChartPath>().Where(path => path.Data is PathGeometry).ToArray();
        var ends = plot.Children.OfType<ChartPath>().Where(path => path.Data is RectangleGeometry).ToArray();
        Assert(
            paths[0].Opacity > paths[1].Opacity
            && paths[0].Stroke is not null
            && ends[0].Opacity == 1
            && ends[3].Opacity == 1
            && ends[1].Opacity < 1
            && paths[0].Fill is LinearGradientBrush selected
            && selected.GradientStops[0].Color.A == 165,
            "Selection distinguishes links with the same source and retains the fade and both endpoints");
        chart.ClearSelection();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var presenter = typeof(SankeyChart).GetField("_presenter", flags)!.GetValue(chart)!;
        var inspector = presenter.GetType().GetField("_inspector", flags)!.GetValue(presenter)!;
        var series = inspector.GetType().GetField("_series", flags)!.GetValue(inspector)!;
        var hit = (int)presenter.GetType().GetMethod("HitTest", flags)!.Invoke(presenter, [mid])!;
        series.GetType().GetMethod("Tap")!.Invoke(series, [hit, mid]);
        Assert(chart.SelectedPoint?.Context.Item is SankeyChartLink { Value: 490 }, "Tapping a ribbon selects that flow");
        series.GetType().GetMethod("TogglePoint")!.Invoke(series, [1, null]);
        Assert(chart.SelectedPoint?.Context.Item is SankeyChartLink { Value: 150 }, "Keyboard selection uses the focused ribbon");
        chart.ClearSelection();
        var units = SelectionUnitBox(chart);
        units.SelectedIndex = (int)ChartSelectionUnit.Series;
        series.GetType().GetMethod("Tap")!.Invoke(series, [hit, mid]);
        Assert(
            chart.SelectionUnit == ChartSelectionUnit.Series
            && chart.SelectedIndex == 0
            && chart.SelectedPoint is null
            && details.Text.Contains("Pricing page", StringComparison.Ordinal)
            && details.Text.Contains("Product page", StringComparison.Ordinal),
            "Source selection in the sidebar shows all routes from the tapped ribbon's source");
        units.SelectedIndex = (int)ChartSelectionUnit.DataPoint;
        series.GetType().GetMethod("Tap")!.Invoke(series, [hit, mid]);
        Assert(
            chart.SelectionUnit == ChartSelectionUnit.DataPoint
            && chart.SelectedPoint?.Context.Item is SankeyChartLink { Value: 490 }
            && details.Text.Contains("490", StringComparison.Ordinal)
            && !details.Text.Contains("Pricing page", StringComparison.Ordinal),
            "Switching back to DataPoint selects only the tapped ribbon and shows its share");
        chart.ClearSelection();

        bool Has(string text) => plot.Children.OfType<TextBlock>().Any(item => item.Text == text);
        Assert(Has("Search") && !Has("490"), "The Sankey chart starts with node names only");
        linkSwitch.IsOn = true;
        Assert(Has("Search") && Has("490"), "Link values can be enabled alongside node names");
        nodeSwitch.IsOn = false;
        Assert(
            chart.NodeLabel is { IsVisible: false, Mode: ChartLabelMode.Label }
            && chart.LinkLabel is { IsVisible: true, Mode: ChartLabelMode.Value }
            && !Has("Search")
            && Has("490"), "Disabling node labels keeps link values and both modes");
        linkSwitch.IsOn = false;
        Assert(!plot.Children.OfType<TextBlock>().Any(), "Disabling both Sankey label settings leaves the flows");
        nodeSwitch.IsOn = true;

        var originalNodes = chart.NodeLabel;
        var originalLinks = chart.LinkLabel;
        var shared = new ChartLabel { ValueFormat = "0' units'" };
        chart.NodeLabel = chart.LinkLabel = shared;
        Assert(Has("640 units") && Has("490 units"), "Nodes and links accept a shared label and numeric format");
        chart.NodeLabel = originalNodes;
        shared.Mode = ChartLabelMode.None;
        Assert(Has("Search") && !Has("490 units"), "Replacing one label keeps the remaining shared label live");
        chart.LinkLabel = originalLinks;

        SankeyChartNode[] keys = [new("a", "A"), new("b", "B")];
        Throws<ArgumentException>(() => new SankeyChartData(keys, [new("a", "missing", 1)]), "Reject unknown link targets");
        Throws<ArgumentException>(() => new SankeyChartData(keys, [new("a", "a", -1)]), "Reject negative self-loop values");
        var original = chart.Data;
        chart.Data = new SankeyChartData([new("a", "A"), new("b", "B"), new("c", "C")], [new("a", "b", 25), new("b", "c", 25)]);
        linkSwitch.IsOn = true;
        Assert(
            Has("B") && plot.Children.OfType<TextBlock>().Count(label => label.Text == "25") == 2,
            "A short node caption leaves the unused column width available for both centered link values");
        linkSwitch.IsOn = false;
        SankeyChartLink firstLink = new("a", "b", 25) { Key = "one" };
        SankeyChartLink second = new("a", "b", 15) { Key = "two" };
        Throws<ArgumentException>(() => new SankeyChartData(keys, [firstLink, firstLink]), "Reject duplicate link keys");
        chart.Data = new SankeyChartData(keys, [firstLink, second]);
        Assert(
            !chart.TrySelectLink("a", "b") && chart.TrySelectLink("two") && chart.SelectedPoint?.Index == 1,
            "Parallel flows require an unambiguous key");
        chart.Data = new SankeyChartData(keys, [second, firstLink]);
        Assert(
            chart.SelectedPoint is { Kind: ChartDataPointKind.SankeyLink, Index: 0, SourceKey: "a", TargetKey: "b" }
            && ReferenceEquals(chart.SelectedPoint.Context.Item, second), "Flow selection survives reordering");
        Assert(
            chart.TrySelectNode("b")
            && chart.SelectedPoint is { Kind: ChartDataPointKind.SankeyNode, Key: "b", SourceKey: null, TargetKey: null },
            "Select the target node alone");
        chart.Data = new SankeyChartData(keys, [new("a", "b", 0)]);
        Assert(chart.SelectedPoint is null && !chart.TrySelectLink("a", "b"), "Zero links have no selection target");
        Assert(!plot.Children.OfType<ChartPath>().Any(), "A Sankey snapshot with no active flows clears the plot");
        chart.Data = original;
    }

    private static async Task VerifySankeyFeedbackAsync(Control[] controls)
    {
        VerifyEmbeddedExample(controls, "Feedback");
        var chart = controls.OfType<SankeyChart>().Single(item => item.Name == "FeedbackChart");
        var plot = Descendants(chart).OfType<Canvas>().Single(item => item.Name == "PART_Plot");
        var placement = controls.OfType<ComboBox>().Single(item => item.Name == "FeedbackPlacementBox");
        var returned = controls.OfType<Slider>().Single(item => item.Name == "ReturnedSlider");

        ChartPath[] Loops() => plot.Children.OfType<ChartPath>().Where(path =>
            path.Data is PathGeometry geometry && geometry.Figures[0].Segments[0] is PolyLineSegment).ToArray();

        Point Midpoint(ChartPath path, bool above)
        {
            var figure = ((PathGeometry)path.Data).Figures.Single();
            var points = ((PolyLineSegment)figure.Segments.Single()).Points;
            var half = Math.Abs(points[^1].Y - figure.StartPoint.Y) / 2;
            Assert(
                half > 0 && points.All(p => p.X >= 0 && p.X <= plot.ActualWidth && p.Y >= 0 && p.Y <= plot.ActualHeight),
                "The full return ribbon fits inside the plot");
            return new Point(
                (points.Min(p => p.X) + points.Max(p => p.X)) / 2, above ? points.Min(p => p.Y) + half : points.Max(p => p.Y) - half);
        }

        Assert(
            new SankeyChart().FeedbackLinkPlacement == SankeyFeedbackLinkPlacement.Auto
            && chart.FeedbackLinkPlacement == SankeyFeedbackLinkPlacement.Auto,
            "The review sample starts with the default automatic return placement");
        var paths = Loops();
        Assert(
            paths.Length == 2 && plot.Children.OfType<ChartPath>().Count(path => path.Data is PathGeometry) == 4,
            "Two ordinary links, one return and a self-loop share the review plot");
        var edits = Midpoint(paths[0], false);
        var recheck = Midpoint(paths[1], true);
        var review = plot.Children.OfType<ChartPath>().Select(path => path.Data).OfType<RectangleGeometry>().ElementAt(1).Rect;
        Assert(
            edits.Y > review.Bottom
            && recheck.Y < review.Top
            && ReadChartPoints(chart, edits) is
            [
                {
                    Kind: ChartDataPointKind.SankeyLink, Key: "edits", SourceKey: not null, TargetKey: not null,
                    Context: { Value: 20, Item: SankeyChartLink { Key: "edits", Direction: SankeyLinkDirection.Return } }
                }
            ]
            && ReadChartContext(chart, recheck) is [{ Value: 8, Item: SankeyChartLink { Key: "recheck" } }]
            && ReadChartContext(chart, new Point(recheck.X, review.Top - 2)) is not { Length: > 0 },
            "Inspection hits each return lane but ignores the open space inside a loop");
        Assert(
            ReadChartContext(chart, new Point(review.Left + 1, review.Top + 1)) is [{ Value: 108, Item: SankeyChartNode }],
            "A self-loop contributes once to each side of the node");
        var options = controls.OfType<ChartSampleOptions>().Single(item => item.Target == chart);
        var palette = (ComboBox)options.FindName("PaletteBox");
        var sorbet = chart.Palette!;
        var source = sorbet.GetColor(1, chart.ActualTheme);
        var target = sorbet.GetColor(0, chart.ActualTheme);
        static bool SameRgb(Color a, Color b) => a.R == b.R && a.G == b.G && a.B == b.B;
        Assert(
            paths[0].Fill is LinearGradientBrush { GradientStops.Count: 3 } paint
            && paint.StartPoint.X > paint.EndPoint.X
            && SameRgb(paint.GradientStops[0].Color, source)
            && SameRgb(paint.GradientStops[2].Color, target)
            && paint.GradientStops[1].Color.A < paint.GradientStops[0].Color.A,
            "The return gradient runs from the right source to the left target and fades in the middle");
        var card = controls.OfType<ExampleCard>().Single(item => item.Name == "FeedbackExample");
        var button = (Button)card.FindName("OptionsButton");
        button.Flyout.ShowAt(button);
        try
        {
            await WaitForAsync(() => options.IsLoaded);
            Assert(palette.SelectedItem is "Sorbet", "The loopback palette is selected when the options open");
            palette.SelectedIndex = 0;
            Assert(
                chart.Palette is null && Loops()[0].Fill is LinearGradientBrush changed && !SameRgb(changed.GradientStops[0].Color, source),
                "Changing the palette recolors return ribbons");
            palette.SelectedItem = "Sorbet";
            Assert(
                chart.Palette == sorbet && Loops()[0].Fill is LinearGradientBrush reset && SameRgb(reset.GradientStops[0].Color, source),
                "The picker restores the sample palette for the current theme");
        }
        finally
        {
            button.Flyout.Hide();
        }

        await WaitForAsync(() => !options.IsLoaded);
        Assert(
            chart.TrySelectLink("edits") && chart.SelectedPoint?.Index == 2 && Loops()[0].Stroke is not null,
            "Selection keeps the original return link index");
        foreach (var side in new[] { SankeyFeedbackLinkPlacement.Above, SankeyFeedbackLinkPlacement.Below })
        {
            placement.SelectedIndex = (int)side;
            paths = Loops();
            var first = Midpoint(paths[0], side == SankeyFeedbackLinkPlacement.Above);
            var second = Midpoint(paths[1], side == SankeyFeedbackLinkPlacement.Above);
            Assert(
                chart.FeedbackLinkPlacement == side
                && chart.SelectedPoint?.Key == "edits"
                && ReadChartContext(chart, first) is [{ Item: SankeyChartLink { Key: "edits" } }]
                && ReadChartContext(chart, second) is [{ Item: SankeyChartLink { Key: "recheck" } }],
                $"Moving both feedback ribbons {side} preserves selection and distinct hit targets");
        }

        returned.Value = 30;
        await WaitForAsync(() => chart.SelectedPoint?.Context.Value == 30);
        Assert(chart.SelectedPoint?.Key == "edits", "A bound edit count updates the selected return");
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
        var presenter = typeof(SankeyChart).GetField("_presenter", fields)!.GetValue(chart)!;
        var inspector = presenter.GetType().GetField("_inspector", fields)!.GetValue(presenter)!;
        var focus = inspector.GetType().GetMethod("TrySelectFromKeyboard", fields)!;
        int FocusedIndex() => (int)inspector.GetType().GetProperty("FocusedIndex")!.GetValue(inspector)!;
        bool RecheckFocused(int slot) => FocusedIndex() == slot
            && ReadChartPoints(chart, null) is [{ Kind: ChartDataPointKind.SankeyLink, Key: "recheck", Index: 3 }];

        // Keep pointer input from replacing keyboard inspection between redraws.
        var hitTestVisible = plot.IsHitTestVisible;
        plot.IsHitTestVisible = false;
        try
        {
            Assert(focus.Invoke(inspector, [3]) is true && RecheckFocused(3), "Keyboard inspection starts on the recheck");
            returned.Value = 0;
            await WaitForAsync(() => Loops().Length == 1);
            Assert(RecheckFocused(2), "Keyboard inspection follows the recheck as an earlier ribbon disappears");
            Assert(chart.SelectedPoint is null && !chart.TrySelectLink("edits"), "A zero return clears its selection and frees its lane");
            returned.Value = 20;
            await WaitForAsync(() => Loops().Length == 2);
            Assert(RecheckFocused(3), "Restoring the earlier return preserves keyboard focus on the self-loop");
            Assert(
                focus.Invoke(inspector, [2]) is true && FocusedIndex() == 2
                && ReadChartPoints(chart, null) is [{ Kind: ChartDataPointKind.SankeyLink, Key: "edits", Index: 2 }],
                "Keyboard inspection moves to the return before it disappears");
            returned.Value = 0;
            await WaitForAsync(() => Loops().Length == 1);
            Assert(
                FocusedIndex() == -1 && ReadChartPoints(chart, null) is null,
                "Removing a focused ribbon cannot transfer Enter to another flow");
        }
        finally
        {
            plot.IsHitTestVisible = hitTestVisible;
        }

        returned.Value = 20;
        await WaitForAsync(() => Loops().Length == 2);
        placement.SelectedIndex = 0;
        Assert(
            chart.TrySelectLink("edits") && chart.SelectedPoint?.Context.Value == 20,
            "A bound link becomes a selectable return again when its value becomes positive");

        SankeyChartNode[] nodes = [new("a", "A"), new("b", "B"), new("c", "C")];
        chart.Data = new SankeyChartData(nodes, [new("a", "a", 5)]);
        chart.NodeLabelPlacement = SankeyNodeLabelPlacement.BetweenNodes;
        Assert(
            Loops().Length == 1 && chart.TrySelectLink("a", "a") && ReadChartContext(chart, Midpoint(Loops()[0], true)) is [{ Value: 5 }],
            "A snapshot containing only a self-loop renders a selectable return in one column");
        placement.SelectedIndex = (int)SankeyFeedbackLinkPlacement.Below;
        Assert(
            Midpoint(Loops()[0], false).Y > plot.ActualHeight / 2 && chart.SelectedPoint?.Context.Value == 5,
            "Changing return placement moves the selected self-loop below the node without replacing the snapshot");
        chart.Data = new SankeyChartData(
            nodes, [
                new("a", "b", 50), new("b", "c", 30), new("c", "a", 0),
                new("c", "a", 10) { Key = "one" }, new("c", "a", 20) { Key = "two" }
            ]);
        Assert(
            Loops().Length == 2 && !chart.TrySelectLink("c", "a") && chart.TrySelectLink("two") && chart.SelectedPoint?.Index == 4,
            "Parallel long returns retain input indices across omitted zeros");
        chart.Data = new SankeyChartData(nodes, [new("c", "a", 10), new("a", "b", 10), new("b", "c", 0)]);
        Assert(
            Loops().Length == 0 && chart.TrySelectLink("c", "a"),
            "A zero link does not close a cycle and a later source can still have a forward link");
        var back = new SankeyChartLink("a", "b", 7) { Key = "back", Direction = SankeyLinkDirection.Return };
        var forward = new SankeyChartLink("b", "a", 19) { Direction = SankeyLinkDirection.Forward };
        foreach (var order in new[] { nodes, nodes.Reverse().ToArray() })
        {
            chart.Data = new SankeyChartData(order, [back, forward with { Direction = SankeyLinkDirection.Auto }]);
            Assert(
                Loops().Length == 1
                && ReadChartContext(chart, Midpoint(Loops()[0], false)) is [{ Value: 7 }]
                && chart.TrySelectLink("back")
                && chart.SelectedPoint?.Index == 0, "A forced return survives reordering and retains its original link identity");
            chart.Data = new SankeyChartData(order, [back with { Direction = SankeyLinkDirection.Auto }, forward]);
            Assert(
                Loops().Length == 1 && ReadChartContext(chart, Midpoint(Loops()[0], false)) is [{ Value: 7 }],
                "A forced forward link moves the automatic return to the opposite edge");
        }

        chart.Data = new SankeyChartData(nodes, [back with { Direction = SankeyLinkDirection.Auto }, new("a", "c", 5), forward]);
        Assert(
            Loops().Length == 1
            && ReadChartContext(chart, Midpoint(Loops()[0], false)) is [{ Value: 7 }]
            && plot.Children.OfType<ChartPath>().Select(path => path.Data).OfType<RectangleGeometry>().Select(rect => rect.Rect.Left)
                .Distinct().Count()
            == 3, "Forcing a forward link in a cycle keeps the unrelated outgoing branch in the next column");
        chart.Data = new SankeyChartData(nodes, [back, forward with { Value = 0 }]);
        Assert(
            Loops().Length == 1 && ReadChartContext(chart, Midpoint(Loops()[0], false)) is [{ Value: 7 }],
            "A standalone return lays out its target before its source");
        Throws<ArgumentException>(
            () => new SankeyChartData(nodes, [back, forward with { Direction = SankeyLinkDirection.Return }]),
            "Conflicting explicit directions are rejected");
        Throws<ArgumentException>(
            () => new SankeyChartData(nodes, [forward with { TargetKey = "b" }]), "A positive self-loop cannot be forced forward");
        Throws<ArgumentException>(
            () => new SankeyChartData(nodes, [back with { Direction = (SankeyLinkDirection)99 }]), "Unknown directions are rejected");
        chart.Data = new SankeyChartData(nodes, [back with { TargetKey = "a" }, forward with { TargetKey = "b", Value = 0 }]);
        Assert(Loops().Length == 1, "A self-return is valid and zero links impose no column constraints");
        placement.SelectedIndex = 0;
        chart.NodeLabelPlacement = SankeyNodeLabelPlacement.InNode;
        chart.Data = null;
        Assert(Loops().Length == 2 && chart.TrySelectLink("recheck"), "Clearing Data restores the inline returns");
    }

    private static void VerifyFunnelGallery(Control[] controls)
    {
        var chart = controls.OfType<FunnelChart>().Single(item => item.Name == "Diagram");
        var alignment = controls.OfType<ComboBox>().Single(item => item.Name == "AlignmentBox");
        var taper = controls.OfType<ToggleSwitch>().Single(item => item.Name == "TaperSwitch");
        var radius = controls.OfType<Slider>().Single(item => item.Name == "RadiusSlider");
        var plot = Descendants(chart).OfType<Canvas>().Single(canvas => canvas.Name == "PART_Plot");
        var stages = plot.Children.OfType<ChartPath>().ToArray();
        Assert(
            stages.Length == 5 && plot.Children.OfType<TextBlock>().Any(label => label.Text == "Paid"),
            "The funnel renders all five stages with their labels");
        var switchLabels = controls.OfType<ToggleSwitch>().Single(item => item.Name == "LabelsSwitch");
        switchLabels.IsOn = false;
        Assert(
            chart.DataLabel is { IsVisible: false, Mode: ChartLabelMode.LabelAndValue } && !plot.Children.OfType<TextBlock>().Any(),
            "Hiding both funnel columns preserves the configured label mode");
        switchLabels.IsOn = true;
        Assert(plot.Children.OfType<TextBlock>().Count() == 10, "Automatic funnel labels keep names and values separate");
        var top = ((PathGeometry)stages[0].Data).Figures.Single();
        Assert(
            top.Segments.OfType<QuadraticBezierSegment>().Count() == 4 && top.Segments.OfType<BezierSegment>().Count() == 1,
            "The side-aligned funnel combines rounded corners with an eased taper");
        var originalRadius = radius.Value;
        radius.Value = 0;
        top = ((PathGeometry)plot.Children.OfType<ChartPath>().First().Data).Figures.Single();
        var topRight = ((LineSegment)top.Segments[0]).Point;
        var bottomLeft = ((LineSegment)top.Segments[2]).Point;
        Assert(
            top.Segments[1] is BezierSegment curve
            && top.Segments[3] is LineSegment
            && curve.Point1.X == topRight.X
            && curve.Point2.X == curve.Point3.X
            && curve.Point3.X - bottomLeft.X < topRight.X - top.StartPoint.X
            && ReadChartContext(chart, new Point(plot.ActualWidth / 2, (top.StartPoint.Y + bottomLeft.Y) / 2)) is
                [{ Label: "Site visits", Value: 24000, CategoryIndex: 0 }],
            "The funnel eases its tapered edge without affecting the first stage readout");
        Assert(bottomLeft.X == top.StartPoint.X, "Left-aligned stages taper along a shared straight left edge");
        alignment.SelectedIndex = 2;
        top = ((PathGeometry)plot.Children.OfType<ChartPath>().First().Data).Figures.Single();
        Assert(
            top.Segments[1] is LineSegment right
            && top.Segments[3] is BezierSegment
            && Near(right.Point.X, ((LineSegment)top.Segments[0]).Point.X),
            "Right-aligned stages taper along a shared straight right edge");
        alignment.SelectedIndex = 1;
        top = ((PathGeometry)plot.Children.OfType<ChartPath>().First().Data).Figures.Single();
        Assert(
            top.Segments[1] is BezierSegment centered
            && top.Segments[3] is BezierSegment
            && Near(
                (top.StartPoint.X + ((LineSegment)top.Segments[0]).Point.X) / 2,
                (centered.Point3.X + ((LineSegment)top.Segments[2]).Point.X) / 2),
            "Centered stages ease both edges around their shared midpoint");
        taper.IsOn = false;
        top = ((PathGeometry)plot.Children.OfType<ChartPath>().First().Data).Figures.Single();
        Assert(
            chart.StageShape == FunnelStageShape.Rectangle && top.Segments.All(segment => segment is LineSegment),
            "The gallery toggle produces rectangular bands");
        radius.Value = originalRadius;
        top = ((PathGeometry)plot.Children.OfType<ChartPath>().First().Data).Figures.Single();
        Assert(
            top.Segments.OfType<QuadraticBezierSegment>().Count() == 4 && !top.Segments.OfType<BezierSegment>().Any(),
            "Rectangular funnels support rounded corners");
        taper.IsOn = true;
        alignment.SelectedIndex = 0;

        var flow = controls.OfType<FunnelChart>().Single(item => item.Name == "CohortFlow");
        var flowPlot = Descendants(flow).OfType<Canvas>().Single(canvas => canvas.Name == "PART_Plot");
        var geometry = flowPlot.Children.OfType<ChartPath>().Select(path => path.Data).ToArray();
        var ribbons = geometry.OfType<PathGeometry>().ToArray();
        var stops = geometry.OfType<RectangleGeometry>().ToArray();
        Assert(
            flow.Data?.Stages[0].Value == 1620
            && ribbons.Length == 3
            && stops.Length == 5
            && ribbons.All(ribbon => ribbon.Figures.Single().Segments.OfType<BezierSegment>().Count() == 8),
            "Cohort data sums stage totals and draws three continuous ribbons across five stages");
        flow.DataLabel = new ChartLabel { Mode = ChartLabelMode.Label };
        Assert(
            flowPlot.Children.OfType<TextBlock>().Count() == 5
            && flowPlot.Children.OfType<TextBlock>().Any(label => label.Text == "Closed"),
            "The flow presentation can show a single row of stage names");
        flow.DataLabel.Mode = ChartLabelMode.Value;
        flow.DataLabel.ValueFormat = "0' tickets'";
        Assert(
            flowPlot.Children.OfType<TextBlock>().Any(label => label.Text == "774 tickets"),
            "Automatic flow captions support value-only mode and label formatting");
        flow.ClearValue(ChartBase.DataLabelProperty);
        var closed = stops[^1].Rect;
        Assert(
            ReadChartContext(flow, new Point(closed.Left + closed.Width / 2, closed.Top + closed.Height / 2)) is
                [{ Label: "Closed", Value: 774, CategoryIndex: 4 }], "The flow inspector targets the stage total at the selected column");
        var legend = Descendants(flow).OfType<Grid>().Single(grid => grid.Name == "PART_Legend");
        var cohortLabels = Descendants(legend).OfType<TextBlock>().Where(label => label.Text is "Web" or "Email" or "Chat").ToArray();
        Assert(
            legend.Visibility == Visibility.Visible
            && cohortLabels.Length == 3
            && cohortLabels.All(label =>
                label.TransformToVisual(legend).TransformPoint(new Point(0, label.ActualHeight)).Y <= legend.ActualHeight + 1),
            "The flow shows all three cohort labels within the legend");
        ChartPalette.SetColors(chart, ChartPalette.Sunset);
        Assert(
            plot.Children.OfType<ChartPath>().Count(path => path.Fill is LinearGradientBrush) == stages.Length,
            "Sunset fills each funnel stage");
        ChartPalette.SetColors(chart, null);
        Assert(
            ChartPalette.GetColors(flow) == ChartPalette.Papaya
            && flowPlot.Children.OfType<ChartPath>().Count(path => path.Fill is LinearGradientBrush) == ribbons.Length
            && Descendants(legend).OfType<Rectangle>().Count(mark => mark.Fill is LinearGradientBrush) == ribbons.Length,
            "The bound Papaya palette fills the cohort ribbons and their legend swatches");
        Throws<ArgumentException>(
            () => FunnelChartData.FromSeries(["A", "B"], new FunnelChartSeries("Group", [4])),
            "Funnel data requires every cohort to provide a value at each stage");
        Throws<ArgumentException>(
            () => new FunnelChartData(new FunnelChartStage("Invalid", double.NaN)), "Funnel data rejects non-finite counts");
    }

    private static void VerifyHierarchyChartData()
    {
        var deferred = HierarchyChartNode.CreateDeferredBranch("packages", "Packages", 40);
        var tools = new HierarchyChartNode("tools", "Tools", 8);
        HierarchyChartNode[] children = [deferred, tools];
        var data = new HierarchyChartData(new HierarchyChartNode("workspace", "Workspace", children));
        children[0] = tools;
        Assert(
            data.Root.Value == 48 && data.FindNode("packages") == deferred && deferred.IsDeferred && deferred.Children.Count == 0,
            "A deferred branch contributes its known total before any child nodes exist");

        var loaded = data.WithChildren("packages", new("nuget", "NuGet", 25), new("npm", "npm", 17));
        Assert(
            data.Root.Value == 48
            && deferred.IsDeferred
            && loaded.Root.Value == 50
            && loaded.FindNode("packages") is { Value: 42, IsDeferred: false }
            && loaded.FindNode("nuget") is { Value: 25 }
            && ReferenceEquals(loaded.FindNode("tools"), tools),
            "Loading children updates the ancestor weights and reuses untouched branches");
        Throws<ArgumentException>(
            () => data.WithChildren("packages", new HierarchyChartNode("tools", "Other", 8)),
            "Loading children rejects duplicate keys elsewhere in the hierarchy");
        Throws<ArgumentOutOfRangeException>(
            () => HierarchyChartNode.CreateDeferredBranch("invalid", "Invalid", double.NaN), "Deferred totals must be finite");
        Throws<ArgumentException>(
            () => new HierarchyChartNode(
                "overflow", "Overflow", new HierarchyChartNode("first", "First", double.MaxValue),
                new HierarchyChartNode("second", "Second", double.MaxValue)), "Hierarchy branch totals must be finite");
    }

    private static async Task VerifyHierarchyLabelContrastAsync(Grid host)
    {
        var leaf = new HierarchyChartNode("leaf", "Leaf", 8);
        var branch = new HierarchyChartNode("branch", "Branch", leaf);
        var data = new HierarchyChartData(new HierarchyChartNode("root", "Root", branch));
        var highContrast = new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast;
        var windowText = new Windows.UI.ViewManagement.UISettings().UIElementColor(Windows.UI.ViewManagement.UIElementType.WindowText);
        foreach (var chart in new HierarchyChartBase[] { new TreemapChart { Data = data }, new IcicleChart { Data = data } })
        {
            chart.Width = 360;
            chart.Height = 300;
            chart.Foreground = new SolidColorBrush(Microsoft.UI.Colors.Red);
            chart.DataLabel = new ChartLabel { Mode = ChartLabelMode.LabelAndValue };
            host.Children.Add(chart);
            try
            {
                await WaitForAsync(() => chart.IsLoaded && Descendants(chart).OfType<TextBlock>().Any(label => label.Text == "Leaf"));
                var plot = Descendants(chart).OfType<Canvas>().Single(canvas => canvas.Name == "PART_Plot");
                foreach (var (mode, color) in new[]
                         {
                             (ChartLabelContrastMode.Light, Microsoft.UI.Colors.White),
                             (ChartLabelContrastMode.Dark, Microsoft.UI.Colors.Black),
                             (ChartLabelContrastMode.Foreground, Microsoft.UI.Colors.Red),
                         })
                {
                    chart.DataLabel.ContrastMode = mode;
                    var labels = Descendants(plot).OfType<TextBlock>().ToArray();
                    Assert(
                        labels.Any(label => label.Text == "Leaf")
                        && labels.Any(label => label.Text == "Branch")
                        && labels.All(label =>
                            label.Foreground is SolidColorBrush brush && brush.Color == (highContrast ? windowText : color)),
                        $"{chart.GetType().Name} automatic node labels and values honor {mode} and system contrast");
                }
            }
            finally
            {
                host.Children.Remove(chart);
            }
        }
    }

    private static void VerifyTreemapLayouts()
    {
        HierarchyChartNode[] nodes =
        [
            new("one", "One", 3e-310), new("two", "Two", 1e-310), new("zero", "Zero", 0),
            new("three", "Three", 2e-310), new("four", "Four", 1e-310)
        ];
        var frame = new Rect(9, 17, 160, 100);
        var total = nodes.Sum(node => node.Value);
        const double epsilon = 0.0001;
        Assert(
            TreemapLayouts.Squarified.Arrange(nodes, frame, 1).Select(item => item.NodeIndex).SequenceEqual(new[] { 0, 3, 1, 4 }),
            "Squarified places larger nodes first and keeps the input order of ties");

        foreach (var (name, layout) in new[]
                 {
                     ("Squarified", TreemapLayouts.Squarified), ("Slice and Dice", TreemapLayouts.SliceAndDice),
                     ("Binary", TreemapLayouts.Binary)
                 })
        {
            var placements = layout.Arrange(nodes, frame, 1);
            Assert(
                placements.Select(item => item.NodeIndex).Order().SequenceEqual(new[] { 0, 1, 3, 4 })
                && placements.All(item =>
                    Math.Abs((item.Bounds.Width * item.Bounds.Height) / (frame.Width * frame.Height) - nodes[item.NodeIndex].Value / total)
                    < epsilon), $"{name} produces one tile per positive node with proportional area");
            Assert(
                placements.All(item =>
                    item.Bounds.Left >= frame.Left - epsilon
                    && item.Bounds.Top >= frame.Top - epsilon
                    && item.Bounds.Right <= frame.Right + epsilon
                    && item.Bounds.Bottom <= frame.Bottom + epsilon)
                && placements
                    .SelectMany((first, index) => placements.Skip(index + 1).Select(second => (First: first.Bounds, Second: second.Bounds)))
                    .All(pair => Math.Min(pair.First.Right, pair.Second.Right) - Math.Max(pair.First.Left, pair.Second.Left) <= epsilon
                                 || Math.Min(pair.First.Bottom, pair.Second.Bottom) - Math.Max(pair.First.Top, pair.Second.Top) <= epsilon),
                $"{name} keeps siblings inside their frame without overlap");
        }

        var columns = TreemapLayouts.SliceAndDice.Arrange(nodes, frame, 1);
        var rows = TreemapLayouts.SliceAndDice.Arrange(nodes, frame, 2);
        Assert(
            columns.Select(item => item.NodeIndex).SequenceEqual(new[] { 0, 1, 3, 4 })
            && rows.Select(item => item.NodeIndex).SequenceEqual(new[] { 0, 1, 3, 4 })
            && columns.All(item => Near(item.Bounds.Height, frame.Height))
            && rows.All(item => Near(item.Bounds.Width, frame.Width)),
            "Slice and Dice alternates columns and rows while preserving input order");
        var binary = TreemapLayouts.Binary.Arrange(nodes, frame, 1);
        Assert(
            Near(binary[0].Bounds.Left, binary[1].Bounds.Left)
            && binary[0].Bounds.Top < binary[1].Bounds.Top
            && binary[1].Bounds.Right <= binary[2].Bounds.Left + epsilon, "Binary partitions along the longer side of each subrectangle");
    }

    private static async Task VerifyTreemapGalleryAsync(Control[] controls)
    {
        var chart = controls.OfType<TreemapChart>().Single(item => item.Name == "Folders");
        var layouts = controls.OfType<ComboBox>().Single(item => item.Name == "LayoutBox");
        var levels = controls.OfType<ComboBox>().Single(item => item.Name == "LevelsBox");
        var load = controls.OfType<Button>().Single(item => item.Name == "LoadPackageFoldersButton");
        var plot = Descendants(chart).OfType<Canvas>().Single(canvas => canvas.Name == "PART_Plot");
        var tiles = plot.Children.OfType<Rectangle>().Count(item => item.Fill is not null);
        Assert(
            tiles > 5 && chart.Data?.Root.Value == 144 && chart.Data.FindNode("packages") is { IsDeferred: true, Value: 40 },
            "The folder gallery mixes nested tiles with a deferred package summary");
        Assert(
            chart.TryGetTileBounds("packages", out var packageTile)
            && packageTile.Width > 0
            && packageTile.Left > 0
            && packageTile.Right < chart.ActualWidth
            && !chart.TryGetTileBounds("workspace", out _),
            "Treemap exposes a drill-down anchor in control coordinates only for visible tiles");
        var packageCenter = chart.TransformToVisual(plot).TransformPoint(
            new Point(packageTile.Left + packageTile.Width / 2, packageTile.Top + packageTile.Height / 2));
        Assert(
            ChartContextMenu.GetProvider(chart) is not null
            && ReadChartPoints(chart, packageCenter) is
            [
                {
                    Kind: ChartDataPointKind.HierarchyNode, Key: "packages",
                    Context: { Item: HierarchyChartNode { Key: "packages", IsDeferred: true }, Value: 40 }
                }
            ], "The Treemap context menu targets the deferred node and its raw value");
        var projectFrame = Tiles()[0];
        var valueOpacity = new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast ? 1 : 0.83;
        Assert(
            chart.TryGetTileBounds("projects", out var projects)
            && chart.TryGetTileBounds("web", out var web)
            && Near(web.Left - projects.Left, 8)
            && projects.Right - web.Right >= 7.9
            && web.Top - projects.Top >= 24
            && projectFrame.RadiusX > 0
            && projectFrame.Stroke is not null
            && plot.Children.OfType<Grid>().Any(grid => Near(Canvas.GetLeft(grid), Canvas.GetLeft(projectFrame) + 8)
                                                        && grid.Children is
                                                            [TextBlock { Text: "Projects", Opacity: 1 }, TextBlock { Text: "54 GB" } total]
                                                        && Math.Abs(total.Opacity - valueOpacity) < 0.001),
            "Treemap frames the parent, gives its total secondary emphasis, and insets children");
        Assert(
            !plot.Children.OfType<Line>().Any()
            && plot.Children.OfType<TextBlock>().Any(label => label.Text == "40 GB" && Math.Abs(label.Opacity - valueOpacity) < 0.001),
            "Treemap uses spacing without header dividers and styles leaf sizes as secondary text");

        var spacing = controls.OfType<Slider>().Single(control => control.Name == "TileSpacingSlider");
        var padding = controls.OfType<Slider>().Single(control => control.Name == "BranchPaddingSlider");
        var corners = controls.OfType<NumberBox>().Single(control => control.Name == "CornerRadiusBox");
        var showValues = controls.OfType<ToggleSwitch>().Single(control => control.Name == "ShowValueLabelsSwitch");
        var opacity = controls.OfType<Slider>().Single(control => control.Name == "ValueLabelOpacitySlider");
        Assert(double.IsNaN(chart.TileCornerRadius), "The empty corner radius editor uses automatic rounding");

        layouts.SelectedIndex = 1;
        spacing.Value = 10;
        padding.Value = 14;
        corners.Value = 0;
        opacity.Value = 0.62;
        await WaitForAsync(() =>
            chart.TileSpacing == 10
            && chart.BranchPadding == 14
            && chart.TileCornerRadius == 0
            && Math.Abs(chart.ValueLabelOpacity - 0.62) < 0.001);
        Assert(
            chart.TryGetTileBounds("projects", out projects)
            && chart.TryGetTileBounds("packages", out packageTile)
            && chart.TryGetTileBounds("web", out web)
            && Near(packageTile.Left - projects.Right, 10)
            && Near(web.Left - projects.Left, 14)
            && Near(projects.Right - web.Right, 14),
            "Treemap spacing and branch padding independently control sibling gaps and child insets");
        Assert(Tiles().All(tile => tile.RadiusX == 0 && tile.RadiusY == 0), "A corner radius of zero squares every tile");
        var opacityWithTheme = valueOpacity == 1 ? 1 : 0.62;
        Assert(
            plot.Children.OfType<TextBlock>().Any(label => label.Text == "40 GB" && Math.Abs(label.Opacity - opacityWithTheme) < 0.001),
            "Treemap applies custom size label opacity with full opacity in contrast themes");

        showValues.IsOn = false;
        await WaitForAsync(() => chart.DataLabel?.Mode == ChartLabelMode.Label);
        Assert(
            !Descendants(plot).OfType<TextBlock>().Any(label => label.Text.EndsWith(" GB", StringComparison.Ordinal))
            && Descendants(plot).OfType<TextBlock>().Any(label => label.Text == "Projects"),
            "Turning size labels off keeps folder names visible");

        spacing.Value = 2;
        padding.Value = 8;
        corners.Value = double.NaN;
        showValues.IsOn = true;
        opacity.Value = 0.83;
        layouts.SelectedIndex = 0;
        await WaitForAsync(() =>
            chart.TileSpacing == 2
            && chart.BranchPadding == 8
            && double.IsNaN(chart.TileCornerRadius)
            && chart.DataLabel?.Mode == ChartLabelMode.LabelAndValue
            && Math.Abs(chart.ValueLabelOpacity - 0.83) < 0.001);

        levels.SelectedIndex = 0;
        Assert(
            chart.MaxDepth == 1 && plot.Children.OfType<Rectangle>().Count(item => item.Fill is not null) == 5,
            "The level picker collapses the treemap to five top-level folders");
        var squarified = Tiles();
        layouts.SelectedIndex = 1;
        var slices = Tiles();
        Assert(
            chart.Layout == TreemapLayouts.SliceAndDice
            && slices.Length == squarified.Length
            && slices.Select(tile => ((SolidColorBrush)tile.Fill).Color)
                .SequenceEqual(squarified.Select(tile => ((SolidColorBrush)tile.Fill).Color))
            && slices.All(tile => Near(tile.Height + 2, plot.ActualHeight))
            && squarified.Any(tile => !Near(tile.Height + 2, plot.ActualHeight)),
            "The gallery switches to columns while retaining each folder's color");
        layouts.SelectedIndex = 2;
        Assert(
            chart.Layout == TreemapLayouts.Binary && Tiles().Any(tile => !Near(tile.Height + 2, plot.ActualHeight)),
            "The gallery can switch to Binary during layout");
        layouts.SelectedIndex = 1;
        levels.SelectedIndex = 2;
        var beforeLoad = Tiles().Length;
        var invoke = (IInvokeProvider)FrameworkElementAutomationPeer.CreatePeerForElement(load)!.GetPattern(PatternInterface.Invoke)!;
        invoke.Invoke();
        await WaitForAsync(() => chart.Data?.FindNode("nuget") is not null);
        Assert(
            chart.Data?.Root.Value == 144
            && chart.Data.FindNode("packages") is { IsDeferred: false, Value: 40 }
            && Tiles().Length > beforeLoad, "Loading package details under Slice and Dice retains the already-known folder size");

        levels.SelectedIndex = 0;
        chart.Layout = new ReverseTreemapLayout();
        var custom = Tiles();
        Assert(
            custom.Length == slices.Length
            && Canvas.GetLeft(custom[0]) > Canvas.GetLeft(custom[^1])
            && ((SolidColorBrush)custom[0].Fill).Color == ((SolidColorBrush)slices[^1].Fill).Color,
            "Treemap honors custom placement order, resolves node indices, and skips invalid or duplicate entries");
        levels.SelectedIndex = 2;
        Assert(Tiles().Length > custom.Length, "Treemap applies the custom strategy to expanded branches");
        layouts.SelectedIndex = 0;
        Assert(chart.Layout is null, "Selecting the default removes the custom strategy");
        chart.BranchPadding = 10_000;
        Assert(Tiles().Length == 5, "Branches use a single tile when the requested padding leaves no room for children");

        Rectangle[] Tiles() => plot.Children.OfType<Rectangle>().Where(item => item.Fill is not null).ToArray();
    }

    private sealed class ReverseTreemapLayout : ITreemapLayout
    {
        public IReadOnlyList<TreemapPlacement> Arrange(IReadOnlyList<HierarchyChartNode> nodes, Rect bounds, int depth)
        {
            var placements = TreemapLayouts.SliceAndDice.Arrange(nodes, bounds, depth).Reverse().ToList();
            placements.Insert(0, new TreemapPlacement(-1, bounds));
            placements.Insert(1, new TreemapPlacement(0, Rect.Empty));
            placements.Add(placements[2]);
            return placements;
        }
    }

    private static async Task VerifyIcicleGalleryAsync(Control[] controls)
    {
        var chart = controls.OfType<IcicleChart>().Single(item => item.Name == "Folders");
        var direction = controls.OfType<ToggleSwitch>().Single(item => item.Name == "OrientationSwitch");
        var load = controls.OfType<Button>().Single(item => item.Name == "LoadPackageFoldersButton");
        var plot = Descendants(chart).OfType<Canvas>().Single(canvas => canvas.Name == "PART_Plot");
        var values = controls.OfType<ToggleSwitch>().Single(item => item.Name == "ValueLabelsSwitch");
        Assert(
            chart.DataLabel?.Mode == ChartLabelMode.LabelAndValue
            && plot.Children.OfType<TextBlock>().Any(label => label.Text.EndsWith(" GB", StringComparison.Ordinal)),
            "The default icicle presentation includes value labels inside large tiles");
        var levels = controls.OfType<ComboBox>().Single(item => item.Name == "LevelsBox");
        levels.SelectedIndex = 2;
        await WaitForAsync(() => chart.MaxDepth == 3);
        values.IsOn = false;
        await WaitForAsync(() => chart.DataLabel?.Mode == ChartLabelMode.Label);
        Assert(
            plot.Children.OfType<TextBlock>().Any()
            && !plot.Children.OfType<TextBlock>().Any(label => label.Text.EndsWith(" GB", StringComparison.Ordinal)),
            "The icicle can hide tile values while retaining node names");
        values.IsOn = true;
        ChartPalette.SetColors(chart, ChartPalette.Sunset);
        var vertical = Tiles();
        Assert(
            vertical[0].Fill is SolidColorBrush
            && vertical[1].Fill is LinearGradientBrush branch
            && branch.EndPoint == new Point(0, 1)
            && vertical[2].Fill is LinearGradientBrush child
            && child.GradientStops[0].Color != branch.GradientStops[0].Color,
            "Icicle gradients preserve the neutral root and shade nested tiles by depth");
        Assert(
            chart.Orientation == Orientation.Vertical
            && vertical.Length == 17
            && Near(vertical[0].Width + 2, plot.ActualWidth)
            && Near(vertical[1].Width + 2, plot.ActualWidth * 0.375)
            && Near(Canvas.GetLeft(vertical[1]), Canvas.GetLeft(vertical[2]))
            && Canvas.GetTop(vertical[2]) > Canvas.GetTop(vertical[1]),
            "The vertical icicle aligns a weighted branch and its children on successive rows");

        direction.IsOn = true;
        var horizontal = Tiles();
        Assert(
            horizontal[1].Fill is LinearGradientBrush rotated && rotated.EndPoint == new Point(1, 0),
            "Icicle gradients follow the horizontal level direction");
        ChartPalette.SetColors(chart, null);
        Assert(
            chart.Orientation == Orientation.Horizontal
            && horizontal.Length == vertical.Length
            && Near(horizontal[0].Height + 2, plot.ActualHeight)
            && Near(horizontal[1].Height + 2, plot.ActualHeight * 0.375)
            && Near(Canvas.GetTop(horizontal[1]), Canvas.GetTop(horizontal[2]))
            && Canvas.GetLeft(horizontal[2]) > Canvas.GetLeft(horizontal[1]),
            "The horizontal icicle advances levels by column and sizes branches along the vertical axis");

        const int packages = 9;
        Assert(
            chart.Data?.FindNode("packages") is { IsDeferred: true, Value: 40 }
            && Near(horizontal[packages].Height + 2, plot.ActualHeight * (40d / 144)),
            "The package branch occupies its known share while details are deferred");
        Assert(
            chart.TryGetTileBounds("packages", out var packageTile)
            && Near(packageTile.Height, horizontal[packages].Height)
            && packageTile.X > Canvas.GetLeft(horizontal[packages])
            && !chart.TryGetTileBounds("nuget", out _), "Icicle exposes the horizontal tile anchor before deferred children arrive");
        var invoke = (IInvokeProvider)FrameworkElementAutomationPeer.CreatePeerForElement(load)!.GetPattern(PatternInterface.Invoke)!;
        invoke.Invoke();
        await WaitForAsync(() => chart.Data?.FindNode("nuget") is not null);
        var expanded = Tiles();
        Assert(
            chart.Data?.Root.Value == 144
            && chart.Data.FindNode("packages") is { IsDeferred: false, Value: 40 }
            && expanded.Length == horizontal.Length + 2
            && Near(expanded[packages].Height, horizontal[packages].Height)
            && Near(expanded[packages + 1].Height + 2, plot.ActualHeight * (24d / 144)),
            "Loading details adds proportional child tiles and preserves the package span");

        chart.MaxDepth = 1;
        Assert(Tiles().Length == 6, "The icicle depth limit keeps the root and the five top-level folders");

        Rectangle[] Tiles() => plot.Children.OfType<Rectangle>().Where(item => item.Fill is not null).ToArray();
    }

    private static async Task VerifySunburstGalleryAsync(Control[] controls)
    {
        var chart = controls.OfType<SunburstChart>().Single(item => item.Name == "Folders");
        var depth = controls.OfType<ComboBox>().Single(item => item.Name == "LevelsBox");
        var rotation = controls.OfType<Slider>().Single(item => item.Name == "StartAngleSlider");
        var load = controls.OfType<Button>().Single(item => item.Name == "LoadPackageFoldersButton");
        var plot = Descendants(chart).OfType<Canvas>().Single(canvas => canvas.Name == "PART_Plot");
        var initial = Segments();
        Assert(
            initial.Length == 17
            && initial[0].Data is EllipseGeometry
            && chart.StartAngle == -90
            && chart.Data?.FindNode("packages") is { IsDeferred: true, Value: 40 },
            "The folder Sunburst displays a root disk, three levels of segments, and a deferred branch");
        var presenter = typeof(SunburstChart).GetField("_presenter", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(chart)!;
        var inspector = presenter.GetType().GetField("_inspector", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(presenter)!;
        var show = inspector.GetType().GetMethod("TryShow", BindingFlags.Instance | BindingFlags.NonPublic)!;
        object?[] selection = [9, null, true, false];
        Assert(
            show.Invoke(inspector, selection) is true
            && selection[1] is string readout
            && readout.StartsWith("Workspace / Packages", StringComparison.Ordinal)
            && readout.Contains(ChartText.Get("ChildDetailsPending"), StringComparison.Ordinal)
            && plot.Children.OfType<ChartPath>().Count(path => path.Fill is null && path.Visibility == Visibility.Visible) == 2,
            "Inspecting a deferred Sunburst segment outlines it and reports its pending children");
        ChartInspection.SetIsEnabled(chart, false);
        ChartInspection.SetIsEnabled(chart, true);
        var center = ((EllipseGeometry)initial[0].Data).Center;
        var projects = Figure(initial[1]);
        var projectEnd = (ArcSegment)projects.Segments[0];
        var projectLabel = RingLabels().First();
        var radius = projectEnd.Size.Width;
        var innerRadius = ((ArcSegment)projects.Segments[2]).Size.Width;
        Assert(
            projectLabel.Data is PathGeometry { Figures.Count: > 1 } text
            && text.Figures.SelectMany(figure => ((PolyLineSegment)figure.Segments[0]).Points).All(point =>
            {
                var distance = Math.Sqrt(Math.Pow(point.X - center.X, 2) + Math.Pow(point.Y - center.Y, 2));
                return distance > innerRadius
                       && distance < radius
                       && Angle(point) > Angle(projects.StartPoint)
                       && Angle(point) < Angle(projectEnd.Point);
            })
            && plot.Children.OfType<StackPanel>().Single().Children.OfType<TextBlock>()
                .All(label => label.FontWeight.Weight == Microsoft.UI.Text.FontWeights.Normal.Weight),
            "Sunburst draws a regular center label and keeps the curved project label inside its sector");
        var web = Figure(initial[2]);
        var webEnd = (ArcSegment)web.Segments[0];
        Assert(
            webEnd.Size.Width > projectEnd.Size.Width
            && Math.Abs(Angle(projects.StartPoint) + 90) < 1
            && Math.Abs(Angle(projectEnd.Point) - Angle(projects.StartPoint) - 135) < 2
            && Math.Abs(Angle(web.StartPoint) + 90) < 1
            && Math.Abs(Angle(webEnd.Point) - Angle(web.StartPoint) - 65) < 2,
            "Ring radius encodes depth and segment angles match parent and child weights");

        rotation.Value = 0;
        await WaitForAsync(() => chart.StartAngle == 0);
        Assert(Math.Abs(Angle(Figure(Segments()[1]).StartPoint)) < 1, "Changing the start angle rotates the first segment");
        depth.SelectedIndex = 0;
        Assert(
            chart.MaxDepth == 1 && Segments().Length == 6 && !chart.TryGetTileBounds("web", out _),
            "The depth picker keeps the root and first ring");
        depth.SelectedIndex = 2;
        Assert(chart.TryGetTileBounds("packages", out var deferredBounds), "A deferred branch has a visible zoom anchor");
        var invoke = (IInvokeProvider)FrameworkElementAutomationPeer.CreatePeerForElement(load)!.GetPattern(PatternInterface.Invoke)!;
        invoke.Invoke();
        await WaitForAsync(() => chart.Data?.FindNode("nuget") is not null);
        Assert(
            Segments().Length == initial.Length + 2
            && chart.TryGetTileBounds("nuget", out _)
            && chart.TryGetTileBounds("packages", out var loadedBounds)
            && loadedBounds.Equals(deferredBounds), "Loading children adds segments and preserves the parent wedge");

        rotation.Value = -90;
        await WaitForAsync(() => chart.StartAngle == -90);
        chart.Data = new HierarchyChartData(FolderSizeSample.Summary.FindNode("build")!);
        var build = Segments();
        var debug = Figure(build[1]);
        var release = Figure(build[2]);
        var top = -Math.PI / 2;
        var split = top + Math.Tau * 16 / 26;
        Assert(
            IsOneDipGap(debug.StartPoint, ((ArcSegment)release.Segments[0]).Point, top)
            && IsOneDipGap(((ArcSegment)debug.Segments[2]).Point, ((LineSegment)release.Segments[1]).Point, top)
            && IsOneDipGap(release.StartPoint, ((ArcSegment)debug.Segments[0]).Point, split)
            && IsOneDipGap(((ArcSegment)release.Segments[2]).Point, ((LineSegment)debug.Segments[1]).Point, split),
            "Both Build output separators are one DIP wide at the inner and outer edges");
        var hitTest = presenter.GetType().GetMethod("HitTest", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var buildOuterRadius = ((ArcSegment)debug.Segments[0]).Size.Width;
        var buildInnerRadius = ((ArcSegment)debug.Segments[2]).Size.Width;
        Assert(
            HitAt(0, buildInnerRadius + 2) == -1
            && HitAt(0, buildOuterRadius - 2) == -1
            && HitAt(0.65, buildInnerRadius + 2) == 1
            && HitAt(-0.65, buildOuterRadius - 2) == 2, "Inspection follows the parallel slice edges near both ends of a separator");

        chart.Data = new HierarchyChartData(new HierarchyChartNode("root", "Root", new HierarchyChartNode("only", "Only", 1)));
        Assert(
            Segments().Length == 2 && Segments()[1].Data is GeometryGroup { Children.Count: 2, FillRule: FillRule.EvenOdd },
            "A single full-width child uses a complete ring with the center cut out");
        chart.Data = new HierarchyChartData(
            new HierarchyChartNode(
                "root", "Root", new HierarchyChartNode("wide", "Wide", 1000), new HierarchyChartNode("tiny", "Tiny", 1)));
        Assert(
            Segments().Length == 3 && RingLabels().Length == 1 && chart.TryGetTileBounds("tiny", out _),
            "Sunburst hides a label in a narrow sector and retains the sector for inspection");
        chart.Data = null;
        Assert(Segments().Length == 0 && !chart.TryGetTileBounds("root", out _), "Clearing the hierarchy removes all segments");

        int HitAt(double offset, double radius) =>
            (int)hitTest.Invoke(presenter, [new Point(center.X + offset, center.Y - radius)])!;

        double Angle(Point point) => Math.Atan2(point.Y - center.Y, point.X - center.X) * 180 / Math.PI;

        static bool IsOneDipGap(Point first, Point second, double axis) =>
            Math.Abs(Math.Abs((second.X - first.X) * Math.Sin(axis) - (second.Y - first.Y) * Math.Cos(axis)) - 1) < 0.002;

        ChartPath[] Segments() => plot.Children.OfType<ChartPath>().Where(path => path.Fill is not null).ToArray();
        ChartPath[] RingLabels() => plot.Children.OfType<Canvas>().Single().Children.OfType<ChartPath>().ToArray();
        static PathFigure Figure(ChartPath path) => ((PathGeometry)path.Data).Figures.Single();
    }

    private static void VerifyLiveHistoryBoundaries()
    {
        var graph = new LiveAreaGraph { TransitionDuration = TimeSpan.Zero };
        var color = Color.FromArgb(255, 0, 120, 212);
        graph.AddSeries("Signal", color, color);
        var first = DateTimeOffset.MinValue;
        graph.AppendSample(first, 10);
        graph.HistoryDuration = TimeSpan.MaxValue;
        graph.AppendSample(DateTimeOffset.UnixEpoch, 20);

        var read = typeof(LiveAreaGraph).GetMethod(
            "TryGetValuesAtTimeCore", BindingFlags.NonPublic | BindingFlags.Instance, binder: null,
            [typeof(DateTimeOffset), typeof(double[]).MakeByRefType()], modifiers: null)!;
        object?[] args = [first, null];
        Assert((bool)read.Invoke(graph, args)! && ((double[])args[1]!)[0] == 10, "Maximum history retains the earliest sample");
        args[0] = DateTimeOffset.UnixEpoch;
        Assert(
            (bool)read.Invoke(graph, args)! && ((double[])args[1]!)[0] == 20, "Appending after the earliest sample preserves new values");

        var inspect = typeof(LiveAreaGraph).GetMethod("GetInspectionTimestampCore", BindingFlags.NonPublic | BindingFlags.Static)!;
        var end = DateTimeOffset.MaxValue;
        Assert(
            (DateTimeOffset)inspect.Invoke(null, [0d, 1d, end, TimeSpan.MaxValue])! == first,
            "Inspection clamps the left edge to the earliest instant");
        Assert(
            (DateTimeOffset)inspect.Invoke(null, [1d, 1d, end, TimeSpan.MaxValue])! == end, "Inspection reaches the exact latest instant");
    }

    private static void VerifyLiveSmoothing(bool disableMotion = false)
    {
        var graph = new LiveAreaGraph { Interpolation = LiveGraphInterpolation.Smooth };
        if (disableMotion)
        {
            ChartMotion.SetMode(graph, ChartAnimationMode.Never);
        }

        var animationsEnabled = !disableMotion && new Windows.UI.ViewManagement.UISettings().AnimationsEnabled;
        var color = Color.FromArgb(255, 0, 120, 212);
        graph.AddSeries("Signal", color, color);
        var read = typeof(LiveAreaGraph).GetMethod(
            "TryGetValuesAtTimeCore", BindingFlags.NonPublic | BindingFlags.Instance, binder: null,
            [typeof(DateTimeOffset), typeof(double[]).MakeByRefType()], modifiers: null)!;
        var origin = DateTimeOffset.UtcNow.AddSeconds(-5);

        double At(int milliseconds)
        {
            object?[] args = [origin.AddMilliseconds(milliseconds), null];
            return (bool)read.Invoke(graph, args)! ? ((double[])args[1]!)[0] : double.NaN;
        }

        graph.AppendSample(origin, 0);
        graph.AppendSample(origin.AddMilliseconds(500), 30);
        var history = At(900);
        var previous = At(999);
        var current = At(1000);
        graph.AppendSample(origin.AddMilliseconds(1000), 60);
        var next = At(1001);
        if (animationsEnabled)
        {
            Assert(At(900) == history && At(1000) == current, "Retargeting the smoothed live plot preserves earlier values and the join");
            Assert(
                next > current && current > previous && Math.Abs((next - current) - (current - previous)) < 0.001,
                "The smoothed live plot carries its slope into a continuing trend");
        }
        else
        {
            Assert(
                history == 30 && At(900) == history && previous == 30 && current == 30 && At(1000) == 60 && next == 60,
                "Reduced motion preserves history and applies the new sample immediately");
        }

        var reversal = At(1150);
        graph.AppendSample(origin.AddMilliseconds(1150), 10);
        if (animationsEnabled)
        {
            Assert(
                At(1150) == reversal
                && Enumerable.Range(0, 10).All(index => At(1150 + index * 50) >= 10 && At(1150 + index * 50) <= reversal)
                && At(1600) == 10, "A reversed trend stays between the plotted value and the new target");
        }
        else
        {
            Assert(At(1149) == 60 && At(1150) == 10 && At(1600) == 10, "Reduced motion applies a reversed trend immediately");
        }

        graph.Interpolation = LiveGraphInterpolation.Eased;
        Assert(At(950) == 30, "Changing the interpolation mode redraws retained samples");
        graph.Interpolation = LiveGraphInterpolation.Smooth;
        graph.TransitionDuration = TimeSpan.Zero;
        graph.AppendSample(origin.AddMilliseconds(1150), 77);
        Assert(At(1150) == 77, "Zero duration still applies immediate samples at duplicate timestamps");
    }

    private static async Task VerifyMarkersAsync(Control[] controls)
    {
        VerifyEmbeddedExample(controls, "Markers");
        var chart = controls.OfType<LineChart>().Single(item => item.Name == "MarkersChart");
        Assert(chart.Palette is { Count: 4, HasGradients: false }, "The marker example generates four category colors");
        var slider = controls.OfType<Slider>().Single(item => item.Name == "SymbolSize");
        var plot = GetLinePlot(chart);
        var legend = Descendants(chart).OfType<Grid>().Single(grid => grid.Name == "PART_Legend");
        var original = chart.Data!;
        ChartPath[] Symbols() => plot.Children.OfType<ChartPath>().Where(path => path.Fill is not null).ToArray();
        var symbols = Symbols();
        Assert(
            symbols.Length == 28
            && symbols.Count(path => path.Data is EllipseGeometry) == 7
            && symbols.Count(path => path.Data is RectangleGeometry) == 7
            && symbols.Count(path => path.Data is PathGeometry polygon && polygon.Figures[0].Segments.Count == 3) == 7
            && symbols.Count(path => path.Data is PathGeometry triangle && triangle.Figures[0].Segments.Count == 2) == 7,
            "The marker example renders four distinct shapes on the same plot");
        Assert(
            Descendants(legend).OfType<ChartPath>().Count(path => path.Fill is not null) == 4, "Legend symbols follow the marker shapes");
        Assert(
            plot.Children.OfType<Line>().Any(line => line.StrokeThickness == 1.5 && line.StrokeDashCap == PenLineCap.Round)
            && plot.Children.OfType<Line>().Any(line => line.StrokeDashArray is { Count: 2 } dashes && dashes[0] == 3 && dashes[1] == 2),
            "Dotted grid lines and the dashed inspection guide use independent pens");
        slider.Value = 16;
        await WaitForAsync(() => Symbols().Any(path => path.Data is EllipseGeometry { RadiusX: 8 }));
        Assert(
            Symbols().Any(path => path.Data is RectangleGeometry square && square.Rect.Width == 16)
            && Symbols().All(path => path.StrokeThickness == 1.5), "Resizing markers preserves their outline pens");
        ChartSeriesVisibility.SetVisible(chart, 1, false);
        Assert(
            Symbols().Length == 21 && !Symbols().Any(path => path.Data is RectangleGeometry),
            "Hiding the square series removes its markers");
        ChartSeriesVisibility.SetVisible(chart, 1, true);
        slider.Value = 12;
        await WaitForAsync(() => chart.Data!.Series[0].Marker?.Size == original.Series[0].Marker?.Size);
    }

    private static async Task VerifyChartFillsAsync(Control[] controls)
    {
        VerifyEmbeddedExample(controls, "Fills");
        var slider = controls.OfType<Slider>().Single(item => item.Name == "AreaOpacity");
        Canvas Plot(string name) => GetLinePlot(controls.OfType<LineChart>().Single(chart => chart.Name == name + "FillChart"));
        ChartPath Area(string name) => Plot(name).Children.OfType<ChartPath>().Single(path => path.Fill is not null);
        Brush Stroke() => Plot("Stops").Children.OfType<ChartPath>().Single(path => path.Stroke is not null).Stroke;
        Assert(
            Area("Solid").Fill is SolidColorBrush
            && Area("Linear").Fill is LinearGradientBrush linear
            && linear.EndPoint == new Point(0, 1)
            && Area("Stops").Fill is LinearGradientBrush custom
            && custom.GradientStops.Count == 4
            && custom.GradientStops[0].Color == Microsoft.UI.Colors.Teal
            && Math.Abs(custom.GradientStops[1].Offset - 0.35) < 0.000001
            && custom.GradientStops[1].Color == Microsoft.UI.Colors.MediumSeaGreen
            && Math.Abs(custom.GradientStops[2].Offset - 0.7) < 0.000001
            && custom.GradientStops[2].Color == Microsoft.UI.Colors.Goldenrod
            && custom.GradientStops[3].Color == Microsoft.UI.Colors.OrangeRed
            && custom.EndPoint == new Point(1, 0)
            && Area("Palette").Fill is LinearGradientBrush palette
            && palette.GradientStops.Count == 2, "The fill sample shows solid, vertical gradient, horizontal stops and palette brushes");
        Assert(
            Stroke() is LinearGradientBrush edge && edge.GradientStops.Count == 4 && edge.Opacity == 1,
            "The pen uses the same gradient at full opacity");
        slider.Value = 25;
        await WaitForAsync(() => Area("Stops").Opacity == 0.25);
        Assert(
            Area("Solid").Opacity == 0.25 && Area("Linear").Opacity == 0.25 && Area("Palette").Opacity == 0.25 && Stroke().Opacity == 1,
            "Adjusting area opacity preserves line opacity");
        slider.Value = 65;
    }

    private static async Task VerifyLineStylesAsync(Control[] controls)
    {
        VerifyEmbeddedExample(controls, "Styles");
        var chart = controls.OfType<LineChart>().Single(item => item.Name == "StylesChart");
        var slider = controls.OfType<Slider>().Single(item => item.Name == "PenThickness");
        var legend = Descendants(chart).OfType<Grid>().Single(grid => grid.Name == "PART_Legend");
        var plot = GetLinePlot(chart);
        Assert(
            chart.Data is null && chart.Series.Count == 6 && chart.Series.All(series => series.Points.Count == 5),
            "The stroke gallery declares its traces inline with implicit X coordinates");
        var lines = plot.Children.OfType<ChartPath>().ToArray();
        var keys = Descendants(legend).OfType<Line>().ToArray();
        Assert(
            lines.Length == 6
            && keys.Length == 6
            && lines[2].StrokeDashCap == PenLineCap.Round
            && lines[2].StrokeDashArray.SequenceEqual(new double[] { 0, 2 })
            && lines[5].StrokeDashArray.SequenceEqual(new double[] { 6, 2, 1, 2 }),
            "The line styles card draws round dots and the custom pattern");
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index];
            var key = keys[index];
            Assert(
                line.StrokeThickness == slider.Value
                && key.StrokeThickness == line.StrokeThickness
                && key.StrokeDashCap == line.StrokeDashCap
                && (key.StrokeDashArray ?? []).SequenceEqual(line.StrokeDashArray ?? []),
                $"The legend matches the {chart.Series[index].Title} stroke");
        }

        slider.Value = 3.5;
        await WaitForAsync(() => plot.Children.OfType<ChartPath>().First().StrokeThickness == 3.5);
        Assert(keys.All(key => key.StrokeThickness == 3.5), "Moving the slider updates existing swatches");
        slider.Value = 2.5;
        await WaitForAsync(() => plot.Children.OfType<ChartPath>().First().StrokeThickness == 2.5);
        ChartSeriesVisibility.SetVisible(chart, 1, false);
        Assert(plot.Children.OfType<ChartPath>().Count() == 5, "The styles chart can hide a single pattern");
        ChartSeriesVisibility.SetVisible(chart, 1, true);
    }

    private static async Task VerifyLineChartGalleryAsync(Control[] controls)
    {
        var charts = controls.OfType<LineChart>().ToArray();
        await VerifyInlineLineGalleryAsync(controls);
        await VerifyLineStylesAsync(controls);
        await VerifyChartFillsAsync(controls);
        await VerifyMarkersAsync(controls);
        var numeric = charts.Single(chart => chart.Name == "NumericChart");
        var compact = charts.Single(chart => chart.Name == "CompactLatencyChart");
        Assert(
            !compact.ShowLegend && ChartAxisAppearance.GetPresentation(compact) == ChartAxisPresentation.Hidden,
            "The compact preview applies the documented style");
        var overrides = new SolidColorBrush(Color.FromArgb(255, 88, 22, 144));
        var borderBrush = numeric.BorderBrush;
        ChartAxisAppearance.SetGridLineBrush(numeric, overrides);
        await WaitForAsync(() => GetLinePlot(numeric).Children.OfType<Line>().Any(line => ReferenceEquals(line.Stroke, overrides)));
        Assert(
            ReferenceEquals(numeric.BorderBrush, borderBrush), "The Cartesian grid brush changes grid strokes independently of the frame");
        var numericPlot = GetLinePlot(numeric);
        var labelsSwitch = controls.OfType<ToggleSwitch>().Single(toggle => toggle.Name == "YAxisLabelsSwitch");

        bool HasAxisLabels(TextAlignment alignment) =>
            numericPlot.Children.OfType<TextBlock>().Any(label => label.TextAlignment == alignment);

        Assert(HasAxisLabels(TextAlignment.Right), "The latency chart initially shows Y-axis labels");
        labelsSwitch.IsOn = false;
        await WaitForAsync(() => !HasAxisLabels(TextAlignment.Right));
        Assert(
            HasAxisLabels(TextAlignment.Center)
            && numericPlot.Children.OfType<Line>().Any(line => ReferenceEquals(line.Stroke, overrides))
            && GetReferenceLines(numericPlot).Length == 1,
            "The latency chart can hide Y-axis labels while keeping horizontal labels, grid lines, and its budget");
        labelsSwitch.IsOn = true;
        await WaitForAsync(() => HasAxisLabels(TextAlignment.Right));
        numeric.ClearValue(ChartAxisAppearance.GridLineBrushProperty);

        var customReadouts = controls.OfType<ToggleSwitch>().Single(item => item.Name == "CustomReadoutsSwitch");
        customReadouts.IsOn = true;
        await WaitForAsync(() => Descendants(numeric).OfType<ContentPresenter>().Any(presenter =>
            presenter.Content is ChartLegendItem { Name.Length: > 0, Fill: not null }));
        Assert(ChartInspection.GetContentTemplate(numeric) is not null, "The gallery installs custom legend and inspector templates");
        customReadouts.IsOn = false;
        var time = charts.Single(chart => chart.Name == "TemperatureChart");
        var stacked = charts.Single(chart => chart.Name == "StackedChart");
        var day = new DateTimeOffset(2026, 1, 12, 0, 0, 0, TimeSpan.Zero);
        Assert(
            stacked.XAxisDefinition?.References?.Bands is [{ Label: "API gap" } gap]
            && gap.Start.Timestamp == day.AddHours(10)
            && gap.End.Timestamp == day.AddHours(12)
            && gap.CrossRange == (30d, 70d)
            && stacked.Milestones?.Items is [{ Label: "Media gap" } mark]
            && mark.Timestamp == day.AddHours(14), "The stacked request chart marks the two gaps using UTC and offset timestamps");
        Assert(
            numeric.Data is { IsTimeBased: false, Series.Count: 2 } && time.Data is { IsTimeBased: true, Series.Count: 2 },
            "The gallery binds two independent series to both the numeric and time line charts");
        Assert(
            ReferenceEquals(compact.Data, numeric.Data)
            && compact.Interpolation == LineChartInterpolation.Monotone
            && compact.AreaFillMode == ChartAreaFillMode.Zero
            && GetLinePlot(compact).Children.OfType<TextBlock>().Select(label => label.Text).SequenceEqual(new[] { "80 ms budget" })
            && GetReferenceLines(GetLinePlot(compact)).Length == 1,
            "The compact latency chart keeps its reference and label visible with axes hidden");
        var budgetSwitch = controls.OfType<ToggleSwitch>().Single(toggle => toggle.Name == "LatencyBudgetSwitch");
        var budget = numeric.YAxisDefinition!.ReferenceItems.Single();
        Assert(
            numeric.VisibleViewport == new LineChartViewport(10, 90) && budget.IsVisible && GetReferenceLines(numericPlot).Length == 1,
            "The latency example opens on its requested numeric viewport with the budget visible");
        budgetSwitch.IsOn = false;
        await WaitForAsync(() => !budget.IsVisible && GetReferenceLines(numericPlot).Length == 0);
        budgetSwitch.IsOn = true;
        await WaitForAsync(() => budget.IsVisible && GetReferenceLines(numericPlot).Length == 1);
        Assert(
            ReferenceEquals(budget, numeric.YAxisDefinition.ReferenceItems.Single()), "The budget switch reuses the same reference line");
        numeric.ResetViewport();
        await WaitForLowPriorityAsync(numeric);
        Assert(
            numeric.VisibleViewport is null && numeric.Viewport == new LineChartViewport(10, 90),
            "Fitting the plot preserves the requested XAML viewport");
        numeric.Viewport = null;
        Assert(numeric.Data!.Series[0].Points.All(point => point.Y.HasValue), "The primary trace starts with every measurement");
        var gaps = controls.OfType<CheckBox>().Single(box => box.Name == "GapsSwitch");
        gaps.IsChecked = true;
        await WaitForAsync(() => numeric.Data!.Series[0].Points[2].Y is null);
        var numericPaths = GetLinePlot(numeric).Children.OfType<ChartPath>().ToArray();
        var numericLines = numericPaths.Where(path => path.Stroke is not null).ToArray();
        Assert(
            numeric.Interpolation == LineChartInterpolation.Linear && numericLines.Length == 2 && numericPaths.Length == 2,
            "The numeric line chart renders two series without area fill by default");
        var runs = ((PathGeometry)numericLines[0].Data).Figures;
        Assert(runs.Count == 2 && runs.All(run => !run.IsClosed), "A gap creates two disconnected line figures");
        var origin = runs[0].StartPoint.X;
        var width = ((PolyLineSegment)runs[1].Segments[0]).Points[0].X - origin;
        Assert(
            width > 0
            && Near(((PolyLineSegment)runs[0].Segments[0]).Points[0].X - origin, width * 0.10)
            && Near(runs[1].StartPoint.X - origin, width * 0.70), "Numeric X spacing follows the supplied coordinates");
        VerifyLineInspectorGuide(numeric, origin, origin + width);

        Assert(
            numeric.ViewportInteractions.HasFlag(ChartViewportInteractions.Pan)
            && numeric.IsRangeSelectionEnabled
            && !numeric.ViewportInteractions.HasFlag(ChartViewportInteractions.Zoom)
            && (numericPlot.ManipulationMode & Microsoft.UI.Xaml.Input.ManipulationModes.Scale) == 0,
            "Plot zoom defaults off even when the chart supports viewport gestures and range selection");
        var zoom = controls.OfType<CheckBox>().Single(box => box.Name == "ZoomSwitch");
        zoom.IsChecked = true;
        await WaitForAsync(() => numeric.ViewportInteractions.HasFlag(ChartViewportInteractions.Zoom));
        Assert(
            (numericPlot.ManipulationMode & Microsoft.UI.Xaml.Input.ManipulationModes.Scale) != 0,
            "Enabling plot zoom enables pinch input on a loaded chart");
        zoom.IsChecked = false;
        await WaitForAsync(() => !numeric.ViewportInteractions.HasFlag(ChartViewportInteractions.Zoom));
        Assert(
            (numericPlot.ManipulationMode & Microsoft.UI.Xaml.Input.ManipulationModes.Scale) == 0,
            "Disabling plot zoom restores the plot manipulation mode");

        var rangeSelection = controls.OfType<ToggleSwitch>().Single(toggle => toggle.Name == "RangeSelectionSwitch");
        SelectRange(numeric, 0.25, 0.75);
        rangeSelection.IsOn = false;
        await WaitForAsync(() => !numeric.IsRangeSelectionEnabled);
        Assert(
            numeric.SelectedRange is null && numeric.VisibleViewport is null,
            "The selection toggle clears the selected range and preserves the full viewport");
        rangeSelection.IsOn = true;
        await WaitForAsync(() => numeric.IsRangeSelectionEnabled);

        numeric.AreaFillMode = ChartAreaFillMode.Zero;
        var fill = GetLinePlot(numeric).Children.OfType<ChartPath>().First(path => path.Fill is not null);
        var fillRuns = ((PathGeometry)fill.Data).Figures;
        Assert(
            fillRuns.Count == 2 && fillRuns.All(run => run.IsClosed && run.IsFilled),
            "Area fill closes each numeric run separately across a gap");

        double FillY(ChartAreaFillMode mode)
        {
            numeric.AreaFillMode = mode;
            var area = GetLinePlot(numeric).Children.OfType<ChartPath>().First(path => path.Fill is not null);
            return ((PathGeometry)area.Data).Figures[0].StartPoint.Y;
        }

        var bottom = FillY(ChartAreaFillMode.Minimum);
        var topEdge = FillY(ChartAreaFillMode.Maximum);
        numeric.AreaFillBaseline = 50;
        var middleY = FillY(ChartAreaFillMode.Baseline);
        Assert(topEdge < middleY && middleY < bottom, "Custom area baselines follow the visible Y scale");
        numeric.AreaFillBaseline = double.MaxValue;
        Assert(Near(FillY(ChartAreaFillMode.Baseline), topEdge), "Area baselines clamp to the visible maximum");
        numeric.AreaFillMode = ChartAreaFillMode.None;
        gaps.IsChecked = false;

        var timePaths = GetLinePlot(time).Children.OfType<ChartPath>().ToArray();
        var timeLines = timePaths.Where(path => path.Stroke is not null).Select(path => (PathGeometry)path.Data).ToArray();
        var timeFills = timePaths.Where(path => path.Fill is not null).Select(path => (PathGeometry)path.Data).ToArray();
        Assert(
            time.Interpolation == LineChartInterpolation.Linear
            && timeLines.Length == 2
            && timeFills.Length == 2
            && timeLines[1].Figures.Count == 2
            && timeFills[1].Figures.Count == 2, "Time series start with straight lines and separate fill figures on each side of a gap");
        var timeFigure = timeLines[0].Figures.Single();
        var timePoints = ((PolyLineSegment)timeFigure.Segments[0]).Points;
        var timeWidth = timePoints[^1].X - timeFigure.StartPoint.X;
        Assert(
            timeWidth > 0
            && Near(timePoints[0].X - timeFigure.StartPoint.X, timeWidth / 6)
            && Near(timePoints[1].X - timeFigure.StartPoint.X, timeWidth * 2 / 3), "Irregular timestamps are spaced by elapsed time");
        var timeLabels = GetLinePlot(time).Children.OfType<TextBlock>().Select(label => label.Text).ToArray();
        var start = time.Data!.Series[0].Points[0].Timestamp!.Value.ToUniversalTime();
        Assert(
            timeLabels.Contains(start.ToString("HH:mm", CultureInfo.CurrentCulture))
            && timeLabels.Contains(start.AddHours(1).ToString("HH:mm", CultureInfo.CurrentCulture)),
            "Time-axis labels use the configured format and UTC");
        Assert(time.XAxis is null && time.XValueFormat == "HH:mm", "The temperature example uses the chart's built-in time format");
        VerifyMalformedDateTickFormats(time, start);
        VerifyCalendarRangeTickFormats(time);

        time.XAxis = new ChartAxisOptions { ReferenceLines = (ChartReferenceLine[])[new(start.AddMinutes(30), "Checkpoint"), new(5)], };
        Assert(
            GetReferenceLines(GetLinePlot(time)) is [var checkpoint]
            && Near(checkpoint.X1, timeFigure.StartPoint.X + timeWidth / 2)
            && Near(checkpoint.X1, checkpoint.X2), "A UTC reference line follows the elapsed time axis and ignores numeric coordinates");
        time.Viewport = new LineChartViewport(start, start.AddMinutes(20));
        await WaitForLowPriorityAsync(time);
        Assert(
            time.VisibleViewport?.End == start.AddMinutes(20) && GetReferenceLines(GetLinePlot(time)).Length == 0,
            "A time reference beyond the viewport vanishes when zooming");
        time.Viewport = null;
        time.XAxis = null;

        var milestoneLayer = GetMilestoneLayer(GetLinePlot(time))!;
        var milestoneMarkers = milestoneLayer.Children.OfType<Polygon>().ToArray();
        Assert(
            milestoneMarkers.Length == 2
            && milestoneLayer.Children.OfType<Line>().Count() == 2
            && Near(
                Canvas.GetLeft(milestoneLayer) + Canvas.GetLeft(milestoneMarkers[0]) + milestoneMarkers[0].Points[0].X,
                timeFigure.StartPoint.X + timeWidth / 4), "Time milestones mark UTC events along the plot edge, including between samples");
        time.Viewport = new LineChartViewport(start.AddMinutes(25), start.AddMinutes(55));
        await WaitForLowPriorityAsync(time);
        Assert(
            GetMilestoneLayer(GetLinePlot(time)) is { } zoomedLayer
            && zoomedLayer.Children.OfType<Polygon>().Count() == 1
            && zoomedLayer.Children.OfType<TextBlock>().Single().Text == "Fan curve adjusted",
            "The time viewport excludes milestone markers outside the zoomed interval");
        time.Viewport = null;
        var milestoneSwitch = controls.OfType<ToggleSwitch>().Single(toggle => toggle.Name == "MilestoneSwitch");
        milestoneSwitch.IsOn = false;
        await WaitForAsync(() => GetMilestoneLayer(GetLinePlot(time)) is null);
        Assert(
            time.MilestoneItems is [{ IsVisible: false } rollout, { IsVisible: false } fan]
            && rollout.Timestamp == start.AddMinutes(15)
            && fan.Timestamp == start.AddMinutes(40), "Hidden milestones retain their bound timestamps");
        milestoneSwitch.IsOn = true;
        await WaitForAsync(() => GetMilestoneLayer(GetLinePlot(time))?.Children.OfType<Polygon>().Count() == 2);

        var interpolationSwitch = controls.OfType<ToggleSwitch>().Single(toggle => toggle.Name == "InterpolationSwitch");
        VerifyMonotoneGallery(time, interpolationSwitch, timeLines);
        VerifyMonotoneNumericEdgeCases(numeric);

        var original = numeric.Data;
        var source = new LineChart { Data = original };
        numeric.SetBinding(
            LineChart.DataProperty,
            new Binding { Source = source, Path = new PropertyPath(nameof(LineChart.Data)), Mode = BindingMode.OneWay, });
        source.Data = new LineChartData([new LineChartSeries("Replacement", [new(-5, 5), new(0, null), new(1, 7)])]);
        await WaitForAsync(() => numeric.Data?.Series[0].Name == "Replacement");
        var replaced = GetLinePlot(numeric).Children.OfType<ChartPath>().Single();
        Assert(
            replaced.Data is GeometryGroup { Children.Count: 2 },
            "Replacing the bound snapshot redraws two isolated points without connecting across the gap");
        source.Data = new LineChartData(
        [
            new LineChartSeries(
                "Gaps", [
                    new(0, 5), new(1, null), new(2, 7), new(3, null), new(4, 6),
                ]) { Marker = ChartMarker.None }
        ]);
        await WaitForAsync(() => numeric.Data?.Series[0].Name == "Gaps");
        Assert(
            GetLinePlot(numeric).Children.OfType<ChartPath>().Single().Data is GeometryGroup { Children.Count: 3 } group
            && group.Children.All(item => item is EllipseGeometry { RadiusX: 2.5 }),
            "Hiding line symbols preserves exactly one trace dot for each isolated measurement");
        source.Data = null;
        await WaitForAsync(() => numeric.Data is null);
        Assert(!GetLinePlot(numeric).Children.OfType<ChartPath>().Any(), "Clearing the bound snapshot clears the plotted series");
        numeric.ClearValue(LineChart.DataProperty);
        numeric.Data = new LineChartData(
        [
            new LineChartSeries("Forecast", [new(-2, 0), new(1, 3), new(4, 4)])
            {
                Pen = new ChartPen { DashStyle = ChartDashStyle.Dashed }, StrokeThickness = 3, AreaFillMode = ChartAreaFillMode.Zero,
            }
        ]);
        numeric.XAxis = new(0, 2, "0' units'");
        var fixedPaths = GetLinePlot(numeric).Children.OfType<ChartPath>().ToArray();
        var stroke = fixedPaths.Single(path => path.Stroke is not null);
        var strokeStart = ((PathGeometry)stroke.Data).Figures[0].StartPoint;
        Assert(
            stroke.StrokeThickness == 3
            && stroke.StrokeDashArray.Count == 2
            && stroke.Clip is RectangleGeometry clip
            && strokeStart.X < clip.Rect.Left
            && fixedPaths.Count(path => path.Fill is not null) == 1,
            "Line series style applies and fixed axis bounds clip a crossing segment at the plot edge");
        var pen = new ChartPen
        {
            Color = Microsoft.UI.Colors.Orange, Thickness = 4, DashStyle = ChartDashStyle.Solid, LineJoin = PenLineJoin.Bevel,
        };
        numeric.Data = new LineChartData([new("Pen", [new(0, 2), new(1, 3)]) { Pen = pen }]);
        numeric.XAxis = new(0, 2)
        {
            ReferenceLines = (ChartReferenceLine[])[new(1) { Pen = pen with { DashStyle = ChartDashStyle.Dotted, DashOffset = 1 } }],
        };
        var trace = GetLinePlot(numeric).Children.OfType<ChartPath>().Single(path => path.Stroke is not null);
        var reference = GetReferenceLines(GetLinePlot(numeric)).Single();
        Assert(
            trace.StrokeThickness == 4
            && trace.StrokeLineJoin == PenLineJoin.Bevel
            && trace.StrokeDashArray is null or { Count: 0 }
            && trace.Stroke is SolidColorBrush ink
            && ink.Color == pen.Color
            && reference.StrokeThickness == 4
            && reference.StrokeDashCap == PenLineCap.Round
            && reference.StrokeDashOffset == 1, "Explicit pen values override the legacy pattern and can be reused on a reference line");
        numeric.ClearValue(LineChart.XAxisProperty);
        var customFill = new LinearGradientBrush
        {
            GradientStops =
            {
                new GradientStop { Offset = 0, Color = Color.FromArgb(110, 231, 58, 42) },
                new GradientStop { Offset = 1, Color = Color.FromArgb(8, 217, 51, 96) },
            }
        };
        var solid = Color.FromArgb(90, 12, 72, 132);
        ChartPalette.SetColors(numeric, ChartPalette.Papaya);
        numeric.Data = new LineChartData(
        [
            new("Custom", [new(0, 1), new(1, 3)], fillColor: solid) { FillBrush = customFill, AreaFillMode = ChartAreaFillMode.Zero },
            new("Solid", [new(0, 3), new(1, 4)], fillColor: solid) { AreaFillMode = ChartAreaFillMode.Zero },
            new("Hidden", [new(0, 4), new(1, 5)]) { FillBrush = customFill, AreaFillMode = ChartAreaFillMode.None }
        ]);
        var areaOverrides = GetLinePlot(numeric).Children.OfType<ChartPath>().Where(path => path.Fill is not null).ToArray();
        Assert(
            areaOverrides.Length == 2
            && areaOverrides.Any(path => ReferenceEquals(path.Fill, customFill))
            && areaOverrides.Any(path => path.Fill is SolidColorBrush fillBrush && fillBrush.Color == solid),
            "A custom area brush overrides FillColor, and AreaFillMode can suppress the brush");
        var paint = ChartBrush.FromPalette(0) with { EndPoint = new(1, 0) };
        numeric.Data = new LineChartData(
        [
            new LineChartSeries("Gradient", [new(0, 2), new(1, 3)], fillColor: solid)
            {
                Pen = pen with { Brush = paint },
                Fill = paint with { Opacity = 0.5 },
                FillBrush = customFill,
                AreaFillMode = ChartAreaFillMode.Zero,
                Appearance = new ChartAppearance { FillOpacity = 0.5 },
            }
        ]);
        numeric.XAxis = new(0, 2) { ReferenceLines = (ChartReferenceLine[])[new(1) { Pen = pen with { Brush = paint } }], };
        Assert(
            GetReferenceLines(GetLinePlot(numeric)).Single().Stroke is LinearGradientBrush,
            "Reference pens resolve a brush from the chart palette before the pen color");
        numeric.ClearValue(LineChart.XAxisProperty);
        var paths = GetLinePlot(numeric).Children.OfType<ChartPath>().ToArray();
        Assert(
            paths.Any(path =>
                path.Fill is LinearGradientBrush { Opacity: 0.5 } area && path.Opacity == 0.5 && area.EndPoint == new Point(1, 0))
            && paths.Any(path => path.Stroke is LinearGradientBrush { Opacity: 1 })
            && customFill.Opacity == 1, "Chart brushes take priority over legacy colors and brushes and multiply fill opacity once");
        ChartPalette.SetColors(numeric, null);
        var symbol = new ChartMarker
        {
            Shape = ChartMarkerShape.Square,
            Size = 10,
            Fill = ChartBrush.Solid(Microsoft.UI.Colors.Orange),
            OutlinePen = new ChartPen { Thickness = 2, DashStyle = ChartDashStyle.Dotted },
        };
        ChartPalette.SetAppearance(numeric, new ChartAppearance { Marker = symbol });
        numeric.Data = new LineChartData(
        [
            new LineChartSeries(
                "Overrides", [
                    new(0, 2), new(1, 3) { Appearance = new() { Marker = ChartMarker.None } },
                    new(2, 4) { Appearance = new() { Marker = new ChartMarker { Size = 14 } } },
                ]) { Marker = new ChartMarker { OutlinePen = new ChartPen { Color = solid } } }
        ]);
        var squares = GetLinePlot(numeric).Children.OfType<ChartPath>().Where(path => path.Data is RectangleGeometry).ToArray();
        Assert(
            squares.Length == 2
            && ((RectangleGeometry)squares[0].Data).Rect.Width == 10
            && ((RectangleGeometry)squares[1].Data).Rect.Width == 14
            && squares.All(path =>
                path.StrokeThickness == 2
                && path.StrokeDashCap == PenLineCap.Round
                && path.Fill is SolidColorBrush fill
                && fill.Color == Microsoft.UI.Colors.Orange),
            "Point size and visibility override the inherited marker without losing its fill or border");
        ChartPalette.SetAppearance(numeric, null);
        numeric.SelectionEffect |= ChartSelectionEffect.Outline;
        ChartSelection.SetOutlinePen(numeric, new ChartPen { Thickness = 2, DashStyle = ChartDashStyle.Dashed, DashOffset = 0.5 });
        ChartSelection.SetSelectedIndex(numeric, 0);
        var halo = GetLinePlot(numeric).Children.OfType<ChartPath>().Single(path => path.StrokeDashOffset == 0.5);
        Assert(
            halo.StrokeThickness == 2
            && halo.StrokeDashArray.SequenceEqual(ChartDashStyle.Dashed.Dashes)
            && halo.Data is PathGeometry { Figures.Count: > 0 } contour
            && contour.Figures.All(figure => figure.IsClosed),
            "A selected trace draws dashes around the line at the selection pen width and offset");
        ChartSelection.Clear(numeric);
        ChartSelection.SetOutlinePen(numeric, null);
        numeric.SelectionEffect &= ~ChartSelectionEffect.Outline;
        ChartAxisAppearance.SetLinePen(numeric, new ChartPen { Thickness = 3.25, DashStyle = ChartDashStyle.DashDot });
        ChartInspection.SetCrosshairPen(numeric, new ChartPen { Thickness = 4.25, DashStyle = ChartDashStyle.Solid });
        Assert(
            GetLinePlot(numeric).Children.OfType<Line>().Any(line => line.StrokeThickness == 3.25 && line.StrokeDashArray.Count == 4)
            && GetLinePlot(numeric).Children.OfType<Line>()
                .Any(line => line.StrokeThickness == 4.25 && line.StrokeDashArray is null or { Count: 0 }),
            "The axis pen and crosshair pen can be changed independently");
        ChartAxisAppearance.SetLinePen(numeric, null);
        ChartInspection.SetCrosshairPen(numeric, null);
        Assert(
            GetLinePlot(numeric).Children.OfType<Line>().Any(line =>
                line.StrokeThickness == 1 && line.StrokeDashArray is { Count: 2 } pattern && pattern[0] == 3 && pattern[1] == 3),
            "Clearing the crosshair pen restores the original dash pattern");
        await VerifyBoundViewportAsync(numeric);
        numeric.Data = original;

        VerifyStackedAreaGallery(controls.OfType<LineChart>().Single(chart => chart.Mode == LineChartMode.StackedArea));
    }

    private static async Task VerifyBoundViewportAsync(LineChart chart)
    {
        chart.Data = new LineChartData(
        [
            new LineChartSeries(
                "Viewport trace", Enumerable.Range(0, 201).Select(x => new LineChartPoint(x, x == 52 ? null : 2 + x % 3)).ToArray())
        ]);
        var source = new LineChart { Viewport = new(40, 60) };
        BindTo(chart, LineChart.ViewportProperty, source, nameof(LineChart.Viewport));
        var plot = GetLinePlot(chart);
        await WaitForAsync(() => plot.Children.OfType<ChartPath>().Any(path => path.Clip is RectangleGeometry));
        var stroke = plot.Children.OfType<ChartPath>().Single(path => path.Stroke is not null);
        Assert(
            stroke.Data is PathGeometry geometry
            && geometry.Figures.Count == 2
            && geometry.Figures.Sum(figure => figure.Segments.Count) < 26,
            "The viewport clips offscreen geometry and preserves a gap between visible runs");
        var visible = new ContentControl();
        var selection = new ContentControl();
        BindTo(visible, ContentControl.ContentProperty, chart, nameof(LineChart.VisibleViewport));
        BindTo(selection, ContentControl.ContentProperty, chart, nameof(LineChart.SelectedRange));
        var numericSelection = SelectRange(chart, 0.25, 0.75);
        await WaitForAsync(() => Equals(visible.Content, source.Viewport) && Equals(selection.Content, numericSelection));
        Assert(Equals(selection.Content, chart.SelectedRange), "One-way bindings observe the visible viewport and committed selection");
        Assert(
            numericSelection is { Minimum: { } min, Maximum: { } max }
            && Near(min, 45)
            && Near(max, 55)
            && chart.VisibleViewport == source.Viewport, "The selection follows the current numeric viewport");
        VerifySelectionEditing(chart);
        chart.ClearRangeSelection();
        Assert(
            !chart.ZoomToRangeSelection() && chart.SelectedRange is null && chart.VisibleViewport == source.Viewport,
            "Clearing a selection leaves the viewport in place");
        Assert(
            chart.PanBy(0.5) && chart.VisibleViewport?.Minimum == 50 && chart.Viewport == source.Viewport,
            "Navigation changes the visible window while preserving the requested range");
        await WaitForAsync(() => Equals(visible.Content, chart.VisibleViewport) && selection.Content is null);
        Assert(Equals(visible.Content, chart.VisibleViewport), "One-way bindings follow viewport navigation and selection clearing");
        source.Viewport = new(75, 85);
        await WaitForAsync(() => chart.VisibleViewport == source.Viewport);
        Assert(chart.VisibleViewport?.Minimum == 75, "A bound viewport source can still move the chart after a pan");
        chart.ClearValue(LineChart.ViewportProperty);
    }

    private static LineChartViewport SelectRange(LineChart chart, double first, double last)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var presenter = typeof(LineChart).GetField("_presenter", flags)!.GetValue(chart)!;
        var bounds = (Rect)presenter.GetType().GetField("_plotBounds", flags)!.GetValue(presenter)!;
        var range = (LineChartViewport)presenter.GetType().GetMethod("GetRangeBetween", flags)!.Invoke(
            presenter, [bounds.Left + bounds.Width * first, bounds.Left + bounds.Width * last])!;
        var changes = 0;
        EventHandler handler = (_, _) => changes++;
        chart.RangeSelectionChanged += handler;
        typeof(LineChart).GetMethod("SetSelectedRange", flags)!.Invoke(chart, [range]);
        chart.RangeSelectionChanged -= handler;
        var overlay = (Grid)presenter.GetType().GetField("_selectionOverlay", flags)!.GetValue(presenter)!;
        Assert(
            changes == 1
            && chart.SelectedRange == range
            && overlay.Visibility == Visibility.Visible
            && Near(overlay.Width, bounds.Width * Math.Abs(first - last)), "Selecting a range raises an event and draws its highlight");
        return range;
    }

    private static void VerifySelectionEditing(LineChart chart)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var presenter = typeof(LineChart).GetField("_presenter", flags)!.GetValue(chart)!;
        var presenterType = presenter.GetType();
        var plot = (Rect)presenterType.GetField("_plotBounds", flags)!.GetValue(presenter)!;
        var selection = (Rect)presenterType.GetMethod("GetSelectionBounds", flags)!.Invoke(presenter, [chart.SelectedRange])!;
        var input = presenterType.GetField("_viewportInput", flags)!.GetValue(presenter)!;
        var inputType = input.GetType();
        var editType = typeof(LineChart).Assembly.GetType("JPSoftworks.DesktopToolkit.Charts.LineChartSelectionEdit")!;
        var partType = typeof(LineChart).Assembly.GetType("JPSoftworks.DesktopToolkit.Charts.LineChartSelectionPart")!;
        var original = chart.SelectedRange!;
        Assert(
            Edit("Body", selection.Left + selection.Width / 2, plot.Right + 10) == new LineChartViewport(50, 60)
            && Edit("Body", selection.Left + selection.Width / 2, plot.Left - 10) == new LineChartViewport(40, 50),
            "Moving the range clamps to either plot boundary and preserves its span");
        var resized = Edit("StartEdge", selection.Left - 2, selection.Left - 2 + plot.Width / 8);
        Assert(
            resized.Minimum is double min
            && Math.Abs(min - 47.5) < 0.001
            && resized.Maximum == original.Maximum
            && Edit("EndEdge", selection.Right, plot.Right + 10).Minimum == original.Minimum
            && Edit("StartEdge", selection.Left, plot.Right + 10).Minimum < original.Maximum
            && chart.SelectedRange == original, "Resizing holds the opposite edge and keeps the committed selection during preview");
        var fence = (Canvas)presenterType.GetField("_selectionFence", flags)!.GetValue(presenter)!;
        Assert(
            fence.Children.OfType<Line>().Count() == 2
            && fence.Children.OfType<Line>().All(line => line.X1 == line.X2 && Near(line.Y2, plot.Height))
            && fence.Children.OfType<Rectangle>().Count(grip => grip.Width > 0 && grip.Height > 0) == 2,
            "The selection is rendered as two vertical fences with grips");

        var interaction = chart.ViewportInteractions;
        chart.ViewportInteractions = ChartViewportInteractions.All;
        typeof(LineChart).GetMethod("SetSelectedRange", flags)!.Invoke(chart, [original]);
        Assert(
            CursorAt(selection.Left) == "SizeWestEast"
            && CursorAt(selection.Right) == "SizeWestEast"
            && CursorAt(selection.Left + selection.Width / 2) == "SizeAll"
            && CursorAt(plot.Left + 1) == "Cross"
            && CursorAt(plot.Left - 1) is null, "Selection cursor shows resize, move, or draw according to its hit target");
        chart.ViewportInteractions = interaction;

        LineChartViewport Edit(string part, double anchor, double x)
        {
            var edit = Activator.CreateInstance(editType, Enum.Parse(partType, part), anchor, selection)!;
            return (LineChartViewport)inputType.GetMethod("GetEditedRange", flags)!.Invoke(input, [edit, x])!;
        }

        string? CursorAt(double x)
        {
            inputType.GetField("_hover", flags)!.SetValue(input, new Point(x, plot.Top + plot.Height / 2));
            inputType.GetMethod("RefreshCursor")!.Invoke(input, null);
            return (typeof(UIElement).GetProperty("ProtectedCursor", flags)!.GetValue(chart) as Microsoft.UI.Input.InputSystemCursor)
                ?.CursorShape.ToString();
        }
    }

    private static void VerifyLineInspectorGuide(LineChart chart, double firstX, double lastX)
    {
        Assert(
            chart.InspectionGuideTransitionDuration == TimeSpan.FromMilliseconds(120),
            "Line chart inspection uses a short guide transition by default");
        var guide = GetLinePlot(chart).Children.OfType<Line>().Single(line => line.RenderTransform is TranslateTransform);
        var offset = (TranslateTransform)guide.RenderTransform;
        var presenter = typeof(LineChart).GetField("_presenter", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(chart)!;
        var inspector = presenter.GetType().GetField("_inspector", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(presenter)!;
        var show = inspector.GetType().GetMethod("TryShow", BindingFlags.Instance | BindingFlags.NonPublic)!;
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
        var popup = Descendants(chart).OfType<Popup>().Single(element => element.Name == "PART_Inspector");
        var animationsEnabled = new Windows.UI.ViewManagement.UISettings().AnimationsEnabled;
        var lastColumn = chart.Data!.Series.SelectMany(series => series.Points).Where(point => point.Y.HasValue).Select(point => point.X)
                             .Distinct().Count()
                         - 1;
        chart.InspectionGuideTransitionDuration = TimeSpan.FromSeconds(10);

        Inspect(0);
        var motion = inspector.GetType().GetField("_cardMotion", fields)!.GetValue(inspector)!;
        var cardTimer = (Microsoft.UI.Dispatching.DispatcherQueueTimer)motion.GetType().GetField("_timer", fields)!.GetValue(motion)!;
        var firstCardX = CardTarget().X;
        Assert(
            popup.IsOpen && Near(Math.Abs(popup.HorizontalOffset - firstCardX), animationsEnabled ? 6 : 0),
            "The inspector opens with a short slide when animations are enabled");
        AdvanceCard(TimeSpan.FromMilliseconds(100));

        Assert(guide.Visibility == Visibility.Visible && Near(offset.X, firstX), "The first selected sample shows the guide immediately");
        Assert(
            ChartContextMenu.GetProvider(chart) is not null
            && ReadChartContext(chart, new Point(firstX + 1, guide.Y1 + 1)) is
                [{ Item: LineChartPoint, X: 0, Value: 32 }, { Item: LineChartPoint, X: 0, Value: 21 }],
            "A line context menu captures all visible samples at the targeted X");
        var lastReadout = Inspect(lastColumn);
        Assert(
            lastReadout.StartsWith("100 r/s", StringComparison.Ordinal)
            && lastReadout.Contains("110 ms", StringComparison.Ordinal)
            && lastReadout.Contains("76 ms", StringComparison.Ordinal), "Inspection reports the exact target sample while the guide moves");
        var lastCardX = CardTarget().X;
        if (animationsEnabled)
        {
            Assert(Near(offset.X, firstX), "A distant target begins at the currently displayed guide position");
            Assert(Near(popup.HorizontalOffset, firstCardX), "Moving the inspector starts at its displayed position");
            AdvanceCard(TimeSpan.FromMilliseconds(25));
            var cardInFlight = popup.HorizontalOffset;
            Assert(
                cardInFlight > Math.Min(firstCardX, lastCardX) && cardInFlight < Math.Max(firstCardX, lastCardX),
                "The inspector slides through intermediate positions");
            AdvanceGuide(TimeSpan.FromSeconds(2));
            Assert(offset.X > firstX && offset.X < lastX, "An active guide moves through intermediate plot positions");
            var inFlight = offset.X;
            Inspect(0);
            Assert(offset.X == inFlight, "Retargeting the guide continues from its in-flight position");
            Assert(popup.HorizontalOffset == cardInFlight, "Rapid retargeting preserves the inspector's in-flight position");
            AdvanceCard(TimeSpan.FromMilliseconds(100));
            Assert(
                Near(popup.HorizontalOffset, firstCardX) && !cardTimer.IsRunning,
                "The inspector lands at its new anchor and stops ticking");
            AdvanceGuide(chart.InspectionGuideTransitionDuration);
            Assert(Near(offset.X, firstX), "The guide settles at the new target");
        }
        else
        {
            Assert(Near(offset.X, lastX), "The guide snaps when Windows animations are disabled");
            Assert(
                Near(popup.HorizontalOffset, lastCardX) && !cardTimer.IsRunning,
                "The inspector moves immediately when Windows animations are disabled");
        }

        Inspect(lastColumn);
        chart.InspectionGuideTransitionDuration = TimeSpan.Zero;
        Assert(Near(offset.X, lastX), "A zero duration settles the guide immediately");
        Inspect(0);
        Assert(Near(offset.X, firstX), "Zero duration applies to subsequent selections");
        ChartInspection.SetIsEnabled(chart, false);
        Assert(guide.Visibility == Visibility.Collapsed, "Disabling inspection hides the guide");
        Assert(!popup.IsOpen && !cardTimer.IsRunning, "Disabling inspection cancels the card motion");
        chart.ClearValue(ChartInspection.IsEnabledProperty);
        chart.ClearValue(LineChart.InspectionGuideTransitionDurationProperty);

        var customTemplate = CreateInspectorTemplate();
        ChartInspection.SetContentTemplate(chart, customTemplate);
        Inspect(0);
        var custom = (ContentPresenter)inspector.GetType().GetField("_customPresenter", fields)!.GetValue(inspector)!;
        Assert(
            ReferenceEquals(custom.ContentTemplate, customTemplate)
            && custom.Content is ChartInspectionContent
            {
                Rows.Count: > 0, Values: [{ Value: 32 }, { Value: 21 }],
                Points: [{ Kind: ChartDataPointKind.LinePoint, SeriesIndex: 0 }, { Kind: ChartDataPointKind.LinePoint, SeriesIndex: 1 }]
            }, "The inspector template receives typed sample values and rows");
        Inspect(lastColumn);
        Assert(
            ReferenceEquals(custom, inspector.GetType().GetField("_customPresenter", fields)!.GetValue(inspector))
            && ((ChartInspectionContent)custom.Content).Text == lastReadout, "Moving inspection refreshes the existing custom readout");
        chart.InspectionFormatter = (point, text) => point.SeriesIndex == 1 ? text + "*" : null;
        Assert(Inspect(lastColumn) == lastReadout + "*", "A custom inspector preserves the heading and untouched rows");
        chart.InspectionFormatter = null;
        chart.ClearValue(ChartInspection.ContentTemplateProperty);

        string Inspect(int index)
        {
            object?[] arguments = [index, null, true, false];
            if (show.Invoke(inspector, arguments) is not true)
            {
                throw new InvalidOperationException("Could not inspect the requested line chart column.");
            }

            return (string)arguments[1]!;
        }

        Point CardTarget() => (Point)motion.GetType().GetField("_target", fields)!.GetValue(motion)!;

        void AdvanceCard(TimeSpan elapsed)
        {
            var startedAt = System.Diagnostics.Stopwatch.GetTimestamp()
                            - (long)(elapsed.TotalSeconds * System.Diagnostics.Stopwatch.Frequency);
            var type = motion.GetType();
            type.GetField("_startedAt", fields)!.SetValue(motion, startedAt);
            type.GetMethod("OnTick", fields)!.Invoke(motion, [cardTimer, null]);
        }

        void AdvanceGuide(TimeSpan elapsed)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var type = presenter.GetType();
            var timer = type.GetField("_guideTimer", flags)!.GetValue(presenter);
            var startedAt = System.Diagnostics.Stopwatch.GetTimestamp()
                            - (long)(elapsed.TotalSeconds * System.Diagnostics.Stopwatch.Frequency);
            type.GetField("_guideStartedAt", flags)!.SetValue(presenter, startedAt);
            type.GetMethod("OnGuideTick", flags)!.Invoke(presenter, [timer, null]);
        }
    }

    private static void VerifyMonotoneGallery(LineChart chart, ToggleSwitch toggle, PathGeometry[] straight)
    {
        toggle.IsOn = true;
        var paths = GetLinePlot(chart).Children.OfType<ChartPath>().ToArray();
        var lines = paths.Where(path => path.Stroke is not null).Select(path => (PathGeometry)path.Data).ToArray();
        var fills = paths.Where(path => path.Fill is not null).Select(path => (PathGeometry)path.Data).ToArray();
        Assert(
            chart.Interpolation == LineChartInterpolation.Monotone && lines.Length == 2 && fills.Length == 2,
            "The gallery switch enables smoothing with both time series and their fills");

        var bends = false;
        for (var series = 0; series < lines.Length; series++)
        {
            var runs = lines[series].Figures;
            var fillRuns = fills[series].Figures;
            Assert(
                runs.Count == straight[series].Figures.Count && fillRuns.Count == runs.Count,
                "Smoothing preserves separate line and fill figures across gaps");
            for (var index = 0; index < runs.Count; index++)
            {
                var run = runs[index];
                var fill = fillRuns[index];
                var linear = straight[series].Figures[index];
                var samples = ((PolyLineSegment)linear.Segments[0]).Points;
                Assert(
                    !run.IsClosed
                    && run.StartPoint.Equals(linear.StartPoint)
                    && run.Segments.Count == samples.Count
                    && fill.IsClosed
                    && fill.IsFilled
                    && fill.Segments.Count == samples.Count + 2
                    && fill.Segments[0] is LineSegment opening
                    && opening.Point.Equals(run.StartPoint)
                    && fill.Segments[^1] is LineSegment closing
                    && Near(closing.Point.X, samples[^1].X),
                    "Each smoothed run starts at its first sample and its fill closes at its last sample");
                var previous = run.StartPoint;
                for (var segment = 0; segment < samples.Count; segment++)
                {
                    var stroke = (BezierSegment)run.Segments[segment];
                    var area = (BezierSegment)fill.Segments[segment + 1];
                    Assert(
                        stroke.Point3.Equals(samples[segment])
                        && area.Point3.Equals(stroke.Point3)
                        && area.Point1.Equals(stroke.Point1)
                        && area.Point2.Equals(stroke.Point2)
                        && IsMonotoneSegment(previous, stroke),
                        "The curve passes through its sample without overshoot and the fill uses the same curve");
                    bends |= !Near(stroke.Point1.Y, previous.Y + (stroke.Point3.Y - previous.Y) / 3)
                             || !Near(stroke.Point2.Y, previous.Y + (stroke.Point3.Y - previous.Y) * 2 / 3);
                    previous = stroke.Point3;
                }
            }
        }

        Assert(bends, "At least one displayed curve bends away from the straight interpolation");
        toggle.IsOn = false;
        Assert(
            chart.Interpolation == LineChartInterpolation.Linear
            && GetLinePlot(chart).Children.OfType<ChartPath>().Where(path => path.Stroke is not null).All(path =>
                ((PathGeometry)path.Data).Figures.All(run => run.Segments.Single() is PolyLineSegment)),
            "The gallery switch restores straight interpolation");
    }

    private static bool IsMonotoneSegment(Point start, BezierSegment segment)
    {
        var end = segment.Point3;
        var direction = Math.Sign(end.Y - start.Y);
        var previous = start.Y;
        for (var index = 1; index <= 16; index++)
        {
            var t = index / 16d;
            var u = 1 - t;
            var y = u * u * u * start.Y + 3 * u * u * t * segment.Point1.Y + 3 * u * t * t * segment.Point2.Y + t * t * t * end.Y;
            if (y < Math.Min(start.Y, end.Y) - 1e-8 || y > Math.Max(start.Y, end.Y) + 1e-8 || direction * (y - previous) < -1e-8)
            {
                return false;
            }

            previous = y;
        }

        return true;
    }

    private static void VerifyMonotoneNumericEdgeCases(LineChart chart)
    {
        var original = chart.Data;
        chart.Interpolation = LineChartInterpolation.Monotone;
        chart.Data = new LineChartData(
            [new LineChartSeries("Repeated X", [new(0, 0), new(10, 6), new(10, 8), new(20, 8), new(25, null), new(30, 12), new(40, 13)])]);
        var line = GetLinePlot(chart).Children.OfType<ChartPath>().Single(path => path.Stroke is not null);
        var runs = ((PathGeometry)line.Data).Figures;
        Assert(
            runs.Count == 2
            && runs[0].Segments.Count == 3
            && runs[0].Segments[0] is BezierSegment increasing
            && runs[0].Segments[1] is LineSegment vertical
            && Near(vertical.Point.X, increasing.Point3.X)
            && runs[0].Segments[2] is BezierSegment plateau
            && Near(plateau.Point3.Y, vertical.Point.Y)
            && Near(plateau.Point1.Y, plateau.Point3.Y)
            && Near(plateau.Point2.Y, plateau.Point3.Y)
            && runs[1].Segments.Single() is PolyLineSegment,
            "Numeric smoothing keeps duplicate X vertical, plateaus flat, and two-point runs straight after a gap");
        chart.Data = original;
        chart.Interpolation = LineChartInterpolation.Linear;
    }

    private static void VerifyStackedAreaGallery(LineChart chart)
    {
        var paths = GetLinePlot(chart).Children.OfType<ChartPath>().ToArray();
        var lines = paths.Where(path => path.Stroke is not null).Select(path => (PathGeometry)path.Data).ToArray();
        var fills = paths.Where(path => path.Fill is not null).Select(path => (PathGeometry)path.Data).ToArray();
        Assert(
            chart.Data?.IsTimeBased == true
            && chart.Interpolation == LineChartInterpolation.Monotone
            && lines.Length == 3
            && fills.Length == 3, "The gallery draws three stacked bands using aligned timestamp samples");
        int[] expectedRuns = [1, 2, 3];
        Assert(
            lines.Select(line => line.Figures.Count).SequenceEqual(expectedRuns)
            && fills.Select(fill => fill.Figures.Count).SequenceEqual(expectedRuns)
            && fills.All(fill => fill.Figures.All(figure => figure.IsClosed && figure.IsFilled)),
            "Missing samples split both outlines and areas of dependent bands while the lower band continues");

        var baseLine = lines[0].Figures[0];
        var baselineY = fills[0].Figures[0].Segments.OfType<LineSegment>().Single().Point.Y;
        var firstBandHeight = baselineY - baseLine.StartPoint.Y;
        var secondBandY = lines[1].Figures[0].StartPoint.Y;
        var thirdBandY = lines[2].Figures[0].StartPoint.Y;
        Assert(
            firstBandHeight > 0
            && Near(baseLine.StartPoint.Y - secondBandY, firstBandHeight * 13 / 28)
            && Near(secondBandY - thirdBandY, firstBandHeight * 8 / 28),
            "Stacked band thickness uses the original contributions on a cumulative scale");

        var upperEdge = (BezierSegment)baseLine.Segments[0];
        var adjoiningEdge = (BezierSegment)fills[1].Figures[0].Segments[^1];
        Assert(
            adjoiningEdge.Point1.Equals(upperEdge.Point2)
            && adjoiningEdge.Point2.Equals(upperEdge.Point1)
            && adjoiningEdge.Point3.Equals(baseLine.StartPoint), "Smoothed stacked bands use the same curve along their shared boundary");
        var firstGapEnd = ((BezierSegment)lines[1].Figures[0].Segments[^1]).Point3.X;
        var firstGapResume = lines[1].Figures[1].StartPoint.X;
        Assert(
            firstGapResume > firstGapEnd
            && Near(((BezierSegment)lines[2].Figures[0].Segments[^1]).Point3.X, firstGapEnd)
            && Near(lines[2].Figures[1].StartPoint.X, firstGapResume),
            "Dependent bands stop and resume at the same samples on both sides of an interior gap");

        var original = chart.Data;
        chart.Interpolation = LineChartInterpolation.Linear;
        chart.Data = new LineChartData(
        [
            new LineChartSeries("Positive", [new(0, 10), new(4, 12), new(8, 8)]),
            new LineChartSeries("Negative", [new(0, -5), new(4, -9), new(8, -13)]),
            new LineChartSeries("Changes sign", [new(0, -8), new(4, 8), new(8, 16)]),
        ]);
        paths = GetLinePlot(chart).Children.OfType<ChartPath>().ToArray();
        lines = paths.Where(path => path.Stroke is not null).Select(path => (PathGeometry)path.Data).ToArray();
        var positive = lines[0].Figures.Single();
        var negative = lines[1].Figures.Single();
        var changing = lines[2].Figures;
        var positivePoints = ((PolyLineSegment)positive.Segments.Single()).Points;
        var negativePoints = ((PolyLineSegment)negative.Segments.Single()).Points;
        var negativeEnd = ((PolyLineSegment)changing[0].Segments.Single()).Points[^1];
        var positiveStart = changing[1].StartPoint;
        Assert(
            changing.Count == 2
            && changing[0].StartPoint.Y > negative.StartPoint.Y
            && positive.StartPoint.Y < negative.StartPoint.Y
            && Near(positivePoints[0].X, (positive.StartPoint.X + positivePoints[1].X) / 2)
            && negativeEnd.Equals(negativePoints[0])
            && positiveStart.Equals(positivePoints[0]),
            "Numeric stacks separate signs and meet the correct baseline at an interpolated sign change");
        fills = paths.Where(path => path.Fill is not null).Select(path => (PathGeometry)path.Data).ToArray();
        Assert(
            fills[2].Figures.Count == 2 && fills[2].Figures.All(figure => figure.IsClosed),
            "A sign change creates separate filled bands without bridging between the two baselines");

        chart.Data = new LineChartData(
        [
            new LineChartSeries("First grid", [new(0, 1), new(2, 1)]),
            new LineChartSeries("Other grid", [new(0, 1), new(3, 1)]),
        ]);
        var details = Descendants(chart).OfType<TextBlock>().Single(label => label.Name == "PART_Details");
        Assert(
            !GetLinePlot(chart).Children.OfType<ChartPath>().Any()
            && details.Text.Contains(ChartText.Get("StackedAreaNeedsMatchingCoordinates"), StringComparison.Ordinal),
            "Mismatched X coordinates show a message and draw no misleading bands");
        chart.Data = original;
        chart.Interpolation = LineChartInterpolation.Monotone;
        Assert(
            details.Text.Length == 0 && GetLinePlot(chart).Children.OfType<ChartPath>().Count() == 6,
            "Replacing mismatched data with aligned data restores the stacked chart");
    }

    private static async Task VerifyLineLegendAsync(Control[] controls)
    {
        var chart = controls.OfType<LineChart>().Single(item => item.Name == "TemperatureChart");
        var options = controls.OfType<ChartSampleOptions>().Single(panel => panel.Target == chart);
        var host = Descendants(chart).OfType<Grid>().Single(grid => grid.Name == "PART_Legend");
        var scroll = host.Children.OfType<ScrollViewer>().Single();
        var panel = (Panel)scroll.Content;
        var first = (Grid)panel.Children[0];
        var second = (Grid)panel.Children[1];
        var expected = chart.Data!.Series.Select(series => series.Points.Last(point => point.Y.HasValue).Y!.Value)
            .Select(value => value.ToString(chart.ValueFormat, CultureInfo.CurrentCulture));
        await WaitForAsync(() => Position(second).X > 0);
        Assert(
            Near(Position(second).X - first.ActualWidth, ChartLegend.GetItemSpacing(chart))
            && LegendRows(panel).Select(row => row.Children.OfType<TextBlock>().Last().Text).SequenceEqual(expected),
            "The temperature legend packs the entries and shows each last observed value");
        ((ComboBox)options.FindName("LegendLayoutBox")).SelectedIndex = (int)ChartLegendLayout.Vertical;
        await WaitForAsync(() => Near(Position(second).X, 0) && Position(second).Y > 0);
        Assert(ChartLegend.GetLayout(chart) == ChartLegendLayout.Vertical, "The common legend options switch the preview into a column");
        ((ComboBox)options.FindName("LegendValueBox")).SelectedIndex = (int)ChartLegendValueMode.Hidden;
        Assert(
            first.Children.OfType<TextBlock>().Last().Visibility == Visibility.Collapsed,
            "The common legend options hide values independently of the legend");
        var original = chart.Data;
        chart.Data = new LineChartData(
            Enumerable.Range(1, 12).Select(index => new LineChartSeries($"Series {index}", [new(0, index), new(1, index)])).ToArray());
        await WaitForAsync(() => scroll.ScrollableHeight > 0);
        Assert(GetLinePlot(chart).ActualHeight > scroll.ActualHeight, "A long legend scrolls without crowding out the line plot");
        chart.Data = original;
        Point Position(FrameworkElement item) => item.TransformToVisual(panel).TransformPoint(new Point());
    }

    private static Canvas GetLinePlot(LineChart chart) =>
        Descendants(chart).OfType<Canvas>().Single(canvas => canvas.Name == "PART_Plot");

    private static async Task VerifyLegendPlacementAsync(Control[] controls)
    {
        var line = controls.OfType<LineChart>().Single();
        var plot = GetLinePlot(line);
        var legend = Descendants(line).OfType<Grid>().Single(grid => grid.Name == "PART_Legend");
        var placement = FindPicker("BuiltInPlacement");
        Point LegendOffset() => legend.TransformToVisual(plot).TransformPoint(new Point());
        placement.SelectedIndex = (int)ChartLegendPlacement.End;
        await WaitForAsync(() => LegendOffset().X >= plot.ActualWidth);
        Assert(legend.ActualHeight > 0, "End placement shows the legend beside the line plot");
        placement.SelectedIndex = (int)ChartLegendPlacement.Start;
        await WaitForAsync(() => LegendOffset().X + legend.ActualWidth <= 1);
        Assert(plot.ActualWidth > 0, "Start placement moves the legend to the leading side");
        placement.SelectedIndex = (int)ChartLegendPlacement.Top;
        await WaitForAsync(() => LegendOffset().Y + legend.ActualHeight <= 1);
        Assert(legend.ActualHeight > 0, "Top placement puts the legend above the plot");
        placement.SelectedIndex = (int)ChartLegendPlacement.Bottom;
        await WaitForAsync(() => LegendOffset().Y >= plot.ActualHeight);
        Assert(legend.ActualHeight > 0, "Bottom placement puts the legend below the plot");
        var builtInItems = (Panel)legend.Children.OfType<ScrollViewer>().Single().Content;
        await WaitForAsync(() => SecondEntryOffset(builtInItems).X > 0);
        FindPicker("BuiltInLayout").SelectedIndex = (int)ChartLegendLayout.Vertical;
        await WaitForAsync(() => Near(SecondEntryOffset(builtInItems).X, 0) && SecondEntryOffset(builtInItems).Y > 0);
        Assert(
            ChartLegend.GetPlacement(line) == ChartLegendPlacement.Bottom,
            "The built-in legend switches to a column in the same placement");

        var doughnut = controls.OfType<DoughnutGraph>().Single();
        var detached = controls.OfType<ChartLegendView>().Single();
        var scroll = Descendants(detached).OfType<ScrollViewer>().Single(view => view.Name == "PART_ScrollViewer");
        await WaitForAsync(() => scroll.Content is Panel panel && panel.Children.Count == 3);
        Assert(
            GetDoughnutLegend(doughnut).Visibility == Visibility.Collapsed
            && GetLegendShares(scroll).SequenceEqual(new[] { "42 GB", "26 GB", "32 GB" }),
            "The detached view shows the chart's formatted values with its built-in legend hidden");
        var detachedItems = (Panel)scroll.Content;
        await WaitForAsync(() => Near(SecondEntryOffset(detachedItems).X, 0) && SecondEntryOffset(detachedItems).Y > 0);
        FindPicker("DetachedPlacement").SelectedIndex = 2;
        FindPicker("DetachedLayout").SelectedIndex = (int)ChartLegendLayout.Horizontal;
        await WaitForAsync(() => SecondEntryOffset(detachedItems).X > 0 && Near(SecondEntryOffset(detachedItems).Y, 0));
        Assert(
            ChartLegend.GetLayout(doughnut) == ChartLegendLayout.Horizontal,
            "The detached legend switches to wrapping rows through its source chart");
        await Task.Run(() => doughnut.SetValues(30, 45, 25));
        await WaitForAsync(() => GetLegendShares(scroll).SequenceEqual(new[] { "30 GB", "45 GB", "25 GB" }));
        Assert(true, "The detached legend reflects updates from a producer thread");

        detached.Chart = line;
        Assert(
            GetLegendShares(scroll).SequenceEqual(new[] { "72 req/s", "52 req/s", "34 req/s", "17 req/s", "12 req/s" }),
            "Changing the legend source replaces the entries and formatting");
        var legendButton = builtInItems.Children.OfType<ToggleButton>().First();
        foreach (var panel in new[] { builtInItems, (Panel)scroll.Content })
        {
            Assert(
                panel.TabFocusNavigation == KeyboardNavigationMode.Once
                && panel.XYFocusKeyboardNavigation == XYFocusKeyboardNavigationMode.Enabled,
                "The legend is one Tab group with directional navigation");
            var toggle = panel.Children.OfType<ToggleButton>().First();
            await WaitForAsync(() => toggle.IsLoaded);
            toggle.ApplyTemplate();
            var content = Descendants(toggle).OfType<ContentPresenter>().Single(p => p.Name == "LegendContent");
            foreach (var state in new[] { "CheckedPointerOver", "CheckedPressed", "CheckedDisabled", "Checked" })
            {
                Assert(
                    VisualStateManager.GoToState(toggle, state, false)
                    && content.Background is SolidColorBrush { Color.A: 0 }
                    && content.BorderThickness == new Thickness(0), $"A visible legend entry stays transparent in {state}");
            }
        }

        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(legendButton)!;
        Assert(
            legendButton.IsTabStop
            && peer.GetName().Contains("API", StringComparison.Ordinal)
            && peer.GetPattern(PatternInterface.Toggle) is IToggleProvider,
            "Interactive legends expose named keyboard and toggle controls");
        ((IToggleProvider)peer.GetPattern(PatternInterface.Toggle)!).Toggle();
        await WaitForAsync(() => !ChartSeriesVisibility.IsVisible(line, 0));
        Assert(
            legendButton.IsChecked == false && ((Panel)scroll.Content).Children.OfType<ToggleButton>().First().IsChecked == false,
            "Both built-in and detached legend toggles track visibility");
        ChartSeriesVisibility.ShowAll(line);
        Assert(legendButton.IsChecked == true, "Show all synchronizes the toggle state");
        line.LegendTapAction = ChartLegendTapAction.Isolate;
        ((IToggleProvider)peer.GetPattern(PatternInterface.Toggle)!).Toggle();
        await WaitForAsync(() => line.HiddenSeriesIndices.Count == 4);
        Assert(line.IsSeriesVisible(0) && !line.IsSeriesVisible(1), "Isolate leaves only the chosen legend series visible");
        ((IToggleProvider)peer.GetPattern(PatternInterface.Toggle)!).Toggle();
        await WaitForAsync(() => line.HiddenSeriesIndices.Count == 0);
        Assert(line.IsSeriesVisible(1), "Activating the isolated series again shows all series");
        line.LegendTapAction = ChartLegendTapAction.ToggleVisibility;
        line.IsEnabled = false;
        await WaitForAsync(() => !((Panel)scroll.Content).Children.OfType<ToggleButton>().First().IsEnabled);
        Assert(
            !((Panel)scroll.Content).Children.OfType<ToggleButton>().First().IsEnabled,
            "The detached legend disables its toggles with the source");
        line.IsEnabled = true;
        await WaitForAsync(() => ((Panel)scroll.Content).Children.OfType<ToggleButton>().First().IsEnabled);
        Assert(
            ((Panel)scroll.Content).Children.OfType<ToggleButton>().First().IsEnabled,
            "Re-enabling the source restores detached legend interaction");
        detached.Chart = doughnut;

        ComboBox FindPicker(string name) => controls.OfType<ComboBox>().Single(box => box.Name == name);

        static Point SecondEntryOffset(Panel panel) =>
            ((FrameworkElement)panel.Children[1]).TransformToVisual(panel).TransformPoint(new Point());
    }

    private static ChartContextValue[]? ReadChartContext(Control chart, Point? plotPoint) =>
        ReadChartRequest(chart, plotPoint)?.Values.ToArray();

    private static ChartDataPoint[]? ReadChartPoints(Control chart, Point? plotPoint) =>
        ReadChartRequest(chart, plotPoint)?.Points.ToArray();

    private static ChartContextMenuRequest? ReadChartRequest(Control chart, Point? plotPoint)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var presenter = chart.GetType().GetField("_presenter", flags)!.GetValue(chart)!;
        var inspector = presenter.GetType().GetField("_inspector", flags)!.GetValue(presenter)!;
        var menu = inspector.GetType().GetField("_contextMenu", flags)!.GetValue(inspector)!;
        var read = (Delegate)menu.GetType().GetField("_read", flags)!.GetValue(menu)!;
        var target = read.DynamicInvoke([plotPoint]);
        if (target?.GetType().GetProperty("Points")?.GetValue(target) is not ChartDataPoint[] points)
        {
            return null;
        }

        var constructor = typeof(ChartContextMenuRequest).GetConstructors(flags).Single();
        return (ChartContextMenuRequest)constructor.Invoke([chart, plotPoint ?? default, plotPoint.HasValue, string.Empty, points]);
    }

    private static void VerifyChartBase()
    {
        ChartBase[] charts =
        [
            new BarChart(), new LineChart(), new ScatterChart(), new SpiderChart(), new HeatmapChart(),
            new FunnelChart(), new SankeyChart(), new TreemapChart(), new SunburstChart(), new IcicleChart(),
            new DoughnutGraph(), new LiveAreaGraph(),
        ];
        foreach (var chart in charts)
        {
            var name = chart.GetType().Name;
            Assert(
                chart.DataLabel is null
                && chart.SelectionMode == ListViewSelectionMode.None
                && chart.SelectedIndex == -1
                && chart.SelectedItem is null
                && chart.SelectedItems.Count == 0
                && chart.IsInspectionEnabled, $"{name} has the shared chart defaults");
            chart.SelectionMode = ListViewSelectionMode.None;
            Assert(
                chart.ReadLocalValue(ChartBase.SelectionModeProperty) is ListViewSelectionMode.None,
                $"{name} stores a local default even when the effective value is unchanged");
            chart.Palette = ChartPalette.Papaya;
            ChartSelection.SetMode(chart, ListViewSelectionMode.Multiple);
            Assert(
                ReferenceEquals(ChartPalette.GetColors(chart), chart.Palette) && chart.SelectionMode == ListViewSelectionMode.Multiple,
                $"{name} shares its palette and selection mode with the attached API");
            chart.ClearValue(ChartPalette.ColorsProperty);
            chart.ClearValue(ChartBase.SelectionModeProperty);
            Assert(
                chart.Palette is null && ChartSelection.GetMode(chart) == ListViewSelectionMode.None,
                $"{name} clears both property spellings together");
        }

        var styled = new BarChart
        {
            Style = new Style(typeof(BarChart))
            {
                Setters = { new Setter(ChartBase.SelectionModeProperty, ListViewSelectionMode.Single) },
            },
        };
        styled.ClearValue(ChartSelection.ModeProperty);
        Assert(
            styled.SelectionMode == ListViewSelectionMode.Single && ChartSelection.GetMode(styled) == styled.SelectionMode,
            "Clearing a compatibility value retains a selection mode supplied by a style");
        styled.SelectionMode = ListViewSelectionMode.None;
        styled.ClearValue(ChartBase.SelectionModeProperty);
        Assert(
            styled.SelectionMode == ListViewSelectionMode.Single && ChartSelection.GetMode(styled) == styled.SelectionMode,
            "Clearing an instance override restores the style on both properties");
        var explicitMode = new BarChart
        {
            SelectionMode = ListViewSelectionMode.None,
            Style = new Style(typeof(BarChart))
            {
                Setters = { new Setter(ChartSelection.ModeProperty, ListViewSelectionMode.Single) },
            },
        };
        Assert(
            explicitMode.SelectionMode == ListViewSelectionMode.None && ChartSelection.GetMode(explicitMode) == explicitMode.SelectionMode,
            "An attached style does not overwrite an explicit default on the instance");

        ChartRangeBase[] meters = [new VerticalUsageBar(), new RadialGauge()];
        foreach (var meter in meters)
        {
            meter.Maximum = 100;
            meter.Value = 42;
            meter.SelectionMode = ListViewSelectionMode.Single;
            ChartPalette.SetColors(meter, ChartPalette.Sunset);
            var events = 0;
            meter.SelectionChanged += (sender, _) => events += ReferenceEquals(sender, meter) ? 1 : 100;
            meter.SelectedIndex = 0;
            Assert(
                meter.SelectedItem?.SeriesIndex == 0
                && ChartSelection.GetSelectedIndex(meter) == 0
                && meter.Palette == ChartPalette.Sunset
                && events == 1, "Range charts expose the same selection and palette");
            meter.ClearSelection();
            Assert(events == 2 && meter.SelectedIndex == -1 && meter.Value == 42, "Clearing selection preserves the range value");
        }

        var source = new BarChart { Palette = ChartPalette.Sunset };
        var bars = new BarChart
        {
            Data = new BarChartData(["Mon"], [new("Orders", [12]) { Key = "orders" }], ["mon"]),
            SelectionMode = ListViewSelectionMode.Multiple,
        };
        BindTo(bars, ChartBase.PaletteProperty, source, nameof(ChartBase.Palette));
        ChartPalette.SetColors(source, ChartPalette.Papaya);
        Assert(bars.Palette == ChartPalette.Papaya, "A palette binding observes attached changes on its source");

        var changes = 0;
        var visibility = 0;

        void Observe(object? sender, ChartSelectionChangedEventArgs args)
        {
            changes += ReferenceEquals(sender, bars) && args.AddedItems.Count + args.RemovedItems.Count == 1 ? 1 : 100;
        }

        bars.SelectionChanged += Observe;
        bars.SeriesVisibilityChanged += (sender, args) =>
            visibility += ReferenceEquals(sender, bars) && args.HiddenIndices.SequenceEqual(bars.HiddenSeriesIndices) ? 1 : 100;
        Assert(
            bars.TrySelectPoint("orders", "mon")
            && bars.SelectedPoint?.Context.Value == 12
            && !bars.TrySelectSeriesByIndex(7)
            && changes == 1, "Chart events report committed selection once and ignore invalid indices");
        Assert(
            bars.SetSeriesVisible(0, false) && !bars.IsSeriesVisible(0) && bars.SelectedItem is null && changes == 2 && visibility == 1,
            "Hiding a selected series updates both events with the chart as sender");
        bars.SelectionChanged -= Observe;
        Assert(
            bars.ShowAllSeries() && bars.TrySelectCategory("mon") && changes == 2 && visibility == 2,
            "Unsubscribing stops chart events while series visibility remains observable");

        var nested = new BarChart { Data = bars.Data };
        var selections = new List<int>();
        var hidden = new List<int>();
        var properties = new List<string?>();
        nested.PropertyChanged += (_, args) => properties.Add(args.PropertyName);
        ChartSelection.GetModel(nested).SelectionChanged += (_, args) =>
        {
            if (args.AddedItems.Count != 0)
            {
                nested.ClearSelection();
            }
        };
        nested.SelectionChanged += (_, args) => selections.Add(args.AddedItems.Count);
        ChartSeriesVisibility.GetModel(nested).VisibilityChanged += (_, _) => nested.ShowAllSeries();
        nested.SeriesVisibilityChanged += (_, args) => hidden.Add(args.HiddenIndices.Count);
        nested.TrySelectPoint(0, 0);
        nested.SetSeriesVisible(0, false);
        Assert(
            selections is [1, 0] && hidden is [1, 0] && nested.SelectedItems.Count == 0 && nested.HiddenSeriesIndices.Count == 0,
            "Chart events retain commit order when model subscribers immediately undo changes");
        Assert(
            properties.Contains(nameof(nested.SelectedItems))
            && properties.Contains(nameof(nested.SelectedPoint))
            && properties.Contains(nameof(nested.HiddenSeriesIndices)), "Computed chart properties notify live bindings");

        var line = new LineChart { Data = new LineChartData([new("Orders", [new(0, 5), new(1, 7)])]) };
        var ranges = 0;
        var items = 0;
        line.RangeSelectionChanged += (_, _) => ranges++;
        line.SelectionChanged += (_, _) => items++;
        Assert(line.TrySelectPoint(0, 1), "Select a line measurement independently of an X range");
        line.ClearRangeSelection();
        Assert(
            line.SelectedPoint?.Context.Value == 7 && items == 1 && ranges == 0,
            "The shipped line range API does not clear a point or raise a range event for it");
        line.ClearSelection();
        Assert(line.SelectedItems.Count == 0 && items == 2 && ranges == 0, "Item selection on a line has its own clear method");
    }

    private static void VerifyKeyedSelectionAndVisibility()
    {
        var data = new BarChartData(
            ["Mon", "Tue"], [
                new("Desktop", [11, 12]) { Key = "desktop" },
                new("Mobile", [21, 22]) { Key = "mobile" }
            ], ["mon", "tue"]);
        var source = new BarChart { Data = data };
        var view = new BarChart { Data = data };
        ChartSelectionChangeReason? viewReason = null;
        view.SelectionChanged += (_, change) => viewReason = change.Reason;
        var group = new ChartInteractionGroup();
        var button = new Button();
        ChartInteractionGroup.SetGroup(button, group);
        Assert(
            !ChartSelection.IsSupported(button)
            && !ChartSelection.TrySelectPoint(button, 0, 0)
            && !ChartSelection.TrySelectSeriesByKey(button, "mobile"), "Unsupported chart targets reject selection");
        Throws<ArgumentException>(() => ChartSelection.GetModel(button), "A button cannot expose a chart selection model");
        foreach (var chart in new[] { source, view })
        {
            ChartSelection.SetMode(chart, ListViewSelectionMode.Extended);
            ChartInteractionGroup.SetGroup(chart, group);
        }

        var changes = 0;
        var unitChanges = 0;
        var model = ChartSelection.GetModel(source);
        model.SelectionChanged += (_, _) => changes++;
        view.RegisterPropertyChangedCallback(ChartSelection.UnitProperty, (_, _) => unitChanges++);
        Assert(
            ChartSelection.TrySelectPoint(source, "desktop", "tue")
            && ChartSelection.GetSelectedPoint(view) is { Kind: ChartDataPointKind.Bar, CategoryIndex: 1, ColumnIndex: null }
            && ChartSelection.GetUnit(source) == ChartSelectionUnit.Series, "Keyed points do not change series input");
        ChartSelection.SetSelectedIndex(source, -1);
        Assert(ChartSelection.GetSelectedPoint(source)?.CategoryIndex == 1, "An unchanged series index preserves a point");
        Assert(
            ChartSelection.TrySelectCategory(source, "mon") && ChartSelection.GetSelectedItem(view)?.CategoryIndex == 0,
            "A category key selects the same category in the linked view");
        source.SetValue(ChartSelection.SelectedIndexProperty, -1);
        ChartSelection.SetSelectedIndex(source, -1);
        Assert(
            ChartSelection.GetSelectedItem(source)?.CategoryIndex == 0 && ChartSelection.GetSelectedItem(view)?.CategoryIndex == 0,
            "The attached setter and SetValue preserve a category when the series index is unchanged");
        ChartSelection.Clear(source);
        Assert(
            unitChanges == 0 && ChartSelection.GetSelectedItem(view) is null && ChartSelection.GetSelectedItem(source) is null,
            "Clearing a category leaves both input units intact");
        ChartSelection.SetSelectedIndex(source, 1);
        ChartSelection.SetSelectedIndex(source, -1);
        Assert(
            model.SelectedItems.Count == 0 && ChartSelection.GetSelectedItem(view) is null,
            "Changing a selected series index to -1 clears the series");
        Assert(
            ChartSelection.TrySelectSeriesByIndex(source)
            && ChartSelection.TrySelectSeriesByKey(source)
            && ChartSelection.TrySelectPointsByIndex(source)
            && ChartSelection.TrySelectPointsByKey(source), "Empty point and series batches are unambiguous");
        Assert(
            ChartSelection.TrySelectSeriesByKey(source, "mobile", "desktop", "mobile")
            && model.SelectedItems.Count == 2
            && ChartSelection.GetSelectedIndex(source) == 0, "One batch selects distinct series by key");
        var before = changes;
        var snapshot = model.SelectedItems;
        Assert(
            ChartSelection.TrySelectSeriesByKey(source, "mobile", "desktop") && changes == before && model.SelectedItems == snapshot,
            "Restoring the same keyed selection does not recurse through selection handlers");
        ChartSelection.SetSelectedIndex(source, 99);
        ChartSelection.SetSelectedIndex(source, -2);
        Assert(
            !ChartSelection.TrySelectSeriesByKey(source, "mobile", "absent")
            && !ChartSelection.TrySelectSeriesByIndex(source, 1, 99)
            && !ChartSelection.TrySelectPointsByKey(source, ("mobile", "mon"), ("desktop", "missing"))
            && changes == before
            && model.SelectedItems == snapshot
            && ChartSelection.GetSelectedIndex(source) == 0, "Invalid indices and failed batches preserve the model and raise no events");
        ChartSelection.SetMode(view, ListViewSelectionMode.Single);
        Assert(
            viewReason == ChartSelectionChangeReason.SelectionModeChanged
            && model.SelectedItems.Count == 2
            && ChartSelection.GetSelectedItems(view).Count == 1
            && changes == before, "Changing a linked receiver to single selection only limits that view");
        ChartSelection.SetMode(view, ListViewSelectionMode.Extended);
        Assert(
            ChartSelection.TrySelectPointsByKey(source, ("mobile", "mon"), ("desktop", "tue"))
            && ChartSelection.GetSelectedItems(view).Count == 2, "A keyed point batch propagates in order");
        before = changes;
        Assert(
            ChartSelection.TrySelectPointsByKey(source, ("mobile", "mon"), ("desktop", "tue")) && changes == before,
            "Replaying an identical keyed batch is silent");
        var visibleChanges = new List<ChartSeriesVisibilityChangedEventArgs>();
        ChartSeriesVisibility.GetModel(view).VisibilityChanged += (_, args) => visibleChanges.Add(args);
        before = changes;
        ChartSeriesVisibility.SetVisible(view, 1, false);
        ChartSeriesVisibility.SetVisible(view, 1, false);
        Assert(
            visibleChanges.Count == 1
            && ChartSeriesVisibility.GetHiddenIndices(view) is [1]
            && !ChartSelection.TrySelectSeriesByKey(view, "mobile")
            && ChartSelection.GetSelectedItems(view).Count == 1
            && changes == before
            && model.SelectedItems.Count == 2, "Visibility pruning is local, observable and idempotent");
        ChartSelection.Clear(source);
        Assert(ChartSelection.GetSelectedItem(view) is null, "Explicit clear still propagates");
        view.Data = new BarChartData(["Mon", "Tue"], [data.Series[1], data.Series[0]], ["mon", "tue"]);
        view.Data = view.Data.WithValue(0, 0, 42);
        Assert(
            visibleChanges.Count == 2 && visibleChanges[0].HiddenIndices is [1] && visibleChanges[1].HiddenIndices is [0],
            "Reordering hidden series publishes a new snapshot while value updates stay silent");
        view.Data = new BarChartData(["Mon", "Tue"], [data.Series[0]], ["mon", "tue"]);
        view.Data = data;
        Assert(
            visibleChanges.Count == 4 && visibleChanges[2].HiddenIndices is [] && visibleChanges[3].HiddenIndices is [1],
            "Removing and restoring a hidden key updates the visible data projection");
        view.Data = new BarChartData(["Mon", "Tue"], [data.Series[0]], ["mon", "tue"]);
        ChartSeriesVisibility.SetVisible(view, 0, false);
        ChartSeriesVisibility.ShowAll(view);
        ChartSeriesVisibility.ShowAll(view);
        view.Data = data;
        Assert(
            visibleChanges.Count == 7 && visibleChanges[^1].HiddenIndices is [] && ChartSeriesVisibility.GetHiddenIndices(view).Count == 0,
            "One reset includes all visible and absent series keys");

        var nested = new BarChart { Data = data };
        ChartSeriesVisibility.SetVisible(nested, 1, false);
        ChartSelection.TrySelectSeriesByKey(nested, "desktop");
        ChartSeriesVisibility.GetModel(nested).VisibilityChanged += (_, args) => visibleChanges.Add(args);
        ChartSelection.GetModel(nested).SelectionChanged += (_, _) =>
        {
            if (ChartSelection.GetSelectedIndex(nested) == 1)
            {
                nested.Data = new BarChartData(["Mon", "Tue"], [data.Series[0]], ["mon", "tue"]);
            }
        };
        nested.Data = new BarChartData(["Mon", "Tue"], [data.Series[1], data.Series[0]], ["mon", "tue"]);
        Assert(
            visibleChanges.Count > 7 && visibleChanges[^1].HiddenIndices is [] && ChartSeriesVisibility.GetHiddenIndices(nested) is [],
            "A nested selection handler leaves observers with the latest hidden indices");

        var cell = new HeatmapChartCell(17) { Key = "cell" };
        var heat = new HeatmapChart
        {
            Data = new HeatmapChartData(new HeatmapChartCell?[,] { { cell }, { null } }, null, null, ["first", "second"], ["mon"])
        };
        Assert(
            ChartSelection.TrySelectCell(heat, "cell") && !ChartSelection.TrySelectCell(heat, "missing"),
            "A cell can be restored by key with selection input disabled");
        ChartSelectionChangedEventArgs? moved = null;
        ChartSelection.GetModel(heat).SelectionChanged += (_, args) => moved = args;
        heat.Data = new HeatmapChartData(
            new HeatmapChartCell?[,] { { null }, { cell } }, ["A", "B"], ["Monday"], ["first", "second"], ["mon"]);
        Assert(
            ChartSelection.GetSelectedPoint(heat) is
                { Kind: ChartDataPointKind.HeatmapCell, RowIndex: 1, ColumnIndex: 0, CategoryIndex: null }
            && moved is { AddedItems.Count: 0, RemovedItems.Count: 0 },
            "A keyed cell can move between keyed rows without changing identity");

        var originalHeat = heat.Data;
        heat.Data = originalHeat.WithCell(1, 0, cell with { Value = 23 });
        Assert(
            originalHeat[1, 0]?.Value == 17
            && heat.Data[1, 0]?.Value == 23
            && heat.Data.RowLabels is ["A", "B"]
            && heat.Data.ColumnLabels is ["Monday"]
            && heat.Data.RowKeys is ["first", "second"]
            && heat.Data.ColumnKeys is ["mon"]
            && ChartSelection.GetSelectedPoint(heat)?.Context.Value == 23,
            "Replacing a cell preserves both axes and refreshes selected details");
        Throws<ArgumentException>(() => heat.Data.WithCell(0, 0, cell), "Replacing a cell still validates grid-wide keys");

        var originalLine = new LineChartData([new("A", [new(0, 0)])]);
        var points = new[] { new LineChartPoint(1, 1) };
        var appended = originalLine.AppendPoints(0, points);
        points[0] = new LineChartPoint(1, 9);
        Assert(
            appended.Series[0].Points[1].Y == 1 && originalLine.Series[0].Points.Count == 1,
            "Batch updates keep both old snapshots and caller buffers isolated");
        var edited = data.WithValue(0, 0, 99);
        Assert(
            edited.Series[0].Values[0] == 99
            && data.Series[0].Values[0] == 11
            && edited.CategoryKeys == data.CategoryKeys
            && edited.Series[1] == data.Series[1], "A bar edit shares unchanged snapshot data and preserves old values");

        var pie = new DoughnutGraph();
        pie.AddSeries("One", Microsoft.UI.Colors.Red);
        pie.AddSeries("Two", Microsoft.UI.Colors.Blue);
        var meter = new VerticalUsageBar();
        Assert(
            ChartSelection.TrySelectSeriesByIndex(pie, 1) && ChartSelection.TrySelectSeriesByIndex(meter, 0),
            "Imperative pie and single-value meter expose valid source indices");
        var pending = new BarChart();
        ChartSelection.SetSelectedIndex(pending, 1);
        pending.Data = data;
        Assert(ChartSelection.GetSelectedItem(pending)?.SeriesKey == "mobile", "An initial index resolves after assigning data");

        Throws<ArgumentOutOfRangeException>(() => data.WithValue(-1, 0, 0), "Bar series index is checked");
        Throws<ArgumentOutOfRangeException>(() => data.WithValue(0, 2, 0), "Bar category index is checked");
        Throws<ArgumentOutOfRangeException>(() => heat.Data.WithCell(2, 0, cell), "Heatmap row is checked");
        Throws<ArgumentOutOfRangeException>(() => heat.Data.WithCell(0, -1, cell), "Heatmap column is checked");
        Throws<ArgumentOutOfRangeException>(() => new ScatterChartData([]).AppendPoints(-1), "Scatter series index is checked");
        Throws<ArgumentOutOfRangeException>(() => new LineChartData([]).AppendPoints(0), "Line series index is checked");
    }

    private static void VerifyScatterNavigation()
    {
        var chart = new ScatterChart { XAxis = new(0, 100), YAxis = new(0, 200) };
        Assert(!chart.ZoomBy(2) && !chart.PanBy(1, 0), "Navigation without scatter data has no effect");
        chart.Data = new ScatterChartData([new("Series", [new(10, 10), new(80, 90)])]);
        var changes = 0;
        var properties = 0;
        chart.ViewportChanged += (_, _) => changes++;
        chart.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(ScatterChart.VisibleViewport))
            {
                properties++;
            }
        };
        Assert(
            chart.ZoomBy(2, 0, 1) && chart.VisibleViewport == new ScatterChartViewport(0, 50, 100, 200) && chart.Viewport is null,
            "Scatter zoom honors both anchors before loading the template");
        Assert(
            chart.PanBy(0.5, -0.5) && chart.VisibleViewport == new ScatterChartViewport(25, 75, 50, 150),
            "Scatter pan uses fractions of the visible width and height");
        Assert(
            chart.PanBy(12, -9) && chart.VisibleViewport == new ScatterChartViewport(50, 100, 0, 100) && !chart.PanBy(1, -1),
            "Scatter panning stops at both configured limits");
        Assert(
            chart.ZoomBy(0.5) && chart.VisibleViewport is null && changes == 4 && properties == 4,
            "Returning to the full extent reports one visible viewport change");
        Throws<ArgumentOutOfRangeException>(() => chart.ZoomBy(0), "Reject a zero scatter zoom factor");
        Throws<ArgumentOutOfRangeException>(() => chart.ZoomBy(2, double.NaN), "Reject an invalid scatter X anchor");
        Throws<ArgumentOutOfRangeException>(() => chart.ZoomBy(2, 0, 2), "Reject an invalid scatter Y anchor");
        Throws<ArgumentOutOfRangeException>(() => chart.PanBy(0, double.PositiveInfinity), "Reject an infinite scatter pan");

        var source = new ScatterChart { Viewport = new(10, 90, 20, 180) };
        BindTo(chart, ScatterChart.ViewportProperty, source, nameof(ScatterChart.Viewport));
        Assert(chart.VisibleViewport == source.Viewport, "A scatter viewport binding sets the initial visible bounds");
        Assert(chart.ZoomBy(2) && chart.Viewport == source.Viewport, "Scatter zoom preserves the bound request");
        Assert(
            chart.VisibleViewport is { } zoomed
            && Math.Abs(zoomed.MinimumX - 30) < 1e-10
            && Math.Abs(zoomed.MaximumX - 70) < 1e-10
            && Math.Abs(zoomed.MinimumY - 60) < 1e-10
            && Math.Abs(zoomed.MaximumY - 140) < 1e-10, $"Scatter zoom halves the bound range around its center ({chart.VisibleViewport})");
        chart.ResetViewport();
        chart.ResetViewport();
        Assert(
            chart.VisibleViewport is null && chart.Viewport == source.Viewport && changes == 7,
            "Scatter reset fits data without writing the bound property or sending duplicate notifications");
        source.Viewport = new(25, 75, 50, 150);
        Assert(
            chart.VisibleViewport == source.Viewport && changes == 8 && properties == changes,
            "A one-way scatter viewport binding still updates after zoom and reset");
        chart.Viewport = new(25, 75, 50, 150);
        Assert(changes == 8, "Equal scatter bounds do not notify twice");

        chart.Viewport = new(90, 110, 20, 40);
        Assert(
            chart.PanBy(-0.5, 0) && chart.VisibleViewport == new ScatterChartViewport(80, 100, 20, 40),
            "Panning a partially visible scatter viewport preserves its full width");
        chart.Viewport = new(110, 130, -40, -20);
        Assert(
            chart.PanBy(-2, 3) && chart.VisibleViewport == new ScatterChartViewport(70, 90, 20, 40),
            "Scatter panning can return a disjoint viewport to both axes");
        chart.Viewport = new(90, 110, -40, -20);
        Assert(
            chart.ZoomBy(2) && chart.VisibleViewport == new ScatterChartViewport(90, 100, 0, 10),
            "Scatter zoom constrains the window after scaling the full requested span");

        chart.XAxis = new(-100, 100);
        chart.Viewport = new(-100, 0, 20, 40);
        Assert(
            chart.ZoomBy(3, anchorX: 1) && chart.VisibleViewport?.MaximumX == 0,
            "Right-anchored scatter zoom keeps the exact endpoint visible");
        var unit = Math.ScaleB(1, 1022);
        chart.XAxis = new(0, 3 * unit);
        chart.Viewport = new(-3 * unit, -2 * unit, 20, 40);
        Assert(
            chart.PanBy(4, 0) && chart.VisibleViewport == new ScatterChartViewport(unit, 2 * unit, 20, 40),
            "Scatter panning keeps finite endpoints even when the displacement exceeds double.MaxValue");
        chart.XAxis = new(-double.MaxValue, double.MaxValue);
        chart.Viewport = new(-double.MaxValue, double.MaxValue, 20, 40);
        Assert(
            chart.ZoomBy(2) && chart.VisibleViewport == new ScatterChartViewport(-double.MaxValue / 2, double.MaxValue / 2, 25, 35),
            "Scatter zoom supports finite endpoints whose span exceeds double.MaxValue");
    }

    private static async Task VerifyAxisContractsAsync(Grid host)
    {
        var ticks = new List<double>();
        var bars = new BarChart
        {
            Data = new BarChartData(["A", "B"], [new("Orders", [7, 23])]),
            Minimum = -30,
            Maximum = 70,
            Height = 220,
            ValueAxis = new ChartAxisOptions { BoundsMode = ChartAxisBoundsMode.Exact, TickFormatter = Tick },
        };

        string Tick(double value)
        {
            ticks.Add(value);
            return value.ToString(CultureInfo.InvariantCulture);
        }

        host.Children.Add(bars);
        try
        {
            await WaitForAsync(() => ticks.Count > 0);
            Assert(ticks.Min() == -30 && ticks.Max() == 70, "Exact bar bounds inherit both chart limits");
            ticks.Clear();
            bars.ValueAxis = new ChartAxisOptions(maximum: 41) { BoundsMode = ChartAxisBoundsMode.Exact, TickFormatter = Tick };
            Assert(ticks.Min() == -30 && ticks.Max() == 41, "An axis limit overrides only its side of an exact bar scale");
            ticks.Clear();
            bars.Minimum = double.NaN;
            Assert(ticks.Min() == 0 && ticks.Max() == 41, "Automatic exact bar bounds retain the zero baseline");
            var options = bars.ValueAxis;
            var axis = new ChartAxis { Minimum = -15, Maximum = 35, BoundsMode = ChartAxisBoundsMode.Exact, TickFormatter = Tick };
            ticks.Clear();
            bars.ValueAxisDefinition = axis;
            Assert(
                ticks.Min() == -15 && ticks.Max() == 35 && bars.ValueAxis == options,
                "A live axis takes precedence without replacing the snapshot");
            int Guides() => GetPlot(bars).Children.OfType<Line>().Count();
            var guides = Guides();
            bars.GridLineVisibility = ChartGridLineVisibility.Collapsed;
            var baseline = Guides();
            Assert(guides > baseline, "An automatic value axis inherits the chart grid setting");
            axis.GridLineVisibility = ChartGridLineVisibility.Visible;
            Assert(Guides() == guides, "An explicit axis grid overrides a hidden chart grid");
            bars.GridLineVisibility = ChartGridLineVisibility.Visible;
            axis.GridLineVisibility = ChartGridLineVisibility.Collapsed;
            Assert(Guides() == baseline, "An axis can suppress a visible chart grid without hiding the baseline");
            axis.GridLineVisibility = ChartGridLineVisibility.Auto;
            bars.ClearValue(BarChart.GridLineVisibilityProperty);
            Assert(
                bars.GridLineVisibility == ChartGridLineVisibility.Auto && Guides() == guides,
                "Clearing chart and axis overrides restores the default grid");
            ticks.Clear();
            axis.Maximum = 49;
            Assert(ticks.Min() == -15 && ticks.Max() == 49, "Editing a bound redraws the bar scale");
            axis.Minimum = 50;
            ticks.Clear();
            axis.Minimum = -7;
            Assert(ticks.Min() == -7 && ticks.Max() == 49, "The axis recovers from temporarily reversed bindings");
            var second = new BarChart { Data = bars.Data, ValueAxisDefinition = axis, Height = 220 };
            host.Children.Add(second);
            try
            {
                await WaitForAsync(() => second.IsLoaded && second.ActualHeight > 0);
                ticks.Clear();
                bars.ClearValue(BarChart.ValueAxisDefinitionProperty);
                Assert(
                    ticks.Min() == 0 && ticks.Max() == 41 && bars.ValueAxis == options,
                    "Removing the definition restores the original axis options");
                ticks.Clear();
                axis.Maximum = 53;
                Assert(
                    ticks.Min() == -7 && ticks.Max() == 53 && !ticks.Contains(41), "A shared axis continues to update the remaining chart");
                second.ValueAxisDefinition = null;
                ticks.Clear();
                axis.Maximum = 55;
                Assert(ticks.Count == 0, "A detached definition does not redraw previous owners");
            }
            finally
            {
                host.Children.Remove(second);
            }

            ChartDataPoint? legendPoint = null;
            bars.LegendValueFormatter = (point, _) =>
            {
                legendPoint = point;
                return "last";
            };
            bars.LegendValueMode = ChartLegendValueMode.Value;
            Assert(
                legendPoint is { Kind: ChartDataPointKind.Bar, CategoryIndex: 1, Context.Value: 23 },
                "The legend formatter gets the last source bar");
            bars.LegendValueFormatter = null;
            ticks.Clear();
            bars.Mode = BarChartMode.Stacked100;
            Assert(ticks.Min() == 0 && ticks.Max() == 1, "Stacked percentages ignore numeric axis and chart limits");
        }
        finally
        {
            host.Children.Remove(bars);
        }

        ticks.Clear();
        var times = new List<DateTimeOffset>();
        var start = new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.FromHours(1));
        var end = start.AddMinutes(10);
        var line = new LineChart
        {
            Height = 220,
            XAxis = new ChartAxisOptions
            {
                TickFormatter = Tick,
                TimeTickFormatter = time =>
                {
                    times.Add(time);
                    return time.ToString("HH:mm", CultureInfo.InvariantCulture);
                },
            },
            Data = new LineChartData([new("Time", [new(start, 1), new(end, 2)])]),
            Viewport = new(start, end),
        };
        host.Children.Add(line);
        try
        {
            await WaitForAsync(() => times.Count > 0 || ticks.Count > 0);
            Assert(
                ticks.Count == 0 && times.Count > 0 && times.All(t => t.Offset == TimeSpan.Zero && t >= start && t <= end),
                "Time ticks use UTC timestamps and bypass the numeric formatter");
            var expected = times.Distinct().ToArray();
            times.Clear();
            line.XAxisDefinition = new ChartAxis { TickFormatter = Tick, TimeTickFormatter = line.XAxis!.TimeTickFormatter };
            Assert(times.Distinct().SequenceEqual(expected) && ticks.Count == 0, "Bindable axes preserve absolute UTC time formatting");
            times.Clear();
            line.Data = new LineChartData([new("Time", [new(start.AddHours(-1), 0), new(start, 1), new(end, 2)])]);
            Assert(
                times.Distinct().SequenceEqual(expected) && ticks.Count == 0,
                "Prepending older data keeps tick timestamps stable in the same viewport");
            times.Clear();
            line.Data = new LineChartData([new("Numeric", [new(0, 1), new(10, 2)])]);
            Assert(times.Count == 0 && ticks.Count > 0, "Numeric axes use only the numeric formatter");
        }
        finally
        {
            host.Children.Remove(line);
        }
    }

    private static async Task VerifySelectionFallbackAsync(Grid host)
    {
        var pie = new DoughnutGraph
        {
            Height = 200,
            SelectionMode = ListViewSelectionMode.Single,
            SelectionUnit = ChartSelectionUnit.DataPoint,
            Data = new DoughnutGraphData([new("Slice", Microsoft.UI.Colors.Red)], [1]),
        };
        host.Children.Add(pie);
        try
        {
            var sourceType = typeof(ChartLegend).Assembly.GetType("JPSoftworks.DesktopToolkit.Charts.ChartLegendSource")!;
            var source = sourceType.GetMethod("For")!.Invoke(null, [pie]);
            var interaction = sourceType.GetProperty("Interaction")!;
            await WaitForAsync(() => interaction.GetValue(source) is not null);
            var presenter = interaction.GetValue(source)!;
            ChartSelectionChangeReason? reason = null;
            pie.SelectionChanged += (_, args) => reason = args.Reason;
            foreach (var unit in new[] { ChartSelectionUnit.DataPoint, ChartSelectionUnit.Category })
            {
                pie.SelectionUnit = unit;
                Assert(
                    (bool)presenter.GetType().GetMethod("Toggle")!.Invoke(presenter, [0])!
                    && pie.SelectedIndex == 0
                    && pie.SelectedItem?.Unit == ChartSelectionUnit.Series
                    && pie.SelectionUnit == unit
                    && reason == ChartSelectionChangeReason.UserInteraction,
                    $"Unsupported {unit} input selects a series and preserves the requested unit");
                pie.ClearSelection();
            }
        }
        finally
        {
            host.Children.Remove(pie);
        }
    }

    private static void VerifySelectionContracts()
    {
        var scatter = new ScatterChart();
        ChartSelection.SetMode(scatter, ListViewSelectionMode.Extended);
        var model = ChartSelection.GetModel(scatter);
        var changes = new List<ChartSelectionChangedEventArgs>();
        model.SelectionChanged += (_, args) => changes.Add(args);
        var first = new ScatterChartPoint(1, 5) { Key = "one" };
        var second = new ScatterChartPoint(1, 6) { Key = "two" };
        scatter.Data = new ScatterChartData([new ScatterChartSeries("Repeated", [first, second]) { Key = "A" }]);
        Assert(
            ChartSelection.TrySelectPointsByIndex(scatter, [(0, 0), (0, 1), (0, 0)])
            && changes is [{ AddedItems.Count: 2, RemovedItems.Count: 0 }]
            && model.SelectedItems.Count == 2, "A multi-point commit deduplicates source positions and notifies once");
        var previous = model.SelectedItems;
        Assert(
            ChartSelection.TrySelectPointsByIndex(scatter, [(0, 0), (0, 1)]) && model.SelectedItems == previous && changes.Count == 1,
            "Repeating a point batch preserves the selection without raising another change");
        var replacement = new ScatterChartPoint(1, 15) { Key = "one" };
        scatter.Data = new ScatterChartData(
            [new("Repeated", [first]), new ScatterChartSeries("Repeated", [second, replacement]) { Key = "A" }]);
        Assert(
            previous[0].Point?.Context.Value == 5
            && model.SelectedItems[0].Point is { Kind: ChartDataPointKind.ScatterPoint, SeriesIndex: 1, Index: 1, Context.Value: 15 }
            && changes is [_, { Reason: ChartSelectionChangeReason.DataRefresh, AddedItems.Count: 0, RemovedItems.Count: 0 }],
            "Reorder updates the selection without inventing changes");
        Assert(
            !ChartSelection.TrySelectPointsByIndex(scatter, [(0, 0), (1, 9)]) && changes.Count == 2,
            "Invalid batches leave selection intact");
        var old = scatter.Data;
        scatter.Data = old.AppendPoints(1, new ScatterChartPoint(3, 5));
        Assert(
            old.Series[1].Points.Count == 2 && scatter.Data.Series[1].Points.Count == 3 && model.SelectedItems.Count == 2,
            "Appending to a snapshot preserves selected keys and the old array");
        Assert(
            ChartSeriesVisibility.SetVisible(scatter, 1, false)
            && model.SelectedItems.Count == 0
            && changes[^1] is { Reason: ChartSelectionChangeReason.SeriesVisibilityChanged, RemovedItems.Count: 2 },
            "Hiding a series removes its selected points as one change");
        ChartSelection.SetSelectedIndex(scatter, 1);
        Assert(
            ChartSelection.GetSelectedIndex(scatter) == -1 && ChartSelection.GetSelectedItem(scatter) is null,
            "The legacy selected index cannot refer to a hidden series");
        ChartSelection.TrySelectPoint(scatter, 0, 0);
        var current = ChartSelection.GetSelectedItem(scatter);
        var committed = changes.Count;
        ChartSelection.SetSelectedIndex(scatter, 1);
        Assert(
            ChartSelection.GetSelectedIndex(scatter) == -1
            && ChartSelection.GetSelectedItem(scatter) == current
            && changes.Count == committed, "Rejecting a hidden index preserves the point and does not commit a series");
        Assert(
            !ChartSelection.TrySelectPoint(scatter, 1, 0)
            && !ChartSelection.TrySelectPointsByIndex(scatter, [(0, 0), (1, 0)])
            && ChartSelection.GetSelectedItem(scatter) == current, "A hidden point fails atomically");
        ChartSeriesVisibility.SetVisible(scatter, 1, true);
        var heat = new HeatmapChart
        {
            Data = new HeatmapChartData(new HeatmapChartCell?[,] { { null, new HeatmapChartCell(4) { Key = "one" } } }),
        };
        var group = new ChartInteractionGroup { Links = ChartInteractionLinks.Selection | ChartInteractionLinks.Inspection };
        ChartInteractionGroup.SetGroup(scatter, group);
        ChartInteractionGroup.SetGroup(heat, group);
        ChartSelectionChangedEventArgs? received = null;
        ChartSelection.GetModel(heat).SelectionChanged += (_, change) => received = change;
        Assert(
            ChartSelection.TrySelectPoint(scatter, 1, 1)
            && ChartSelection.GetSelectedPoint(heat) is { Index: 1, Key: "one", Context.Value: 4 }
            && !ChartSelection.TrySelectPoint(heat, 0, 0), "Linked cell selection uses exact source keys and ignores missing cells");
        Assert(
            received?.Reason == ChartSelectionChangeReason.Linked && changes[^1].Reason == ChartSelectionChangeReason.Programmatic,
            "Only the receiving view reports a linked selection");
        ChartInteractionGroup.SetGroup(heat, null);
        ChartSelection.Clear(scatter);
        Assert(ChartSelection.GetSelectedPoint(heat)?.Key == "one", "Leaving the group stops propagation");
        var single = new ScatterChart { Data = scatter.Data };
        ChartInteractionGroup.SetGroup(single, group);
        ChartSelection.TrySelectPointsByIndex(scatter, [(1, 0), (1, 1)]);
        Assert(
            ChartSelection.GetSelectedItems(single).Count == 1 && model.SelectedItems.Count == 2,
            "The receiving view can keep a single item without truncating the source batch");
        single.Data = single.Data.AppendPoints(1, new ScatterChartPoint(7, 9));
        Assert(
            model.SelectedItems.Count == 2 && ChartSelection.GetSelectedPoint(single)?.Key == "one",
            "A keyed refresh on the receiving view cannot change the source selection");
        var beforeRemoval = changes.Count;
        single.SelectionChanged += (_, change) => received = change;
        single.Data = new ScatterChartData([new ScatterChartSeries("Repeated", [second]) { Key = "A" }]);
        Assert(
            single.SelectedItems.Count == 0
            && received is { Reason: ChartSelectionChangeReason.DataRefresh, RemovedItems.Count: 1 }
            && model.SelectedItems.Count == 2
            && changes.Count == beforeRemoval, "Dropping the receiver's selected key clears only the receiver");
        single.SelectionMode = ListViewSelectionMode.Multiple;
        single.Data = scatter.Data;
        scatter.ClearSelection();
        scatter.TrySelectPointsByIndex((1, 0), (1, 1));
        single.Data = new ScatterChartData([new ScatterChartSeries("Repeated", [second]) { Key = "A" }]);
        Assert(
            single.SelectedItems.Count == 1 && model.SelectedItems.Count == 2 && received?.Reason == ChartSelectionChangeReason.DataRefresh,
            "A partial data refresh cannot prune another chart's batch");
        single.ClearSelection();
        Assert(
            model.SelectedItems.Count == 0 && changes[^1].Reason == ChartSelectionChangeReason.Linked,
            "An explicit programmatic clear still propagates");
        ChartInteractionGroup.SetGroup(single, null);
        heat.Data = heat.Data.WithCell(0, 1, null);
        Assert(ChartSelection.GetSelectedItem(heat) is null, "Removing a selected heatmap cell clears stale details");
        var bars = new BarChart { Data = new BarChartData(["A", "A"], [new("Metric", [1, 2])], ["a", "b"]) };
        Assert(ChartSelection.TrySelectCategory(bars, 1), "Categories are selectable across series");
        bars.Data = new BarChartData(["A", "A"], [new("Metric", [4, 3])], ["b", "a"]);
        Assert(
            ChartSelection.GetSelectedItem(bars) is { CategoryKey: "b", CategoryIndex: 0 },
            "Repeated labels preserve category key identity");
        VerifyIndexedSelections();
        var tree = new TreemapChart
        {
            Data = new HierarchyChartData(
                new HierarchyChartNode(
                    "root", "Disk", new HierarchyChartNode("s", "Small", 1),
                    new HierarchyChartNode("b", "Big", new HierarchyChartNode("p", "Photo", 9)))),
        };
        ChartSelection.SetSelectionEffect(tree, ChartSelectionEffect.None);
        Assert(
            ChartSelection.TrySelectNode(tree, "p")
            && ChartSelection.GetSelectedPoint(tree) is { Kind: ChartDataPointKind.HierarchyNode, Context.Value: 9 },
            "An exact node can drive a detail panel with no dimming");
        var backStates = new List<bool>();
        tree.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(tree.CanNavigateBack))
            {
                backStates.Add(tree.CanNavigateBack);
            }
        };
        Assert(
            tree.TryNavigateTo("b")
            && ChartHierarchy.CanNavigateBack(tree)
            && ChartHierarchy.TryNavigateBack(tree)
            && !tree.CanNavigateBack
            && !tree.TryNavigateTo("p")
            && backStates is [true, false], "Hierarchy navigation updates the back command for both chart and attached calls");
        var pie = new DoughnutGraph { Data = new DoughnutGraphData([new("Slice", Microsoft.UI.Colors.Red)], [1]) };
        ChartSelection.SetSelectionEffect(pie, ChartSelectionEffect.None);
        ChartSelection.SetSelectedIndex(pie, 0);
        pie.Data = null;
        Assert(ChartSelection.GetSelectedIndex(pie) == -1, "An empty doughnut clears selection even with feedback disabled");
    }

    private static void VerifyVisibleNavigation()
    {
        var data = new LineChartData(
        [
            new("Near", [new(0, 1), new(10, 2)]) { Key = "near" },
            new("Far", [new(900, 2), new(1000, 1)]) { Key = "far" }
        ]);
        var chart = new LineChart { Data = data };
        chart.ZoomBy(2);
        ChartSeriesVisibility.SetVisible(chart, 1, false);
        Assert(
            chart.VisibleViewport is null
            && chart.ZoomBy(2)
            && chart.VisibleViewport == new LineChartViewport(2.5, 7.5)
            && chart.PanBy(1)
            && chart.VisibleViewport == new LineChartViewport(5, 10),
            "Hiding a disjoint series fits a temporary zoom and navigates only visible data");
        chart.ResetViewport();
        ChartSeriesVisibility.SetVisible(chart, 0, false);
        Assert(!chart.ZoomBy(2) && data.Extent == new LineChartViewport(0, 1000), "All hidden leaves the source extent intact");
        ChartSeriesVisibility.ShowAll(chart);
        Assert(chart.ZoomBy(2) && chart.VisibleViewport == new LineChartViewport(250, 750), "Showing all restores the full range");
        chart.ResetViewport();
        chart.ZoomBy(2, 0);
        ChartSeriesVisibility.SetVisible(chart, 1, false);
        Assert(chart.VisibleViewport is null, "An edge-anchored zoom fits the remaining visible data");
        ChartSeriesVisibility.ShowAll(chart);
        var group = new LineChartViewportGroup();
        chart.ViewportGroup = group;
        var peer = new LineChart { Data = new LineChartData([new("Other", [new(5, 2), new(20, 1)])]), ViewportGroup = group };
        chart.ZoomBy(2, 0);
        ChartSeriesVisibility.SetVisible(chart, 1, false);
        Assert(
            chart.VisibleViewport == new LineChartViewport(0, 20) && peer.VisibleViewport == chart.VisibleViewport,
            "The group recomputes the union from each member's visible series");
        chart.Viewport = new LineChartViewport(900, 920);
        ChartSeriesVisibility.ShowAll(chart);
        ChartSeriesVisibility.SetVisible(chart, 1, false);
        Assert(
            peer.VisibleViewport == chart.Viewport && chart.Viewport == new LineChartViewport(900, 920),
            "Visibility preserves explicitly requested windows");

        var describe = typeof(ChartSelectionModel).GetMethod("DescribeSeries", BindingFlags.NonPublic | BindingFlags.Static)!;
        var gauge = new RadialGauge { BandsSource = [new(120, 150, Microsoft.UI.Colors.Red, "Reserve")] };
        var description = (string)describe.Invoke(null, [gauge, 1])!;
        Assert(
            description.Contains("Reserve") && description.Contains("120") && description.Contains("150"),
            "An off-scale gauge band announces its name and original interval");
        var funnel = new FunnelChart { Data = new FunnelChartData(new FunnelChartStage("Sales", 42) { Key = "private" }) };
        Assert(describe.Invoke(null, [funnel, 0]) is "Sales", "Stage announcements are independent of legend entries and keys");
    }

    private static void VerifyRangeVisibility()
    {
        var select = typeof(LineChart).GetMethod("SetSelectedRange", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var data = new LineChartData(
        [
            new("Near", [new(0, 1), new(10, 2)]),
            new("Far", [new(90, 2), new(100, 1)])
        ]);
        var chart = new LineChart { Data = data };
        var near = new LineChartViewport(2, 5);
        var far = new LineChartViewport(92, 95);
        var changes = 0;
        chart.RangeSelectionChanged += (_, _) => changes++;
        select.Invoke(chart, [near]);
        changes = 0;
        ChartSeriesVisibility.SetVisible(chart, 1, false);
        ChartSeriesVisibility.ShowAll(chart);
        Assert(chart.SelectedRange == near && changes == 0, "Fitting a visible series keeps the range without transient clears");
        chart.ZoomBy(2, 0);
        select.Invoke(chart, [near]);
        changes = 0;
        ChartSeriesVisibility.SetVisible(chart, 1, false);
        Assert(
            chart.VisibleViewport is null && chart.SelectedRange == near && changes == 0,
            "Fitting an oversized temporary zoom keeps a range inside the remaining extent");
        ChartSeriesVisibility.ShowAll(chart);
        chart.Viewport = new LineChartViewport(0, 100);
        select.Invoke(chart, [far]);
        changes = 0;
        ChartSeriesVisibility.SetVisible(chart, 1, false);
        Assert(
            chart.SelectedRange is null && changes == 1 && chart.VisibleViewport == chart.Viewport,
            "A fixed viewport cannot keep a range beyond all remaining data");
        chart.Viewport = null;
        ChartSeriesVisibility.ShowAll(chart);
        var group = new LineChartViewportGroup { IsRangeSelectionSynchronized = true };
        chart.ViewportGroup = group;
        var peer = new LineChart { Data = new LineChartData([new("Other", [new(0, 1), new(20, 2)])]), ViewportGroup = group };
        var peerChanges = 0;
        peer.RangeSelectionChanged += (_, _) => peerChanges++;
        var reference = new ReferenceLineItem { Value = 5 };
        chart.XAxisDefinition = new ChartAxis { ReferenceItems = { reference } };
        var shared = new LineChartViewport(12, 16);
        select.Invoke(chart, [shared]);
        changes = peerChanges = 0;
        reference.Label = "Target";
        reference.Value = 8;
        chart.XAxisDefinition.ReferenceItems.Add(new ReferenceBandItem { Start = 2, End = 7 });
        chart.XAxisDefinition.References = new ChartAxisReferences();
        chart.XAxisDefinition.References = null;
        Assert(
            chart.SelectedRange == shared && peer.SelectedRange == shared && changes == 0 && peerChanges == 0,
            "Reference edits, additions and snapshot changes leave a synchronized selection intact");
        ChartSeriesVisibility.SetVisible(chart, 1, false);
        Assert(
            chart.SelectedRange == shared && peer.SelectedRange == shared && changes == 0 && peerChanges == 0,
            "Synchronized ranges follow the combined visible data without extra notifications");
        ChartSeriesVisibility.ShowAll(chart);
        select.Invoke(chart, [far]);
        changes = peerChanges = 0;
        ChartSeriesVisibility.SetVisible(chart, 1, false);
        Assert(
            chart.SelectedRange is null && peer.SelectedRange is null && changes == 1 && peerChanges == 1,
            "A range outside the shared extent clears once per synchronized chart");
        group.IsRangeSelectionSynchronized = false;
        ChartSeriesVisibility.ShowAll(chart);
        select.Invoke(chart, [shared]);
        select.Invoke(peer, [shared]);
        changes = peerChanges = 0;
        ChartSeriesVisibility.SetVisible(chart, 1, false);
        Assert(
            chart.SelectedRange is null && peer.SelectedRange == shared && changes == 1 && peerChanges == 0,
            "Independent ranges use each member's visible data even with a shared viewport");
    }

    private static async Task VerifySankeyInteractionsAsync(Grid host)
    {
        SankeyChartNode[] nodes = [new("a", "A"), new("unused", "Unused"), new("b", "B")];
        var link = new SankeyChartLink("a", "b", 7) { Key = "b" };
        var parallel = link with { Key = "other", Value = 9 };
        var zero = new SankeyChartLink("a", "unused", 0);
        var source = new SankeyChart { Data = new(nodes, [link, parallel]), Height = 200 };
        var target = new SankeyChart { Data = new(nodes, [zero, parallel, link]), Height = 200 };
        var group = new ChartInteractionGroup { Links = ChartInteractionLinks.Inspection };
        ChartInteractionGroup.SetGroup(source, group);
        ChartInteractionGroup.SetGroup(target, group);
        var views = new Grid { IsHitTestVisible = false, Children = { source, target } };
        host.Children.Add(views);
        try
        {
            await WaitForAsync(() =>
                target.IsLoaded
                && source.IsLoaded
                && Descendants(target).OfType<ChartPath>().Count(path => path.Data is PathGeometry) == 2);
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            static object Field(object owner, string name) => owner.GetType().GetField(name, fields)!.GetValue(owner)!;
            var inspector = Field(Field(target, "_presenter"), "_inspector");
            var preview = typeof(ChartInteractionGroup).GetMethod("PublishPreview", BindingFlags.NonPublic | BindingFlags.Static)!;
            Assert(source.TrySelectLink("b"), "The linked source has a keyed ribbon");
            preview.Invoke(null, [source, source.SelectedPoint, -1]);
            Assert(
                (int)Field(inspector, "_selected") == 1
                && Field(inspector, "_linked") is ChartDataPoint { Index: 2, Context.Item: SankeyChartLink { Key: "b" } },
                "Linked inspection resolves parallel ribbons across reordered inputs and omitted zeros");
            target.Data = new(nodes, [link with { Value = 12 }, parallel]);
            Assert(
                (int)Field(inspector, "_selected") == 0 && Field(inspector, "_linked") is ChartDataPoint { Context.Value: 12 },
                "A linked ribbon moves and refreshes by key");
            target.Data = new(nodes, [parallel]);
            Assert((int)Field(inspector, "_selected") == -1, "A removed linked ribbon cannot match a node with the same key");
            Assert(source.TrySelectNode("b"), "The linked source has a keyed node");
            preview.Invoke(null, [source, source.SelectedPoint, -1]);
            Assert(
                (int)Field(inspector, "_selected") == 2
                && Field(inspector, "_linked") is ChartDataPoint { Context.Item: SankeyChartNode { Key: "b" } },
                "Linked inspection finds nodes after the rendered ribbons");
            preview.Invoke(null, [source, null, -1]);

            target.SelectionUnit = ChartSelectionUnit.Series;
            target.SelectionMode = ListViewSelectionMode.Single;
            Assert(
                target.TrySelectSeriesByIndex(2)
                && !target.TrySelectSeriesByIndex(1)
                && !target.TrySelectSeriesByKey("unused")
                && target.SelectedIndex == 2, "Selecting an inactive node leaves the selected series unchanged");
            target.SelectedIndex = 1;
            Assert(target.SelectedIndex == 2, "SelectedIndex rejects omitted nodes");
            var indices = typeof(ChartSeriesVisibility).GetMethod("VisibleIndices", BindingFlags.NonPublic | BindingFlags.Static)!;
            Assert(
                indices.Invoke(null, [target, nodes.Length]) is int[] visible && visible is [0, 2],
                "Sankey keyboard navigation skips inactive nodes without renumbering the rest");
            target.Data = new(nodes, [zero with { Value = 5 }]);
            Assert(target.SelectedIndex == -1 && target.SelectedItem is null, "A series selection clears when its node disappears");
        }
        finally
        {
            ChartInteractionGroup.SetGroup(source, null);
            ChartInteractionGroup.SetGroup(target, null);
            host.Children.Remove(views);
        }
    }

    private static async Task VerifyInlineDoughnutAsync(Grid host)
    {
        var slice = new DoughnutSlice { Key = "one", Value = 10 };
        var chart = new DoughnutGraph
        {
            Slices = { slice }, SelectionMode = ListViewSelectionMode.Single, SelectionEffect = ChartSelectionEffect.None,
        };
        host.Children.Add(chart);
        try
        {
            await WaitForAsync(() => chart.Series.Count == 1);
            Assert(chart.TrySelectSeriesByKey("one"), "A keyed inline doughnut slice can be selected without a visual effect");
            var changes = new List<ChartSelectionChangedEventArgs>();
            chart.SelectionChanged += (_, change) => changes.Add(change);
            slice.Offset = 4;
            await WaitForAsync(() => chart.Series is [{ Offset: 4 }]);
            Assert(
                chart.SelectedIndex == 0 && chart.SelectedItem?.SeriesKey == "one" && changes.Count == 0,
                "A valid offset preserves selection without a notification");
            slice.Offset = -1;
            await WaitForAsync(() => chart.Series.Count == 0);
            Assert(
                chart.SelectedIndex == -1
                && chart.SelectedItem is null
                && chart.SelectedItems.Count == 0
                && changes is [{ Reason: ChartSelectionChangeReason.DataRefresh, RemovedItems.Count: 1 }],
                "An invalid offset clears the unavailable slice selection exactly once");
            slice.Offset = 0;
            await WaitForAsync(() => chart.Series.Count == 1);
            Assert(
                chart.SelectedIndex == -1 && changes.Count == 1 && chart.TrySelectSeriesByKey("one"),
                "A corrected offset restores the slice without reviving its previous selection");
        }
        finally
        {
            host.Children.Remove(chart);
        }
    }

    private static async Task VerifyInlineFamiliesAsync(Grid host)
    {
        foreach (var property in new[] { ChartBase.SelectionUnitProperty, ChartSelection.UnitProperty })
        {
            var fresh = new SankeyChart();
            Assert(
                fresh.SelectionUnit == ChartSelectionUnit.DataPoint
                && ChartSelection.GetUnit(fresh) == ChartSelectionUnit.DataPoint
                && fresh.ReadLocalValue(property) == DependencyProperty.UnsetValue,
                "Sankey reports the point default before the theme loads without writing a local value");
            fresh.SetValue(property, ChartSelectionUnit.Series);
            Assert(
                fresh.SelectionUnit == ChartSelectionUnit.Series && ChartSelection.GetUnit(fresh) == ChartSelectionUnit.Series,
                "Explicit source selection takes precedence before loading");
            fresh.ClearValue(property);
            Assert(
                fresh.SelectionUnit == ChartSelectionUnit.DataPoint && ChartSelection.GetUnit(fresh) == ChartSelectionUnit.DataPoint,
                "Clearing source selection before loading restores the default");
            var sourceStyle = new Style(typeof(SankeyChart)) { Setters = { new Setter(property, ChartSelectionUnit.Series) }, };
            var sankey = new SankeyChart { Style = sourceStyle };
            host.Children.Add(sankey);
            try
            {
                await WaitForAsync(() => sankey.IsLoaded);
                Assert(
                    sankey.SelectionUnit == ChartSelectionUnit.Series && ChartSelection.GetUnit(sankey) == ChartSelectionUnit.Series,
                    "A source selection style set before loading takes precedence over the Sankey theme");
                sankey.ClearValue(FrameworkElement.StyleProperty);
                Assert(
                    sankey.SelectionUnit == ChartSelectionUnit.DataPoint && ChartSelection.GetUnit(sankey) == ChartSelectionUnit.DataPoint,
                    "Removing the app style restores the Sankey theme");
                sankey.Style = sourceStyle;
                Assert(
                    sankey.SelectionUnit == ChartSelectionUnit.Series && ChartSelection.GetUnit(sankey) == ChartSelectionUnit.Series,
                    "A source selection style set after loading replaces the Sankey theme default");
            }
            finally
            {
                host.Children.Remove(sankey);
            }
        }

        var leaf = new HierarchyNode { Label = "Leaf", Value = 8 };
        var branch = new HierarchyNode { Label = "A", Children = { leaf } };
        var tree = new TreemapChart { Nodes = { branch } };
        var segment = new UsageSegment { Value = 20 };
        var meter = new VerticalUsageBar { Segments = { segment } };
        var funnel = new FunnelChart
        {
            Series = { new FunnelSeries { Title = "Cohort", Stages = { new FunnelStage { Key = "stage", Value = 4 } } } },
        };
        host.Children.Add(tree);
        host.Children.Add(meter);
        host.Children.Add(funnel);
        try
        {
            var read = typeof(ChartSelection).GetMethod("Data", BindingFlags.Static | BindingFlags.NonPublic)!;
            HierarchyChartData? Tree() => (HierarchyChartData?)read.Invoke(null, [tree]);
            await WaitForAsync(() => Tree() is not null && meter.Series.Count == 1 && funnel.IsLoaded);
            var rootKey = Tree()!.Root.Key;
            ChartHierarchy.SetRootLabel(tree, "Storage");
            await WaitForAsync(() => Tree()?.Root.Label == "Storage");
            Assert(Tree()!.Root.Key == rootKey, "Changing the inline root label preserves its identity");
            var first = Tree()!.Root.Children[0];
            var brush = meter.Series[0].IndicatorBrush;
            Assert(
                ChartHierarchy.TryNavigateTo(tree, first.Key) && ChartSelection.TrySelectSeriesByKey(funnel, "stage"),
                "Inline branches support drill-down and summed stages retain keys");
            tree.Nodes.Insert(0, new HierarchyNode { Label = "B", Value = 11 });
            leaf.Value = 13;
            segment.Value = 44;
            await WaitForAsync(() => Tree()?.Root.Value == 24 && ((VerticalUsageBarData?)read.Invoke(null, [meter]))?.Values[0] == 44);
            Assert(
                ChartHierarchy.GetCurrentRootKey(tree) == first.Key
                && Tree()!.Root.Children[1].Key == first.Key
                && brush == meter.Series[0].IndicatorBrush,
                "Unkeyed branches keep their identity and meter value changes reuse automatic brushes");
            tree.Data = new HierarchyChartData(new HierarchyChartNode("external", "External", 3));
            leaf.Value = 20;
            Assert(Tree() == tree.Data, "An external tree overrides nested inline nodes");
            tree.Data = null;
            await WaitForAsync(() => Tree()?.Root.Value == 31);
        }
        finally
        {
            host.Children.Remove(tree);
            host.Children.Remove(meter);
            host.Children.Remove(funnel);
        }
    }

    private static async Task VerifyInlineLiveGraphAsync(Grid host)
    {
        var live = new LiveAreaGraph { Traces = { new LiveSeries { Key = "cpu" }, new LiveSeries { Key = "ram" } } };
        live.AppendSample(10, 90);
        Assert(live.Series.Count == 2, "Inline traces accept a sample before Loaded");
        live.Traces.Move(1, 0);
        live.AppendSample(70, 30);
        Assert(
            live.Series[0].Key == "ram" && LiveSamples(live).Count == 1,
            "An immediate append uses the new inline column order and starts fresh history");

        live.SeriesSource = new(new LiveGraphSeries("External", Microsoft.UI.Colors.Blue, Microsoft.UI.Colors.Blue));
        live.Traces.RemoveAt(0);
        Assert(live.Series is [{ Name: "External" }], "SeriesSource takes precedence over inline edits before Loaded");
        live.SeriesSource = null;
        live.Traces[0].Title = "CPU";
        await Task.Run(() => live.AppendSample(25));
        Assert(
            live.Series is [{ Key: "cpu", Name: "CPU" }] && HasCpuSample(live, 25),
            "Clearing SeriesSource restores the current inline columns for a worker before Loaded");

        var producer = new LiveAreaGraph { Traces = { new LiveSeries { Title = "CPU", Key = "cpu" } } };
        await Task.Run(() => producer.AppendSample(42));
        Assert(
            !producer.IsLoaded && HasCpuSample(producer, 42),
            "A worker can append the first inline sample before Loaded without a UI-thread append");
        host.Children.Add(producer);
        try
        {
            await WaitForAsync(() => producer.IsLoaded);
            Assert(
                HasCpuSample(producer, 42) && producer.Series is [{ Key: "cpu" }],
                "Loading a live graph preserves the worker's first sample and its column");
            await Task.Run(() => producer.AppendSample(51));
            Assert(
                LiveSamples(producer).Count == 2 && HasCpuSample(producer, 51), "A worker continues the same inline history after Loaded");
        }
        finally
        {
            host.Children.Remove(producer);
        }

        var onLoad = new LiveAreaGraph();
        var appended = false;
        onLoad.Loaded += (_, _) =>
        {
            onLoad.AppendSample(10);
            appended = true;
        };
        onLoad.Traces.Add(new LiveSeries());
        host.Children.Add(onLoad);
        try
        {
            await WaitForAsync(() => appended);
            Assert(onLoad.Series.Count == 1 && HasCpuSample(onLoad, 10), "An application Loaded handler can append to inline traces");
        }
        finally
        {
            host.Children.Remove(onLoad);
        }
    }

    private static async Task VerifySharedMarkLifetimeAsync()
    {
        static int HandlerCount(ChartAxisMark mark)
        {
            var changed = typeof(ChartAxisMark).GetProperties(BindingFlags.Instance | BindingFlags.NonPublic)
                .Single(property => property.Name.EndsWith(".Changed", StringComparison.Ordinal));
            return (changed.GetValue(mark) as Delegate)?.GetInvocationList().Length ?? 0;
        }

        static WeakReference ObserveTemporarily(ChartAxisMark line, ChartAxisMark band) =>
            new(new ChartAxis { ReferenceItems = { line, band } });

        var goal = new ReferenceLineItem { Value = 4 };
        var range = new ReferenceBandItem { Start = 4, End = 7 };
        var live = new ChartAxis { ReferenceItems = { goal, range } };
        var temporary = Enumerable.Range(0, 16).Select(_ => ObserveTemporarily(goal, range)).ToArray();
        for (var attempt = 0; attempt < 8 && temporary.Any(reference => reference.IsAlive); attempt++)
        {
            await Task.Delay(50);
            GC.Collect();
            await Task.Run(GC.WaitForPendingFinalizers);
            GC.Collect();
        }

        Assert(temporary.All(reference => !reference.IsAlive), "Retaining shared marks does not retain their axes");
        goal.Value = 5;
        Assert(HandlerCount(goal) == 1, "Editing a shared mark removes handlers for collected axes");
        var other = new ChartAxis { ReferenceItems = { range } };
        Assert(HandlerCount(range) == 2, "Reusing a shared mark prunes expired handlers before the next edit");
        other.ReferenceItems.Clear();
        live.References = new ChartAxisReferences();
        Assert(HandlerCount(goal) == 0 && HandlerCount(range) == 0, "Removing or overriding marks detaches the remaining handlers");
    }

    private static async Task VerifyInlineMarksAsync(Grid host)
    {
        var goal = new ReferenceLineItem { Value = 4, Label = "Goal", Pen = new ChartPen { Thickness = 3 } };
        var band = new ReferenceBandItem
        {
            Start = 4,
            End = 7,
            Label = "Working range",
            CrossMinimum = 2,
            CrossMaximum = 8
        };
        var axis = new ChartAxis { Minimum = 0, Maximum = 10, ReferenceItems = { goal, band, new ReferenceLineItem { Value = 8 } } };
        var paint = new SolidColorBrush(Microsoft.UI.Colors.Teal);
        var first = new MilestoneItem { X = 2, Label = "First", Fill = paint };
        var last = new MilestoneItem { X = 7, Y = 6, Label = "Last", Fill = paint };
        var line = new LineChart
        {
            Height = 240,
            YAxisDefinition = axis,
            Data = new LineChartData([new("Series", [new(0, 0), new(10, 10)])]),
            MilestoneItems = { first, last },
        };
        var scatter = new ScatterChart
        {
            Height = 240,
            YAxisDefinition = axis,
            Data = new ScatterChartData([new("Series", [new(0, 0), new(10, 10)])]),
            MilestoneItems = { last, first },
        };
        Throws<ArgumentNullException>(() => axis.ReferenceItems.Add(null!), "Axes reject null marks");
        Throws<ArgumentNullException>(() => line.MilestoneItems[0] = null!, "Charts reject null milestone replacements");
        host.Children.Add(line);
        host.Children.Add(scatter);
        try
        {
            await WaitForAsync(() => line.IsLoaded && scatter.IsLoaded && line.ActualWidth > 0 && scatter.ActualWidth > 0);
            var plot = GetLinePlot(line);
            var other = Descendants(scatter).OfType<Canvas>().Single(canvas => canvas.Name == "PART_Plot");

            static string[] Names(Canvas canvas) =>
                GetMilestoneLayer(canvas)?.Children.OfType<Polygon>().Select(item => AutomationProperties.GetName(item)).ToArray() ?? [];

            static bool HasBand(Canvas canvas) => canvas.Children.OfType<TextBlock>().Any(label => label.Text == "Working range");
            await WaitForAsync(() => Names(plot).Length == 2 && Names(other).Length == 2);
            Assert(
                line.Milestones is null
                && axis.References is null
                && Names(plot) is ["First", "Last"]
                && Names(other) is ["Last", "First"]
                && GetReferenceLines(plot) is [{ StrokeThickness: 3 }, _]
                && HasBand(plot)
                && HasBand(other), "A shared axis draws lines and a band while each chart keeps its own milestone order over bound data");

            var layer = GetMilestoneLayer(plot)!;
            var markers = layer.Children.OfType<Polygon>().ToArray();
            var highContrast = new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast;
            Assert(
                markers[1].Fill is null
                && (highContrast
                    || (markers[0].Fill == paint && markers[1].Stroke == paint && layer.Children.OfType<Line>().Single().Stroke == paint)),
                "Milestone Fill paints the timeline symbol and stem but leaves a point hollow with a colored outline");

            var gradient = new LinearGradientBrush
            {
                GradientStops =
                {
                    new GradientStop { Color = Microsoft.UI.Colors.Teal },
                    new GradientStop { Color = Microsoft.UI.Colors.Gold, Offset = 1 }
                }
            };
            band.Fill = gradient;
            first.Fill = gradient;

            bool UsesGradient(Canvas canvas) =>
                canvas.Children.OfType<Rectangle>().Any(rectangle => rectangle.Fill == gradient)
                && GetMilestoneLayer(canvas)?.Children.OfType<Line>().Single().Stroke == gradient;

            await WaitForAsync(() => highContrast || (UsesGradient(plot) && UsesGradient(other)));
            Assert(
                UsesGradient(plot) == !highContrast && UsesGradient(other) == !highContrast,
                "Shared bands and milestones retain the assigned WinUI gradient outside high contrast");

            band.IsVisible = false;
            goal.IsVisible = false;
            last.IsVisible = false;
            await WaitForAsync(() => Names(plot) is ["First"] && Names(other) is ["First"]);
            Assert(
                !HasBand(plot)
                && !HasBand(other)
                && GetReferenceLines(other).Length == 1
                && !Descendants(plot).OfType<TextBlock>().Any(label => label.Text is "Goal" or "Last"),
                "Hiding shared marks removes their symbols and labels from both owners");
            band.IsVisible = true;
            goal.IsVisible = true;
            last.IsVisible = true;
            await WaitForAsync(() => Names(plot) is ["First", "Last"] && Names(other) is ["Last", "First"]);
            Assert(HasBand(plot) && HasBand(other) && GetReferenceLines(other).Length == 2, "Showing shared marks restores their order");

            var instant = new DateTimeOffset(2026, 1, 12, 9, 0, 0, TimeSpan.Zero);
            goal.Timestamp = instant;
            band.EndTimestamp = instant;
            last.Timestamp = instant;
            await WaitForAsync(() => Names(plot) is ["First"]);
            Assert(
                !HasBand(plot) && GetReferenceLines(plot).Length == 1, "Conflicting typed and numeric coordinates hide only their marks");
            goal.Timestamp = null;
            band.EndTimestamp = null;
            last.Timestamp = null;
            await WaitForAsync(() => Names(plot) is ["First", "Last"]);
            Assert(HasBand(plot) && GetReferenceLines(plot).Length == 2, "Clearing typed coordinates restores numeric marks");

            var previous = GetReferenceLines(plot)[0].Y1;
            goal.Value = 5;
            band.CrossMaximum = 1;
            Assert(
                !HasBand(plot) && !HasBand(other) && GetReferenceLines(plot) is [var moved, _] && moved.Y1 < previous,
                "An incomplete cross range hides just its band while the other marks keep updating");
            band.CrossMaximum = 9;
            axis.ReferenceItems.Move(2, 0);
            Assert(
                HasBand(plot) && GetReferenceLines(other) is [_, { StrokeThickness: 3 }],
                "Restoring and reordering marks updates both owners");
            axis.References = new ChartAxisReferences((ChartReferenceLine[])[new(3)]);
            axis.ReferenceItems.Remove(goal);
            axis.ReferenceItems.Add(new ReferenceLineItem { Value = 6, Label = "Added" });
            Assert(GetReferenceLines(plot).Length == 1 && !HasBand(other), "A reference snapshot overrides inline changes");
            axis.References = null;
            Assert(
                HasBand(other)
                && GetReferenceLines(plot).Length == 2
                && plot.Children.OfType<TextBlock>().Any(label => label.Text == "Added"), "Clearing References restores the current marks");

            var range = SelectRange(line, 0.2, 0.6);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var presenter = typeof(LineChart).GetField("_presenter", flags)!.GetValue(line)!;
            var input = presenter.GetType().GetField("_viewportInput", flags)!.GetValue(presenter)!;
            var edit = input.GetType().GetField("_selectionEdit", flags)!;
            edit.SetValue(input, Activator.CreateInstance(Nullable.GetUnderlyingType(edit.FieldType)!));
            var scatterPresenter = typeof(ScatterChart).GetField("_presenter", flags)!.GetValue(scatter)!;
            var rectangle = (Rectangle)scatterPresenter.GetType().GetField("_rectangle", flags)!.GetValue(scatterPresenter)!;
            other.Children.Add(rectangle);
            first.Label = string.Empty;
            await WaitForAsync(() => Names(plot) is ["Last"] && Names(other) is ["Last"]);
            band.Label = "Updated";
            Assert(
                line.SelectedRange == range && edit.GetValue(input) is not null && rectangle.Parent == other,
                "Editing milestones and axis marks preserves a line range edit and a scatter drag rectangle");
            axis.Maximum = 11;
            Assert(edit.GetValue(input) is null && rectangle.Parent is null, "A scale change still cancels gestures");
            line.ClearRangeSelection();
            line.Milestones = new ChartMilestones(new ChartMilestone(4, "Override"));
            first.Label = "Edited";
            line.MilestoneItems.Move(1, 0);
            await WaitForAsync(() => Names(other) is ["Last", "Edited"]);
            Assert(Names(plot) is ["Override"], "Milestone overrides affect only the chart that owns them");
            line.Milestones = null;
            await WaitForAsync(() => Names(plot) is ["Last", "Edited"]);
            host.Children.Remove(line);
            await WaitForAsync(() => !line.IsLoaded);
            line.MilestoneItems[0] = new MilestoneItem { X = 3, Label = "Replacement" };
            host.Children.Add(line);
            await WaitForAsync(() => line.IsLoaded && Names(GetLinePlot(line)) is ["Replacement", "Edited"]);
            axis.ReferenceItems.Clear();
            scatter.MilestoneItems.Clear();
            await WaitForAsync(() => GetMilestoneLayer(other) is null);
            Assert(
                GetReferenceLines(other).Length == 0 && !HasBand(other) && Names(GetLinePlot(line)).Length == 2,
                "Clearing and reloading inline collections preserves unrelated marks");
        }
        finally
        {
            host.Children.Remove(line);
            host.Children.Remove(scatter);
        }
    }

    private static async Task VerifyInlineScatterAsync(Grid host)
    {
        var teal = new SolidColorBrush(Microsoft.UI.Colors.Teal);
        var gold = new SolidColorBrush(Microsoft.UI.Colors.Gold);
        var pending = new ScatterPoint { X = 8 };
        var retry = new ScatterPoint
        {
            X = 2,
            Y = 4,
            Key = "retry",
            Fill = gold,
            MarkerShape = ChartMarkerShape.Triangle
        };
        var series = new ScatterSeries
        {
            Title = "Requests",
            Key = "requests",
            Fill = teal,
            MarkerSize = 12,
            Points = { pending, new ScatterPoint { X = 6, Y = 8 }, new ScatterPoint { X = 2, Y = 3 }, retry },
        };
        var chart = new ScatterChart { Height = 240, Series = { series } };
        var source = new ScatterChart();
        chart.SetBinding(
            ScatterChart.DataProperty,
            new Binding { Source = source, Path = new PropertyPath(nameof(ScatterChart.Data)), Mode = BindingMode.OneWay, });
        host.Children.Add(chart);
        try
        {
            await WaitForAsync(() => chart.IsLoaded && chart.ActualWidth > 0);
            var plot = Descendants(chart).OfType<Canvas>().Single(canvas => canvas.Name == "PART_Plot");
            IEnumerable<ChartPath> Marks() => plot.Children.OfType<ChartPath>().Where(path => path.Data is GeometryGroup);
            await WaitForAsync(() => Marks().Any(path => path.Fill == gold));
            Assert(
                chart.Data is null
                && Marks().Any(path => path.Fill == teal && path.Data is GeometryGroup { Children.Count: 2 })
                && !ChartSelection.TrySelectPoint(chart, 0, 0)
                && ChartSelection.TrySelectPoint(chart, "requests", "retry")
                && ChartSelection.GetSelectedPoint(chart) is { Index: 3, Context.X: 2, Context.Value: 4 },
                "Inline scatter skips incomplete bindings, groups shared fills and keeps source indices for repeated X values");
            pending.Y = 10;
            retry.Y = 7;
            await WaitForAsync(() => ChartSelection.GetSelectedPoint(chart)?.Context.Value == 7);
            Assert(ChartSelection.TrySelectPoint(chart, 0, 0), "Completing the missing coordinate makes the point selectable");
            var notifications = 0;
            ChartSelection.GetModel(chart).SelectionChanged += (_, _) => notifications++;
            series.Stroke = gold;
            series.StrokeThickness = 2;
            series.FillMode = ChartFillMode.OutlineOnly;
            await WaitForAsync(() => Marks().Any(path => path.Stroke == gold && path.StrokeThickness == 2 && path.Fill is null));
            Assert(
                notifications == 0 && ChartSelection.GetSelectedPoint(chart)?.Index == 0,
                "A style-only refresh keeps unkeyed selection without raising SelectionChanged");
            series.FillMode = ChartFillMode.Filled;
            series.FillOpacity = 0.4;
            await WaitForAsync(() => Marks().Any(path => path.Fill == teal && Math.Abs(path.Opacity - 0.4) < 0.001));
            Assert(
                Marks().Any(path => path.Stroke == gold && path.Opacity == 1) && teal.Opacity == 1,
                "Faded scatter interiors keep their native brushes and a full strength stroke");
            pending.X = double.PositiveInfinity;
            await WaitForAsync(() => ChartSelection.GetSelectedPoint(chart) is null);
            Assert(
                !ChartSelection.TrySelectPoint(chart, 0, 0) && ChartSelection.TrySelectPoint(chart, "requests", "retry"),
                "Invalidating a coordinate drops just that point from selection");
            series.Points.Move(3, 0);
            await WaitForAsync(() => ChartSelection.GetSelectedPoint(chart)?.Index == 0);
            Assert(ChartSeriesVisibility.SetVisible(chart, 0, false) && !Marks().Any(), "The scatter legend can hide inline points");
            ChartSeriesVisibility.ShowAll(chart);
            source.Data = new ScatterChartData([new("External", [new(1, 2)])]);
            await WaitForAsync(() => chart.Data == source.Data);
            retry.Y = 12;
            Assert(!ChartSelection.TrySelectPoint(chart, "requests", "retry"), "Bound scatter data overrides inline points");
            source.Data = null;
            await WaitForAsync(() => chart.Data is null && ChartSelection.TrySelectPoint(chart, "requests", "retry"));
            Assert(ChartSelection.GetSelectedPoint(chart)?.Context.Value == 12, "Clearing Data restores the latest inline scatter points");
            chart.Series.Clear();
            await WaitForAsync(() => !Marks().Any());
        }
        finally
        {
            host.Children.Remove(chart);
        }
    }

    private static async Task VerifyInlineLinesAsync(Grid host)
    {
        var teal = new SolidColorBrush(Microsoft.UI.Colors.Teal);
        var start = new LinePoint { X = 0, Key = "start", Y = 6 };
        var middle = new LinePoint { X = 1, Key = "mid" };
        var end = new LinePoint { X = 2, Key = "end", Y = 18 };
        var trace = new LineSeries
        {
            Title = "Response",
            Key = "response",
            Stroke = teal,
            AreaFillMode = ChartAreaFillMode.Zero,
            Pen = new ChartPen { DashStyle = ChartDashStyle.Dotted, Thickness = 3 },
            Points = { start, middle, end },
        };
        var chart = new LineChart { Height = 220, Series = { trace } };
        var overview = new LineChartOverview { Height = 60, Target = chart };
        var source = new LineChart();
        chart.SetBinding(
            LineChart.DataProperty,
            new Binding { Source = source, Path = new PropertyPath(nameof(LineChart.Data)), Mode = BindingMode.OneWay, });
        host.Children.Add(chart);
        host.Children.Add(overview);
        try
        {
            await WaitForAsync(() => chart.IsLoaded && overview.IsLoaded && overview.ActualWidth > 0);
            var track = Descendants(overview).OfType<Canvas>().Single(canvas => canvas.Name == "PART_Track");
            var plot = GetLinePlot(chart);
            IEnumerable<ChartPath> Paths() => plot.Children.OfType<ChartPath>();
            await WaitForAsync(() => track.Children.OfType<ChartPath>().Any());
            Assert(
                chart.Data is null
                && ChartSelection.TrySelectPoint(chart, "response", "end")
                && !ChartSelection.TrySelectPoint(chart, "response", "mid")
                && !Paths().Any(path => path.Stroke == teal), "A missing Y breaks the inline line and cannot be selected");
            middle.Y = 10;
            end.Y = 25;
            trace.StrokeThickness = 4;
            await WaitForAsync(() => track.Children.OfType<ChartPath>().Any(path => path.StrokeThickness == 4));
            Assert(
                Paths().Any(path => path.Stroke == teal && path.StrokeDashCap == PenLineCap.Round)
                && Paths().Any(path => path.Fill == teal && Math.Abs(path.Opacity - 0.22) < 0.001)
                && teal.Opacity == 1
                && ChartSelection.GetSelectedPoint(chart) is { Index: 2, Context.Value: 25 },
                "Inline changes refresh the line, derived area, point selection and overview without modifying the source brush");
            trace.Points.Insert(0, new LinePoint { X = 1.5, Y = 9 });
            await WaitForAsync(() => ChartSelection.GetSelectedPoint(chart)?.Index == 3);
            Assert(
                ChartSelection.TrySelectPoint(chart, 0, 0)
                && ChartSelection.GetSelectedPoint(chart)?.Context.X == 1.5
                && trace.Points[0].X == 1.5
                && chart.ZoomBy(2, 0)
                && chart.VisibleViewport == new LineChartViewport(0, 1),
                "Numeric points are sorted for display, keep their declaration order and support zoom");
            host.Children.Remove(chart);
            await WaitForAsync(() => !chart.IsLoaded);
            host.Children.Add(chart);
            await WaitForAsync(() => chart.IsLoaded && chart.ActualWidth > 0);
            Assert(
                ChartSelection.GetSelectedPoint(chart) is { Index: 0, Context.X: 1.5 }
                && chart.VisibleViewport == new LineChartViewport(0, 1),
                "Reloading an unchanged line preserves unkeyed selection and zoom");
            trace.Fill = teal;
            trace.AreaFillMode = ChartAreaFillMode.None;
            trace.StrokeThickness = 5;
            await WaitForAsync(() => Paths().Any(path => path.Stroke == teal && path.StrokeThickness == 5));
            Assert(
                chart.VisibleViewport == new LineChartViewport(0, 1)
                && !Paths().Any(path => path.Fill == teal)
                && ChartSelection.GetSelectedPoint(chart) is { Index: 0, Context.X: 1.5 },
                "Restyling preserves zoom and source indices, and false overrides an explicit area brush");
            trace.ClearValue(LineSeries.AreaFillModeProperty);
            await WaitForAsync(() => Paths().Any(path => path.Fill == teal));
            trace.Points.RemoveAt(0);
            var time = new DateTimeOffset(2026, 1, 2, 9, 0, 0, TimeSpan.Zero);
            start.Timestamp = time;
            await WaitForAsync(() => !track.Children.OfType<ChartPath>().Any());
            middle.Timestamp = time.AddHours(1);
            end.Timestamp = time.AddHours(2);
            await WaitForAsync(() => track.Children.OfType<ChartPath>().Any());
            Assert(
                ChartSelection.TrySelectPoint(chart, "response", "end")
                && ChartSelection.GetSelectedPoint(chart)?.Context.Timestamp == end.Timestamp
                && chart.VisibleViewport is null, "The chart resumes on a time axis when all timestamp bindings arrive");
            source.Data = new LineChartData([new("External", [new(0, 3), new(1, 9)])]);
            await WaitForAsync(() => chart.Data == source.Data);
            end.Y = 48;
            Assert(!ChartSelection.TrySelectPoint(chart, "response", "end"), "Bound line data overrides inline points");
            source.Data = null;
            await WaitForAsync(() => chart.Data is null && ChartSelection.TrySelectPoint(chart, "response", "end"));
            Assert(ChartSelection.GetSelectedPoint(chart)?.Context.Value == 48, "Clearing Data restores the latest inline line");
            chart.Series.Clear();
            await WaitForAsync(() => !track.Children.OfType<ChartPath>().Any());
            Assert(!Paths().Any(), "Clearing the inline series clears both chart and overview");
        }
        finally
        {
            host.Children.Remove(overview);
            host.Children.Remove(chart);
        }
    }

    private static async Task VerifyInlineLineGalleryAsync(Control[] controls)
    {
        VerifyEmbeddedExample(controls, "Inline");
        var chart = controls.OfType<LineChart>().Single(view => view.Name == "VisitorsChart");
        var layer = GetMilestoneLayer(GetLinePlot(chart))!;
        var highContrast = new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast;
        Assert(
            chart.Milestones is null
            && chart.MilestoneItems is [{ Label: "First peak", Y: 47, Fill: SolidColorBrush accent }, { Label: "Latest", Y: 84 }]
            && layer.Children.OfType<Polygon>().Single() is { Fill: null } first
            && (highContrast || first.Stroke == accent)
            && layer.Children.OfType<ChartPath>().Single() is { } latest
            && (highContrast
                ? latest.Fill is null
                : latest.Fill is SolidColorBrush fill && fill.Color == Color.FromArgb(255, 41, 154, 179)),
            "The visitor sample keeps the first point hollow and fills the latest point with Marker.Fill outside high contrast");
        Assert(
            chart.XAxisDefinition?.References?.Lines is [{ Label: "Campaign launch" } launch]
            && launch.Timestamp == new DateTimeOffset(2026, 1, 12, 11, 30, 0, TimeSpan.Zero)
            && GetReferenceLines(GetLinePlot(chart)).Length == 1, "The visitor chart renders a time reference between hourly readings");
        var slider = controls.OfType<Slider>().Single(view => view.Name == "LatestCount");
        var toggle = controls.OfType<ToggleSwitch>().Single(view => view.Name == "FillVisitors");
        IEnumerable<ChartPath> Paths() => GetLinePlot(chart).Children.OfType<ChartPath>();
        Assert(
            chart.Data is null
            && chart.Series.Count == 2
            && Paths().Count(path => path.Data is EllipseGeometry) == 6
            && Paths().Any(path => path.Fill is LinearGradientBrush)
            && Paths().Any(path => path.StrokeDashArray?.SequenceEqual(new double[] { 3, 2 }) == true)
            && ChartSelection.TrySelectPoint(chart, "visitors", "latest")
            && ChartSelection.GetSelectedPoint(chart)?.Context.Value == 84,
            "The inline line sample plots a gradient, six markers, a dashed target and a bound final point");
        slider.Value = 42;
        toggle.IsOn = false;
        await WaitForAsync(() => ChartSelection.GetSelectedPoint(chart)?.Context.Value == 42
                                 && chart.MilestoneItems[1].Y == 42
                                 && !Paths().Any(path => path.Fill is LinearGradientBrush));
        Assert(
            chart.Series[0].Points[^1].Y == 42 && chart.Series[0].AreaFillMode == ChartAreaFillMode.None,
            "Compiled bindings change the last point and the area without replacing the trace");
        ChartSelection.Clear(chart);
        slider.Value = 84;
        toggle.IsOn = true;
        await WaitForAsync(() => Paths().Any(path => path.Fill is LinearGradientBrush));
    }

    private static async Task VerifyInlineBarsAsync(Grid host)
    {
        var teal = new SolidColorBrush(Microsoft.UI.Colors.Teal);
        var gold = new SolidColorBrush(Microsoft.UI.Colors.Gold);
        var monday = new BarItem { Key = "mon", Label = "Monday", Value = 12 };
        var tuesday = new BarItem { Key = "tue", Label = "Tuesday", Fill = gold };
        var sales = new BarSeries { Key = "sales", Title = "Sales", Fill = teal, Items = { monday, tuesday } };
        var chart = new BarChart { Height = 240, Series = { sales } };
        var source = new BarChart();
        chart.SetBinding(
            BarChart.DataProperty,
            new Binding { Source = source, Path = new PropertyPath(nameof(BarChart.Data)), Mode = BindingMode.OneWay, });
        host.Children.Add(chart);
        try
        {
            await WaitForAsync(() => chart.IsLoaded && GetChartBars(chart).Length == 1);
            Assert(
                chart.Data is null
                && GetChartBars(chart)[0].Background == teal
                && ChartSelection.TrySelectPoint(chart, "sales", "mon")
                && !ChartSelection.TrySelectPoint(chart, "sales", "tue"),
                "Inline series use the palette or explicit brush and skip an omitted measurement");
            tuesday.Value = 7;
            monday.Value = 18;
            sales.Items.Move(1, 0);
            await WaitForAsync(() => GetChartBars(chart).Length == 2);
            Assert(
                GetChartBars(chart)[0].Background == gold
                && ChartSelection.GetSelectedPoint(chart) is { Index: 1, Key: "mon", Context.Value: 18 },
                "Item fills override the series and keyed selection follows batched changes");
            var second = new BarSeries { Title = "Returns", Key = "returns", Items = { new BarItem { Value = 3 } } };
            chart.Series.Insert(0, second);
            await WaitForAsync(() => GetChartBars(chart).Length == 3);
            Assert(
                ChartSelection.GetSelectedPoint(chart) is { SeriesIndex: 1, Context.Category: "Monday" }
                && ChartSeriesVisibility.SetVisible(chart, 0, false)
                && GetChartBars(chart).Length == 2, "Shorter series leave gaps and participate in visibility and selection");
            ChartSeriesVisibility.ShowAll(chart);
            chart.Series.Remove(second);
            sales.Title = "Orders";
            sales.Stroke = gold;
            sales.StrokeThickness = 3;
            sales.FillOpacity = 0.5;
            await WaitForAsync(() => GetChartBars(chart).Any(bar => bar.BorderThickness.Left == 3));
            Assert(
                GetChartBars(chart).All(bar =>
                    bar.BorderBrush == gold
                    && bar.Child is Grid { Opacity: 0.5 }
                    && AutomationProperties.GetName(bar).Contains("Orders", StringComparison.Ordinal))
                && teal.Opacity == 1, "Bound series styling updates the rendered bars and leaves caller brushes intact");
            var radial = new RadialGradientBrush();
            sales.Fill = radial;
            await WaitForAsync(() =>
                GetChartBars(chart).Any(bar => bar.Child is Grid { Opacity: 0.5 } layer && layer.Background == radial));
            Assert(
                radial.Opacity == 1 && GetChartBars(chart).All(bar => bar.BorderBrush == gold),
                "A native radial brush remains live and the opacity multiplier leaves the stroke intact");
            sales.Fill = teal;
            sales.FillMode = ChartFillMode.OutlineOnly;
            await WaitForAsync(() =>
                GetChartBars(chart).All(bar => bar.Background is null && bar.Child is null && bar.BorderBrush == gold));
            sales.FillMode = ChartFillMode.Filled;
            sales.FillOpacity = 1;
            tuesday.Appearance = new ChartAppearance { OutlinePen = new ChartPen { Thickness = 1, DashStyle = ChartDashStyle.Dashed } };
            await WaitForAsync(() => GetChartBars(chart)[0].Child is ChartPath { StrokeThickness: 1 });
            source.Data = new BarChartData(["Override"], [new("External", [42])]);
            await WaitForAsync(() => chart.Data == source.Data && GetChartBars(chart).Length == 1);
            sales.Items.Clear();
            sales.Items.Add(new BarItem { Label = "Friday", Value = 33 });
            Assert(
                AutomationProperties.GetName(GetChartBars(chart).Single()).Contains("Override", StringComparison.Ordinal),
                "A bound data snapshot takes precedence while inline items change");
            source.Data = null;
            await WaitForAsync(() =>
                chart.Data is null
                && AutomationProperties.GetName(GetChartBars(chart).Single()).Contains("Friday", StringComparison.Ordinal));
            source.Data = new BarChartData(["Again"], [new("External", [11])]);
            await WaitForAsync(() => chart.Data == source.Data);
            Assert(GetChartBars(chart).Single().BorderBrush != gold, "Restoring inline bars leaves the Data binding connected");
            source.Data = null;
            await WaitForAsync(() => chart.Data is null);
            var unloaded = false;
            chart.Unloaded += (_, _) => unloaded = true;
            host.Children.Remove(chart);
            await WaitForAsync(() => !chart.IsLoaded);
            sales.Items[0].Label = "Saturday";
            host.Children.Add(chart);
            await WaitForAsync(() =>
                unloaded
                && chart.IsLoaded
                && GetChartBars(chart).Any(bar => AutomationProperties.GetName(bar).Contains("Saturday", StringComparison.Ordinal)));
            chart.Series.Clear();
            await WaitForAsync(() => GetChartBars(chart).Length == 0);
            Assert(chart.Data is null, "Reload picks up offline edits and clearing inline series empties the plot");
        }
        finally
        {
            host.Children.Remove(chart);
        }
    }

    private static async Task VerifyInlineGalleryAsync(Control[] controls)
    {
        var chart = controls.OfType<BarChart>().Single(view => view.Name == "OrdersChart");
        var slider = controls.OfType<Slider>().Single(view => view.Name == "FridayOrders");
        var outline = controls.OfType<ToggleSwitch>().Single(view => view.Name == "OutlineStore");
        VerifyEmbeddedExample(controls, "Inline");
        await WaitForAsync(() => chart.IsLoaded && GetChartBars(chart).Length == 10);
        Assert(
            chart.Data is null
            && chart.Series.Count == 2
            && chart.Series[0].Items.Count == 5
            && GetChartBars(chart).Count(bar => bar.Background is LinearGradientBrush) == 5
            && GetChartBars(chart).Count(bar => bar.Background is null && bar.BorderThickness.Left == 2) == 5,
            "The embedded XAML declares both series, the gradient, the outline and the slider binding");
        Assert(
            ChartSelection.TrySelectPoint(chart, "online", "fri") && ChartSelection.GetSelectedPoint(chart)?.Context.Value == 84,
            "The last online bar takes its initial value from the slider");
        slider.Value = 48;
        outline.IsOn = false;
        await WaitForAsync(() => ChartSelection.GetSelectedPoint(chart)?.Context.Value == 48
                                 && GetChartBars(chart).All(bar => bar.Background is not null));
        Assert(
            chart.Series[0].Items[4].Value == 48 && chart.Series[1].FillMode == ChartFillMode.Filled,
            "Compiled bindings update inline values and series styling in place");
        ChartSelection.Clear(chart);
        slider.Value = 84;
        outline.IsOn = true;
        await WaitForAsync(() => GetChartBars(chart).Count(bar => bar.Background is null) == 5);
    }

    private static async Task VerifyInteractiveRefreshAsync(Grid host)
    {
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
        static object Field(object owner, string name) => owner.GetType().GetField(name, fields)!.GetValue(owner)!;
        var source = new BarChart
        {
            Data = new BarChartData(
                ["Mon", "Tue"], [
                    new("Desktop", [1, 2]) { Key = "desktop" }, new("Mobile", [3, 4]) { Key = "mobile" }
                ], ["mon", "tue"])
        };
        var bars = new BarChart { Data = source.Data, Height = 240 };
        var legend = new ChartLegendView { Chart = bars };
        var group = new ChartInteractionGroup { Links = ChartInteractionLinks.All };
        ChartSelection.TrySelectPoint(source, 1, 1);
        ChartInteractionGroup.SetGroup(source, group);
        ChartInteractionGroup.SetGroup(bars, group);
        ChartSeriesVisibility.SetLegendTapAction(bars, ChartLegendTapAction.ToggleVisibility);
        var line = new LineChart
        {
            Height = 320,
            Width = 480,
            ShowLegend = false,
            Interpolation = LineChartInterpolation.Monotone,
            Data = new LineChartData([new("Curve", [new(0, 0), new(1, 10), new(2, 0)])]),
            XAxis = new ChartAxisOptions(0, 2),
            YAxis = new ChartAxisOptions(0, 10),
        };
        var cell = new HeatmapChartCell(4) { Appearance = new() { PaletteIndex = 2 } };
        var heat = new HeatmapChart { Data = new HeatmapChartData(new HeatmapChartCell?[,] { { cell, new(5) } }) };
        ChartPalette.SetColors(heat, ChartPalette.Sunset);
        source.Height = 240;
        var views = new Grid
        {
            IsHitTestVisible = false,
            Children =
            {
                source,
                bars,
                line,
                legend,
                heat
            }
        };
        host.Children.Add(views);
        try
        {
            await WaitForAsync(() =>
                bars.IsLoaded
                && line.IsLoaded
                && source.IsLoaded
                && GetChartBars(source).Length == 4
                && GetChartBars(bars).Length == 4
                && Descendants(legend).OfType<ToggleButton>().Count() == 2
                && ((Rect)Field(Field(line, "_presenter"), "_plotBounds")).Width > 100);
            var inspector = Field(Field(bars, "_presenter"), "_inspector");
            var series = Field(inspector, "_series");
            ChartSelection.TrySelectSeriesByKey(bars, "mobile");
            ChartSelection.TrySelectPoint(source, 1, 1);
            var preview = typeof(ChartInteractionGroup).GetMethod("PublishPreview", BindingFlags.NonPublic | BindingFlags.Static)!;
            preview.Invoke(null, [source, ChartSelection.GetSelectedPoint(source), 1]);
            Assert((int)Field(inspector, "_selected") >= 0 && (int)Field(series, "_linked") == 1, "The linked bar preview is active");
            group.Links &= ~ChartInteractionLinks.Inspection;
            Assert(
                (int)Field(inspector, "_selected") == -1 && (int)Field(series, "_linked") == 1,
                "Disabling inspection preserves the active series highlight");
            group.Links = ChartInteractionLinks.All;
            group.Links &= ~ChartInteractionLinks.Highlight;
            Assert(
                (int)Field(inspector, "_selected") >= 0 && (int)Field(series, "_linked") == -1,
                "Disabling highlight preserves linked inspection");
            group.Links = ChartInteractionLinks.All;
            Assert(
                (int)inspector.GetType().GetProperty("FocusedIndex")!.GetValue(inspector)! == -1,
                "A linked preview is not a local keyboard target");
            inspector.GetType().GetMethod("TrySelectFromKeyboard", fields)!.Invoke(inspector, [0]);
            preview.Invoke(null, [source, ChartSelection.GetSelectedPoint(source), 1]);
            preview.Invoke(null, [source, null, -1]);
            Assert((int)Field(inspector, "_selected") == 0, "A linked hover cannot replace or clear local keyboard inspection");
            inspector.GetType().GetMethod("Hide", fields)!.Invoke(inspector, null);
            var sourceInspector = Field(Field(source, "_presenter"), "_inspector");
            var mark = GetChartBars(source).MaxBy(bar => Canvas.GetLeft(bar))!;
            var position = new Point(Canvas.GetLeft(mark) + mark.Width / 2, Canvas.GetTop(mark) + mark.Height / 2);
            sourceInspector.GetType().GetMethod("InspectPointer", fields)!.Invoke(sourceInspector, [position, false]);
            bars.Data = new BarChartData(["Tue", "Mon"], [new("Mobile", [4, 3]) { Key = "mobile" }], ["tue", "mon"]);
            Assert(
                (int)Field(inspector, "_selected") == 0
                && (int)Field(series, "_linked") == 0
                && Field(inspector, "_linked") is ChartDataPoint { SeriesIndex: 0, Index: 0, Key: "tue" }
                && ChartSelection.GetSelectedPoint(bars) is { SeriesIndex: 0, Index: 0, Key: "tue" },
                "A reordered receiver remaps both linked previews and the committed measurement by key");
            bars.Data = bars.Data.WithValue(0, 0, 42);
            Assert(
                Field(inspector, "_linked") is ChartDataPoint { Context.Value: 42 }
                && ((ContentControl)Field(inspector, "_card")).Content is string readout
                && readout.Contains("42"), "A stationary linked readout refreshes its value even when its mark index stays the same");
            source.Data = bars.Data;
            Assert(
                Field(inspector, "_linked") is ChartDataPoint { Key: "tue" } && (int)Field(series, "_linked") == 0,
                "A reordered source retains its original keyed preview until the pointer moves");
            ChartSeriesVisibility.SetVisible(source, 0, false);
            Assert(
                (int)Field(inspector, "_selected") == -1
                && (int)Field(series, "_linked") == -1
                && ChartSelection.GetSelectedPoint(bars)?.Key == "tue",
                "Hiding the source clears the linked preview independently of committed selection");
            ChartSeriesVisibility.ShowAll(source);
            bars.Data = bars.Data.WithValue(0, 0, 43);
            Assert((int)Field(inspector, "_selected") == -1, "A later snapshot cannot revive a cleared preview");
            var pair = new BarChartData(
                ["Mon"], [
                    new("Desktop", [1]) { Key = "desktop" }, new("Mobile", [2]) { Key = "mobile" }
                ]);
            group.Links &= ~ChartInteractionLinks.Inspection;
            ChartSelection.TrySelectPoint(source, 0, 0);
            preview.Invoke(null, [source, ChartSelection.GetSelectedPoint(source), 0]);
            source.Data = new BarChartData(["Mon"], [new("Mobile", [3]) { Key = "mobile" }], ["mon"]);
            Assert(
                (int)Field(series, "_linked") == 0 && (int)Field(inspector, "_selected") == -1,
                "Losing one category leaves the keyed series highlighted with linked inspection off");
            preview.Invoke(null, [source, null, -1]);
            source.Data = pair;
            ChartSelection.SetUnit(source, ChartSelectionUnit.Series);
            ChartSelection.SetHoverEffect(source, ChartHighlightEffect.DimOthers);
            ChartInspection.SetHoverDelay(source, TimeSpan.Zero);
            ChartSelection.TrySelectSeriesByKey(source, "mobile");
            mark = GetChartBars(source).MinBy(bar => Canvas.GetLeft(bar))!;
            position = new Point(Canvas.GetLeft(mark) + mark.Width / 2, Canvas.GetTop(mark) + mark.Height / 2);
            sourceInspector.GetType().GetMethod("InspectPointer", fields)!.Invoke(sourceInspector, [position, false]);
            var popup = (Popup)Field(sourceInspector, "_popup");
            Assert(popup.IsOpen, "The original source bar opens its readout before reordering");
            source.Data = new BarChartData(["Mon"], [pair.Series[1], pair.Series[0]]);
            Assert(
                (int)Field(Field(sourceInspector, "_series"), "_hovered") == 1 && (int)Field(series, "_linked") == -1,
                "A keyed series hover survives reordering without category keys or linked inspection");
            Assert(!popup.IsOpen, "A different series under the pointer does not get the highlighted series' readout");
            source.Data = pair;
            Assert(
                popup.IsOpen
                && ((ContentControl)Field(sourceInspector, "_card")).Content is string restored
                && restored.Contains("Desktop"), "The source readout returns when the highlighted series moves back under the pointer");
            Assert(ChartSelection.GetSelectedIndex(source) == 1, "The selected series starts beyond the next snapshot's bounds");
            source.Data = new BarChartData(["Mon"], [pair.Series[1]]);
            Assert(
                ChartSelection.GetSelectedIndex(source) == 0
                && ChartSelection.GetSelectedIndex(bars) == 0
                && (int)Field(series, "_linked") == -1,
                "Dropping the hovered series preserves a different committed series before clearing the preview");
            source.InspectionMode = BarChartInspectionMode.Category;
            ChartSelection.SetUnit(source, ChartSelectionUnit.DataPoint);
            source.Data = pair;
            sourceInspector.GetType().GetMethod("InspectPointer", fields)!.Invoke(sourceInspector, [position, false]);
            Assert(popup.IsOpen, "Point selection opens an individual bar readout even in category inspection mode");
            source.Data = new BarChartData(["Mon"], [pair.Series[1], pair.Series[0]]);
            Assert(
                !popup.IsOpen && (int)Field(series, "_linked") == -1, "A point readout in category mode cannot switch series on reorder");
            source.InspectionMode = BarChartInspectionMode.Bar;
            ChartSelection.SetUnit(source, ChartSelectionUnit.Series);
            group.Links |= ChartInteractionLinks.Inspection;
            source.Data = bars.Data;
            ChartSelection.TrySelectPoint(bars, 0, 0);
            preview.Invoke(null, [source, ChartSelection.GetSelectedPoint(source), 0]);
            var original = bars.Template;
            bars.Template = (ControlTemplate)Microsoft.UI.Xaml.Markup.XamlReader.Load(
                """<ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="Control"><Grid /></ControlTemplate>""");
            bars.ApplyTemplate();
            await WaitForAsync(() => !Descendants(legend).OfType<ToggleButton>().Any());
            bars.Template = original;
            bars.ApplyTemplate();
            await WaitForAsync(() => Descendants(legend).OfType<ToggleButton>().Count() == 1 && GetChartBars(bars).Length == 2);
            Assert(
                ChartSelection.GetSelectedPoint(bars)?.Key == "tue",
                "Restoring the plot repopulates a detached legend and keeps selection");
            inspector = Field(Field(bars, "_presenter"), "_inspector");
            Assert(Field(inspector, "_linked") is ChartDataPoint { Key: "tue" }, "A rebuilt plot recovers the current peer preview");
            ChartInteractionGroup.SetGroup(source, null);
            bars.Data = bars.Data.WithValue(0, 0, 44);
            Assert((int)Field(inspector, "_selected") == -1, "A detached source cannot revive a preview during refresh");

            var presenter = Field(line, "_presenter");
            var bounds = (Rect)Field(presenter, "_plotBounds");
            var hit = presenter.GetType().GetMethod("SeriesAt", fields)!;

            int SeriesAt(double x, double y) => (int)hit.Invoke(
                presenter, [new Point(bounds.Left + x * bounds.Width, bounds.Top + y * bounds.Height)])!;

            Assert(
                SeriesAt(0.25, 0.375) == 0 && SeriesAt(0.25, 0.5) == -1,
                "A monotone trace accepts hits on the cubic and rejects its straight chord");
            ChartPalette.SetColors(line, ChartPalette.Sunset);
            line.Data = new LineChartData(
            [
                new("Vertical", [new(1, 2), new(1, 8)]),
                new("Crossing", [new(0, 5) { Appearance = new() { PaletteIndex = 2 } }, new(2, 5)])
            ]);
            Assert(SeriesAt(0.5 + 6 / bounds.Width, 0.5) == 1, "An exact hit beats a nearby repeated-X segment");
            var highContrast = new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast;
            Assert(
                Descendants(line).OfType<ChartPath>().Any(mark =>
                    highContrast
                        ? mark.Fill is SolidColorBrush
                        : mark.Fill is LinearGradientBrush gradient
                          && gradient.GradientStops.Any(stop => stop.Color == ChartPalette.Sunset.GetColor(2, line.ActualTheme))),
                "A marker palette index uses the chart palette");
            var areaBrush = new SolidColorBrush(Microsoft.UI.Colors.Teal);
            line.Data = new LineChartData(
            [
                new("Edge", [new(0, 5), new(2, 5)])
                {
                    Marker = new ChartMarker { Shape = ChartMarkerShape.Square, Size = 40 },
                    AreaFillMode = ChartAreaFillMode.Zero,
                    FillBrush = areaBrush,
                }
            ]);
            Assert(
                SeriesAt(-12 / bounds.Width, 0.5 - 12 / bounds.Height) == 0 && SeriesAt(0.5, 0.8) == 0,
                "Visible marker corners at explicit axis bounds and filled interiors accept input");
            areaBrush.Opacity = 0;
            Assert(highContrast || SeriesAt(0.5, 0.8) == -1, "A live brush becoming transparent releases its area hits");
            var renderer = Field(heat, "_presenter");
            Assert(
                renderer.GetType().GetMethod("GetCellColor", fields)!.Invoke(
                        renderer, [heat.Data, cell, null, Microsoft.UI.Colors.Black, Microsoft.UI.Colors.White, 0, 0, null, null]) is Color
                    color
                && color == (highContrast ? Microsoft.UI.Colors.Black : ChartPalette.Sunset.GetColor(2, heat.ActualTheme)),
                "A cell palette index overrides the heat ramp except in high contrast");
            ChartInteractionGroup.SetGroup(heat, group);
            heat.Data = new HeatmapChartData(new HeatmapChartCell?[,] { { new(7) { Key = "tue" }, null } });
            preview.Invoke(null, [bars, ChartSelection.GetSelectedPoint(bars), 0]);
            var heatInspector = Field(renderer, "_inspector");
            Assert((int)Field(heatInspector, "_selected") == 0, "A keyed bar links to a cell");
            heat.Data = new HeatmapChartData(new HeatmapChartCell?[,] { { null, null }, { null, new(8) { Key = "tue" } } });
            Assert(
                (int)Field(heatInspector, "_selected") == 3 && Field(heatInspector, "_linked") is ChartDataPoint { Context.Value: 8 },
                "A linked cell follows its global key across rows and columns");
            var heatTemplate = heat.Template;
            heat.Template = (ControlTemplate)Microsoft.UI.Xaml.Markup.XamlReader.Load(
                """<ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="Control"><Grid /></ControlTemplate>""");
            heat.ApplyTemplate();
            await WaitForAsync(() => !Descendants(heat).OfType<Canvas>().Any(plot => plot.Name == "PART_Plot"));
            Assert(
                Field(group, "_previewSource") is WeakReference<Control> active && active.TryGetTarget(out var sender) && sender == bars,
                "Detaching a receiving plot preserves the active source");
            heat.Template = heatTemplate;
            heat.ApplyTemplate();
            await WaitForAsync(() =>
            {
                if (Field(heat, "_presenter") is not { } current || current == renderer)
                {
                    return false;
                }

                var layout = Field(current, "_layout");
                return ((Canvas)Field(current, "_plot")).IsLoaded && (bool)layout.GetType().GetProperty("IsValid")!.GetValue(layout)!;
            });
            renderer = Field(heat, "_presenter");
            heatInspector = Field(renderer, "_inspector");
            await WaitForAsync(() => heat.IsLoaded && !(bool)Field(heatInspector, "_refreshLinked"));
            Assert(
                (int)Field(heatInspector, "_selected") == 3 && Field(heatInspector, "_linked") is ChartDataPoint { Key: "tue" },
                "A new heatmap plot restores the linked cell once the plot and owner have loaded");
            group.Links &= ~ChartInteractionLinks.Inspection;
            heat.Data = heat.Data.WithCell(1, 1, new(9) { Key = "tue" });
            Assert((int)Field(heatInspector, "_selected") == -1, "Disabling inspection prevents linked snapshot replay");
            line.Data = new LineChartData([new("A", [new(0, 2), new(1, 4)]), new("B", [new(0, 6), new(1, 8)])]);
            ChartSelection.SetMode(line, ListViewSelectionMode.Single);
            ChartSelection.SetUnit(line, ChartSelectionUnit.DataPoint);
            var focus = Field(presenter, "_inspector");
            focus.GetType().GetMethod("TrySelectFromKeyboard", fields)!.Invoke(focus, [1]);
            ChartSeriesVisibility.SetVisible(line, 0, false);
            var interaction = Field(focus, "_series");
            interaction.GetType().GetMethod("TogglePoint")!.Invoke(interaction, [Field(focus, "_selected"), null]);
            Assert(
                ChartSelection.GetSelectedPoint(line) is { SeriesIndex: 1, Index: 0 },
                "Keyboard inspection keeps the same source point when earlier series disappear");
            ChartSeriesVisibility.SetVisible(line, 1, false);
            Assert((int)Field(focus, "_selected") == -1, "Removing the focused sample clears inspection");
            ChartSeriesVisibility.ShowAll(line);
            line.XAxis = null;
            var start = new DateTimeOffset(2026, 5, 1, 10, 0, 0, TimeSpan.Zero);
            line.Data = new LineChartData(
            [
                new("Today", [new(start, 1), new(start.AddHours(1), 2)]),
                new("Later", [new(start.AddDays(10), 3), new(start.AddDays(11), 4)])
            ]);
            ChartSeriesVisibility.SetVisible(line, 1, false);
            Assert(
                GetLinePlot(line).Children.OfType<TextBlock>().Any(label => label.Text == start.ToString("HH:mm")),
                "A hidden date range does not force date labels on the visible UTC hour");
        }
        finally
        {
            host.Children.Remove(views);
        }
    }

    private static async Task VerifySourceHoverRefreshAsync(Grid host)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        static object Field(object owner, string name) => owner.GetType().GetField(name, flags)!.GetValue(owner)!;

        static void Hover(object inspector, Point point) =>
            inspector.GetType().GetMethod("InspectPointer", flags)!.Invoke(inspector, [point, false]);

        static bool Shows(object inspector, string value) =>
            ((Popup)Field(inspector, "_popup")).IsOpen
            && ((ContentControl)Field(inspector, "_card")).Content is string text
            && text.Contains(value, StringComparison.Ordinal);

        var slices = new DoughnutGraphSeries[]
        {
            new("Web", Microsoft.UI.Colors.Orange) { Key = "web" }, new("App", Microsoft.UI.Colors.Pink) { Key = "app" },
        };
        var ring = new DoughnutGraph
        {
            Width = 260,
            Height = 260,
            RingThickness = 30,
            TransitionDuration = TimeSpan.Zero,
            Data = new DoughnutGraphData(slices, [51, 49]),
        };
        var bars = new BarChart
        {
            Width = 420,
            Height = 240,
            Maximum = 100,
            ShowLegend = false,
            Data = new BarChartData(["Mon"], [new("Web", [48]) { Key = "web" }]),
        };
        var group = new ChartInteractionGroup();
        ChartInteractionGroup.SetGroup(ring, group);
        ChartInteractionGroup.SetGroup(bars, group);
        ChartInspection.SetHoverDelay(ring, TimeSpan.Zero);
        ChartInspection.SetHoverDelay(bars, TimeSpan.Zero);
        ChartSelection.SetHoverEffect(ring, ChartHighlightEffect.DimOthers);
        var views = new Grid { IsHitTestVisible = false, Children = { ring, bars } };
        host.Children.Add(views);
        try
        {
            await WaitForAsync(() =>
                ring.IsLoaded
                && bars.IsLoaded
                && GetChartBars(bars).Length == 1
                && Descendants(ring).OfType<CanvasControl>().Any(canvas => canvas.ActualWidth > 0));
            var canvas = Descendants(ring).OfType<CanvasControl>().Single();
            await WaitForDrawAsync(canvas);
            var ringInspector = Field(ring, "_inspector");
            var barInspector = Field(Field(bars, "_presenter"), "_inspector");
            var radius = (Math.Min(canvas.ActualWidth, canvas.ActualHeight) - ring.RingThickness) / 2 - 2;
            Hover(ringInspector, new Point(canvas.ActualWidth / 2 + radius, canvas.ActualHeight / 2));
            Assert(
                Shows(ringInspector, "51") && (int)Field(Field(barInspector, "_series"), "_linked") == 0,
                "A keyed doughnut shows its local value and highlights its peer");
            ChartSelection.TrySelectSeriesByKey(ring, "web");
            await WaitForDrawAsync(canvas);
            Assert(
                Shows(ringInspector, "51") && ChartSelection.GetSelectedIndex(ring) == 0,
                "A selection redraw keeps the hovered slice readout open");
            ring.Data = new DoughnutGraphData(slices, [67, 33]);
            await WaitForDrawAsync(canvas);
            Assert(
                Shows(ringInspector, "67") && (int)Field(Field(barInspector, "_series"), "_linked") == 0,
                "A stationary doughnut hover refreshes the local value without losing its linked highlight");
            ringInspector.GetType().GetMethod("Clear")!.Invoke(ringInspector, null);

            var mark = GetChartBars(bars).Single();
            var position = new Point(Canvas.GetLeft(mark) + mark.Width / 2, Canvas.GetTop(mark) + mark.Height / 2);
            Hover(barInspector, position);
            bars.Data = bars.Data.WithValue(0, 0, 73);
            Assert(
                Shows(barInspector, "73") && (int)Field(Field(ringInspector, "_series"), "_linked") == 0,
                "A source bar with no category key refreshes its tooltip and keeps the linked series");
            bars.Data = bars.Data.WithValue(0, 0, 5);
            Assert(!((Popup)Field(barInspector, "_popup")).IsOpen, "A shorter bar stops showing a tooltip outside the mark");
            bars.Data = bars.Data.WithValue(0, 0, 64);
            Assert(Shows(barInspector, "64"), "The bar readout returns when the mark reaches the stationary pointer again");

            bars.Data = new BarChartData(["Mon"], [new("Web", [48])]);
            Hover(barInspector, position);
            bars.Data = bars.Data.WithValue(0, 0, 85);
            Assert(
                Shows(barInspector, "85") && (int)Field(Field(ringInspector, "_series"), "_linked") == -1,
                "An unkeyed source keeps local inspection across data replacement without inventing a linked match");
            bars.Data = new BarChartData(["Mon"], [new("App", [93]) { Key = "app" }]);
            Assert(
                Shows(barInspector, "93") && (int)Field(Field(ringInspector, "_series"), "_linked") == -1,
                "Adding keys during a local refresh does not publish a new linked highlight");
            Hover(barInspector, position);
            Assert((int)Field(Field(ringInspector, "_series"), "_linked") == 1, "The next pointer event publishes the new series key");
        }
        finally
        {
            host.Children.Remove(views);
        }
    }

    private static async Task VerifyChartLifetimeAsync(Grid host)
    {
        var source = new LineChart
        {
            Data = new LineChartData(
            [
                new("A", [new(1, 4) { Key = "first" }, new(2, 6) { Key = "last" }]) { Key = "a" },
                new("B", [new(1, 3) { Key = "first" }, new(2, 7) { Key = "last" }]) { Key = "b" },
            ]),
        };
        var group = new ChartInteractionGroup { Links = ChartInteractionLinks.Selection | ChartInteractionLinks.Inspection };
        ChartSelection.TrySelectPoint(source, 1, 1);
        ChartInteractionGroup.SetGroup(source, group);
        var references = AddViews(host, source, group);
        await WaitForAsync(() => HasColumns(host));
        CheckAndRemove(host, source);
        for (var attempt = 0; attempt < 8 && references.Any(reference => reference.IsAlive); attempt++)
        {
            await Task.Delay(100);
            GC.Collect();
            await Task.Run(GC.WaitForPendingFinalizers);
            GC.Collect();
        }

        Assert(
            references.All(reference => !reference.IsAlive),
            "Removing a subtree releases chart timers, legend and overview while the linked source stays alive");
        GC.KeepAlive(source);

        static bool HasColumns(Grid host)
        {
            if (host.Children[^1] is not Grid { IsLoaded: true } views
                || views.Children[0] is not LineChart { IsLoaded: true, ActualWidth: > 0 } line)
            {
                return false;
            }

            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var presenter = typeof(LineChart).GetField("_presenter", flags)!.GetValue(line);
            return presenter?.GetType().GetField("_columns", flags)!.GetValue(presenter) is List<int> { Count: 2 };
        }

        static WeakReference[] AddViews(Grid host, LineChart source, ChartInteractionGroup group)
        {
            var line = new LineChart { Height = 240, Data = source.Data };
            ChartInteractionGroup.SetGroup(line, group);
            var views = new Grid
            {
                IsHitTestVisible = false,
                Children = { line, new BarChart(), new ChartLegendView { Chart = source }, new LineChartOverview { Target = source } },
            };
            host.Children.Add(views);
            return views.Children.Select(child => new WeakReference(child)).ToArray();
        }

        static void CheckAndRemove(Grid host, LineChart source)
        {
            var views = (Grid)host.Children[^1];
            var line = (LineChart)views.Children[0];
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var presenter = typeof(LineChart).GetField("_presenter", flags)!.GetValue(line)!;
            var inspector = presenter.GetType().GetField("_inspector", flags)!.GetValue(presenter)!;
            var selected = inspector.GetType().GetField("_selected", flags)!;
            var preview = typeof(ChartInteractionGroup).GetMethod("PublishPreview", BindingFlags.NonPublic | BindingFlags.Static)!;
            preview.Invoke(null, [source, ChartSelection.GetSelectedPoint(source), 1]);
            Assert((int)selected.GetValue(inspector)! == 1, "A linked measurement resolves to its shared X column");
            ChartSelection.SetUnit(line, ChartSelectionUnit.DataPoint);
            Assert((int)selected.GetValue(inspector)! == 3, "Regrouping keeps the inspected source point at equal X");
            line.Data = new LineChartData(
            [
                new("B", [new(1, 23) { Key = "last" }, new(2, 5) { Key = "first" }]) { Key = "b" },
                new("A", [new(1, 12) { Key = "last" }, new(2, 6) { Key = "first" }]) { Key = "a" }
            ]);
            Assert((int)selected.GetValue(inspector)! == 0, "A linked line readout follows its series and sample at repeated X");
            line.Data = new LineChartData(
            [
                new("B", [new(1, null) { Key = "last" }, new(2, 5) { Key = "first" }]) { Key = "b" },
                new("A", [new(1, 12) { Key = "last" }, new(2, 6) { Key = "first" }]) { Key = "a" }
            ]);
            Assert((int)selected.GetValue(inspector)! == -1, "A line gap cannot transfer a linked preview to another series");
            preview.Invoke(null, [source, null, -1]);
            var heat = new HeatmapChart { Data = new HeatmapChartData(new HeatmapChartCell?[,] { { new(1) { Key = "last" } } }), };
            ChartSelection.TrySelectPoint(heat, 0, 0);
            ChartInteractionGroup.SetGroup(heat, ChartInteractionGroup.GetGroup(source));
            preview.Invoke(null, [heat, ChartSelection.GetSelectedPoint(heat), -1]);
            Assert((int)selected.GetValue(inspector)! >= 0, "A global cell key resolves to the unique non-gap point");
            line.Data = source.Data;
            Assert((int)selected.GetValue(inspector)! == -1, "An ambiguous cell key loses the readout after a snapshot change");
            preview.Invoke(null, [heat, null, -1]);
            host.Children.Remove(views);
        }
    }

    private static void VerifyIndexedSelections()
    {
        var points = Enumerable.Range(0, 64).Select(i => new ScatterChartPoint(i, i) { Key = $"p{i}" }).ToArray();
        var scatter = new ScatterChart { Data = new ScatterChartData([new("A", points) { Key = "a" }]) };
        ChartSelection.SetMode(scatter, ListViewSelectionMode.Multiple);
        ChartSelection.TrySelectPointsByIndex(scatter, [(0, 4), (0, 61)]);
        scatter.Data = new ScatterChartData([new("A", points.Reverse().ToArray()) { Key = "a" }]);
        Assert(
            ChartSelection.GetSelectedItems(scatter) is [{ Point.Index: 59 }, { Point.Index: 2 }],
            "A reversed snapshot resolves every selected key to the new source index");

        var heat = new HeatmapChart
        {
            Data = new HeatmapChartData(new HeatmapChartCell?[,] { { new(4) { Key = "p4" }, new(5) { Key = "p5" } } }),
        };
        var trace = points.Select(p => new LineChartPoint(p.X, p.Y) { Key = p.Key }).ToArray();
        var line = new LineChart
        {
            Data = new LineChartData(
            [
                new("First", trace), new(
                    "Second", [
                        new LineChartPoint(1, 4) { Key = "p4" }, new LineChartPoint(2, null) { Key = "p5" }
                    ])
            ]),
        };
        var group = new ChartInteractionGroup();
        ChartInteractionGroup.SetGroup(line, group);
        ChartInteractionGroup.SetGroup(heat, group);
        ChartSelection.TrySelectPoint(heat, 0, 1);
        Assert(ChartSelection.GetSelectedPoint(line) is { SeriesIndex: 0, Index: 5 }, "A gap cannot mask a unique linked measurement");
        ChartSelection.TrySelectPoint(heat, 0, 0);
        Assert(ChartSelection.GetSelectedPoint(line) is null, "An ambiguous cell key cannot select an arbitrary series");
    }

    private static void VerifyLinkedExample(Page page, Control[] controls)
    {
        var bars = controls.OfType<BarChart>().Single();
        var trend = controls.OfType<LineChart>().Single();
        var details = (TextBlock)page.FindName("SelectionDetails");
        var link = (CheckBox)page.FindName("LinkViews");
        Assert(link.IsChecked == true && !trend.IsRangeSelectionEnabled, "Linked points do not compete with range selection");
        Assert(
            ChartSelection.TrySelectPoint(bars, 1, 2)
            && ChartSelection.GetSelectedPoint(trend)?.Key == "wed"
            && details.Text.Contains("Wed", StringComparison.Ordinal)
            && details.Text.Contains(ChartStylingGuide.Strings.Format("OptionRequestCount", "84"), StringComparison.Ordinal)
            && details.Text.EndsWith("40 ms", StringComparison.Ordinal), "Linked trends preserve the selected bar's details");
        ChartSelection.Clear(trend);
        Assert(
            ChartSelection.GetSelectedItem(bars) is null
            && !((Button)page.FindName("ClearSelection")).IsEnabled
            && !details.Text.Contains("Mobile", StringComparison.Ordinal), "Clearing a linked trend also clears the original bar details");
        Assert(
            ChartSelection.TrySelectPoint(trend, 1, 3)
            && ChartSelection.GetSelectedPoint(bars)?.Key == "thu"
            && details.Text.EndsWith("38 ms", StringComparison.Ordinal), "Linked bars preserve the selected trend's details");
        var modes = (ComboBox)page.FindName("SelectionModeBox");
        modes.SelectedIndex = 1;
        Assert(
            ChartSelection.TrySelectPointsByKey(bars, ("desktop", "tue"), ("mobile", "wed"))
            && ChartSelection.GetSelectedItems(trend).Count == 2, "Both linked views receive keyed points");
        ChartSeriesVisibility.SetVisible(trend, 0, false);
        Assert(
            ChartSelection.GetSelectedItems(bars).Count == 2
            && ChartSelection.GetSelectedItems(trend).Count == 1
            && details.Text.StartsWith(ChartStylingGuide.Strings.Format("OptionCount", "2"), StringComparison.Ordinal),
            "Hiding after selection preserves the originating details");
        Assert(
            ChartSelection.TrySelectPointsByIndex(bars, [(0, 1), (1, 2)])
            && ChartSelection.GetSelectedItems(trend).Count == 1
            && details.Text.StartsWith(ChartStylingGuide.Strings.Format("OptionCount", "2"), StringComparison.Ordinal)
            && details.Text.Contains(ChartStylingGuide.Strings.Format("OptionRequestCount", "84"), StringComparison.Ordinal),
            "A filtered linked view cannot replace the originating count or value");
        link.IsChecked = false;
        Assert(
            ChartSelection.GetSelectedItems(bars).Count == 2 && ChartSelection.GetSelectedItem(trend) is null,
            "Unlinking preserves only the initiating selection");
        ChartSeriesVisibility.SetVisible(trend, 0, true);
        modes.SelectedIndex = 0;
        Assert(
            ChartSelection.TrySelectPoint(trend, 0, 0) && ChartSelection.GetSelectedItem(bars) is null,
            "An independent selection replaces the previous detail");
        link.IsChecked = true;
        Assert(ChartSelection.GetSelectedItem(trend) is null, "Relinking clears independent selections");
        ((ComboBox)page.FindName("SelectUnit")).SelectedIndex = 0;
        Assert(
            ChartSelection.TrySelectPoint(bars, "mobile", "wed")
            && ChartSelection.GetUnit(trend) == ChartSelectionUnit.Series
            && trend.SelectedPoint?.Kind == ChartDataPointKind.LinePoint,
            "A linked measurement preserves series input for the next gesture");
        ChartSelection.Clear(bars);
        var sourceType = typeof(ChartLegend).Assembly.GetType("JPSoftworks.DesktopToolkit.Charts.ChartLegendSource")!;
        var presenter = sourceType.GetProperty("Interaction")!.GetValue(sourceType.GetMethod("For")!.Invoke(null, [bars]))!;
        Assert(
            (bool)presenter.GetType().GetMethod("Toggle")!.Invoke(presenter, [1])!,
            "After a programmatic point and clear the next gesture still selects a series");
        Assert(
            ChartSelection.GetSelectedIndex(trend) == 1
            && details.Text.Contains(ChartStylingGuide.Strings.Format("OptionPeak", "52 ms"), StringComparison.Ordinal),
            "Series selection links both plots and reports the peak");
    }

    private static async Task VerifyPaletteExplorerAsync(Page page)
    {
        var highContrast = new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast;
        var view = (ComboBox)page.FindName("PaletteView");
        var results = (StackPanel)page.FindName("PaletteResults");
        var first = (ComboBox)page.FindName("FirstPalette");
        var repeat = (CheckBox)page.FindName("RepeatColors");
        var vision = (ComboBox)page.FindName("Vision");
        view.SelectedIndex = 1;
        Assert(results.Children.OfType<Button>().Count() == 12, "All twelve built-ins have selectable swatches");
        first.SelectedItem = nameof(ChartPalette.Prism);
        Assert(((StackPanel)page.FindName("FirstColors")).Children.Count == 8, "Pickers show every color in a longer palette");
        view.SelectedIndex = 2;
        ((Slider)page.FindName("SeriesCount")).Value = 24;
        ((CheckBox)page.FindName("ShowSymbols")).IsChecked = true;
        var inspect = (ComboBox)page.FindName("InspectSeries");
        inspect.SelectedIndex = 23;
        vision.SelectedIndex = 4;
        repeat.IsChecked = true;
        Assert(
            inspect.Items.Count == 25
            && ((TextBlock)page.FindName("PaletteStatus")).Text.Contains("8/24", StringComparison.Ordinal)
            && Descendants(results).OfType<TextBlock>().Any(label => label.Text.Contains("S23", StringComparison.Ordinal)),
            "The simulated comparison reports repeats and inspects every series");
        vision.SelectedIndex = 0;
        repeat.IsChecked = false;
        view.SelectedIndex = 3;
        ((Slider)page.FindName("Midpoint")).Value = 4;
        await WaitForAsync(() => Descendants(results).OfType<HeatmapChart>().Count(chart => chart.IsLoaded) == 2);
        var maps = Descendants(results).OfType<HeatmapChart>().ToArray();
        Assert(
            maps[0].ColorScale == maps[1].ColorScale && maps[0].ColorScale!.Stops[2].Value == 4
            && maps[0].ActualTheme == ElementTheme.Light && maps[1].ActualTheme == ElementTheme.Dark,
            "Both heatmaps share one scale and use opposite themes");
        if (!highContrast)
        {
            await WaitForAsync(() => maps.All(chart => LegendColor(chart, 0) == ChartPalette.Balance.GetColor(0, chart.ActualTheme)));
            Assert(LegendColor(maps[0], 0) != LegendColor(maps[1], 0), "Heatmap legends resolve the two theme variants independently");
        }

        ((ComboBox)page.FindName("ScalePreset")).SelectedIndex = 2;
        Assert(Descendants(results).OfType<HeatmapChart>().First().ColorScale!.Interpolation == ChartColorInterpolationMode.Stepped,
            "The activity example starts with stepped thresholds");
        first.SelectedIndex = 0;
        view.SelectedIndex = 4;
        ((ComboBox)page.FindName("Snapshot")).SelectedIndex = 3;
        var bars = results.Children.OfType<BarChart>().Single();
        var line = results.Children.OfType<LineChart>().Single();
        await WaitForAsync(() => bars.IsLoaded && GetChartBars(bars).Length == 3 && line.IsLoaded);
        Assert(bars.PaletteMap is not null && line.PaletteMap == bars.PaletteMap && line.Data!.Series[0].Key == "mobile",
            "Different snapshots share a map across chart types");
        if (!highContrast)
        {
            await WaitForAsync(() => LegendColor(line, 0) == ChartPalette.Default.GetColor(1, line.ActualTheme));
            Assert(LegendColor(line, 0) == LegendColor(bars, 1), "Mobile has the same color in both legends despite its changed position");
        }

        ((CheckBox)page.FindName("ByKey")).IsChecked = false;
        Assert(bars.PaletteMap is null && line.PaletteMap is null, "Source order is selectable on both charts");
        if (!highContrast)
        {
            await WaitForAsync(() => LegendColor(line, 0) == ChartPalette.Default.GetColor(0, line.ActualTheme));
            bars.PaletteMap = new ChartPaletteMap(["a", "b", "c", "d", "e", "f", "mobile"]);
            bars.Data = new BarChartData(["Fri"], [new("Mobile", [86]) { Key = "mobile" }]);
            await WaitForAsync(() => ShowsColor(6));
            ChartPalette.SetCycleMode(bars, ChartPaletteCycleMode.Repeat);
            await WaitForAsync(() => ShowsColor(0));
            bars.PaletteCycleMode = ChartPaletteCycleMode.Adaptive;
            bars.PaletteMap = new ChartPaletteMap(["other", "mobile"]);
            await WaitForAsync(() => ShowsColor(1));
            bars.Data = new BarChartData(["Mon"], [new("Mobile", [64]) { Key = "mobile", Appearance = new() { PaletteIndex = 2 } }]);
            await WaitForAsync(() => ShowsColor(2));
            bars.Data = new BarChartData(["Tue"], [new("Tablet", [42]) { Key = "tablet" }]);
            await WaitForAsync(() => ShowsColor(0));
            bars.Data = new BarChartData(["Wed"], [new("Mobile", [56]) { Key = "mobile" }]);
            await WaitForAsync(() => ShowsColor(1));
            bars.PaletteMap = null;
            await WaitForAsync(() => ShowsColor(0));
            Assert(LegendColor(bars, 0) == ChartPalette.Default.GetColor(0, bars.ActualTheme),
                "Clearing the key map restores the same automatic slot for the bar and its legend");
        }

        view.SelectedIndex = 0;

        bool ShowsColor(int slot) =>
            GetChartBars(bars) is [{ Background: SolidColorBrush brush }] && brush.Color == ChartPalette.Default.GetColor(slot, bars.ActualTheme);

        static Color? LegendColor(Control chart, int index)
        {
            var type = typeof(ChartLegend).Assembly.GetType("JPSoftworks.DesktopToolkit.Charts.ChartLegendSource")!;
            var source = type.GetMethod("For")!.Invoke(null, [chart]);
            var entries = (Array)type.GetProperty("Entries")!.GetValue(source)!;
            var entry = index < entries.Length ? entries.GetValue(index) : null;
            return (entry?.GetType().GetProperty("Fill")!.GetValue(entry) as SolidColorBrush)?.Color;
        }
    }

    private static async Task VerifyPaletteComparisonAsync(Page page, Control[] controls, ElementTheme theme)
    {
        static int PaletteIndex(Control chart) => Grid.GetRow(chart) == 3 ? 1 : Grid.GetColumn(chart);

        var first = controls.OfType<ComboBox>().Single(box => box.Name == "FirstPalette");
        var second = controls.OfType<ComboBox>().Single(box => box.Name == "SecondPalette");
        Assert(first.SelectedItem is "Sunset" && second.SelectedItem is "Papaya", "Comparison starts on the two gradient palettes");
        VerifyColumn(0, ChartPalette.Sunset);
        VerifyColumn(1, ChartPalette.Papaya);
        first.SelectedIndex = 0;
        second.SelectedIndex = ChartSampleOptions.Palettes.Length - 1;
        var code = ((ChartPalettesPage)page).GetPaletteCode();
        Assert(
            first.SelectedItem as string == ChartStrings.Get("OptionDefault")
            && second.SelectedItem as string == ChartStrings.Get("OptionIndigoGradient")
            && code.Contains("firstChart.Palette = ChartPalette.Default;", StringComparison.Ordinal)
            && code.Contains("secondChart.Palette = ChartPalette.CreateGradientFromAccent(", StringComparison.Ordinal),
            "Localized palette choices produce stable C# identifiers");
        second.SelectedItem = nameof(ChartPalette.Papaya);
        first.SelectedItem = nameof(ChartPalette.Vivid);
        VerifyColumn(0, ChartPalette.Vivid);
        VerifyColumn(1, ChartPalette.Papaya);
        second.SelectedItem = nameof(ChartPalette.Sunset);
        VerifyColumn(1, ChartPalette.Sunset);
        var outline = (CheckBox)page.FindName("SecondOutline");
        outline.IsChecked = true;
        var bars = controls.OfType<BarChart>().Single(chart => PaletteIndex(chart) == 1);
        var firstBars = controls.OfType<BarChart>().Single(chart => PaletteIndex(chart) == 0);
        Assert(
            GetChartBars(bars).All(bar => bar.Background is null && bar.BorderBrush is LinearGradientBrush && bar.BorderThickness.Left == 2)
            && GetChartBars(firstBars).All(bar => bar.BorderBrush is null),
            "Outlined bars use the series gradient around an empty interior");
        var outlined = controls.Where(chart => PaletteIndex(chart) == 1 && ChartPalette.GetColors(chart) is not null).ToArray();
        Assert(
            outlined.Length == 16 && outlined.All(chart => ChartPalette.GetFillMode(chart) == ChartFillMode.OutlineOnly),
            "The entire second column uses hollow marks");
        foreach (var chart in outlined.Where(chart => chart is IcicleChart or TreemapChart or SunburstChart or FunnelChart or SankeyChart
                     or ScatterChart or SpiderChart or LineChart or RadialGauge))
        {
            var plot = Descendants(chart).OfType<Canvas>().Single(canvas => canvas.Name == "PART_Plot");
            var paths = plot.Children.OfType<Shape>().ToArray();
            Assert(
                paths.All(shape => shape.Fill is not LinearGradientBrush)
                && paths.Any(shape => shape.Fill is null && shape.Stroke is LinearGradientBrush),
                $"{theme}: {chart.GetType().Name} moves the gradient from fill to stroke");
        }

        var meter = outlined.OfType<VerticalUsageBar>().Single();
        Assert(
            Descendants(meter).OfType<Border>().Count(border => border.Background is null && border.BorderBrush is LinearGradientBrush)
            == 3, "Meter segments have hollow gradient borders");
        var mix = (CheckBox)page.FindName("MixFills");
        mix.IsChecked = true;
        Assert(
            GetChartBars(firstBars).Count(bar => bar.Background is null && bar.BorderBrush is SolidColorBrush) == 5
            && GetChartBars(bars).Count(bar => bar.Background is LinearGradientBrush) == 5
            && controls.OfType<DoughnutGraph>().All(ring =>
                ring.Data!.Series[1].Appearance?.FillMode == (PaletteIndex(ring) == 0 ? ChartFillMode.OutlineOnly : ChartFillMode.Filled)),
            "Mixed palettes invert only the middle series in both filled and hollow charts");
        foreach (var scatter in controls.OfType<ScatterChart>())
        {
            var plot = Descendants(scatter).OfType<Canvas>().Single(canvas => canvas.Name == "PART_Plot");
            var markers = plot.Children.OfType<ChartPath>().Where(path => path.Data is GeometryGroup).ToArray();
            Assert(
                markers.Length == 3 && markers.Count(path => path.Fill is null && path.Stroke is not null) == PaletteIndex(scatter) + 1,
                "The scatter comparison mixes solid and hollow markers in the same plot");
        }

        mix.IsChecked = false;
        ChartPalette.SetOutlineThickness(bars, 3);
        Assert(GetChartBars(bars).All(bar => bar.BorderThickness.Left == 3), "Outline thickness changes redraw existing marks");
        outline.IsChecked = false;
        Assert(
            GetChartBars(bars).All(bar => bar.BorderThickness.Left == 0 && bar.Background is LinearGradientBrush),
            "Clearing outlines restores the original bar fills");

        var details = (TextBlock)page.FindName("SelectionDetails");
        var preview = (CheckBox)page.FindName("PreviewSeries");
        var select = (CheckBox)page.FindName("SelectSeries");
        var outlineSelection = (CheckBox)page.FindName("OutlineSelection");
        var source = typeof(ChartLegend).Assembly.GetType("JPSoftworks.DesktopToolkit.Charts.ChartLegendSource")!;
        var interaction = source.GetProperty("Interaction")!.GetValue(source.GetMethod("For")!.Invoke(null, [bars]))!;
        var toggle = interaction.GetType().GetMethod("Toggle")!;
        var hover = interaction.GetType().GetMethod("HoverLegend")!;
        Assert(
            (bool)toggle.Invoke(interaction, [1])!
            && ChartSelection.GetSelectedIndex(bars) == 1
            && details.Text.Contains("Mobile", StringComparison.Ordinal)
            && GetChartBars(bars).Count(bar => bar.Opacity == 1) == 5,
            "Selecting a series updates the details panel and highlights every mark in the series");
        await VerifyPreviewThemeAsync();
        var contrast = theme == ElementTheme.Dark ? Microsoft.UI.Colors.White : Microsoft.UI.Colors.Black;

        Border[] SelectionBorders() => GetPlot(bars).Children.OfType<Canvas>().SelectMany(canvas => canvas.Children.OfType<Border>())
            .Where(border => border.BorderThickness.Left == 2).ToArray();

        Assert(
            (bars.SelectionEffect & ChartSelectionEffect.Outline) == 0 && SelectionBorders().Length == 0, "Selection outlines are opt-in");
        outlineSelection.IsChecked = true;
        Assert(
            SelectionBorders().Length == 5
            && SelectionBorders().All(border => border.BorderBrush is SolidColorBrush brush && brush.Color == contrast),
            $"{theme}: enabling the selection outline marks every selected bar in the contrasting theme color "
            + $"(count={SelectionBorders().Length}, active={ChartSelection.GetSelectedIndex(bars)}, "
            + $"items={ChartSelection.GetSelectedItems(bars).Count}, effect={bars.SelectionEffect}, "
            + $"actual={bars.ActualTheme}, color={(SelectionBorders().FirstOrDefault()?.BorderBrush as SolidColorBrush)?.Color})");
        var selected = GetChartBars(bars).Where(bar => bar.Opacity == 1).ToArray();
        hover.Invoke(interaction, [0]);
        Assert(
            selected.All(bar => bar.Opacity < 1)
            && ChartSelection.GetSelectedIndex(bars) == 1
            && SelectionBorders().Length == 5
            && details.Text.Contains("Mobile", StringComparison.Ordinal), "Hover previews preserve selection and details");
        hover.Invoke(interaction, [-1]);
        Assert(selected.All(bar => bar.Opacity == 1), "Leaving a preview restores the selected series");
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
        var presenter = typeof(BarChart).GetField("_presenter", fields)!.GetValue(bars)!;
        var inspector = presenter.GetType().GetField("_inspector", fields)!.GetValue(presenter)!;
        var mark = GetChartBars(bars).First(bar => bar.Opacity < 1);
        var point = new Point(Canvas.GetLeft(mark) + mark.Width / 2, Canvas.GetTop(mark) + mark.Height / 2);
        inspector.GetType().GetMethod("InspectPointer", fields)!.Invoke(inspector, [point, false]);
        Assert(
            mark.Opacity == 1 && selected.All(bar => bar.Opacity < 1) && ChartSelection.GetSelectedIndex(bars) == 1,
            "Pointing at a plotted bar previews its entire series independently of selection");
        inspector.GetType().GetMethod("Clear")!.Invoke(inspector, null);
        Assert(mark.Opacity < 1 && selected.All(bar => bar.Opacity == 1), "Clearing inspection restores persistent selection");
        preview.IsChecked = false;
        Assert(
            bars.HoverEffect == ChartHighlightEffect.None && ChartSelection.GetSelectedIndex(bars) == 1,
            "Hover highlighting and selection are independent");
        bars.LegendHoverEffect = ChartHighlightEffect.DimOthers;
        hover.Invoke(interaction, [0]);
        Assert(
            bars.HoverEffect == ChartHighlightEffect.None
            && selected.All(bar => bar.Opacity < 1)
            && ChartLegend.GetHoverEffect(bars) == ChartHighlightEffect.DimOthers
            && SelectionBorders().Length == 5, "Legend hover works with plot hover disabled and keeps the selected outline");
        ChartLegend.SetHoverEffect(bars, ChartHighlightEffect.None);
        Assert(
            bars.LegendHoverEffect == ChartHighlightEffect.None && selected.All(bar => bar.Opacity == 1) && bars.SelectedIndex == 1,
            "Disabling an active legend preview restores selection immediately");
        hover.Invoke(interaction, [-1]);
        var accent = new SolidColorBrush(Microsoft.UI.Colors.Orange);
        ChartSelection.SetOutlineBrush(bars, accent);
        Assert(
            SelectionBorders().Length == 5 && SelectionBorders().All(border => border.BorderBrush == accent),
            "The selected series accepts an explicit border brush");
        outlineSelection.IsChecked = false;
        Assert(
            SelectionBorders().Length == 0
            && ChartSelection.GetSelectedIndex(bars) == 1
            && details.Text.Contains("Mobile", StringComparison.Ordinal), "Disabling the outline preserves selection and details");
        outlineSelection.IsChecked = true;
        foreach (var chart in controls.Where(chart => PaletteIndex(chart) == 0 && ChartPalette.GetColors(chart) is not null))
        {
            ChartSelection.SetSelectedIndex(chart, 0);
            Assert(
                ChartSelection.GetSelectedIndex(chart) == 0
                && ChartSelection.GetSelectedIndex(bars) == -1
                && ((Button)page.FindName("ClearSelection")).Visibility == Visibility.Visible,
                $"{theme}: {chart.GetType().Name} supports persistent details");
            if (chart is LineChart line)
            {
                var plot = Descendants(line).OfType<Canvas>().Single(canvas => canvas.Name == "PART_Plot");
                Assert(
                    plot.Children.OfType<Shape>().Any(shape =>
                        shape.Stroke is SolidColorBrush brush
                        && brush.Color == contrast
                        && shape.StrokeThickness > 3
                        && !shape.IsHitTestVisible), "Line selection puts a contrasting stroke behind the colored trace");
            }
        }

        var points = (CheckBox)page.FindName("SelectPoints");
        var modes = (ComboBox)page.FindName("SelectionModeBox");
        var drag = (ComboBox)page.FindName("ScatterDrag");
        drag.SelectedIndex = 2;
        Assert(
            modes.SelectedIndex == 2
            && points.IsChecked == true
            && controls.OfType<ScatterChart>().All(scatter => scatter.DragMode == ScatterChartDragMode.Select),
            "Selecting by rectangle turns on extended point selection");
        modes.SelectedIndex = 0;
        Assert(drag.SelectedIndex == 0, "Single selection turns off rectangle selection");
        points.IsChecked = false;
        select.IsChecked = false;
        Assert(
            !(bool)toggle.Invoke(interaction, [0])!
            && GetChartBars(bars).All(bar => bar.Opacity == 1)
            && ((Button)page.FindName("ClearSelection")).Visibility == Visibility.Collapsed, "Turning off selection resets the preview");
        VerifyAdvancedOptions(controls, theme);
        await VerifyPaletteExplorerAsync(page);

        async Task VerifyPreviewThemeAsync()
        {
            var header = controls.OfType<GalleryPageHeader>().Single();
            var themeToggle = (ToggleButton)header.FindName("PreviewThemeToggle");
            var layout = (GalleryPageLayout)page.Content;
            var surface = (Border)layout.FindName("AlternateThemeSurface");
            var comparisons = controls.Where(chart => ChartPalette.GetColors(chart) is not null).ToArray();
            var borders = (CheckBox)page.FindName("ContrastBorders");
            var swatches = (StackPanel)page.FindName("SecondColors");
            var alternate = theme == ElementTheme.Dark ? ElementTheme.Light : ElementTheme.Dark;
            borders.IsChecked = true;
            themeToggle.IsChecked = true;
            await WaitForThemeAsync(alternate);
            Assert(
                comparisons.Length == 32
                && header.ActualTheme == theme
                && first.ActualTheme == theme
                && second.ActualTheme == theme
                && surface.Background is SolidColorBrush { Color.A: 255 },
                "The preview switches all 32 charts on an opaque surface while the pickers keep the gallery theme");
            page.RequestedTheme = alternate;
            await WaitForThemeAsync(theme);
            Assert(
                header.ActualTheme == alternate && surface.Visibility == Visibility.Visible && themeToggle.IsChecked == true,
                "Changing the host theme keeps the palette comparison in the opposite theme");
            page.RequestedTheme = ElementTheme.Default;
            await WaitForThemeAsync(alternate);
            themeToggle.IsChecked = false;
            await WaitForThemeAsync(theme);
            Assert(
                layout.PreviewArea.RequestedTheme == ElementTheme.Default
                && first.SelectedItem is "Vivid"
                && second.SelectedItem is "Sunset"
                && ChartSelection.GetSelectedIndex(bars) == 1,
                "Leaving the preview restores the inherited theme and preserves the palette choices and selected series");
            borders.IsChecked = false;

            async Task WaitForThemeAsync(ElementTheme expectedTheme)
            {
                // WinUI delivers theme notifications for the header, plots and swatches in separate passes.
                var visibility = themeToggle.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
                var started = Environment.TickCount64;
                while (surface.Visibility != visibility || !MatchesTheme(expectedTheme))
                {
                    if (Environment.TickCount64 - started > 12000)
                    {
                        var count = comparisons.Count(chart => chart.ActualTheme == expectedTheme);
                        throw new TimeoutException(
                            $"Palette preview expected {expectedTheme}. Header={header.ActualTheme}, "
                            + $"surface={surface.Visibility}, charts={count}/{comparisons.Length}, border={(GetChartBars(bars)[0].BorderBrush as SolidColorBrush)?.Color}.");
                    }

                    await Task.Delay(50);
                }
            }

            bool MatchesTheme(ElementTheme expectedTheme)
            {
                var endpoint = expectedTheme == ElementTheme.Dark ? 0 : 1;
                var expected = ChartPalette.Sunset.GetColor(0, expectedTheme);
                var mark = GetChartBars(bars)[0];
                return comparisons.All(chart => chart.ActualTheme == expectedTheme)
                       && swatches.Children[0] is Border { Background: LinearGradientBrush swatch }
                       && swatch.GradientStops[endpoint].Color == expected
                       && mark.Background is LinearGradientBrush fill
                       && fill.GradientStops[endpoint].Color == expected
                       && mark.BorderBrush is SolidColorBrush stroke
                       && stroke.Color == (expectedTheme == ElementTheme.Dark ? Microsoft.UI.Colors.White : Microsoft.UI.Colors.Black);
            }
        }

        void VerifyColumn(int index, ChartColorSet palette)
        {
            var column = controls.Where(control => PaletteIndex(control) == index).ToArray();
            var automatic = column.Where(control => control is BarChart or LineChart or ScatterChart or SpiderChart or FunnelChart
                or SankeyChart or IcicleChart or TreemapChart or SunburstChart or HeatmapChart or LiveAreaGraph or DoughnutGraph
                or VerticalUsageBar or RadialGauge).ToArray();
            Assert(
                automatic.Length == 16 && automatic.All(chart => ChartPalette.GetColors(chart) == palette),
                "The column picker sets the same palette on all 16 examples");
            Assert(
                automatic.OfType<LiveAreaGraph>().Single() is { IsPaused: true, Interpolation: LiveGraphInterpolation.Smooth }
                && automatic.OfType<LineChart>()
                    .All(chart => chart.Data!.Series.All(series => series.Points.All(point => point.Y.HasValue))),
                "The palette comparison uses smooth history and continuous line samples");
            var gradients = palette.HasGradients;
            foreach (var hierarchy in automatic.Where(chart => chart is TreemapChart or IcicleChart or SunburstChart))
            {
                var plot = Descendants(hierarchy).OfType<Canvas>().Single(canvas => canvas.Name == "PART_Plot");
                var fills = plot.Children.OfType<Shape>().Select(shape => shape.Fill).OfType<LinearGradientBrush>().ToArray();
                Assert(
                    (gradients ? fills.Length >= 3 : fills.Length == 0)
                    && fills.All(brush => brush.GradientStops.Count == 2 && brush.GradientStops[0].Color != brush.GradientStops[1].Color),
                    $"{theme}: {hierarchy.GetType().Name} follows the selected branch fill");
                if (theme == ElementTheme.Dark && gradients)
                {
                    Assert(
                        fills.All(fill => fill.GradientStops[0].Color.R >= 100 || fill.GradientStops[0].Color.G >= 150)
                        && fills.Any(fill => fill.GradientStops[0].Color.R >= 245), "Dark branches retain bright palette colors");
                }
            }

            foreach (var line in automatic.OfType<LineChart>())
            {
                var paths = GetLinePlot(line).Children.OfType<ChartPath>().ToArray();
                var areas = paths.Where(path => path.Fill is not null && path.Data is PathGeometry).ToArray();
                Assert(
                    areas.Length == 3
                    && paths.Count(path => path.Stroke is SolidColorBrush) == 3
                    && areas.All(area => gradients
                        ? area.Fill is LinearGradientBrush brush
                          && brush.EndPoint == new Point(0, 1)
                          && brush.GradientStops[0].Color.A > brush.GradientStops[1].Color.A
                        : area.Fill is SolidColorBrush), $"{theme}: {line.Mode} uses solid strokes and follows the selected area fill");
            }

            foreach (var chart in automatic.Where(chart =>
                         chart is ScatterChart or SpiderChart or DoughnutGraph or VerticalUsageBar or RadialGauge))
            {
                var visuals = Descendants(chart).ToArray();
                var hasGradient
                    = visuals.OfType<Shape>().Any(shape => shape.Fill is LinearGradientBrush || shape.Stroke is LinearGradientBrush)
                      || visuals.OfType<Border>().Any(border => border.Background is LinearGradientBrush);
                Assert(hasGradient == gradients, $"{theme}: {chart.GetType().Name} switches between solid and gradient visuals");
            }

            var ramp = ChartPalette.CreateRamp(palette.GetColor(0, theme), 2);
            var stops = Descendants(column.OfType<HeatmapChart>().Single()).OfType<Border>().Select(mark => mark.Background)
                .OfType<SolidColorBrush>().Select(brush => brush.Color).ToArray();
            Assert(
                stops.Contains(ramp.GetColor(0, theme)) && stops.Contains(ramp.GetColor(1, theme)),
                "The heatmap uses an ordered ramp from the first palette color");
        }
    }

    private static void VerifyBarChartGallery(Control[] controls)
    {
        var charts = controls.OfType<BarChart>().ToArray();
        var grouped = charts.Single(chart => chart.Name == "CpuChart");
        var compact = charts.Single(chart => chart.Name == "CompactCpuChart");
        var sunset = charts.Single(chart => chart.Name == "SunsetChart");
        var papaya = charts.Single(chart => chart.Name == "PapayaChart");
        Assert(
            ReferenceEquals(sunset.Data, papaya.Data)
            && ChartPalette.GetColors(sunset) == ChartPalette.Sunset
            && ChartPalette.GetColors(papaya) == ChartPalette.Papaya
            && GetChartBars(sunset).Count(bar => bar.Background is LinearGradientBrush) == 15
            && GetChartBars(papaya).Count(bar => bar.Background is LinearGradientBrush) == 15,
            "The Gallery compares Sunset and Papaya on the same visitor data");
        VerifyGroupedBarLayout(grouped, charts.Single(chart => chart.Name == "StorageChart"));
        var threshold = GetReferenceLines(GetPlot(grouped)).Single();
        Assert(
            threshold.Clip is RectangleGeometry columnClip
            && Near(threshold.Y1, columnClip.Rect.Bottom - columnClip.Rect.Height * 0.85)
            && Near(threshold.Y1, threshold.Y2), "Column thresholds follow the numeric value axis");
        var horizontalSwitch = controls.OfType<ToggleSwitch>().Single(toggle => toggle.Name == "HorizontalSwitch");
        var labelsSwitch = controls.OfType<ToggleSwitch>().Single(toggle => toggle.Name == "HorizontalLabelsOnlySwitch");
        var mode = controls.OfType<ComboBox>().Single(box => box.Name == "ModeBox");

        bool HasCategoryLabels() => GetPlot(grouped).Children.OfType<TextBlock>()
            .Any(label => label.Text.StartsWith("CPU ", StringComparison.Ordinal));

        bool HasValueLabels() => GetPlot(grouped).Children.OfType<TextBlock>().Any(label => label.Text.EndsWith('%'));
        labelsSwitch.IsOn = true;
        Assert(HasCategoryLabels() && !HasValueLabels(), "Columns can keep only the horizontal category labels");
        horizontalSwitch.IsOn = true;
        Assert(!HasCategoryLabels() && HasValueLabels(), "Horizontal bars can keep only the horizontal value labels");
        mode.SelectedIndex = 2;
        var percentThreshold = GetReferenceLines(GetPlot(grouped)).Single();
        Assert(
            percentThreshold.Clip is RectangleGeometry barClip
            && Near(percentThreshold.X1, barClip.Rect.Left + barClip.Rect.Width * 0.85)
            && Near(percentThreshold.X1, percentThreshold.X2),
            "Horizontal 100% stacked bars project the threshold with their normalized value scale");
        mode.SelectedIndex = 0;
        labelsSwitch.IsOn = false;
        Assert(HasCategoryLabels() && HasValueLabels(), "Turning off the horizontal-only option restores both bar chart axes");
        horizontalSwitch.IsOn = false;
        var compactBars = GetChartBars(compact);
        Assert(
            ReferenceEquals(compact.Data, grouped.Data)
            && ChartAxisAppearance.GetPresentation(compact) == ChartAxisPresentation.Hidden
            && ChartLegend.GetLayout(compact) == ChartLegendLayout.Vertical
            && compactBars.Length == 12
            && compactBars.All(bar => bar.CornerRadius is { TopLeft: > 0, TopRight: > 0, BottomLeft: > 0, BottomRight: > 0 }),
            "The compact CPU comparison renders the same grouped bars with rounded corners and hidden axes");
        var signed = charts.Single(chart => chart.Mode == BarChartMode.Stacked);
        var percent = charts.Single(chart => chart.Mode == BarChartMode.Stacked100);
        var options = controls.OfType<ChartSampleOptions>().Single(panel => panel.Target == grouped);
        var palettes = (ComboBox)options.FindName("PaletteBox");
        palettes.SelectedIndex = 1;
        Assert(
            ReferenceEquals(ChartPalette.GetColors(grouped), ChartPalette.Vivid)
            && GetChartBars(grouped)[0].Background is SolidColorBrush color
            && color.Color == ChartPalette.Vivid.GetColor(0, grouped.ActualTheme),
            "The shared palette picker updates automatic bar fills on its preview");
        var signedPalette = (ComboBox)controls.OfType<ChartSampleOptions>().Single(panel => panel.Target == signed).FindName("PaletteBox");
        signedPalette.SelectedIndex = 3;
        Assert(
            ChartPalette.GetColors(grouped) == ChartPalette.Vivid && ChartPalette.GetColors(signed) == ChartPalette.Earth,
            "Gallery previews can choose their palettes independently");
        signedPalette.SelectedIndex = 0;
        palettes.SelectedItem = nameof(ChartPalette.Sunset);
        var endpoint = grouped.ActualTheme == ElementTheme.Dark ? 0 : 1;
        Assert(
            ChartPalette.GetColors(grouped) == ChartPalette.Sunset
            && GetChartBars(grouped)[0].Background is LinearGradientBrush gradient
            && gradient.GradientStops.Count == 2
            && gradient.EndPoint == new Point(0, 1)
            && gradient.GradientStops[endpoint].Color == ChartPalette.Sunset.GetColor(0, grouped.ActualTheme)
            && Descendants(grouped).OfType<Rectangle>().Any(mark => ReferenceEquals(mark.Fill, gradient)),
            "Sunset uses the same vertical gradient on columns and their legend swatches");
        palettes.SelectedItem = nameof(ChartPalette.Papaya);
        horizontalSwitch.IsOn = true;
        Assert(
            ChartPalette.GetColors(grouped) == ChartPalette.Papaya
            && GetChartBars(grouped)[0].Background is LinearGradientBrush row
            && row.EndPoint == new Point(1, 0)
            && row.GradientStops[endpoint].Color == ChartPalette.Papaya.GetColor(0, grouped.ActualTheme),
            "The picker switches to Papaya and horizontal bars rotate their gradient");
        horizontalSwitch.IsOn = false;
        var original = grouped.Data;
        var explicitBrush = new SolidColorBrush(Color.FromArgb(255, 150, 45, 75));
        grouped.Data = new BarChartData(["Category"], [new BarChartSeries("Explicit", [24], explicitBrush)]);
        Assert(ReferenceEquals(GetChartBars(grouped)[0].Background, explicitBrush), "Explicit brushes override Papaya");
        palettes.SelectedIndex = 2;
        Assert(
            ReferenceEquals(GetChartBars(grouped)[0].Background, explicitBrush),
            "A series brush takes priority over a bound palette change");
        grouped.Data = original;
        palettes.SelectedIndex = 0;
        Assert(
            GetChartBars(grouped)[0].Background is SolidColorBrush reset
            && reset.Color == ChartPalette.Default.GetColor(0, grouped.ActualTheme)
            && ChartPalette.GetColors(percent) == ChartPalette.Sunset
            && GetChartBars(percent).Count(bar => bar.Background is LinearGradientBrush) == 9,
            "Reset restores default bars without affecting the filled Sunset percentage stacks");
        var segment = controls.OfType<ComboBox>().Single(box => box.Name == "OutlinedSegment");
        segment.SelectedIndex = 2;
        Assert(
            GetChartBars(percent).Count(bar => bar.Background is LinearGradientBrush) == 6
            && GetChartBars(percent).Count(bar =>
                bar.Background is null && bar.BorderBrush is LinearGradientBrush && bar.BorderThickness.Left == 2)
            == 3, "Only the Desktop segments use the optional outline");
        ChartSelection.SetMode(percent, ListViewSelectionMode.Single);
        ChartSelection.SetUnit(percent, ChartSelectionUnit.DataPoint);
        Assert(ChartSelection.TrySelectPoint(percent, 1, 0), "An outlined segment accepts point selection");
        var segmentBorder = GetChartBars(percent)[1];
        var selectedBorder = GetPlot(percent).Children.OfType<Canvas>().SelectMany(canvas => canvas.Children.OfType<Border>())
            .Single(border => border.BorderThickness.Left == 2);
        Assert(
            Near(selectedBorder.Width, segmentBorder.Width - 4) && Near(selectedBorder.Height, segmentBorder.Height - 4),
            "A selected hollow segment retains its conditional gradient border");
        ChartSelection.Clear(percent);
        ChartSelection.SetUnit(percent, ChartSelectionUnit.Series);
        ChartSelection.SetMode(percent, ListViewSelectionMode.None);
        segment.SelectedIndex = 0;
        Assert(GetChartBars(percent).All(bar => bar.Background is LinearGradientBrush), "The stacked sample can return to filled segments");
        segment.SelectedIndex = 3;
        Assert(
            GetChartBars(percent).Select((bar, index) => (bar.Background is null) == (index % 3 == 2)).All(value => value),
            "The stacked sample can move the outline to the end of each stack");
        segment.SelectedIndex = 2;
        var signedToggle = controls.OfType<ToggleSwitch>().Single(toggle => toggle.Name == "SignedOrientationSwitch");
        var percentToggle = controls.OfType<ToggleSwitch>().Single(toggle => toggle.Name == "PercentOrientationSwitch");

        Assert(
            signed.Orientation == Orientation.Vertical && percent.Orientation == Orientation.Horizontal,
            "Gallery opens with a signed column stack and a horizontal 100% stack");
        VerifySignedStack(signed);
        VerifyPercentStack(percent);

        signedToggle.IsOn = true;
        percentToggle.IsOn = false;
        Assert(
            signed.Orientation == Orientation.Horizontal && percent.Orientation == Orientation.Vertical,
            "Gallery orientation switches rotate both stack examples");
        VerifySignedStack(signed);
        VerifyPercentStack(percent);
        VerifyPercentStackEdgeCases(percent);
        VerifyStackedBarStyle(controls, percent);
        signedToggle.IsOn = false;
        percentToggle.IsOn = true;
    }

    private static void VerifyGroupedBarLayout(BarChart vertical, BarChart horizontal)
    {
        Assert(
            vertical is { Mode: BarChartMode.Grouped, Orientation: Orientation.Vertical }
            && horizontal is { Mode: BarChartMode.Grouped, Orientation: Orientation.Horizontal },
            "Gallery shows both orientations of grouped bars");
        var columns = GetChartBars(vertical);
        Assert(
            columns.Length == 12
            && columns[0].Width > 0
            && Canvas.GetLeft(columns[0]) + columns[0].Width <= Canvas.GetLeft(columns[1])
            && Canvas.GetLeft(columns[1]) + columns[1].Width < Canvas.GetLeft(columns[2])
            && columns[1].Height > columns[0].Height
            && Near(Canvas.GetTop(columns[0]) + columns[0].Height, Canvas.GetTop(columns[1]) + columns[1].Height),
            "Vertical grouped bars sit side by side on a shared baseline");
        Assert(
            columns.All(bar => bar.CornerRadius is { TopLeft: > 0, TopRight: > 0, BottomLeft: 0, BottomRight: 0 }),
            "Vertical grouped bars round their tips and sit flush against the visible baseline");
        var bar = columns[0];
        var point = new Point(Canvas.GetLeft(bar) + bar.Width / 2, Canvas.GetTop(bar) + bar.Height / 2);
        vertical.InspectionMode = BarChartInspectionMode.Category;
        Assert(
            ChartContextMenu.GetProvider(vertical) is not null
            && ReadChartContext(vertical, point) is
            [
                { Category: "CPU 0", CategoryIndex: 0, SeriesIndex: 0, Value: 24 },
                { Category: "CPU 0", CategoryIndex: 0, SeriesIndex: 1, Value: 32 }
            ], "A bar context menu follows category inspection and captures both raw series values");
        vertical.InspectionMode = BarChartInspectionMode.Bar;

        Assert(
            horizontal.Data is null && horizontal.Series.Count == 2 && horizontal.Series[1].Items.Count == 4,
            "The horizontal storage example declares both series in XAML");
        var rows = GetChartBars(horizontal);
        Assert(
            rows.Length == 8
            && rows[0].Height > 0
            && Canvas.GetTop(rows[0]) + rows[0].Height <= Canvas.GetTop(rows[1])
            && Canvas.GetTop(rows[1]) + rows[1].Height < Canvas.GetTop(rows[2])
            && rows[0].Width > rows[1].Width
            && Near(Canvas.GetLeft(rows[4]) + rows[4].Width, Canvas.GetLeft(rows[0]))
            && AutomationProperties.GetName(rows[4]).Contains(
                (-7d).ToString(horizontal.ValueFormat, CultureInfo.CurrentCulture), StringComparison.Ordinal),
            "Horizontal grouped bars share a baseline and negative values extend in the opposite direction");
        Assert(
            rows[0].CornerRadius is { TopLeft: 0, TopRight: > 0, BottomRight: > 0, BottomLeft: 0 }
            && rows[4].CornerRadius is { TopLeft: > 0, TopRight: 0, BottomRight: 0, BottomLeft: > 0 },
            "Horizontal grouped bars keep the baseline edge square on either side of zero");

        var originalData = horizontal.Data;
        horizontal.Data = new BarChartData(["A", "B"], [new BarChartSeries("Change", [null, 4])]);
        Assert(GetChartBars(horizontal).Length == 1, "Replacing BarChart.Data updates the rendered bars and leaves gaps");
        horizontal.Data = new BarChartData(["Same", "Same"], [new BarChartSeries("Change", [2, 4]) { Key = "change" }], ["a", "b"]);
        var keyedBars = GetChartBars(horizontal);
        horizontal.Data = new BarChartData(["Same", "Same"], [new BarChartSeries("Renamed", [7, 8]) { Key = "change" }], ["b", "a"]);
        var reordered = GetChartBars(horizontal);
        Assert(
            ReferenceEquals(reordered[0], keyedBars[1])
            && ReferenceEquals(reordered[1], keyedBars[0])
            && AutomationProperties.GetName(reordered[0]).Contains("Renamed", StringComparison.Ordinal),
            "Keyed bars retain their visuals and refresh their values and labels after a reorder");
        horizontal.Data = originalData;
    }

    private static void VerifySignedStack(BarChart chart)
    {
        var segments = GetStackSpans(chart);
        var pixel = 1 / (chart.XamlRoot?.RasterizationScale ?? 1);
        Assert(
            segments.Length == 12
            && Near(segments[0].Start, segments[2].End)
            && Near(segments[0].End, segments[1].Start)
            && Near(segments[3].End, segments[2].Start)
            && segments.Take(4).All(segment => Near(segment.CategoryPosition, segments[0].CategoryPosition))
            && segments[4].CategoryPosition > segments[0].CategoryPosition
            && Math.Abs(segments[0].Length - 2 * segments[1].Length) <= 3 * pixel
            && Math.Abs(segments[2].Length - 3 * segments[3].Length) <= 4 * pixel
            && Math.Abs(segments[9].Length - segments[8].Length * 18 / 56) <= 2 * pixel
            && segments.All(segment => IsPixelAligned(segment.Start, pixel) && IsPixelAligned(segment.End, pixel)),
            $"{chart.Orientation}: positive and negative stacks start at zero and the axis fits the signed totals");
        var bars = GetChartBars(chart);
        var positiveRadius = Math.Min(4, Math.Min(bars[1].Width, bars[1].Height) / 2);
        var negativeRadius = Math.Min(4, Math.Min(bars[3].Width, bars[3].Height) / 2);
        var positiveCorners = chart.Orientation == Orientation.Horizontal
            ? new CornerRadius(0, positiveRadius, positiveRadius, 0)
            : new CornerRadius(positiveRadius, positiveRadius, 0, 0);
        var negativeCorners = chart.Orientation == Orientation.Horizontal
            ? new CornerRadius(negativeRadius, 0, 0, negativeRadius)
            : new CornerRadius(0, 0, negativeRadius, negativeRadius);
        Assert(
            bars[0].CornerRadius.Equals(new CornerRadius(0))
            && bars[2].CornerRadius.Equals(new CornerRadius(0))
            && bars[1].CornerRadius.Equals(positiveCorners)
            && bars[3].CornerRadius.Equals(negativeCorners),
            $"{chart.Orientation}: signed stacks round the outside ends and leave the zero join square");
    }

    private static void VerifyPercentStack(BarChart chart)
    {
        var segments = GetStackSpans(chart);
        var pixel = 1 / (chart.XamlRoot?.RasterizationScale ?? 1);
        var fullWidth = segments[2].End - segments[0].Start;
        Assert(
            segments.Length == 9
            && fullWidth > 0
            && Near(segments[0].End, segments[1].Start)
            && Near(segments[1].End, segments[2].Start)
            && Near(segments[0].Start, segments[3].Start)
            && Near(segments[2].End, segments[5].End)
            && Math.Abs(segments[0].Length - fullWidth * 0.6) <= pixel
            && Math.Abs(segments[3].Length - fullWidth * 0.5) <= pixel,
            $"{chart.Orientation}: 100% stacks fill the same span with category-specific shares");

        var culture = CultureInfo.CurrentCulture;
        var labels = GetPlot(chart).Children.OfType<TextBlock>().Select(label => label.Text).ToArray();
        var description = AutomationProperties.GetName(GetChartBars(chart)[0]);
        Assert(
            labels.Contains(0d.ToString("P0", culture))
            && labels.Contains(1d.ToString("P0", culture))
            && description.EndsWith($"30 ({0.6.ToString("P1", culture)})", StringComparison.Ordinal),
            $"{chart.Orientation}: 100% axis uses percentages and inspection retains raw values");
    }

    private static void VerifyPercentStackEdgeCases(BarChart chart)
    {
        var originalData = chart.Data;
        var expectedSpan = GetStackSpans(chart)[2].End - GetStackSpans(chart)[0].Start;
        chart.Minimum = -20;
        chart.Maximum = 200;
        chart.Data = new BarChartData(
            ["Large", "Empty", "Mixed"], [
                new BarChartSeries("One", [double.MaxValue, 0, -100]),
                new BarChartSeries("Two", [double.MaxValue, null, 3]),
                new BarChartSeries("Three", [null, -1, 1]),
            ]);
        var segments = GetStackSpans(chart);
        var pixel = 1 / (chart.XamlRoot?.RasterizationScale ?? 1);
        Assert(
            segments.Length == 4
            && Math.Abs(segments[0].Length - expectedSpan / 2) <= pixel
            && Math.Abs(segments[0].Length - segments[1].Length) <= pixel + 0.0001
            && Math.Abs(segments[2].Length - expectedSpan * 0.75) <= pixel
            && Math.Abs(segments[3].Length - expectedSpan * 0.25) <= pixel
            && Near(segments[3].End, segments[1].End),
            "100% stacks handle huge values, empty categories, and mixed input on a fixed percentage axis");
        chart.Minimum = double.NaN;
        chart.Maximum = double.NaN;
        chart.Data = originalData;
    }

    private static StackSpan[] GetStackSpans(BarChart chart)
    {
        return GetChartBars(chart).Select(bar => chart.Orientation == Orientation.Horizontal
            ? new StackSpan(Canvas.GetLeft(bar), Canvas.GetLeft(bar) + bar.Width, Canvas.GetTop(bar))
            : new StackSpan(-Canvas.GetTop(bar) - bar.Height, -Canvas.GetTop(bar), Canvas.GetLeft(bar))).ToArray();
    }

    private static void VerifyStackedBarStyle(Control[] controls, BarChart chart)
    {
        var gap = controls.OfType<Slider>().Single(item => item.Name == "PercentGapSlider");
        var radius = controls.OfType<Slider>().Single(item => item.Name == "PercentRadiusSlider");
        var rounding = controls.OfType<ComboBox>().Single(item => item.Name == "PercentRoundingBox");
        var original = chart.Data;
        var originalRadius = radius.Value;
        chart.Data = new BarChartData(["Mix"], [new("Main", [60]), new("Small", [2]), new("Rest", [38])]);
        var flat = GetStackSpans(chart);
        gap.Value = 12;
        radius.Value = 16;
        var rounded = GetStackSpans(chart);
        var small = GetChartBars(chart)[1];
        var pixel = 1 / (chart.XamlRoot?.RasterizationScale ?? 1);
        var smallGap = rounded[1].Start - rounded[0].End;
        Assert(
            rounded.Length == 3
            && Near(flat[0].Start, rounded[0].Start)
            && Near(flat[^1].End, rounded[^1].End)
            && smallGap > 0
            && smallGap < 12
            && small.Height >= pixel - 0.001
            && small.CornerRadius.Equals(new CornerRadius(0)),
            "Spacing a short interior segment preserves its square joins and the full stack span");

        rounding.SelectedIndex = 1;
        small = GetChartBars(chart)[1];
        Assert(
            chart.SegmentRounding == BarChartSegmentRounding.AllCorners && small.CornerRadius.Equals(new CornerRadius(small.Height / 2)),
            "Every segment rounding clamps the radius to the size of a narrow segment");
        Assert(
            GetChartBars(chart)[0].CornerRadius is { TopLeft: > 0, TopRight: > 0, BottomLeft: 0, BottomRight: 0 },
            "Every segment rounding keeps the first segment flush with the visible baseline");
        rounding.SelectedIndex = 0;
        gap.Value = 0;
        radius.Value = 0;
        Assert(GetChartBars(chart).All(bar => bar.CornerRadius.Equals(new CornerRadius(0))), "A zero radius squares all stack corners");
        radius.Value = originalRadius;
        chart.Data = new BarChartData(["Mix"], [new("Missing", [null]), new("Main", [100]), new("Empty", [0])]);
        Assert(
            GetChartBars(chart).Single().CornerRadius.Equals(new CornerRadius(originalRadius, originalRadius, 0, 0)),
            "A lone visible segment rounds its tip and keeps the visible baseline edge square");
        var dashed = new ChartPen { DashStyle = ChartDashStyle.Dashed, Thickness = 3 };
        var lone = chart.Data;
        radius.Value = 8;
        chart.Data = new BarChartData(
            ["Mix"], [new("Main", [100]) { Appearance = new() { FillMode = ChartFillMode.OutlineOnly, OutlinePen = dashed } }]);
        chart.SelectionEffect |= ChartSelectionEffect.Outline;
        ChartSelection.SetOutlinePen(chart, dashed with { Thickness = 2, DashStyle = ChartDashStyle.Dotted });
        ChartSelection.SetSelectedIndex(chart, 0);
        var bar = GetChartBars(chart).Single();
        var ring = GetPlot(chart).Children.OfType<Canvas>().SelectMany(canvas => canvas.Children.OfType<Border>()).Single();
        Assert(
            bar.Child is ChartPath { StrokeThickness: 3, Data: PathGeometry edge }
            && edge.Figures.Single().Segments.OfType<ArcSegment>().Select(arc => arc.Size.Width).SequenceEqual(new[] { 6.5, 6.5 })
            && Near(ring.Width, bar.Width - 6)
            && Near(ring.Height, bar.Height - 6)
            && ring.Child is ChartPath { StrokeThickness: 2, StrokeDashCap: PenLineCap.Round, Data: PathGeometry inside }
            && inside.Figures.Single().Segments.OfType<ArcSegment>().Select(arc => arc.Size.Width).SequenceEqual(new[] { 4d, 4d }),
            "A hollow dashed bar rounds only its tip and insets the dotted selection by the full border width");
        ChartSelection.Clear(chart);
        ChartSelection.SetOutlinePen(chart, null);
        chart.SelectionEffect &= ~ChartSelectionEffect.Outline;
        radius.Value = originalRadius;
        chart.Data = lone;
        ChartAxisAppearance.SetPresentation(chart, ChartAxisPresentation.Hidden);
        Assert(
            GetChartBars(chart).Single().CornerRadius.Equals(new CornerRadius(originalRadius)),
            "Hiding the axes lets the lone segment round both ends");
        ChartAxisAppearance.SetPresentation(chart, ChartAxisPresentation.Standard);
        chart.ValueAxis = new() { ShowAxisLine = false };
        Assert(
            GetChartBars(chart).Single().CornerRadius.Equals(new CornerRadius(originalRadius)),
            "Disabling the baseline leaves both segment ends rounded with ticks and grid lines enabled");
        chart.ClearValue(BarChart.ValueAxisProperty);
        chart.Data = original;
    }

    private static bool IsPixelAligned(double position, double pixel) =>
        Math.Abs(position / pixel - Math.Round(position / pixel)) < 0.0001;

    private readonly record struct StackSpan(double Start, double End, double CategoryPosition)
    {
        public double Length => End - Start;
    }

    private static Canvas GetPlot(BarChart chart) =>
        Descendants(chart).OfType<Canvas>().Single(canvas => canvas.Name == "PART_Plot");

    private static Border[] GetChartBars(BarChart chart) => GetPlot(chart).Children.OfType<Border>().ToArray();

    private static void VerifyHorizontalMeterLayout(VerticalUsageBar meter)
    {
        var host = Descendants(meter).OfType<Canvas>().Single(canvas => canvas.Name == "PART_IndicatorHost");
        var first = (FrameworkElement)host.Children[0];
        var second = (FrameworkElement)host.Children[1];
        var width = host.ActualWidth;
        var height = host.ActualHeight;
        var pixel = 1 / (meter.XamlRoot?.RasterizationScale ?? 1);
        Assert(
            meter.ActualHeight < 96
            && width > 0
            && height > 0
            && Near(Canvas.GetLeft(first), 0)
            && Math.Abs(first.Width - width * 64 / 256) <= pixel
            && Near(Canvas.GetLeft(second), first.Width)
            && Math.Abs(second.Width - width * 96 / 256) <= pixel
            && Near(second.Height, height)
            && meter.Value == 160, "Gallery horizontal stacked meter preserves order, unfilled capacity, and the headline value");
        Assert(
            FillCorners(0).Equals(new CornerRadius(5, 0, 0, 5)) && FillCorners(1).Equals(new CornerRadius(0, 5, 5, 0)),
            "Horizontal stacked meter rounds the exposed ends and keeps the join square");

        meter.Orientation = Orientation.Vertical;
        first = (FrameworkElement)host.Children[0];
        second = (FrameworkElement)host.Children[1];
        Assert(
            Near(Canvas.GetTop(first) + first.Height, height)
            && Near(Canvas.GetTop(second) + second.Height, Canvas.GetTop(first))
            && Near(second.Width, width), "Changing meter orientation relays out the same stack from the bottom");
        var bottomRadius = Math.Min(5, Math.Min(first.Width, first.Height) / 2);
        var topRadius = Math.Min(5, Math.Min(second.Width, second.Height) / 2);
        Assert(
            bottomRadius > 0
            && topRadius > 0
            && FillCorners(0).Equals(new CornerRadius(0, 0, bottomRadius, bottomRadius))
            && FillCorners(1).Equals(new CornerRadius(topRadius, topRadius, 0, 0)),
            "Vertical stacked meter rounds the exposed ends and keeps the join square");
        meter.Orientation = Orientation.Horizontal;

        var duration = meter.TransitionDuration;
        var allows = typeof(ChartMotion).GetMethod("AllowsAnimations", BindingFlags.Static | BindingFlags.NonPublic)!;
        bool Animations(bool system) => (bool)allows.Invoke(null, [meter, system])!;
        Assert(
            meter.AnimationMode == ChartAnimationMode.System && !Animations(false) && Animations(true),
            "Default motion follows both Windows preferences");
        meter.AnimationMode = ChartAnimationMode.Always;
        meter.TransitionDuration = TimeSpan.FromSeconds(5);
        meter.SetValues(0, 96);
        Assert(
            Animations(false) && ((FrameworkElement)host.Children[0]).Visibility == Visibility.Visible,
            "Always allows a transition even with system motion disabled");
        ChartMotion.SetMode(meter, ChartAnimationMode.Never);
        Assert(
            meter.AnimationMode == ChartAnimationMode.Never
            && !Animations(true)
            && ((FrameworkElement)host.Children[0]).Visibility == Visibility.Collapsed, "Never finishes an active transition immediately");
        meter.AnimationMode = ChartAnimationMode.Always;
        meter.TransitionDuration = TimeSpan.Zero;
        meter.SetValues(64, 96);
        meter.SetValues(0, 96);
        meter.ClearValue(VerticalUsageBar.AnimationModeProperty);
        Assert(ChartMotion.GetMode(meter) == ChartAnimationMode.System, "Clearing the instance motion setting restores System");
        Assert(
            ((FrameworkElement)host.Children[0]).Visibility == Visibility.Collapsed && FillCorners(1).Equals(new CornerRadius(5)),
            "A zero contribution leaves both ends of the visible segment rounded");
        meter.SetValues(64, 96);
        meter.TransitionDuration = duration;

        CornerRadius FillCorners(int index) => ((Border)((Grid)host.Children[index]).Children[0]).CornerRadius;
    }

    private static async Task VerifyCompactSegmentedMeterAsync(Control[] controls)
    {
        var meter = controls.OfType<VerticalUsageBar>().Single(bar => bar.Name == "CompactStorageMeter");
        var queue = controls.OfType<VerticalUsageBar>().Single(bar => bar.Name == "CompactQueueMeter");
        var gridPicker = controls.OfType<ComboBox>().Single(box => box.Name == "GridBox");
        var motionPicker = controls.OfType<ComboBox>().Single(box => box.Name == "AnimationBox");
        var single = controls.OfType<VerticalUsageBar>().Single(bar => bar.Name == "SingleBar");
        gridPicker.SelectedIndex = (int)ChartGridLineVisibility.Collapsed;
        motionPicker.SelectedIndex = (int)ChartAnimationMode.Always;
        Assert(
            single.GridLineVisibility == ChartGridLineVisibility.Collapsed && single.AnimationMode == ChartAnimationMode.Always,
            "The single meter sidebar controls grid visibility and motion independently");
        gridPicker.SelectedIndex = (int)ChartGridLineVisibility.Auto;
        motionPicker.SelectedIndex = (int)ChartAnimationMode.System;
        var frame = Part<Border>(meter, "PART_TrackFrame");
        var queueFrame = Part<Border>(queue, "PART_TrackFrame");
        var inactive = Part<Border>(meter, "PART_InactiveSegment");
        var queueInactive = Part<Border>(queue, "PART_InactiveSegment");
        var standardMeter = controls.OfType<VerticalUsageBar>().Single(bar => bar.Name == "StackedBar");
        var standardBackground = ((SolidColorBrush)Part<Border>(standardMeter, "PART_TrackFrame").Background).Color;
        var compactBackground = ((SolidColorBrush)inactive.Background).Color;
        var host = Part<Canvas>(meter, "PART_IndicatorHost");
        var queueHost = Part<Canvas>(queue, "PART_IndicatorHost");
        var legend = Part<ContentControl>(meter, "PART_Legend");
        var segments = host.Children.OfType<Grid>().ToArray();
        var first = segments[0];
        var second = segments[1];
        var last = segments[^1];
        var pixel = 1 / (meter.XamlRoot?.RasterizationScale ?? 1);

        var highContrast = new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast;
        var tint = meter.ActualTheme == ElementTheme.Dark ? byte.MaxValue : byte.MinValue;
        Assert(
            highContrast ? compactBackground.A == byte.MaxValue : compactBackground == Color.FromArgb(51, tint, tint, tint),
            "Unused capacity uses a twenty-percent neutral tint or an opaque system contrast brush");
        Assert(
            segments.Length == 3
            && Near(host.ActualHeight, 8)
            && Near(queueHost.ActualWidth, 8)
            && first.Children is [Border { Opacity: 1 }]
            && Part<Canvas>(meter, "PART_Grid").Children.Count == 0, "Both compact orientations render an eight-DIP solid track");
        Assert(
            frame.CornerRadius.Equals(new CornerRadius(4)) && queueFrame.CornerRadius.Equals(new CornerRadius(4)),
            "Slim compact tracks keep semicircular ends in both orientations");
        Assert(
            Near(Canvas.GetLeft(first), 0)
            && Near(Canvas.GetLeft(second) - first.Width, 2)
            && Math.Abs(Canvas.GetLeft(last) + last.Width - host.ActualWidth * 164 / 256) <= pixel
            && meter.Value == 164, "Compact gaps leave the total endpoint and headline value in place");
        var queueLast = queueHost.Children.OfType<Grid>().Last();
        Assert(
            frame.Background is SolidColorBrush { Color.A: 0 }
            && inactive.Visibility == Visibility.Visible
            && Near(Canvas.GetLeft(inactive) - Canvas.GetLeft(last) - last.Width, meter.SegmentGap)
            && Near(Canvas.GetLeft(inactive) + inactive.Width, host.ActualWidth)
            && queueInactive.Visibility == Visibility.Visible
            && Near(Canvas.GetTop(queueInactive), 0)
            && Near(Canvas.GetTop(queueLast) - queueInactive.Height, queue.SegmentGap),
            "Inactive compact capacity sits beyond a transparent gap at the end of either orientation");

        var originalQueueGap = queue.SegmentGap;
        queue.SegmentGap = 3.25 * pixel;
        var queueSegments = queueHost.Children.OfType<Grid>().Reverse().ToArray();
        // Wait for the new dependency property values to reach the arranged segment bounds.
        await WaitForAsync(() => Math.Abs(queueInactive.ActualHeight - queueInactive.Height) < 0.001
                                 && queueSegments.All(segment => Math.Abs(segment.ActualHeight - segment.Height) < 0.001
                                                                 && Math.Abs(
                                                                     segment.TransformToVisual(queueHost).TransformPoint(default).Y
                                                                     - Canvas.GetTop(segment))
                                                                 < 0.001));
        var verticalGaps = MeasureVerticalGaps();
        Assert(
            verticalGaps.All(edges =>
                Math.Abs(edges.End / pixel - Math.Round(edges.End / pixel)) < 0.001
                && Math.Abs((edges.End - edges.Start) / pixel - 3) < 0.001),
            "Fractional gap requests align all vertical separator edges to physical pixels");
        var (queueBitmap, queuePixels) = await CaptureFrameAsync(queueFrame);
        foreach (var separator in verticalGaps)
        {
            var row = (int)Math.Round(separator.Start / pixel);
            var alpha = string.Join(", ", Enumerable.Range(row - 2, 6).Select(QueueAlphaAt));
            Assert(
                IsSharpGap(separator),
                $"The vertical meter renders three clear pixels per gap with crisp edges (row {row}, alpha {alpha})");
        }

        var originalQueueData = queue.Data!;
        var queueDuration = queue.TransitionDuration;
        queue.TransitionDuration = TimeSpan.Zero;
        var shortContribution = 4 * pixel / queueHost.ActualHeight * (queue.Maximum - queue.Minimum);
        queue.Data = new VerticalUsageBarData(
            originalQueueData.Series.ToArray(), [originalQueueData.Values[0], shortContribution, originalQueueData.Values[2]]);
        Assert(ReferenceEquals(queueSegments[1], queueHost.Children[1]), "Updating meter values reuses the segment visuals");
        Assert(
            queueSegments[1].Visibility == Visibility.Visible
            && MeasureVerticalGaps().All(edges => Math.Abs((edges.End - edges.Start) / pixel - 2) < 0.001),
            "A short middle segment reduces every vertical gap to the same width");
        queue.Data = originalQueueData;
        queue.TransitionDuration = queueDuration;
        queue.SegmentGap = originalQueueGap;

        var items = (Panel)legend.Content;
        Assert(
            legend.Visibility == Visibility.Visible
            && Grid.GetRow(legend) == 0
            && items.Children.Count == 3
            && Labels().Any(label => label.Text == "72 GB")
            && ReferenceEquals(LegendRows(items).First().Children.OfType<Ellipse>().Single().Fill, meter.Data!.Series[0].IndicatorBrush),
            "The built-in legend shows matching swatches and formatted contributions");
        var thickness = controls.OfType<Slider>().Single(item => item.Name == "ThicknessSlider");
        ChartPalette.SetFillMode(meter, ChartFillMode.OutlineOnly);
        ChartPalette.SetFillMode(queue, ChartFillMode.OutlineOnly);
        if (highContrast)
        {
            Assert(first.Children[0] is Border { Background: not null, BorderBrush: null }, "High contrast keeps a solid compact meter");
        }
        else
        {
            await VerifyHollowCapAsync(frame, false);
            await VerifyHollowCapAsync(queueFrame, true);
        }

        ChartPalette.SetFillMode(queue, ChartFillMode.Filled);
        thickness.Value = 30;
        await WaitForAsync(() => Near(host.ActualHeight, 30));
        Assert(frame.CornerRadius.Equals(meter.CornerRadius), "The thick track retains its configured corner radius");
        if (!highContrast)
        {
            await VerifyHollowCapAsync(frame, false);
            Assert(
                ((Border)first.Children[0]).CornerRadius.Equals(new CornerRadius(8, 0, 0, 8))
                && ((Border)second.Children[0]).CornerRadius.Equals(new CornerRadius(0)), "Only the outside end follows the track clip");
            ChartPalette.SetAppearance(
                meter, new ChartAppearance { OutlinePen = new ChartPen { DashStyle = ChartDashStyle.Dashed, Thickness = 2 } });
            Assert(
                first.Children[0] is Border { CornerRadius.TopLeft: 8, Child: ChartPath { Data: PathGeometry edge } }
                && edge.Figures.Single().Segments.OfType<ArcSegment>().Select(arc => arc.Size.Width).SequenceEqual(new[] { 7d, 7d }),
                "Dashed meter borders follow both track-facing corners without a selection");
            ChartPalette.SetAppearance(meter, null);
        }

        ChartPalette.SetFillMode(meter, ChartFillMode.Filled);
        Assert(((Border)first.Children[0]).CornerRadius.Equals(new CornerRadius(0)), "The normal compact fill returns after outlining");
        thickness.Value = 12;
        await WaitForAsync(() => Near(host.ActualHeight, 12));
        Assert(frame.CornerRadius.Equals(new CornerRadius(6)), "Changing track thickness updates the cap radius");
        var gap = controls.OfType<Slider>().Single(item => item.Name == "GapSlider");
        gap.Value = 5;
        await WaitForAsync(() => Near(Canvas.GetLeft(second) - first.Width, 5));
        Assert(
            ReferenceEquals(first, host.Children[0]) && ReferenceEquals(second, host.Children[1]),
            "The bound gap and thickness update the existing segment visuals");

        var highlight = Part<Border>(meter, "PART_SegmentHighlight");
        var popup = Part<Popup>(meter, "PART_Inspector");
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var inspector = typeof(VerticalUsageBar).GetField("_inspector", flags)!.GetValue(meter)!;
        var inspectPointer = inspector.GetType().GetMethod("InspectPointer", flags)!;
        ChartInspection.SetIsEnabled(meter, false);
        ChartInspection.SetIsEnabled(meter, true);
        ChartInspection.SetHoverDelay(meter, TimeSpan.FromSeconds(1));
        Hover(first.Width / 2);
        Assert(
            highlight.Visibility == Visibility.Visible && !popup.IsOpen && Near(highlight.Width, first.Width),
            "Hover highlights the current segment immediately, even with an inspector delay");
        Hover(Canvas.GetLeft(second) + second.Width / 2);
        Assert(
            Near(Canvas.GetLeft(highlight), Canvas.GetLeft(second)) && Near(highlight.Width, second.Width),
            "The same highlight follows the pointer to the next segment");
        Hover(first.Width + 2);
        Assert(highlight.Visibility == Visibility.Collapsed, "A gap between segments has no highlight");
        Hover(Canvas.GetLeft(second) + second.Width / 2);
        Hover(host.ActualWidth - 1);
        Assert(highlight.Visibility == Visibility.Collapsed, "Remaining capacity has no highlight");
        meter.ClearValue(ChartInspection.HoverDelayProperty);

        var placement = controls.OfType<ComboBox>().Single(item => item.Name == "LegendPlacementBox");
        placement.SelectedIndex = (int)ChartLegendPlacement.Start;
        await WaitForAsync(() => Grid.GetColumn(legend) == 0 && Grid.GetRow(legend) == 1);
        Assert(
            meter.LegendPlacement == ChartLegendPlacement.Start && ChartLegend.GetPlacement(meter) == ChartLegendPlacement.Start,
            "Start places a horizontal meter legend beside the plot");
        placement.SelectedIndex = (int)ChartLegendPlacement.End;
        await WaitForAsync(() => Grid.GetColumn(legend) == 2);
        placement.SelectedIndex = (int)ChartLegendPlacement.Auto;
        await WaitForAsync(() => Grid.GetColumn(legend) == 1 && Grid.GetRow(legend) == 2);
        Assert(
            meter.LegendPlacement == ChartLegendPlacement.Auto
            && queue.LegendPlacement == ChartLegendPlacement.Auto
            && Grid.GetColumn(Part<ContentControl>(queue, "PART_Legend")) == 2,
            "Automatic legends go below horizontal meters and beside vertical meters");
        placement.SelectedIndex = (int)ChartLegendPlacement.Bottom;
        var options = controls.OfType<ChartSampleOptions>().Single(panel => panel.Target == meter);
        var motion = (ComboBox)options.FindName("AnimationModeBox");
        motion.SelectedIndex = (int)ChartAnimationMode.Never;
        Assert(meter.AnimationMode == ChartAnimationMode.Never, "The Gallery motion picker sets the range control policy");
        motion.SelectedIndex = (int)ChartAnimationMode.System;
        var hoverEffect = (ComboBox)options.FindName("LegendHoverEffectBox");
        hoverEffect.SelectedIndex = (int)ChartHighlightEffect.Emphasize;
        Assert(
            meter.LegendHoverEffect == ChartHighlightEffect.Emphasize && meter.HoverEffect == ChartHighlightEffect.None,
            "The Gallery legend effect picker is independent of plot hover");
        hoverEffect.SelectedIndex = (int)ChartHighlightEffect.None;
        ((ComboBox)options.FindName("LegendLayoutBox")).SelectedIndex = (int)ChartLegendLayout.Vertical;
        await WaitForAsync(() => Grid.GetRow(legend) == 2 && items.Children[1].TransformToVisual(items).TransformPoint(new Point()).Y > 0);
        Assert(
            ChartLegend.GetLayout(meter) == ChartLegendLayout.Vertical,
            "Legend layout and placement update independently of the meter direction");
        ((ComboBox)options.FindName("LegendValueBox")).SelectedIndex = (int)ChartLegendValueMode.Hidden;
        await WaitForAsync(() => ChartLegend.GetValueMode(meter) == ChartLegendValueMode.Hidden);
        Assert(
            Labels().Count(label => label.Visibility == Visibility.Visible) == 3, "Legend values can be hidden while keeping series names");
        var example = controls.OfType<ExampleCard>().Single(card => card.Name == "SegmentedExample");
        var surface = (Border)example.FindName("AlternateThemeSurface");
        var alternateTheme = meter.ActualTheme == ElementTheme.Light ? ElementTheme.Dark : ElementTheme.Light;
        example.SetPreviewTheme(alternateTheme);
        Assert(
            meter.ActualTheme == alternateTheme
            && surface.Visibility == Visibility.Visible
            && surface.Background is SolidColorBrush { Color.A: 255 }
            && Labels().All(label => ReferenceEquals(label.Foreground, meter.Foreground)),
            "The alternate preview supplies a solid themed surface and updates its legend text");
        example.SetPreviewTheme(ElementTheme.Default);
        Assert(surface.Visibility == Visibility.Collapsed, "The inherited preview uses the gallery card surface");
        ((ToggleSwitch)options.FindName("LegendSwitch")).IsOn = false;
        await WaitForAsync(() => !meter.ShowLegend);
        Assert(legend.Visibility == Visibility.Collapsed, "Hiding the legend releases its layout space");
        meter.CornerRadius = new CornerRadius(2);
        Assert(frame.CornerRadius.Equals(new CornerRadius(2)), "Compact tracks honor a smaller custom radius");
        meter.ClearValue(Control.CornerRadiusProperty);
        var customBackground = new SolidColorBrush(Microsoft.UI.Colors.Coral);
        meter.Background = customBackground;
        Assert(ReferenceEquals(inactive.Background, customBackground), "The inactive compact segment honors an explicit background");

        var originalData = meter.Data!;
        var series = originalData.Series.ToArray();
        var duration = meter.TransitionDuration;
        meter.TransitionDuration = TimeSpan.Zero;
        var used = meter.Maximum * (1 - 2 * pixel / host.ActualWidth);
        meter.Data = new VerticalUsageBarData(series, [72, 64, used - 136]);
        segments = host.Children.OfType<Grid>().ToArray();
        first = segments[0];
        second = segments[1];
        last = segments[^1];
        var gapStart = Canvas.GetLeft(first) + first.Width;
        var gapCenter = (gapStart + Canvas.GetLeft(second)) / 2;
        var firstGapPixels = (Canvas.GetLeft(second) - gapStart) / pixel;
        var secondGapPixels = (Canvas.GetLeft(last) - Canvas.GetLeft(second) - second.Width) / pixel;
        var endGapPixels = (Canvas.GetLeft(inactive) - Canvas.GetLeft(last) - last.Width) / pixel;
        Assert(
            inactive.Visibility == Visibility.Visible
            && inactive.Width >= pixel - 0.001
            && inactive.Width < 2 * pixel + 0.001
            && Math.Abs(endGapPixels - Math.Round(endGapPixels)) < 0.001
            && Math.Abs(firstGapPixels - endGapPixels) < 0.001
            && Math.Abs(secondGapPixels - endGapPixels) < 0.001
            && inactive.Width < frame.CornerRadius.TopRight
            && Near(Canvas.GetLeft(inactive) + inactive.Width, host.ActualWidth),
            "A near-full compact meter keeps at least one pixel of inactive capacity and equal whole-pixel gaps");
        var (bitmap, pixels) = await CaptureFrameAsync(frame);
        var gapColumn = (int)(gapCenter * bitmap.PixelWidth / frame.ActualWidth);
        var lastColumn = bitmap.PixelWidth - 1;
        var middleRow = bitmap.PixelHeight / 2;
        Assert(
            (endGapPixels < 0.5 || AlphaAt(gapColumn, middleRow) == 0) && AlphaAt(lastColumn, middleRow) > 0 && AlphaAt(lastColumn, 0) == 0,
            "The thin inactive segment follows the rounded cap and any remaining gap stays clear");

        meter.Data = new VerticalUsageBarData(series, [72, 64, meter.Maximum - 136]);
        Assert(inactive.Visibility == Visibility.Collapsed, "A full compact meter has no inactive segment");
        if (!highContrast)
        {
            ChartPalette.SetFillMode(meter, ChartFillMode.OutlineOnly);
            Assert(
                ((Border)last.Children[0]).CornerRadius.Equals(new CornerRadius(0, 6, 6, 0)),
                "A full meter closes the far end of the outline");
            meter.CornerRadius = new CornerRadius(2, 3, 4, 5);
            Assert(
                ((Border)first.Children[0]).CornerRadius.Equals(new CornerRadius(2, 0, 0, 5))
                && ((Border)last.Children[0]).CornerRadius.Equals(new CornerRadius(0, 3, 4, 0)),
                "Outlined caps follow live changes to each corner");
            meter.ClearValue(Control.CornerRadiusProperty);
            ChartPalette.SetFillMode(meter, ChartFillMode.Filled);
        }

        meter.Data = new VerticalUsageBarData(series, [0, 0, 0]);
        Assert(
            inactive.Visibility == Visibility.Visible && Near(Canvas.GetLeft(inactive), 0) && Near(inactive.Width, host.ActualWidth),
            "An empty compact meter uses the whole track for inactive capacity");
        meter.Data = originalData;
        meter.TransitionDuration = duration;

        meter.Presentation = UsageBarPresentation.Standard;
        Assert(frame.CornerRadius.Equals(meter.CornerRadius), "Standard tracks use the configured corner radius");
        Assert(
            inactive.Visibility == Visibility.Collapsed && ReferenceEquals(frame.Background, customBackground),
            "Switching to standard presentation returns the explicit background to the track");
        meter.ClearValue(Control.BackgroundProperty);
        Assert(((SolidColorBrush)frame.Background).Color == standardBackground, "Clearing the background restores the standard track fill");

        var template = meter.Template;
        var replacements = (ResourceDictionary)Microsoft.UI.Xaml.Markup.XamlReader.Load(
            """
            <ResourceDictionary
                xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                xmlns:charts="using:JPSoftworks.DesktopToolkit.Charts">
                <ControlTemplate x:Key="TrackOnly" TargetType="charts:VerticalUsageBar">
                    <Grid x:Name="PART_MeterRoot">
                        <Border x:Name="PART_TrackFrame">
                            <Grid x:Name="PART_Track">
                                <Canvas x:Name="PART_IndicatorHost" />
                            </Grid>
                        </Border>
                    </Grid>
                </ControlTemplate>
            </ResourceDictionary>
            """);
        meter.Template = (ControlTemplate)replacements["TrackOnly"];
        meter.Presentation = UsageBarPresentation.Compact;
        meter.CornerRadius = new CornerRadius(16);
        meter.ApplyTemplate();
        meter.UpdateLayout();
        var replacement = Part<Border>(meter, "PART_TrackFrame");
        Assert(
            Near(replacement.ActualHeight, 12) && replacement.CornerRadius.Equals(new CornerRadius(6)),
            "A replacement track frame supports custom thickness and compact caps");
        thickness.Value = 18;
        await WaitForAsync(() => Near(replacement.ActualHeight, 18));
        var expectedRadius = replacement.ActualHeight / 2;
        Assert(
            replacement.Height == 18
            && Near(replacement.CornerRadius.TopLeft, expectedRadius)
            && Near(replacement.CornerRadius.BottomRight, expectedRadius),
            $"The replacement track responds to bound thickness changes (height {replacement.ActualHeight}, radius {replacement.CornerRadius.TopLeft})");
        thickness.Value = 12;
        meter.Template = template;
        meter.ClearValue(Control.CornerRadiusProperty);

        void Hover(double x) => inspectPointer.Invoke(inspector, [new Point(x, host.ActualHeight / 2), false]);
        IEnumerable<TextBlock> Labels() => LegendRows(items).SelectMany(row => row.Children.OfType<TextBlock>());
        byte AlphaAt(int x, int y) => pixels[(y * bitmap.PixelWidth + x) * 4 + 3];

        (double Start, double End)[] MeasureVerticalGaps() =>
        [
            (queueInactive.Height, Canvas.GetTop(queueSegments[0])),
            (Canvas.GetTop(queueSegments[0]) + queueSegments[0].Height, Canvas.GetTop(queueSegments[1])),
            (Canvas.GetTop(queueSegments[1]) + queueSegments[1].Height, Canvas.GetTop(queueSegments[2])),
        ];

        bool IsSharpGap((double Start, double End) edges)
        {
            var firstClearRow = (int)Math.Round(edges.Start / pixel);
            var firstSolidRow = (int)Math.Round(edges.End / pixel);
            return Enumerable.Range(firstClearRow, 3).All(row => QueueAlphaAt(row) == 0)
                   && QueueAlphaAt(firstSolidRow) == byte.MaxValue
                   && QueueAlphaAt(firstClearRow - 1) > 0
                   && QueueAlphaAt(firstClearRow - 1) == QueueAlphaAt(firstClearRow - 2);
        }

        byte QueueAlphaAt(int row) => queuePixels[(row * queueBitmap.PixelWidth + queueBitmap.PixelWidth / 2) * 4 + 3];

        static async Task VerifyHollowCapAsync(Border target, bool vertical)
        {
            var (image, buffer) = await CaptureFrameAsync(target);
            var radius = Math.Min(target.CornerRadius.BottomLeft, Math.Min(target.ActualWidth, target.ActualHeight) / 2);
            var inset = radius - (radius - 0.5) / Math.Sqrt(2);
            var scaleX = image.PixelWidth / target.ActualWidth;
            var scaleY = image.PixelHeight / target.ActualHeight;
            var x = (int)(inset * scaleX);
            var y = (int)(inset * scaleY);
            var bottom = image.PixelHeight - 1 - y;
            var centerX = vertical ? image.PixelWidth / 2 : (int)(radius * scaleX);
            var centerY = vertical ? image.PixelHeight - 1 - (int)(radius * scaleY) : image.PixelHeight / 2;
            Assert(
                HasArc(x, bottom) && (vertical ? HasArc(image.PixelWidth - 1 - x, bottom) : HasArc(x, y)) && Alpha(centerX, centerY) == 0,
                $"Both arcs of the {radius}-DIP hollow cap follow the track clip and leave an empty center (vertical={vertical})");

            // The anti-aliased stroke can land on either side of the projected diagonal.
            bool HasArc(int px, int py)
            {
                var edgeX = Math.Max(1, (int)scaleX);
                var edgeY = Math.Max(1, (int)scaleY);
                for (var row = Math.Max(edgeY, py - 1); row <= Math.Min(image.PixelHeight - 1 - edgeY, py + 1); row++)
                {
                    for (var column = Math.Max(edgeX, px - 1); column <= Math.Min(image.PixelWidth - 1 - edgeX, px + 1); column++)
                    {
                        if (Alpha(column, row) > 0)
                        {
                            return true;
                        }
                    }
                }

                return false;
            }

            byte Alpha(int px, int py) => buffer[(py * image.PixelWidth + px) * 4 + 3];
        }

        static async Task<(RenderTargetBitmap Bitmap, byte[] Pixels)> CaptureFrameAsync(FrameworkElement target)
        {
            target.UpdateLayout();
            var image = new RenderTargetBitmap();
            await image.RenderAsync(target);
            var buffer = await image.GetPixelsAsync();
            var imagePixels = new byte[buffer.Length];
            using var reader = DataReader.FromBuffer(buffer);
            reader.ReadBytes(imagePixels);
            return (image, imagePixels);
        }

        static T Part<T>(Control chart, string name)
            where T : FrameworkElement =>
            Descendants(chart).OfType<T>().Single(element => element.Name == name);
    }

    private static DataTemplate CreateInspectorTemplate() =>
        (DataTemplate)Microsoft.UI.Xaml.Markup.XamlReader.Load(
            """
            <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                <TextBlock Text="{Binding Text}" />
            </DataTemplate>
            """);

    private static bool Near(double first, double second) => Math.Abs(first - second) < 0.5;

    private static async Task VerifyLiveGraphLegendsAsync(Page page)
    {
        var liveLegend = (ChartLegendView)page.FindName("LiveLegend");
        var edgeLegend = (ChartLegendView)page.FindName("EdgeLegend");
        var liveGraph = (LiveAreaGraph)page.FindName("Graph");
        var edgeGraph = (LiveAreaGraph)page.FindName("EdgeGraph");
        var liveEntries = VerifySwatches(liveLegend, liveGraph);
        VerifySwatches(edgeLegend, edgeGraph);
        var reading = (TextBlock)liveEntries[0].Children[2];
        var firstValue = reading.Text;
        await WaitForAsync(() => reading.Text != firstValue);
        Assert(reading.Text.EndsWith('%'), "Live legend percentages update alongside their swatches");

        liveLegend.Width = Math.Ceiling(liveEntries.Max(entry => entry.ActualWidth)) + 8;
        await WaitForAsync(() =>
            Near(liveLegend.ActualWidth, liveLegend.Width)
            && liveEntries[1].TransformToVisual(liveEntries[0]).TransformPoint(default).Y > 1);
        Assert(liveEntries.All(entry => entry.ActualWidth <= liveLegend.Width + 1), "Narrow live legends wrap whole series entries");
        liveLegend.ClearValue(FrameworkElement.WidthProperty);

        var probe = new LiveAreaGraph { TooltipValueFormat = "0.0", TooltipValueSuffix = "%" };
        var color = Microsoft.UI.Colors.Blue;
        probe.AddSeries("Load", color, color);
        ChartLegend.SetValueMode(probe, ChartLegendValueMode.Value);
        await Task.Run(() => probe.AppendSample(25.5));
        edgeLegend.Chart = probe;
        try
        {
            var panel = GetPanel(edgeLegend);
            TextBlock Value() => (TextBlock)((Grid)panel.Children[0]).Children[2];
            Assert(Value().Text == $"{25.5:0.0}%", "Attaching a live legend reads the latest existing sample");
            var initialRow = panel.Children[0];
            await Task.Run(() => probe.AppendSample(73.5));
            await WaitForAsync(() => Value().Text == $"{73.5:0.0}%");
            Assert(ReferenceEquals(initialRow, panel.Children[0]), "A producer thread updates the existing legend row");
            var pen = new ChartPen { Color = Microsoft.UI.Colors.Tomato, Thickness = 3, DashStyle = ChartDashStyle.DashDot };
            probe.SeriesSource = new(new LiveGraphSeries("Load", color, color) { Pen = pen });
            Assert(
                ((Grid)panel.Children[0]).Children[0] is Line { StrokeThickness: 3, Stroke: SolidColorBrush ink } line
                && ink.Color == pen.Color
                && line.StrokeDashArray.SequenceEqual(pen.DashStyle.Dashes)
                && line.StrokeDashCap == PenLineCap.Round, "The live legend follows edge pen overrides");
            var paint = ChartBrush.LinearGradient(color, Microsoft.UI.Colors.Tomato) with { EndPoint = new(1, 0) };
            probe.SeriesSource = new(new LiveGraphSeries("Load", color, color) { Pen = pen with { Brush = paint } });
            Assert(
                ((Grid)panel.Children[0]).Children[0] is Line { Stroke: LinearGradientBrush edge } && edge.EndPoint == new Point(1, 0),
                "A live gradient edge takes precedence over the pen color");
            probe.SeriesSource = new(
                new LiveGraphSeries("Load", color, color, edgeLineStyle: LiveGraphEdgeLineStyle.None)
                {
                    Fill = paint with { Opacity = 0.5 }, Appearance = new ChartAppearance { FillOpacity = 0.5 },
                });
            Assert(
                ((Grid)panel.Children[0]).Children[0] is Rectangle { Fill: LinearGradientBrush { Opacity: 0.25 } },
                "The live legend shows the resolved fill and opacity");
            var hollowSeries = new LiveGraphSeries("Load", color, color, edgeLineStyle: LiveGraphEdgeLineStyle.None)
            {
                Appearance = new ChartAppearance { FillMode = ChartFillMode.OutlineOnly, StrokeThickness = 3 },
            };
            probe.SeriesSource = new(hollowSeries);
            Assert(
                ((Grid)panel.Children[0]).Children[0] is Line,
                "A hollow live series uses a stroke even when the chart and its siblings are filled");
            probe.FillMode = ChartFillMode.OutlineOnly;
            probe.SeriesSource = new(
                new LiveGraphSeries("Load", color, color, edgeLineStyle: LiveGraphEdgeLineStyle.None)
                {
                    Appearance = new() { FillMode = ChartFillMode.Filled },
                });
            Assert(((Grid)panel.Children[0]).Children[0] is Rectangle, "A filled live series can override a hollow chart");
            probe.FillMode = ChartFillMode.Filled;
            probe.SeriesSource = new(new LiveGraphSeries("Load", color, color, edgeLineStyle: LiveGraphEdgeLineStyle.None));
            Assert(
                ((Grid)panel.Children[0]).Children[0] is Rectangle && Value().Text == $"{73.5:0.0}%",
                "Restyling a live series replaces its swatch and preserves its current value");
            ChartPalette.SetColors(probe, ChartPalette.Papaya);
            Assert(
                ((Grid)panel.Children[0]).Children[0] is Rectangle { Fill: LinearGradientBrush } && Value().Text == $"{73.5:0.0}%",
                "Live palette changes preserve the last reading and update the swatch");
            ChartPalette.SetColors(probe, null);
            Assert(
                ((Grid)panel.Children[0]).Children[0] is Rectangle { Fill: SolidColorBrush original } && original.Color == color,
                "Clearing the live palette restores the original fill");
            probe.Clear();
            await WaitForAsync(() => Value().Visibility == Visibility.Collapsed);
            Assert(panel.Children.Count == 1, "Clearing live history keeps the legend key and removes the old reading");
        }
        finally
        {
            edgeLegend.Chart = edgeGraph;
        }

        static Panel GetPanel(ChartLegendView view) =>
            (Panel)Descendants(view).OfType<ScrollViewer>().Single(scroll => scroll.Name == "PART_ScrollViewer").Content;

        static Grid[] VerifySwatches(ChartLegendView view, LiveAreaGraph graph)
        {
            var series = graph.Series;
            var entries = LegendRows(GetPanel(view)).ToArray();
            Assert(view.Chart == graph && entries.Length == series.Count, "The shared legend shows one entry per live graph series");
            for (var index = 0; index < series.Count; index++)
            {
                var item = series[index];
                var mark = entries[index].Children[0];
                var name = (TextBlock)entries[index].Children[1];
                var matches = item.EdgeLineStyle == LiveGraphEdgeLineStyle.None
                    ? mark is Rectangle { Fill: SolidColorBrush fill } && fill.Color == item.FillColor
                    : mark is Line { Stroke: SolidColorBrush stroke } line
                      && stroke.Color == item.EdgeLineColor
                      && line.StrokeThickness == item.EdgeLineThickness
                      && (line.StrokeDashArray?.Count > 0) == (item.EdgeLineStyle == LiveGraphEdgeLineStyle.Dashed);
                Assert(
                    matches && name.Text == item.Name && ((FrameworkElement)mark).ActualWidth > 0,
                    $"The {item.Name} legend swatch matches its plotted color and stroke or fill");
            }

            return entries;
        }
    }

    private static async Task VerifyInitiallyPausedGraphAsync(FrameworkElement root)
    {
        var graph = new LiveAreaGraph { Width = 300, Height = 180, BorderThickness = new Thickness(0) };
        var color = Color.FromArgb(255, 0, 120, 212);
        graph.AddSeries("Paused", color, color);
        graph.AppendSample(DateTimeOffset.UtcNow.AddSeconds(-50), 32);
        graph.AppendSample(42);
        graph.IsPaused = true;
        var draws = 0;
        var resizedDraws = 0;
        CanvasAnimatedControl? observedCanvas = null;

        void OnDraw(ICanvasAnimatedControl sender, CanvasAnimatedDrawEventArgs args)
        {
            Interlocked.Increment(ref draws);
            if (Math.Abs(sender.Size.Width - 420) < 1) Interlocked.Increment(ref resizedDraws);
        }

        graph.Loaded += (_, _) =>
        {
            observedCanvas = Descendants(graph).OfType<CanvasAnimatedControl>().Single();
            observedCanvas.Draw += OnDraw;
        };
        var container = (Grid)root;
        container.Children.Add(graph);
        try
        {
            // Do not call Invalidate here: loading a paused graph must draw on its own.
            await WaitForAsync(() => Volatile.Read(ref draws) > 0);
            Assert(true, "A graph paused before loading renders its initial frame");
            graph.Width = 420;
            await WaitForAsync(() => Volatile.Read(ref resizedDraws) > 0);
            Assert(true, "A paused graph redraws at its new size without explicit invalidation");

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var tooltip = Descendants(graph).OfType<Border>().Single(element => element.Name == "PART_Tooltip");
            var show = typeof(LiveAreaGraph).GetMethod("ShowInspection", flags)!;
            var rows = Descendants(graph).OfType<StackPanel>().Single(element => element.Name == "PART_TooltipValues");
            Assert(rows.Children.Count == 0, "Live inspector rows are lazy when no point has been inspected");
            Assert(ChartInspection.GetHoverDelay(graph) == TimeSpan.Zero, "The default live style keeps immediate pointer inspection");
            ChartInspection.SetHoverDelay(graph, TimeSpan.FromMilliseconds(100));
            typeof(LiveAreaGraph).GetField("_isPointerOver", flags)!.SetValue(graph, true);
            var preview = typeof(LiveAreaGraph).GetMethod("PreviewInspection", flags)!;
            preview.Invoke(graph, [new Point(50, 80)]);
            preview.Invoke(graph, [new Point(95, 80)]);
            Assert(tooltip.Visibility == Visibility.Collapsed, "The live graph waits for the configured hover delay");
            await WaitForAsync(() => tooltip.Visibility == Visibility.Visible && Near(Canvas.GetLeft(tooltip), 107));
            show.Invoke(graph, [162d, 118d]);
            var animationsEnabled = new Windows.UI.ViewManagement.UISettings().AnimationsEnabled;
            Assert(
                Near(Canvas.GetLeft(tooltip), animationsEnabled ? 107 : 174), "The live inspector uses the same fast position transition");
            await WaitForAsync(() => Near(Canvas.GetLeft(tooltip), 174));
            ChartInspection.SetIsEnabled(graph, false);
            Assert(tooltip.Visibility == Visibility.Collapsed, "Disabling live inspection hides its moving tooltip");
            ChartInspection.SetIsEnabled(graph, true);
            ChartInspection.SetContentTemplate(graph, CreateInspectorTemplate());
            Assert(rows.Children.Count == 0, "Setting a custom live inspector keeps it unloaded until inspection");
            show.Invoke(graph, [162d, 118d]);
            var presenter = rows.Children.OfType<ContentPresenter>().Single();
            Assert(
                presenter.Content is ChartInspectionContent
                {
                    Rows.Count: 2, Values.Count: 1, Points: [{ Kind: ChartDataPointKind.LiveSample }]
                }, "The live inspector template receives typed values and swatches");
            show.Invoke(graph, [95d, 80d]);
            Assert(ReferenceEquals(presenter, rows.Children[0]), "Moving live inspection reuses its custom presenter");
            ChartInspection.SetIsEnabled(graph, false);
            Assert(presenter.Content is null, "Hiding live inspection releases its custom content");
        }
        finally
        {
            if (observedCanvas is not null) observedCanvas.Draw -= OnDraw;
            container.Children.Remove(graph);
        }
    }

    private static async Task VerifyCompactSparklineAsync(FrameworkElement root)
    {
        var graph = new LiveAreaGraph
        {
            Width = 196,
            Height = 56,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            BorderThickness = new Thickness(0),
            IsInspectionEnabled = false,
        };
        Assert(
            graph.Presentation == LiveGraphPresentation.Standard
            && graph.AreaFillMode != ChartAreaFillMode.None
            && graph.MarkerPlacement == ChartMarkerPlacement.None, "LiveAreaGraph defaults to the standard filled presentation");
        graph.Presentation = LiveGraphPresentation.Sparkline;
        graph.AreaFillMode = ChartAreaFillMode.None;
        graph.MarkerPlacement = ChartMarkerPlacement.Last;
        var edge = Color.FromArgb(255, 0, 120, 212);
        graph.AddSeries("CPU", edge, Color.FromArgb(48, 0, 120, 212));
        graph.AppendSample(100);
        graph.IsPaused = true;

        var draws = 0;
        var drawHeight = 0d;
        CanvasAnimatedControl? canvas = null;

        void OnDraw(ICanvasAnimatedControl sender, CanvasAnimatedDrawEventArgs args)
        {
            Volatile.Write(ref drawHeight, sender.Size.Height);
            Interlocked.Increment(ref draws);
        }

        graph.Loaded += (_, _) =>
        {
            canvas = Descendants(graph).OfType<CanvasAnimatedControl>().Single();
            canvas.Draw += OnDraw;
        };
        var container = (Grid)root;
        container.Children.Add(graph);
        try
        {
            await WaitForAsync(() => Near(Volatile.Read(ref drawHeight), 56));
            Assert(
                Near(graph.ActualHeight, 56) && graph.GridMode == LiveGraphGridMode.Cross,
                "A paused sparkline draws at tile height and keeps the configured grid mode");

            var previous = Volatile.Read(ref draws);
            graph.AreaFillMode = ChartAreaFillMode.Minimum;
            await WaitForAsync(() => Volatile.Read(ref draws) > previous);
            Assert(
                graph.MarkerPlacement == ChartMarkerPlacement.Last,
                "Changing area fill redraws a paused sparkline independently of its marker");

            previous = Volatile.Read(ref draws);
            graph.MarkerPlacement = ChartMarkerPlacement.None;
            await WaitForAsync(() => Volatile.Read(ref draws) > previous);
            Assert(
                graph.AreaFillMode != ChartAreaFillMode.None,
                "Changing the marker redraws a paused sparkline independently of its area fill");

            graph.Presentation = LiveGraphPresentation.Standard;
            graph.MinHeight = 0;
            graph.Height = 90;
            await WaitForAsync(() => Near(Volatile.Read(ref drawHeight), 90));
            Assert(Near(graph.ActualHeight, 90), "Switching to the standard graph honors an explicitly sized plot");

            graph.ClearValue(FrameworkElement.HeightProperty);
            await WaitForAsync(() => Near(Volatile.Read(ref drawHeight), 180));
            Assert(Near(graph.ActualHeight, 180), "The standard template provides a default height when no height is specified");
        }
        finally
        {
            if (canvas is not null) canvas.Draw -= OnDraw;
            container.Children.Remove(graph);
        }
    }

    private static void VerifyRadialGaugeBandContracts()
    {
        var gauge = new RadialGauge();
        Assert(
            gauge.StartAngle == 180
            && gauge.SweepAngle == 180
            && gauge.CenterContentPosition == ChartLabelPosition.Auto
            && !gauge.IsDirectionReversed, "The gauge defaults to a forward upper semicircle with the standard label position");
        Throws<ArgumentOutOfRangeException>(() => gauge.StartAngle = double.NaN, "The start angle must be finite");
        Throws<ArgumentOutOfRangeException>(() => gauge.SweepAngle = 0, "The sweep must be greater than zero");
        Throws<ArgumentOutOfRangeException>(() => gauge.SweepAngle = 361, "The sweep cannot exceed a full turn");
        Assert(
            gauge.Minimum == 0 && gauge.Maximum == 1 && gauge.Value == 0 && gauge.Bands.Count == 0,
            "The radial gauge uses the inherited RangeBase defaults and starts without bands");
        var color = Color.FromArgb(255, 0, 120, 212);
        var lower = new RadialGaugeBand(-10, 0.5, color, "Lower", new() { Key = "low", Appearance = new ChartAppearance() });
        var upper = new RadialGaugeBand(0.5, 3, color, "Upper");
        var source = new[] { upper, lower };
        gauge.SetBands(source);
        source[0] = lower;
        Assert(gauge.Bands.SequenceEqual(new[] { lower, upper }), "Gauge bands are snapshotted and sorted by their lower bound");
        Throws<ArgumentOutOfRangeException>(() => new RadialGaugeBand(1, 1, color), "A gauge band requires a positive range");
        Throws<ArgumentOutOfRangeException>(() => new RadialGaugeBand(double.NaN, 1, color), "Gauge band limits must be finite");
        Throws<ArgumentException>(() => gauge.SetBands(lower, new RadialGaugeBand(0, 2, color)), "Overlapping gauge bands are rejected");
        Assert(gauge.Bands.SequenceEqual(new[] { lower, upper }), "A rejected band change leaves the last valid configuration in place");
    }

    private static void VerifyAdvancedOptions(Control[] controls, ElementTheme theme)
    {
        var scatter = controls.OfType<ScatterChart>().First();
        ChartSelection.SetMode(scatter, ListViewSelectionMode.Extended);
        ChartSelection.SetUnit(scatter, ChartSelectionUnit.DataPoint);
        ChartSelection.SetSelectionEffect(scatter, ChartSelectionEffect.Emphasize);
        ChartPalette.SetAppearance(
            scatter,
            new ChartAppearance { MarkerShape = ChartMarkerShape.Square, MarkerSize = 10, LabelPosition = ChartLabelPosition.Above, });
        scatter.YAxis = new ChartAxisOptions(0, 100)
        {
            TickFormatter = value => $"t{value:0}",
            ReferenceBands = new[] { new ChartReferenceBand(50, 180, "Goal") { CrossRange = (0, 50) } },
        };
        var plot = Descendants(scatter).OfType<Canvas>().Single(canvas => canvas.Name == "PART_Plot");
        Assert(
            plot.Children.OfType<TextBlock>().Any(label => label.Text == "Goal")
            && plot.Children.OfType<TextBlock>().Any(label => label.Text == "t100")
            && plot.Children.OfType<ChartPath>().Any(mark => mark.Data is GeometryGroup group && group.Children[0] is RectangleGeometry),
            $"{theme}: numeric ticks, clipped reference regions and square markers share a plot");
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
        var renderer = typeof(ScatterChart).GetField("_presenter", fields)!.GetValue(scatter)!;
        var layout = renderer.GetType().GetField("_layout", fields)!.GetValue(renderer)!;
        var bounds = (Rect)layout.GetType().GetProperty("Bounds")!.GetValue(layout)!;
        var commit = renderer.GetType().GetMethod("CommitRectangle", fields)!;
        var notifications = 0;
        ChartSelectionChangeReason? reason = null;
        ChartSelection.GetModel(scatter).SelectionChanged += (_, change) =>
        {
            reason = change.Reason;
            notifications++;
        };
        scatter.DragMode = ScatterChartDragMode.Select;
        scatter.SelectionUnit = ChartSelectionUnit.Series;
        commit.Invoke(renderer, [layout, bounds]);
        Assert(notifications == 0 && scatter.SelectedPoint is null, "A scatter rectangle cannot select points under Series");
        scatter.SelectionUnit = ChartSelectionUnit.DataPoint;
        var marks = plot.Children.OfType<ChartPath>()
            .First(mark => mark.Data is GeometryGroup group && group.Children[0] is RectangleGeometry);
        commit.Invoke(renderer, [layout, bounds]);
        Assert(
            ChartSelection.GetSelectedItems(scatter).Count >= 18
            && notifications == 1
            && reason == ChartSelectionChangeReason.UserInteraction
            && scatter.VisibleViewport is null, "Scatter rectangle selection commits one batch without zooming");
        Assert(
            plot.Children.Contains(marks)
            && plot.Children.OfType<ChartPath>().Single(mark => Canvas.GetZIndex(mark) == 6).Data is GeometryGroup rings
            && rings.Children.Count == ChartSelection.GetSelectedItems(scatter).Count,
            "Scatter point selection keeps the rendered plot and draws one group of rings");
        scatter.DragMode = ScatterChartDragMode.Zoom;
        var center = new Rect(bounds.Left + bounds.Width / 4, bounds.Top + bounds.Height / 4, bounds.Width / 2, bounds.Height / 2);
        commit.Invoke(renderer, [layout, center]);
        Assert(
            scatter.Viewport is null
            && scatter.VisibleViewport is { MinimumY: > 24 and < 26, MaximumY: > 74 and < 76 }
            && notifications == 1, "Scatter zoom projects the rectangle to both numeric axes without changing selection");
        scatter.ResetViewport();
        ChartSelection.Clear(scatter);
        var tree = controls.OfType<TreemapChart>().First();
        ChartSelection.SetSelectionEffect(tree, ChartSelectionEffect.Outline);
        Assert(
            ChartSelection.TrySelectNode(tree, "apps") && Descendants(tree).OfType<Rectangle>().All(rect => rect.Opacity == 1),
            "An outlined treemap selection leaves the other branches fully visible");
        ChartSelection.Clear(tree);
        var line = controls.OfType<LineChart>().First(chart => chart.Mode != LineChartMode.StackedArea);
        var linePlot = GetLinePlot(line);
        ChartSelection.SetSelectionEffect(line, ChartSelectionEffect.Emphasize);
        var initialWidth = line.Data!.Series[1].StrokeThickness;
        ChartSelection.SetSelectedIndex(line, 1);
        var traces = linePlot.Children.OfType<ChartPath>().Where(path => path.Stroke is SolidColorBrush).ToArray();
        Assert(
            traces.Length == 3 && traces[1].StrokeThickness > initialWidth && traces.All(trace => trace.Opacity == 1),
            "Emphasis widens the chosen line without dimming the remaining traces");
        ChartSelection.Clear(line);
    }

    private static async Task VerifyGaugeBrushPrecedenceAsync(Grid host)
    {
        var standard = new RadialGauge { Value = 50, Height = 180, Width = 260, IsHitTestVisible = false };
        host.Children.Add(standard);
        try
        {
            await WaitForAsync(() => standard.IsLoaded && standard.ActualWidth > 0);
            Canvas Plot() => Descendants(standard).OfType<Canvas>().Single(canvas => canvas.Name == "PART_Plot");
            ChartPath Indicator() => Plot().Children.OfType<ChartPath>().ElementAt(1);
            await WaitForAsync(() => Indicator().Data is not null);
            Assert(
                standard.IndicatorBrush is null
                && Indicator().Style == (Style)Plot().Resources["ChartGaugeIndicatorStyle"]
                && Indicator().Stroke is not null,
                "The default gauge supplies its accent through the template without setting IndicatorBrush");
            standard.Template = (ControlTemplate)Microsoft.UI.Xaml.Markup.XamlReader.Load(
                """<ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="Control"><Canvas x:Name="PART_Plot" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" /></ControlTemplate>""");
            standard.ApplyTemplate();
            await WaitForAsync(() => Indicator().Data is not null);
            Assert(Indicator().Stroke == standard.Foreground, "A legacy gauge plot without an indicator style falls back to Foreground");
        }
        finally
        {
            host.Children.Remove(standard);
        }

        var styled = new SolidColorBrush(Microsoft.UI.Colors.OrangeRed);
        var local = new SolidColorBrush(Microsoft.UI.Colors.Blue);
        var style = new Style(typeof(RadialGauge));
        style.Setters.Add(new Setter(RadialGauge.IndicatorBrushProperty, styled));
        var gauge = new RadialGauge
        {
            Value = 50,
            Height = 180,
            Width = 260,
            Style = style,
            IsHitTestVisible = false
        };
        ChartPalette.SetColors(gauge, ChartPalette.Sunset);
        host.Children.Add(gauge);
        try
        {
            await WaitForAsync(() => gauge.IsLoaded && gauge.ActualWidth > 0);
            var plot = Descendants(gauge).OfType<Canvas>().Single(canvas => canvas.Name == "PART_Plot");
            var indicator = plot.Children.OfType<ChartPath>().ElementAt(1);
            await WaitForAsync(() => indicator.Data is not null);
            Assert(indicator.Stroke == styled, "A styled gauge indicator takes precedence over a palette");
            gauge.IndicatorBrush = local;
            Assert(indicator.Stroke == local, "A local gauge brush takes precedence over the style");
            gauge.ClearValue(RadialGauge.IndicatorBrushProperty);
            Assert(indicator.Stroke == styled, "Removing a local gauge brush restores the styled brush");
        }
        finally
        {
            host.Children.Remove(gauge);
        }
    }

    private static async Task VerifyGaugeLabelTemplateAsync(Grid host)
    {
        static ControlTemplate LabelTemplate() => (ControlTemplate)Microsoft.UI.Xaml.Markup.XamlReader.Load(
            """
            <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="Control">
                <Grid>
                    <TextBlock x:Name="PART_ValueLabel" FontSize="{TemplateBinding FontSize}"
                               Foreground="{TemplateBinding Foreground}" Visibility="{Binding Visibility}" />
                    <TextBlock x:Name="PART_StatusLabel" Visibility="{Binding Visibility}" />
                </Grid>
            </ControlTemplate>
            """);

        var source = new Border { Visibility = Visibility.Collapsed };
        var gauge = new RadialGauge
        {
            Template = LabelTemplate(),
            Maximum = 100,
            FontSize = 32,
            DataContext = source,
            IsHitTestVisible = false
        };
        gauge.Foreground = new SolidColorBrush(Microsoft.UI.Colors.Red);
        var highContrast = new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast;
        TextBlock? Label() => Descendants(gauge).OfType<TextBlock>().SingleOrDefault(item => item.Name == "PART_ValueLabel");
        TextBlock Status() => Descendants(gauge).OfType<TextBlock>().Single(item => item.Name == "PART_StatusLabel");
        host.Children.Add(gauge);
        try
        {
            await WaitForAsync(() => gauge.IsLoaded && Label() is { IsLoaded: true });
            var label = Label()!;
            gauge.SetBands(new RadialGaugeBand(0, 100, Microsoft.UI.Colors.Blue, "Active"));
            Assert(
                Status().Visibility == Visibility.Collapsed && Status().Text == "Active",
                "A populated status respects a custom visibility binding");
            gauge.FontSize = 20;
            gauge.Value = 42;
            gauge.AutomationFormatter = (point, _) =>
                point is { Kind: ChartDataPointKind.GaugeValue, Context.Value: 42 } ? "Reading 42" : null;
            var itemStatus = FrameworkElementAutomationPeer.CreatePeerForElement(gauge)?.GetItemStatus();
            Assert(
                gauge.Value == 42 && itemStatus == "Reading 42",
                $"The gauge exposes the formatted reading to automation (value {gauge.Value}, status {itemStatus})");
            gauge.AutomationFormatter = null;
            Assert(
                label.FontSize == 20 && label.Visibility == Visibility.Collapsed,
                "Gauge value updates respect template font size and bound visibility without a DataLabel");

            var options = new ChartLabel { FontSize = 17 };
            gauge.DataLabel = options;
            Assert(label.FontSize == 17 && label.Visibility == Visibility.Visible, "DataLabel temporarily controls the custom gauge label");
            options.ContrastMode = ChartLabelContrastMode.Light;
            Assert(
                label.Foreground is SolidColorBrush light
                && light.Color == (highContrast ? Microsoft.UI.Colors.Red : Microsoft.UI.Colors.White),
                "Light gauge labels override the template foreground outside high contrast");
            options.ContrastMode = ChartLabelContrastMode.Dark;
            gauge.Foreground = new SolidColorBrush(Microsoft.UI.Colors.Blue);
            Assert(
                label.Foreground is SolidColorBrush dark
                && dark.Color == (highContrast ? Microsoft.UI.Colors.Blue : Microsoft.UI.Colors.Black),
                "Dark gauge labels survive foreground binding updates outside high contrast");
            options.ContrastMode = ChartLabelContrastMode.Foreground;
            Assert(label.Foreground == gauge.Foreground, "Switching back to Foreground restores the current gauge brush");
            options.ContrastMode = ChartLabelContrastMode.Dark;
            gauge.FontSize = 24;
            source.Visibility = Visibility.Visible;
            Assert(Status().Visibility == Visibility.Collapsed, "DataLabel hides the separate status without replacing its binding");
            options.Mode = ChartLabelMode.None;
            Assert(
                label.FontSize == 17 && label.Visibility == Visibility.Collapsed,
                "DataLabel responds to changes while the template bindings remain active");
            gauge.ClearValue(ChartRangeBase.DataLabelProperty);
            Assert(
                label.FontSize == 24
                && label.Visibility == Visibility.Visible
                && Status().Visibility == Visibility.Visible
                && label.Foreground == gauge.Foreground, "Clearing DataLabel reveals the latest template values");
            gauge.FontSize = 26;
            source.Visibility = Visibility.Collapsed;
            Assert(
                label.FontSize == 26 && label.Visibility == Visibility.Collapsed,
                "Gauge label bindings keep updating after the override is cleared");

            options.Mode = ChartLabelMode.Value;
            gauge.DataLabel = options;
            gauge.Template = LabelTemplate();
            gauge.ApplyTemplate();
            await WaitForAsync(() => Label() is { IsLoaded: true } current && current != label);
            var replacement = Label()!;
            Assert(
                replacement != label
                && replacement.FontSize == 17
                && replacement.Visibility == Visibility.Visible
                && replacement.Foreground is SolidColorBrush current
                && current.Color == (highContrast ? Microsoft.UI.Colors.Blue : Microsoft.UI.Colors.Black),
                "A replacement gauge template receives the current label settings");
            gauge.DataLabel = null;
            gauge.Foreground = new SolidColorBrush(Microsoft.UI.Colors.Green);
            gauge.FontSize = 22;
            Assert(Status().Visibility == Visibility.Collapsed, "A new status template keeps its own visibility binding");
            source.Visibility = Visibility.Visible;
            gauge.SetBands();
            Assert(Status().Visibility == Visibility.Collapsed, "Empty status is hidden even when the template is visible");
            gauge.SetBands(new RadialGaugeBand(0, 100, Microsoft.UI.Colors.Blue, "Active"));
            Assert(Status().Visibility == Visibility.Visible, "Repopulating the status restores the binding");
            source.Visibility = Visibility.Collapsed;
            Assert(
                replacement.FontSize == 22 && replacement.Visibility == Visibility.Collapsed && replacement.Foreground == gauge.Foreground,
                "Clearing DataLabel restores the replacement template's bindings");
        }
        finally
        {
            host.Children.Remove(gauge);
        }
    }

    private static async Task VerifyRadialGaugeGalleryAsync(Control[] controls)
    {
        var gauge = controls.OfType<RadialGauge>().Single(item => item.Name == "Gauge");
        var slider = controls.OfType<Slider>().Single(control => control.Name == "ChargeSlider");
        var placement = controls.OfType<ComboBox>().Single(control => control.Name == "BandLocation");
        var colorSwitch = controls.OfType<ToggleSwitch>().Single(control => control.Name == "BandColorSwitch");
        var reverseSwitch = controls.OfType<ToggleSwitch>().Single(control => control.Name == "ReverseDirectionSwitch");
        var plot = Descendants(gauge).OfType<Canvas>().Single(canvas => canvas.Name == "PART_Plot");
        var valueText = Descendants(gauge).OfType<TextBlock>().Single(label => label.Name == "PART_ValueLabel");
        var statusText = Descendants(gauge).OfType<TextBlock>().Single(label => label.Name == "PART_StatusLabel");
        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(gauge)!;
        var range = (IRangeValueProvider)peer.GetPattern(PatternInterface.RangeValue)!;

        Assert(
            gauge.Value == 68
            && valueText.Text == "68%"
            && statusText.Text == "Normal"
            && peer.GetName() == "Battery charge"
            && peer.GetItemStatus() == "68%, Normal"
            && peer.GetAutomationControlType() == AutomationControlType.ProgressBar
            && range is { IsReadOnly: true, Minimum: 0, Maximum: 100, Value: 68 },
            "The battery gauge exposes its formatted value, active band and read-only range through UI Automation");
        Throws<InvalidOperationException>(() => range.SetValue(5), "UI Automation cannot change the gauge value");
        var gaugeLabels = new ChartLabel { Mode = ChartLabelMode.LabelAndValue, ValueFormat = "000", FontSize = 17 };
        var originalFont = valueText.FontSize;
        gauge.DataLabel = gaugeLabels;
        Assert(
            valueText.Text == "Normal\n068" && valueText.FontSize == 17 && statusText.Visibility == Visibility.Collapsed,
            "The gauge formats the active band and value without repeating the old status");
        gaugeLabels.Mode = ChartLabelMode.None;
        Assert(
            valueText.Visibility == Visibility.Collapsed && peer.GetItemStatus() == "68%, Normal",
            "Hiding gauge labels preserves the automation status");
        gauge.ClearValue(ChartRangeBase.DataLabelProperty);
        Assert(
            valueText.Text == "68%" && valueText.FontSize == originalFont && statusText.Visibility == Visibility.Visible,
            "Clearing DataLabel restores the gauge template labels");

        var paths = plot.Children.OfType<ChartPath>().ToArray();
        var defaultIndicator = paths[1].Stroke;
        Assert(defaultIndicator is not null, "The default gauge template supplies an indicator brush");
        var track = ((PathGeometry)paths[0].Data).Figures.Single();
        var trackEnd = (ArcSegment)track.Segments.Single();
        Assert(
            paths.Length == 5
            && track.StartPoint.X < trackEnd.Point.X
            && Near(track.StartPoint.Y, trackEnd.Point.Y)
            && Near(trackEnd.Point.X - track.StartPoint.X, 2 * trackEnd.Size.Width)
            && trackEnd.SweepDirection == SweepDirection.Clockwise
            && !trackEnd.IsLargeArc, "The track is a semicircle with three separate threshold arcs");
        var thickness = controls.OfType<Slider>().Single(control => control.Name == "ArcThicknessSlider");
        thickness.Value = 28;
        await WaitForAsync(() => gauge.ArcThickness == 28);
        Assert(Near(plot.Children.OfType<ChartPath>().First().StrokeThickness, 28), "The gauge uses the bound thickness for its track");
        thickness.Value = 0;
        await WaitForAsync(() => gauge.ArcThickness == 0);

        slider.Value = 20;
        await WaitForAsync(() => gauge.Value == 20);
        Assert(
            valueText.Text == "20%" && statusText.Text == "Reserve" && peer.GetItemStatus() == "20%, Reserve",
            "The bound slider updates the gauge and selects the next band at a shared threshold");
        slider.Value = 50;
        await WaitForAsync(() => gauge.Value == 50);
        var midpoint = EndOf(paths[1]);
        Assert(
            Near(midpoint.X, (track.StartPoint.X + trackEnd.Point.X) / 2) && Near(midpoint.Y, track.StartPoint.Y - trackEnd.Size.Height),
            "The midpoint value reaches the top of the semicircle");
        slider.Value = 100;
        await WaitForAsync(() => gauge.Value == 100);
        Assert(
            EndOf(paths[1]).Equals(trackEnd.Point) && peer.GetItemStatus() == "100%, Normal",
            "The maximum reaches the right endpoint and includes the last threshold label");
        slider.Value = 0;
        await WaitForAsync(() => gauge.Value == 0);
        Assert(
            paths[1].Data is null && valueText.Text == "0%" && statusText.Text == "Low",
            "The minimum leaves the track empty and exposes the low threshold");

        placement.SelectedIndex = 2;
        Assert(gauge.BandPlacement == RadialGaugeBandPlacement.Track, "Thresholds can share the value track");
        placement.SelectedIndex = 0;
        Assert(
            gauge.Bands.Count == 0
            && !colorSwitch.IsEnabled
            && plot.Children.OfType<ChartPath>().Count() == 2
            && statusText.Visibility == Visibility.Collapsed
            && peer.GetItemStatus() == "0%", "Removing bands leaves a working gauge and a value-only accessible label");
        placement.SelectedIndex = 1;
        slider.Value = 68;
        await WaitForAsync(() => gauge.Value == 68);

        colorSwitch.IsOn = true;
        await WaitForAsync(() => gauge.IndicatorColorMode == GaugeIndicatorColorMode.ActiveBand);
        slider.Value = 20;
        await WaitForAsync(() => gauge.Value == 20);
        var highContrast = new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast;
        Assert(
            highContrast
                ? paths[1].Stroke == defaultIndicator
                : paths[1].Stroke is SolidColorBrush brush && brush.Color == gauge.Bands[1].Color,
            "The value arc uses the band at a shared threshold or the theme brush in high contrast");

        gauge.IsMirrored = true;
        var mirroredTrack = ((PathGeometry)paths[0].Data).Figures.Single();
        var mirroredEnd = (ArcSegment)mirroredTrack.Segments.Single();
        Assert(
            Near(mirroredTrack.StartPoint.X, trackEnd.Point.X)
            && Near(mirroredTrack.StartPoint.Y, trackEnd.Point.Y)
            && Near(mirroredEnd.Point.X, track.StartPoint.X)
            && Near(mirroredEnd.Point.Y, track.StartPoint.Y)
            && mirroredEnd.SweepDirection == SweepDirection.Counterclockwise
            && peer.GetItemStatus() == "20%, Reserve",
            "Mirroring reverses the gauge endpoints and arc direction while retaining the accessible value");

        placement.SelectedIndex = 0;
        Assert(paths[1].Stroke == defaultIndicator, "Removing the active band restores the indicator brush");
        placement.SelectedIndex = 1;
        gauge.IsMirrored = false;
        colorSwitch.IsOn = false;
        slider.Value = 68;
        await WaitForAsync(() => gauge.Value == 68 && !gauge.IsMirrored && gauge.IndicatorColorMode == GaugeIndicatorColorMode.Fixed);

        var startAngle = controls.OfType<Slider>().Single(control => control.Name == "StartAngleSlider");
        var sweepAngle = controls.OfType<Slider>().Single(control => control.Name == "SweepAngleSlider");
        startAngle.Value = 90;
        sweepAngle.Value = 90;
        await WaitForAsync(() => gauge.StartAngle == 90 && gauge.SweepAngle == 90);
        var rotated = ((PathGeometry)paths[0].Data).Figures.Single();
        var rotatedEnd = (ArcSegment)rotated.Segments.Single();
        Assert(
            Near(rotated.StartPoint.X - rotatedEnd.Point.X, rotatedEnd.Size.Width)
            && Near(rotated.StartPoint.Y - rotatedEnd.Point.Y, rotatedEnd.Size.Height)
            && rotatedEnd.SweepDirection == SweepDirection.Clockwise,
            "A 90-degree start with a 90-degree sweep draws a clockwise lower-left quarter circle");

        slider.Value = 20;
        reverseSwitch.IsOn = true;
        await WaitForAsync(() => gauge.IsDirectionReversed && gauge.Value == 20);
        var reversed = ((PathGeometry)paths[1].Data).Figures.Single();
        var reversedEnd = (ArcSegment)reversed.Segments.Single();
        var expected = QuarterPoint(rotatedEnd.Size.Width, 0.8);
        var needle = plot.Children.OfType<Line>().Single();
        Assert(
            Track().StartPoint.Equals(rotated.StartPoint)
            && ((ArcSegment)Track().Segments.Single()).Point.Equals(rotatedEnd.Point)
            && reversed.StartPoint.Equals(rotatedEnd.Point)
            && reversedEnd.SweepDirection == SweepDirection.Counterclockwise
            && Near(reversedEnd.Point.X, expected.X)
            && Near(reversedEnd.Point.Y, expected.Y)
            && Near((needle.X1 + needle.X2) / 2, expected.X)
            && Near((needle.Y1 + needle.Y2) / 2, expected.Y)
            && peer.GetItemStatus() == "20%, Reserve",
            "Reversing the quarter arc swaps value endpoints and moves the needle within the same track");

        var lowBand = ((PathGeometry)plot.Children.OfType<ChartPath>().ElementAt(2).Data).Figures.Single();
        var lowBandEnd = (ArcSegment)lowBand.Segments.Single();
        var presenter = typeof(RadialGauge).GetField("_presenter", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(gauge)!;
        var hitTest = presenter.GetType().GetMethod("HitTest", BindingFlags.Instance | BindingFlags.NonPublic)!;
        Assert(
            lowBandEnd.SweepDirection == SweepDirection.Counterclockwise
            && Equals(hitTest.Invoke(presenter, [QuarterPoint(lowBandEnd.Size.Width, 0.9)]), 1)
            && Equals(hitTest.Invoke(presenter, [QuarterPoint(lowBandEnd.Size.Width, 0.1)]), 3),
            "Reversed low and high threshold bands are inspected at their new positions");

        gauge.IsMirrored = true;
        var reflectedTrackEnd = (ArcSegment)Track().Segments.Single();
        var reflectedFill = ((PathGeometry)paths[1].Data).Figures.Single();
        Assert(
            reflectedTrackEnd.SweepDirection == SweepDirection.Counterclockwise
            && reflectedFill.StartPoint.Equals(reflectedTrackEnd.Point)
            && ((ArcSegment)reflectedFill.Segments.Single()).SweepDirection == SweepDirection.Clockwise,
            "Direction reversal works with a horizontally mirrored arc");
        gauge.IsMirrored = false;
        reverseSwitch.IsOn = false;
        await WaitForAsync(() => !gauge.IsDirectionReversed);

        sweepAngle.Value = 270;
        slider.Value = 100;
        await WaitForAsync(() => gauge.SweepAngle == 270 && gauge.Value == 100);
        var wide = ((PathGeometry)paths[0].Data).Figures.Single();
        var indicator = ((PathGeometry)paths[1].Data).Figures.Single();
        Assert(
            wide.Segments.Count == 2
            && !wide.IsClosed
            && ((ArcSegment)wide.Segments[1]).Point.Equals(((ArcSegment)indicator.Segments[1]).Point)
            && plot.Children.OfType<ChartPath>().Count() == 5,
            "A wide arc reaches the same endpoint as a full value and retains all threshold bands");

        sweepAngle.Value = 360;
        await WaitForAsync(() => gauge.SweepAngle == 360);
        var circle = ((PathGeometry)paths[0].Data).Figures.Single();
        var opposite = (ArcSegment)circle.Segments[0];
        var center = new Point((circle.StartPoint.X + opposite.Point.X) / 2, (circle.StartPoint.Y + opposite.Point.Y) / 2);
        var radius = opposite.Size.Width;
        Assert(
            circle.IsClosed
            && circle.Segments.Count == 2
            && ((ArcSegment)circle.Segments[1]).Point.Equals(circle.StartPoint)
            && center.X - radius > 0
            && center.X + radius < plot.ActualWidth
            && center.Y - radius > 0
            && center.Y + radius < plot.ActualHeight
            && valueText.Text == "100%"
            && peer.GetItemStatus() == "100%, Normal",
            "A full sweep closes inside the plot and preserves the visible and accessible readings");

        reverseSwitch.IsOn = true;
        await WaitForAsync(() => gauge.IsDirectionReversed);
        var reversedCircle = ((PathGeometry)paths[1].Data).Figures.Single();
        Assert(
            reversedCircle.IsClosed
            && reversedCircle.Segments.Count == 2
            && ((ArcSegment)reversedCircle.Segments[1]).Point.Equals(reversedCircle.StartPoint)
            && reversedCircle.Segments.Cast<ArcSegment>().All(segment => segment.SweepDirection == SweepDirection.Counterclockwise),
            "A reversed full sweep closes in the reversed direction at the maximum");
        reverseSwitch.IsOn = false;
        await WaitForAsync(() => !gauge.IsDirectionReversed);

        var centerSwitch = controls.OfType<ToggleSwitch>().Single(control => control.Name == "CenterLabelSwitch");
        var labels = (FrameworkElement)VisualTreeHelper.GetParent(valueText);
        centerSwitch.IsOn = true;
        await WaitForAsync(() => gauge.CenterContentPosition == ChartLabelPosition.Center && Near(plot.ActualHeight, 240));
        var centeredCircle = Track();
        var halfway = ((ArcSegment)centeredCircle.Segments[0]).Point;
        Assert(
            LabelsAt(new Point((centeredCircle.StartPoint.X + halfway.X) / 2, (centeredCircle.StartPoint.Y + halfway.Y) / 2)),
            "The value and status labels share the geometric center of the full circle");

        sweepAngle.Value = 90;
        await WaitForAsync(() => gauge.SweepAngle == 90);
        var rotatedCenter = QuarterCenter();
        Assert(
            LabelsAt(rotatedCenter) && !Near(rotatedCenter.X, plot.ActualWidth / 2),
            "Centering follows the arc geometry when the circle center moves off the plot midpoint");
        gauge.IsMirrored = true;
        Assert(
            LabelsAt(QuarterCenter()) && Near(QuarterCenter().X + rotatedCenter.X, plot.ActualWidth),
            "The centered labels follow the mirrored quarter circle");
        placement.SelectedIndex = 0;
        await WaitForAsync(() => statusText.Visibility == Visibility.Collapsed && LabelsAt(QuarterCenter()));
        Assert(peer.GetItemStatus() == "100%", "The centered value stays in place when the status label is removed");
        centerSwitch.IsOn = false;
        await WaitForAsync(() => gauge.CenterContentPosition == ChartLabelPosition.Auto && Near(plot.ActualHeight, 186));
        Assert(!LabelsAt(QuarterCenter()), "Disabling centering restores the custom arc footer");
        placement.SelectedIndex = 1;
        await WaitForAsync(() => gauge.Bands.Count == 3);
        gauge.IsDirectionReversed = true;
        gauge.BandPlacement = RadialGaugeBandPlacement.Track;
        var onTrack = plot.Children.OfType<ChartPath>().ToArray();
        Assert(
            onTrack[1].Data is null
            && onTrack.Skip(2).All(path => path.StrokeThickness == onTrack[0].StrokeThickness)
            && needle.Visibility == Visibility.Visible, "Thresholds can occupy the mirrored and reversed gauge track");
        gauge.IndicatorMode = RadialGaugeIndicatorMode.Progress;
        var previousValue = gauge.Value;
        gauge.Value = gauge.Minimum;
        var inside = new Point(1, 1);
        var hitMark = presenter.GetType().GetMethod("HitTestMark", BindingFlags.Instance | BindingFlags.NonPublic)!;
        Assert(
            Equals(hitTest.Invoke(presenter, [inside]), 0)
            && Equals(hitMark.Invoke(presenter, [inside]), -1)
            && ReadChartContext(gauge, inside) is [{ Value: var value }]
            && value == gauge.Minimum
            && ReadChartContext(gauge, new Point(-1, -1)) is null,
            "At minimum, the gauge body still exposes the value for inspection and menus without selecting empty space");
        gauge.Value = previousValue;
        Assert(
            onTrack[1].Data is not null
            && onTrack[1].StrokeThickness < onTrack[0].StrokeThickness
            && needle.Visibility == Visibility.Collapsed, "A separate progress indicator leaves track thresholds visible");
        var dashed = new ChartPen { Thickness = 1, DashStyle = ChartDashStyle.Dashed, DashOffset = 0.75 };
        ChartPalette.SetAppearance(gauge, new ChartAppearance { OutlinePen = dashed });
        var edges = plot.Children.OfType<ChartPath>().Where(path => path.StrokeDashOffset == 0.75).ToArray();
        Assert(
            edges.Length == 4
            && edges.All(edge =>
                edge.StrokeThickness == 1
                && edge.StrokeDashArray.SequenceEqual(ChartDashStyle.Dashed.Dashes)
                && edge.Data is PathGeometry { Figures.Count: > 0 } contour
                && contour.Figures.All(figure => figure.IsClosed)),
            "Gauge bands and the inset indicator use one-DIP dashes along their perimeters");
        ChartSelection.SetOutlinePen(gauge, new ChartPen { Thickness = 2, DashStyle = ChartDashStyle.Dotted });
        gauge.SelectionEffect |= ChartSelectionEffect.Outline;
        foreach (var index in new[] { 0, 2 })
        {
            ChartSelection.SetSelectedIndex(gauge, index);
            var dotted = plot.Children.OfType<ChartPath>().Single(path => path.StrokeDashCap == PenLineCap.Round);
            Assert(
                dotted.StrokeThickness == 2 && dotted.StrokeDashArray.SequenceEqual(ChartDashStyle.Dotted.Dashes),
                $"Gauge selection {index} keeps dots at the selection pen diameter");
        }

        ChartSelection.Clear(gauge);
        gauge.SelectionEffect &= ~ChartSelectionEffect.Outline;
        ChartSelection.SetOutlinePen(gauge, null);
        ChartPalette.SetAppearance(gauge, null);
        gauge.IndicatorMode = RadialGaugeIndicatorMode.Needle;
        ChartSelection.SetSelectedIndex(gauge, 2);
        Assert(needle.Visibility == Visibility.Visible && needle.Opacity < 1, "Selecting a threshold dims the needle");
        ChartSelection.Clear(gauge);

        PathFigure Track() => ((PathGeometry)paths[0].Data).Figures.Single();

        Point QuarterPoint(double arcRadius, double arcPosition)
        {
            var angle = (1 + arcPosition) * (Math.PI / 2);
            return new Point(rotated.StartPoint.X + arcRadius * Math.Cos(angle), rotatedEnd.Point.Y + arcRadius * Math.Sin(angle));
        }

        Point QuarterCenter()
        {
            var figure = Track();
            return new Point(figure.StartPoint.X, ((ArcSegment)figure.Segments.Single()).Point.Y);
        }

        bool LabelsAt(Point expected)
        {
            var actual = labels.TransformToVisual(plot).TransformPoint(new Point(labels.ActualWidth / 2, labels.ActualHeight / 2));
            return Near(actual.X, expected.X) && Near(actual.Y, expected.Y);
        }

        static Point EndOf(ChartPath path) =>
            ((ArcSegment)((PathGeometry)path.Data).Figures.Single().Segments.Single()).Point;
    }

    private static void VerifyFilledPieRenderer()
    {
        const int size = 96;
        var red = Color.FromArgb(255, 211, 40, 52);
        var blue = Color.FromArgb(255, 32, 108, 190);
        var green = Color.FromArgb(255, 44, 133, 92);
        var transparent = Color.FromArgb(0, 0, 0, 0);
        var series = new[]
        {
            new DoughnutGraphSeries("First", red), new DoughnutGraphSeries("Second", blue), new DoughnutGraphSeries("Third", green),
        };
        var type = typeof(DoughnutGraph).Assembly.GetType("JPSoftworks.DesktopToolkit.Charts.DoughnutSliceRenderer", throwOnError: true)!;
        using var renderer = (IDisposable)Activator.CreateInstance(type, nonPublic: true)!;
        var draw = type.GetMethod("Draw")!;
        var device = CanvasDevice.GetSharedDevice();
        using var target = new CanvasRenderTarget(device, size, size, 96);

        var pie = Render(DoughnutGraphMode.Pie, [0.5, 0.5, 0]);
        Assert(
            pie[44 * size + 56].Equals(red) && pie[44 * size + 40].Equals(blue),
            "Pie sectors fill the interior on both sides of the center");
        var ring = Render(DoughnutGraphMode.Doughnut, [0.5, 0.5, 0]);
        Assert(
            ring[44 * size + 56].A == 0 && ring[44 * size + 40].A == 0 && ring[48 * size + 86].Equals(red),
            "The same slices produce a hollow center and a colored ring in doughnut mode");
        var single = Render(DoughnutGraphMode.Pie, [1, 0, 0]);
        Assert(
            single[48 * size + 48].Equals(red) && single[44 * size + 40].Equals(red),
            "A single full pie slice covers the center and the surrounding disk");
        var contiguous = Render(DoughnutGraphMode.Pie, [0.42, 0.26, 0.32], gapAngle: 12);
        Assert(
            contiguous.SequenceEqual(Render(DoughnutGraphMode.Pie, [0.42, 0.26, 0.32])),
            "The pie is contiguous even when GapAngle is configured for the doughnut");
        Assert(InteriorIsCovered(contiguous, alpha: 255), "Opaque pie sectors cover the entire interior, including angled joins");
        var translucent = Render(DoughnutGraphMode.Pie, [0.42, 0.26, 0.32], alpha: 128);
        Assert(InteriorIsCovered(translucent, alpha: 128), "Joining pie sectors preserves their original opacity");
        var gradient = Render(DoughnutGraphMode.Pie, [0.5, 0.5, 0], palette: ChartPalette.Papaya);
        Assert(
            gradient[24 * size + 56] != gradient[72 * size + 56] && gradient[24 * size + 56] != gradient[24 * size + 40],
            "Win2D renders distinct gradients across and within pie sectors");
        var paint = ChartBrush.LinearGradient([new(0, red), new(0.5, green), new(1, blue)]) with { EndPoint = new(1, 0) };
        series[0] = series[0] with
        {
            Appearance = new ChartAppearance
            {
                Fill = paint with { Opacity = 0.5 }, FillOpacity = 0.5, OutlinePen = new ChartPen { Brush = paint, Thickness = 8 },
            },
        };
        var painted = Render(DoughnutGraphMode.Pie, [1, 0, 0], palette: ChartPalette.Sunset);
        var left = painted[48 * size + 18];
        var middle = painted[48 * size + 48];
        var right = painted[48 * size + 78];
        Assert(
            left.R > left.B && middle.G > middle.R && middle.G > middle.B && right.B > right.R && Math.Abs(middle.A - 64) <= 1,
            "Win2D uses all horizontal stops and multiplies fill opacity once");
        var rim = painted[48 * size + 93];
        Assert(rim.A > 240 && rim.B > rim.R, "The gradient outline remains opaque around a translucent pie");
        series[0] = series[0] with { Appearance = null };
        foreach (var mode in new[] { DoughnutGraphMode.Pie, DoughnutGraphMode.Doughnut })
        {
            var hollow = Render(mode, [0.5, 0.5, 0], palette: ChartPalette.Sunset, hollowWidth: 2);
            Assert(
                hollow[48 * size + 86].A == 0 && hollow.Any(pixel => pixel.A > 200 && pixel.R > 200),
                $"{mode} outline mode keeps the colored perimeter and clears the interior");
            var hollowStyle = new ChartAppearance { FillMode = ChartFillMode.OutlineOnly, StrokeThickness = 6, FillOpacity = 0 };
            series[0] = series[0] with { Appearance = hollowStyle };
            var mixed = Render(mode, [0.5, 0.5, 0], track: green);
            Assert(
                mixed[48 * size + 86].A == 0 && mixed[48 * size + 10].Equals(blue) && mixed[48 * size + 92].Equals(red),
                $"{mode} draws a hollow first slice without revealing the track or losing its outline");

            int HitSlice(float x) => (int)type.GetMethod("HitTest")!.Invoke(
                renderer, [new Vector2(x, 48), new Vector2(size, size), mode, new double[] { 0.5, 0.5, 0 }, 14d, 0d])!;

            Assert(
                HitSlice(93) == 0 && HitSlice(3) == -1 && (mode == DoughnutGraphMode.Pie || HitSlice(75) == 0),
                $"{mode} hit testing includes only the appropriate slice's extra outline thickness");
            type.GetProperty("Selection")!.SetValue(renderer, (new HashSet<int> { 1 }, new HashSet<int> { 1 }, green));
            var selected = Render(mode, [0.5, 0.5, 0], track: green);
            Assert(
                selected[48 * size + 5].G > selected[48 * size + 5].B && selected[48 * size + 5].A > 150,
                $"{mode} a filled slice in a mixed chart keeps its selection outline");
            type.GetProperty("Selection")!.SetValue(renderer, (new HashSet<int>(), new HashSet<int>(), transparent));
            series[0] = series[0] with { Appearance = new ChartAppearance { FillMode = ChartFillMode.Filled } };
            var inverse = Render(mode, [0.5, 0.5, 0], hollowWidth: 3, track: green);
            Assert(
                inverse[48 * size + 86].Equals(red) && inverse[48 * size + 10].A == 0,
                $"{mode} an explicit filled slice overrides the chart's hollow default");
            series[0] = series[0] with { Appearance = null };
            series[1] = series[1] with { Appearance = hollowStyle };
            type.GetProperty("HighContrast")!.SetValue(renderer, true);
            var contrast = Render(mode, [0.5, 0.5, 0]);
            Assert(contrast[48 * size + 10].Equals(blue), $"{mode} high contrast ignores hollow overrides");
            type.GetProperty("HighContrast")!.SetValue(renderer, false);
            series[1] = series[1] with { Appearance = null };
        }

        var gappedRing = Render(DoughnutGraphMode.Doughnut, [0.5, 0.5, 0], gapAngle: 12);
        Assert(ring[9 * size + 48].A > 0 && gappedRing[9 * size + 48].A == 0, "The doughnut still honors its configured slice gap");

        type.GetProperty("SelectedOffset")!.SetValue(renderer, 8d);
        type.GetProperty("SelectedIndex")!.SetValue(renderer, 0);
        var shifted = Render(DoughnutGraphMode.Pie, [0.5, 0.5, 0]);

        int Hit(float x) => (int)type.GetMethod("HitTest")!.Invoke(
            renderer, [new Vector2(x, 48), new Vector2(size, size), DoughnutGraphMode.Pie, new double[] { 0.5, 0.5, 0 }, 14d, 0d])!;

        Assert(
            shifted[48 * size + 51].A == 0 && shifted[48 * size + 89].Equals(red) && Hit(51) == -1 && Hit(89) == 0,
            "An offset pie sector moves both its fill and its hit region");

        static bool InteriorIsCovered(Color[] pixels, byte alpha)
        {
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var dx = x + 0.5 - size / 2;
                    var dy = y + 0.5 - size / 2;
                    if (dx * dx + dy * dy < 42 * 42 && Math.Abs(pixels[y * size + x].A - alpha) > 2)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        Color[] Render(
            DoughnutGraphMode mode,
            double[] values,
            double gapAngle = 0,
            byte alpha = 255,
            ChartColorSet? palette = null,
            float hollowWidth = 0,
            Color track = default)
        {
            var colors = series.Select(slice => slice with { Color = Color.FromArgb(alpha, slice.Color.R, slice.Color.G, slice.Color.B), })
                .ToArray();
            using (var session = target.CreateDrawingSession())
            {
                session.Clear(transparent);
                draw.Invoke(
                    renderer, [
                        device, session, new Vector2(size, size), mode, colors, values, 14d, gapAngle, track,
                        palette, ElementTheme.Dark, (transparent, 0f, hollowWidth)
                    ]);
            }

            return target.GetPixelColors();
        }
    }

    private static async Task VerifyResponsiveDoughnutLegendAsync(FrameworkElement root)
    {
        var chart = new DoughnutGraph
        {
            Width = 460,
            Height = 260,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            CenterValue = "25%",
            CenterLabel = "used",
            TransitionDuration = TimeSpan.Zero,
        };
        Assert(
            chart.Mode == DoughnutGraphMode.Doughnut && !chart.ShowLegend, "Doughnut is the default presentation and the legend is opt-in");
        foreach (var name in new[] { "Apps", "Media", "System", "Archive", "Other", "Free" })
        {
            chart.AddSeries(name, Color.FromArgb(255, 0, 120, 212));
        }

        chart.SetValues(1, 3, 0, 0, 0, 0);
        chart.ShowLegend = true;
        var container = (Grid)root;
        container.Children.Add(chart);
        try
        {
            await WaitForAsync(() => chart.IsLoaded && Near(chart.ActualWidth, 460));
            var legend = GetDoughnutLegend(chart);
            var plot = Descendants(chart).OfType<Grid>().Single(grid => grid.Name == "PART_CanvasHost");
            var center = Descendants(chart).OfType<StackPanel>().Single(panel => panel.Name == "GraphCenterText");
            Point LegendOffset() => legend.TransformToVisual(plot).TransformPoint(new Point());
            Assert(
                legend.Visibility == Visibility.Visible
                && LegendOffset().X >= plot.ActualWidth
                && GetLegendShares(legend).SequenceEqual(new[] { Share(0.25), Share(0.75), Share(0), Share(0), Share(0), Share(0) }),
                "A wide chart puts the legend beside the plot with all series shares");

            chart.Mode = DoughnutGraphMode.Pie;
            Assert(
                center.Visibility == Visibility.Collapsed && legend.Visibility == Visibility.Visible,
                "Pie mode hides the center text and keeps the legend visible");
            chart.Width = 240;
            await WaitForAsync(() => Near(chart.ActualWidth, 240) && LegendOffset().Y >= plot.ActualHeight);
            var entries = (Panel)legend.Content;
            Assert(
                Near(LegendOffset().X, 0)
                && legend.ActualHeight <= 112
                && ((FrameworkElement)entries.Children[1]).TransformToVisual(entries).TransformPoint(new Point()).X > 0,
                "A narrow chart packs the legend into wrapping rows below the plot");
            ChartLegend.SetLayout(chart, ChartLegendLayout.Vertical);
            await WaitForAsync(() => legend.ScrollableHeight > 0);
            Assert(
                ChartLegend.GetLayout(chart) == ChartLegendLayout.Vertical, "A long column legend can still scroll below a narrow chart");

            chart.ShowLegend = false;
            Assert(legend.Visibility == Visibility.Collapsed, "The legend can be hidden after the chart is loaded");
            await Task.Run(() => chart.SetValues(3, 1, 0, 0, 0, 0));
            chart.ShowLegend = true;
            await WaitForAsync(() => GetLegendShares(legend)[0] == Share(0.75));
            Assert(
                GetLegendShares(legend)[1] == Share(0.25), "The legend reflects the latest producer-thread values after it is shown again");
            chart.Clear();
            Assert(GetLegendShares(legend).All(share => share == Share(0)), "Clearing the chart resets its legend shares");
            chart.Mode = DoughnutGraphMode.Doughnut;
            Assert(
                center.Visibility == Visibility.Visible && chart.CenterValue == "25%" && chart.CenterLabel == "used",
                "Returning to doughnut mode restores the configured center text");
        }
        finally
        {
            container.Children.Remove(chart);
        }
    }

    private static ScrollViewer GetDoughnutLegend(DoughnutGraph chart) =>
        Descendants(chart).OfType<ScrollViewer>().Single(view => view.Name == "PART_Legend");

    private static IEnumerable<Grid> LegendRows(Panel panel) =>
        panel.Children.Select(item => item is ToggleButton button ? button.Content : item).OfType<Grid>();

    private static string[] GetLegendShares(ScrollViewer legend) =>
        LegendRows((Panel)legend.Content).Select(row => row.Children.OfType<TextBlock>().Last().Text).ToArray();

    private static string Share(double value) => value.ToString("0.#%", CultureInfo.CurrentCulture);

    private static Control[] GetSampleControls(DependencyObject page)
    {
        var descendants = Descendants(page).ToArray();
        var options = descendants.OfType<ExampleCard>().Select(card => card.Options).OfType<DependencyObject>()
            .SelectMany(content => Descendants(content).Prepend(content));
        return descendants.Concat(options).OfType<Control>().Distinct().ToArray();
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }

    private static async Task WaitForDrawAsync(CanvasControl canvas)
    {
        var drawn = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnDraw(CanvasControl sender, CanvasDrawEventArgs args) => drawn.TrySetResult();
        canvas.Draw += OnDraw;
        try
        {
            canvas.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false });
            canvas.Invalidate();
            await drawn.Task.WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally
        {
            canvas.Draw -= OnDraw;
        }
    }

    private static async Task WaitForAsync(
        Func<bool> condition,
        [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(condition))] string? expression = null)
    {
        var deadline = DateTime.UtcNow.AddSeconds(3);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline) throw new TimeoutException($"Timed out after three seconds waiting for {expression}.");
            await Task.Delay(50);
        }
    }

    private static void Assert(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException(name);
        Checks.Add(name);
    }

    private static T Throws<T>(Action action, string name)
        where T : Exception
    {
        try
        {
            action();
        }
        catch (T error)
        {
            Checks.Add(name);
            return error;
        }

        throw new InvalidOperationException(name);
    }
}
