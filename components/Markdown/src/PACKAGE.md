# JPSoftworks Desktop Toolkit - Markdown Editor and Viewer

Edit formatted Markdown directly in a native WinUI 3 document. The Win2D editor supports headings, lists, GitHub alerts, inline code, images and editable tables. The selectable viewer uses the same Win2D renderer and can share the editor's current revision, rendering settings and heading outline.

[Developer guide](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/Markdown/src/README.md) | [Gallery examples](https://github.com/jiripolasek/DesktopToolkit/tree/main/components/Markdown/samples/Examples) | [License](https://github.com/jiripolasek/DesktopToolkit/blob/main/LICENSE)

## Connect an editor and preview

Install `JPSoftworks.DesktopToolkit.Controls.Markdown`. Add both controls to a page with a writable `ViewModel.Markdown` string property.

```xml
<Grid xmlns:controls="using:JPSoftworks.DesktopToolkit.Controls"
      ColumnDefinitions="*,*" ColumnSpacing="16">
    <controls:MarkdownEditor x:Name="Editor"
        Text="{x:Bind ViewModel.Markdown, Mode=TwoWay}" />
    <controls:MarkdownViewer x:Name="Preview" Grid.Column="1"
        CanToggleCodeLineNumbers="True"
        Document="{x:Bind Editor.Document, Mode=OneWay}" />
</Grid>
```

Set `DocumentUri` on both controls to resolve relative links and images. Bind a table of contents to `Editor.Document.Outline` and call `Preview.ScrollToHeading` with the selected heading.

- **Editing** - Use `Editor.Formatting` for toolbar state. Set or restore a directed selection with `Selection` and `TrySetSelection`. Use `PasteAsync()` for rich clipboard data or `PastePlainTextAsync()` for literal text. Both report whether an edit was applied. Use `ReplaceSource` for one undoable edit and `LoadSource` for a new file.
- **Search** - Ctrl+F works in both controls. Ctrl+H opens Replace in the editor. Use `FindAll`, `RevealMatch` and `ReplaceAll` with a custom UI.
- **Code blocks** - Turn off **... > Word wrap** in the editor (`Editor.WrapCodeLines = false`) to scroll wide code blocks outside tables horizontally.
- **Line numbers** - Each control has its own `ShowCodeLineNumbers` setting, off by default. `CanToggleCodeLineNumbers` adds **... > Line numbers** to visible code headers. It defaults to `true` on the editor and `false` on the viewer. The example enables it on both. Numbering starts at 1 in each code block outside tables and skips wrapped continuations and rendered diagrams.
- **Large documents** - Both controls use Win2D for every document. Large documents virtualize automatically. A positive `ViewportRenderingThreshold` also enables windowed layout at the specified source length.

## Configure the host

Share a `MarkdownConfiguration` to select a reading dialect, restrict new formatting, customize the theme or register block extensions. `PasteOptions` controls formatted browser paste and spreadsheet ranges. `FrontMatterVisibility` can hide YAML without removing it from the source.

Set `LinkIcons` or `LinkIconPatterns` for glyph, bitmap, or SVG icons. Use `AddLinkContextMenuItems` to supply viewer actions and `ShowLinkUnderlinesAtRest` to control link decoration. [Link customization guide](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/Markdown/src/README.md#customize-links)

`MarkdownDocumentSnapshot.Parse(text)` uses the installed library's GitHub dialect. Explicit flags such as `MarkdownFeatures.GitHub` and `All` masks are compiled into the app and require a rebuild to include new bits.

Host callbacks receive untrusted destinations. Validate addresses before fetching images or opening links yourself. Returning null from `OpenImageAsync` or false from `HandleLink` delegates to the built-in policy. Call `RefreshRendering()` to retry failed images after a provider recovers.

For [deferred image saving](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/Markdown/src/README.md#stage-and-export-images), share a `ResourceOwnerId` between the editor and preview. Use `ResourceTransfer` for private addresses. Capture `Editor.Document`, inspect its `Resources` and call `RewriteResources` with the policy's reserved schemes. Publish only a successful result. The draft and undo history stay intact.

The base package includes the Windows renderer for basic SVG artwork. To use your own renderer, implement `IMarkdownSvgRenderer` and assign it to `MarkdownConfiguration.SvgRenderer`. Both controls use that renderer.

## Upgrading

In builds newer than preview.6, `MarkdownViewer` loads images as they come into view. Set `IsImagePreloadingEnabled="True"` to [preload nearby images](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/Markdown/src/README.md#preload-images-in-the-viewer). Even with preloading off, the viewer can cancel requests on scroll and applies a 30-second timeout by default. Honor the cancellation token in `OpenImageAsync` and adjust `ViewerImageLoading.Timeout` if your provider waits for user consent.

Rebuild assemblies that set `MarkdownConfiguration.BlockExtensions` when upgrading from preview.6 or earlier. The accessor changed from `init` to `set` to support XAML configuration. Existing C# initializers still work.

This preview requires YamlDotNet 18.1.2 or later for YAML front matter.
It updates the dependency for [GHSA-r5w3-c3gf-w53h](https://github.com/advisories/GHSA-r5w3-c3gf-w53h).
If your app pins YamlDotNet 16, update or remove that pin before restoring
to avoid a NuGet package downgrade error (NU1605).

## Optional providers

| Package | Configuration |
| --- | --- |
| [JPSoftworks.DesktopToolkit.Controls.Markdown.Lexilla](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/Markdown.Lexilla/src/PACKAGE.md) | Set `CodeHighlighter = new LexillaCodeHighlighter()` for C#, C++, JavaScript, JSON, HTML, XML/XAML and YAML. |
| [JPSoftworks.DesktopToolkit.Controls.Markdown.GEmojiSharp](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/Markdown.GEmojiSharp/src/PACKAGE.md) | Set `EmojiProvider = new GEmojiSharpProvider()` for GitHub shortcodes and artwork such as `:shipit:`. |
| [JPSoftworks.DesktopToolkit.Controls.Markdown.Math](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/Markdown.Math/src/PACKAGE.md) | Set `MathRenderer = new MarkdownMathRenderer()` for inline and display LaTeX equations. |
| [JPSoftworks.DesktopToolkit.Controls.Markdown.Mermaid](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/Markdown.Mermaid/src/PACKAGE.md) | Add `MermaidBlockExtension.Create()` to `BlockExtensions` for offline diagrams and use `MermaidCodeHighlighter` to color their source. |
| [JPSoftworks.DesktopToolkit.Controls.Markdown.Skia](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/Markdown.Skia/src/PACKAGE.md) | Set `SvgRenderer = new SkiaSvgRenderer()` for SVGs with text, including Shields badges. |

The package targets .NET 8, 10, and 11 on Windows 10 version 2004 or later.

For Native AOT, use .NET 10 or 11. On .NET 8 Native AOT, ordinary navigation between the editor and viewer can freeze or terminate the app. The .NET 8 runtime has a race while tracking WinRT objects during garbage collection. For a .NET 8 app, use a managed Release build. [Microsoft's runtime issue](https://github.com/dotnet/runtime/issues/104582)
