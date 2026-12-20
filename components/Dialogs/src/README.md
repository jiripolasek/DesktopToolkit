# Dialogs

`Dialog` is a WinUI `ContentDialog` with selectable messages and inline validation. Use `DialogLayout` for the same heading and commands in an in-app dialog or an owned window. `DialogPresenter` shows either control from a loaded element.

## When to use a dialog

Use a modal dialog when work must wait for a decision, such as whether to replace an existing report. Use a non-modal window for a tool like Find that stays open while the user works.

For feedback beside a form or document, use an `InfoBar`. Use an in-app notification for background progress or completion, or [Toast Windows](https://desktoptoolkit.jiripolasek.com/components/toasts/) when the message needs its own temporary window.

## Requirements

- Windows 10 version 2004 (build 19041) or later
- A WinUI 3 app targeting .NET 8 or later
- Windows App SDK 1.8.260224000 or later

## Installation

Dialogs requires preview.6 or later. If your feed offers the package, run this command in your app project directory.

```powershell
dotnet add package JPSoftworks.DesktopToolkit.Controls.Dialogs --prerelease
```

If the package is unavailable, build Dialogs and its matching Core package from the repository root.

```powershell
$dialogs = ./eng/Get-Components.ps1 | Where-Object slug -eq 'dialogs'
./eng/Build.ps1 -ReleaseTag $dialogs.tag
```

Configure the app's [local source and isolated package cache](https://desktoptoolkit.jiripolasek.com/components/property-grid/#try-a-local-build) for all `JPSoftworks.DesktopToolkit.*` packages. Keep shared fallback folders out of this restore. A cached Core package can have the same version as the local build and lack the localization access required by Dialogs.

In the same PowerShell session, switch to your app project directory and run the following command.

```powershell
dotnet add package JPSoftworks.DesktopToolkit.Controls.Dialogs --version $dialogs.version
```

The [Controls bundle](https://desktoptoolkit.jiripolasek.com/components/controls/) also includes Dialogs. Both controls use the `JPSoftworks.DesktopToolkit.Controls` namespace and load their default styles automatically.

## Inline validation with Dialog

Pass a string for a selectable message, a XAML element for a form, or a data object with `BodyTemplate`. The control's XAML content property is `Body`. `Dialog` inherits the native primary, secondary, and close buttons. Use `ErrorMessage` for bound validation text or call `ShowError` in a click handler.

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
        args.Cancel = string.IsNullOrWhiteSpace(name.Text);
        dialog.ShowError(args.Cancel ? "Enter a name." : null);
    };

    var presenter = new DialogPresenter(owner);
    return await presenter.ShowAsync(dialog) == ContentDialogResult.Primary
        ? name.Text.Trim()
        : null;
}
```

The two-argument constructor shows a localized Cancel button and makes it the default. Supplying a primary label makes that action the default. Pass an explicit `ContentDialogButton` as the fifth argument or set `DefaultButton` to choose another action. For asynchronous work in `PrimaryButtonClick`, call `args.GetDeferral()` before awaiting and complete the deferral in a `finally` block.

Focus follows WinUI's `ContentDialog` order. The first focusable element in the content takes priority, followed by the default button and then the first available action. Set `InitialFocusElement` on either control to focus a specific field instead. Set `SelectAllOnOpen` to `true` to select the contents of a `TextBox` or `PasswordBox` when it receives initial focus. Selection is off by default.

## Shared layout

Use `Content` and `ContentTemplate` the same way as other WinUI content controls. A string body is selectable with the default template. The heading and actions stay fixed while the body scrolls. When they leave too little room for a field, the entire layout scrolls so every action stays reachable. For a list or editor that manages its own scrolling, set `IsBodyScrollEnabled` to `false` and adjust `BodyPadding` as needed.

```csharp
using JPSoftworks.DesktopToolkit.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

async Task<ContentDialogResult> ShowReviewAsync(FrameworkElement owner, bool useWindow)
{
    var layout = new DialogLayout
    {
        Title = "Review",
        Subject = "quarterly report",
        Subtitle = "PDF document",
        Content = "Check the summary before continuing.",
        AutoSizeWindowWidth = true,
        PrimaryButtonText = "Continue",
        SecondaryButtonText = "Review later",
        WindowTitle = "Reports",
    };

    var presenter = new DialogPresenter(owner);
    return useWindow
        ? await presenter.ShowWindowAsync(layout, new Size(520, 360))
        : await presenter.ShowAsync(layout);
}
```

Handle `Opened` for setup after initial focus. `DefaultButton` controls the action invoked by Enter. Use `IsPrimaryButtonEnabled` or `IsSecondaryButtonEnabled` to reflect the current form state.

Set `WindowIconSource` to show an app icon next to `WindowTitle` in the custom window caption. For a full-color logo, use a `BitmapIconSource` with `ShowAsMonochrome` set to `false`. This leaves the severity icon in the heading unchanged.

`ShowAsync(layout)` limits the whole in-app dialog to 548 DIPs wide. Use `ShowAsync(layout, maxWidth: 640)` to change that limit. On `Dialog`, `MaxBodyWidth` and `MaxBodyHeight` limit only the scrolling body and default to 480 and 520 DIPs.

For a form, set `layout.PreferredWidth` before opening it to request the same usable width in both presentations. The layout shrinks to fit the in-app host or the monitor's work area. The presenter treats `maxWidth` or `initialSize.Width` as a limit and adds the native window frame outside the requested layout width.

For a message, leave `PreferredWidth` unset. In-app messages size to their content. Set `AutoSizeWindowWidth` to `true` to measure an owned window's content when it opens, from 320 DIPs up to the requested width. The user can still resize the window.

### Keeping a form open for correction

Both controls display `ErrorMessage` in the `ErrorForeground` brush. Bind the message or call `ShowError` with localized text. Clear it with `null` or an empty string. In `DialogLayout`, the message stays above the actions while the form scrolls.

Use `ValidatePrimaryAsync` on `DialogLayout` to check a value before accepting the primary action. Return `false` to keep the draft open. Handle recoverable failures such as timeouts in the validator.

```csharp
void ConfigureNameCheck(DialogLayout layout, TextBox name,
    Func<string, CancellationToken, Task<bool>> isAvailableAsync)
{
    layout.InitialFocusElement = name;
    layout.SelectAllOnOpen = true;
    name.TextChanged += (_, _) => layout.ShowError(null);
    layout.ValidatePrimaryAsync = async token =>
    {
        var draft = name.Text;
        try
        {
            var available = await isAvailableAsync(draft.Trim(), token);
            token.ThrowIfCancellationRequested();
            if (draft != name.Text)
            {
                return false;
            }

            layout.ShowError(available ? null : "Choose another name.");
            return available;
        }
        catch (TimeoutException) when (!token.IsCancellationRequested)
        {
            layout.ShowError("The name check timed out. Try again.");
            return false;
        }
    };
}
```

The primary action stays disabled during validation and closing. Dismissal cancels the token and the presenter ignores late results. An unhandled exception during active validation closes the dialog and faults the presentation task. The control never displays exception text automatically.

## Modal and non-modal windows

`ShowWindowAsync(layout, size)` defaults to `DialogWindowMode.Modal` and blocks input to the owner. Pass `DialogWindowMode.Modeless` to keep the owner interactive. In both modes the task completes when the window closes.

`ShowSmokeOverlay` is off by default. Enable it to dim the owner's XAML content behind a modal window. The overlay uses WinUI's `ContentDialogSmokeFill` theme resource. Set `SmokeOverlayBrush` on the layout or in a style to customize it. Non-modal windows ignore the setting. In-app dialogs retain WinUI's own overlay.

```csharp
layout.ShowSmokeOverlay = true;
var result = await presenter.ShowWindowAsync(layout, new Size(520, 360));
```

For a non-modal Find window, use the same presenter with a separate layout. Set `AutoSizeWindowHeight` to let the window shrink when you collapse **More filters** and grow when you expand it.

```csharp
findLayout.PreferredWidth = 484;
findLayout.AutoSizeWindowHeight = true;
var result = await presenter.ShowWindowAsync(findLayout, new Size(484, 736), DialogWindowMode.Modeless);
```

An in-app dialog follows its content automatically. An owned window keeps its requested size by default. With `AutoSizeWindowHeight` enabled, both modal and non-modal windows fit the content up to the requested height or the monitor's work area, whichever is smaller. Longer content scrolls.

If **More filters** starts collapsed, the window opens at the smaller height. Pass a height large enough for the expanded form so the window can grow on the first expansion. The width stays the same. Resizing the window vertically by hand stops automatic sizing until the next opening.

Call the presenter on the owner's UI thread after the owner has joined a XAML root. Each root supports one modal presentation at a time, including in-app dialogs. Only one modal window can block an owner, even if it hosts multiple roots. Multiple non-modal windows can stay open alongside a modal presentation. Give each open dialog its own detached layout and await its result before reusing that layout.

Opening a second modal while the first is active throws `InvalidOperationException`. Once dismissal returns control to the owner, the presenter accepts one new modal request and waits for cleanup to finish. Further requests during that wait return `ContentDialogResult.None`.

Window sizes are in DIPs and constrained to the owner's monitor work area. Both modes inherit the owner's theme and reading direction. Closing the owner dismisses its windows.

The presenter keeps the window hidden until the first frame renders when Windows supports it. If rendering stalls, the presenter tries to reveal the window after one second. Use `DialogLayout.Opened` for work that requires a visible dialog with initial focus applied.

`ShowWindowAsync` throws `InvalidOperationException` if the owner has no desktop window. If Windows cannot reveal a hidden dialog, the presenter closes it, restores the owner's input and faults the task with `InvalidOperationException`. The inner exception carries the native error.

A confirmed action returns `ContentDialogResult.Primary` or `ContentDialogResult.Secondary`. Dismissing the dialog or closing its owner returns `ContentDialogResult.None`. Set `CanDismiss` to `false` to suppress Escape and caption dismissal. Keep an enabled footer action available when completion requires an explicit choice.

You can reuse a detached `DialogLayout` in another window. Create a separate `Dialog` instance for each XAML root because WinUI keeps a native content dialog associated with its original root.

## Severity and help

Both controls accept `Severity`. Choose `Informational`, `Success`, `Warning`, or `Error` for a themed heading icon and a localized accessible label. The default is `None`. Use `Custom` with `HeaderIconSource` and a localized `SeverityLabel` for an app-specific meaning. You can also override the icon or set `SeverityForeground` on a built-in severity.

When converting from WinUI's [`InfoBarSeverity`](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.infobarseverity), map the four shared members explicitly. Their numeric values differ because `DialogSeverity` starts with `None`.

Set `HelpButtonCommand` on either control to show a **?** button. Supply an `ICommand` and, optionally, a `HelpButtonCommandParameter`. Your app decides how to show help. Invoking Help leaves the dialog open. The button follows `CanExecute` and disappears when you clear the command.

`ShowDismissButton` controls the X in the in-app heading. It defaults to hidden on `Dialog` and visible on `DialogLayout`. Help sits to its left and takes its place when the X is hidden. In an owned window, Help sits beside the Windows close button when title bar customization is available. `CloseButtonText` controls the separate footer action.

```csharp
var help = new Microsoft.UI.Xaml.Input.XamlUICommand();
var layout = new DialogLayout
{
    Title = "Replace report preset?",
    Content = "Replacing the preset discards its previous settings.",
    Severity = DialogSeverity.Warning,
    PrimaryButtonText = "Replace",
    DefaultButton = ContentDialogButton.Close,
    HelpButtonCommand = help,
};
help.ExecuteRequested += (_, _) => new Flyout
{
    Content = new TextBlock
    {
        Text = "To keep both presets, cancel and save under a different name.",
        TextWrapping = TextWrapping.Wrap,
        MaxWidth = 240
    }
}.ShowAt(layout);

var result = await new DialogPresenter(ownerElement).ShowAsync(layout);
```

## Localization

The package uses the toolkit's [shared localization lookup](https://github.com/jiripolasek/DesktopToolkit/blob/main/README.md#localize-the-controls). Copy the keys you want to translate from the [English catalog](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/Dialogs/src/Strings/en-US/JPSoftworks.DesktopToolkit.Dialogs.resw) to `Strings/<locale>/JPSoftworks.DesktopToolkit.Dialogs.resw` in your app, or provide a loader through `ToolkitLocalization.StringResourceLoader`. Use `ToolkitLocalization.InvalidateStringResources()` to refresh existing dialogs when loader results change.

The catalog supplies `Cancel`, `Help`, the dismiss button's accessible name and tooltip, and the severity labels. `TitleWithSubjectFormat` receives the title as `{0}` and the subject as `{1}`. `SeverityTitleFormat` receives the severity label as `{0}` and the formatted heading as `{1}` for assistive technology. Localize app-supplied titles, severity labels, button labels, validation messages, and body content in your app.

On either control, set `CloseButtonText` to an empty string on the instance or in a style to hide the footer close action. Clearing the local value restores the style or localized Cancel. Set `HelpButtonText` to change the **?** button's tooltip and accessible name. On `DialogLayout`, `DismissButtonText` does the same for the heading's close button.

## Styling

`DialogLayout` separates the heading from a form or templated body with a full-width divider. A plain string stays with the heading and lines up with the title when a severity icon is present. Forms keep the full body width. Use `Title` for the action, `Subject` for the item name in regular weight, and `Subtitle` for supporting text.

Both controls use a lighter heading and body above a darker command footer. The light theme keeps the body slightly off-white so that white input fields stand out.

| Surface | Light theme | Dark theme | High contrast |
| --- | --- | --- | --- |
| Heading and content | `SolidBackgroundFillColorBaseBrush` | `SolidBackgroundFillColorTertiaryBrush` | System window |
| Commands | `SolidBackgroundFillColorSecondaryBrush` | `ContentDialogBackground` | System window |
| `DialogLayout` dividers | `DividerStrokeColorDefaultBrush` | `DividerStrokeColorDefaultBrush` | System window text |
| `Dialog` command divider | `ContentDialogSeparatorBorderBrush` | `ContentDialogSeparatorBorderBrush` | System window text |

For `Dialog`, the native template uses `ContentDialogTopOverlay` for the content and `Background` for the commands.

For `DialogLayout`, `Background` covers the content, heading, and window caption. Set `HeaderBackground` to give the heading and caption a separate fill. Use `FooterBackground`, `SeparatorBrush`, `BodyPadding`, and `DefaultButtonStyle` in either host.

Forms and templated content have 24 DIPs of padding on the sides and bottom. The native `Dialog` has 32 DIPs of top padding. A `DialogLayout` form with a heading has 16 DIPs above the heading, both in-app and below a window caption.

### Button layout

Both `Dialog` and `DialogLayout` stretch the buttons and leave 24 DIPs around the row by default. This applies to messages and forms. In `DialogLayout`, two or three buttons share the row equally, a single button takes the trailing half, and buttons stack in narrow layouts.

Override either setting independently on a dialog or in a style. Set `StretchButtons="False"` to group the buttons at the trailing edge. Set `FooterPadding="24,12"` to keep 24 DIPs at the sides and use 12 DIPs above and below the buttons. The body padding stays the same.

If you replace the native `Dialog` control template, your template controls the spacing and button alignment. Use `{TemplateBinding FooterPadding}` on the button container to honor the dialog's padding setting.

To apply both overrides together, merge this dictionary into your page or app resources.

```xml
<ResourceDictionary Source="ms-appx:///JPSoftworks.DesktopToolkit.Controls.Dialogs/Themes/DialogLayoutStyles.xaml" />
```

```xml
<controls:DialogLayout
    Title="Export report"
    PrimaryButtonText="Export"
    Style="{StaticResource CompactDialogLayoutStyle}" />
```

Use `CompactDialogStyle` for the native `Dialog`. To keep stretched buttons with less vertical padding, use just the padding setter in your own style.

```xml
<Style x:Key="ReviewDialogStyle" TargetType="controls:DialogLayout">
    <Setter Property="FooterPadding" Value="24,12" />
</Style>
```

When upgrading from a preview that grouped `DialogLayout` buttons by default, set `StretchButtons="False"` to keep that alignment. Existing references to `StretchedButtonsDialogLayoutStyle` still work. In a custom template, bind the footer's `Padding` to `{TemplateBinding FooterPadding}` to support the new setter.

Declare `xmlns:controls="using:JPSoftworks.DesktopToolkit.Controls"` on the containing XAML element. To replace the standard layout, base your template on [Themes/Generic.xaml](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/Dialogs/src/Themes/Generic.xaml) and retain the action, dismiss, and body template parts for the behaviors you use. Keep the layout's content in `PART_Content` with bindings to `Content`, `ContentTemplate`, and `ContentTemplateSelector`. For the optional heading controls, use a `Border` named `PART_SeverityIconHost` and two `ButtonBase` elements named `PART_HeaderHelpButton` and `PART_DismissButton`. Keep `Button` for primary, secondary, and close actions so the layout can apply its button styles. The adaptive layout uses the grids `PART_LayoutRoot`, `PART_ActionsLayout`, and `PART_Actions` and the element `PART_BodyContent`.

For inline validation, keep a `TextBlock` named `PART_ErrorText` with `AutomationProperties.LiveSetting="Polite"` and bind its foreground to `ErrorForeground`.

See the [Gallery examples](https://github.com/jiripolasek/DesktopToolkit/tree/main/components/Dialogs/samples/Examples) for complete event handlers.

## Native AOT

For app-supplied data templates, use `x:Bind` with `x:DataType` for model properties. If a template uses runtime `Binding` paths on a managed model, make the model `partial` and add `[WinRT.GeneratedBindableCustomProperty]`. [C#/WinRT binding guidance](https://github.com/microsoft/CsWinRT/blob/master/docs/aot-trimming.md#icustompropertyprovider-type-support-on-aot-winui-binding)
