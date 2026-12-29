# Dialogs

Define a prompt or a form once with `Dialog`, a WinUI `ContentDialog`. Choose where it opens at the call site. The same XAML, validation and buttons work in the app, in a modal window and in a modeless window.

## When to use a dialog

Use a modal dialog when work must wait for a decision, such as whether to replace an existing report. Use a non-modal window for a tool like Find that stays open while the user works.

For feedback beside a form or document, use an `InfoBar`. Use an in-app notification for background progress or completion, or [Toast Windows](https://desktoptoolkit.jiripolasek.com/components/toasts/) when the message needs its own temporary window.

## Requirements

- Windows 10 version 2004 (build 19041) or later
- A WinUI 3 app targeting .NET 8 or later
- `Microsoft.WindowsAppSDK.WinUI` 1.8.260224000 or later, included in Windows App SDK 1.8.260317003

## Installation

The `ShowAsync(owner)`, `ShowWindowAsync(owner)` and `ShowModalAsync(owner)` extensions require a build newer than preview.6. For the published preview.6 API, see the [preview.6 guide](https://github.com/jiripolasek/DesktopToolkit/blob/v0.1.0-preview.6/components/Dialogs/src/README.md). To update an existing app, follow the [migration steps](#migrating-from-preview6).

To install the latest published preview in your app project, run this command.

```powershell
dotnet add package JPSoftworks.DesktopToolkit.Controls.Dialogs --prerelease
```

If your feed still offers preview.6, build Dialogs and its matching Core package from the repository root to try the examples below.

```powershell
$dialogs = ./eng/Get-Components.ps1 | Where-Object slug -eq 'dialogs'
./eng/Build.ps1 -ReleaseTag $dialogs.tag
```

Configure the app's [local source and isolated package cache](../../PropertyGrid/src/README.md#try-a-local-build) for all `JPSoftworks.DesktopToolkit.*` packages. Keep shared fallback folders out of this restore. NuGet can otherwise reuse a published Dialogs package with the same version as the local build.

In the same PowerShell session, switch to your app project directory and run the following command.

```powershell
dotnet add package JPSoftworks.DesktopToolkit.Controls.Dialogs --version $dialogs.version
```

The [Controls bundle](https://desktoptoolkit.jiripolasek.com/components/controls/) also includes Dialogs. Import `JPSoftworks.DesktopToolkit.Controls` for the control and the extension methods. The default style loads automatically.

## Choose where to show the dialog

From a loaded page, use one of these calls on its UI thread.

| Call | What the user can do |
| --- | --- |
| `await dialog.ShowAsync(this)` | Respond inside the app. WinUI dims the page. |
| `await dialog.ShowWindowAsync(this)` | Respond in a separate window. The owner is blocked and dimmed. |
| `await dialog.ShowWindowAsync(this, DialogWindowMode.Modeless)` | Keep working in the owner with the dialog open. The task completes on close. |

All three calls accept a stock WinUI `ContentDialog` and return its native `ContentDialogResult`. Pass a loaded `FrameworkElement` as the owner. An unloaded owner raises `InvalidOperationException`, even if it still has a `XamlRoot`. If the owner unloads while a follow-up waits to open, the request completes with `None`.

For `ShowAsync(owner)`, you can reopen a dialog declared in the page's XAML after the previous call completes. For each new window opened with `ShowWindowAsync`, create a fresh dialog, leave its `XamlRoot` unset and keep it out of the visual tree. The window supplies its own root.

You can also set `dialog.XamlRoot = owner.XamlRoot` and use the inherited `ShowAsync()` in the app. A toolkit `Dialog` keeps its sizing even through a `ContentDialog` reference. Wait for `Opened` before calling `Hide()` programmatically. `Loaded` can fire before `Opened`. Hiding at that point can leave the old popup attached and crash WinUI on immediate reuse. Wait for a specific field's `Loaded` if you need to interact with it.

## Define a dialog in XAML

Use `Dialog` as the root of `RenameReportDialog.xaml`. The text box becomes the dialog's `Content`. The page chooses where to show it.

```xml
<controls:Dialog
    x:Class="Reports.RenameReportDialog"
    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
    xmlns:controls="using:JPSoftworks.DesktopToolkit.Controls"
    Title="Rename report"
    DialogWidth="400"
    DefaultButton="Primary"
    IsPrimaryButtonEnabled="{x:Bind HasName(NameInput.Text), Mode=OneWay}"
    PrimaryButtonText="Rename"
    SelectAllOnOpen="True">
    <TextBox x:Name="NameInput" Header="Report name" />
</controls:Dialog>
```

In `RenameReportDialog.xaml.cs`, initialize the field and expose its edited value.

```csharp
using JPSoftworks.DesktopToolkit.Controls;

namespace Reports;

internal sealed partial class RenameReportDialog : Dialog
{
    internal RenameReportDialog(string reportName)
    {
        this.InitializeComponent();
        this.NameInput.Text = reportName;
    }

    internal string ReportName => this.NameInput.Text.Trim();

    private bool HasName(string text) => !string.IsNullOrWhiteSpace(text);
}
```

Import `JPSoftworks.DesktopToolkit.Controls` in the calling page to bring both extension methods into scope. From a loaded page with a `TextBlock` named `ReportName`, update the name only after the user chooses **Rename**. Cancel and Escape leave the original text intact.

```csharp
var dialog = new RenameReportDialog(ReportName.Text);
if (await dialog.ShowAsync(this) == ContentDialogResult.Primary)
{
    ReportName.Text = dialog.ReportName;
}
```

Use `await dialog.ShowWindowAsync(this)` in the same check for a modal window. Use `InitialFocusElement` for a specific field. Otherwise, WinUI tries focusable content, the default button and the first available action. `SelectAllOnOpen` opts into selecting text.

Press **F6** to cycle through the title, body and footer, or **Shift+F6** to go back. Each jump focuses the first available control and skips sections with no keyboard target. **Tab** visits individual controls, including Help in the window caption. A focused editor can handle F6 itself.

## Inline validation with Dialog

A plain string wraps and can be selected. A form can use nested XAML, a control assigned to `Content` or data with a `ContentTemplate`. The template keeps the error message in its own row, including when you replace the content through a `ContentDialog` reference.

```csharp
using JPSoftworks.DesktopToolkit.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

async Task<string?> PromptForNameAsync(FrameworkElement owner)
{
    var name = new TextBox { Header = "Name" };
    var dialog = new Dialog("New profile", name, "Create") { InitialFocusElement = name };
    name.TextChanged += (_, _) => dialog.ShowError(null);
    dialog.PrimaryButtonClick += (_, args) =>
    {
        if (!args.Cancel && string.IsNullOrWhiteSpace(name.Text))
        {
            args.Cancel = true;
            dialog.ShowError("Enter a name.");
        }
    };

    return await dialog.ShowAsync(owner) == ContentDialogResult.Primary
        ? name.Text.Trim()
        : null;
}
```

WinUI shares the event arguments across handlers. Set `args.Cancel = true` to reject a click. On success, leave it unchanged so another handler's cancellation stands.

For asynchronous validation, replace the `PrimaryButtonClick` handler above with this one. Take a deferral before awaiting the app's `NameExistsAsync` method. If the user edits the name during the check, discard the result and let them submit the new name.

```csharp
dialog.PrimaryButtonClick += async (_, args) =>
{
    if (args.Cancel)
    {
        return;
    }

    var deferral = args.GetDeferral();
    try
    {
        var draft = name.Text;
        dialog.IsPrimaryButtonEnabled = false;
        var error = await ValidateNameAsync(draft);
        if (name.Text != draft)
        {
            args.Cancel = true;
        }
        else if (!args.Cancel && error is not null)
        {
            args.Cancel = true;
            dialog.ShowError(error);
        }
    }
    finally
    {
        dialog.IsPrimaryButtonEnabled = true;
        deferral.Complete();
    }
};

async Task<string?> ValidateNameAsync(string draft)
{
    if (string.IsNullOrWhiteSpace(draft))
    {
        return "Enter a name.";
    }

    try
    {
        return await NameExistsAsync(draft.Trim()) ? "Choose another name." : null;
    }
    catch (System.IO.IOException)
    {
        return "Could not check the name. Try again.";
    }
}
```

Handle your service's failures in the event handler. For cancelable work, cancel the click immediately and manage progress, cancellation and errors in the app. Cancel outstanding work on `Closed` and ignore late completions. A later `Hide()` returns `None`.

To require a choice, offer enabled primary or secondary actions and set `args.Cancel = true` in `Closing` when `args.Result == ContentDialogResult.None`. This also vetoes the footer Close button, Escape, Alt+F4 and the caption X. The X stays visible. Closing the owner ends its dialogs.

## Modal and non-modal windows

After a modal dialog closes, the toolkit can keep one empty, hidden window per owner until that owner closes. The next modal dialog can reuse the window, title bar and XAML root. Modeless windows and windows you pass to `ShowModalAsync` close normally.

If you change the host window, title bar or XAML root directly, restore the original settings and remove your event handlers when the dialog raises `Closed`. For a custom host, [use your own window with `ShowModalAsync`](#show-your-own-window-modally).

The Gallery's **Find in registry** sample keeps one modeless dialog until it closes. Choosing **Modeless window** again preserves the query and filters. Only the first call needs to await the result. The `PrimaryButtonClick` handler sets `Cancel` to `true` so each search updates the Gallery and leaves the window open.

```csharp
private FindInRegistryDialog? _modelessDialog;

private async void ShowModelessWindow_Click(object sender, RoutedEventArgs args)
{
    if (this._modelessDialog is { } openDialog)
    {
        _ = openDialog.ShowWindowAsync(this, DialogWindowMode.Modeless);
        return;
    }

    var dialog = new FindInRegistryDialog { CloseButtonText = "Close" };
    dialog.PrimaryButtonClick += (source, click) =>
    {
        click.Cancel = true;
        this.ShowResult((FindInRegistryDialog)source);
    };

    this._modelessDialog = dialog;
    try
    {
        await dialog.ShowWindowAsync(this, DialogWindowMode.Modeless);
    }
    finally
    {
        this._modelessDialog = null;
    }
}
```

The XAML dialog sets `DialogWidth="484"` and `MaxDialogHeight="736"`. The window grows when you expand the filters and shrinks when you collapse them. At narrow widths, **My activity** and **Last modified** stack vertically. Content scrolls once it reaches the height limit. Resizing the window vertically by hand stops automatic sizing until the next opening.

Use the owner extensions consistently to enforce one modal presentation per root and one blocking window per owner. The extensions also reject a modal request while an inherited `ContentDialog.ShowAsync()` popup is open. Calling the inherited method bypasses the toolkit's queue.

An open modeless Find window stays interactive when a modal window blocks the main window. Repeating the modeless call on the same instance and owner root restores or activates its window and returns the original task. A different owner or mode conflicts with that open instance.

A competing modal request raises `InvalidOperationException`. Once dismissal releases the owner, one follow-up on the same `XamlRoot` can wait for cleanup. A second follow-up fails with the same exception. Presentation failures propagate to the caller. Both `ShowWindowAsync` and `ShowModalAsync` can throw `Win32Exception` if Windows cannot set the owner or monitor its shutdown. Dismissal and owner shutdown return `None` for content dialogs.

Set `WindowTitle` to override the caption. Otherwise the window uses the readable heading, then the owner title. `WindowIconSource` is independent of severity. Windows follow the owner's theme and reading direction. They appear after the first frame when supported, with a one-second fallback.

Modal windows use the theme's `ContentDialogSmokeFill`. Set `SmokeOverlayBrush` for a custom brush or `ShowSmokeOverlay="False"` to block input without dimming. A null brush restores the theme. Modeless windows never dim the owner. In-app dialogs use WinUI's overlay.

## Show your own window modally

Call `ShowModalAsync` on a WinUI `Window` when your editor has its own layout and controls. Pass the parent `Window` as the owner. In a main window's click handler, `this` is the owner.

```csharp
var editor = new ReportNotesWindow(this.Notes.Text);
await editor.ShowModalAsync(this);

if (editor.SavedNotes is { } notes)
{
    this.Notes.Text = notes;
}
```

The [report notes sample](https://github.com/jiripolasek/DesktopToolkit/tree/main/components/Dialogs/samples/Examples) sets `SavedNotes` on Save and calls `Close()`. Cancel and the caption X leave it null. The returned `Task` completes after the editor closes and the owner regains input. The window keeps its own content, presenter, size and title bar.

Create a new child on the visible owner's UI thread. Call `ShowModalAsync` before activating it. The toolkit blocks the owner and dims its XAML content. Canceling `AppWindow.Closing` keeps the editor open and the task pending. If the owner exits, the editor closes even if it would otherwise cancel dismissal. A rejected request leaves the supplied window intact. An already visible or pending child or a conflicting modal request raises `InvalidOperationException`.

`ShowModalAsync` requires a `Window` owner. A windowed `Dialog` keeps its host window private. Passing the main window while a modal dialog blocks it throws `InvalidOperationException`. Wait for the modal to close before opening a custom window. A modeless dialog leaves the main window available as an owner.

For a confirmation inside a windowed dialog, pass a loaded element in that dialog to `confirmation.ShowWindowAsync(element)`. The confirmation then blocks the dialog that opened it.

If `owner.Content?.XamlRoot` is null, wait for `ShowModalAsync` to complete before opening the next modal window. The owner can raise `Activated` while the first window is still closing. Without a XAML root, the toolkit cannot queue a follow-up from that handler and throws `InvalidOperationException`.

## Sizing a dialog

Set `DialogWidth` and `DialogHeight` in DIPs to size the visible surface. The desktop frame and caption add to it. Leave inherited size properties unset on a toolkit `Dialog`. WinUI uses them for the popup, and the window host ignores them while displaying the dialog.

Leave a dimension unset for automatic sizing. Messages start at 320 DIPs and forms at 400, with a default automatic maximum of 548. Set `MinDialogWidth` and `MinDialogHeight` to request larger minimums. In-app dialogs fit their XAML root. Windows fit the monitor work area.

Set `MaxDialogWidth` or `MaxDialogHeight` to limit growth, including manual window resizing. Automatic height follows expansion, text wrapping and display scaling until the user resizes vertically. Local values, styles, `{Binding}` and `{x:Bind}` are read at opening. Changed bindings take effect the next time you open the dialog.

For a plain WinUI `ContentDialog`, `ShowWindowAsync` still uses the standard size properties.

### Scrolling

The heading and commands stay visible while the body scrolls. For a long message, press **Tab** or **F6** to focus the scrolling area, then use **Page Up** and **Page Down**. When the message fits, Tab skips the scroll viewer. A very short dialog scrolls as a whole so the user can still reach the actions.

Apply these attached properties to `Dialog`.

| Content | Settings |
| --- | --- |
| Messages and forms | The defaults wrap text, scroll vertically as needed and disable horizontal scrolling. |
| Wide editor | Set `ScrollViewer.HorizontalScrollMode="Enabled"` and `ScrollViewer.HorizontalScrollBarVisibility="Auto"`. |
| List or editor with its own scrolling | Set `ScrollViewer.VerticalScrollMode="Disabled"` and `ScrollViewer.VerticalScrollBarVisibility="Disabled"`. In a short window the list keeps a bounded viewport and its own scroll range inside the scrolling surface. |

## Severity and help

```csharp
var dialog = new Dialog("Replace", "The previous settings will be lost.", "Replace")
{
    Subject = "Quarterly report",
    Subtitle = "Shared preset",
    Severity = DialogSeverity.Warning,
    DefaultButton = ContentDialogButton.Close,
    HelpButtonCommand = helpCommand
};
var result = await dialog.ShowWindowAsync(this);
```

With a text `Title`, the action is semibold, `Subject` is regular weight and `Subtitle` appears below. A custom XAML title or `TitleTemplate` owns the whole heading. The control ignores `Subject` and `Subtitle` in that case.

Choose `None`, `Informational`, `Success`, `Warning`, `Error` or `Custom`. Use `HeaderIconSource` and `SeverityLabel` for a custom severity. `SeverityForeground` controls the icon brush. The accessible heading includes the severity. An explicit automation name takes precedence.

Set `HelpButtonCommand`, its optional parameter and `HelpButtonText` for the **?** button. Help respects `CanExecute` and appears beside the in-app X or in its place. A window puts Help in its caption when supported and otherwise keeps it in the heading. `ShowDismissButton` controls only the in-app X.

## Localization

The package uses the toolkit's [shared localization lookup](https://github.com/jiripolasek/DesktopToolkit/blob/main/README.md#localize-the-controls). Copy the keys you want to translate from the [English catalog](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/Dialogs/src/Strings/en-US/JPSoftworks.DesktopToolkit.Dialogs.resw) to `Strings/<locale>/JPSoftworks.DesktopToolkit.Dialogs.resw` in your app, or provide a loader through `ToolkitLocalization.StringResourceLoader`. Use `ToolkitLocalization.InvalidateStringResources()` to refresh existing dialogs when loader results change.

The catalog supplies `Cancel`, `Help`, the dismiss button's accessible name and tooltip, and the severity labels. `TitleWithSubjectFormat` receives the title as `{0}` and the subject as `{1}`. `SeverityTitleFormat` receives the severity label as `{0}` and the formatted heading as `{1}` for assistive technology. Localize app-supplied titles, severity labels, button labels, validation messages, and body content in your app.

Set `CloseButtonText` to an empty string on the instance or in a style to hide the footer close action. Clear the local value to use the style or localized Cancel on the next opening.

## Styling

Implicit styles match the exact control type. For this example, target `local:RenameReportDialog` and use `BasedOn` to share a keyed `Dialog` style.

The default template separates form fields from the heading with a divider and uses theme brushes for the surface and commands. The light surface keeps white input fields distinguishable. In high contrast the surface uses system colors.

### Button layout

The default row stretches actions with 24 DIPs of padding. One button occupies the trailing half of the row. Set `StretchButtons="False"` for trailing alignment or `FooterPadding="24,12"` for less vertical padding. For both, merge the optional dictionary in your page or app resources and set `Style="{StaticResource CompactDialogStyle}"` on your dialog.

```xml
<ResourceDictionary Source="ms-appx:///JPSoftworks.DesktopToolkit.Controls.Dialogs/Themes/DialogStyles.xaml" />
```

## Migrating from preview.6

Rebuild your app and libraries with matching Toolkit versions, including through the Controls bundle. The base class no longer generates XAML connection methods. Use `InitializeComponent()` only in your own XAML-derived class.

| Preview.6 | Next preview |
| --- | --- |
| `DialogLayout`, `new DialogPresenter(owner)` | Use `Dialog` and call the owner extensions directly. Use native `Opened` and `Closed`. |
| Layout defaults to Primary and shows X | Set `DefaultButton="Primary"` and `ShowDismissButton="True"` explicitly. A parameterless or XAML dialog starts with `None` and a hidden in-app X. |
| Primary label | Only message constructors select a supplied primary action automatically. With just a message and title they select localized Cancel. Set `DefaultButton` explicitly when assigning labels. |
| Null layout smoke brush disables dimming | Null now selects the theme brush. Set `ShowSmokeOverlay="False"` to disable dimming. |
| Extra modal request during teardown | One follow-up can wait on the same `XamlRoot`. Without a root, await `ShowModalAsync` first. Conflicting requests fault with `InvalidOperationException` instead of returning `None`. |
| `Body`, `BodyTemplate` | Use `Content`, `ContentTemplate` or nested XAML. Positional message constructors still work. |
| `MaxBodyWidth`, `MaxBodyHeight`, `PreferredWidth`, presenter sizes and auto-size flags | Use [dialog size properties](#sizing-a-dialog) such as `DialogWidth` and `MaxDialogHeight`. Leave a dimension unset for automatic sizing. |
| `IsBodyScrollEnabled`, `IsHorizontalScrollEnabled` | Use [attached scrolling properties](#scrolling). |
| `CanDismiss` | Veto dismissal in `Closing`. This also vetoes the footer Close action and leaves X visible. |
| `ValidatePrimaryAsync` | Use [click deferrals](#inline-validation-with-dialog). The app now owns cancellation and exceptions. |
| `DialogLayoutStyles.xaml`, `CompactDialogLayoutStyle`, `StretchedButtonsDialogLayoutStyle` | Merge `DialogStyles.xaml` for `CompactDialogStyle` or use the default stretched row. |
| `DialogContentBackgroundBrush`, `HeaderBackground`, `FooterBackground`, `SeparatorBrush` | Use `ContentDialogTopOverlay` for the surface, `Background` or `DialogFooterBackgroundBrush` for commands and `DividerStrokeColorDefaultBrush` for dividers. There is no separate header fill property. |
| `BodyPadding`, `DismissButtonText` | Use content margins and the localized `CloseDialog` string. Keep `FooterPadding` for the row. |
| `DefaultButtonStyle` | Native button styles apply to non-default actions. The default action uses `AccentButtonStyle`. To change it, customize `DefaultButtonStates` in the dialog template. |
| Custom layout templates | Rebuild against the new `Dialog` template. Preserve WinUI content dialog parts and states, bind inherited content and include `PART_ErrorText` separately. |

## Native AOT

For app-supplied data templates, use `x:Bind` with `x:DataType` for model properties. If a template uses runtime `Binding` paths on a managed model, make the model `partial` and add `[WinRT.GeneratedBindableCustomProperty]`. [C#/WinRT binding guidance](https://github.com/microsoft/CsWinRT/blob/master/docs/aot-trimming.md#icustompropertyprovider-type-support-on-aot-winui-binding)
