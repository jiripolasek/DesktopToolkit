# Changelog

## Unreleased

- **WinUI Styles** adds `StoreNavigationViewStyle`, the compact left navigation rail in Microsoft Store style. Try it in the Gallery under **Styles > Store navigation view**.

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
