<div align="center">

<img src="art/toolkit-icon.png" alt="" width="128" height="128">

<h1>JPSoftworks Desktop Toolkit<br/><small>for WinUI</small></h1>

<p><a href="https://desktoptoolkit.jiripolasek.com/"><strong>Documentation and API reference</strong></a></p>

</div>

Build WinUI 3 desktop apps with [reusable controls and styles](#controls-and-styles), [Markdown editing and viewing](#markdown), [interactive charts](#charts), and [in-app toast windows](#toast-windows). The toolkit controls support Native AOT and trimming.

## Gallery

<div align="center">
<img src="art/gallery.png" alt="Overlapping Gallery screenshots showing the Desktop Toolkit banner, a Sankey chart, a searchable menu with its filter at the top, and an expanded date range picker">
</div>

Try live examples and view their source code in the Gallery.

<p align="center">
  &nbsp;&nbsp;<a href="https://apps.microsoft.com/detail/9phsgj3drg1q?referrer=appbadge&amp;mode=full" target="_blank" rel="noopener noreferrer"><picture><source
    media="(prefers-color-scheme: dark)" srcset="https://get.microsoft.com/images/en-us%20light.svg"><img
    src="https://get.microsoft.com/images/en-us%20dark.svg" width="200" align="middle" alt="Get the Gallery from the Microsoft Store"></picture></a>&nbsp;&nbsp;
  &nbsp;&nbsp;<a href="https://github.com/jiripolasek/DesktopToolkit/releases"><picture><source
    media="(prefers-color-scheme: dark)" srcset="art/github-releases-light.svg"><img
    src="art/github-releases.svg" width="200" align="middle" alt="Download the portable Gallery ZIP from GitHub Releases"></picture></a>&nbsp;&nbsp;
</p>

For the portable version, choose the x64 or ARM64 ZIP, extract the entire archive, and run `JPSoftworks.DesktopToolkit.Gallery.exe`.

## NuGet packages

Badges show the latest published NuGet versions. The guides follow the source on `main`. See [the changelog](CHANGELOG.md) before trying newer examples.

### Controls bundle and included packages

| Component guide | NuGet package ID | Version |
| --- | --- | --- |
| <img src="art/package-icons/box_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [Controls bundle](components/Controls/src/README.md) | `JPSoftworks.DesktopToolkit.Controls` | [![Controls bundle on NuGet](https://img.shields.io/nuget/vpre/JPSoftworks.DesktopToolkit.Controls?style=flat-square)](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.Controls) |
| <img src="art/package-icons/table_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [ColumnListView](components/ColumnListView/src/README.md) | `JPSoftworks.DesktopToolkit.Controls.ColumnListView` | [![ColumnListView on NuGet](https://img.shields.io/nuget/vpre/JPSoftworks.DesktopToolkit.Controls.ColumnListView?style=flat-square)](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.Controls.ColumnListView) |
| <img src="art/package-icons/calendar_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [Date and Time Controls](components/DateTime/src/README.md) | `JPSoftworks.DesktopToolkit.Controls.DateTime` | [![Date and Time Controls on NuGet](https://img.shields.io/nuget/vpre/JPSoftworks.DesktopToolkit.Controls.DateTime?style=flat-square)](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.Controls.DateTime) |
| <img src="art/package-icons/alert_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [Dialogs](components/Dialogs/src/README.md) | `JPSoftworks.DesktopToolkit.Controls.Dialogs` | [![Dialogs on NuGet](https://img.shields.io/nuget/vpre/JPSoftworks.DesktopToolkit.Controls.Dialogs?style=flat-square)](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.Controls.Dialogs) |
| <img src="art/package-icons/info_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [InfoLabel](components/InfoLabel/src/README.md) | `JPSoftworks.DesktopToolkit.Controls.InfoLabel` | [![InfoLabel on NuGet](https://img.shields.io/nuget/vpre/JPSoftworks.DesktopToolkit.Controls.InfoLabel?style=flat-square)](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.Controls.InfoLabel) |
| <img src="art/package-icons/keyboard_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [KeyVisual](components/KeyVisual/src/README.md) | `JPSoftworks.DesktopToolkit.Controls.KeyVisual` | [![KeyVisual on NuGet](https://img.shields.io/nuget/vpre/JPSoftworks.DesktopToolkit.Controls.KeyVisual?style=flat-square)](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.Controls.KeyVisual) |
| <img src="art/package-icons/box_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [Breadcrumbs Bar](components/BreadcrumbsBar/src/README.md) | `JPSoftworks.DesktopToolkit.Controls.BreadcrumbsBar` | [![Breadcrumbs Bar on NuGet](https://img.shields.io/nuget/vpre/JPSoftworks.DesktopToolkit.Controls.BreadcrumbsBar?style=flat-square)](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.Controls.BreadcrumbsBar) |
| <img src="art/package-icons/search_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [Omnibox](components/Omnibox/src/README.md) | `JPSoftworks.DesktopToolkit.Controls.Omnibox` | [![Omnibox on NuGet](https://img.shields.io/nuget/vpre/JPSoftworks.DesktopToolkit.Controls.Omnibox?style=flat-square)](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.Controls.Omnibox) |
| <img src="art/package-icons/settings_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [Property Grid](components/PropertyGrid/src/README.md) | `JPSoftworks.DesktopToolkit.Controls.PropertyGrid` | [![Property Grid on NuGet](https://img.shields.io/nuget/vpre/JPSoftworks.DesktopToolkit.Controls.PropertyGrid?style=flat-square)](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.Controls.PropertyGrid) |
| <img src="art/package-icons/search_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [Searchable Flyouts](components/SearchableFlyouts/src/README.md) | `JPSoftworks.DesktopToolkit.Controls.SearchableFlyouts` | [![Searchable Flyouts on NuGet](https://img.shields.io/nuget/vpre/JPSoftworks.DesktopToolkit.Controls.SearchableFlyouts?style=flat-square)](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.Controls.SearchableFlyouts) |
| <img src="art/package-icons/paint_brush_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [WinUI Styles](components/Styles/src/README.md) | `JPSoftworks.DesktopToolkit.Styles` | [![WinUI Styles on NuGet](https://img.shields.io/nuget/vpre/JPSoftworks.DesktopToolkit.Styles?style=flat-square)](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.Styles) |

### Other packages

| Component guide | NuGet package ID | Version |
| --- | --- | --- |
| <img src="art/package-icons/document_text_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [Markdown](components/Markdown/src/README.md) | `JPSoftworks.DesktopToolkit.Controls.Markdown` | [![Markdown on NuGet](https://img.shields.io/nuget/vpre/JPSoftworks.DesktopToolkit.Controls.Markdown?style=flat-square)](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.Controls.Markdown) |
| <img src="art/package-icons/emoji_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [GEmojiSharp](components/Markdown.GEmojiSharp/src/README.md) | `JPSoftworks.DesktopToolkit.Controls.Markdown.GEmojiSharp` | [![GEmojiSharp on NuGet](https://img.shields.io/nuget/vpre/JPSoftworks.DesktopToolkit.Controls.Markdown.GEmojiSharp?style=flat-square)](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.Controls.Markdown.GEmojiSharp) |
| <img src="art/package-icons/code_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [Lexilla](components/Markdown.Lexilla/src/README.md) | `JPSoftworks.DesktopToolkit.Controls.Markdown.Lexilla` | [![Lexilla on NuGet](https://img.shields.io/nuget/vpre/JPSoftworks.DesktopToolkit.Controls.Markdown.Lexilla?style=flat-square)](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.Controls.Markdown.Lexilla) |
| <img src="art/package-icons/image_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [Math](components/Markdown.Math/src/README.md) | `JPSoftworks.DesktopToolkit.Controls.Markdown.Math` | [![Math on NuGet](https://img.shields.io/nuget/vpre/JPSoftworks.DesktopToolkit.Controls.Markdown.Math?style=flat-square)](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.Controls.Markdown.Math) |
| <img src="art/package-icons/image_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [Mermaid](components/Markdown.Mermaid/src/README.md) | `JPSoftworks.DesktopToolkit.Controls.Markdown.Mermaid` | [![Mermaid on NuGet](https://img.shields.io/nuget/vpre/JPSoftworks.DesktopToolkit.Controls.Markdown.Mermaid?style=flat-square)](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.Controls.Markdown.Mermaid) |
| <img src="art/package-icons/image_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [Skia SVG](components/Markdown.Skia/src/README.md) | `JPSoftworks.DesktopToolkit.Controls.Markdown.Skia` | [![Skia SVG on NuGet](https://img.shields.io/nuget/vpre/JPSoftworks.DesktopToolkit.Controls.Markdown.Skia?style=flat-square)](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.Controls.Markdown.Skia) |
| <img src="art/package-icons/edit_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [Property Editing](components/PropertyGrid/packages/PropertyEditing/src/README.md) | `JPSoftworks.DesktopToolkit.PropertyEditing` | [![Property Editing on NuGet](https://img.shields.io/nuget/vpre/JPSoftworks.DesktopToolkit.PropertyEditing?style=flat-square)](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.PropertyEditing) |
| <img src="art/package-icons/data_bar_vertical_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [Charts](components/Charts/src/README.md) | `JPSoftworks.DesktopToolkit.Controls.Charts` | [![Charts on NuGet](https://img.shields.io/nuget/vpre/JPSoftworks.DesktopToolkit.Controls.Charts?style=flat-square)](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.Controls.Charts) |
| <img src="art/package-icons/code_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [Hex Editor](components/HexEditor/src/README.md) | `JPSoftworks.DesktopToolkit.Controls.HexEditor` | [![Hex Editor on NuGet](https://img.shields.io/nuget/vpre/JPSoftworks.DesktopToolkit.Controls.HexEditor?style=flat-square)](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.Controls.HexEditor) |
| <img src="art/package-icons/alert_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [In-App Notifications](components/Notifications/src/README.md) | `JPSoftworks.DesktopToolkit.Controls.Notifications` | [![In-App Notifications on NuGet](https://img.shields.io/nuget/vpre/JPSoftworks.DesktopToolkit.Controls.Notifications?style=flat-square)](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.Controls.Notifications) |
| <img src="art/package-icons/alert_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [Toast Windows](components/Toasts/src/README.md) | `JPSoftworks.DesktopToolkit.ToastWindows` | [![Toast Windows on NuGet](https://img.shields.io/nuget/vpre/JPSoftworks.DesktopToolkit.ToastWindows?style=flat-square)](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.ToastWindows) |
| <img src="art/package-icons/settings_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [Core](components/Core/src/README.md) | `JPSoftworks.DesktopToolkit.Core` | [![Core on NuGet](https://img.shields.io/nuget/vpre/JPSoftworks.DesktopToolkit.Core?style=flat-square)](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.Core) |

## Components

### Controls and styles

The [Controls bundle](components/Controls/src/README.md) installs the packages below together.

- **Searchable Flyouts** adds filtering to command menus and dropdowns, including virtualized lists for large item sets.
- **KeyVisual** renders keycaps, presents shortcuts inline, and lets users capture and edit keyboard shortcuts.
- **CalendarDateRangePicker** selects date ranges with presets and customizable flyout content.
- **ColumnListView** displays virtualized rows with configurable columns, multi-selection, and inline editing.
- **Dialogs** lets you define a form or message once with `Dialog` and show it in the app or in a modal or modeless window. [Migrate from preview.6](components/Dialogs/src/README.md#migrating-from-preview6).
- **InfoLabel** adds a native help tooltip beside a field or label.
- **Breadcrumbs Bar** displays a hierarchy with searchable child menus and overflow.
- **Omnibox** supports search, scoped commands, and editable locations. Put a BreadcrumbsBar in its display slot to make an editable address bar.
- **Property Grid** groups editable properties by category and shows which values differ across selected objects.
- **WinUI Styles** includes a pill-shaped search box with a leading magnifier and a Microsoft Store-style navigation rail.

### Property Grid

Give a WinUI editor an inspector for one object or a selection. Expand a nested value, replace an editor with a template, and add each completed change to the application's undo history. The [Property Grid guide](components/PropertyGrid/src/README.md) includes runnable Gallery examples. Use [Property Editing](components/PropertyGrid/packages/PropertyEditing/src/README.md) to define and test inspected types in plain .NET.

### Markdown

Use the [Markdown editor and viewer](components/Markdown/src/README.md) to edit formatted Markdown or render it in a read-only view. Both controls support large documents, tables, and Find. Optional packages add [GitHub emoji](components/Markdown.GEmojiSharp/src/README.md), [code highlighting](components/Markdown.Lexilla/src/README.md), [math](components/Markdown.Math/src/README.md), [Mermaid diagrams](components/Markdown.Mermaid/src/README.md), and [SVG text rendering](components/Markdown.Skia/src/README.md).

### Charts

Build dashboards and data views with [Charts](components/Charts/src/README.md). Compare series with bar, line, and scatter charts. Show flows and hierarchies with Sankey charts, treemaps, and sunbursts. Monitor changing values with live area graphs, usage meters, and radial gauges.

### In-App Notifications

Show [notifications and alerts](components/Notifications/src/README.md) over app content. A standalone host presents timed messages, persistent alerts, actions, progress, and recent-message history.

### Toast Windows

Show save confirmations, status messages, or a report link with [Toast Windows](components/Toasts/src/README.md). These acrylic windows open without taking keyboard focus, dismiss automatically, and can include an action button. They follow the Windows on-screen indicator position by default.

## Installation

Use `--prerelease` to install the latest compatible preview from your configured NuGet sources. Run the command again to update an existing reference.

Run the commands for the packages you want to use from your WinUI app project. The Controls bundle supports .NET 8, .NET 10, and .NET 11 on Windows 10 version 2004 or later. See the package guides above for individual requirements.

```powershell
dotnet add package JPSoftworks.DesktopToolkit.Controls --prerelease
dotnet add package JPSoftworks.DesktopToolkit.Controls.Markdown --prerelease
dotnet add package JPSoftworks.DesktopToolkit.Controls.HexEditor --prerelease
dotnet add package JPSoftworks.DesktopToolkit.Controls.Charts --prerelease
dotnet add package JPSoftworks.DesktopToolkit.ToastWindows --prerelease
```

BreadcrumbsBar, CalendarDateRangePicker, ColumnListView, Dialog, InfoLabel, KeyVisual, NotificationHost, Omnibox, PropertyGrid, and Searchable Flyouts share `xmlns:controls="using:JPSoftworks.DesktopToolkit.Controls"`. Property Grid models and descriptors use `JPSoftworks.DesktopToolkit.PropertyEditing`. Charts uses `xmlns:charts="using:JPSoftworks.DesktopToolkit.Charts"`. [Controls usage examples](components/Controls/src/README.md#usage)

Keep all direct Toolkit references at the same version. The [new Dialog API](components/Dialogs/src/README.md#installation), [Charts markup extensions](components/Charts/src/README.md#installation) and [Markdown math renderer](components/Markdown.Math/src/README.md#installation) require preview.7 or later.

## Localize the controls

The controls below use the app's language for built-in labels, messages, and accessibility text. English (`en-US`) is the default and embedded fallback. The libraries also include Czech (`cs-CZ`), German (`de-DE`), Spanish (`es-ES`), French (`fr`), Italian (`it-IT`), Japanese (`ja-JP`), Korean (`ko-KR`), Dutch (`nl-NL`), Polish (`pl-PL`), Brazilian Portuguese (`pt-BR`), European Portuguese (`pt-PT`), Simplified Chinese (`zh-CN`), and Traditional Chinese (`zh-TW`).

To use the bundled Czech strings, for example, set the app language before loading resources or creating controls.

```csharp
Microsoft.Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride = "cs-CZ";
```

To customize the wording or add a language, copy just the keys you want to override from an English template into `Strings/<locale>/` in your app. Use the filename in the table. Your app supplies its own content and labels.

| Feature | App resource filename | English template |
| --- | --- | --- |
| Date and Time Controls | `JPSoftworks.DesktopToolkit.DateTime.resw` | [English template](components/DateTime/src/Strings/en-US/JPSoftworks.DesktopToolkit.DateTime.resw) |
| Dialogs | `JPSoftworks.DesktopToolkit.Dialogs.resw` | [English template](components/Dialogs/src/Strings/en-US/JPSoftworks.DesktopToolkit.Dialogs.resw) |
| Searchable menus and dropdowns | `JPSoftworks.DesktopToolkit.SearchableFlyouts.resw` | [English template](components/SearchableFlyouts/src/Strings/en-US/JPSoftworks.DesktopToolkit.SearchableFlyouts.resw) |
| Key names and shortcut editor | `JPSoftworks.DesktopToolkit.Keyboard.resw` | [English template](components/KeyVisual/src/Strings/en-US/JPSoftworks.DesktopToolkit.Keyboard.resw) |
| Charts | `JPSoftworks.DesktopToolkit.Charts.resw` | [English template](components/Charts/src/Strings/en-US/JPSoftworks.DesktopToolkit.Charts.resw) |
| Hex Editor | `JPSoftworks.DesktopToolkit.HexEditor.resw` | [English template](components/HexEditor/src/Strings/en-US/JPSoftworks.DesktopToolkit.HexEditor.resw) |
| In-App Notifications | `JPSoftworks.DesktopToolkit.Notifications.resw` | [English template](components/Notifications/src/Strings/en-US/JPSoftworks.DesktopToolkit.Notifications.resw) |
| Info label | `JPSoftworks.DesktopToolkit.InfoLabel.resw` | [English template](components/InfoLabel/src/Strings/en-US/JPSoftworks.DesktopToolkit.InfoLabel.resw) |
| Column list view | `JPSoftworks.DesktopToolkit.ColumnListView.resw` | [English template](components/ColumnListView/src/Strings/en-US/JPSoftworks.DesktopToolkit.ColumnListView.resw) |
| Breadcrumbs Bar | `JPSoftworks.DesktopToolkit.BreadcrumbsBar.resw` | [English template](components/BreadcrumbsBar/src/Strings/en-US/JPSoftworks.DesktopToolkit.BreadcrumbsBar.resw) |
| Omnibox | `JPSoftworks.DesktopToolkit.Omnibox.resw` | [English template](components/Omnibox/src/Strings/en-US/JPSoftworks.DesktopToolkit.Omnibox.resw) |
| Markdown editor | `JPSoftworks.DesktopToolkit.Markdown.resw` | [English template](components/Markdown/src/Strings/en-US/JPSoftworks.DesktopToolkit.Markdown.resw) |
| Mermaid diagrams | `JPSoftworks.DesktopToolkit.Markdown.Mermaid.resw` | [English template](components/Markdown.Mermaid/src/Strings/en-US/JPSoftworks.DesktopToolkit.Markdown.Mermaid.resw) |
| Property Grid | `JPSoftworks.DesktopToolkit.PropertyGrid.resw` | [English template](components/PropertyGrid/src/Strings/en-US/JPSoftworks.DesktopToolkit.PropertyGrid.resw) |

Explicit overrides on a control take precedence. An empty placeholder override hides its hint. Other blank overrides and blank resource entries use the next source. For each key, the toolkit checks the configured custom loader, the app's resource file, the library's resources, and the embedded English catalog in that order. Lookup errors and invalid formats also fall through.
Include an app default-language entry for each translated key to avoid MakePri warning `PRI263`. If your app defaults to English, you can copy the corresponding values from the English templates.
After changing the language at runtime, call `ToolkitLocalization.InvalidateStringResources()` from `JPSoftworks.DesktopToolkit.Localization`. Subsequent lookups use the new language, and existing charts, column lists, date range pickers, notifications, searchable dropdowns, open searchable flyouts, shortcut keycaps, and shortcut editors (including open dialogs) refresh their built-in text. Explicit text overrides keep their values.

Set `ToolkitLocalization.StringResourceLoader` to an `IStringResourceLoader` to supply strings from another source. Each assignment refreshes cached lookups. Return null for keys that should use the standard RESW lookup. The localized control packages bring in Core automatically.

`DayCountFormat`, `MatchingCommandCountFormat`, and `MatchingChoiceCountFormat` each cover every count. Use wording that works with any number, such as `Days: {0:N0}`.

## Development

See the [development guide](eng/README.md) to run the gallery, build the packages, and work on a component. See the [release guide](eng/RELEASING.md) for CI, NuGet publishing, and the documentation site.

For bug reports and pull requests, see [Contributing](CONTRIBUTING.md). Package changes are listed in the [changelog](CHANGELOG.md).

## License

The Desktop Toolkit is licensed under the [Apache License 2.0](LICENSE). [Third-party notices](NOTICE.md) accompany the relevant source and packages.

## Author

[Jiří Polášek](https://jiripolasek.com)
