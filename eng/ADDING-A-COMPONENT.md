# Add a Desktop Toolkit component

Start with the [component checklist](COMPONENT-CHECKLIST.md) for a new package,
control or feature and the [component standard](COMPONENT-STANDARDS.md).
For a control in an existing package, reuse its registration.

Use [Hex Editor](../components/HexEditor/) as an example of a WinUI package with a Gallery page, a standalone development app, and regression tests.

Use a templated `Control` or an appropriate native base. Keep `UserControl` out of the public API.
Load the default style from `Themes/Generic.xaml`, follow the [styling conventions](COMPONENT-STANDARDS.md#styling),
document the required template parts and release old template subscriptions when the template changes.

## Register the package

1. Create `components/<Name>/component.props` with the package ID, version, title, description, tags, slug, and stage. Match the Toolkit release version.
2. Put the library in `src/<PackageId>.csproj`. Import `eng/WinUI.Package.props` for a WinUI package and use `$(DesktopToolkitWinUITargetFrameworks)`. Use the WinUI package version selected by `Directory.Packages.props` for the library. The Gallery and source app may build against a newer version.
3. Put the usage guide and NuGet readme in `src/README.md` and `src/PACKAGE.md`. Link them from the component README and list the package in the root README. Document app resource dictionaries, stream or service ownership, and any host setup. Use the [shared localization setup](README.md#localize-library-text) when adding localized strings.
4. Add the projects to the component's folder in `JPSoftworks.DesktopToolkit.slnx`. Keep the library, Gallery examples, dev app, and tests together in `src/`, `samples/`, `dev/`, and `tests/`. Name the supporting projects `<PackageId>.Samples.csproj`, `<PackageId>.DevApp.csproj`, and `<PackageId>.ControlTests.csproj`.
5. Run `./eng/Get-Components.ps1` to check catalog discovery. Add `ComponentTestProject` to `component.props` when the Toolkit build should run that test project. See the [development guide](README.md#build-and-run) for optional integration and package checks.

## Show the control in the Gallery

1. Create a WinUI sample library under `samples/` using `eng/WinUI.Samples.props`. Put the interactive example in a `Page`. Embed its XAML and code-behind as `ExampleSource.%(Filename)%(Extension)` so the Gallery can show the source.
2. Reference that project in [the Gallery project](../gallery/app/JPSoftworks.DesktopToolkit.Gallery.csproj). Register it in [`GalleryCatalog.Current.Components`](../gallery/app/GalleryCatalog.cs), which supplies the Controls navigation and search. Give each example a stable resource key and a preview factory. Use `TakeSampleControls` when the example uses the Gallery settings sidebar.
   Add a 24 x 24 color SVG to [Assets/Icons](../gallery/app/Assets/Icons). Set `IconName` to its filename without the extension and `Glyph` to a Segoe Fluent Icons glyph for Windows contrast themes.
   Add entries to the [English catalog](../gallery/app/Strings/en-US/Resources.resw) and translate them in each [Gallery language](../gallery/app/Strings/).
   Use the icon name as the prefix for `Title`, `Description`, `SearchTerms` and `ApiNotes`, and the example key as the prefix for `Title` and `Description`.
   For example, `PropertyGridTitle` labels the page and `SelectedObjectExampleTitle` labels its first example.
   Keep API names and literal inputs intact. Search includes the English title and keywords in every language.
3. Merge any opt-in component dictionaries the page needs. Hex Editor merges its theme dictionary in [Gallery's App.xaml](../gallery/app/App.xaml) with the same assembly-qualified URI a package consumer uses.
4. Run the Gallery and find the page from the Controls list and search. Interact with the example and open its source. Verify this even when the standalone app already passes its checks.

```powershell
./eng/tests/GalleryLocalization.Tests.ps1
winapp run ./gallery/app/JPSoftworks.DesktopToolkit.Gallery.csproj -c Debug --arch x64 --detach
```

## Verify the component and package

- Build the library for every target framework against its pinned WinUI version. Run the registered suite and any standalone UI checks. Record separately which architectures built and which ran.
- Build with warnings as errors. Native AOT and trimming support are required. Keep XML documentation and compatibility analyzers enabled and [verify the published consumer](COMPONENT-STANDARDS.md#native-aot).
- For packages with compiled XAML, follow an existing component that imports `eng/PackCompiledXaml.targets` and ships a `buildTransitive` targets file. Pack the NuGet and check that each framework includes its DLL, PRI, XBFs, and copy targets.
- Restore the built NuGet into an isolated consumer with a package reference. Launch it and exercise the control using the documented resource URI. Check keyboard behavior and theme changes that affect the control.

## Lessons from the Hex Editor port

| Symptom | What to check |
| --- | --- |
| The standalone sample runs and the control is absent from the Gallery. | Verify the sample library reference, catalog entry, and resource registration in the Gallery itself. |
| A port builds in the source app but fails against the Toolkit baseline. | Read the library's resolved SDK from `obj/project.assets.json` for each framework. The Gallery can restore a different SDK version. |
| The XAML compiler reports `MSB3073`. | Read the first compiler diagnostics. The port also produced `CS1591` for undocumented public members. Add the missing XML docs and rebuild before diagnosing the XAML command in isolation. |
| The Toolkit reports trim-unsafe casts from XAML resources or visual elements. | Use the narrow `WinRT.DynamicWindowsRuntimeCast` metadata required for the cast, following existing Toolkit examples. |
| Generated XAML metadata produces `CS0435` for a control name. | Check both `RootNamespace` and `AssemblyName`. A sample assembly rooted under the fully qualified control name can generate a namespace that collides with that type. Hex Editor uses `JPSoftworks.DesktopToolkit.Controls.HexEditorGallerySamples` as the sample assembly name for this reason. |
| Generated code reports `CS0176` for a static `x:Bind` function. | Qualify the function with its XAML namespace and declaring type, as in `local:HexEditorExample.GetColumnBandSize(...)`. |
| The shared localization code reports `CS0117` for `ToolkitLocalization` internals. | Add the new library's assembly name to the friend list in `components/Core/src/JPSoftworks.DesktopToolkit.Core.csproj`. Advance the Toolkit's lockstep versions when adding a grant so the package requires a Core release that includes it. Check the packed dependency and run an isolated consumer. |
| The default integration job and the explicit baseline job restore the same WinUI version. | Give the dev host the central Toolkit pin and honor `WindowsAppSdkVersion` when CI supplies an override. Keep the published library on its usual baseline. |
| A console regression host that references the WinUI library fails at `mt.exe` or asks for the Windows App Runtime package. | Use `eng/WinUI.ControlTests.props` for the host. It sets up the SDK build tools, manifest, and self-contained runtime even when the assertions exercise only the model. |
| The project-reference check passes and the package resource path is unverified. | Check the assembly-qualified dictionary URI and the NuGet's transitive XBF copy targets. Test loading the resources from the packed package. |
| Build or launch fails with denied registry or app alias access. | Run Windows SDK discovery and WinApp deployment in a desktop session with the required access. Confirm the launched window in that same session because a restricted process query can miss it. |
