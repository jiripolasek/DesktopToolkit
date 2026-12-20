# Mermaid diagrams in Markdown

The optional `JPSoftworks.DesktopToolkit.Controls.Markdown.Mermaid` package renders static diagrams from Mermaid code fences. Use **Insert > Mermaid diagram** in Markdown Pad or the Gallery's **Markdown editor** sample. In **Live preview**, edit an edge label to update the diagram. **Markdown viewer > Read a README** shows a sequence diagram.

## Installation

Mermaid requires **preview.6 or later**. Add the extension separately, even if
your WinUI 3 app already uses the Controls bundle. NuGet brings in Markdown
and Markdown.Skia automatically. If you reference either package directly,
update it to the same toolkit version as Mermaid.

### From NuGet.org

Run this command in the directory containing your app's `.csproj` file.
If the package is unavailable, use the local build below.

```powershell
dotnet add package JPSoftworks.DesktopToolkit.Controls.Markdown.Mermaid --prerelease
```

### From a local build

From the toolkit repository root, [check the build prerequisites](../../../eng/README.md#build-and-run)
and build the extension and its dependencies.

```powershell
$mermaid = ./eng/Get-Components.ps1 | Where-Object slug -eq 'markdown-mermaid'
./eng/Build.ps1 -ReleaseTag $mermaid.tag
```

Add the checkout's `artifacts/packages` directory as a NuGet package source
and keep nuget.org enabled for third-party dependencies. In the same PowerShell
session, switch to your app's project directory and install the version you built.

```powershell
dotnet add package JPSoftworks.DesktopToolkit.Controls.Markdown.Mermaid --version $mermaid.version
```

## Register the extension

Installing the package alone leaves Mermaid fences as code. To see the editable
source and rendered diagram side by side, use this grid as the content of
`MainWindow.xaml`.

```xaml
<Grid xmlns:controls="using:JPSoftworks.DesktopToolkit.Controls" ColumnSpacing="16">
    <Grid.ColumnDefinitions>
        <ColumnDefinition Width="*" />
        <ColumnDefinition Width="*" />
    </Grid.ColumnDefinitions>
    <controls:MarkdownEditor x:Name="editor" AutomationProperties.Name="Diagram source" />
    <controls:MarkdownViewer x:Name="viewer" Grid.Column="1" AutomationProperties.Name="Diagram preview" />
</Grid>
```

Add `using JPSoftworks.DesktopToolkit.Controls;` to `MainWindow.xaml.cs`.
After `InitializeComponent()`, register the extension before setting the text.

```csharp
var configuration = new MarkdownConfiguration
{
    BlockExtensions = new[] { MermaidBlockExtension.Create() },
    CodeHighlighter = new MermaidCodeHighlighter(),
};
editor.Configuration = viewer.Configuration = configuration;
editor.ShowCodePreviews = false;
editor.Text = """
    ```mermaid
    flowchart LR
        accTitle: Save a document
        accDescr: Open the document, edit it and save the changes.
        Open --> Edit --> Save
    ```
    """;
viewer.Document = editor.Document;
```

Run the app. The viewer should show **Open**, **Edit** and **Save** connected by arrows.
For a live preview, assign the new snapshot to the viewer after each edit.
If parsing separately, pass the configuration to `MarkdownDocumentSnapshot.Parse(text, configuration)`. Share the registration to reuse the renderer and its bounded cache. When multiple extensions match the same fence, the first one wins. The viewer's `BlockRendering` handler takes precedence.

## Highlight Mermaid source

`MermaidCodeHighlighter` colors Mermaid source and adds **Mermaid** to the editor's language picker. Select the language in a code block header to change it. Highlighting and diagram rendering are independent, so you can use either one on its own.

To keep syntax highlighting and language choices for other languages, pass your existing highlighter to the constructor. The Gallery and Markdown Pad use the optional [Lexilla package](../../Markdown.Lexilla/src/README.md).

```csharp
configuration.CodeHighlighter = new MermaidCodeHighlighter(new LexillaCodeHighlighter());
```

## Work with diagrams

- **Editor** displays the diagram below its source and limits the image to 40% of the editor viewport height. Call `editor.TryInsertBlock("mermaid")` to insert a starter flowchart in one undo step. Set `editor.ShowCodePreviews = false` when showing a separate preview pane.
- **Viewer** fits diagrams to the column width and lets tall diagrams scroll with the document. The configured `ViewerCodeBlockHeader` stays above the diagram. Copy uses the code body and honors `CopyCode`.
- **Expand diagram** appears when either control scales a diagram down. It opens a panel over the document. Drag or use the arrow keys to pan. Use **+** and **-** to zoom, **0** for actual size and **F** to fit the panel. Zooming magnifies the rendered bitmap. Choose **Close**, press **Esc** or click outside the panel to return to the same place in the document.
- **Live edits** keep the last valid diagram visible while you type. If the source is still invalid four seconds after your last edit, the old diagram dims and a warning shows the error location when available. A successful render restores full opacity and clears the warning. Copy always returns the current source.
- **Source fallback** keeps the code selectable if a diagram has never rendered. High contrast and removing the registration leave ordinary fenced code.
- **Accessibility** uses `accTitle` and `accDescr` as the image name and help text. Provide both for complex diagrams.

## Localize the preview

The [English resource catalog](Strings/en-US/JPSoftworks.DesktopToolkit.Markdown.Mermaid.resw) supplies action names, tooltips, zoom labels, and rendering errors. To provide translations, add a catalog with the same filename to your app's language resources or supply the keys through `ToolkitLocalization.StringResourceLoader`. After changing the app's language, call `ToolkitLocalization.InvalidateStringResources()` to refresh previews and any open diagram panel.

## Rendering and limits

[Pele](https://pele.run/compatibility) implements Mermaid syntax with its own layout and styling. Jint runs the bundled script locally on a background thread. The extension passes the body as data, disables diagram links and images, and uses Markdown.Skia to render the resulting SVG. It does not change the renderer for ordinary Markdown images. No WebView, external service or Node.js installation is required.

The extension accepts up to 50,000 characters per diagram. Pele also applies output and complexity limits. The runtime has a five-second deadline for each diagram, with a separate budget for loading the bundled renderer. An app can omit the extension for untrusted documents. [Pele limits](https://pele.run/security)

[Jint's Native AOT support](https://sebastienros.github.io/jint/reference/native-aot) has limits around CLR reflection. This extension supplies strings and does not enable CLR access. Jint 4.18.2 still emits [publish diagnostics](https://github.com/sebastienros/jint/issues/3305) that can fail builds treating warnings as errors.

## Bundled source

`ThirdParty/pele.global.js.gz` is the gzip-compressed, unmodified `package/dist/pele.global.js` from [pele 1.13.0](https://registry.npmjs.org/pele/-/pele-1.13.0.tgz). The uncompressed file's SHA-256 is `0B0A46C57A5A6971670C09F5EC4066705BD78505F90FD11ADF6260325EFA0910`. When updating, verify the npm archive integrity, refresh the bundled license, and run the Markdown control tests with `--suite mermaid`.
