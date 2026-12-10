# Lexilla highlighting for Markdown

Install `JPSoftworks.DesktopToolkit.Controls.Markdown.Lexilla` and set the highlighter on the configuration shared by the Markdown editor and viewer.

~~~csharp
var configuration = new MarkdownConfiguration { CodeHighlighter = new LexillaCodeHighlighter() };
editor.Configuration = viewer.Configuration = configuration;
~~~

The package includes a standalone Lexilla library for Windows x64, ARM64 and x86. It classifies code in memory. The Markdown control handles editing, selection and undo. Consumers need no WinUIEdit installation or native build tools.

| Language | Fence names |
| --- | --- |
| C# | `csharp`, `cs`, `c#` |
| C++ | `cpp`, `c++`, `cxx` |
| JavaScript | `javascript`, `js` |
| JSON | `json`, `jsonc` |
| HTML | `html`, `htm` |
| XML | `xml`, `xaml` |
| YAML | `yaml`, `yml` |

The editor offers these profiles in its language picker and recognizes existing aliases. Names are case insensitive. Other languages and Mermaid source use the plain code style. Light and dark themes use WinUIEdit's token colors and emphasis. Hosts can override individual brushes such as `CodeCommentForeground` in the Markdown theme, or supply another `IMarkdownCodeHighlighter` through the same configuration. High contrast uses the system text color.

The style and keyword tables follow the [WinUIEdit language profiles](https://github.com/BreeceW/WinUIEdit/blob/d9f60dbca65c2af54ced590d873d9438de32ce77/WinUIEditor/CodeEditorHandler.SyntaxHighlighting.cpp). The test host compares each profile with WinUIEdit in light and dark mode.
