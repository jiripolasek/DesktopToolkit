# Skia SVG rendering for Markdown

Install `JPSoftworks.DesktopToolkit.Controls.Markdown.Skia` to render static SVGs containing text, such as Shields badges, with system fonts in both the editor and viewer.

```csharp
using JPSoftworks.DesktopToolkit.Controls;

var configuration = new MarkdownConfiguration { SvgRenderer = new SkiaSvgRenderer() };
editor.Configuration = viewer.Configuration = configuration;
```

The renderer uses Svg.Skia and supports same-document references and embedded image data. Both controls load SVGs through the normal Markdown image loader. A host can supply its own renderer by implementing `IMarkdownSvgRenderer` from the base Markdown package.
