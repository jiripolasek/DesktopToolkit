# Math for Markdown

Render LaTeX in a WinUI 3 Markdown document without a browser or network connection.
Math is off by default. Referencing the package alone leaves existing documents unchanged.

## Installation

The optional `JPSoftworks.DesktopToolkit.Controls.Markdown.Math` package requires
Markdown controls newer than preview.6. It targets WinUI 3 on .NET 8, 10 and 11.
For Native AOT, use .NET 10 or 11. The package brings in the matching Markdown controls.

Until the first package is published, run these commands from the toolkit checkout
to pack Math, Markdown and Core into `artifacts/packages`.

```powershell
$math = ./eng/Get-Components.ps1 | Where-Object slug -eq 'markdown-math'
./eng/Build.ps1 -ReleaseTag $math.tag
```

Configure a [local source and isolated package cache](../../PropertyGrid/src/README.md#try-a-local-build)
for all Toolkit packages. The local Markdown package can share a version number with a
published build that lacks `MathRenderer`. In the same PowerShell session, switch to
your app project directory and run the following command.

```powershell
dotnet add package JPSoftworks.DesktopToolkit.Controls.Markdown.Math --version $math.version
```

## Render equations

In the Gallery built from this checkout, open **Markdown editor > Math equations**.
Toggle **Render equations** to compare the same source with and without the renderer.

```csharp
using JPSoftworks.DesktopToolkit.Controls;

var options = new MarkdownConfiguration { MathRenderer = new MarkdownMathRenderer() };
var editor = new MarkdownEditor
{
    Configuration = options,
    Text = """
        For $a\ne 0$, the quadratic formula is

        $$x=\frac{-b\pm\sqrt{b^2-4ac}}{2a}$$
        """
};
var viewer = new MarkdownViewer { Configuration = options, Document = editor.Document };
editor.DocumentChanged += (_, _) => viewer.Document = editor.Document;
```

Add the two controls to your layout. No additional resource dictionary is needed.
Set the configuration before loading text. The viewer above follows the editor's
document, so each edit is parsed once. When supplying your own snapshot, use
`MarkdownDocumentSnapshot.Parse(text, options)`. A supplied snapshot keeps the
configuration it was parsed with. Parse again without the renderer to disable math.

## Edit equations

- Write `$x^2$` or `` $`x_1*x_2`$ `` in prose. Enter an expression with the caret to edit its original source.
- Put `$$x^2$$` on a line by itself for a centered display equation.
- For longer expressions, put a pair of `$$` markers on separate lines, or use a fenced
  code block with the language `math`. The editor shows a preview alongside the source.
  Call `editor.TryInsertBlock("math")` to insert a sample fence in one undo step.
  Choose **LaTeX** in a code block's language picker to convert an existing fence.
  Set `editor.ShowCodePreviews = false` to keep the fence preview only in the viewer.
  Explicitly registered block extensions take precedence over the built-in ones.
- Escape literal dollars with a backslash. Keep examples of math syntax inside code spans.
  The parser treats a number followed by a space and a word as a likely price.
  Use the backtick form for ambiguous expressions such as `` $`2 x`$ ``.

## Rendering and fallback

The renderer uses [CSharpMath.Rendering](https://www.nuget.org/packages/CSharpMath.Rendering/0.5.1)
for a subset of LaTeX. Glyphs follow the current foreground. Expressions that cannot be
typeset retain their source. This includes `\colorbox`, since a single foreground
color would hide the text against the box. Each expression is limited to 2,048 UTF-16 code units,
32 nested groups and 128 command or script markers. Use trusted documents in this preview.

Inline selection and accessibility use source text. Block previews expose the LaTeX
as their accessible name. In a Windows contrast theme, blocks show the original source.
The preview does not provide structured mathematical speech or equation navigation.

## Customize the renderer

Implement `IMarkdownMathRenderer` to supply a different typesetter. In `CreateGeometry`,
read `FontSize` and `IsDisplayStyle` from `MarkdownMathRenderOptions`. Return a fresh
`MarkdownMathGeometry` with the Win2D outline, natural size and baseline in DIPs.
The control disposes the result, which owns the outline. Leave the borrowed device open.
Return a new element from `CreatePreview` for each block. Return null from either method
to retain the source.

[Run the example and Native AOT checks](../README.md)
