# JPSoftworks Desktop Toolkit - Property Grid

A standalone WinUI 3 property grid with grouped and alphabetical views, filtering,
typed editors, validation, reset, and custom editor templates.

Install this package on its own or use the [Controls bundle](https://desktoptoolkit.jiripolasek.com/components/controls/). Both supply the control, Property Editing, and its C# source generator.

For a first inspector, follow [Inspect a selected object](https://desktoptoolkit.jiripolasek.com/components/property-grid/#inspect-a-selected-object). To use your existing command history, see [Connect an existing undo system](https://desktoptoolkit.jiripolasek.com/components/property-grid/#connect-an-existing-undo-system).

This preview includes .NET 8, 10, and 11 assets for WinUI 3 apps targeting Windows build 19041 or later.

Use `JPSoftworks.DesktopToolkit.Controls` for the WinUI controls. The `JPSoftworks.DesktopToolkit.PropertyEditing` package supplies the model types and source generator.

## Application resources

Merge the theme dictionary after WinUI resources and before application overrides:

```xml
<ResourceDictionary.MergedDictionaries>
    <XamlControlsResources xmlns="using:Microsoft.UI.Xaml.Controls" />
    <ResourceDictionary Source="ms-appx:///JPSoftworks.DesktopToolkit.Controls.PropertyGrid/Themes/ThemeResources.xaml" />
</ResourceDictionary.MergedDictionaries>
```

WinUI discovers the control templates in `Themes/Generic.xaml` automatically.
Override `PropertyGrid...` resources at application scope to customize appearance.

## Inspect a model

To inspect a model with `SelectedObject`, mark its partial class with
`[GeneratePropertySheet]` from `JPSoftworks.DesktopToolkit.PropertyEditing`.
The included C# generator creates typed accessors at compile time. Add this model to a WinUI application.

```csharp
using System.ComponentModel;
using System.Numerics;
using JPSoftworks.DesktopToolkit.PropertyEditing;

[GeneratePropertySheet]
public partial class Marker
{
    [Description("Label shown on the canvas.")]
    public string Name { get; set; } = "Origin";
    public Vector3 Position { get; set; }
}
```

In the page's code-behind, declare `public Marker CurrentMarker { get; } = new();`. Add the grid to that page and expand Position to edit its coordinates.

```xml
<controls:PropertyGrid xmlns:controls="using:JPSoftworks.DesktopToolkit.Controls"
                           SelectedObject="{x:Bind CurrentMarker, Mode=OneWay}" />
```

| Integration | Use it when |
| --- | --- |
| `SelectedObject` and `[GeneratePropertySheet]` | The application owns a partial model and wants typed editors generated at build time. |
| `SelectedObject` and `IPropertySheetSource` | A model or adapter constructs a fresh sheet for each inspector. |
| `SelectedObject` and `ObjectDescriptors` | A grid-local typed descriptor supplies a fresh sheet for a third-party class or interface. |
| `Properties` | The application manages the sheet's contents and lifetime. |
| `SelectedObjects` | The user edits common properties on several models together. |

F1 or the help button opens help for the selected property. Use `Description` for a short explanation, `HelpContent` and `HelpContentTemplate` for richer material, or handle `PropertyHelpRequested` to open the application's help. Bind `PropertyGrid.ViewKey` to a stable app-defined view ID, or set `PropertySheet.ViewKey` in the provider. The control remembers the filter, expansion, selected row, and scroll position when the view returns.

### Supply a sheet directly

```csharp
using JPSoftworks.DesktopToolkit.PropertyEditing;

public PropertySheet Properties { get; } = new();

private void BuildProperties()
{
    var general = new PropertyGroup("general", "General");
    general.Entries.Add(PropertyEntry.Text("name", "Name",
        () => Name, value => Name = value,
        value => string.IsNullOrWhiteSpace(value) ? "A name is required." : null));
    Properties.Groups.Add(general);
}
```

```xml
<controls:PropertyGrid
    xmlns:controls="using:JPSoftworks.DesktopToolkit.Controls"
    Properties="{x:Bind ViewModel.Properties, Mode=OneWay}" />
```

Call `BuildProperties` after initializing the view model. Call `Properties.Observe`
with an `INotifyPropertyChanged` source, or `Properties.Refresh()` when external
values change. Dispose the sheet with its owning view model. Mutate bound sheets
on the UI thread.

Explicit typed delegates support Native AOT without reflection-based property
discovery. Applications own their data, undo history, persistence, and save policy. `PropertyEditCompleted` supplies an undoable change for each completed edit or gesture.

A writable expandable entry can accept compact text while exposing its children. Supply typed formatting and parsing callbacks, or an explicit round-trip converter. See [Editing a parent as text](https://desktoptoolkit.jiripolasek.com/components/property-grid/#editing-a-parent-as-text).

Generated sheets recognize `[DefaultValue]` and the `Reset<PropertyName>()` and
`ShouldSerialize<PropertyName>()` conventions. External descriptors can use
`WithReset`, `WithShouldSerialize`, or `WithoutReset` on individual entries.
Resetting multiple selected objects produces one undoable edit.

### Why is my grid empty?

Check the selected instance and clear the filter. Register a matching `PropertyObjectDescriptor` in `ObjectDescriptors`, mark a partial model with `[GeneratePropertySheet]`, or implement `IPropertySheetSource`. The NuGet package brings the generator into the application. For source project references, also reference the Generator project with `OutputItemType="Analyzer" ReferenceOutputAssembly="false"`. An assigned `Properties` sheet takes precedence, including an empty sheet. A non-null `SelectedObjects` selection takes precedence over `SelectedObject`. Its models must share visible properties with matching IDs and types.
