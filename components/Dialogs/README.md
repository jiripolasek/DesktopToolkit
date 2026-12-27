# Dialogs

Show native content dialogs and reuse a common layout in an in-app dialog or an owned modal or non-modal window.

Start with **Dialogs > [Rename a report](samples/Examples/RenameReportDialog.xaml)** in the Desktop Toolkit Gallery. Try renaming the report in the app and then in a modal window. Both use the same XAML dialog with a live PDF name preview. Expand **Source code** and select a file to see the dialog or the page that opens it. The [two click handlers](samples/Examples/DialogRenameExample.xaml.cs) call `ShowAsync(this)` or `ShowWindowAsync(this)` and update the page only when you choose **Rename**.

- In [Inline validation](samples/Examples/DialogExample.xaml.cs), choose **Create preset**, clear the name and choose **Create**. The dialog stays open and shows an error until you edit the name.
- In [Title, subject and subtitle](samples/Examples/DialogSubjectExample.xaml.cs), choose **In-app dialog** or **Modal window**. The report name appears beside the title and the version appears below it. Clear either field and reopen the dialog to hide that part of the heading.
- In [Find in registry](samples/Examples/DialogFindExample.xaml.cs), open the large [XAML dialog](samples/Examples/FindInRegistryDialog.xaml) in the app, in a modal window or in a modeless window. Choose **Modeless window**, enter a query and collapse **More filters**. Choose **Modeless window** again to return to the same window with your edits intact. **Find** updates the Gallery without closing the window. After **Close**, the next search starts fresh. In the other two modes, **Find** closes the dialog. The example never accesses the registry.
- In [Severity and help](samples/Examples/DialogSeverityExample.xaml.cs), choose **Information**, **Warning**, **Error**, **Success** or **Custom**. Try **In-app dialog** and **Modal window**. Choose **?** for help with each decision. **Custom** uses a sync icon with the accessible label **Offline**.
- In [A custom modal window](samples/Examples/DialogModalWindowExample.xaml.cs), choose **Edit notes**. The [editor](samples/Examples/ReportNotesWindow.xaml) is a WinUI `Window` shown with `ShowModalAsync(owner)`. **Save** updates the preview. **Cancel** and the caption X discard edits.

<img src="art/find-in-registry-modeless.png" width="400" alt="The modeless Find in registry window shows the expanded filters and separate Find and Close actions.">

To try different button layouts, padding, window icons and modal dimming, open **Dialogs > [Dialog builder](samples/Examples/DialogBuilderExample.xaml.cs)** or run the [standalone tester](dev/). Choose **Native dialog** to see how WinUI's `ContentDialog` displays the title, content and buttons with its own layout and focus behavior. The other three previews share the toolkit settings, including severity, sizing and initial focus. Choose **Reset** to restore the initial settings.

- Set **Subject** and **Subtitle** to compare the heading in the in-app dialog and both window modes. The subject uses regular weight beside the title. The subtitle appears on a separate line below it.
- With **Width** set to **Default**, short prompts fit their text, Export forms use 428 DIPs and **Long message** and Find forms use 484 DIPs. Try **Long message** in a modal window, then choose **Compact** to see how the text wraps and scrolls while the buttons stay in place.
- Choose **Buttons**, then edit the labels independently of the title. Clear a label to use its suggested text. **Default button** controls the Enter action. Your selection stays in effect when you change the content or button labels. Removing the selected button restores the suggested default. **Initial focus** defaults to **Automatic**, which tries the content first, then the default button, then the first available action. Choose **First input** or **Default button** to override it.
- Choose **Modal window** to see the owner dim by default. Clear **Dim owner when modal** to hide the overlay while keeping input blocked.
- Open several **Modeless window** previews to compare settings. The builder tracks how many remain open.

The builder uses the same [registry search form](samples/Examples/FindInRegistryForm.xaml) as **Find in registry**. Choose **Find collapsed** or **Find expanded**, then toggle **More filters** to see how the window adjusts to its content. Clear **Fit height to content** to try a fixed height. With a help command, the in-app dialog shows Help beside the heading. In a separate window, Help moves to the title bar when the system supports it.

| In-app dialog | Owned window |
| --- | --- |
| <img src="art/export-report-in-app.png" width="400" alt="The Export report dialog selects the file name on open and places Help and Close beside the heading."> | <img src="art/export-report-window.png" width="400" alt="The same form in a separate window keeps the file name selected and moves Help and Close to the title bar."> |

See the [package guide](src/README.md) for installation and usage, and the [toolkit development guide](../../eng/README.md) for build prerequisites.

The [control tests](tests/) cover live localization, styles and theme switching, initial selection, and reuse across hosts. They check validation retries and exceptions in both hosts, modal owner input, owner shutdown, monitor positioning, and dismissal while validation is pending.

The [presentation tests](tests/DialogPresentationTests.cs) move focus and resize a window while a close deferral is pending. They check that actions remain reachable below `MinDialogHeight`, that a new `DataContext` supplied during `Loading` sets the opening size, and that two-way size bindings survive reopening. They also cover modal conflicts, nonmodal popups and accessible names.

On an x64 Windows development machine with the native compiler tools installed, publish and run the test executable from the repository root.

```powershell
$artifacts = Join-Path $PWD 'artifacts/dialogs-aot'
dotnet publish components/Dialogs/tests/JPSoftworks.DesktopToolkit.Controls.Dialogs.ControlTests.csproj `
    -f net11.0-windows10.0.19041 -c Release -r win-x64 -p:Platform=x64 -p:PublishAot=true `
    -p:UseArtifactsOutput=true "-p:ArtifactsPath=$artifacts/build" -warnaserror -o "$artifacts/control-tests"
& "$artifacts/control-tests/JPSoftworks.DesktopToolkit.Controls.Dialogs.ControlTests.exe"
```

For a longer popup test, run the control test executable in a separate process with `DIALOG_EARLY_CLOSE_TEST=Opened`. It reopens a base-typed dialog immediately and checks sizing, bindings and popup detachment. The isolated `Loaded` variant probes a WinUI failure before opening completes. It can fail or crash that test process. Application code should wait for `Opened`.

## Verify the NuGet package

From the repository root, build the local packages as described in the
[installation guide](src/README.md#installation). Then run the standalone
WinUI app against the Dialogs archive and its matching Core dependency.

```powershell
$dialogs = ./eng/Get-Components.ps1 | Where-Object slug -eq 'dialogs'
$package = "artifacts/packages/$($dialogs.packageId).$($dialogs.version).nupkg"
./components/Dialogs/scripts/Test-Package.ps1 -PackagePath $package -ColdRestore -Flavor Jit,Trimmed,Aot
```

The app loads a [XAML dialog](tests/PackageConsumer/RenameDialog.xaml) from the consumer assembly and checks its two-way width binding, selection and results in-app and in both window modes. It also checks delayed selection, modal validation, owner focus, button styles and localization overrides.

The consumer closes a custom modal with both `Window.Close()` and `WM_CLOSE`. It checks that an active modal returns activation to its owner and that a background modal leaves the other window active. If the app starts a close in the background, the consumer reports `SKIP` for the desktop foreground check and still checks the UI thread's active window. On an interactive desktop, keep the consumer in front and add `-RequireForeground` to require all four foreground checks.

Routine PRs check the project setup without publishing it. Full CI runs
the x64 Native AOT consumer through the package dispatcher.
