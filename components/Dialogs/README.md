# Dialogs

Show native content dialogs and reuse a common layout in an in-app dialog or an owned modal or non-modal window.

Open **Dialogs** in the Desktop Toolkit Gallery to try inline validation, severity and help, and the shared layout. The [Find in registry sample](samples/Examples/DialogFindExample.xaml) shows a larger form with expandable filters. Compare the [modal and non-modal calls](samples/Examples/DialogFindExample.xaml.cs) to see how to keep the Gallery interactive.

The [Export report sample](samples/Examples/DialogLayoutExample.xaml.cs) uses the same form and validation in both hosts.

| In-app dialog | Owned window |
| --- | --- |
| <img src="art/export-report-in-app.png" width="320" alt="The Export report dialog selects the file name on open and places Help and Close beside the heading."> | <img src="art/export-report-window.png" width="409" alt="The same form in a separate window keeps the file name selected and moves Help and Close to the title bar."> |

See the [package guide](src/README.md) for installation and usage, and the [toolkit development guide](../../eng/README.md) for build prerequisites.

The [control tests](tests/) cover live localization, styles and theme switching, initial selection, and reuse across hosts. They check validation retries and exceptions in both hosts, modal owner input, owner shutdown, monitor positioning, and dismissal while validation is pending.

On an x64 Windows development machine with the native compiler tools installed, publish and run the test executable from the repository root.

```powershell
$artifacts = Join-Path $PWD 'artifacts/dialogs-aot'
dotnet publish components/Dialogs/tests/JPSoftworks.DesktopToolkit.Controls.Dialogs.ControlTests.csproj `
    -f net11.0-windows10.0.19041 -c Release -r win-x64 -p:Platform=x64 -p:PublishAot=true `
    -p:UseArtifactsOutput=true "-p:ArtifactsPath=$artifacts/build" -warnaserror -o "$artifacts/control-tests"
& "$artifacts/control-tests/JPSoftworks.DesktopToolkit.Controls.Dialogs.ControlTests.exe"
```

## Verify the NuGet package

From the repository root, build the local packages as described in the
[installation guide](src/README.md#installation). Then run the standalone
WinUI app against the Dialogs archive and its matching Core dependency.

```powershell
$dialogs = ./eng/Get-Components.ps1 | Where-Object slug -eq 'dialogs'
$package = "artifacts/packages/$($dialogs.packageId).$($dialogs.version).nupkg"
./components/Dialogs/scripts/Test-Package.ps1 -PackagePath $package -ColdRestore -Flavor Jit,Trimmed,Aot
```

The app uses the public API to check delayed selection in an in-app dialog
and validation and owner focus in a modal window. It tests the optional
button style and localization overrides after both default presentations.

Routine PRs check the project setup without publishing it. Full CI runs
the x64 Native AOT consumer through the package dispatcher.
