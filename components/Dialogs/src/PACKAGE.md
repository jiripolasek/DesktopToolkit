# JPSoftworks Desktop Toolkit - Dialogs

Show consistent prompts and forms in WinUI 3.

- Derive a XAML dialog from `Dialog` for selectable text, inline validation and native WinUI buttons.
- Call `ShowAsync(owner)` to show any `ContentDialog` in the app or `ShowWindowAsync(owner)` to open it in a modal window.
- Call `ShowWindowAsync(owner, DialogWindowMode.Modeless)` to keep the owner interactive. Call it again on the same instance to activate the open window.
- Call `await editor.ShowModalAsync(mainWindow)` to show a custom WinUI `Window` and wait for it to close.
- Set `Subject` and `Subtitle` on a text heading or use a custom `TitleTemplate`.
- Set `DialogWidth` and `DialogHeight` on `Dialog` to size the visible surface. For dense forms, configure the attached `ScrollViewer` properties.

Use the `JPSoftworks.DesktopToolkit.Controls` namespace. `Dialog` supports initial focus and text selection, severity icons, WinUI styles, and the toolkit's shared string catalogs. See the [Dialogs guide](https://desktoptoolkit.jiripolasek.com/components/dialogs/) for usage.

## Upgrading from preview.6

Replace `DialogLayout` and `DialogPresenter` with `Dialog` and the owner extensions. Move `Body` and `BodyTemplate` to `Content` and `ContentTemplate`. Review the [button defaults, validation and resource changes](https://desktoptoolkit.jiripolasek.com/components/dialogs/#migrating-from-preview6) and rebuild your app and its libraries.

[License](https://github.com/jiripolasek/DesktopToolkit/blob/main/LICENSE)
