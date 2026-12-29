# JPSoftworks Desktop Toolkit - Controls

Add column lists, date range picking, dialogs, contextual help, keyboard shortcuts, hierarchical navigation, scoped search, property inspection, searchable menus, and WinUI styles to your app with one package reference.

This package is part of the [JPSoftworks Desktop Toolkit](https://desktoptoolkit.jiripolasek.com/).

## Package Contents

The bundle brings in Breadcrumbs Bar, ColumnListView, Date and Time Controls, Dialogs, InfoLabel, KeyVisual, Omnibox, Property Grid, Searchable Flyouts, and WinUI Styles.

- `JPSoftworks.DesktopToolkit.Controls`
    - `ColumnListView` displays virtualized rows with configurable columns and inline editing.
    - `CalendarDateRangePicker` for choosing dates and `InfoLabel` for field-level help.
    - `Dialog` for in-app prompts, forms and owned modal or modeless windows.
    - `KeyVisual`, `ShortcutPresenter`, and `ShortcutEditor` for keyboard shortcuts.
    - `SearchableMenuFlyout`, `SearchableItemsFlyout`, and `SearchableDropDown` for filtering commands and choices.
    - `PropertyGrid` inspects a `SelectedObject` or a multi-object selection. Import `JPSoftworks.DesktopToolkit.PropertyEditing` and mark a partial model with `[GeneratePropertySheet]` to generate its descriptors at compile time. The bundle includes the generator and supports Native AOT. [Property Grid setup and example](https://desktoptoolkit.jiripolasek.com/components/property-grid/#inspect-a-selected-object)
- `JPSoftworks.DesktopToolkit.Styles`
    - `SearchBoxLayout` supports the `PillSearchBoxStyle` resource.

## Documentation

**Upgrading from preview.6** requires rebuilding apps and libraries that use Dialogs. Replace `DialogLayout` and `DialogPresenter` with `Dialog` and the owner extensions. See the [Dialogs migration guide](https://desktoptoolkit.jiripolasek.com/components/dialogs/#migrating-from-preview6).

See the full guide for requirements, installation, and usage examples. [Controls guide](https://desktoptoolkit.jiripolasek.com/components/controls/)

## .NET 10 trimmed publishing

If a trimmed .NET 10 publish reports `IL2081` in Windows SDK projection code,
add this property to your app's project before restore.

```xml
<PropertyGroup>
  <WindowsSdkPackageMinimumRevision>87</WindowsSdkPackageMinimumRevision>
</PropertyGroup>
```

This sets the minimum projection revision for your app's Windows target. If your SDK still selects an
older revision or your app already pins `WindowsSdkPackageVersion`, set that property to the matching
revision 87 or later, such as `10.0.19041.87` for Windows 19041. Use one projection setting per project.
Remove the workaround once your SDK selects a fixed projection by default.

## Licence

Licensed under the [Apache License 2.0](https://www.apache.org/licenses/LICENSE-2.0).
