# JPSoftworks Desktop Toolkit - Property Editing

`JPSoftworks.DesktopToolkit.PropertyEditing` provides typed property descriptors and a C# source generator for .NET 8 and later. It supports Native AOT.

The [plain .NET example](https://desktoptoolkit.jiripolasek.com/components/property-editing/#edit-a-selection-in-plain-net) edits a multi-object selection and undoes the change. The [Property Editing API reference](https://desktoptoolkit.jiripolasek.com/api/property-editing/) documents the descriptor and editing APIs.

Use `JPSoftworks.DesktopToolkit.PropertyEditing` for `PropertySheet`,
`PropertyGroup`, `PropertyEntry`, editor kinds, choices, and change events.
Entries use typed getter/setter delegates for validation, formatting, reset,
and change notifications without reflection-based discovery.

Mark a partial model with `[GeneratePropertySheet]` to generate an
`IPropertySheetSource` implementation. `PropertySheet.FromObject(model)`
creates an observed sheet for the caller to dispose. `PropertyEntry.Vector`
exposes a `Vector3` with X, Y, and Z children that commit to its parent.

Use `WithTextConversion<T>(format, parse)` or `WithConverter<T>(converter)` on a writable entry to edit its whole value as text. Both keep its child descriptors and existing validation.

For a type supplied by another library, use `PropertyObjectDescriptor.Create<T>`
with a typed sheet factory. Pass an ordered list of descriptors to
`PropertySheet.FromObject` or `PropertySheet.FromObjects`. The first match
supplies the sheet for that instance. Unmatched models can supply their own.

Query `entry.ShouldSerialize()` to apply the model's serialization convention.
Use `entry.WithReset(reset, shouldSerialize)` for a custom reset or
`entry.WithoutReset()` to suppress it. For an inherited value, `WithUndoState`
can capture the underlying local override for undo and redo.

Applications own the inspected objects and their lifetime. A sheet can observe
an `INotifyPropertyChanged` source; dispose it when its owner is released. The
sheet does not dispose the observed object. Call `Refresh()` when external
changes do not raise notifications.

For the WinUI control and its templates, reference `JPSoftworks.DesktopToolkit.Controls.PropertyGrid` or the `JPSoftworks.DesktopToolkit.Controls` bundle. Both bring Property Editing and its generator into the app. A separate library that compiles annotated models should reference Property Editing directly.

For a runnable example of editing a mixed selection in a console app, see the [Property Editing guide](https://desktoptoolkit.jiripolasek.com/components/property-editing/#edit-a-selection-in-plain-net).
