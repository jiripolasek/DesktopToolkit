# Lexilla highlighting in Markdown

Reference `JPSoftworks.DesktopToolkit.Controls.Markdown.Lexilla` to highlight fenced code in the editor and viewer. The package includes the native Lexilla library for Windows x86, x64 and ARM64.

```csharp
using JPSoftworks.DesktopToolkit.Controls;

var configuration = new MarkdownConfiguration { CodeHighlighter = new LexillaCodeHighlighter() };
editor.Configuration = viewer.Configuration = configuration;
```

## Choose a language

The identifier after the opening fence selects the language. This block uses the C# profile in both controls.

````markdown
```csharp
var count = 2; // Number of visits
```
````

| Language | Recognized fence names |
| --- | --- |
| C# | `csharp`, `cs`, `c#` |
| C++ | `cpp`, `c++`, `cxx` |
| HTML | `html`, `htm` |
| JavaScript | `javascript`, `js` |
| JSON | `json`, `jsonc` |
| XML and XAML | `xml`, `xaml` |
| YAML | `yaml`, `yml` |

Fence names are case-insensitive. Unknown or unspecified languages use the plain code style. In the editor, the language picker changes the fence identifier. Editing, selection and undo work in the same document.

Light and dark themes use the WinUIEdit token colors. To adjust an individual color, override the corresponding Markdown theme brush, such as `CodeCommentForeground`. High contrast uses the system text color.
