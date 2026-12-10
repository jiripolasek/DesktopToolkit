# JPSoftworks.DesktopToolkit.Controls.PropertyGrid.Generator

This project is the Roslyn incremental source generator for PropertyGrid. It runs when C# models are compiled and generates an `IPropertySheetSource` implementation for each partial class or record class marked with `[GeneratePropertySheet]`.

The generated implementation creates a `PropertySheet` with typed getters for the model's public readable instance properties and setters where editing is supported. It uses property types to choose editors and reads attributes for details such as display labels, categories, and read-only behavior. The grid can inspect and edit these models without runtime reflection for property discovery or access, including in Native AOT apps.

## Use the generator

In a WinUI app, reference the `JPSoftworks.DesktopToolkit.Controls` bundle or the standalone `JPSoftworks.DesktopToolkit.Controls.PropertyGrid` package. Both bring in `JPSoftworks.DesktopToolkit.PropertyEditing`, which ships the generator as a C# analyzer. If the model lives in a separate class library, reference Property Editing in that library.

Mark the model's partial class with `[GeneratePropertySheet]`.

```csharp
using JPSoftworks.DesktopToolkit.PropertyEditing;

[GeneratePropertySheet]
public partial class EditorSettings
{
    public string FontFamily { get; set; } = "Segoe UI";
    public int FontSize { get; set; } = 14;
}
```

Assign an instance to the grid's `SelectedObject`. For example, if the page has a `PropertyGrid` named `Inspector`, set it after `InitializeComponent()`.

```csharp
this.Inspector.SelectedObject = new EditorSettings();
```

The grid shows editable rows for `FontFamily` and `FontSize`. Pass property names to the attribute, such as `[GeneratePropertySheet(nameof(FontSize))]`, to expose only those properties.

If you reference the toolkit projects directly, add the Generator project as an analyzer reference in the project that declares the models, using `OutputItemType="Analyzer"` and `ReferenceOutputAssembly="false"`.

For XAML binding and guidance on the `JPPG001` diagnostic, see [Inspect a selected object](../src/README.md#inspect-a-selected-object).
