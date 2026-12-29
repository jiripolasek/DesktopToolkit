# Controls Bundle

Install Breadcrumbs Bar, ColumnListView, Date and Time Controls, Dialogs, InfoLabel, KeyVisual, Omnibox, Property Grid, Searchable Flyouts, and WinUI Styles with one package reference.

See the [package guide](src/README.md) for requirements, installation, and usage.

## Development

The [metapackage project](src/JPSoftworks.DesktopToolkit.Controls.csproj) defines the dependencies. Use the
component pages for their examples and development notes.

- [ColumnListView](../ColumnListView/src/README.md)
- [Date and Time Controls](../DateTime/README.md)
- [Dialogs](../Dialogs/README.md)
- [InfoLabel](../InfoLabel/README.md)
- [KeyVisual](../KeyVisual/README.md)
- [Breadcrumbs Bar](../BreadcrumbsBar/README.md)
- [Omnibox](../Omnibox/README.md)
- [Property Grid](../PropertyGrid/README.md)
- [Searchable Flyouts](../SearchableFlyouts/README.md)
- [WinUI Styles](../Styles/README.md)

See the [toolkit development guide](../../eng/README.md) for build prerequisites and shared commands.

Run the Native AOT consumer from the repository root. The app references only Controls, edits and undoes a property change, checks the default dialog resources and primary action, and verifies menu cancellation and keyboard focus when BreadcrumbsBar is hosted by Omnibox. It also checks the shortcut editor's button style and keycaps as the shortcut changes.

```powershell
$bundle = ./eng/Get-Components.ps1 | Where-Object slug -eq 'controls'
./eng/Build.ps1 -ReleaseTag $bundle.tag -TestPackage
```
