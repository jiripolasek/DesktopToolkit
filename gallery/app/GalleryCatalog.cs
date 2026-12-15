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
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

namespace JPSoftworks.DesktopToolkit.Gallery;

internal sealed record GalleryComponent(
    string Id,
    string Title,
    string Description,
    string IconName,
    string Glyph,
    string SearchTerms,
    string ApiNamespace,
    string ApiNotes,
    GalleryLink[] Links,
    GalleryExample[] Examples,
    bool IsExperimental = false,
    bool UseExamplePicker = false)
{
    public GalleryDestination Destination => new(
        this.Title, typeof(ControlPage), this.Description, this.SearchTerms, this.IconName, this.Glyph, this.Id,
        IsExperimental: this.IsExperimental);
}

internal sealed record GalleryDestination(
    string Title,
    Type PageType,
    string Description,
    string SearchTerms,
    string IconName,
    string? Glyph = null,
    string? ComponentId = null,
    bool IsExperimental = false)
{
    public string Id => this.ComponentId ?? this.PageType.Name;

    public string DisplayTitle => this.IsExperimental ? $"{this.Title} (Experimental)" : this.Title;

    public static ImageIcon CreateColorIcon(string iconName, double size) => new()
    {
        Source = new SvgImageSource(new Uri($"ms-appx:///Assets/Icons/{iconName}.svg")),
        Width = size,
        Height = size,
    };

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

internal sealed record GallerySection(string Title, GalleryDestination[] Destinations);

internal sealed record GallerySuggestion(GalleryDestination? Destination)
{
    public bool HasIcon => this.Destination is not null;

    public string Title => this.Destination?.DisplayTitle ?? "No matching controls";

    public override string ToString() => this.Title;
}

internal sealed record GalleryExample(
    string Title,
    string Description,
    Func<Page> CreatePreview,
    Func<Page, FrameworkElement>? TakeSampleControls = null,
    double EstimatedHeight = 240)
{
    internal Windows.Foundation.Size? LastSize { get; set; }
}

internal static class GalleryCatalog
{
    public const string RepositoryUrl = GalleryLink.RepositoryUrl;

    public static GalleryComponent[] Components { get; } =
    [
        new(
            "property-grid", "Property grid", "Inspect and edit the properties of one or more objects.", "PropertyGrid", "\uE80A",
            "PropertyGrid inspector nested properties editor validation undo reset", "JPSoftworks.DesktopToolkit.Controls",
            "Import JPSoftworks.DesktopToolkit.PropertyEditing for [GeneratePropertySheet] and property descriptors. " +
            "Set SelectedObject or SelectedObjects and handle PropertyEditCompleted to integrate with your undo history.", [
                GalleryLink.ForComponentDocumentation("property-grid"),
                GalleryLink.ForComponentSource("PropertyGrid"),
                GalleryLink.ForNuGetPackage("JPSoftworks.DesktopToolkit.Controls.PropertyGrid"),
            ], [
                new("Inspect an object", "Edit Text or Font size to update the caption above the grid.", () => new SelectedObjectExample()),
                new(
                    "Categories and filtering",
                    "Search for margin to find the page margins, or turn grouping off to see an alphabetical list.",
                    () => new CategoriesExample(), preview => ((CategoriesExample)preview).TakeSampleControls()),
                new(
                    "Nested properties", "Focus Position under Transform. Press Right to expand it and Right again to edit X, then compare the model coordinates.",
                    () => new NestedPropertiesExample()),
                new(
                    "Multiple selection and null",
                    "The two rates start with different values. Clear Rate to give both an unset value, then enter a shared rate.",
                    () => new MultipleSelectionExample()),
                new(
                    "Flags editor", "Add Keywords while keeping Title selected. Choose Set to None to clear the flags.",
                    () => new FlagsEditorExample()),
                new(
                    "Custom editor template", "Drag the Zoom slider. A keyed data template replaces the number box for this property.",
                    () => new CustomEditorExample()),
                new(
                    "Converted text and validation",
                    "Enter 00:02:30 in Duration and press Enter, or expand it to edit total seconds. Try invalid text to see validation.",
                    () => new ConvertedValueExample()),
                new(
                    "Reset, undo and redo",
                    "Reset Indent to its model default of 8. Undo and Redo replay that edit through the sample's history.",
                    () => new ResetHistoryExample()),
                new(
                    "External object descriptor",
                    "Edit the text or size of the preview. The selected object is the WinUI TextBlock itself.",
                    () => new ExternalDescriptorExample()),
                new(
                    "Contextual help", "Focus Quality and press F1. Hide the description pane and try F1 again.",
                    () => new PropertyHelpExample(), preview => ((PropertyHelpExample)preview).TakeSampleControls()),
                new(
                    "Remembering a view", "Filter Layout to width, switch to Output, then return to Layout to recover its filter.",
                    () => new ViewStateExample(), preview => ((ViewStateExample)preview).TakeSampleControls()),
                new(
                    "Classic WinForms style", "Change Text or Width to update the button preview. Choose A-Z to list the same properties alphabetically.",
                    () => new ClassicPropertyGridExample(), preview => ((ClassicPropertyGridExample)preview).TakeSampleControls()),
                new(
                    "Fluent grid", "Change the text or expand Padding to adjust its preview. Turn on Compact rows to compare the spacing.",
                    () => new FluentPropertyGridExample(), preview => ((FluentPropertyGridExample)preview).TakeSampleControls()),
                new(
                    "Comprehensive inspector",
                    "Inspect one card or both. Try custom editors, nested values, view switching, and application-owned undo together.",
                    () => new PropertyGridSample(), preview => ((PropertyGridSample)preview).TakeSampleControls()),
            ], UseExamplePicker: true),
        new(
            "calendar-date-range-picker", "Calendar date range picker",
            "Pick an inclusive range with presets, date limits, and custom flyout content.", "CalendarDateRangePicker", "\uE787",
            "CalendarDateRangePicker calendar date ranges reporting filter presets bounds blackout", "JPSoftworks.DesktopToolkit.Controls",
            "Bind Selection in two-way mode to receive the committed range.", [
                GalleryLink.ForComponentDocumentation("date-time", "#calendardaterangepicker"),
                GalleryLink.ForComponentSource("DateTime"),
                GalleryLink.ForNuGetPackage("JPSoftworks.DesktopToolkit.Controls.DateTime"),
            ], [
                new(
                    "Basic date range", "Choose a start and end date, then apply the range.",
                    () => new BasicCalendarDateRangePickerExample()),
                new(
                    "Custom flyout content", "Add a report header and a switch for previous-period comparison.",
                    () => new CalendarDateRangePickerExample()),
                new(
                    "Date limits and blackout dates",
                    "Try June 10 through June 14 with each blackout policy to see how the counted days change.",
                    () => new DateRangeAvailabilityExample(), preview => ((DateRangeAvailabilityExample)preview).TakeSampleControls()),
                new(
                    "Calendar view style", "Open the picker to change the first day of the week and the number of visible weeks.",
                    () => new DateRangeCalendarStyleExample()),
            ]),
        new(
            "column-list-view", "Column list view",
            "Display a virtualized list with configurable columns and inline editing.", "ColumnListView", "\uE8FD",
            "ColumnListView details table rows sorting resize reorder auto-fit selection checkboxes overlay icons LeadingColumn SelectionCheckBoxes " +
            "drag and drop drag & drop drag-and-drop IsDragHandle PrepareItemDrag",
            "JPSoftworks.DesktopToolkit.Controls",
            "Declare the columns and set ItemsSource. Handle SortRequested to apply the sort to your data.", [
                GalleryLink.ForComponentDocumentation("column-list-view"),
                GalleryLink.ForComponentSource("ColumnListView"),
                GalleryLink.ForNuGetPackage("JPSoftworks.DesktopToolkit.Controls.ColumnListView"),
            ], [
                new(
                    "Project list",
                    "Click a header to sort, drag a divider to resize, or right-click a header for layout options. Select a row and press F2 to edit its name.",
                    () => new ColumnListViewExample()),
                new(
                    "Drag and drop projects",
                    "Drag a project name or team to the review group. To select several rows, drag from blank space, then drag a selected value or choose Use selection.",
                    () => new ColumnListViewDragDropExample(),
                    preview => ((ColumnListViewDragDropExample)preview).TakeSampleControls()),
                new(
                    "Checkboxes over folder icons",
                    "Hover over a row to reveal its checkbox. Select the folder and move the pointer away to keep the checkbox visible.",
                    () => new ColumnListViewOverlayExample(), EstimatedHeight: 560),
            ]),
        new(
            "dialogs", "Dialogs", "Show a confirmation or form in the app or in a separate window.", "Dialogs", "\uE737",
            "Dialog DialogLayout DialogPresenter content confirmation form modal modeless non-modal window find registry filters",
            "JPSoftworks.DesktopToolkit.Controls",
            "Use Dialog for native WinUI buttons or DialogLayout for the same heading and commands in both hosts. " +
            "Both support inline validation.", [
                GalleryLink.ForComponentDocumentation("dialogs"),
                GalleryLink.ForComponentSource("Dialogs"),
                GalleryLink.ForNuGetPackage("JPSoftworks.DesktopToolkit.Controls.Dialogs"),
            ], [
                new("Shared dialog layout", "Clear the file name and choose Export to try inline validation in the Gallery or a modal window.", () => new DialogLayoutExample()),
                new("Find in registry",
                    "Open a non-modal window to keep using the Gallery while you adjust the filters. This sample never accesses the registry.",
                    () => new DialogFindExample()),
                new("Severity and help", "Try the severity icons and help button in either presentation of the shared layout.", () => new DialogSeverityExample()),
                new("Inline validation", "Clear the preset name and choose Create to see how Dialog shows an error and returns focus to the field.", () => new DialogExample()),
            ]),
        new(
            "info-label", "Help Tooltips", "Add a tooltip icon beside a label or other content.", "InfoLabel", "\uE946",
            "InfoLabel info label information help tooltip caption field", "JPSoftworks.DesktopToolkit.Controls",
            "Set InfoLabel.Description to the help text and place the control beside the field or label it describes.", [
                GalleryLink.ForComponentDocumentation("info-label"),
                GalleryLink.ForComponentSource("InfoLabel"),
                GalleryLink.ForNuGetPackage("JPSoftworks.DesktopToolkit.Controls.InfoLabel"),
            ], [
                new("Plain-text tooltip", "Hover over the icon or reach it with Tab.", () => new InfoLabelExample()),
                new("Formatted tooltip", "Use DescriptionContent to add a heading and paragraph.", () => new FormattedInfoLabelExample()),
            ]),
        new(
            "key-visual", "Keyboard Shortcuts", "Display themed keycaps and let users edit keyboard shortcuts.", "KeyVisual", "\uE765",
            "KeyVisual keyboard keycap shortcut hotkey glyph modifier editor capture", "JPSoftworks.DesktopToolkit.Controls",
            "Use ShortcutPresenter to display a shortcut and ShortcutEditor to capture and validate a new one.", [
                GalleryLink.ForComponentDocumentation("key-visual"),
                GalleryLink.ForComponentSource("KeyVisual"),
                GalleryLink.ForNuGetPackage("JPSoftworks.DesktopToolkit.Controls.KeyVisual"),
            ], [
                new(
                    "Keycap styles", "Compare keycap sizes, text, and validation states.", () => new KeyVisualExample(),
                    preview => ((KeyVisualExample)preview).TakeSampleControls()),
                new(
                    "Shortcut settings",
                    "Each action has its own dialog title. Record the other action's shortcut to try replacing it. Ctrl+P is reserved for printing.",
                    () => new ShortcutEditorExample(), preview => ((ShortcutEditorExample)preview).TakeSampleControls()),
                new("Command list", "Align compact keycaps at the trailing edge of command rows.", () => new ShortcutCommandListExample()),
                new("Shortcut help", "Align compact keycaps in a reference list.", () => new ShortcutHelpExample()),
                new(
                    "Async shortcut checks",
                    "In Open launcher, record Ctrl+P for a delayed error or Ctrl+K for a conflict. Switch to Ctrl+J while a check is pending to discard its result.",
                    () => new AsyncShortcutEditorExample()),
            ]),
        new(
            "hex-editor", "Hex Editor", "View and edit bytes in a seekable stream.", "HexEditor", "\uE943",
            "HexEditor HexDocument HexEditorHighlight area highlights hex binary bytes per row offset ASCII editor viewer selection ScrollToOffset " +
            "BytesPerRow BytesPerRowMode ColumnBandSize ByteSeparatorInterval undo redo history",
            "JPSoftworks.DesktopToolkit.Controls",
            "Assign a HexDocument to Document and keep its backing stream open while editing.", [
                GalleryLink.ForComponentDocumentation("hex-editor"),
                GalleryLink.ForComponentSource("HexEditor"),
                GalleryLink.ForNuGetPackage("JPSoftworks.DesktopToolkit.Controls.HexEditor"),
            ], [
                new(
                    "Edit a byte buffer",
                    "Type a hex byte or switch to ASCII with F6. Select a range, then change the bytes per row to see it wrap.",
                    () => new HexEditorExample(), preview => ((HexEditorExample)preview).TakeSampleControls()),
                new(
                    "Highlight byte ranges",
                    "Select bytes in the WAVE file and choose Highlight selection. Move to another byte to see the mark in both panes.",
                    () => new HexEditorHighlightsExample(), EstimatedHeight: 390),
                new(
                    "Inspect a selection",
                    "Select record 17, then scroll to the start. The inspector keeps showing the selected bytes. Choose Show selection to return.",
                    () => new HexEditorSelectionExample(), EstimatedHeight: 430),
                new(
                    "Share a draft and its undo history",
                    "Choose Set to FINAL or type in the first view. Undo and redo the edit to see both views update together.",
                    () => new HexEditorHistoryExample(), EstimatedHeight: 440),
            ]),
        new(
            "markdown-editor", "Markdown editor", "Edit a README on a native Win2D document surface.", "MarkdownEditor", "\uE70F",
            "MarkdownEditor Win2D GitHub rich text editor syntax outline headings lists links images tables Mermaid diagram flowchart accessibility notepad pad",
            "JPSoftworks.DesktopToolkit.Controls", "Bind MarkdownEditor.Text in two-way mode to edit a document.", [
                GalleryLink.ForComponentSource("Markdown"),
            ], [
                new(
                    "Edit a document", "Open a Markdown file from the toolbar or try Insert > Mermaid diagram in the sample below.",
                    () => new MarkdownEditorExample()),
                new(
                    "Live preview", "Expand the read-only viewer and change Count to Photograph in the Mermaid source to update the flowchart.",
                    () => new MarkdownPreviewExample(), EstimatedHeight: 770),
                new("Markdown Pad", "Open the notepad-style README editor in its own window.", () => new MarkdownPadExample()),
            ], IsExperimental: true),
        new(
            "markdown-viewer", "Markdown viewer", "Read and select Markdown in a native WinUI document.", "MarkdownViewer", "\uE8A5",
            "MarkdownViewer markdown readme reader hyperlinks link icons inline tokens person badge context menu registry images tables lists code Mermaid diagram sequence tree view outline table of contents navigation",
            "JPSoftworks.DesktopToolkit.Controls",
            "Share a MarkdownDocumentSnapshot between the viewer and a TreeView bound to its Outline.", [
                GalleryLink.ForComponentSource("Markdown"),
            ], [
                new(
                    "Read a README", "Read the Mermaid sequence diagram or choose a heading in Contents to jump to a section.",
                    () => new MarkdownViewerExample()),
                new(
                    "Link icons and actions",
                    "Hover over Contoso settings to preview the link hint. Select Maya Chen to see her profile or Logo.svg for file details.",
                    () => new MarkdownLinkActionsExample(), EstimatedHeight: 430),
                new("Chat messages", "Write a formatted message and send it to the local conversation.", () => new MarkdownChatExample(), EstimatedHeight: 530),
                new(
                    "Community Toolkit Markdown sample",
                    "Read or edit the original MarkdownTextBlock example and change how its images are sized.",
                    () => new MarkdownToolkitExample(), EstimatedHeight: 680),
            ], IsExperimental: true),
        new(
            "omnibox", "Omnibox", "Search, run scoped commands, or edit and submit an address.", "Omnibox", "\uE721",
            "address bar search suggestions scopes commands query", "JPSoftworks.DesktopToolkit.Controls",
            "Set SuggestionProvider to load results and handle QuerySubmitted. Use DisplayContent to show an address or trail between edits.", [
                GalleryLink.ForComponentDocumentation("omnibox"),
                GalleryLink.ForComponentSource("Omnibox"),
                GalleryLink.ForNuGetPackage("JPSoftworks.DesktopToolkit.Controls.Omnibox"),
            ], [
                new("Search and commands", "Type design to find documents or type > to switch to commands.", () => new OmniboxExample()),
                new("Editable address bar", "Open a child menu or choose Edit text and type a project path. Escape restores the current location.", () => new AddressBarExample()),
            ]),
        new(
            "breadcrumbs-bar", "Breadcrumbs Bar",
            "Navigate a hierarchy with an expandable trail and ancestor overflow.", "BreadcrumbsBar", "\uE8B7",
            "BreadcrumbsBar path navigation hierarchy overflow root child menu MenuOpening MenuFlyout searchable flyout", "JPSoftworks.DesktopToolkit.Controls",
            "Set ItemsSource in root-to-current order and handle ItemInvoked. Use ChildrenProvider for searchable menus or handle MenuOpening to supply a flyout.", [
                GalleryLink.ForComponentDocumentation("breadcrumbs-bar"),
                GalleryLink.ForComponentSource("BreadcrumbsBar"),
                GalleryLink.ForNuGetPackage("JPSoftworks.DesktopToolkit.Controls.BreadcrumbsBar"),
            ], [
                new("Basic navigation", "Select an ancestor to go up the path. Use Home and End to move between the first and last buttons.", () => new BreadcrumbNavigationExample()),
                new("Overflow", "Adjust the width and open the ellipsis to find hidden ancestors.", () => new BreadcrumbOverflowExample()),
                new("Searchable menu", "Open the chevron after Docs and type media to filter the topics.", () => new BreadcrumbSearchableMenuExample()),
                new("Standard menu", "Open the chevron after Workspace. A WinUI MenuFlyout marks the current folder.", () => new BreadcrumbStandardMenuExample()),
                new("Custom root flyout", "Open the folder button to switch workspaces. Pin a workspace to list it first next time.", () => new BreadcrumbCustomFlyoutExample()),
                new("Asynchronous loading", "Open the Projects chevron and press Escape to cancel loading. From Cloud, choose Archive or Offline and open its menu to try an empty folder or an error.", () => new BreadcrumbAsyncExample()),
                new("Breadcrumb layouts", "Compare icon-only, text-only, combined and mixed segments on the same path.", () => new BreadcrumbsExample()),
                new("Styling", "Change the reference version using the accent chevron. The labels and menu buttons have separate styles.", () => new BreadcrumbStylingExample()),
            ]),
        new(
            "searchable-flyouts", "Menus & Dropdowns",
            "Add search to command menus and single-selection dropdowns, including lists with thousands of items.", "SearchableFlyouts", "\uE721",
            "SearchableMenuFlyout SearchableItemsFlyout SearchableDropDown searchable flyouts combo box filter input",
            "JPSoftworks.DesktopToolkit.Controls",
            "Use SearchableMenuFlyout for searchable commands. Bind SearchableDropDown.ItemsSource for a selection list and set ItemTemplate to customize its rows.",
            [
                GalleryLink.ForComponentDocumentation("searchable-flyouts"),
                GalleryLink.ForComponentSource("SearchableFlyouts"),
                GalleryLink.ForNuGetPackage("JPSoftworks.DesktopToolkit.Controls.SearchableFlyouts"),
            ], [
                new(
                    "SearchableMenuFlyout", "Filter native commands, toggles, and nested menus. Try duplicate or bookmark.",
                    () => new SearchableMenuFlyoutExample()),
                new(
                    "SearchableItemsFlyout",
                    "Search commands and 10,000 recent documents. Try recent 00042 to see the result count change.",
                    () => new SearchableItemsFlyoutExample()),
                new(
                    "Right-click context menu", "Right-click Project notes.docx and search for location to find Copy path.",
                    () => new SearchableContextMenuExample()),
                new(
                    "Search a submenu", "Open Document formats and search for portable. Each submenu has its own filter.",
                    () => new SearchableSubmenuExample()),
                new(
                    "Replace a file menu",
                    "Compare the built-in and searchable versions of the same file menu. Both share commands and favorite state.",
                    () => new MenuFlyoutReplacementExample()),
                new(
                    "SearchableDropDown", "Filter a list and commit a single selection with the keyboard or pointer.",
                    () => new SearchableDropDownExample()),
                new(
                    "SearchableDropDown with icons", "Filter save locations by name. The selected location keeps its icon.",
                    () => new SearchableDropDownIconsExample()),
            ]),
        new(
            "notifications", "In-App Notifications",
            "Show timed notifications and persistent alerts over app content.", "Notifications", "\uEA8F",
            "NotificationHost NotificationSession in-app alerts toast warning progress history", "JPSoftworks.DesktopToolkit.Controls",
            "Place a NotificationHost over a bounded content area and attach a NotificationSession.", [
                GalleryLink.ForComponentDocumentation("notifications"),
                GalleryLink.ForComponentSource("Notifications"),
                GalleryLink.ForNuGetPackage("JPSoftworks.DesktopToolkit.Controls.Notifications"),
            ], [
                new(
                    "Notification host", "Show a timed notice, retry a persistent alert, update progress, or review the stack and history.",
                    () => new NotificationHostExample(), preview => ((NotificationHostExample)preview).TakeSampleControls()),
                new(
                    "Styles and placement", "Choose a style and move the notification within the preview.",
                    () => new NotificationAppearanceExample(), preview => ((NotificationAppearanceExample)preview).TakeSampleControls()),
                new(
                    "Cancellable export", "Start an export, hide its progress, then use Show progress to bring it back. You can cancel at any time.",
                    () => new NotificationProgressExample(), preview => ((NotificationProgressExample)preview).TakeSampleControls()),
            ]),
        new(
            "toasts", "Toast Windows",
            "Show acrylic toast windows that follow the Windows on-screen indicator position.", "ToastWindows", "\uE91C",
            "Toasts ToastWindow toast notification position acrylic banner overlay", "JPSoftworks.DesktopToolkit.ToastWindows",
            "Create a ToastWindow for the calling window. Set Position to an explicit placement or UseSystemSettings to follow Windows.", [
                GalleryLink.ForComponentDocumentation("toasts"),
                GalleryLink.ForComponentSource("Toasts"),
                GalleryLink.ForNuGetPackage("JPSoftworks.DesktopToolkit.ToastWindows"),
            ], [
                new(
                    "Toast preview", "Show a toast with or without an action using the preview options.", () => new ToastWindowExample(),
                    preview => ((ToastWindowExample)preview).TakeSampleControls()),
                new(
                    "Toast position setting", "Save a position or follow the Windows on-screen indicator setting.",
                    () => new ToastPositionSettingsExample()),
            ]),
    ];

    private static GalleryDestination[] Controls { get; } = Components.Select(component => component.Destination).ToArray();

    private static GalleryDestination[] Styles { get; } =
    [
        new(
            "Pill search box", typeof(PillSearchBoxStylePage), "Give a WinUI search field a pill shape and a leading magnifier.",
            "styles PillSearchBoxStyle search box AutoSuggestBox", "PillSearchBox", "\uE721"),
        new(
            "Store navigation view", typeof(StoreNavigationViewStylePage), "Use the compact left navigation rail.",
            "styles StoreNavigationViewStyle NavigationView Microsoft Store rail menu footer", "StoreNavigationView", "\uE700"),
    ];

    private static GalleryDestination[] Charts { get; } =
    [
        new(
            "Live area graph", typeof(LiveAreaGraphPage), "Show live readings or a compact sparkline.", "live streaming sparkline",
            "LiveAreaGraph"),
        new(
            "Line chart", typeof(LineChartPage), "Plot numeric or time-based series with zoom and selection.",
            "timeline time series stacked area", "LineChart"),
        new(
            "Scatter chart", typeof(ScatterChartPage), "Compare paired measurements and spot outliers.", "points numeric",
            "ScatterChart"),
        new(
            "Spider chart", typeof(SpiderChartPage), "Compare several metrics on shared radial axes.", "radar",
            "SpiderChart"),
        new(
            "Heatmap", typeof(HeatmapChartPage), "Show a matrix of values or a calendar of activity.", "matrix calendar contributions",
            "HeatmapChart"),
        new(
            "Sankey chart", typeof(SankeyChartPage), "Follow weighted flows between sources and destinations.", "flow network ribbons",
            "SankeyChart"),
        new(
            "Funnel chart", typeof(FunnelChartPage), "Compare counts and conversion through ordered stages.", "conversion stages pipeline",
            "FunnelChart"),
        new(
            "Treemap", typeof(TreemapChartPage), "Compare folder sizes and drill into nested groups.", "tree hierarchy folder size",
            "Treemap"),
        new(
            "Icicle", typeof(IcicleChartPage), "Explore a hierarchy in horizontal or vertical bands.", "tree hierarchy folder size",
            "Icicle"),
        new(
            "Sunburst", typeof(SunburstChartPage), "Explore nested groups in concentric rings.", "tree hierarchy radial folder size",
            "Sunburst"),
        new(
            "Bar chart", typeof(BarChartPage), "Compare categories with grouped, stacked, or 100% bars.", "stacked grouped columns",
            "BarChart"),
        new(
            "Usage bar", typeof(VerticalUsageBarPage), "Show capacity or composition in a compact meter.",
            "segmented meter storage composition", "UsageBar"),
        new(
            "Radial gauge", typeof(RadialGaugePage), "Show a value along an arc with threshold bands.", "meter dial threshold",
            "RadialGauge"),
        new(
            "Doughnut and pie", typeof(DoughnutGraphPage), "Show parts of a whole as a ring or a filled pie.", "donut pie slices",
            "Doughnut"),
        new(
            "Chart legends", typeof(ChartLegendsPage), "Move a chart legend or place it in a separate panel.",
            "legend placement detached sidebar series key", "ChartLegends", "\uE8FD"),
    ];

    private static GalleryDestination[] Scenarios { get; } =
    [
        new(
            "Dashboard widgets", typeof(DashboardWidgetsPage), "Build compact tiles for memory and service metrics.", "tiles sparkline",
            "DashboardWidgets", "\uE8A9"),
        new(
            "System monitor", typeof(SystemMonitorPage), "Chart live CPU, memory, and network activity.", "CPU memory performance",
            "SystemMonitor"),
        new(
            "Memory analysis", typeof(MemoryAnalysisPage), "Explore linked heap timelines and inspect a selected range.",
            "heap timeline zoom selection", "MemoryAnalysis"),
        new(
            "Sales performance", typeof(SalesPerformancePage), "Compare revenue, monthly variance, and return rates.",
            "business revenue dashboard", "SalesPerformance"),
        new(
            "Web analytics", typeof(WebAnalyticsPage), "Explore traffic, acquisition, and checkout for a fictional shop.",
            "google analytics sessions ecommerce conversion engagement", "WebAnalytics", "\uE774"),
    ];

    public static GallerySection[] Sections { get; } =
    [
        new("Controls", Controls),
        new("Styles", Styles),
        new("Charts", Charts),
        new("Scenarios", Scenarios),
    ];

    private static GalleryDestination[] SearchDestinations { get; } =
    [
        .. Controls,
        .. Styles,
        Charts.Single(chart => chart.PageType == typeof(LineChartPage)) with { Title = "Charts", SearchTerms = "charts graphs" },
        .. Charts,
        .. Scenarios,
    ];

    public static IEnumerable<GalleryDestination> Search(string query)
    {
        string[] words = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            return [];
        }

        return SearchDestinations
            .Where(destination => words.All(word =>
                destination.DisplayTitle.Contains(word, StringComparison.OrdinalIgnoreCase)
                || destination.SearchTerms.Contains(word, StringComparison.OrdinalIgnoreCase))).OrderByDescending(destination =>
                destination.Title.Equals(query.Trim(), StringComparison.OrdinalIgnoreCase)
                || destination.DisplayTitle.Equals(query.Trim(), StringComparison.OrdinalIgnoreCase));
    }
}
