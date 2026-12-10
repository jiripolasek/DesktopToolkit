<div align="center">

<img src="art/toolkit-icon.png" alt="" width="128" height="128">

<h1>JPSoftworks Desktop Toolkit<br/><small>for WinUI</small></h1>

<p><a href="https://desktoptoolkit.jiripolasek.com/"><strong>Documentation and API reference</strong></a></p>

</div>



Build WinUI 3 desktop apps with [interactive charts](#charts), [in-app toast windows](#toast-windows), and [reusable controls and styles](#controls-and-styles). The gallery includes live examples and their source code. The toolkit controls are Native AOT compatible and support trimming.

## Component highlights

<div align="center">
<img src="art/gallery.png" alt="Overlapping Gallery screenshots showing the Desktop Toolkit banner, a Sankey chart, a searchable menu with its filter at the top, and an expanded date range picker">
</div>

Download the gallery ZIP for your Windows PC (x64 or ARM64) from [GitHub Releases](https://github.com/jiripolasek/DesktopToolkit/releases). Extract the entire ZIP and run `JPSoftworks.DesktopToolkit.Gallery.exe`. See the [Gallery privacy policy](https://desktoptoolkit.jiripolasek.com/privacy/).

## NuGet packages

### Controls bundle and included packages

| Component guide | NuGet package ID | Version |
| --- | --- | --- |
| <img src="art/package-icons/box_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [Controls bundle](components/Controls/src/README.md) | `JPSoftworks.DesktopToolkit.Controls` | [![Controls bundle on NuGet](https://img.shields.io/nuget/vpre/JPSoftworks.DesktopToolkit.Controls?style=flat-square)](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.Controls) |
| <img src="art/package-icons/calendar_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [Date and Time Controls](components/DateTime/src/README.md) | `JPSoftworks.DesktopToolkit.Controls.DateTime` | [![Date and Time Controls on NuGet](https://img.shields.io/nuget/vpre/JPSoftworks.DesktopToolkit.Controls.DateTime?style=flat-square)](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.Controls.DateTime) |
| <img src="art/package-icons/info_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [InfoLabel](components/InfoLabel/src/README.md) | `JPSoftworks.DesktopToolkit.Controls.InfoLabel` | [![InfoLabel on NuGet](https://img.shields.io/nuget/vpre/JPSoftworks.DesktopToolkit.Controls.InfoLabel?style=flat-square)](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.Controls.InfoLabel) |
| <img src="art/package-icons/keyboard_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [KeyVisual](components/KeyVisual/src/README.md) | `JPSoftworks.DesktopToolkit.Controls.KeyVisual` | [![KeyVisual on NuGet](https://img.shields.io/nuget/vpre/JPSoftworks.DesktopToolkit.Controls.KeyVisual?style=flat-square)](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.Controls.KeyVisual) |
| <img src="art/package-icons/settings_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [Property Grid](components/PropertyGrid/src/README.md) | `JPSoftworks.DesktopToolkit.Controls.PropertyGrid` | Local preview |
| <img src="art/package-icons/search_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [Searchable Flyouts](components/SearchableFlyouts/src/README.md) | `JPSoftworks.DesktopToolkit.Controls.SearchableFlyouts` | [![Searchable Flyouts on NuGet](https://img.shields.io/nuget/vpre/JPSoftworks.DesktopToolkit.Controls.SearchableFlyouts?style=flat-square)](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.Controls.SearchableFlyouts) |
| <img src="art/package-icons/paint_brush_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [WinUI Styles](components/Styles/src/README.md) | `JPSoftworks.DesktopToolkit.Styles` | [![WinUI Styles on NuGet](https://img.shields.io/nuget/vpre/JPSoftworks.DesktopToolkit.Styles?style=flat-square)](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.Styles) |

### Other packages

| Component guide | NuGet package ID | Version |
| --- | --- | --- |
| [Markdown editor and viewer](components/Markdown/src/README.md) | `JPSoftworks.DesktopToolkit.Controls.Markdown` | In development |
| [GEmojiSharp provider for Markdown](components/Markdown.GEmojiSharp/src/README.md) | `JPSoftworks.DesktopToolkit.Controls.Markdown.GEmojiSharp` | In development |
| [Lexilla highlighting for Markdown](components/Markdown.Lexilla/src/README.md) | `JPSoftworks.DesktopToolkit.Controls.Markdown.Lexilla` | In development |
| [Skia SVG renderer for Markdown](components/Markdown.Skia/src/README.md) | `JPSoftworks.DesktopToolkit.Controls.Markdown.Skia` | In development |
| [Property Editing](components/PropertyGrid/packages/PropertyEditing/src/README.md) | `JPSoftworks.DesktopToolkit.PropertyEditing` | Local preview |
| <img src="art/package-icons/data_bar_vertical_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [Charts](components/Charts/src/README.md) | `JPSoftworks.DesktopToolkit.Controls.Charts` | [![Charts on NuGet](https://img.shields.io/nuget/vpre/JPSoftworks.DesktopToolkit.Controls.Charts?style=flat-square)](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.Controls.Charts) |
| <img src="art/package-icons/alert_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [Toast Windows](components/Toasts/src/README.md) | `JPSoftworks.DesktopToolkit.ToastWindows` | [![Toast Windows on NuGet](https://img.shields.io/nuget/vpre/JPSoftworks.DesktopToolkit.ToastWindows?style=flat-square)](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.ToastWindows) |
| <img src="art/package-icons/settings_16_regular.svg" width="16" height="16" align="absmiddle" alt=""> [Core](components/Core/src/README.md) | `JPSoftworks.DesktopToolkit.Core` | [![Core on NuGet](https://img.shields.io/nuget/vpre/JPSoftworks.DesktopToolkit.Core?style=flat-square)](https://www.nuget.org/packages/JPSoftworks.DesktopToolkit.Core) |

### Controls and styles

The [Controls bundle](components/Controls/src/README.md) in this checkout installs these six packages together. Property Grid brings in Property Editing and its C# source generator. Charts and Toast Windows install separately.

- **Searchable Flyouts** adds filtering to command menus and dropdowns, including virtualized lists for large item sets.
- **KeyVisual** renders keycaps, presents shortcuts inline, and lets users capture and edit keyboard shortcuts.
- **CalendarDateRangePicker** selects date ranges with presets and customizable flyout content.
- **InfoLabel** adds a native help tooltip beside a field or label.
- **Property Grid** groups editable properties by category and shows which values differ across selected objects.
- **WinUI Styles** includes a pill-shaped search box with a leading magnifier and a Microsoft Store-style navigation rail.

### Property Grid

Give a WinUI editor an inspector for one object or a selection. Expand a nested value, replace an editor with a template, and add each completed change to the application's undo history. The [Property Grid guide](components/PropertyGrid/src/README.md) includes runnable Gallery examples. Use [Property Editing](components/PropertyGrid/packages/PropertyEditing/src/README.md) to define and test inspected types in plain .NET.

### Charts

Build dashboards and data views with [Charts](components/Charts/src/README.md). Compare series with bar, line, and scatter charts. Show flows and hierarchies with Sankey charts, treemaps, and sunbursts. Monitor changing values with live area graphs, usage meters, and radial gauges.

### Toast Windows

Show save confirmations, status messages, or a report link with [Toast Windows](components/Toasts/src/README.md). These acrylic windows open without taking keyboard focus, dismiss automatically, and can include an action button. They follow the Windows on-screen indicator position by default.

## Installation

For a local preview, [build the packages locally](eng/README.md#build-and-run) and add `artifacts/packages` to your NuGet sources. Keep your regular sources enabled for dependencies.

Run the commands for the packages you want to use from your WinUI app project. The Controls bundle supports .NET 8, .NET 10, and .NET 11 on Windows 10 version 2004 or later. See the package guides above for Charts and Toast Windows requirements.

```powershell
dotnet add package JPSoftworks.DesktopToolkit.Controls --version 0.1.0-preview.3
dotnet add package JPSoftworks.DesktopToolkit.Controls.Charts --version 0.1.0-preview.3
dotnet add package JPSoftworks.DesktopToolkit.ToastWindows --version 0.1.0-preview.3
```

CalendarDateRangePicker, InfoLabel, KeyVisual, PropertyGrid, and Searchable Flyouts share `xmlns:controls="using:JPSoftworks.DesktopToolkit.Controls"`. Property Grid models and descriptors use `JPSoftworks.DesktopToolkit.PropertyEditing`. Charts uses `xmlns:charts="using:JPSoftworks.DesktopToolkit.Charts"`. [Controls usage examples](components/Controls/src/README.md#usage)

## Localize the controls

Copy the keys you want to translate from a resource template into `Strings/<locale>/` in your app. Use the filename in the table. The same mechanism lets you customize the wording for your app's default language.

| Feature | App resource filename | English template |
| --- | --- | --- |
| Date and Time Controls | `JPSoftworks.DesktopToolkit.DateTime.resw` | [English template](components/DateTime/src/Strings/en-US/JPSoftworks.DesktopToolkit.DateTime.resw) |
| Searchable menus and dropdowns | `JPSoftworks.DesktopToolkit.SearchableFlyouts.resw` | [English template](components/SearchableFlyouts/src/Strings/en-US/JPSoftworks.DesktopToolkit.SearchableFlyouts.resw) |
| Key names and shortcut editor | `JPSoftworks.DesktopToolkit.Keyboard.resw` | [English template](components/KeyVisual/src/Strings/en-US/JPSoftworks.DesktopToolkit.Keyboard.resw) |
| Charts | `JPSoftworks.DesktopToolkit.Charts.resw` | [English template](components/Charts/src/Strings/en-US/JPSoftworks.DesktopToolkit.Charts.resw) |
| Info label | `JPSoftworks.DesktopToolkit.InfoLabel.resw` | [English template](components/InfoLabel/src/Strings/en-US/JPSoftworks.DesktopToolkit.InfoLabel.resw) |
| Markdown editor | `JPSoftworks.DesktopToolkit.Markdown.resw` | [English template](components/Markdown/src/Strings/en-US/JPSoftworks.DesktopToolkit.Markdown.resw) |
| Property Grid | `JPSoftworks.DesktopToolkit.PropertyGrid.resw` | [English template](components/PropertyGrid/src/Strings/en-US/JPSoftworks.DesktopToolkit.PropertyGrid.resw) |

Explicit overrides on a control take precedence. An empty placeholder override hides its hint. Other blank overrides and blank resource entries use the next source. For each key, the toolkit checks the configured custom loader, the app's resource file, the library's resources, and the embedded English catalog in that order. Lookup errors and invalid formats also fall through.
Include an app default-language entry for each translated key to avoid MakePri warning `PRI263`. If your app defaults to English, you can copy the corresponding values from the English templates.
To choose the app's language at startup, set `Microsoft.Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride` before loading resources or creating controls. After changing the language at runtime, call `ToolkitLocalization.InvalidateStringResources()`. Subsequent lookups use the new language, and existing charts, date range pickers, searchable dropdowns, open searchable flyouts, shortcut keycaps, and shortcut editor previews refresh their built-in text. Explicit text overrides keep their values.

Set `ToolkitLocalization.StringResourceLoader` to an `IStringResourceLoader` to supply strings from another source. Each assignment refreshes cached lookups. Return null for keys that should use the standard RESW lookup. The localized control packages bring in Core automatically.

`DayCountFormat`, `MatchingCommandCountFormat`, and `MatchingChoiceCountFormat` each cover every count. Use wording that works with any number, such as `Days: {0:N0}`.

## Development

See the [development guide](eng/README.md) to run the gallery, build the packages, and work on a component. See the [release guide](eng/RELEASING.md) for CI, NuGet publishing, and the documentation site.

For bug reports and pull requests, see [Contributing](CONTRIBUTING.md). Package changes are listed in the [changelog](CHANGELOG.md).

## License

The Desktop Toolkit is licensed under the [Apache License 2.0](LICENSE). [Third-party notices](NOTICE.md) accompany the relevant source and packages.

## Author

[Jiří Polášek](https://jiripolasek.com)
