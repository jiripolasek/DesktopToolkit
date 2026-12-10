# GitHub emoji for the native Markdown editor and viewer

Install `JPSoftworks.DesktopToolkit.Controls.Markdown.GEmojiSharp` and share a configuration between the controls.

```csharp
using JPSoftworks.DesktopToolkit.Controls;

var options = new MarkdownConfiguration { EmojiProvider = new GEmojiSharpProvider() };
editor.Configuration = viewer.Configuration = options;
```

GEmojiSharp resolves aliases locally. Unicode emoji such as `:saluting_face:` use the system font. Image-only aliases such as `:shipit:` load GitHub artwork through the normal Markdown image loader. To serve artwork offline, handle `MarkdownConfiguration.OpenImageAsync` and inspect `request.Image.EmojiShortcode`. When the artwork cannot load, the controls display its original shortcode.

The original spelling is retained when editing or copying Markdown. Unknown aliases stay literal. [GEmojiSharp catalog](https://github.com/hlaueriksson/GEmojiSharp)
