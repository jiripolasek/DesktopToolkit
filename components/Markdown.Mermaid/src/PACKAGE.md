# Mermaid diagrams for Markdown

Render Mermaid diagrams offline in a WinUI 3 Markdown editor or viewer.
From your app's project directory, install the extension (**preview.6 or later**).

```powershell
dotnet add package JPSoftworks.DesktopToolkit.Controls.Markdown.Mermaid --prerelease
```

NuGet installs Markdown and Markdown.Skia as dependencies. Keep any direct
references to those packages at the same toolkit version.

For a `MarkdownEditor` named `editor` and a `MarkdownViewer` named `viewer`,
register the extension before assigning text or parsing a shared snapshot.

```csharp
using JPSoftworks.DesktopToolkit.Controls;

var configuration = new MarkdownConfiguration
{
    BlockExtensions = new[] { MermaidBlockExtension.Create() },
    CodeHighlighter = new MermaidCodeHighlighter(),
};
editor.Configuration = viewer.Configuration = configuration;
editor.Text = "~~~mermaid\nflowchart LR\n    Open --> Edit --> Save\n~~~";
viewer.Document = editor.Document;
```

`MermaidCodeHighlighter` colors Mermaid source and adds **Mermaid** to the editor's language picker. To keep highlighting for other languages, use `new MermaidCodeHighlighter(existingHighlighter)`. Diagram rendering also works without a highlighter.

The editor displays a diagram below its editable source, using up to 40% of the editor viewport height. The viewer replaces the code with the diagram and keeps the configured code header. Copy returns the source. Select **Expand diagram** on a scaled-down diagram to zoom and pan. Call `editor.TryInsertBlock("mermaid")` to insert a starter diagram.

The extension renders locally with Pele, Jint and Markdown.Skia. While you type, the last valid diagram stays visible. Errors appear alongside the diagram or the original code if it has never rendered. Jint can produce trim and Native AOT publish warnings. See the [usage and compatibility guide](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/Markdown.Mermaid/src/README.md).
