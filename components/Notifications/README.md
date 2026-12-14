# In-App Notifications

The [package guide](src/README.md) shows how to attach the notification host and publish notices, alerts, and progress.

Open **In-App Notifications** in the Desktop Toolkit Gallery to try alerts and history, compare styles and placement, or run a cancellable export.

- [src/](src/) contains the WinUI renderer, templates, and portable session source.
- [samples/](samples/) contains the Gallery examples.
- [tests/](tests/) verifies the session, localization, and template behavior in a WinUI host. The same tests run against the packed NuGet.

After installing the [build prerequisites](../../eng/README.md), run these commands from the repository root in PowerShell.

```powershell
$component = ./eng/Get-Components.ps1 | Where-Object slug -eq 'notifications'
./eng/Test-ComponentSources.ps1 -Slug $component.slug
./eng/Build.ps1 -ReleaseTag $component.tag -TestPackage
```

The package check publishes and runs an isolated Native AOT app on matching hardware.
To compare the same scenarios across all three runtimes, run the following command after packing.

```powershell
$package = "artifacts/packages/$($component.packageId).$($component.version).nupkg"
./components/Notifications/scripts/Test-Package.ps1 -PackagePath $package -ColdRestore -Flavor Jit,Trimmed,Aot
```

In a Visual Studio Developer PowerShell with the C++ tools installed, add `-CheckAnnouncements`
to verify the UI Automation events on matching hardware. The listener checks errors that arrive in
an open stack, behind a focused card, or as updates to hidden entries. It also checks that each
failed attempt is announced once, unchanged cards stay quiet on expansion, and restoring a collapsed
host or parent announces only the latest update.

Core and Notifications ship together. The check verifies that every target framework requires
the matching Core version and uses the local packages by default. After that version of Core is
available on NuGet.org, add `-UsePublishedCore` to test the local Notifications package against
the published dependency with an isolated restore. Core `0.1.0-preview.5` predates the required
localization grant. For development, use the [shared local version](src/README.md#installation).
