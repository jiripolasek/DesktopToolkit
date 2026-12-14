# Hex Editor

Display and edit binary data from a readable, seekable stream. The editor supports 64-bit offsets, fixed-length editing, and read-only viewing.

See the [package guide](src/README.md) for hosting, customization, and keyboard shortcuts.

## Development

- [src/](src/) contains the WinUI control, stream-backed document, and theme resources.
- [samples/](samples/) contains Gallery examples for editing bytes, highlighting ranges, inspecting selections and sharing a draft between views.
- [dev/](dev/) contains the standalone sample. Pass a file path to open it, or launch without arguments to try the built-in bytes. On an interactive Windows desktop, pass `--self-test <report-path>` to run the UI checks and write the result.
- [tests/](tests/) contains the document and editing tests run by the Toolkit build and the standalone UI check registered for integration CI.

## Run the sample and tests

From the repository root on Windows, launch the sample on .NET 11.

```powershell
dotnet run --project components/HexEditor/dev/JPSoftworks.DesktopToolkit.Controls.HexEditor.DevApp.csproj -f net11.0-windows10.0.19041 -c Release -p:Platform=x64
```

Run the document and editing regression suite.

```powershell
$project = 'components/HexEditor/tests/JPSoftworks.DesktopToolkit.Controls.HexEditor.ControlTests.csproj'
dotnet build $project -c Release -p:Platform=x64 -warnaserror
foreach ($framework in 'net8.0-windows10.0.19041', 'net10.0-windows10.0.19041', 'net11.0-windows10.0.19041') {
    dotnet run --project $project -f $framework -c Release -p:Platform=x64 --no-build
}
```

See the [Toolkit development guide](../../eng/README.md).
