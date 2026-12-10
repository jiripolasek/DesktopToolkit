# SVG badges and labels in Markdown

Use `JPSoftworks.DesktopToolkit.Controls.Markdown.Skia` for static SVG images that contain text. For example, a Shields badge needs its SVG text elements to display the label and value. The renderer draws these with system fonts in both Markdown controls.

```csharp
using JPSoftworks.DesktopToolkit.Controls;

var configuration = new MarkdownConfiguration { SvgRenderer = new SkiaSvgRenderer() };
editor.Configuration = viewer.Configuration = configuration;
```

## Loading and sizing SVGs

A Markdown image or HTML `<img>` uses the same image loader as a bitmap. To supply an SVG from your own store, return its encoded bytes as a fresh stream from `MarkdownConfiguration.OpenImageAsync`. Skia resolves references within that SVG and supports embedded image data. Embed any assets the artwork needs to be self-contained.

Use `MarkdownConfiguration.MeasureImage` to customize display size. Changing `SvgRenderer` on the shared configuration refreshes SVGs already displayed in both controls.
