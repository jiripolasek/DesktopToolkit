# KeyVisual

Show keycaps and let users view or edit keyboard shortcuts in a WinUI 3 app.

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

For a local preview, run `./eng/Build.ps1` from the toolkit checkout and add `artifacts/packages` to your NuGet sources.
Keep your regular sources enabled for dependencies.

Run this command from your WinUI app project directory.

```powershell
dotnet add package JPSoftworks.DesktopToolkit.Controls.KeyVisual --version 0.1.0-preview.4
```

## Usage

Compose keycaps with text to describe a keyboard shortcut.

```xml
<StackPanel xmlns:keys="using:JPSoftworks.DesktopToolkit.Controls"
            Orientation="Horizontal" Spacing="6">
    <keys:KeyVisual Content="Ctrl" />
    <TextBlock Text="+" VerticalAlignment="Center" />
    <keys:KeyVisual Content="Up" RenderKeyAsGlyph="True" />
</StackPanel>
```

Set `Content` to a label, a `Windows.System.VirtualKey` value, or an integer Windows virtual-key code.
`RenderKeyAsGlyph` renders the arrow, Enter, Backspace, and Shift keys as symbols. Windows, Office, and Copilot
keycaps use their logos. Change `State` to `Warning` or `Error` to highlight a keycap.

Merge the following dictionary into the relevant XAML resources to use the named styles.

```xml
<ResourceDictionary Source="ms-appx:///JPSoftworks.DesktopToolkit.Controls.KeyVisual/Themes/KeyVisualStyles.xaml" />
```

| Style | Typical use |
| --- | --- |
| `DefaultKeyVisualStyle` | Standard 26 DIP keycaps |
| `SmallKeyVisualStyle` | Compact 22 DIP keycaps in help and dense rows |
| `LargeKeyVisualStyle` | 48 DIP keycaps with 18 DIP labels for capture surfaces |
| `TextOnlyKeyVisualStyle` | Unframed, text-only shortcut hints in command lists |
| `SubtleKeyVisualStyle` | Transparent keycap chrome |
| `AccentKeyVisualStyle` | Highlighted keys |

The keycap sizes use square minimums. Longer labels can grow horizontally. `RenderAsText` displays the label
for keys that ordinarily show a logo or glyph.

The control exposes its key label to UI Automation and stays out of the tab order. Set
`AutomationProperties.Name` to override the label. Pair validation colors with text that explains the state.

## Display a shortcut

Bind a `KeyboardShortcut` to `ShortcutPresenter.Shortcut` to show the whole chord in a command list or help view.
The presenter orders the modifiers and primary key, and UI Automation reads them as a single label.

```xml
<keys:ShortcutPresenter Shortcut="{x:Bind ViewModel.OpenShortcut}"
                        KeycapStyle="{StaticResource SmallKeyVisualStyle}" />
```

`KeycapStyle` applies to every keycap. The toolkit's default is `DefaultKeyVisualStyle`. A null shortcut clears
the display. Use `KeyVisual` for a standalone key such as an unmodified arrow.

In the local preview after `0.1.0-preview.5`, set `KeySpacing` to adjust the gap between
keycaps in device-independent pixels. The default is 4. For a compact hint, use
`<keys:ShortcutPresenter Shortcut="{x:Bind ViewModel.OpenShortcut}" KeySpacing="2" />`.

## Edit a shortcut

`ShortcutEditor` opens a dialog and previews the assigned shortcut with keycaps. Bind its `Shortcut` property
two-way to a `KeyboardShortcut?` in your view model. The control writes the new value when the user selects Save.
If another `ContentDialog` is open, `EditAsync()` returns `false` and preserves the shortcut. Close the host dialog before opening the shortcut editor.
Set `Strings` to a `ShortcutEditorStrings` instance to customize the editor's labels, capture instructions, and feedback.
Blank labels and missing or invalid message formats use the next available localized resource, with embedded English as the fallback.

```xml
<keys:ShortcutEditor Shortcut="{x:Bind ViewModel.ActivationShortcut, Mode=TwoWay}"
                     DefaultShortcut="{x:Bind ViewModel.DefaultActivationShortcut}"
                     AllowClear="True" />
```

```csharp
var shortcut = new KeyboardShortcut(VirtualKey.Space, VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift);
```

The value stores a `Windows.System.VirtualKey` and `VirtualKeyModifiers`. Set `DefaultShortcut` to offer
**Use default**. Set `AllowClear` to offer **None**, which saves an unassigned shortcut as `null`. Tab and
Shift+Tab move focus, and Escape cancels the dialog.

Capture runs while the shortcut box has focus and receives keys delivered by Windows. Set
`IncludeWindowsKey="True"` on the editor to add the Windows modifier to newly captured chords.
The saved shortcut and **Use default** value retain the modifiers supplied by the app.
Assigned shortcuts use accent keycaps. Set `PreviewKeycapStyle` to override them, for example with
`{StaticResource DefaultKeyVisualStyle}` for neutral keycaps. Set it to `null` to restore the accent style.
The dialog uses large keycaps for the live preview. Hold modifiers to preview them, then press a main key to
stage the chord. Releasing the modifiers alone restores the staged shortcut. Validation feedback is shown
alongside the staged shortcut.

### Restrict shortcuts and handle conflicts

Set `ValidateShortcut` to return a message for a restricted chord or `null` to allow it. The editor shows the
message and disables Save. Set `FindConflict` to return the existing assignment or `null` if the chord is free.

```csharp
var print = new KeyboardShortcut(VirtualKey.P, VirtualKeyModifiers.Control);
editor.ValidateShortcut = shortcut => shortcut == print ? "Ctrl+P is reserved for printing." : null;
editor.FindConflict = shortcut =>
{
    var owner = bindings.FindOwner(shortcut);
    return owner is null ? null : new ShortcutConflict(owner.Id, owner.DisplayName,
        owner.CanBeReplaced ? () => bindings.TryReassign(shortcut, owner.Id, "open-launcher") : null);
};
```

A conflict with a replacement callback offers **Replace**. A conflict without one displays the owner and blocks
saving. Give each assignment a stable, unique `OwnerId` so the editor can verify the user is confirming the same
assignment. The editor rechecks both callbacks on submission and asks for confirmation again if the replacement
target changes.

The host owns shortcut registration. Its replacement callback must verify the expected owner and transfer the
shortcut atomically, returning `true` only after success. Returning `false` keeps the dialog open and preserves
the editor's saved value. Clearing or keeping the current assignment bypasses validation and conflict lookup.

### Check and replace through IPC

Use `ValidateShortcutAsync` and `FindConflictAsync` when validation or conflict lookup requires I/O. Validation
must pass before conflict lookup begins. Set `TryReplaceAsync` on the conflict to perform the reassignment
asynchronously. Each async callback takes precedence over its synchronous counterpart.

```csharp
editor.ValidateShortcutAsync = (shortcut, cancellationToken) =>
    policy.GetRestrictionAsync(shortcut, cancellationToken);

editor.FindConflictAsync = async (shortcut, cancellationToken) =>
{
    var owner = await bindings.FindOwnerAsync(shortcut, cancellationToken);
    if (owner is null)
    {
        return null;
    }

    return new ShortcutConflict(owner.Id, owner.DisplayName)
    {
        TryReplaceAsync = owner.CanBeReplaced
            ? () => bindings.TryReassignAsync(shortcut, owner.Id, "open-launcher")
            : null,
    };
};
```

The editor keeps capturing while a check is pending and disables submission until the current result arrives.
Validation and conflict lookup share a token that is canceled when the draft changes or the dialog closes.
The editor ignores late responses and rechecks the current combination on submission. After the user confirms
a replacement, the editor holds the confirmed draft until the callback reports the transaction's outcome.

The gallery's **Async shortcut checks** sample uses simulated IPC delays.

## Shortcut control templates

In the local preview after `0.1.0-preview.5`, `ShortcutPresenter` and `ShortcutEditor` derive
from WinUI `Control`. **Rebuild every app and library that uses these controls**, including
consumers of the Controls bundle. Previously compiled `x:Bind` code can call `UserControl`
members and throw when a shortcut changes if you replace only the runtime assemblies.

The XAML tags, shortcut properties and `EditAsync()` stay the same. Change references
such as `UserControl view = new ShortcutEditor();` to `Control view = new ShortcutEditor();`.
For custom content, replace uses of inherited `UserControl.Content` with a `ControlTemplate`.
Remove direct calls to the generated `InitializeComponent`, `Connect` and `GetBindingConnector`
methods. WinUI loads the default templates automatically.

Use `EditButtonStyle` to style the button that opens the dialog. Supply a WinUI `Style`
targeting `Button`. Set it to `null` to restore `SubtleButtonStyle`. In the default template,
set `Background`, `Foreground`, `BorderBrush`, `BorderThickness` and `CornerRadius` on that button
style. The editor passes through padding, minimum height and alignment. The dialog actions keep
their own styles.

For example, show a standard WinUI button with neutral keycaps. Merge `KeyVisualStyles.xaml`
as shown above for `DefaultKeyVisualStyle`. WinUI supplies `DefaultButtonStyle`.

```xml
<keys:ShortcutEditor Shortcut="{x:Bind ViewModel.ActivationShortcut, Mode=TwoWay}"
                     EditButtonStyle="{StaticResource DefaultButtonStyle}"
                     PreviewKeycapStyle="{StaticResource DefaultKeyVisualStyle}"
                     AutomationProperties.Name="Change launcher shortcut" />
```

The controls no longer merge `KeyVisualStyles.xaml` into each instance's `Resources`. If you
looked up a named style there, merge the dictionary into the page or app as shown above and
look up the style in those resources.

A null `ShortcutPresenter.KeycapStyle` now uses the implicit `KeyVisual` style in scope, including
an app-wide override. Set `KeycapStyle="{StaticResource DefaultKeyVisualStyle}"` to pin the toolkit style.

The editor forwards `AutomationProperties.LabeledBy`, `Name` and `HelpText` to the edit button
unless the template supplies its own values. Use `LabeledBy` to associate a visible label with the
button or give the editor a distinct name such as "Change launcher shortcut". A label takes precedence
over the generated action name. Leave the help text unset to announce the current chord.

After changing the language or the app's resource loader data, call
`ToolkitLocalization.InvalidateStringResources()`. Open dialogs refresh their labels and
feedback while preserving the draft and pending operations. Explicit strings and messages
returned by the app's validator stay as supplied. Assigning a different `Strings` object
affects the next dialog.

For a vertical arrangement, replace the presenter's template and bind the panel's spacing
to `KeySpacing`.

```xml
<keys:ShortcutPresenter Shortcut="{x:Bind ViewModel.OpenShortcut}" KeySpacing="8">
    <keys:ShortcutPresenter.Template>
        <ControlTemplate TargetType="keys:ShortcutPresenter">
            <StackPanel x:Name="PART_Keys" Orientation="Vertical" Spacing="{TemplateBinding KeySpacing}" />
        </ControlTemplate>
    </keys:ShortcutPresenter.Template>
</keys:ShortcutPresenter>
```

- The presenter fills an empty `Panel` named `PART_Keys`. Without it the presenter has no visible keycaps.
- The editor opens its dialog from a `ButtonBase` named `PART_EditButton`. Keep the button in the tab
  order. In a custom template, bind the button's `Style` to `EditButtonStyle` and provide an
  appropriate fallback for a null style. If you omit the button, call `EditAsync()` from your
  own action. The optional `PART_AssignText` (`TextBlock`) receives the localized assignment prompt.
- The editor switches between `Assigned` and `Unassigned` in the `AssignmentStates` group. To show
  the saved chord, bind a nested presenter's `Shortcut` and `KeycapStyle` to the editor's
  `Shortcut` and `PreviewKeycapStyle` using `TemplateBinding`. The default template scopes the
  accent keycap style to that preview.
