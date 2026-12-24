// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Controls.Samples;
using Microsoft.Graphics.Canvas;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.Streams;
using Windows.UI.ViewManagement;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private static void MathSyntax()
    {
        var renderer = new MarkdownMathRenderer();
        var config = new MarkdownConfiguration
        {
            MathRenderer = renderer,
            BlockExtensions = (MarkdownBlockExtension[])[MermaidBlockExtension.Create()],
            InlineTokens = new Dictionary<string, MarkdownInlineToken> { ["site"] = new("South wall") }
        };

        MarkdownDocumentSnapshot Parse(string source)
        {
            return MarkdownDocumentSnapshot.Parse(source, config);
        }

        const string prose = @"Pay $5 and $10. \$x$ or `$y$` or <kbd>$z$</kbd> and $x_i$ or $`a*b_1`$ {{site}}.";
        var snapshot = Parse(prose);
        var spans = snapshot.Blocks[0].Inlines.Where(i => i.Kind == MarkdownInlineKind.Math).ToArray();
        Check(
            spans.Length == 2
            && spans[0].Text == "x_i"
            && spans[0].GetSourceText() == "$x_i$"
            && spans[1].Text == "a*b_1"
            && spans[1].GetSourceText() == "$`a*b_1`$"
            && snapshot.Blocks[0].Inlines.Any(i => i.Kind == MarkdownInlineKind.Token),
            "Math swallowed a price, literal dollar, code or inline token.");
        Check(
            MarkdownDocumentSnapshot.Parse(prose).Blocks[0].Inlines.All(i => i.Kind != MarkdownInlineKind.Math)
            && !new MarkdownEditor().TryInsertBlock("math"), "The default configuration enabled math.");

        foreach (var literal in new[] { "$", "$$", "x$y$", "$7 (USD$)", "$ x$", "$x $", "$x\ny$", "a $$x$$ b", @"$x\$" })
        {
            Check(
                Parse(literal).Blocks.SelectMany(b => b.Inlines).All(i => i.Kind != MarkdownInlineKind.Math),
                "Unexpected equation in " + literal);
        }

        Check(
            config.GetCodeLanguages().Count(l => l.Matches("math")) == 1
            && !new MarkdownConfiguration().GetCodeLanguages().Any(l => l.Matches("math")),
            "The math language suggestion did not follow the configured renderer.");
        const string blocks = "$$x=y$$\r\n\r\n$$\r\nz^2\r\n$$\r\n\r\n~~~Math\r\nx\r\n~~~\r\n\r\n~~~mermaid\r\ngraph LR\r\n~~~";
        var doc = Parse(blocks);
        Check(
            doc.Blocks[0].Inlines.Single().Text == "x=y"
            && doc.Blocks[1].ExtensionId == "math-display"
            && doc.Blocks[2].ExtensionId == "math"
            && doc.Blocks[3].ExtensionId == "mermaid"
            && doc.Text == blocks, "Display equations, language matching or another block extension changed.");
        Check(Parse("$$\nunfinished\n\n# Next").Outline.Count == 1, "An open display swallowed a heading.");
        var host = new MarkdownConfiguration
        {
            BlockExtensions = (MarkdownBlockExtension[])[new("host", MarkdownBlockSyntax.CodeFence("math"), _ => null)],
            MathRenderer = renderer,
        };
        Check(
            MarkdownDocumentSnapshot.Parse("```math\nx\n```", host).Blocks[0].ExtensionId == "host" && config.BlockExtensions.Count == 1,
            "Math overrode explicit registrations.");

        var reserved = new MarkdownConfiguration
        {
            MathRenderer = renderer,
            BlockExtensions = (MarkdownBlockExtension[])[new("math-display", MarkdownBlockSyntax.CodeFence("graph"))]
        };
        Check(
            MarkdownDocumentSnapshot.Parse("A $x_i$.", reserved).Blocks[0].Inlines.Any(i => i.Kind == MarkdownInlineKind.Math),
            "An explicit display registration disabled inline math.");

        var editor = new MarkdownEditor { Configuration = config };
        foreach (var tag in new[] { "code", "kbd" })
        {
            editor.LoadSource($"<{tag}>$HOME</{tag}> vs <{tag}>foo$</{tag}> then $x$.");
            Check(
                editor.Session.Document.Text == "$HOME vs foo$ then $x$."
                && editor.Document.Blocks[0].Inlines.Single(i => i.Kind == MarkdownInlineKind.Math).Text == "x",
                "A dollar crossed an HTML code boundary.");
        }

        foreach (var display in new[] { "  $$x$$", "> $$x$$", "- $$x$$", "B\n  $$x$$" })
        {
            editor.LoadSource(display);
            Check(editor.Session.Document.Parts.Any(p => p.HasMath), "Missed a display line in " + display);
        }

        void Type(string text)
        {
            foreach (var c in text)
            {
                if (c == '\n')
                {
                    editor.Session.BreakText(false);
                }
                else
                {
                    editor.Session.Replace(c.ToString(), typing: true);
                }
            }
        }

        foreach (var source in new[] { "$x+y$", "$`x+y`$", "$$x+y$$", "**$x+y$**", "| A | B |\n| --- | --- |\n| $x+y$ | text |" })
        {
            var at = source.IndexOf("x+y", StringComparison.Ordinal) + 3;
            foreach (var command in new[] { @"\alpha", @"\\", @"\\\beta", @"\$" })
            {
                editor.LoadSource(source);
                editor.SetCaretFromSourceOffset(at);
                for (var i = 0; i < command.Length; i++)
                {
                    Type(command[i].ToString());
                    Check(
                        editor.Text == source.Insert(at, command[..(i + 1)]) && editor.Session.Document.Parts.Any(p => p.HasMath),
                        $"Typing {command} at the end of {source} gave {editor.Text}");
                }

                Check(
                    editor.Undo()
                    && (editor.Text == source || command == @"\$" && editor.Text == source.Insert(at, @"\"))
                    && editor.Session.Document.Parts.Any(p => p.HasMath)
                    && editor.Redo(), "Undo failed for " + command);
                for (var i = command.Length - 1; i >= 0; i--)
                {
                    editor.Session.Delete(false);
                    Check(
                        editor.Text == source.Insert(at, command[..i]) && editor.Session.Document.Parts.Any(p => p.HasMath),
                        $"Deleting {command} damaged {source}: {editor.Text}");
                }
            }
        }

        editor.LoadSource("$`x`$");
        editor.SetCaretFromSourceOffset(3);
        Type(" ");
        Check(editor.Session.Document.Parts.Single().HasMath, "A trailing space closed quoted math.");
        Type("+ y");
        Check(editor.Text == "$`x + y`$" && editor.Session.Document.Parts.Single().HasMath, "A space broke quoted math: " + editor.Text);

        const string webText = "Let $x_1$ be given and keep $foo_bar$";
        var fragment = new MarkdownHtmlPaste(MarkdownContentLimits.ParseHtml("<p>" + webText + "</p>")!.DocumentNode, null);
        editor.LoadSource("");
        Check(
            editor.Session.PasteBrowserMarkup(editor.Session.BrowserMarkup(fragment, config), false)
            && editor.Session.Document.Text == webText
            && !editor.Session.Document.Parts.Single().HasMath, "Browser paste interpreted literal dollars as equations: " + editor.Text);
        Check(editor.Undo() && editor.Text == "", "Browser paste did not undo as one edit.");
        editor.Session.Paste(webText, markdown: true);
        Check(editor.Session.Document.Parts.Single().HasMath && editor.Text == webText, "Explicit Markdown paste lost math.");

        foreach (var markup in new[]
                 {
                     "<img alt='$x_1$'>", "<table><tr><td colspan='2'>$x_1$</td></tr></table>", "<table><tr><td>$x_1$</td></tr></table>"
                 })
        {
            var item = new MarkdownHtmlPaste(MarkdownContentLimits.ParseHtml(markup)!.DocumentNode, null);

            string Convert(MarkdownConfiguration? settings)
            {
                return item.ToMarkdown(
                    MarkdownFeatures.GitHub & ~MarkdownFeatures.PipeTables, settings, MarkdownStyle.Plain, MarkdownCodeFenceStyle.Tilde);
            }

            Check(Convert(config) == @"\$x\_1\$" && Convert(null) == @"$x\_1$", "Incorrect dollar escaping in " + markup);
        }

        foreach (var nested in new[] { "> $$\n> a_1*b*c\n> $$", "- $$\n  a_1*b*c\n  $$", "Note[^1]\n\n[^1]: $$\n    a_1*b*c\n    $$" })
        {
            var copied = MarkdownSyntax.ClipboardHtml(nested, null, configuration: config);
            Check(
                copied.ReplaceLineEndings("\n").Contains("<code>$$\na_1*b*c\n$$\n</code>"),
                "Nested markers leaked into the copied equation: " + copied);
        }

        foreach (var prefix in new[] { "word", "7", "word ", "(" })
        {
            editor.LoadSource("");
            Type(prefix);
            Check(editor.ToggleBold(), "Could not enable bold after " + prefix);
            Type("$x_1$");
            var styled = editor.Session.Document.Parts.Single().Runs.Last();
            Check(
                styled.Style.HasFlag(MarkdownStyle.Bold)
                && styled.Math is not null
                && styled.Text == "$x_1$"
                && editor.Session.Document.Text == prefix + "$x_1$", "Typing a bold equation lost formatting: " + editor.Text);
            Check(
                editor.Undo() && editor.Text == prefix && editor.Redo() && editor.Session.Document.Parts.Single().HasMath,
                "Undo or redo changed the formatted equation: " + editor.Text);
        }

        editor.LoadSource("");
        Type("word");
        Type("$x_1$");
        Check(!editor.Session.Document.Parts.Single().HasMath, "An unformatted word started an equation.");
        editor.LoadSource("word");
        editor.SetCaretFromSourceOffset(editor.Text.Length);
        Check(editor.ToggleBold(), "Could not enable bold for a literal underscore.");
        Type(@"$\alpha_1 + \_$");
        Check(
            editor.Text.Contains(@"$\alpha_1 + \_$") && editor.Session.Document.Parts.Single().HasMath,
            "Formatting rewrote a deliberate LaTeX escape: " + editor.Text);

        foreach (var formula in new[]
                 {
                     "$`a*b_1`$", "$a*b*c$", @"$x+\$5+y_i$", @"$x \$ \alpha$", @"$$\sqrt{x_1}$$",
                     @"$\begin{pmatrix}a&b\\c&d\end{pmatrix}$", @"$\frac{x_1}{y_2}$"
                 })
        {
            editor.LoadSource("");
            Type(formula);
            Check(
                editor.Text == formula && editor.Session.Document.Parts[0].HasMath && editor.Selection.ActiveSourceOffset == formula.Length,
                "Typing corrupted " + formula + " into " + editor.Text);
            if (formula.StartsWith("$$", StringComparison.Ordinal))
            {
                continue;
            }

            editor.LoadSource("A " + formula + " B");
            Check(editor.TrySetSelection(new(editor.Document, 2, 2 + formula.Length)), "Could not select the formula.");
            var copy = editor.Session.Copy();
            Check(copy?.Markdown == formula && copy.Text == formula, "Copy changed " + formula);
            editor.SetCaretFromSourceOffset(editor.Text.Length);
            editor.Session.Paste(" " + copy!.Markdown, markdown: true);
            Check(editor.Text == "A " + formula + " B " + formula, "Pasting changed the copied LaTeX.");
        }

        foreach (var text in new[] { "Use $env:foo or *literal*", "$5.00/each. *Real*", "Cost $5 or _more_" })
        {
            editor.LoadSource("");
            Type(text);
            Check(
                editor.Session.Document.Text == text && !editor.Session.Document.Parts[0].HasMath,
                "A literal dollar changed subsequent prose formatting.");
        }

        foreach (var text in new[] { "$HOME/*:$PATH/*:$X", "$a*b*c$z", "$a_b_c$2", @"$x\_1+y_i$z" })
        {
            editor.LoadSource("");
            Type(text[..^1]);
            Check(editor.Session.Document.Parts.Single().HasMath, "Expected temporary math in " + editor.Text);
            Type(text[^1..]);
            Check(
                editor.Session.Document.Text == text
                && !editor.Session.Document.Parts.Single().HasMath
                && editor.Session.Document.Parts.Single().Runs.All(r => r.Style == MarkdownStyle.Plain),
                "A temporary equation changed literal input: " + editor.Text);
            Check(
                editor.Undo() && editor.Session.Document.Parts.Single().HasMath && editor.Redo() && editor.Session.Document.Text == text,
                "Undo or redo changed " + text);
        }

        editor.LoadSource("");
        Type("$a*b*c$x");
        editor.Session.Delete(false);
        Check(
            editor.Text == "$a*b*c$" && editor.Session.Document.Parts.Single().HasMath,
            "Backspace did not complete the formula again: " + editor.Text);
        Type("z");
        Check(editor.Session.Document.Text == "$a*b*c$z", "Reopening a formula lost the literal asterisks.");

        editor.LoadSource(@"$a\_b*c*d$");
        editor.SetCaretFromSourceOffset(editor.Text.Length);
        Type("z");
        Check(editor.Text == @"$a\_b*c*d$z", "Typing after loaded math rewrote authored markup.");

        foreach (var batch in new[] { "A $x_1$ B $y_2$", @"$x_1$ ", @"$\sqrt{x_i}$ and $x+\$5$." })
        {
            editor.LoadSource("Replace me");
            Check(editor.TrySetSelection(new(editor.Document, 0, editor.Text.Length)), "Could not select the placeholder.");
            editor.Session.Replace(batch, typing: true);
            Check(
                editor.Text == batch && editor.Session.Document.Parts[0].HasMath, "Batched input changed " + batch + " to " + editor.Text);
        }

        editor.LoadSource("$$");
        editor.SetCaretFromSourceOffset(1);
        Type(@"\sqrt{x_i}");
        Check(editor.Text == @"$\sqrt{x_i}$", "Filling an empty pair of delimiters escaped LaTeX.");
        editor.LoadSource("");
        Type(@"\$x_i$");
        Check(!editor.Session.Document.Parts[0].HasMath, "An escaped first dollar started a formula.");
        editor.LoadSource("Replace all");
        editor.Session.Select(0, editor.Session.Document.Text.Length, entireDocument: true);
        editor.Session.Replace(@"\$x_i$", typing: true);
        Check(!editor.Session.Document.Parts[0].HasMath, "Replacing the document ignored a literal dollar.");
        editor.LoadSource("");
        Type(@"$\sqrt{x_1} $");
        editor.SetCaretFromSourceOffset(editor.Text.Length - 1);
        editor.Session.Delete(false);
        Check(editor.Text == @"$\sqrt{x_1}$", "Removing whitespace left prose escapes inside a formula.");
        foreach (var literal in new[] { false, true })
        {
            editor.LoadSource("");
            Type("$");
            editor.Session.Paste(@"\sqrt{x_1}", markdown: false, plainText: literal);
            Type("$");
            Check(editor.Text == @"$\sqrt{x_1}$", "Closing a pasted expression escaped its LaTeX.");
        }

        editor.LoadSource("");
        Type(@"$\sqrt{x_i}z");
        editor.Session.Delete(false);
        Type("$");
        Check(editor.Text == @"$\sqrt{x_i}$", "A correction left prose escapes inside a formula.");
        editor.LoadSource("");
        editor.Session.Paste(@"$x\_i + y", markdown: true);
        Type("$");
        Check(editor.Text == @"$x\_i + y$", "Closing a pasted formula rewrote existing LaTeX.");
        editor.LoadSource("$`x_1`");
        editor.SetCaretFromSourceOffset(editor.Text.Length);
        Type("$");
        Check(editor.Text == "$`x_1`$" && editor.Session.Document.Parts[0].HasMath, "Reclosing a quoted formula edited the code span.");
        editor.LoadSource("");
        Type("$$\n\\frac{x_1}{y}\n$$");
        Check(editor.Document.Blocks.Single().ExtensionContent?.Trim() == @"\frac{x_1}{y}", "Typing a display escaped its LaTeX.");
        editor.LoadSource("***word*** and");
        editor.SetCaretFromSourceOffset(editor.Text.Length);
        Type(" $a_b+c");
        editor.Session.Select(0, 4);
        Check(editor.ClearFormatting(), "Clear Formatting did not remove the two styles.");
        editor.SetCaretFromSourceOffset(editor.Text.Length);
        Type("$");
        Check(editor.Text == "word and $a_b+c$", "Clear Formatting corrupted the pending formula: " + editor.Text);
        Check(
            editor.Undo()
            && editor.Undo()
            && editor.Text == @"***word*** and $a\_b+c"
            && editor.Redo()
            && editor.Redo()
            && editor.Text == "word and $a_b+c$", "Formula history lost the prose escapes.");

        foreach (var source in new[] { "**left** and *right*", "| left | right |\n| --- | --- |" })
        {
            editor.LoadSource(source);
            var last = editor.Session.Document.Parts.Last(p => p.Text.Contains("right"));
            editor.Session.Select(last.End, last.End);
            Type(" $a_b+c");
            var document = editor.Session.Document;
            var first = document.Parts.First(p => p.Text.Contains("left"));
            last = document.Parts.Last(p => p.Text.Contains("right"));
            editor.Session.Select(first.Start + 1, last.Start + last.Text.IndexOf("right", StringComparison.Ordinal) + 1);
            editor.Session.Replace("X", typing: true);
            var end = editor.Text.IndexOf("+c", StringComparison.Ordinal) + 2;
            editor.SetCaretFromSourceOffset(end);
            Type("$");
            Check(editor.Text.Contains("$a_b+c$"), "A selection across markup damaged the pending equation: " + editor.Text);
        }

        const string expression = @"$a*b*c$ and $\begin{matrix}a&b\\c&d\end{matrix}$";
        var html = MarkdownSyntax.ClipboardHtml("**bold** and " + expression, null, configuration: config);
        Check(
            html.Contains("<strong>bold</strong>") && System.Net.WebUtility.HtmlDecode(html).Contains(expression),
            "Clipboard HTML interpreted LaTeX as Markdown: " + html);
        Check(MarkdownSyntax.ClipboardHtml("$a*b*c$", null).Contains("<em>b</em>"), "Clipboard math was enabled by default.");

        editor.LoadSource("$a*b*c$ term");
        Check(
            editor.InsertDefinitionList()
            && editor.Text.Contains("<dt>$a*b*c$ term</dt>")
            && editor.Undo()
            && editor.Text == "$a*b*c$ term", "Definition list conversion changed the equation: " + editor.Text);

        var cells = MarkdownPasteGrid.FromText("$x_1$\t$y$")!;
        editor.LoadSource("");
        Check(
            editor.Session.PasteNewTable(cells)
            && editor.Session.Document.Parts.All(p => !p.HasMath)
            && editor.Session.Document.Text.Contains("$x_1$"), "A new spreadsheet table converted cell text into math.");
        editor.LoadSource("| A | B |\n|---|---|\n| 1 | 2 |");
        var firstCell = editor.Session.Document.Parts.First(p => p.Cell?.Row == 1);
        editor.Session.Select(firstCell.Start, firstCell.Start);
        Check(
            editor.Session.PasteGrid(cells)
            && editor.Session.Document.Parts.All(p => !p.HasMath)
            && editor.Session.Document.Text.Contains("$x_1$"), "Spreadsheet cells became equations in an existing table.");

        var device = CanvasDevice.GetSharedDevice();
        var options = new MarkdownMathRenderOptions { FontSize = 16 };
        using var braces = renderer.CreateGeometry(device, @"\left\{ x \right.", options);
        Check(braces is not null, "A visible brace was mistaken for a group.");
        foreach (var invalid in new[]
                 {
                     @"\badcommand{", @"\colorbox{red}{x}", new string('x', 2049), new string('{', 33) + "x" + new string('}', 33),
                     string.Concat(Enumerable.Repeat(@"\alpha ", 129))
                 })
        {
            using var rejected = renderer.CreateGeometry(device, invalid, options);
            Check(rejected is null, "Invalid or oversized input did not fall back to source.");
        }
    }

    private static void MathTableBarEditing()
    {
        var editor = new MarkdownEditor { Configuration = new() { MathRenderer = new MarkdownMathRenderer() } };
        const string source = "| A | B |\n| --- | --- |\n| $\\|x\\|$ | tail |";
        foreach (var at in new[] { source.IndexOf('\\'), source.LastIndexOf('\\') })
        {
            editor.LoadSource(source);
            var session = editor.Session;
            editor.SetCaretFromSourceOffset(at);
            var start = session.Selection.Active;
            foreach (var forward in new[] { true, false })
            {
                editor.SetCaretFromSourceOffset(forward ? at : at + 2);
                session.Delete(forward);
                Check(
                    editor.Text == source.Remove(at, 2) && session.Document.Parts.Last().Text == "tail",
                    "Deleting a bar split the table row: " + editor.Text);
                Check(editor.Undo() && editor.Text == source, "Undo did not restore the escaped bar.");
            }

            Check(
                session.Step(start, true) == start + 2 && session.Step(start + 2, false) == start,
                "Arrow movement stopped inside an escaped table bar.");
            editor.SetCaretFromSourceOffset(at + 1);
            Check(editor.Selection.ActiveSourceOffset == at, "The caret split an escaped table bar.");
            session.Replace("y", typing: true);
            Check(
                editor.Text == source.Insert(at, "y") && session.Document.Parts.Last().Text == "tail",
                "Typing split the table row: " + editor.Text);
        }

        editor.LoadSource(@"$\|x\|$");
        editor.SetCaretFromSourceOffset(2);
        Check(editor.Selection.ActiveSourceOffset == 2, "A LaTeX command outside a table lost a caret stop.");
    }

    private static async Task MathClipboardAndFormatting()
    {
        var renderer = new MarkdownMathRenderer();
        var editor = new MarkdownEditor { Configuration = new() { MathRenderer = renderer } };

        void Type(string text)
        {
            foreach (var character in text)
            {
                editor.Session.Replace(character.ToString(), typing: true);
            }
        }

        const string grid = "| A | B |\n| --- | --- |\n| $x$ | text |";
        foreach (var (input, expected) in new[] { (@"\|v\|", @"\Vert{}v\Vert{}"), ("|v|", "|v|"), (@"\\|v", @"\\|v") })
        {
            foreach (var paste in new[] { false, true })
            {
                editor.LoadSource(grid);
                editor.SetCaretFromSourceOffset(grid.IndexOf('x') + 1);
                if (paste)
                {
                    Check(await editor.PasteAsync(Browser("<code>" + input + "</code>", input).GetView()), "Paste failed for " + input);
                }
                else
                {
                    Type(input);
                }

                var run = editor.Session.Document.Parts.SelectMany(p => p.Runs).Single(r => r.Math is not null);
                Check(
                    run.Math!.Expression == "x" + expected && run.Text.EndsWith('$') && editor.Session.Document.Parts.Last().Text == "text",
                    "Wrong bars in a cell: " + editor.Text);
                Check(editor.Undo() && editor.Text == grid && editor.Redo(), "Undo failed for table math: " + editor.Text);
            }
        }

        editor.LoadSource(grid.Replace("$x$", "x", StringComparison.Ordinal));
        editor.SetCaretFromSourceOffset(editor.Text.IndexOf('x') + 1);
        Type(@" $\|v\|$");
        var norm = editor.Session.Document.Parts.SelectMany(p => p.Runs).Single(r => r.Math is not null).Math!.Expression;
        var device = CanvasDevice.GetSharedDevice();
        using var actual = renderer.CreateGeometry(device, norm, new() { FontSize = 16 });
        using var reference = renderer.CreateGeometry(device, @"\|v\|", new() { FontSize = 16 });
        Check(
            actual is not null && reference is not null && actual.IntrinsicSize == reference.IntrinsicSize,
            "The typed norm changed size in a table: " + norm);
        Type("z");
        Check(
            editor.Session.Document.Text.Contains(@"$\|v\|$z", StringComparison.Ordinal),
            "An incomplete equation changed literal bars: " + editor.Text);
        const string price = "Costs $";
        var file = await StorageFile.GetFileFromPathAsync(Path.Combine(AppContext.BaseDirectory, "Assets", "StoreLogo.png"));
        var bitmap = new DataPackage();
        bitmap.SetBitmap(RandomAccessStreamReference.CreateFromFile(file));
        var files = new DataPackage();
        files.SetStorageItems(new[] { file });
        editor.Configuration!.ImportImageAsync = (_, _) => Task.FromResult<MarkdownImageSource?>(new("image.png", "Cost"));
        foreach (var (data, expected) in new[]
                 {
                     (bitmap, "![Cost](image.png)"), (files, "![Cost](image.png)"),
                     (Browser("<a href='https://example.com/'>price</a>", "price"), "[price](https://example.com/)"),
                     (Browser("<a href='https://example.com/'>x^2</a>", "x^2"), "[x^2](https://example.com/)"),
                     (Browser("<strong>total</strong>", "total"), "**total**"),
                     (Browser("<table><tr><td>A</td><td>B</td></tr></table>", "A\tB"), "| A | B |"),
                     (new MarkdownClipboard("total", "**total**").Package(null), "**total**")
                 })
        {
            editor.LoadSource("");
            Type(price);
            Check(
                await editor.PasteAsync(data.GetView())
                && editor.Text.StartsWith(price, StringComparison.Ordinal)
                && editor.Text.Contains(expected), "Paste after a currency symbol lost " + expected + ": " + editor.Text);
            Check(editor.Undo() && editor.Text == price, "Undo lost the currency symbol.");
        }

        var letter = new DataPackage();
        letter.SetText("z");
        foreach (var data in new[] { letter, Browser("<span>z</span>", "z"), new MarkdownClipboard("z", "z").Package(null) })
        {
            editor.LoadSource("");
            Type("$a*b*c$");
            Check(
                await editor.PasteAsync(data.GetView())
                && editor.Session.Document.Text == "$a*b*c$z"
                && editor.Session.Document.Parts.Single().Runs.All(r => r.Style == MarkdownStyle.Plain),
                "A pasted letter exposed formatting in literal text: " + editor.Text);
            Check(
                editor.Undo()
                && editor.Text == "$a*b*c$"
                && editor.Session.Document.Parts.Single().HasMath
                && editor.Redo()
                && editor.Session.Document.Text == "$a*b*c$z", "Paste history lost the asterisks.");
        }

        var ordinary = new MarkdownEditor();
        foreach (var prose in new[]
                 {
                     "Set $HOME to ", "Costs $5 ", "Find $PATH in ", "Set $env:TEMP = ", "Copy to $HOME/bin/ ", "Costs $5 / ",
                     "After $x, ", "After $f(x), "
                 })
        {
            foreach (var markup in new[]
                     {
                         @"<code>C:\Users\me</code>", "<code>${HOME}/bin</code>", @"<h2>C:\Docs</h2>", "<ul><li>{name}</li></ul>",
                         "<strong>a^b</strong>"
                     })
            {
                editor.LoadSource(prose);
                ordinary.LoadSource(prose);
                editor.SetCaretFromSourceOffset(prose.Length);
                ordinary.SetCaretFromSourceOffset(prose.Length);
                var data = Browser(markup).GetView();
                Check(
                    await ordinary.PasteAsync(data) && await editor.PasteAsync(data) && editor.Text == ordinary.Text,
                    $"Math changed web formatting after {prose} for {markup}: {editor.Text} vs {ordinary.Text}");
            }
        }

        foreach (var prefix in new[] { "Set $HOME to ", "Costs $5 ", "$y = " })
        {
            foreach (var loaded in new[] { true, false })
            {
                editor.LoadSource(loaded ? prefix : "");
                if (loaded)
                {
                    editor.SetCaretFromSourceOffset(prefix.Length);
                }
                else
                {
                    Type(prefix);
                }

                Check(
                    await editor.PasteAsync(Browser("<code>x_1</code>", "x_1").GetView())
                    && editor.Session.Document.Parts.Single().Runs.Last().Style.HasFlag(MarkdownStyle.Code),
                    "A preceding dollar suppressed inline code: " + editor.Text);
                Check(editor.Undo() && editor.Text == prefix, "Undo lost the text before the code.");
                Check(
                    await editor.PasteAsync(Browser("<pre>one\ntwo</pre>", "one\r\ntwo").GetView())
                    && editor.Session.Document.Parts.Any(p => p.Kind == CanvasParagraphKind.Code && p.Text.Contains("two")),
                    "A preceding dollar suppressed a code block: " + editor.Text);
            }
        }

        foreach (var (prefix, markup, expression) in new[]
                 {
                     ("$", "<code>x_1</code>", "x_1"), ("$y_2 = ", "<span>x_1</span>", "x_1"), ("$y = ", "<i>x^2</i>", "x^2"),
                     ("$y + ", @"<code>\alpha</code>", @"\alpha"), ("$5 / ", @"<code>\alpha</code>", @"\alpha"),
                     ("$f(g(x), ", @"<i>\alpha</i>", @"\alpha"), ("$[x, ", @"<code>\beta</code>", @"\beta"),
                     ("${x, ", @"<em>\gamma</em>", @"\gamma"), ("$", "<b>x_{12}</b>", "x_{12}"),
                     ("$$", @"<section>\alpha</section>", @"\alpha")
                 })
        {
            editor.LoadSource("");
            Type(prefix);
            Check(await editor.PasteAsync(Browser(markup).GetView()), "Could not paste " + expression);
            var close = prefix switch
            {
                "$$" => "$$",
                "$f(g(x), " => ")$",
                "$[x, " => "]$",
                "${x, " => "}$",
                _ => "$"
            };
            Type(close);
            Check(
                editor.Text == prefix + expression + close && editor.Session.Document.Parts.Single().HasMath,
                "Closing math changed the expression: " + editor.Text);
            Check(
                editor.Undo() && editor.Redo() && editor.Text == prefix + expression + close,
                "Redo changed a pasted expression: " + editor.Text);
        }

        foreach (var prose in new[] { @"Escaped \$", "Paid $5 for ", "After $x$ ", "See [link](https://example.com/$x) " })
        {
            editor.LoadSource(prose);
            editor.SetCaretFromSourceOffset(prose.Length);
            Check(
                await editor.PasteAsync(Browser("<code>total</code>", "total").GetView())
                && editor.Session.Document.Parts.Single().Runs.Last().Style.HasFlag(MarkdownStyle.Code),
                "A literal or closed dollar suppressed code formatting: " + editor.Text);
        }

        editor.LoadSource("$x+y$");
        editor.Session.Select(1, 4);
        Check(
            !await editor.PasteAsync(Browser("<pre></pre>", "\r\n").GetView()) && editor.Text == "$x+y$",
            "A newline-only paste deleted the selected equation.");

        const string latex = @"\frac{a_1}{b_2}";
        foreach (var markup in new[]
                 {
                     "<p>" + latex + "</p>", "<code>" + latex + "</code>", "<pre>" + latex + "</pre>", "<em>" + latex + "</em>",
                     "<section>" + latex + "</section>", "<p class='MsoNormal'><i>" + latex + "<o:p></o:p></i></p>"
                 })
        {
            editor.LoadSource("$y+z$");
            editor.SetCaretFromSourceOffset(3);
            Check(
                await editor.PasteAsync(Browser(markup, latex).GetView())
                && editor.Text == "$y+" + latex + "z$"
                && editor.Session.Document.Parts.Single().HasMath, "Browser paste changed LaTeX: " + editor.Text);
            Check(editor.Undo() && editor.Text == "$y+z$", "Equation paste was not a single edit.");

            foreach (var prefix in new[] { "$", "$x = ", "$$" })
            {
                editor.LoadSource("");
                Type(prefix);
                Check(await editor.PasteAsync(Browser(markup, latex).GetView()), "Browser paste failed after " + prefix);
                var close = prefix == "$$" ? "$$" : "$";
                Type(close);
                Check(
                    editor.Text == prefix + latex + close && editor.Session.Document.Parts.Single().HasMath,
                    "Closing a pasted formula left prose escapes: " + editor.Text);
            }
        }

        const string matrix = "\\begin{matrix}\r\na & b \\\\\nc & d\r\\end{matrix}\r\n";
        const string flat = @"\begin{matrix} a & b \\ c & d \end{matrix}";
        foreach (var source in new[] { "$y+z$", "| A | B |\n| --- | --- |\n| $y+z$ | text |" })
        {
            editor.LoadSource(source);
            var at = source.IndexOf("$y+", StringComparison.Ordinal) + 3;
            editor.SetCaretFromSourceOffset(at);
            Check(
                await editor.PasteAsync(Browser("<pre>" + matrix + "</pre>", matrix).GetView())
                && editor.Text == source.Insert(at, flat)
                && editor.Session.Document.Parts.Any(p => p.HasMath), "Multiline LaTeX split an equation: " + editor.Text);
            Check(editor.Undo() && editor.Text == source, "Undo did not restore the equation.");
        }

        foreach (var (pasted, expected) in new[]
                 {
                     ("\\alpha% note\nb", @"\alpha b"), ("\\alpha% first\r\n% second\rz", @"\alpha z"), ("100%", @"100\%"),
                     ("100%\r\n", @"100\%"), (@"12.5\% + 50%", @"12.5\% + 50\%"), ("3% note\n+4", "3+4")
                 })
        {
            editor.LoadSource("$x+y$");
            editor.SetCaretFromSourceOffset(3);
            Check(
                await editor.PasteAsync(Browser("<pre>" + pasted + "</pre>", pasted).GetView()) && editor.Text == "$x+" + expected + "y$",
                "Pasted LaTeX changed: " + editor.Text);
            var expression = editor.Session.Document.Parts.Single().Runs.Single().Math!.Expression;
            using var geometry = renderer.CreateGeometry(CanvasDevice.GetSharedDevice(), expression, new() { FontSize = 16 });
            Check(geometry is not null, "Pasted LaTeX did not render: " + expression);
        }

        const string comments = "\\begin{matrix}% start\r\n10\\% & b \\\\% row\n% skip\r3 & 4% bottom\n\\end{matrix}% done";
        editor.LoadSource("$x+y$");
        editor.SetCaretFromSourceOffset(3);
        Check(
            await editor.PasteAsync(Browser("<pre>" + comments + "</pre>", comments).GetView())
            && editor.Text == @"$x+\begin{matrix}10\% & b \\3 & 4\end{matrix}y$"
            && editor.Session.Document.Parts.Single().HasMath, "A comment hid pasted LaTeX: " + editor.Text);
        var expressionAfterPaste = editor.Session.Document.Parts.Single().Runs.Single().Math!.Expression;
        using var rendered = renderer.CreateGeometry(CanvasDevice.GetSharedDevice(), expressionAfterPaste, new() { FontSize = 16 });
        Check(rendered is not null, "A matrix with comments fell back to source.");
        Check(editor.Undo() && editor.Text == "$x+y$", "Undo lost the text after a comment.");
        editor.Session.Select(1, 4);
        Check(
            !await editor.PasteAsync(Browser("<code>% omit</code>").GetView()) && editor.Text == "$x+y$",
            "A comment-only paste deleted the selected equation.");

        foreach (var style in new[] { MarkdownStyle.Bold, MarkdownStyle.Italic, MarkdownStyle.Strike })
        {
            foreach (var prefix in new[] { "Set $env:TEMP = ", "Costs $5 / " })
            {
                editor.LoadSource("");
                Check(editor.Session.ToggleStyle(style), "Could not set prose formatting.");
                Type(prefix);
                var before = editor.Text;
                const string path = @"C:\Users\me";
                Check(
                    await editor.PasteAsync(Browser("<code>" + path + "</code>", path).GetView())
                    && editor.Session.Document.Text == prefix + path
                    && editor.Session.Document.Parts.Single().Runs.Last().Style.HasFlag(MarkdownStyle.Code),
                    $"Paste lost inline code after {style} prose: {editor.Text}");
                Check(editor.Undo() && editor.Text == before, "Undo lost the styled prefix.");
            }

            foreach (var (prefix, markup, text) in new[]
                     {
                         ("$k = ", "", "x_1"), ("$k = ", "<span>x_1</span>", "x_1"), ("$k = ", @"<i>\sqrt{x_1}</i>", @"\sqrt{x_1}"),
                         ("$max = ", "", "x_1"), ("$max = ", "<span>x_1</span>", "x_1"), ("$f(x, ", "", "x_1"),
                         ("$f(x, ", @"<code>\alpha</code>", @"\alpha")
                     })
            {
                editor.LoadSource("");
                Check(editor.Session.ToggleStyle(style), "Could not set equation formatting.");
                Type(prefix);
                var before = editor.Text;
                var data = new DataPackage();
                data.SetText(text);
                if (markup.Length > 0)
                {
                    data.SetHtmlFormat(HtmlFormatHelper.CreateHtmlFormat(markup));
                }

                Check(await editor.PasteAsync(data.GetView()), "Could not paste into a styled equation.");
                var suffix = prefix.Contains('(') ? ")" : "";
                Type(suffix + "$");
                Check(
                    editor.Session.Document.Parts.Single().Runs is [{ Math: { } math } run]
                    && math.Expression == prefix[1..] + text + suffix
                    && run.Style.HasFlag(style), $"Paste interrupted {style} math: {editor.Text}");
                var after = editor.Text;
                Check(
                    editor.Undo() && editor.Undo() && editor.Text == before && editor.Redo() && editor.Redo() && editor.Text == after,
                    "Styled math paste broke undo or redo.");
            }
        }

        foreach (var ending in new[] { "\r\n", "\n\n", "\r" })
        {
            editor.LoadSource("$y+z$");
            editor.SetCaretFromSourceOffset(3);
            var code = Browser("<pre><code>" + latex + "</code></pre>", latex + ending);
            Check(
                await editor.PasteAsync(code.GetView()) && editor.Text == "$y+" + latex + "z$",
                "A trailing line break split the equation: " + editor.Text);
        }

        foreach (var style in new[] { MarkdownStyle.Bold, MarkdownStyle.Italic })
        {
            foreach (var edit in new[] { "delete", "move", "wrap" })
            {
                editor.LoadSource("");
                if (edit != "wrap")
                {
                    Check(editor.Session.ToggleStyle(style), "Could not set typing format.");
                }

                Type("$x_1");
                if (edit == "delete")
                {
                    Type("2");
                    editor.Session.Delete(false);
                }
                else
                {
                    editor.Session.Select(0, edit == "wrap" ? 4 : 0);
                    if (edit == "wrap")
                    {
                        Check(editor.Session.ToggleStyle(style), "Could not format the unfinished equation.");
                    }

                    editor.Session.Select(4, 4);
                }

                Type("$");
                var run = editor.Session.Document.Parts.Single().Runs.Single();
                Check(run.Math?.Expression == "x_1" && run.Style.HasFlag(style), $"A {style} {edit} left an extra escape: {editor.Text}");
                Check(editor.Undo() && editor.Redo() && editor.Text.Contains("$x_1$"), "Redo changed formatted math.");
            }
        }

        foreach (var text in new[] { "$x_1$", "$x$" })
        {
            foreach (var clear in new[] { false, true })
            {
                editor.LoadSource("`" + text + "`");
                editor.Session.Select(0, text.Length);
                Check(
                    (clear ? editor.ClearFormatting() : editor.ToggleInlineCode())
                    && editor.Session.Document.Text == text
                    && !editor.Session.Document.Parts.Single().HasMath
                    && !editor.Text.Contains('`'), "Removing code changed literal dollars: " + editor.Text);
            }

            var limited = new MarkdownEditor
            {
                Configuration = new()
                {
                    MathRenderer = renderer,
                    FormattingPolicy = new(MarkdownTextFormat.All & ~MarkdownTextFormat.InlineCode, MarkdownBlockFormatOptions.All)
                }
            };
            limited.Session.Paste("`" + text + "`", markdown: true);
            Check(
                limited.Session.Document.Text == text && !limited.Session.Document.Parts.Single().HasMath && !limited.Text.Contains('`'),
                "The formatting policy created math: " + limited.Text);
        }

        editor.LoadSource(@"word$x\_1$");
        editor.Session.Select(4, 9);
        Check(
            editor.ToggleBold()
            && editor.Session.Document.Text == "word$x_1$"
            && editor.Session.Document.Parts.Single().Runs.Last().Style.HasFlag(MarkdownStyle.Bold),
            "Could not bold loaded text beside a word: " + editor.Text);
        editor.LoadSource("word<strong>$a*b*c$</strong>");
        editor.Session.Select(4, 11);
        Check(
            editor.ToggleBold()
            && editor.Session.Document.Text == "word$a*b*c$"
            && editor.Session.Document.Parts.Single().Runs.Last() is { Math: not null } formula
            && !formula.Style.HasFlag(MarkdownStyle.Bold), "Removing bold broke the math boundary: " + editor.Text);

        foreach (var equation in new[] { "$x$", "$a*b*c$" })
        {
            foreach (var (left, lead, tail, right) in new[] { ("word", "", " tail", ""), ("", "lead ", "", "word") })
            {
                var source = left + "<strong>" + lead + equation + tail + "</strong>" + right;
                foreach (var entire in new[] { false, true })
                {
                    editor.LoadSource(source);
                    var start = left.Length + lead.Length;
                    editor.Session.Select(entire ? left.Length : start, start + equation.Length + (entire ? tail.Length : 0));
                    Check(
                        editor.ToggleBold() && editor.Session.Document.Text == left + lead + equation + tail + right,
                        "Removing bold changed the text: " + editor.Text);
                    var runs = editor.Session.Document.Parts.Single().Runs;
                    Check(
                        runs.SingleOrDefault(r => r.Math is not null) is { } unstyled
                        && !unstyled.Style.HasFlag(MarkdownStyle.Bold)
                        && runs.Any(r => r.Style.HasFlag(MarkdownStyle.Bold)) == !entire,
                        "Removing bold changed the equation or its neighbors: " + editor.Text);
                    Check(editor.Undo() && editor.Text == source, "Undo did not restore the formatted equation.");
                }
            }
        }
    }

    private async Task MathLayout()
    {
        var view = new MarkdownEditor
        {
            Width = 480,
            Height = 500,
            FontSize = 16,
            Configuration = new()
            {
                MathRenderer = new MarkdownMathRenderer(), LinkStyle = new() { HoverForeground = Microsoft.UI.Colors.OrangeRed }
            }
        };
        this._window.Content = view;
        await WaitFor(() => view.IsLoaded && view.Layout is not null, () => "The math editor did not load.");
        view.FocusDocument();

        async Task Load(string source)
        {
            view.LoadSource(source);
            view.SetCaretFromSourceOffset(0);
            await WaitFor(
                () => view.Layout is { EditingMath: null, Boxes.Count: > 0 } layout
                      && layout.Boxes[0].Part == view.Session.Document.Parts[0]
                      && layout.Boxes.Any(b => b.Part.HasMath), () => "No math layout for " + source);
        }

        foreach (var resource in new[] { "", "BodyLineHeight", "LineSpacingScale" })
        {
            view.RenderResources = resource.Length == 0 ? null : new ResourceDictionary { [resource] = 1.5d };
            var prefix = resource.Length == 0 ? "> " : "";
            var lines = string.Join("  \n", Enumerable.Range(1, 8).Select(i => prefix + (i == 4 ? "A $x$ value" : "Line " + i)));
            await Load(lines + "\n\nAfter");
            var top = view.Layout!.Boxes.Last().Bounds.Top;
            var line = view.Layout.Boxes[0].Layout.GetLineMetrics()[0];
            view.SetCaretFromSourceOffset(lines.IndexOf('$') + 1);
            await WaitFor(() => view.Layout?.EditingMath is not null, () => "The source did not open.");
            var editedTop = view.Layout!.Boxes.Last().Bounds.Top;
            Check(Math.Abs(editedTop - top) < .5, $"Editing a short equation shifted {resource} from {top} to {editedTop}.");
            if (resource.Length == 0)
            {
                await Load(lines.Replace("$x$", @"$\frac{\frac{a}{b}}{\frac{c}{d}}$"));
                var metrics = view.Layout!.Boxes[0].Layout.GetLineMetrics();
                Check(
                    metrics.Length == 8
                    && metrics[3].Height > line.Height
                    && metrics.Where((_, i) => i != 3).All(m => Math.Abs(m.Height - line.Height) < .5
                                                                && Math.Abs(m.Baseline - line.Baseline) < .5),
                    "A tall fraction changed the spacing of other lines.");
            }
        }

        view.RenderResources = null;
        await Load("| A | B |" + "\n| --- | --- |\n" + @"| $\frac{1}{2}$ | A long sentence that needs room in the second column. |");
        var cell = view.Session.Document.Parts.Single(p => p.HasMath);
        var width = view.Layout!.CellBounds(cell).Width;
        Check(width < 90, $"The narrow fraction took {width} DIPs of the table.");
        view.SetCaretFromSourceOffset(view.Text.IndexOf('$') + 1);
        await WaitFor(() => view.Layout?.EditingMath is not null, () => "The table equation did not open.");
        Check(Math.Abs(view.Layout!.CellBounds(cell).Width - width) < .5, "Editing a formula resized its column.");

        const string expression = "$x+x+x$";
        await Load("First " + expression + " <sup>" + expression + "</sup> <sub>" + expression + "</sub>");
        var box = view.Layout!.Boxes.Single();
        var runs = box.Part.Runs.Where(r => r.Math is not null).ToArray();
        var sizes = runs.Select(r => box.Layout.GetInlineObject(r.Start).Size.Width).ToArray();
        Check(
            sizes.Length == 3 && sizes[1] < sizes[0] * .85 && Math.Abs(sizes[1] - sizes[2]) < .5 && box.Scripts is { Count: 3 },
            "Equation scripts did not use the surrounding scale and baseline.");

        foreach (var markup in new[] { "[" + expression + "](https://e.com)", "<u>" + expression + "</u>", "~~" + expression + "~~" })
        {
            await Load("Look " + markup + " here");
            var layout = view.Layout!;
            box = layout.Boxes.Single();
            var run = box.Part.Runs.Single(r => r.Math is not null);
            var bounds = box.Layout.GetCharacterRegions(run.Start, run.Text.Length)[0].LayoutBounds;
            using var pixels = RenderLinkSample(view, _ => null);
            var left = (int)Math.Ceiling(box.Origin.X + bounds.Left + 2);
            var top = (int)Math.Ceiling(box.Origin.Y + bounds.Top);
            var columns = (int)Math.Floor(box.Origin.X + bounds.Right - 2) - left;
            var height = (int)Math.Floor(box.Origin.Y + bounds.Bottom) - top;
            var colors = pixels.GetPixelColors(left, top, columns, height);
            var baseline = box.Origin.Y + bounds.Top + box.Layout.GetLineMetrics()[0].Baseline;
            var stroke = Enumerable.Range(0, height).Where(y => Enumerable.Range(0, columns).All(x => colors[y * columns + x].A > 64))
                .ToArray();
            var strike = run.Style.HasFlag(MarkdownStyle.Strike);
            Check(stroke.Any(y => strike ? y + top < baseline : y + top >= baseline), "Missing equation decoration in " + markup);
            if (run.Style.HasFlag(MarkdownStyle.LinkLabel))
            {
                Check(colors.Take(columns * (int)(baseline - top)).Contains(layout.Ink.Link), "The equation did not use the link color.");
                if (!layout.Ink.IsHighContrast)
                {
                    var hover = new MarkdownCanvasLayout.LinkHover(box.Part, box.Part.Markup.Single(m => m.Address is not null));
                    using var hovered = RenderLinkSample(view, _ => null, hover: hover);
                    Check(
                        hovered.GetPixelColors(left, top, columns, (int)(baseline - top)).Contains(Microsoft.UI.Colors.OrangeRed),
                        "The equation did not use the hover color.");
                }

                using var selected = RenderLinkSample(view, _ => null, new(run.Start, run.Start + run.Text.Length));
                Check(
                    selected.GetPixelColors(left, top, columns, (int)(baseline - top)).Contains(layout.Ink.SelectedText),
                    "The equation did not use the selected text color.");
            }
        }
    }

    private async Task MathEquations()
    {
        MathSyntax();
        MathTableBarEditing();
        await MathClipboardAndFormatting();
        await this.MathLayout();
        var page = new MarkdownMathExample { Width = 740 };
        var editor = (MarkdownEditor)page.FindName("Editor");
        var toggle = (ToggleSwitch)page.FindName("RenderMath");
        var insert = (Button)page.FindName("Insert");

        // Exercise the viewer separately with the same snapshots as the editor.
        var viewer = new MarkdownViewer { Height = 310, Configuration = editor.Configuration, Document = editor.Document };
        editor.DocumentChanged += (_, _) => viewer.Document = editor.Document;
        this._window.Content = new StackPanel { Children = { page, page.TakeSampleControls(), viewer } };
        var reader = await WaitForReader(viewer);
        var highContrast = new AccessibilitySettings().HighContrast;
        var original = editor.Text;
        var first = original.IndexOf("$P=", StringComparison.Ordinal);

        static Image? Equation(MarkdownEditor surface)
        {
            return Visuals<Image>(surface).FirstOrDefault(i =>
                AutomationProperties.GetAutomationId(i) == "MarkdownEquation" && i is { IsLoaded: true, Source: WriteableBitmap });
        }

        static bool HasMath(MarkdownEditor surface)
        {
            return surface.Layout?.Boxes.Any(b =>
                       b.Part.HasMath && b.Part.Runs.Any(r => r.Math is not null && b.Layout.GetInlineObject(r.Start) is not null))
                   == true;
        }

        bool Rendered(MarkdownEditor surface) => HasMath(surface) && (Equation(surface) is null) == highContrast;

        await WaitFor(() => Rendered(editor) && Rendered(reader), () => "The editor or viewer did not render the sample equations.");
        var background = editor.Layout!.Ink.CodeBackground;
        Check(
            editor.RenderResources is FluentMarkdownResources
            && (highContrast || background.R == background.G && background.G == background.B),
            $"The Gallery math block did not use a neutral Fluent background: {background}.");
        Check(
            highContrast || AutomationProperties.GetName(Equation(reader)!).Contains(@"\sqrt"),
            "The equation lost its accessible label.");
        editor.ShowCodePreviews = false;
        await WaitFor(() => Equation(editor) is null, () => "ShowCodePreviews did not hide the editor's fence preview.");
        editor.ShowCodePreviews = true;
        toggle.IsOn = false;
        await WaitFor(
            () => !HasMath(editor) && !HasMath(reader) && Equation(reader) is null && !insert.IsEnabled,
            () => "Disabling math retained an old preview or left insertion enabled.");
        Check(editor.Text == original && !editor.TryInsertBlock("math"), "Disabling math changed the source or retained the command.");
        toggle.IsOn = true;
        page.Width = 380;
        await WaitFor(
            () => Rendered(editor) && Rendered(reader) && insert.IsEnabled,
            () => "Re-enabling math lost the equation in the narrow example.");

        editor.FocusDocument();
        editor.SetCaretFromSourceOffset(first + 2);
        await WaitFor(() => editor.Layout?.EditingMath?.From == first, () => "The active equation did not reveal its source.");
        Check(
            reader.Layout!.EditingMath is null && editor.Selection.ActiveSourceOffset == first + 2,
            "The viewer followed the editor caret.");
        editor.Session.Replace(@"\alpha_i", typing: true);
        Check(
            editor.Text == original.Insert(first + 2, @"\alpha_i") && editor.Undo() && editor.Text == original,
            "Editing a formula escaped LaTeX or changed its source on undo.");

        foreach (var reverse in new[] { false, true })
        {
            var a = first + 1;
            var b = first + 2;
            Check(
                editor.TrySetSelection(new(editor.Document, reverse ? b : a, reverse ? a : b)) && editor.Layout?.EditingMath?.From == first,
                "Selecting a formula character hid its source.");
            editor.Session.Replace(@"Q_i", typing: true);
            Check(
                editor.Text == original.Remove(a, b - a).Insert(a, "Q_i") && editor.Undo() && editor.Text == original,
                "Replacing a selection changed the surrounding formula.");
            await WaitFor(
                () => editor.Layout?.EditingMath?.From == first && editor.Selection.IsBackward == reverse,
                () => "Undo did not reveal the original selection.");
        }

        if (!highContrast)
        {
            viewer.FontSize = 30;
            var wide = string.Concat(Enumerable.Repeat("x+y+z+", 250)) + "1";
            editor.LoadSource("$$\n" + wide + "\n$$");
            await WaitFor(
                () => Equation(reader) is { } image && AutomationProperties.GetName(image).Trim() == wide,
                () => "Changing the preview size left a display equation blank.");
            viewer.ClearValue(Control.FontSizeProperty);
        }

        const string displaySource = "**Before**\n\n$$\n\\begin{matrix}a&b\\\\c&d\\end{matrix}\n$$\n\n*After*";
        editor.LoadSource(displaySource);
        editor.Session.Select(0, editor.Session.Document.Text.Length, entireDocument: true);
        var data = editor.Session.Copy()!.Package(null, configuration: editor.Configuration).GetView();
        var copied = System.Net.WebUtility.HtmlDecode(await data.GetHtmlFormatAsync());
        Check(
            copied.Contains("<strong>Before</strong>")
            && copied.Contains("<em>After</em>")
            && copied.Contains(@"\begin{matrix}a&b\\c&d\end{matrix}"), "Clipboard HTML changed a display matrix: " + copied);

        editor.LoadSource("~~~math\n\\colorbox{red}{x}\n~~~");
        await WaitFor(
            () => Equation(reader) is null && reader.Layout?.Boxes is [{ IsReplacement: false }],
            () => "A background fill hid the source behind a monochrome block.");
        editor.LoadSource("~~~math\nx^2\n~~~");

        bool ShowsFence()
        {
            return (Equation(reader) is null) == highContrast
                   && reader.Layout?.Boxes is [{ IsReplacement: var replaced }]
                   && replaced != highContrast;
        }

        await WaitFor(ShowsFence, () => "A valid fence lost its preview or contrast theme fallback.");
        editor.SetCaretFromSourceOffset(8);
        editor.Session.Replace(@"\badcommand", typing: true);
        await WaitFor(
            () => Equation(reader) is null && reader.Layout?.Boxes is [{ IsReplacement: false }],
            () => "An invalid edit left a stale image or hid the source.");
        Check(editor.Undo(), "Could not undo a math edit.");
        await WaitFor(ShowsFence, () => "Undo did not restore the display.");

        editor.LoadSource("");
        const string paste = "$x$ and $y$";
        editor.Session.Paste(paste, markdown: false, plainText: true);
        Check(
            editor.Session.Document.Text == paste && !editor.Session.Document.Parts[0].HasMath, "Literal paste unexpectedly created math.");
        editor.LoadSource("");
        Invoke(insert);
        await WaitFor(
            () => editor.Document.Blocks is [{ ExtensionId: "math" }],
            () => "The sidebar did not insert a single equation.");
        Check(editor.Undo() && editor.Text == "", "Equation insertion did not undo as one edit.");

        if (!highContrast)
        {
            var block = MarkdownDocumentSnapshot.Parse("~~~math\nx^2\n~~~", editor.Configuration!).Blocks.Single();
            var element = block.CreatePreview(editor: false) ?? throw new InvalidOperationException("Could not create a math preview.");
            var image = Visuals<Image>(element).Single();
            var initial = image.Source;
            var left = new Grid();
            var right = new Grid();
            var panel = new Grid { Children = { left, right } };
            this._window.Content = panel;
            await WaitFor(() => panel.IsLoaded, () => "The preview host did not load.");
            left.Children.Add(element);
            left.Children.Remove(element);
            right.Children.Add(element);
            await WaitFor(
                () => element.IsLoaded && image.Source is not null && image.Source != initial,
                () => "The preview did not refresh after moving before its first load.");
            var moved = image.Source;
            right.Children.Remove(element);
            await WaitFor(() => !element.IsLoaded, () => "The preview did not detach.");
            left.Children.Add(element);
            await WaitFor(
                () => element.IsLoaded && image.Source is not null && image.Source != moved,
                () => "The preview did not refresh after reattachment.");
            left.Children.Remove(element);
        }
    }
}
