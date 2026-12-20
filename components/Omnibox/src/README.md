# Omnibox

Use `Omnibox` for search, scoped commands, and editable locations. Install it alone for search or add BreadcrumbsBar for an editable trail.

## Installation

The package targets WinUI 3 applications on .NET 8, .NET 10, and .NET 11, with Windows 10 version 2004 or later. Use Windows App SDK 1.8.260317003 or later. The Controls bundle also includes this package.

Omnibox requires preview.6 or later. If your feed offers the package, run this command in your app project directory.

```powershell
dotnet add package JPSoftworks.DesktopToolkit.Controls.Omnibox --prerelease
```

If the package is unavailable, build it from the toolkit checkout. Use the same build of Core. For the editable address example, build BreadcrumbsBar from the same checkout.

```powershell
$component = ./eng/Get-Components.ps1 | Where-Object slug -eq 'omnibox'
./eng/Build.ps1 -ReleaseTag $component.tag
```

Configure the [local package source](../../../eng/README.md#build-and-run), then switch to your app project directory in the same PowerShell session.

```powershell
dotnet add package JPSoftworks.DesktopToolkit.Controls.Omnibox --version $component.version
```

Declare `xmlns:controls="using:JPSoftworks.DesktopToolkit.Controls"` on the page. The default templates load automatically.

## Usage

Place the search box and a result label in an empty WinUI page.

```xml
<StackPanel Spacing="8">
    <controls:Omnibox x:Name="SearchBox"
                      AutomationProperties.Name="Search the workspace"
                      PlaceholderText="Try design"
                      QueryIconSource="{x:Null}" />
    <TextBlock x:Name="SearchResult" AutomationProperties.LiveSetting="Polite" TextWrapping="Wrap" />
</StackPanel>
```

Import `System`, `System.Linq`, `System.Threading.Tasks`, and `JPSoftworks.DesktopToolkit.Controls` in the page's code-behind. Add this code after `InitializeComponent()` in the page constructor.

```csharp
var documents = new OmniboxSuggestion[]
{
    new("Design brief") { Value = 101 },
    new("Design review") { Value = 102 },
    new("Release checklist") { Value = 103 },
};

SearchBox.SuggestionProvider = async (query, cancellationToken) =>
{
    await Task.Delay(150, cancellationToken);
    return documents.Where(item => item.Label.Contains(query.Text, StringComparison.OrdinalIgnoreCase)).ToArray();
};

SearchBox.QuerySubmitted += (_, args) =>
{
    SearchResult.Text = args.Suggestion?.Value is int id
        ? $"Opened {args.Text} (item {id})."
        : $"Searched for {args.Text}.";
};
```

Type `design` and choose **Design review**. The result shows item 102 from the suggestion's `Value`. Press Enter without selecting a suggestion to submit the text you typed.

The delay simulates an asynchronous lookup. In your app, forward `cancellationToken` to the search service. Each suggestion can carry its own text, description, icon, app object, and optional command.

### Suggestion icons

The built-in templates align all result labels in one column. Use `SuggestionIconColumnMode` to control the space reserved for icons.

| Mode | Behavior |
| --- | --- |
| `Auto` (default) | Reserve space if any result has an `IconSource`, including results outside the viewport. Results hidden behind Show more count only after expansion. |
| `Always` | Keep the column even for text-only results so labels stay in place as you type. |
| `Never` | Hide icons and remove the column. |

Set `SuggestionIconColumnMode="Always"` in XAML or `SearchBox.SuggestionIconColumnMode = OmniboxSuggestionIconColumnMode.Always;` in C#. You can change the mode while the list is open. A custom `SuggestionItemTemplate` controls its own layout.

### Editing and scopes

- `Text` holds the committed value and supports two-way binding. `QueryText` contains the draft without the scope prefix or a temporary preview. Escape discards the draft, and losing focus also discards it in display mode. Changing `Text` while editing changes the value restored on cancellation.
- Observe `QueryText`, `ActiveScope`, and `IsEditing` through `INotifyPropertyChanged` or one-way `x:Bind`. `IsEditing` indicates that the input is visible. It stays true for an always-editable search box.
- Add `OmniboxScope` entries to `Scopes` for modes like `@commands` or `@recent`. Choose a matching scope suggestion, type its keyword followed by a space, or configure an immediate alias such as `>`. The provider receives the active scope and the remaining draft.
- Call `BeginEdit()` from your app's address or search shortcut, or pass a scope to open it directly. Set `ShowSuggestionsOnOpen` to query the initial draft when entering edit mode. Check `OmniboxQuery.Reason` for `Opened` if the provider shows starting destinations while the field still displays the committed text.
- Assign the same `OmniboxSuggestionGroup` to related results. Its `PreviewCount` limits the initial rows and enables **Show more**. Use `SecondaryText` for shortcuts or other supplementary text. Set `HasActions` on rows handled by `SuggestionActionProvider`.

### Keyboard and submission

Up and Down move through enabled results. Tab and Shift+Tab move focus by default. For an address bar or command palette, set `IsTabCompletionEnabled="True"` to complete a unique scope prefix with Tab and cycle through suggestions in either direction. Escape cancels the edit.

Enter and the submit button use the current selection or the typed query. Results start unselected in both inline and windowed editors. An exact scope keyword enters that scope. An incomplete scope prefix dismisses the suggestions. A scope with `SelectFirstOnSubmit` can choose its first enabled result for a nonempty draft.

1. `QuerySubmitted` receives the original query, scope, selected result, and proposed text. Set `Cancel` synchronously to keep editing and stop submission. Without a `SubmissionHandler`, `UpdateText` controls whether the proposed `Text` is committed. It defaults to false for commands.
2. An optional `SubmissionHandler` receives the same arguments and a cancellation token. Its result has the final say. Return `new OmniboxSubmissionResult(true, canonicalText)` to commit a value, `new(true)` to keep the previous value, or `new(false)` to reject. A rejection keeps the draft while the editor has focus. A newer edit cancels the request and late results are ignored.
3. After acceptance the control commits the text, ends the edit, and runs the suggestion's `ICommand` with its `CommandParameter`. Commands should raise `CanExecuteChanged` when availability changes. A command that becomes unavailable during validation does not commit or execute.

`InteractionFailed` reports synchronous submission and command exceptions, asynchronous validation failures, and failures while obtaining or running suggestion actions. If the clipboard is busy, the display row's Copy command raises this event and leaves the address unchanged. An exception from `Execute` occurs after the commit. Use `SubmissionHandler` for work that must succeed before the edit closes.

## Suggestion requests

The provider is optional. Omnibox accepts free text without suggestions. Requests start on the dispatcher. Keep synchronous work short and forward the cancellation token. Omnibox cancels superseded queries and discards stale results. Handle `SuggestionsFailed` to report errors from active requests.

Escape cancels in-flight suggestions and submission validation even when the text still equals the committed value. The action provider and submission event receive the original suggestion instance. Localized labels belong to the visual row. Large result changes refresh the list in one batch.

## Editable address bar

Install [BreadcrumbsBar](../../BreadcrumbsBar/src/README.md) alongside Omnibox for this example. Put the bar directly in `DisplayContent` so Omnibox can dismiss an open menu before focusing the editor.

If a supplied menu cancels `Closing`, `BeginEdit` preserves the displayed trail and existing draft. Call `BeginEdit` again when the menu can close.

```xml
<StackPanel Spacing="8">
    <controls:Omnibox x:Name="AddressBox"
                      AutomationProperties.Name="Project location"
                      IsDisplayModeEnabled="True"
                      PlaceholderText="Enter a project path"
                      QueryIconSource="{x:Null}">
        <controls:Omnibox.DisplayContent>
            <controls:BreadcrumbsBar x:Name="AddressTrail" AutomationProperties.Name="Project path" />
        </controls:Omnibox.DisplayContent>
    </controls:Omnibox>
    <TextBlock x:Name="Status" AutomationProperties.LiveSetting="Polite" TextWrapping="Wrap" />
</StackPanel>
```

Use the same imports as the search example. Add this code after `InitializeComponent()` in the page constructor. Both controls use the same navigation method.

```csharp
var path = new BreadcrumbItem[]
{
    new("Workspace", "Workspace"),
    new("Projects", "Workspace/Projects"),
    new("Desktop Toolkit", "Workspace/Projects/Desktop Toolkit"),
};

void Navigate(int index)
{
    AddressBox.Text = (string)path[index].Value!;
    AddressTrail.ItemsSource = path[..(index + 1)];
    Status.Text = AddressBox.Text;
}

AddressTrail.ItemInvoked += (_, args) =>
{
    if (args.TrailIndex is int index && args.Parent is null)
    {
        Navigate(index);
    }
};

AddressBox.QuerySubmitted += (_, args) =>
{
    var input = args.Text.Trim();
    var index = Array.FindIndex(path, item =>
        string.Equals(item.Value as string, input, StringComparison.OrdinalIgnoreCase));
    if (index < 0)
    {
        Status.Text = "Location not found.";
        args.Cancel = true;
        return;
    }

    args.UpdateText = false;
    Navigate(index);
};

Navigate(path.Length - 1);
```

Select **Workspace**, then edit the address and enter `workspace/projects`. The app supplies the canonical spelling `Workspace/Projects`. Setting `UpdateText` to false keeps Omnibox from overwriting it with the typed text. An unknown address keeps the editor open. Press Escape to return to the last accepted location.

Your app can use paths, URLs, routes, or opaque object identifiers. Use `TrailingContent` for an accessory such as a view selector or refresh button.

Set `IsWindowedEditorEnabled` in display mode when the editor needs to overlap the address row and open beyond the app window. The editor and suggestions follow the Omnibox's theme, language, and flow direction while open. Set `IsEditTargetExpanded` to make the background of that row the edit button. Use `LeadingIconSource` to show an icon in both modes.

See the Gallery source for [search and commands](../samples/Examples/OmniboxExample.xaml.cs) and the [editable address bar](../samples/Examples/AddressBarExample.xaml.cs).

Set `AccessKey` to open the display-mode editor with a Windows access key. `Omnibox.Strings.EditToolTip` can describe your app's keyboard shortcut while `EditText` supplies the accessible name. When `DisplayContent` is a `BreadcrumbsBar`, Left and Right move between the end of the trail and the edit button.

## Styling

The default templates use WinUI theme resources and standard button focus visuals. Set the controls' background, border, corner radius, or padding through a local or implicit style. The omnibox display surface uses its background and border settings, and `EditorStyle` styles the inner `AutoSuggestBox`. Use `QueryIconSource` to change the submit icon or set it to null to hide the submit button.

| Hook | Target |
| --- | --- |
| `Omnibox.EditorStyle` | The inner `AutoSuggestBox`, including its `TextBoxStyle` |
| `Omnibox.ActionButtonStyle` | The edit and clear-text buttons |
| `Omnibox.ScopeButtonStyle` | The active scope button, including its content template |
| `Omnibox.SuggestionItemTemplate` | An `OmniboxSuggestion` row |
| `Omnibox.DisplayContentTemplate` and `TrailingContentTemplate` | The objects in their respective content slots |

### Custom control templates

- For `Omnibox`, provide an `AutoSuggestBox` named `PART_Editor` and keep `UpdateTextOnSelect` false. An editor-only template works in always-editable mode. In display mode, also supply `PART_EditorHost`, `PART_DisplayHost`, and a `ButtonBase` named `PART_EditButton`. Use `PART_DisplayPresenter` for app content and `PART_DisplayText` for the plain-text fallback. Put `PART_ScopeButton` (`ButtonBase`) inside the editor host to expose the clear-scope action.
- To use windowed editing with a custom template, place the editor host directly inside a `Grid` named `PART_EditorSlot`. Use an outer `Grid` named `PART_AddressRow` to anchor the popup and host `PART_TrailingPresenter` in its second column. The control moves that presenter with the editing row if it is a direct child and the editor host is a `Panel`. Supply `PART_ClearButton` (`ButtonBase`) inside the host to replace the native clear button. The optional `PART_DisplayIcon` and `PART_EditorIcon` presenters show the leading icon. `PART_DisplayFrame` follows display visibility and `PART_EditorAccessories` follows the editor height.

Give the control an accessible name. Keep the interactive parts focusable when replacing templates.

## Native AOT

The package ships compiled XAML and resources. Generated binding metadata supports these properties in custom templates.

| Model | Properties available to `{Binding}` |
| --- | --- |
| `OmniboxSuggestion` | `Label`, `Text`, `Description`, `IconSource`, `Value`, `SecondaryText` |

Use typed `x:Bind` for other properties. If a runtime binding traverses an app model supplied in `Value`, the app must supply its binding metadata. The [package check](../scripts/Test-Package.ps1) exercises the templates and item bindings in a native executable.

## Localization

Use `AutomationProperties.Name` or `AutomationProperties.LabeledBy` on the omnibox for a stable label on the focused input. Without an explicit label the input uses the active scope's placeholder or `Strings.QueryInput`. The control announces suggestion counts, scope-specific empty messages, slow requests, and provider failures through UI Automation. Keep `{0}` in `SuggestionCountFormat` for the count.

When keyboard navigation previews a suggestion with focus in the editor, Omnibox announces its `Label`. Give each suggestion a useful label even when a custom template displays only an icon.

Copy the keys you want to translate to `Strings/<locale>/JPSoftworks.DesktopToolkit.Omnibox.resw` in your app. The library falls back to its bundled English strings. Existing instances refresh when `ToolkitLocalization.InvalidateStringResources()` runs or the shared loader changes. [English resource template](Strings/en-US/JPSoftworks.DesktopToolkit.Omnibox.resw) | [Toolkit localization guide](../../../README.md#localize-the-controls)

For windowed editors, set `Omnibox.Strings.SuggestionHint`, `ScopeCompletionHint`, and `DismissSuggestionsHint` to supply your app's footer text. An individual `OmniboxScope.SuggestionHint` can override the standard results hint for that scope. To remove an app-owned history entry, mark the row with `HasActions`, store its identity in `Value`, and return a removal action from `SuggestionActionProvider`. The control refreshes through `SuggestionProvider` after the action.

Set `Omnibox.Strings` for wording specific to one instance. Clear the property to restore toolkit resources. Keep `{0}` in `ClearScope` for the scope label. The app supplies and localizes queries, scope labels, and result content.
