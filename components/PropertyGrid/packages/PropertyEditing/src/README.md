# Property Editing

Use `JPSoftworks.DesktopToolkit.PropertyEditing` from a library that defines inspected objects, supplies descriptors for third-party types, or tests editing logic without opening a window. It targets .NET 8 and has no NuGet dependencies. The C# source generator runs at compile time in the project that references the package.

## Install in a model project

Run this command in the project that compiles the annotated types.

```powershell
dotnet add package JPSoftworks.DesktopToolkit.PropertyEditing --version 0.1.0-preview.4
```

To try a local build, run this command from the toolkit checkout and add the [local NuGet source](https://desktoptoolkit.jiripolasek.com/components/property-grid/#try-a-local-build) to your consuming project.

```powershell
dotnet pack components/PropertyGrid/packages/PropertyEditing/src/JPSoftworks.DesktopToolkit.PropertyEditing.csproj -c Release -o artifacts/packages
```

## Edit a selection in plain .NET

This console example combines two objects with different values for a nullable property. Both mixed and shared-null entries expose `Value == null`. Check `HasMixedValue` to tell them apart.

```csharp
using System;
using System.Linq;
using JPSoftworks.DesktopToolkit.PropertyEditing;

var first = new PrintSettings { Copies = null };
var second = new PrintSettings { Copies = 2 };
using var sheet = PropertySheet.FromObjects(new[] { first, second })
    ?? throw new InvalidOperationException("The selection has no property sheet.");
var copies = sheet.Entries.Single(entry => entry.Id == "copies");
PropertyEditEventArgs? edit = null;
copies.EditCompleted += (_, completed) => edit = completed;

Console.WriteLine(copies.HasMixedValue); // True
if (copies.TrySetValue(null))
{
    Console.WriteLine(copies.HasMixedValue); // False
    Console.WriteLine(first.Copies is null && second.Copies is null); // True
}

if (edit is not null && edit.TryUndo())
{
    Console.WriteLine(first.Copies is null && second.Copies == 2); // True
    Console.WriteLine(edit.TryRedo()); // True
}

[GeneratePropertySheet]
public partial class PrintSettings
{
    public int? Copies { get; set; }
}
```

Store the completed edit in the application's undo history. One edit holds the individual changes for the selection. Move it between undo and redo stacks only when the corresponding method returns `true`. For example, undo returns `false` if another part of the application has since changed the target value.

For a type owned by another library, pass `PropertyObjectDescriptor.Create<T>(factory)` in the descriptor list accepted by `FromObject` or `FromObjects`. The factory creates a fresh sheet with getters and setters for the supplied instance. The first matching descriptor wins, so one host can override the way a type is presented without changing its model.

The caller owns a sheet created with these factory methods. Disposing it detaches model notifications. While it is in use, call `sheet.Refresh()` after an external edit if the model does not raise `INotifyPropertyChanged`.

An expandable entry can accept a whole value via `TrySetText` and still expose its child properties. Register typed formatting and parsing callbacks with `WithTextConversion<T>`, or supply an explicit `TypeConverter` with `WithConverter<T>`. The [editable parent example](https://desktoptoolkit.jiripolasek.com/components/property-grid/#editing-a-parent-as-text) shows both editing paths on the same duration.

In a WinUI app, bind the same objects to `SelectedObject` or `SelectedObjects`. The control owns the sheets it creates and reports completed gestures to the app's undo history. See the [Property Grid developer guide](https://desktoptoolkit.jiripolasek.com/components/property-grid/).
