# Development guide

## Work on a component

Start with the [package, control or feature checklist](COMPONENT-CHECKLIST.md).
Use the [component standard](COMPONENT-STANDARDS.md) for design and verification,
the [samples and docs guide](COMPONENT-DOCS.md) for public examples and the
[compatibility guide](COMPATIBILITY.md) to assess upgrade impact.

Run `./eng/Test-ComponentStyling.ps1` to check template names, lookup types,
component resource names and theme parity. Run
`./eng/tests/ComponentStyling.Tests.ps1` to include failure cases.

Run `./eng/Test-ComponentSources.ps1` from the repository root with PowerShell 7.4+
for a quick check before building. Use `-Slug hex-editor` to focus on one package
after catalog discovery. It checks nonempty guide and NuGet readme files, root
README links, the shared localization import and Toolkit catalogs. It checks
translated keys and format arguments against the English template while allowing
partial translations. CI runs `./eng/Test-ComponentSources.ps1 -RequireBasicLanguages`
through the script tests to check that every localized component has a complete catalog for each
[built-in language](../README.md#localize-the-controls).
It does not compile XAML, inspect public types or run a consumer.

## Repository skills

The [skill index](../AGENTS.md#repository-skills) links to the shared
workflows for development, review and documentation. Any agent or contributor
can follow those Markdown files directly. For example, ask your agent to
"Use `toolkit-component-review` to check this diff for breaking XAML changes."

Edit the [Agent Skills](https://agentskills.io/specification) files in
[`.agents/skills`](../.agents/skills/). [Codex](https://developers.openai.com/codex/skills/)
and [GitHub Copilot](https://docs.github.com/en/copilot/concepts/customizations/agent-skills)
discover them there. The optional `agents/openai.yaml` files supply display labels only.
[Claude Code](https://code.claude.com/docs/en/skills) reads [`CLAUDE.md`](../CLAUDE.md),
which imports `AGENTS.md`, and discovers matching [project skills](../.claude/skills/).
Each entry point links to the shared workflow so Windows checkouts work without symlinks.

When adding or renaming a Toolkit skill, update the index and its Claude Code
entry point. Keep the same `name` and `description` in both locations. Run
`./eng/tests/ComponentSkills.Tests.ps1` to check the metadata and links.

## Build and run

On Windows, install the .NET 11 SDK selected by [global.json](../global.json), the .NET 8 and .NET 10 runtimes for control tests, and PowerShell 7. The [Lexilla provider](../components/Markdown.Lexilla/README.md) and Native AOT package checks require the Windows SDK and MSVC C++ tools. Packing Lexilla requires both the x86/x64 and ARM64 toolsets.

From the repository root, build the solution, run the control tests, and pack the libraries.

```powershell
./eng/Build.ps1
```

The packages are written to `artifacts/packages`. To try a local preview, use [source mapping and a separate package cache](../components/PropertyGrid/src/README.md#try-a-local-build) in the consuming app. A checkout can have the same version as a published preview. If `NUGET_PACKAGES` is set, point it at the isolated cache for this session because it overrides `globalPackagesFolder`.

Use `-TestPackage` to run the registered checks against the packed NuGets. To rerun those checks against existing archives, use `./eng/Invoke-ComponentCheck.ps1 Package -Parameters @{ Architecture = 'x64' }`. The Controls check runs a Native AOT app with the bundle as its only package reference.

Components can register additional checks in their `component.props`. Set `ComponentIntegrationCheck` to the component-relative path of a PowerShell suite that accepts an optional `WindowsAppSdkVersion`. Run the registered suites on an interactive Windows desktop with the pinned SDK or a specific version.

```powershell
./eng/Invoke-ComponentCheck.ps1 Integration
./eng/Invoke-ComponentCheck.ps1 Integration -Parameters @{ WindowsAppSdkVersion = '2.0.12' }
```

Set `ComponentPackageCompatibilityCheck` for component-specific checks of built packages. CI passes the consumer SDK versions (`-Net8SdkVersion` and `-Net10SdkVersion`) on pull requests and full runs.

### Diagnose a control test failure

For Dialogs, Omnibox and Notifications, the existing Packages job saves the first
failure under `artifacts/control-test-failures`. Open the **control-test** artifact
from the failing run attempt for `trace.log`, `stdout.log` and `stderr.log`.
Manual reruns keep separate artifacts. No test is retried automatically.

Standard tracing keeps the last 128 observations from the checks in memory.
On failure it records the current test, focus, selection, open popups, XAML
roots and window IDs before cleanup. The runner adds the target framework,
architecture and Windows App SDK package versions from the restore.

Use the **trace** input on a manual **Packages** run or set
`$env:TOOLKIT_TEST_TRACE = 'events'` before `./eng/Build.ps1` for additional
focus, activation, loading and selection events. Extra listeners can affect
timing. Set the value to `off` for a timing comparison or remove the variable
to return to standard tracing.

### Package checks on pull requests

The script tests check package argument forwarding, dependencies and linked
control test sources without restoring or publishing a Native AOT consumer.
Run `./eng/tests/ComponentChecks.Tests.ps1` and
`./eng/tests/PackageConsumerSetup.Tests.ps1` to repeat these checks locally.

To run selected Native AOT consumers, choose **Actions > Packages > Run workflow**,
select the PR branch and enter comma-separated component slugs. With GitHub CLI,
replace `feature/my-change` with the PR branch in this repository.

```powershell
./eng/Get-Components.ps1 | Where-Object packageCheck | Select-Object -ExpandProperty slug
gh workflow run ci-packages.yml --ref feature/my-change -f consumers=notifications,omnibox
```

The manual run validates the selection before building, packs the selected
branch and runs only the requested x64 consumers against those packages.
Pushes to `main` and manual runs of **CI** keep the full consumer matrix.

PRs limited to known component folders or Gallery app and UI files run only the
affected integration suites. Unrelated PRs still check the Searchable Flyouts
archive but skip its consumer publishes. The solution build, control tests and
package validation always run. Changes to Core, the Controls bundle, component
manifests, shared files or unrecognized paths trigger full checks, as do missing
diffs, main builds and manual runs of **CI**. Update `Get-PrChecks.ps1` and its tests when
adding dependencies between components with integration checks.

Open [the solution](../JPSoftworks.DesktopToolkit.slnx), select x64 or ARM64, and choose the gallery or a component's dev app as the startup project. With WinApp CLI installed, you can also run the gallery from PowerShell.

```powershell
winapp run ./gallery/app/JPSoftworks.DesktopToolkit.Gallery.csproj --arch x64 --detach
```

To build the Gallery as an unsigned MSIX, run the following command from the repository root.
The Release package uses Native AOT and includes the Windows App Runtime. Sign it before distribution.

```powershell
winapp package ./gallery/app/JPSoftworks.DesktopToolkit.Gallery.csproj --arch x64 -c Release --no-sign
```

For Microsoft Store submissions, build separate unsigned Native AOT uploads on Windows with the
Visual Studio C++ tools for x64 and ARM64. The checked-in Gallery manifest supplies the Store identity.

```powershell
./eng/Publish-GalleryStore.ps1
```

Use `-Platform x64` or `-Platform ARM64` to build just one architecture. Find the `.msixupload`
files in `artifacts/gallery-store`. Each includes one MSIX and its symbols.
See [Microsoft Store uploads](RELEASING.md#microsoft-store-uploads) for the release handoff.

## Format code

Run the formatter from the repository root. It restores the repository's pinned ReSharper and XAML Styler tools.

```powershell
./eng/Format.ps1
```

Use `./eng/Format-Modified.ps1` to format new and changed C# and XAML files.

## Localize library text

Each localized library has a `JPSoftworks.DesktopToolkit.<Feature>.resw` catalog in `src/Strings/en-US/`.
Keep the same filename and resource keys under each `src/Strings/<locale>/` directory.
When adding a key, update all built-in languages. Preserve numbered arguments and format
specifiers such as `{0:N0}` even when the translation changes their order.
The WinUI build includes these strings in the library's resource index and embeds the English catalog for fallback.
Import the [WinUI localization shared project](../shared/WinUI.Localization/JPSoftworks.DesktopToolkit.WinUI.Localization.shproj) when adding localization to a library.
Its source is compiled into each importing library. Keep the filename and shipped keys stable across package, assembly, and namespace changes. The
[localization guide](../README.md#localize-the-controls) lists the filenames consumers use.

## Repository layout

See [Add a Desktop Toolkit component](ADDING-A-COMPONENT.md) for the package, Gallery, and validation checklist.

- `components/<name>/src/` holds the package project, its NuGet readme (`PACKAGE.md`), and the guide used by the documentation site (`README.md`). The top-level README in each component links to its guide and development resources.
  Examples, development apps, and tests live in `samples/`, `dev/`, and `tests/` alongside it when present.
  A companion NuGet lives under `packages/<name>/` with its own `component.props` and `src/`, as in Property Editing.
- `gallery/app/` hosts examples from the component sample projects. `gallery/ui/` holds the shared sample controls.
- `eng/` contains build scripts and project imports. `WinUI.props` sets the common WinUI build defaults.
  `NuGet.Package.props` supplies package assets and metadata.
  `NuGet.Library.props` adds binary package defaults, and `WinUI.Package.props` adds WinUI library settings.
  `WinUI.Samples.props`, `WinUI.ControlTests.props`, and `WinUI.PackagedApp.props` supply defaults for samples, control tests, and apps.
  Libraries that ship compiled XAML separately import `PackCompiledXaml.targets`.
- The `docs` branch holds the Astro Starlight site and generates its package pages from the catalog and package READMEs.

## Check a package

```powershell
./eng/Get-Components.ps1
./eng/Test-PackageMetadata.ps1
```

The catalog lists each package and its version. The metadata check opens the packed NuGet archives and verifies their identity, metadata, and embedded assets. Pass a toolkit tag such as `-Tag v0.1.0-preview.4` to check the release set, or a component selector such as `-Tag charts/v0.1.0-preview.4` to check one package locally. Use `-PackageDirectory` to inspect a different output folder.

For a standalone package consumer, follow the [PropertyGrid check](../components/PropertyGrid/scripts/Test-Package.ps1).
Use a fresh project and publish directory for each configuration. Dot-source
[PackageConsumer.ps1](PackageConsumer.ps1) and pass the arguments from
`New-ConsumerRestoreArguments` to the existing build or publish. Use `-ColdRestore`
to isolate the package cache.

Pass the restored assets, required package versions and expected resources to
`Assert-ConsumerPackages` before removing the cache. It verifies every Toolkit
package in the target graph, including transitive dependencies. It compares
the deployed JIT assemblies or the inputs recorded by
[PackageConsumer.targets](PackageConsumer.targets) for trimming and Native AOT.
Keep runtime checks in the component script. Run
`./eng/tests/PackageConsumer.Tests.ps1` to exercise the verifier without a build.

See the [release guide](RELEASING.md) for tagging and publishing the toolkit.
