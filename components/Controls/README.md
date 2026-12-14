# Controls Bundle

Install ColumnListView, Date and Time Controls, Dialogs, InfoLabel, KeyVisual, Property Grid, Searchable Flyouts, and WinUI Styles with one package reference. Dialogs is available in local builds.

See the [package guide](src/README.md) for requirements, installation, and usage.

## Development

The [metapackage project](src/JPSoftworks.DesktopToolkit.Controls.csproj) defines the dependencies. Use the
component pages for their examples and development notes.

- [ColumnListView](../ColumnListView/README.md)
- [Date and Time Controls](../DateTime/README.md)
- [Dialogs](../Dialogs/README.md)
- [InfoLabel](../InfoLabel/README.md)
- [KeyVisual](../KeyVisual/README.md)
- [Property Grid](../PropertyGrid/README.md)
- [Searchable Flyouts](../SearchableFlyouts/README.md)
- [WinUI Styles](../Styles/README.md)

See the [toolkit development guide](../../eng/README.md) for build prerequisites and shared commands.

Run the Native AOT consumer from the repository root. The app references only Controls, edits and undoes a property change, then opens both dialog types and invokes the primary action.

```powershell
$bundle = ./eng/Get-Components.ps1 | Where-Object slug -eq 'controls'
./eng/Build.ps1 -ReleaseTag $bundle.tag -TestPackage
```
