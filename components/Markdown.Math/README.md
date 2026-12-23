# Math for Markdown

[Consumer guide](src/README.md) | [WinUI sample](dev/MathPage.xaml.cs) | [Verification](dev/MathPage.Verify.cs)

Run the interactive editor and viewer from the repository root with .NET 11 on Windows.

```powershell
dotnet run --project components/Markdown.Math/dev -f net11.0-windows10.0.19041 -p:Platform=x64 -c Release
```

Click an inline equation, edit the LaTeX, then move the caret out of it.
The viewer follows the same document. Try editing the matrix or inserting a new fence.

![The editor shows the active equation's LaTeX source while the viewer renders the same equation.](docs/equation-editing.png)

The [Gallery example](../Markdown/samples/Examples/MarkdownMathExample.xaml.cs) also
shows how to toggle rendering without changing the source. Run the focused
[control tests](tests/App.Math.cs) with the Markdown test host.

```powershell
dotnet run --project components/Markdown/tests -f net11.0-windows10.0.19041 -p:Platform=x64 -c Release -- --suite math
```

## Verify the Native AOT package

Run these commands from the repository root on x64 Windows with the .NET 11 SDK and
the Visual Studio C++ desktop workload installed.

```powershell
dotnet pack components/Core/src -c Release -p:Platform=x64 -warnaserror
dotnet pack components/Markdown/src -c Release -p:Platform=x64 -warnaserror
dotnet pack components/Markdown.Math/src -c Release -p:Platform=x64 -warnaserror
$component = ./eng/Get-Components.ps1 | Where-Object slug -eq 'markdown-math'
./eng/Invoke-ComponentCheck.ps1 Package -Components @($component)
```

The check restores the local packages into an isolated cache, verifies their hashes,
publishes the WinUI app with warnings as errors and runs it with dynamic code disabled.
It exercises drawing, editing, source preservation, preview updates and undo.
See `artifacts/math-x64-Aot/verify.txt` and the light, dark and editing screenshots
beside it. Launch the executable in the `publish` subdirectory to try it yourself.
