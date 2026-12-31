// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Controls.Demo.Controls;
using JPSoftworks.DesktopToolkit.Controls.Demo.Pages;
using JPSoftworks.DesktopToolkit.Controls.Samples;
using JPSoftworks.DesktopToolkit.Controls.SearchableFlyouts.Samples;
using JPSoftworks.DesktopToolkit.Gallery.UI;
using JPSoftworks.DesktopToolkit.Styles.Samples;
using JPSoftworks.DesktopToolkit.ToastWindows.Samples;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

namespace JPSoftworks.DesktopToolkit.Gallery;

internal sealed record GalleryComponent(
    string Id,
    string IconName,
    string Glyph,
    string ApiNamespace,
    GalleryLink[] Links,
    GalleryExample[] Examples,
    bool IsExperimental = false,
    bool UseExamplePicker = false)
{
    public GalleryDestination Destination { get; } = new(IconName, typeof(ControlPage), Glyph, Id, IsExperimental);

    public string ApiNotes => GalleryCatalog.Strings.Get(this.IconName + "ApiNotes");
}

internal sealed record GalleryDestination(
    string IconName,
    Type PageType,
    string? Glyph = null,
    string? ComponentId = null,
    bool IsExperimental = false)
{
    public string Id => this.ComponentId ?? this.PageType.Name;

    public string Title { get; init; } = GalleryCatalog.Strings.Get(IconName + "Title");

    public string Description { get; } = GalleryCatalog.Strings.Get(IconName + "Description");

    public string DisplayTitle => this.IsExperimental ? GalleryCatalog.Strings.Format("ExperimentalTitle", this.Title) : this.Title;

    public string EnglishTitle { get; init; } = GalleryCatalog.Strings.English(IconName + "Title");

    public string SearchTerms { get; init; } = string.Join(
        ' ', IconName, GalleryCatalog.Strings.Get(IconName + "SearchTerms"), GalleryCatalog.Strings.English(IconName + "SearchTerms"));

    public static ImageIcon CreateColorIcon(string iconName, double size)
    {
        return new() { Source = new SvgImageSource(new Uri($"ms-appx:///Assets/Icons/{iconName}.svg")), Width = size, Height = size, };
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
    public IconElement CreateIcon(double size, bool highContrast)
    {
        if (!highContrast)
        {
            return CreateColorIcon(this.IconName, size);
        }

        if (this.Glyph is null
            && Application.Current.Resources.TryGetValue($"{this.IconName}Icon", out var value)
            && value is DataTemplate template
            && GalleryIcon.CreateIcon(template, size) is { } icon)
        {
            return icon;
        }

        return new FontIcon { Glyph = this.Glyph ?? "\uE9D9", FontSize = size };
    }
}

internal sealed record GallerySection(string Key, GalleryDestination[] Destinations, string Glyph)
{
    public string Title { get; } = GalleryCatalog.Strings.Get(Key);
}

internal sealed record GallerySuggestion(GalleryDestination? Destination)
{
    public bool HasIcon => this.Destination is not null;

    public string Title => this.Destination?.DisplayTitle ?? GalleryCatalog.Strings.Get("NoMatches");

    public override string ToString()
    {
        return this.Title;
    }
}

internal sealed record GalleryExample(
    string ResourceKey,
    Func<Page> CreatePreview,
    Func<Page, FrameworkElement>? TakeSampleControls = null,
    double EstimatedHeight = 240,
    string[]? SourceFiles = null)
{
    public string Title { get; } = GalleryCatalog.Strings.Get(ResourceKey + "Title");

    public string Description { get; } = GalleryCatalog.Strings.Get(ResourceKey + "Description");

    internal Windows.Foundation.Size? LastSize { get; set; }
}

internal sealed class GalleryCatalog
{
    public const string RepositoryUrl = GalleryLink.RepositoryUrl;

    public static GalleryStrings Strings { get; } = new("Resources");

    public static GalleryCatalog Current { get; private set; } = new();

    public GalleryComponent[] Components { get; } =
    [
        new(
            "property-grid", "PropertyGrid", "\uE80A", "JPSoftworks.DesktopToolkit.Controls", [
                GalleryLink.ForComponentDocumentation("property-grid"),
                GalleryLink.ForComponentSource("PropertyGrid"),
                GalleryLink.ForNuGetPackage("JPSoftworks.DesktopToolkit.Controls.PropertyGrid"),
            ], [
                new("SelectedObjectExample", () => new SelectedObjectExample()),
                new("CategoriesExample", () => new CategoriesExample(), preview => ((CategoriesExample)preview).TakeSampleControls()),
                new("NestedPropertiesExample", () => new NestedPropertiesExample()),
                new("MultipleSelectionExample", () => new MultipleSelectionExample()),
                new("FlagsEditorExample", () => new FlagsEditorExample()),
                new("CustomEditorExample", () => new CustomEditorExample()),
                new("ConvertedValueExample", () => new ConvertedValueExample()),
                new("ResetHistoryExample", () => new ResetHistoryExample()),
                new("ExternalDescriptorExample", () => new ExternalDescriptorExample()),
                new("PropertyHelpExample", () => new PropertyHelpExample(), preview => ((PropertyHelpExample)preview).TakeSampleControls()),
                new("ViewStateExample", () => new ViewStateExample(), preview => ((ViewStateExample)preview).TakeSampleControls()),
                new(
                    "ClassicPropertyGridExample", () => new ClassicPropertyGridExample(),
                    preview => ((ClassicPropertyGridExample)preview).TakeSampleControls()),
                new(
                    "FluentPropertyGridExample", () => new FluentPropertyGridExample(),
                    preview => ((FluentPropertyGridExample)preview).TakeSampleControls()),
                new("PropertyGridSample", () => new PropertyGridSample(), preview => ((PropertyGridSample)preview).TakeSampleControls()),
            ], UseExamplePicker: true),
        new(
            "calendar-date-range-picker", "CalendarDateRangePicker", "\uE787", "JPSoftworks.DesktopToolkit.Controls", [
                GalleryLink.ForComponentDocumentation("date-time", "#calendardaterangepicker"),
                GalleryLink.ForComponentSource("DateTime"),
                GalleryLink.ForNuGetPackage("JPSoftworks.DesktopToolkit.Controls.DateTime"),
            ], [
                new("BasicCalendarDateRangePickerExample", () => new BasicCalendarDateRangePickerExample()),
                new("CalendarDateRangePickerExample", () => new CalendarDateRangePickerExample()),
                new(
                    "DateRangeAvailabilityExample", () => new DateRangeAvailabilityExample(),
                    preview => ((DateRangeAvailabilityExample)preview).TakeSampleControls()),
                new("DateRangeCalendarStyleExample", () => new DateRangeCalendarStyleExample()),
            ]),
        new(
            "column-list-view", "ColumnListView", "\uE8FD", "JPSoftworks.DesktopToolkit.Controls", [
                GalleryLink.ForComponentDocumentation("column-list-view"),
                GalleryLink.ForComponentSource("ColumnListView"),
                GalleryLink.ForNuGetPackage("JPSoftworks.DesktopToolkit.Controls.ColumnListView"),
            ], [
                new("ColumnListViewExample", () => new ColumnListViewExample()),
                new(
                    "ColumnListViewDragDropExample", () => new ColumnListViewDragDropExample(),
                    preview => ((ColumnListViewDragDropExample)preview).TakeSampleControls()),
                new("ColumnListViewOverlayExample", () => new ColumnListViewOverlayExample(), EstimatedHeight: 560),
            ]),
        new(
            "dialogs", "Dialogs", "\uE737", "JPSoftworks.DesktopToolkit.Controls", [
                GalleryLink.ForComponentDocumentation("dialogs"),
                GalleryLink.ForComponentSource("Dialogs"),
                GalleryLink.ForNuGetPackage("JPSoftworks.DesktopToolkit.Controls.Dialogs"),
            ], [
                new(
                    "DialogRenameExample", () => new DialogRenameExample(),
                    SourceFiles: ["RenameReportDialog.xaml", "RenameReportDialog.xaml.cs", "DialogRenameExample.xaml", "DialogRenameExample.xaml.cs", "ModalRequest.cs"]),
                new("DialogExample", () => new DialogExample(),
                    SourceFiles: ["DialogExample.xaml", "DialogExample.xaml.cs", "ModalRequest.cs"]),
                new("DialogSubjectExample", () => new DialogSubjectExample(),
                    SourceFiles: ["DialogSubjectExample.xaml", "DialogSubjectExample.xaml.cs", "ModalRequest.cs"]),
                new(
                    "DialogFindExample", () => new DialogFindExample(),
                    SourceFiles: ["FindInRegistryDialog.xaml", "FindInRegistryDialog.xaml.cs", "DialogFindExample.xaml", "DialogFindExample.xaml.cs", "FindInRegistryForm.xaml", "FindInRegistryForm.xaml.cs", "ModalRequest.cs"]),
                new("DialogSeverityExample", () => new DialogSeverityExample(),
                    SourceFiles: ["DialogSeverityExample.xaml", "DialogSeverityExample.xaml.cs", "ModalRequest.cs"]),
                new(
                    "DialogModalWindowExample", () => new DialogModalWindowExample(((App)Application.Current).Services.GetRequiredService<MainWindow>()),
                    SourceFiles: ["DialogModalWindowExample.xaml.cs", "ReportNotesWindow.xaml", "ReportNotesWindow.xaml.cs", "DialogModalWindowExample.xaml", "ModalRequest.cs"]),
                new(
                    "DialogBuilderExample", () => new DialogBuilderExample(),
                    preview => ((DialogBuilderExample)preview).TakeSampleControls(), EstimatedHeight: 560,
                    SourceFiles: ["DialogBuilderExample.xaml", "DialogBuilderExample.xaml.cs", "FindInRegistryForm.xaml", "FindInRegistryForm.xaml.cs", "ModalRequest.cs"]),
            ]),
        new(
            "info-label", "InfoLabel", "\uE946", "JPSoftworks.DesktopToolkit.Controls", [
                GalleryLink.ForComponentDocumentation("info-label"),
                GalleryLink.ForComponentSource("InfoLabel"),
                GalleryLink.ForNuGetPackage("JPSoftworks.DesktopToolkit.Controls.InfoLabel"),
            ], [
                new("InfoLabelExample", () => new InfoLabelExample()),
                new("FormattedInfoLabelExample", () => new FormattedInfoLabelExample()),
            ]),
        new(
            "key-visual", "KeyVisual", "\uE765", "JPSoftworks.DesktopToolkit.Controls", [
                GalleryLink.ForComponentDocumentation("key-visual"),
                GalleryLink.ForComponentSource("KeyVisual"),
                GalleryLink.ForNuGetPackage("JPSoftworks.DesktopToolkit.Controls.KeyVisual"),
            ], [
                new("KeyVisualExample", () => new KeyVisualExample(), preview => ((KeyVisualExample)preview).TakeSampleControls()),
                new(
                    "ShortcutEditorExample", () => new ShortcutEditorExample(),
                    preview => ((ShortcutEditorExample)preview).TakeSampleControls()),
                new("ShortcutCommandListExample", () => new ShortcutCommandListExample()),
                new("ShortcutHelpExample", () => new ShortcutHelpExample()),
                new("AsyncShortcutEditorExample", () => new AsyncShortcutEditorExample()),
            ]),
        new(
            "hex-editor", "HexEditor", "\uE943", "JPSoftworks.DesktopToolkit.Controls", [
                GalleryLink.ForComponentDocumentation("hex-editor"),
                GalleryLink.ForComponentSource("HexEditor"),
                GalleryLink.ForNuGetPackage("JPSoftworks.DesktopToolkit.Controls.HexEditor"),
            ], [
                new("HexEditorExample", () => new HexEditorExample(), preview => ((HexEditorExample)preview).TakeSampleControls()),
                new("HexEditorHighlightsExample", () => new HexEditorHighlightsExample(), EstimatedHeight: 390),
                new("HexEditorSelectionExample", () => new HexEditorSelectionExample(), EstimatedHeight: 430),
                new("HexEditorHistoryExample", () => new HexEditorHistoryExample(), EstimatedHeight: 440),
            ]),
        new(
            "markdown-editor", "MarkdownEditor", "\uE70F", "JPSoftworks.DesktopToolkit.Controls", [
                GalleryLink.ForComponentSource("Markdown"),
            ], [
                new("MarkdownEditorExample", () => new MarkdownEditorExample()),
                new("MarkdownPreviewExample", () => new MarkdownPreviewExample(), EstimatedHeight: 770),
                new(
                    "MarkdownMathExample", () => new MarkdownMathExample(),
                    page => ((MarkdownMathExample)page).TakeSampleControls(), EstimatedHeight: 530),
                new(
                    "MarkdownStylingExample", () => new MarkdownStylingExample(),
                    page => ((MarkdownStylingExample)page).TakeSampleControls(), EstimatedHeight: 590),
                new(
                    "MarkdownEditorImageLoadingExample", MarkdownImageLoadingExample.ForEditor,
                    page => ((MarkdownImageLoadingExample)page).TakeSampleControls(), EstimatedHeight: 540),
                new("MarkdownPadExample", () => new MarkdownPadExample()),
            ], IsExperimental: true),
        new(
            "markdown-viewer", "MarkdownViewer", "\uE8A5", "JPSoftworks.DesktopToolkit.Controls", [
                GalleryLink.ForComponentSource("Markdown"),
            ], [
                new("MarkdownViewerExample", () => new MarkdownViewerExample()),
                new(
                    "MarkdownImageLoadingExample", () => new MarkdownImageLoadingExample(),
                    page => ((MarkdownImageLoadingExample)page).TakeSampleControls(), EstimatedHeight: 590),
                new("MarkdownLinkActionsExample", () => new MarkdownLinkActionsExample(), EstimatedHeight: 430),
                new("MarkdownChatExample", () => new MarkdownChatExample(), EstimatedHeight: 530),
                new("MarkdownToolkitExample", () => new MarkdownToolkitExample(), EstimatedHeight: 680),
            ], IsExperimental: true),
        new(
            "omnibox", "Omnibox", "\uE721", "JPSoftworks.DesktopToolkit.Controls", [
                GalleryLink.ForComponentDocumentation("omnibox"),
                GalleryLink.ForComponentSource("Omnibox"),
                GalleryLink.ForNuGetPackage("JPSoftworks.DesktopToolkit.Controls.Omnibox"),
            ], [
                new("OmniboxExample", () => new OmniboxExample()),
                new("AddressBarExample", () => new AddressBarExample()),
            ]),
        new(
            "breadcrumbs-bar", "BreadcrumbsBar", "\uE8B7", "JPSoftworks.DesktopToolkit.Controls", [
                GalleryLink.ForComponentDocumentation("breadcrumbs-bar"),
                GalleryLink.ForComponentSource("BreadcrumbsBar"),
                GalleryLink.ForNuGetPackage("JPSoftworks.DesktopToolkit.Controls.BreadcrumbsBar"),
            ], [
                new("BreadcrumbNavigationExample", () => new BreadcrumbNavigationExample()),
                new("BreadcrumbOverflowExample", () => new BreadcrumbOverflowExample()),
                new("BreadcrumbSearchableMenuExample", () => new BreadcrumbSearchableMenuExample()),
                new("BreadcrumbStandardMenuExample", () => new BreadcrumbStandardMenuExample()),
                new("BreadcrumbCustomFlyoutExample", () => new BreadcrumbCustomFlyoutExample()),
                new("BreadcrumbAsyncExample", () => new BreadcrumbAsyncExample()),
                new("BreadcrumbsExample", () => new BreadcrumbsExample()),
                new("BreadcrumbStylingExample", () => new BreadcrumbStylingExample()),
            ]),
        new(
            "searchable-flyouts", "SearchableFlyouts", "\uE721", "JPSoftworks.DesktopToolkit.Controls", [
                GalleryLink.ForComponentDocumentation("searchable-flyouts"),
                GalleryLink.ForComponentSource("SearchableFlyouts"),
                GalleryLink.ForNuGetPackage("JPSoftworks.DesktopToolkit.Controls.SearchableFlyouts"),
            ], [
                new("SearchableMenuFlyoutExample", () => new SearchableMenuFlyoutExample()),
                new("SearchableItemsFlyoutExample", () => new SearchableItemsFlyoutExample()),
                new("SearchableContextMenuExample", () => new SearchableContextMenuExample()),
                new("SearchableSubmenuExample", () => new SearchableSubmenuExample()),
                new("MenuFlyoutReplacementExample", () => new MenuFlyoutReplacementExample()),
                new("SearchableDropDownExample", () => new SearchableDropDownExample()),
                new("SearchableDropDownIconsExample", () => new SearchableDropDownIconsExample()),
            ]),
        new(
            "notifications", "Notifications", "\uEA8F", "JPSoftworks.DesktopToolkit.Controls", [
                GalleryLink.ForComponentDocumentation("notifications"),
                GalleryLink.ForComponentSource("Notifications"),
                GalleryLink.ForNuGetPackage("JPSoftworks.DesktopToolkit.Controls.Notifications"),
            ], [
                new(
                    "NotificationHostExample", () => new NotificationHostExample(),
                    preview => ((NotificationHostExample)preview).TakeSampleControls()),
                new(
                    "NotificationAppearanceExample", () => new NotificationAppearanceExample(),
                    preview => ((NotificationAppearanceExample)preview).TakeSampleControls()),
                new(
                    "NotificationProgressExample", () => new NotificationProgressExample(),
                    preview => ((NotificationProgressExample)preview).TakeSampleControls()),
            ]),
        new(
            "toasts", "ToastWindows", "\uE91C", "JPSoftworks.DesktopToolkit.ToastWindows", [
                GalleryLink.ForComponentDocumentation("toasts"),
                GalleryLink.ForComponentSource("Toasts"),
                GalleryLink.ForNuGetPackage("JPSoftworks.DesktopToolkit.ToastWindows"),
            ], [
                new("ToastWindowExample", () => new ToastWindowExample(), preview => ((ToastWindowExample)preview).TakeSampleControls()),
                new("ToastPositionSettingsExample", () => new ToastPositionSettingsExample()),
            ]),
    ];

    private GalleryDestination[] Styles { get; } =
    [
        new("PillSearchBox", typeof(PillSearchBoxStylePage), "\uE721"),
        new("StoreNavigationView", typeof(StoreNavigationViewStylePage), "\uE700"),
    ];

    private GalleryDestination[] Charts { get; } =
    [
        new("Charts", typeof(ChartsOverviewPage), "\uE736"),
        new("LineChart", typeof(LineChartPage)),
        new("LiveAreaGraph", typeof(LiveAreaGraphPage)),
        new("BarChart", typeof(BarChartPage)),
        new("ScatterChart", typeof(ScatterChartPage)),
        new("SpiderChart", typeof(SpiderChartPage)),
        new("HeatmapChart", typeof(HeatmapChartPage)),
        new("Doughnut", typeof(DoughnutGraphPage)),
        new("FunnelChart", typeof(FunnelChartPage)),
        new("SankeyChart", typeof(SankeyChartPage)),
        new("Treemap", typeof(TreemapChartPage)),
        new("Icicle", typeof(IcicleChartPage)),
        new("Sunburst", typeof(SunburstChartPage)),
        new("UsageBar", typeof(VerticalUsageBarPage)),
        new("RadialGauge", typeof(RadialGaugePage)),
        new("ChartPalettes", typeof(ChartPalettesPage), "\uE790"),
        new("ChartLegends", typeof(ChartLegendsPage), "\uE8FD"),
        new("ChartInteractions", typeof(ChartInteractionsPage), "\uE962"),
        new("ChartPerformance", typeof(ChartPerformancePage)),
    ];

    private GalleryDestination[] Scenarios { get; } =
    [
        new("DashboardWidgets", typeof(DashboardWidgetsPage), "\uE8A9"),
        new("SystemMonitor", typeof(SystemMonitorPage)),
        new("MemoryAnalysis", typeof(MemoryAnalysisPage)),
        new("SalesPerformance", typeof(SalesPerformancePage)),
        new("WebAnalytics", typeof(WebAnalyticsPage), "\uE774"),
    ];

    public GallerySection[] Sections { get; }

    private GalleryDestination[] SearchDestinations { get; }

    private GalleryCatalog()
    {
        var controls = this.Components.Select(component => component.Destination).ToArray();
        this.Sections =
        [
            new("SectionControls", controls, "\uE71D"),
            new("SectionStyles", this.Styles, "\uE790"),
            new("SectionCharts", this.Charts, "\uE9D9"),
            new("SectionScenarios", this.Scenarios, "\uE82F"),
        ];

        this.SearchDestinations = this.Sections.SelectMany(section => section.Destinations).ToArray();
    }

    public static void Refresh()
    {
        Current = new();
    }

    public IEnumerable<GalleryDestination> Search(string query)
    {
        string[] words = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            return [];
        }

        var term = query.Trim();
        return this.SearchDestinations
            .Where(destination => words.All(word =>
                destination.DisplayTitle.Contains(word, StringComparison.OrdinalIgnoreCase)
                || destination.EnglishTitle.Contains(word, StringComparison.OrdinalIgnoreCase)
                || destination.SearchTerms.Contains(word, StringComparison.OrdinalIgnoreCase))).OrderByDescending(destination =>
                destination.Title.Equals(term, StringComparison.OrdinalIgnoreCase)
                || destination.EnglishTitle.Equals(term, StringComparison.OrdinalIgnoreCase)
                || destination.DisplayTitle.Equals(term, StringComparison.OrdinalIgnoreCase)
                || (destination.PageType == typeof(ChartsOverviewPage)
                    && (Strings.Get("SectionCharts").Equals(term, StringComparison.OrdinalIgnoreCase)
                        || Strings.English("SectionCharts").Equals(term, StringComparison.OrdinalIgnoreCase))));
    }
}
