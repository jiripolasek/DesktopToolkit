# Standalone Lexilla highlighting

[Use the provider](src/PACKAGE.md) in a Markdown editor or viewer. The NuGet package contains the managed highlighter and the native runtimes. A consuming app only needs the package and its normal WinUI dependencies.

## Build from source

Install PowerShell 7, Git, the Windows SDK and the Visual Studio MSVC C++ tools. A project build compiles the selected architecture. Packing includes x64, ARM64 and x86, so install the x86/x64 and ARM64 C++ toolsets for that step.

The first build downloads [Lexilla 5.5.0](https://www.scintilla.org/lexilla550.zip) and [Scintilla 5.6.3](https://www.scintilla.org/scintilla563.zip) from scintilla.org. [Build-Lexilla.ps1](native/Build-Lexilla.ps1) verifies the SHA-256 hashes before extracting the selected source files. For an offline build, place the same archives in `artifacts/markdown-lexilla` under the repository root as `lexilla550.zip` and `scintilla563.zip`. MSBuild reuses unchanged native outputs across target frameworks.

CI caches only the source ZIPs for the package and Gallery builds. Both builds
verify the hashes on every extraction. On a cache miss the script retries transient
download failures twice. A checksum mismatch fails the build immediately.

## How highlighting works

[LexillaCodeHighlighter](src/LexillaCodeHighlighter.cs) resolves the language alias and lends two buffers to [LexillaHighlight](native/Highlight.cpp) for one synchronous call. Each invocation owns its lexer and [in-memory document](native/Document.h). The library returns a style byte for each UTF-8 byte. The provider combines adjacent styles into UTF-16 spans for both controls.

The native build includes the C++ lexer for C#, C++ and JavaScript, the markup lexer for HTML and XML, and the JSON and YAML lexers. Scintilla supplies interface headers. The [markup patch](native/LexHTML.patch) follows [WinUIEdit's LexHTML.cxx](https://github.com/BreeceW/WinUIEdit/blob/d9f60dbca65c2af54ced590d873d9438de32ce77/lexilla/lexers/LexHTML.cxx) for tag delimiters and embedded JavaScript control keywords. The [keyword lists](native/Profiles.h) and [style mappings](src/LexillaStyles.cs) track the same revision.

## Verify a lexer update

Run the Markdown test host with `--suite code-highlight-parity --suite code-highlighting`. [WinUIEditHighlightParity](../Markdown/tests/App.CodeHighlighting.cs) compares every Unicode scalar's foreground, bold, italic and underline with WinUIEdit in light and dark themes. The full WinUIEdit control remains a reference in tests and displays sample source in the Gallery. Markdown apps can use Lexilla independently.
