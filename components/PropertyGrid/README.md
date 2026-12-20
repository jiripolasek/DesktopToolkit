# Property Grid

Use Property Grid to inspect one or more objects, edit nested values, and feed completed edits into the application's undo history. The [developer guide](src/README.md) covers typed descriptors, source generation, editors, validation, and undo.

Open **Property grid** in the Desktop Toolkit Gallery and choose a feature from **Examples** in the page header. Each example has its own live inspector and source code. Start with **Inspect an object** or use the [Gallery example index](src/README.md#gallery-examples) to find a specific API. **Comprehensive inspector** brings the features together in the [card editor](samples/Examples/PropertyGridSample.xaml).

Install `JPSoftworks.DesktopToolkit.Controls.PropertyGrid` for WinUI, or get it through the [Controls bundle](../Controls/src/README.md). A plain .NET library can reference [Property Editing](packages/PropertyEditing/src/README.md) to define descriptors, generate property sheets, and test edits without a window.

## Development

Run the [model and generator tests](tests/PropertyEditing) from the repository root.

```powershell
dotnet test components/PropertyGrid/tests/PropertyEditing/JPSoftworks.DesktopToolkit.PropertyEditing.Tests.csproj -c Release -p:Platform=x64
```

To build the solution, pack Property Grid with its Property Editing and Core dependencies, and run the [Native AOT package consumer](tests/PackageConsumer/App.xaml.cs), use the component's release tag. The consumer edits `Position.X` through `SelectedObject` and exercises application-owned undo, multi-selection, custom editors, validation, and localization.

```powershell
$grid = ./eng/Get-Components.ps1 | Where-Object slug -eq 'property-grid'
./eng/Build.ps1 -ReleaseTag $grid.tag -TestPackage
```

With the Gallery running, the [UI checks](scripts/Test-UI.ps1) accept its process ID through `-AppPid`. Use `-SamplesOnly` to exercise the focused examples or `-KeyboardOnly` to check navigation and editing.
