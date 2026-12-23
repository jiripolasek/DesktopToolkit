# Math for Markdown

Display LaTeX formulas offline in the WinUI Markdown editor and viewer.
Math is opt-in. Assign the configuration before loading text.

```csharp
using JPSoftworks.DesktopToolkit.Controls;

var options = new MarkdownConfiguration { MathRenderer = new MarkdownMathRenderer() };
editor.Configuration = viewer.Configuration = options;
editor.Text = @"The radius is $r=\sqrt{x^2+y^2}$.";
viewer.Document = editor.Document;
editor.DocumentChanged += (_, _) => viewer.Document = editor.Document;
```

Use dollar delimiters for inline math and double dollars or a `math` fence for
display equations. The optional renderer supports a subset of LaTeX and keeps the
source visible when it cannot typeset an expression.

[Usage guide](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/Markdown.Math/src/README.md) |
[License](https://github.com/jiripolasek/DesktopToolkit/blob/main/LICENSE)
