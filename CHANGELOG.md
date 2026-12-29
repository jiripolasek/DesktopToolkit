# Changelog

## 0.1.0-preview.7

### Markdown editor and viewer

- **Rebuild assemblies that set `MarkdownConfiguration.BlockExtensions`.** The accessor changed from `init` to `set` for XAML support. Existing C# initializers still work. If your app pins YamlDotNet, update the pin to 18.1.2 or later or remove it before restoring.
- **Check custom image providers.** The viewer can cancel requests during scrolling and now times out after 30 seconds, including time spent waiting for consent. Honor the cancellation token, return a fresh stream per request and [adjust the timeout](components/Markdown/src/README.md#preload-images-in-the-viewer) when needed.
- Set `IsImagePreloadingEnabled="True"` to fetch nearby images in the viewer. Both controls show loading and failure states. [Retry a failed image in the editor](components/Markdown/src/README.md#edit-while-images-load) without changing the document or undo history. Inline SVGs stay visible during reflow.
- Render inline and display LaTeX offline with the optional [Math for Markdown package](components/Markdown.Math/src/README.md). Set `MathRenderer` before loading the document. Math stays off by default.
- Apply [FluentMarkdownResources](components/Markdown/src/README.md#customize-the-viewer) to either control or customize headings, bullets and inline code. GitHub styling remains the default.
- The open Find bar now refreshes its prompts, match count and accessibility labels when the language changes. The search stays in place.

### Charts

- **Review series colors after upgrading.** `Default`, `Sunset` and `Papaya` now have six entries. Built-in categorical palettes vary lightness for two more passes. Set `PaletteCycleMode="Repeat"` for exact repeats of the new base colors. See [color palettes](components/Charts/src/README.md#color-palettes) to keep the previous cycle length.
- Try `Signal`, `Prism` and `Aurora` for categories. Share a `ChartPaletteMap` to keep colors stable when series move between charts or snapshots.
- Use `Tide`, `Balance` or `ActivityGreen` with theme-aware numeric scales. Compare swatches, color vision previews and contrast in the Gallery.
- Use [XAML markup extensions](components/Charts/src/README.md#chart-markup-extensions) for chart values and styles. Declare [reference lines, bands and milestones](components/Charts/src/README.md#inline-marks) alongside the data. Inline fills and strokes follow the chart's theme.
- Fixed a crash when a `LiveAreaGraph` canvas was being torn down.

### Dialogs

- **Rebuild direct and Controls bundle consumers.** Replace `DialogLayout` and `DialogPresenter` with `Dialog` and the owner extensions. Replace `Body` and `BodyTemplate` with `Content` and `ContentTemplate`. Check [button defaults, validation and resource changes](components/Dialogs/src/README.md#migrating-from-preview6).
- Use one XAML definition for in-app, modal and modeless dialogs. Configure the heading, caption, dimming and scrolling on `Dialog`. Set `DialogWidth` and `DialogHeight` to size the visible surface.
- Call `ShowAsync(owner)` or `ShowWindowAsync(owner)` on a WinUI `ContentDialog`. Repeating a modeless call for the same instance and owner brings the open window forward.
- Call `ShowModalAsync(owner)` on an app-defined WinUI `Window` to keep its own content and title bar.

### Property Grid

- The grid now [localizes built-in validation messages](components/PropertyGrid/src/README.md#localizing-the-inspector) in rows and UI Automation help text. Messages from your app stay as supplied.

### Gallery

- Expand **Controls**, **Styles**, **Charts** and **Scenarios** independently. Search and Back reveal the selected sample in the tree. The Back and menu buttons now use WinUI animations.
- Under **Markdown editor**, try **Math equations** and **Custom styling**.
- Updated the translated bar, line and scatter chart instructions to explain how to preview theme changes.

## 0.1.0-preview.6

### Upgrading from preview.5

- **Rebuild apps and libraries that use Charts, `ShortcutPresenter`, or `ShortcutEditor`**, including through the Controls bundle. Update chart property names and bindings using the [Charts migration guide](components/Charts/src/README.md#migrating-from-preview5). The shortcut controls now derive from `Control`. Replace custom `UserControl.Content` with a [control template](components/KeyVisual/src/README.md#shortcut-control-templates).
- **Check custom templates and resource overrides.** Review [renamed parts, styles, and resource keys](eng/STYLING-MIGRATION.md). Click-only parts accept `ButtonBase` and chart legend panels accept `Panel`.
- `RadialGauge.IndicatorBrush` now defaults to null. The default template still draws an accent arc. A copied preview.5 template falls back to `Foreground` when no color is supplied. [Set the brush explicitly or update the template](components/Charts/src/README.md#migrating-from-preview5).
- Keep direct toolkit references at the same version, including Core and Searchable Flyouts when using the new controls.

### New controls and packages

- **Dialogs** shares form content, validation, and actions across in-app dialogs and owned modal or modeless windows. Try the Gallery builder to preview a dialog with a subject and severity.
- **BreadcrumbsBar** offers ancestor overflow and searchable child menus. Supply a standard or custom flyout with `MenuOpening`. Use `BreadcrumbMenuButton` in replacement templates for accessible menu expansion.
- **Omnibox** supports asynchronous suggestions, scopes, commands, and editable locations. Use it alone or pair it with BreadcrumbsBar. The Controls bundle includes Dialogs, BreadcrumbsBar, and Omnibox.
- **In-App Notifications** adds a standalone host for timed notices, persistent alerts, progress, and recent-message history.
- **Markdown** renders diagrams offline with the optional [Mermaid package](components/Markdown.Mermaid/src/README.md#installation). Apps can also [register inline tokens](components/Markdown/src/README.md#register-inline-tokens) and customize links.

### Charts, editing, and interaction

- **Charts** supports [declaring data in XAML](components/Charts/src/README.md#declare-a-chart-in-xaml), shared color palettes, selection, and [linked interactions](components/Charts/src/README.md#linking-filtering-and-updating-data). Use bindings to update individual values or supply a snapshot for larger datasets.
- **ColumnListView** can [drag selected rows](components/ColumnListView/src/README.md#drag-selected-rows). Header dividers resize columns again, and renaming preserves row height and text alignment.
- **Hex Editor** lets you [set the number of bytes per row](components/HexEditor/src/README.md#bytes-per-row) or fit the width automatically. Focus styling stays visible while the context menu is open.
- **Searchable Flyouts** adds `ReserveListSpaceOnOpen` for asynchronously populated menus. Disabled dropdowns stay closed, and Omnibox restores the draft after a rejected suggestion.
- Custom PropertyGrid headers can omit columns. Notification history preserves app-supplied children, and Omnibox keeps its native clear button when a windowed template omits the replacement.
- Markdown fixes selection crashes in long unbroken text and releases offscreen emoji drawing resources. Store navigation honors foreground overrides. Markdown selection, Find, Mermaid overlays, and calendar range markers follow theme and contrast changes.

### Gallery and documentation

- Built-in control text and the Gallery are available in 14 languages. Change the Gallery language under **Settings > Appearance > App language**. Use **Examples** to jump to a sample.
- The [redesigned documentation site](https://desktoptoolkit.jiripolasek.com/) includes Gallery screenshots and scenarios, a [filterable control catalog](https://desktoptoolkit.jiripolasek.com/catalog/) and search across guides and API reference pages.

## 0.1.0-preview.5

- **ColumnListView** adds a virtualized WinUI list with resizable, reorderable, and hideable columns, multi-selection, and inline editing. Try it in the Gallery or reference it directly or through the **Controls** bundle.
- **Hex Editor** displays and edits binary data in a seekable stream. It supports 64-bit offsets, hex and ASCII editing, fixed-length editing, and read-only viewing. Try the editable byte buffer in the Gallery.
- **Markdown links** can show glyph, bitmap, or SVG icons in the viewer and editor. Hosts can customize hover colors and underlines, and add actions to the viewer's link context menu. Image icons load when their links enter view. Try **Markdown viewer > Link icons and actions** in the Gallery. [Link customization guide](components/Markdown/src/README.md#customize-links)
- **Markdown viewer** can scroll with its parent `ScrollViewer` or `ScrollView` when the viewer has no height limit. This lets long Markdown replies flow with the conversation while keeping rendering virtualized.

## 0.1.0-preview.4

- **Property Grid** adds a WinUI inspector for one or more objects, with nested editing, mixed values, reset to default, and application-owned undo. Install it on its own or through the **Controls** bundle. Both include the portable Property Editing package and its AOT-friendly source generator.
- **WinUI Styles** adds `StoreNavigationViewStyle`, the compact left navigation rail in Microsoft Store style. Try it in the Gallery under **Styles > Store navigation view**.
- **Markdown Editor and Viewer** provides `MarkdownEditor` and `MarkdownViewer`, native controls for GitHub README-style Markdown. Both draw from one shared Win2D layout, virtualize large documents, and support Find, custom templates, a centered reading column with `MaxContentWidth`, and a `LineSpacingScale` resource.
    - **Editing.** The editor works directly on the formatted document, including tables and collapsible sections. Six-dot handles select, move, and re-nest blocks, also inside quotes and alerts, with block commands on right-click. Dragging near the top or bottom edge scrolls the document. Table edge (+) handles insert rows and columns, and a selection across cells copies as a rectangle. Style and list shortcuts apply to every selected block, and Replace All is a single undo step.
    - **Commands and shortcuts.** Host menus can call `Cut`, `Copy`, `PasteAsync`, `PastePlainTextAsync`, `SelectAll`, `ClearFormatting`, `InsertTable`, `InsertImageAsync`, and `ExecuteCommand`, and each command reports its result. `MarkdownEditor.Shortcuts` is a table that hosts can rebind, clear, and reset. Paragraph styles use Ctrl+Alt+0 through Ctrl+Alt+6 with the left Alt key, so AltGr still types characters.
    - **Host integration.** `MarkdownConfiguration` handles links and images, sizes images, and limits formatting with `FormattingPolicy`. `MarkdownFormatting.StripDisallowed` cleans imported drafts. Hosts can render custom blocks, read a read-only document model, use source offsets for selections and search results, and build toolbars from `Formatting`. Images can be staged in the host's own store, and only the assets a revision uses are exported. `ScrollAnchor`, `ScrollToAnchor`, and `ViewportChanged` keep a viewer preview in step with the editor.
    - **Chat.** With `IsCompact`, the editor becomes a message composer with standard Tab navigation, and a viewer sizes itself to fit a message bubble.
    - **SVG.** A built-in Windows renderer displays vector images. Hosts can supply their own renderer through `IMarkdownSvgRenderer`.
- **Markdown add-ons** are optional packages for both controls:
    - **Lexilla Highlighting for Markdown** highlights code in seven languages with WinUIEdit colors.
    - **GEmojiSharp Provider for Markdown** adds GitHub emoji shortcodes and artwork.
    - **Skia SVG Renderer for Markdown** renders SVGs with text, such as README badges, which the built-in renderer can't draw.
- **Gallery** adds Markdown editor, viewer, live preview, and chat examples. It also opens **Markdown Pad** in its own window: a notepad-style README editor with a live preview that keeps each file's encoding and line endings.

## 0.1.0-preview.3

- `SearchableItemsFlyout` and the flyout in `SearchableDropDown` now stay inside the XAML root by default. To allow window overflow, set `ShouldConstrainToRootBounds="False"` on the flyout.
- Submenus inherit placement from their parent. Set `ShouldConstrainToRootBounds` on a group's `SearchableFlyoutItem` to override it, or call `ClearRootBoundsOverride()` to restore inheritance. The placement setting works in trimmed and Native AOT .NET 8 apps.
- Closing a searchable flyout detaches its timers and presenter handlers and releases its owned acrylic resources. Windowed siblings reuse a submenu popup. On released WinUI versions, a discarded windowed menu can still retain hidden popup windows longer than stock `MenuFlyout`. [Known windowed popup issue](https://github.com/jiripolasek/DesktopToolkit/issues/6)
- The Gallery and development apps now reference the Windows App SDK components they use. The Gallery ships portable Native AOT and single-file downloads for x64 and ARM64.

## 0.1.0-preview.2

Initial preview of JPSoftworks Desktop Toolkit for WinUI 3.

- **Controls** bundles Date and Time Controls, InfoLabel, KeyVisual, Searchable Flyouts, and WinUI Styles for .NET 8 and later.
- **Date and Time Controls** supports presets, blackout policies, custom flyout content, and calendar styling.
- **InfoLabel** shows plain-text and formatted help beside a field or label.
- **KeyVisual** displays keycaps and lets users edit keyboard shortcuts.
- **Searchable Flyouts** filters commands and choices in menus, flyouts, and dropdowns.
- **Trimmed .NET 10 builds**. Apps using any Desktop Toolkit WinUI package can set `WindowsSdkPackageMinimumRevision` to `87` if a trimmed publish reports `IL2081` in Windows SDK projection code. Searchable Flyouts and Controls now rely on the app's projection setting, so apps that relied on the automatic override may need this property.
- **WinUI Styles** includes `PillSearchBoxStyle` in `Themes/PillSearchBoxStyle.xaml`.
- **Charts** provides interactive charts, usage meters, gauges, and detached legends.
- **Toast Windows** shows acrylic in-app notifications.
- **Gallery** includes live examples with source code and self-contained x64 and ARM64 ZIPs.
- The documentation site provides package guides and an API reference. [Documentation](https://desktoptoolkit.jiripolasek.com/)
