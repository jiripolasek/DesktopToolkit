# GitHub emoji in Markdown

Reference `JPSoftworks.DesktopToolkit.Controls.Markdown.GEmojiSharp` to use GitHub's emoji shortcodes in the editor and viewer. Assign the provider to the configuration both controls use.

```csharp
using JPSoftworks.DesktopToolkit.Controls;

var configuration = new MarkdownConfiguration { EmojiProvider = new GEmojiSharpProvider() };
editor.Configuration = viewer.Configuration = configuration;
```

## How shortcodes appear

| Markdown source | Display |
| --- | --- |
| `:saluting_face:` | A Unicode emoji drawn with the system font. |
| `:shipit:` | GitHub artwork sized to the surrounding text. |
| An unknown shortcode | The original text, including the colons. |

Copying Markdown preserves the author's shortcode. If your app customizes `ReadFeatures`, include `MarkdownFeatures.EmojiShortcodes` to display aliases.

## Use local artwork

To display image-only emoji offline, handle `MarkdownConfiguration.OpenImageAsync`. Use `request.Image.EmojiShortcode` to look up the alias and return a fresh stream for its image. Returning `null` allows the normal image loader to try the artwork URI. If the artwork cannot load, the controls display the original shortcode.
