# Property grid

`JPSoftworks.DesktopToolkit.Controls.PropertyGrid` edits objects through typed descriptors in `JPSoftworks.DesktopToolkit.PropertyEditing`. Bind a model through `SelectedObject`, register a descriptor for a library type, or supply a `PropertySheet` directly. These paths share validation, custom editors, and change notifications in Native AOT.

## Install Property Grid

| Where you work | Package to reference | What it provides |
| --- | --- | --- |
| WinUI 3 app or view library | `JPSoftworks.DesktopToolkit.Controls.PropertyGrid` | The control, built-in editors, and theme resources. NuGet also restores Property Editing and the toolkit's Core localization package. |
| WinUI 3 app using several toolkit controls | [`JPSoftworks.DesktopToolkit.Controls`](https://desktoptoolkit.jiripolasek.com/components/controls/) | Installs Property Grid and its Property Editing dependency alongside the other bundled controls and styles. |
| Library that defines inspected objects or external descriptors | [`JPSoftworks.DesktopToolkit.PropertyEditing`](https://desktoptoolkit.jiripolasek.com/components/property-editing/) | Typed property sheets, edit records, and the C# source generator. The package targets plain .NET 8 and has no NuGet dependencies. |

For models declared in the WinUI app, either the bundle or the standalone control supplies the generator. If a separate class library declares the annotated model, reference Property Editing in that library so the generator runs where the class is compiled.

The WinUI package supports .NET 8, 10, and 11 on Windows build 19041 or later. Run this command from your WinUI app project directory.

```powershell
dotnet add package JPSoftworks.DesktopToolkit.Controls.PropertyGrid --prerelease
```

In the app's `App.xaml`, merge the property grid theme dictionary after WinUI resources and before app-specific overrides.

```xml
<ResourceDictionary.MergedDictionaries>
    <XamlControlsResources xmlns="using:Microsoft.UI.Xaml.Controls" />
    <ResourceDictionary Source="ms-appx:///JPSoftworks.DesktopToolkit.Controls.PropertyGrid/Themes/ThemeResources.xaml" />
</ResourceDictionary.MergedDictionaries>
```

WinUI discovers `Themes/Generic.xaml` automatically. PropertyGrid owns its
`PropertyGrid...` theme resources, including Light, Dark, and High Contrast values.

### Try a local build

Run this command from the toolkit checkout to pack the control, Property Editing, and matching Core packages into `artifacts/packages`.

```powershell
$grid = ./eng/Get-Components.ps1 | Where-Object slug -eq 'property-grid'
./eng/Build.ps1 -ReleaseTag $grid.tag
```

To pack the Controls bundle and its dependencies, replace `'property-grid'` with `'controls'` in the lookup. If the app also needs toolkit packages outside the bundle, run `./eng/Build.ps1` to pack the full catalog.

Place a `NuGet.Config` next to the consuming solution, or merge the settings below into its existing configuration. Replace the sample path with your checkout's package directory. The source mapping and separate cache select the locally built toolkit packages even when a published preview has the same version.

```xml
<configuration>
  <config>
    <add key="globalPackagesFolder" value=".nuget/property-grid-preview" />
  </config>
  <packageSources>
    <add key="toolkit-preview" value="C:/src/DesktopToolkit/artifacts/packages" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="toolkit-preview">
      <package pattern="JPSoftworks.DesktopToolkit.*" />
    </packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
```

## Gallery examples

Open **Property grid** in the Desktop Toolkit Gallery. Choose a feature from **Examples** in the page header, then open **Source code** below the inspector to see the XAML and C# for that example.

Examples with settings show them beside the preview in wide windows and below it in narrow windows. In **Categories and filtering**, the sidebar controls grouping and column headings independently. In **Comprehensive inspector**, use **Selection** and **View** there to change what the grid inspects.

| Example | What to try |
| --- | --- |
| [Inspect an object](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/PropertyGrid/samples/Examples/SelectedObjectExample.xaml.cs) | Change Text or Font size. The preview follows the same model supplied to `SelectedObject`. |
| [Categories and filtering](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/PropertyGrid/samples/Examples/CategoriesExample.xaml.cs) | Search for `margin`. Clear the filter and switch off grouping to see the same properties in alphabetical order. |
| [Nested properties](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/PropertyGrid/samples/Examples/NestedPropertiesExample.xaml.cs) | Expand **Transform > Position** and edit X. The model readout shows the new X alongside the original Y and Z. |
| [Multiple selection and null](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/PropertyGrid/samples/Examples/MultipleSelectionExample.xaml.cs) | Compare the two rates. Clear the mixed value, then enter a decimal to set both rates together. |
| [Flags editor](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/PropertyGrid/samples/Examples/FlagsEditorExample.xaml.cs) | Add Keywords to Title, then choose **Set to None** to clear the flags. |
| [Custom editor template](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/PropertyGrid/samples/Examples/CustomEditorExample.xaml) | Drag the Zoom slider. The caption scales as the typed template writes through the entry. |
| [Converted text and validation](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/PropertyGrid/samples/Examples/ConvertedValueExample.xaml.cs) | Enter `00:02:30` in Duration, then expand it and edit Total seconds. An invalid duration leaves the saved value intact. |
| [Reset, undo and redo](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/PropertyGrid/samples/Examples/ResetHistoryExample.xaml.cs) | Reset Indent from 24 to 8. Use the application's Undo and Redo buttons to replay the change. |
| [External object descriptor](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/PropertyGrid/samples/Examples/ExternalDescriptorExample.xaml.cs) | Change a live WinUI `TextBlock` through a descriptor registered on the grid. |
| [Contextual help](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/PropertyGrid/samples/Examples/PropertyHelpExample.xaml.cs) | Focus Quality, open help with F1, and try again with the description pane hidden. |
| [Remembering a view](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/PropertyGrid/samples/Examples/ViewStateExample.xaml.cs) | Filter Layout to `width`, switch to Output and back. A stable `ViewKey` restores the filter on the new sheet. |
| [Classic WinForms style](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/PropertyGrid/samples/Examples/ClassicPropertyGridExample.xaml) | Edit a live button in a ruled inspector with boxed expanders. Compare **Categorized** and **Alphabetical**, then try **Use Gallery theme**. |
| [Fluent grid](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/PropertyGrid/samples/Examples/FluentPropertyGridExample.xaml) | Edit a text preview with native editors, a resizable column divider, and an accent mark on the selected row. Turn on **Compact rows** to compare the spacing. |
| [Comprehensive inspector](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/PropertyGrid/samples/Examples/PropertyGridSample.xaml) | Inspect one or both cards and combine custom editors, nested objects, separate views, and undo. **View model source** opens the card model. |

### Restyle one inspector

The **Classic WinForms style** example puts implicit styles for `PropertyGrid`, `PropertyGridGroupHeader`, and `PropertyGridRow` in the resource dictionary around one inspector. Copy those styles and their brushes to apply the same appearance in your app. The sort buttons set `IsGrouped`. The grid supplies alphabetical ordering, the current property, and the editors.

Use `ButtonBase` for the group header's `PART_Button`, the grid's `PART_Help`, and the row's `PART_Expand` and `PART_Reset`. A header without explicit columns manages its own widths. A three-column `PART_Layout` can switch between stacked and side-by-side rows even without `PART_Reset` or `PART_Error`.

Both the category and row templates receive the `Expanded` and `Collapsed` visual states. The row also receives `Selected` and `Unselected` as `SelectedProperty` changes. Use these states to draw a disclosure or highlight the name cell. Keep `PART_List` at `TabNavigation="Local"` and retain the row's editor, reset, and error parts to preserve keyboard editing and validation.

The **Fluent grid** example keeps the built-in grid template and editors. Copy the dictionary in `Border.Resources` around another inspector to reuse the style. Resting editors blend into the cells. Pointer and keyboard focus bring back the native editor chrome. The selected row uses the accent color in light and dark themes and the system highlight color in High Contrast.

Categories have a trailing chevron. Expandable properties have a leading chevron and indent their children. The row template uses `SideBySide` and `Stacked` to show the column divider only when the label and value share a line. `Standard` and `Compact` control the row padding.

`PropertyGridValueTextInset` aligns the Value heading, plain-text values, and validation messages with the text inside native editors. Its default is zero. The Fluent grid sets it to `11,0,0,0` to match the editor border and padding. A custom row template can use `DisplayText` to inset a summary and `ValueEditor` to let an input control or custom editor supply its own padding.

## Inspect a selected object

The NuGet package includes a C# source generator. Mark a partial class or record class with `[GeneratePropertySheet]` to generate typed accessors for its public readable instance properties. Value types such as `Vector3` can be edited through properties on that class. To choose specific properties and their order, pass their names to the attribute.

```csharp
using System.ComponentModel;
using System.Numerics;
using JPSoftworks.DesktopToolkit.PropertyEditing;

[GeneratePropertySheet(nameof(Name), nameof(Position))]
public partial class Marker
{
    [Category("Marker")]
    public string Name { get; set; } = "Start";

    [Category("Marker")]
    public Vector3 Position { get; set; }
}
```

Add `public Marker CurrentMarker { get; } = new();` to the page's code-behind, then bind the inspector to that instance.

```xml
<controls:PropertyGrid
    xmlns:controls="using:JPSoftworks.DesktopToolkit.Controls"
    SelectedObject="{x:Bind CurrentMarker}" />
```

The generator honors `Category`, `DisplayName`, `Description`, `Browsable(false)`, `ReadOnly(true)`, and directly supplied `DefaultValue` constants. It selects editors for the CLR types listed in the generated editor reference below. Numeric properties accept two-argument numeric `Range` bounds. The generator skips indexers and static members.

If the compiler reports `JPPG001`, follow the message on the annotated class. For example, a nested model and its containing types must be partial, and each name passed to the attribute must identify a readable public instance property.

Expand a `Vector3` row to edit X, Y, or Z. Each component edit replaces the entire vector through the parent setter. The grid reports one parent commit with the old and new vectors. Filtering by a path such as `position.X` temporarily reveals the matching component. Clearing the filter restores the expansion state.

Implement the generated `partial void ConfigurePropertySheet(PropertySheet sheet)` hook to add entries or assign an `EditorKey`. The [Gallery card model](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/PropertyGrid/samples/ViewModels/PropertyGridSampleViewModel.cs) uses generated rows alongside a compiled Zoom slider. Models can also implement `IPropertySheetSource.CreatePropertySheet()` directly and return a fresh sheet for each caller.

The grid owns sheets it creates for the selection and observes the selected model's `INotifyPropertyChanged` events while loaded. A new selection releases the previous sheet. An unsupported object produces an empty inspector. An explicit `Properties` sheet takes precedence and stays owned by its caller. When referencing the source projects locally, add the Generator project as an analyzer reference as shown in the Gallery project.

### Nested objects

In **Comprehensive inspector**, open **All properties > Content > Author > Contact > Email**. Editing the email updates the card byline. Select **Both cards** to edit both addresses, then choose **Undo** to restore each author's original address.

Compose reference objects with `PropertyEntry.Expandable` in a descriptor or a generated model's `ConfigurePropertySheet`. Supply a typed getter, fresh child entries, and an optional summary formatter. Child IDs are local to each parent. The grid builds paths such as `author.contact.email` for filtering and restoring the selected row. Each leaf writes through its own setter. If nested objects change outside the grid, notify the inspected model or call `grid.Refresh()`.

```csharp
var email = PropertyEntry.Text("email", "Email", () => card.Author.Contact.Email,
    value => card.Author = card.Author with { Contact = card.Author.Contact with { Email = value } });
var contact = PropertyEntry.Expandable("contact", "Contact", () => card.Author.Contact, new[] { email }, value => value.Email);
group.Entries.Add(PropertyEntry.Expandable("author", "Author", () => card.Author, new[] { contact }, value => value.Name));
```

### Editing a parent as text

A parent can show a text box beside its disclosure. Supply a setter and either a formatter/parser pair or an explicit `TypeConverter` that converts both to and from strings. The descriptor defines the syntax. For example, the Gallery uses the framework's `TimeSpanConverter` to edit a duration such as `00:02:30` on the parent and total seconds on its child.

```csharp
var seconds = PropertyEntry.Number("seconds", "Total seconds", () => clip.Duration.TotalSeconds,
    value => clip.Duration = TimeSpan.FromSeconds(value));
var duration = PropertyEntry.Expandable("duration", "Duration", () => clip.Duration,
    value => clip.Duration = value, new[] { seconds }, new System.ComponentModel.TimeSpanConverter());
```

For an existing writable entry, call `entry.WithConverter<T>(converter)` or `entry.WithTextConversion<T>(format, parse)` in its descriptor or `ConfigurePropertySheet` hook. Use the entry's declared value type for `T`. A generated `[TypeConverter(typeof(...))]` also applies to the parent while preserving its child entries. A display-only converter produces a summary, and exclusive standard values use a picker.

Child accessors should read the current model, since a parent edit can replace the object. Set `TextCommitMode="OnEnterOrLostFocus"` to apply the complete input on Enter or when focus leaves. A multi-object edit parses and validates each target before writing, and the app can undo it as one change. Nullable value types support clearing. For nullable references, pass `allowsNull: true`.

## Describe a type you do not own

Register a typed factory in the grid's `ObjectDescriptors` collection. For example, this inspector edits the port on a .NET `UriBuilder` directly.

```csharp
using JPSoftworks.DesktopToolkit.PropertyEditing;

inspector.ObjectDescriptors.Add(PropertyObjectDescriptor.Create<UriBuilder>(endpoint =>
{
    var group = new PropertyGroup("endpoint", "Endpoint");
    group.Entries.Add(PropertyEntry.Numeric("port", "Port", () => endpoint.Port,
        value => endpoint.Port = value, minimum: 1, maximum: 65535));
    return new PropertySheet { Groups = { group } };
}));
inspector.SelectedObject = new UriBuilder("https", "example.org", 443);
```

Return a fresh sheet per call and capture the supplied instance in its getters and setters. The grid owns that sheet. It observes `INotifyPropertyChanged` on the original object. For a model such as `UriBuilder`, call `inspector.Refresh()` after changing it elsewhere.

Descriptors match reference types, including subclasses and interface implementations. The first match on that grid wins, so place specific descriptors before broader ones. An unmatched object can still provide its own generated or handwritten sheet. Changing the collection also updates the current selection. For a reusable descriptor, derive from `PropertyObjectDescriptor<T>` and override `CreatePropertySheet(T instance)`. A public parameterless descriptor can be added inside `<controls:PropertyGrid.ObjectDescriptors>` in XAML.

`SelectedObjects` resolves each object separately and intersects the sheets. A selection can mix external descriptors with model-provided sheets. An unsupported member leaves the inspector empty. Portable callers can pass the same descriptors to `PropertySheet.FromObject` or `PropertySheet.FromObjects` and dispose the result.

## Define a sheet

```csharp
using JPSoftworks.DesktopToolkit.PropertyEditing;

public PropertySheet Properties { get; } = new();

private void BuildProperties()
{
    var general = new PropertyGroup("general", "General");
    general.Entries.Add(PropertyEntry.Text("name", "Name",
        () => Name, value => Name = value,
        value => string.IsNullOrWhiteSpace(value) ? "A name is required." : null));
    general.Entries.Add(PropertyEntry.Toggle("enabled", "Enabled",
        () => IsEnabled, value => IsEnabled = value).WithDefaultValue(true));
    general.Entries.Add(PropertyEntry.Number("scale", "Scale",
        () => Scale, value => Scale = value, 0.5, 2, 0.1).WithDefaultValue(1d));
    general.Entries.Add(PropertyEntry.Choice("indent", "Indentation",
        () => Indentation, value => Indentation = value,
        new[] { (2, "2 spaces"), (4, "4 spaces"), (8, "8 spaces") }));
    Properties.Groups.Add(general);
    Properties.Observe(this);
}
```

The view model in this example implements `INotifyPropertyChanged`. Call `BuildProperties` once after initializing its values, then dispose the sheet when the owning view model is released. `Observe` replaces the previously observed source; it does not own or dispose that source. Use `Refresh()` when data changes through another source. Mutate bound sheets and source properties on the UI thread. Give groups and entries stable IDs that are unique within the sheet.

```xml
<controls:PropertyGrid
    xmlns:controls="using:JPSoftworks.DesktopToolkit.Controls"
    Properties="{x:Bind ViewModel.Properties, Mode=OneWay}"
    LabelWidth="124" />
```

## Editors and values

| Factory | Value | Default editor |
| --- | --- | --- |
| `Text` | `string` | TextBox with immediate updates |
| `Number` | `double` | NumberBox with bounds and step |
| `Numeric<T>`, `NullableNumeric<T>` | Numeric value, optionally nullable | Typed input with stepping, bounds, and clearing for nullable values |
| `Parsed<T>` | `IParsable<T>` value type | TextBox with a typed, current-culture parser |
| `EnumChoice<T>`, `NullableEnumChoice<T>` | Enum or nullable enum | ComboBox preserving the enum type, with an explicit **Not set** option for nullable properties |
| `Flags<T>`, `NullableFlags<T>` | Flags enum | Dropdown with a checkbox for each named mask |
| `Toggle` | `bool` | ToggleSwitch |
| `NullableToggle` | `bool?` | Choice of Not set, True, and False |
| `Converted<T>` | Value with an explicit `TypeConverter` | Converted text, a list of exclusive standard values, or read-only display |
| `Choice<T>` | Original `T` | ComboBox using display labels |
| `Date` | `DateTimeOffset?` | CalendarDatePicker |
| `Vector` | `Vector3` | Expandable summary with three numeric component editors |
| `Expandable<T>` | Composite value | A summary or a converter-backed parent editor with explicitly supplied child entries |
| `Create<T>` | Any explicitly supplied `T` | Read-only text, or the specified editor kind |

Omit a setter to make an entry read-only. `IsReadOnly`, `IsEnabled`, and `IsVisible` can change at runtime. `Description` becomes help text and appears below the grid when that property receives focus. `WithDefaultValue` enables a reset button; a nullable date can use `WithDefaultValue(null)` to provide a clear action.

`Numeric<T>` parses and steps in the property's CLR type. For example, a nullable decimal can use an exact currency increment.

```csharp
var budget = PropertyEntry.NullableNumeric("budget", "Budget", () => Budget, value => Budget = value,
    minimum: 0m, step: 0.01m);
```

Values are checked before calling the setter. Validation failures leave the model unchanged and show an inline error; Escape cancels an invalid draft. Setter exceptions become errors, but setters should validate before mutating so a failed operation is atomic. The grid rereads the source after a successful edit to display any normalization performed by the model. External source changes refresh the UI without being reported as user commits.

### Model validation

When a selected object implements `INotifyDataErrorInfo`, the grid reads its existing property errors and listens for `ErrorsChanged`. An asynchronous result updates the affected row even if its value has stayed the same. For a multi-object selection, each row shows the distinct messages from all matching targets. Canceling a draft clears its input error. A model error stays visible until the model clears it.

Generated entries query the CLR property name. An external descriptor can map a differently named row to the model's validation key.

```csharp
var title = PropertyEntry.Text("caption", "Caption", () => document.Title, value => document.Title = value);
title.ValidationPropertyName = nameof(document.Title);
```

Manual entries use their full, case-sensitive ID as the validation key, including any parent path. If the ID is `title` and the model reports `Title`, set `ValidationPropertyName = nameof(document.Title)`. For a nested row such as `size.width`, use the exact key the selected model passes to `ErrorsChanged` and accepts in `GetErrors`, for example `Size.Width`.

A caller-owned sheet can subscribe with `sheet.Observe(document)`. Create or observe it on the UI thread to deliver background notifications on that thread's synchronization context. Dispose the sheet to detach. The grid manages this lifetime for `SelectedObject` and `SelectedObjects`.

`PropertyEntry.GetErrors(nameof(PropertyEntry.Value))` returns the individual messages. Use `PropertyEditCompleted` to record edits. Validation notifications themselves leave undo history untouched. The app decides whether a reported error should block saving.

## Reset and serialization

For a constant default, use `[DefaultValue(100d)]` on the model or `entry.WithDefaultValue(100d)` in a descriptor. For an instance-specific default, the generator recognizes synchronous, parameterless instance methods named `Reset<PropertyName>` (returning `void`) and `ShouldSerialize<PropertyName>` (returning `bool`). Methods can be private on the generated partial class or inherited and accessible. The generated code calls them directly. When both forms are declared, a supported `[DefaultValue]` constant takes precedence.

```csharp
[GeneratePropertySheet(nameof(Position))]
public partial class Marker
{
    public Vector3 Position { get; set; }
    public Vector3 Home { get; init; }

    private void ResetPosition() => Position = Home;
    private bool ShouldSerializePosition() => Position != Home;
}
```

`entry.ShouldSerialize()` exposes the model's decision to the host. A predicate alone provides that decision. A reset method alone is available whenever the entry is editable. With a constant default, the grid compares the current value with the default. A writable property with neither convention nor default returns true. Keep predicates side-effect-free. Notify the grid when a dependency changes using `INotifyPropertyChanged` or `grid.Refresh()`.

A handwritten or external descriptor can configure a property when building its sheet. To customize an existing generated sheet, start with `((IPropertySheetSource)model).CreatePropertySheet()`, edit its entries, and return it.

| Descriptor call | Effect |
| --- | --- |
| `entry.WithReset(reset, shouldSerialize)` | Replaces a generated method or constant with the supplied callbacks. The predicate is optional. |
| `entry.WithDefaultValue(value)` | Replaces both callbacks with a typed constant and its equality comparison. |
| `entry.WithShouldSerialize(predicate)` | Replaces only the predicate. Pass `null` for the standard fallback, or `static () => false` to exclude the property from serialization. |
| `entry.WithoutReset()` | Hides and disables reset while keeping the serialization decision and ordinary editing. |

Configure these hooks on each object's entry. A shared row offers reset when every target supports it and is editable. Clicking Reset runs only the targets whose predicates return true. If a predicate throws, `ShouldSerialize()` propagates the error to the caller and the grid disables Reset. If a callback or validation fails during reset, the grid attempts to restore each affected target. A successful change produces one `PropertyEditCompleted` for the host's undo stack. Redo restores the captured results even if a model's default has since changed.

By default, undo captures the value exposed by the property. An inherited property may clear a local override while showing the same effective value. Use `WithUndoState` to capture the actual local state in that case. Supply an immutable snapshot and a restore callback that sends the model's normal change notifications. Undo and redo check this state for intervening edits.

```csharp
entry.WithReset(model.ClearLocalSize, () => model.LocalSize.HasValue)
     .WithUndoState(() => model.LocalSize, value => model.LocalSize = value);
```

In **Comprehensive inspector**, **All properties** resets Position to each card's home coordinates. The **Layout only** external descriptor resets Position to the layout origin.

## Generated editor reference

| CLR property | Generated editor | Editing behavior |
| --- | --- | --- |
| `string`, including nullable strings | TextBox | Commits text. An empty edit produces an empty string. |
| `bool` | ToggleSwitch | An aggregate selection uses a checkbox that can show a mixed state. |
| `bool?` | ComboBox | Not set, True, and False are individual choices. |
| `double` | NumberBox | Two-argument numeric `Range` bounds are honored. |
| `sbyte`, `byte`, `short`, `ushort`, `int`, `uint`, `long`, `ulong`, `float`, `decimal`, their nullable forms, and `double?` | Typed numeric input | Type, press Up or Down, or use the step buttons. Nullable rows provide a clear action. |
| Ordinary enum, including its nullable form | ComboBox | Writes the original enum value. For a nullable enum, **Not set** writes null. A mixed selection starts with no selected item. |
| `[Flags]` enum and its nullable form | Flags picker | Toggle a named mask, clear all bits to zero, or explicitly set a nullable value to null. |
| `DateTimeOffset?` | CalendarDatePicker | Supports an empty date and a null default. |
| `System.Numerics.Vector3` | Expandable summary | Editing X, Y, or Z writes its owning vector and preserves its siblings. |
| `Guid`, `char`, `TimeSpan`, `DateTime`, `DateOnly`, `TimeOnly`, their nullable forms, and non-nullable `DateTimeOffset` | Converted text | Uses a statically selected framework converter and the current culture. |
| Type or property declaring `[TypeConverter(typeof(...))]` | Converter-defined | Supports round-trip text or exclusive standard values. |
| Other types | Formatted text | The generated entry retains its public setter. A custom editor can call `TrySetValue` with the original CLR type. |

Public getters without a public writable setter, init-only setters, and `[ReadOnly(true)]` produce read-only generated rows.

## Type converters

Apply `[TypeConverter(typeof(MyConverter))]` to the value type or to a property. A property-level converter takes precedence. The generator calls an accessible converter constructor accepting `Type` or a parameterless constructor. With a string-only declaration, an inaccessible constructor, or a converter without a usable input format, the built-in row displays the value as text. A custom editor can still write a typed value through a public setter. Custom converters used in a Native AOT app must themselves support trimming.

A converter that supports conversion to and from strings gets a text editor. One that supplies exclusive standard values gets a dropdown of typed values with converted labels. An explicit sheet can supply a converter instance and an optional `ITypeDescriptorContext` with `PropertyEntry.Converted`. Pass `allowsNull: true` for a clearable reference value. Nullable value types support clearing automatically.

## Categories and view state

Use stable, unique group IDs and unique entry IDs within each group. Declare category IDs separately from their captions. `Display(Order)` orders entries within a group. Equal orders retain the selected member order. Captions and help can come from public static string resource properties using `ResourceType`. The generator emits direct member access.

```csharp
[PropertyCategory("layout", "Layout", Order = 1, IsExpanded = false)]
[GeneratePropertySheet]
public partial class Shape
{
    [Category("layout"), Display(Order = 1)]
    public Vector3 Position { get; set; }
}
```

The host defines each view and its contents. Bind the control's `ViewKey` to an app-defined view ID, or set `sheet.ViewKey` while constructing a sheet. For example, use `"summary"` and `"layout"`. A nonempty control key overrides the sheet key. Changes to the view and source in the same UI turn resolve together. In a generated model use the `ConfigurePropertySheet` hook. A nonempty key identifies the same view across model instances and source kinds. A grid remembers expansion, the selected property path, filter text, and scroll offset in each named view. Returning to a view resolves the saved IDs against the incoming model. These snapshots never contain property values, pending text, or model references. Restoring a view leaves keyboard focus with the user.

Without an explicit key, generated sheets share expansion by inspected model type. An explicit sheet keeps its own state, and filter text carries across unkeyed selections. To preserve state when replacing the grid itself, save the `PropertySheetViewState` returned by `grid.CaptureViewState()` and pass it to `grid.RestoreViewState(snapshot)` once the new sheet is loaded.

## Contextual help

Select a property and press F1 or use the help button under the list. `Description` appears when a property receives focus and is available to assistive technology. Add `HelpContent` for a longer explanation. Strings wrap in the default flyout. For structured help, assign an application model as `HelpContent` and provide a compiled `HelpContentTemplate` whose data type matches that model.

Set `IsDescriptionPaneVisible="False"` to hide both the description and the help button and give that space to the list. F1 and `ShowPropertyHelp()` still request help for the selected property.

```csharp
entry.Description = "Scale used for the preview.";
entry.HelpContent = "100% shows the original size. Reset to return to 100%.";
```

For a richer flyout, a host can use its own help model and compiled template. In the following example `local` is the namespace of `FieldHelp`.

```csharp
public sealed record FieldHelp(string Explanation, string Example);

// While configuring the entry:
entry.HelpContent = new FieldHelp("Scale relative to the original.", "125% enlarges the preview by one quarter.");
```

```xml
<controls:PropertyGrid.HelpContentTemplate>
    <DataTemplate x:DataType="local:FieldHelp">
        <StackPanel Spacing="4">
            <TextBlock Text="{x:Bind Explanation}" TextWrapping="Wrap" />
            <TextBlock Text="{x:Bind Example}" TextWrapping="Wrap" />
        </StackPanel>
    </DataTemplate>
</controls:PropertyGrid.HelpContentTemplate>
```

Handle `PropertyHelpRequested` to route F1 and the button to host-provided help. The event supplies the exact entry, including a component such as `position.X`. Set `Handled = true` after presenting help. When a row has no help or handler, the button is hidden and F1 can continue to the host.

## Keyboard and editing

Tab through the grid in display order. A category or nested property with children has a focusable disclosure button. Once an editor has focus, type or use its usual keys to edit the value. Use Ctrl+Up or Ctrl+Down to move directly to another row while editing.

| Action | Behavior |
| --- | --- |
| Tab / Shift+Tab | Move forward or backward through the filter, column divider, visible disclosures, editors and enabled actions such as Clear and Reset. At the ends, continue to the surrounding controls. |
| Up / Down on a disclosure or focused row action | Move to the previous or next visible row. |
| Ctrl+Up / Ctrl+Down in a row | Move one row without stepping a number, moving a slider or changing a choice. |
| Right / Left on a disclosure | Expand / collapse. Right again enters the first child. Left again on a collapsed property returns to its parent. These directions reverse in right-to-left layouts. |
| Enter or Space on a disclosure | Toggle the category or nested property. |
| Space or Enter on Reset | Restore the property's default. When Reset becomes unavailable, focus returns to that property's editor. |
| Ctrl+F inside the grid | Focus the property filter and select its contents. |
| Enter in the filter | Focus the first matching property editor. Both `position x` and `position.X` find X. |
| Escape in the filter | Clear the filter and restore the unfiltered expansion. |
| F1 on a property | Request contextual help. |
| Left / Right on the column divider | Resize the label column. The divider also supports pointer dragging. |
| Enter / Escape in a deferred text editor | Commit / discard the draft. Leaving the field also attempts a commit. |

For example, focus **Transform** in the Gallery's **Nested properties** example. Press Down to reach **Position**, Right to expand it, and Right again to focus **X**. Ctrl+Down moves to **Y** with its value intact. Focusing a mixed or nullable editor also preserves its value.

Set `IsCompact="True"` for a denser inspector. Set `TextCommitMode="OnEnterOrLostFocus"` to defer built-in text editors. Immediate commits remain the default. Setters and validation run only when a draft commits. Rejected text stays available for correction. A replacement source or an external change to the same value discards its old draft.

## Multiple objects and undo

Bind `SelectedObjects` to an enumerable of models covered by external descriptors or implementing `IPropertySheetSource` directly or through generation. Observable selections refresh as their membership changes. Common categories and entries are matched by ID, CLR type, and editor kind. The grid intersects choices and numeric ranges. A mixed value displays **Multiple values**. A component edit uses each model's current parent value. Read-only or disabled targets protect the whole shared row. Reset applies each target's own default.

A shared null in a nullable scalar editor displays **Not set**. Focusing a mixed row preserves every value. Clearing assigns null to each writable target. Numeric stepping starts from each target's own value, and a step from null chooses zero or the nearest allowed bound. Toggling a flag changes only that mask on each target and preserves unrelated or unnamed bits. The flags picker offers separate actions for zero and null.

When reading an entry, check `HasMixedValue` alongside `Value`. The `Value` accessor returns null for both a mixed selection and a shared null. Aggregate change events expose `OldValueWasMixed` and `NewValueIsMixed` for the same reason.

### Connect an existing undo system

Subscribe to `PropertyEditCompleted` on the grid. By the time the event fires, the setter has already updated the model. Record **one already-applied command** for the event, including when a gesture updates multiple objects. Its `Changes` collection holds the individual old and new values.

In this example, `history.RecordApplied` and `history.IsReplaying` belong to the application. The first stores a label and two `Func<bool>` callbacks. The second prevents a replay from adding another history item.

```csharp
private void OnPropertyEditCompleted(object? sender, PropertyEditEventArgs edit)
{
    if (history.IsReplaying)
        return;

    history.RecordApplied(edit.Entry.DisplayName, edit.TryUndo, edit.TryRedo);
}
```

Move the command between the undo and redo stacks only when its callback returns `true`. For example, editing X from 2 to 12 on a `Vector3(2, 3, 4)` records the parent vector. Undo restores `(2, 3, 4)`. If another part of the app has since changed the vector, undo returns `false` and preserves that change. With multiple objects, each target gets its own original vector back.

The grid groups pointer edits to a custom slider into one gesture. A custom editor can group other live writes with `using (entry.BeginEdit())`. Keep edit records with the document that owns their target objects and release them when its history is cleared. Batch writes prevalidate the targets and attempt rollback if a setter rejects a write. The host owns side effects performed by its setters.

## Custom editors

Set an entry's `EditorKey`, then register a typed data template. The row retains its label, description, validation message, and reset affordance around your editor.

```csharp
var zoom = PropertyEntry.Number("zoom", "Zoom",
    () => Zoom, value => Zoom = value, 50, 200, 5).WithDefaultValue(100d);
zoom.EditorKey = "zoom";
```

```xml
<DataTemplate x:Key="ZoomEditor" x:DataType="editing:PropertyEntry">
    <Slider Value="{x:Bind NumberValue, Mode=TwoWay}"
            Minimum="{x:Bind Minimum}" Maximum="{x:Bind Maximum}"
            SmallChange="5" StepFrequency="5" AutomationProperties.Name="Zoom" />
</DataTemplate>

<controls:PropertyGrid Properties="{x:Bind ViewModel.Properties}">
    <controls:PropertyGrid.Editors>
        <controls:PropertyEditorDefinition
            Key="zoom" EditorTemplate="{StaticResource ZoomEditor}" />
    </controls:PropertyGrid.Editors>
</controls:PropertyGrid>
```

Declare `xmlns:controls="using:JPSoftworks.DesktopToolkit.Controls"` and `xmlns:editing="using:JPSoftworks.DesktopToolkit.PropertyEditing"` on the containing view. The template receives a `PropertyEntry`; its `Value`, `TextValue`, `NumberValue`, `BooleanValue`, and `DateValue` setters all use the validation path. For arbitrary types, cast `Value` or pass a typed adapter through observable `EditorData`. Custom editors should commit through the entry to retain validation and change events, and supply accessible names for their controls.

To replace the editor for a CLR type throughout one grid, assign a WinUI `DataTemplateSelector` to `EditorTemplateSelector`. In `SelectTemplateCore(object item, DependencyObject container)`, cast `item` to `PropertyEntry` and match `entry.ValueType`, for example `typeof(decimal?)`. Return your template for that type and `null` to fall back to `EditorKey` and then the built-in editor. Use the declared type for this check so a nullable value still matches when it is empty.

A mixed row uses the built-in presentation until all targets share a value. An editor that handles mixed values can opt in on its `DataTemplate`. The same setting works for a keyed editor or a template returned by a selector.

```xml
<DataTemplate x:Key="AccentEditor" controls:PropertyGrid.SupportsMixedValues="True">
    <Button Content="Apply blue" Click="OnApplyBlue" />
</DataTemplate>
```

```csharp
private void OnApplyBlue(object sender, RoutedEventArgs args)
{
    if (((Button)sender).DataContext is PropertyEntry entry)
        entry.TrySetValue(new Swatch(0, 0, 255));
}
```

Here `Swatch` is the application's property type. Commit on an explicit user action. A template with a value preview should inspect `entry.HasMixedValue` before reading `entry.Value`. Both a mixed selection and a shared null return null from `Value`. One successful multi-object edit produces one undo record that restores each original value.

Adding or changing an editor registration updates existing rows. Global or per-entry read-only mode disables custom editors. Native read-only text remains selectable.

The demo demonstrates a compiled custom slider in a published Native AOT app. App-specific editor models and third-party controls must also be AOT-compatible. No runtime XAML loading or reflection-based `SelectedObject` inspection is used.

## Presentation

| Property | Default | Behavior |
| --- | --- | --- |
| `SelectedObject` | null | Object with an external, generated, or manually implemented property sheet |
| `ObjectDescriptors` | empty | Ordered external descriptors for single and multiple selection |
| `Properties` | null | Caller-owned sheet with highest precedence |
| `ViewKey` | null | Host-defined identity for preserving a view's place |
| `SelectedObjects` | null | Common properties of a selection, ahead of SelectedObject |
| `IsCompact` | false | Reduce vertical row spacing |
| `TextCommitMode` | Immediate | Commit timing for built-in text editors |
| `HelpContentTemplate` | null | Optional template for a property's help model |
| `IsGrouped` | true | Collapsible groups in declared order; false sorts properties alphabetically |
| `FilterText` | empty | Case-insensitive match on label, ID or component path, description, or group name |
| `IsSearchVisible` | true | Show the built-in filter field |
| `IsColumnHeaderVisible` | true | Show the Property and Value headings and the resize handle in the two-column layout. Set to false to hide all three. Compact-width layouts hide them automatically. |
| `IsDescriptionPaneVisible` | true | Allow the selected property's description and help button to appear below the list |
| `IsReadOnly` | false | Disable edits and reset through this grid |
| `LabelWidth` | 124 | Requested label-column width, constrained to available space |
| `SelectedProperty` | null | Entry last focused; bind TwoWay to observe selection |
| `Editors` | empty | Keyed custom editor definitions |
| `EditorTemplateSelector` | null | App-specific editor selection |

### Localizing the inspector

Supply translations for the `JPSoftworks.DesktopToolkit.PropertyGrid` catalog through the toolkit's `IStringResourceLoader` or application RESW resources. The catalog covers headings, filter and empty states, accessible actions, default category and picker captions. The [English catalog](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/PropertyGrid/src/Strings/en-US/JPSoftworks.DesktopToolkit.PropertyGrid.resw) lists each key and format argument.

Assign `ToolkitLocalization.StringResourceLoader` to switch loaders, or call `ToolkitLocalization.InvalidateStringResources()` after the active language changes. Existing controls update in place. Templates can supply their own headings and tooltips. Supply translated property captions, help content and choice labels in the model or descriptor.

The grid localizes built-in validation messages in the row and in the editor's UI Automation help text. For example, override `InvalidValue` for a parse failure or `NumberMinimum` for a lower bound (`{0}`). A language change updates an existing error without discarding the edit. The grid displays messages from validators, exceptions and `INotifyDataErrorInfo` as supplied. The standalone Property Editing API keeps its English defaults in `PropertyEntry.ErrorText` and `GetErrors`.

Category headers span the grid. Select a header to expand or collapse its category. A property with children has a disclosure button on its name. A guide runs from that button to its visible children. It branches at each sibling and ends at the last child, including when a filter narrows the tree. Properties at the same level share a label alignment. Both disclosure buttons support Enter and Space when focused.

The default theme exposes `PropertyGridCategoryBackgroundBrush`, `PropertyGridCategoryFontSize`, `PropertyGridDividerBrush`, and `PropertyGridChildGuideBrush` for applications that customize the hierarchy.

Filtering temporarily reveals matching properties without changing `PropertyGroup.IsExpanded`. Empty groups are omitted. Groups and entries are observable collections; the grid follows insertions, removals, and metadata updates. Below 300 DIPs, rows place labels above editors. Native controls use theme resources, including High Contrast resources; actual screen-reader and High Contrast interaction still require application testing.

The Gallery's **Comprehensive inspector** uses a generated sheet for **All properties** and an external `CardLayoutDescriptor` for **Layout only**. Both views edit the same cards. Select both cards to try mixed values and undo a component edit.
