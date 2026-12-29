# Controls

Add the toolkit's general-purpose WinUI controls and styles with one package reference.

## Requirements

- Windows 10 version 2004 (build 19041) or later
- A WinUI 3 app targeting .NET 8 or later
- Windows App SDK 1.8.260317003 or later

### .NET 10 trimmed publishing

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

## Installation

Run this command from your WinUI app project directory.

```powershell
dotnet add package JPSoftworks.DesktopToolkit.Controls --prerelease
```

Dialogs, Breadcrumbs Bar, and Omnibox are included from preview.6. The new `Dialog` owner extensions require a newer build. When upgrading, [migrate uses of DialogLayout and DialogPresenter](../../Dialogs/src/README.md#migrating-from-preview6) and rebuild the app and its libraries, even if they only reference the bundle.

To try the new API before publication, build the bundle and its dependencies from the toolkit checkout.

```powershell
$bundle = ./eng/Get-Components.ps1 | Where-Object slug -eq 'controls'
./eng/Build.ps1 -ReleaseTag $bundle.tag
```

Restore all toolkit packages from the [local source with an isolated cache](https://desktoptoolkit.jiripolasek.com/components/property-grid/#try-a-local-build). Disable shared fallback folders so NuGet picks up the matching local builds of Controls and Core.

## Usage

BreadcrumbsBar, CalendarDateRangePicker, ColumnListView, Dialog, InfoLabel, KeyVisual, Omnibox, PropertyGrid, and Searchable Flyouts share the `JPSoftworks.DesktopToolkit.Controls` XAML namespace. Declare it once on the page, whether you install the bundle or the individual packages.

```xml
<StackPanel xmlns:controls="using:JPSoftworks.DesktopToolkit.Controls" Orientation="Horizontal">
    <controls:CalendarDateRangePicker Header="Report period" />
    <controls:InfoLabel AutomationProperties.Name="About the report period"
                        Description="The report includes both the start and end dates." />
</StackPanel>
```

To use `<controls:PropertyGrid>`, merge its theme dictionary in `App.xaml`, import `JPSoftworks.DesktopToolkit.PropertyEditing` in the model, mark the partial class with `[GeneratePropertySheet]`, and assign an instance to `SelectedObject`. The bundle supplies the control, the Property Editing package, and its source generator. A separate class library that declares the model can reference Property Editing directly. [Property Grid setup and example](https://desktoptoolkit.jiripolasek.com/components/property-grid/)

## Included packages

| Package | Features |
| --- | --- |
| [`JPSoftworks.DesktopToolkit.Controls.ColumnListView`](../../ColumnListView/src/README.md) | Virtualized lists with configurable columns, multi-selection, and inline editing |
| `JPSoftworks.DesktopToolkit.Controls.DateTime` | Calendar date range picker with presets and period comparison |
| [`JPSoftworks.DesktopToolkit.Controls.Dialogs`](https://desktoptoolkit.jiripolasek.com/components/dialogs/) | In-app dialogs, modal and modeless dialog windows, and custom modal windows |
| `JPSoftworks.DesktopToolkit.Controls.InfoLabel` | Contextual help beside fields and labels |
| `JPSoftworks.DesktopToolkit.Controls.KeyVisual` | Keycaps, shortcut presentation, and shortcut editing |
| [`JPSoftworks.DesktopToolkit.Controls.BreadcrumbsBar`](../../BreadcrumbsBar/src/README.md) | Hierarchical trails, ancestor overflow, and searchable child menus |
| [`JPSoftworks.DesktopToolkit.Controls.Omnibox`](../../Omnibox/src/README.md) | Search, scoped commands, and editable address bars |
| [`JPSoftworks.DesktopToolkit.Controls.PropertyGrid`](https://desktoptoolkit.jiripolasek.com/components/property-grid/) | Inspect and edit one or more objects with generated or custom descriptors |
| `JPSoftworks.DesktopToolkit.Controls.SearchableFlyouts` | Searchable menus, item flyouts, and dropdowns |
| `JPSoftworks.DesktopToolkit.Styles` | Opt-in templates for built-in WinUI controls |

Reference an individual package if your app only needs one feature. Add `JPSoftworks.DesktopToolkit.Controls.Charts` for charts and gauges or `JPSoftworks.DesktopToolkit.ToastWindows` for toast windows.
