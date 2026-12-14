# Omnibox

Use `Omnibox` for search, scoped commands, and editable locations. Install it alone for search or add BreadcrumbsBar for an editable trail.

The [Gallery samples](samples/Examples) show standalone search and an editable address bar. Only the address bar sample also uses [BreadcrumbsBar](../BreadcrumbsBar/README.md).

![Typing design in the Gallery shows Design brief and Design review with their document types.](art/search-suggestions.png)

The [component guide](src/README.md) covers installation, usage, styling, accessibility, and localization.

The [control tests](tests) run against the component project. The [package check](scripts/Test-Package.ps1) publishes the same tests as an isolated Native AOT consumer and checks the restored dependencies. Pass `-PublishOnly` to run the executable separately in Windows Sandbox.

For the keyboard regression check, launch that executable with `--check-escape`. Press Escape at **Loading**, Enter at **Ready**, then Escape at **Submitting**. The test verifies cancellation and ignores late responses even when the text still equals the committed value. It exits with code zero on success.

Run the executable with `--check-clipboard` in Windows Sandbox to test Copy with a busy clipboard. The test briefly holds the clipboard open on another thread and checks that `InteractionFailed` reports the error without changing the address.
