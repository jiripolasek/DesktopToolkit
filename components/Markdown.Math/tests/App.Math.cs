// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Controls.Samples;
using Microsoft.Graphics.Canvas;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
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
        MarkdownDocumentSnapshot Parse(string source) => MarkdownDocumentSnapshot.Parse(source, config);
        const string prose = @"Pay $5 and $10. \$x$ or `$y$` or <kbd>$z$</kbd> and $x_i$ or $`a*b_1`$ {{site}}.";
        var snapshot = Parse(prose);
        var spans = snapshot.Blocks[0].Inlines.Where(i => i.Kind == MarkdownInlineKind.Math).ToArray();
        Check(spans.Length == 2 && spans[0].Text == "x_i" && spans[0].GetSourceText() == "$x_i$"
            && spans[1].Text == "a*b_1" && spans[1].GetSourceText() == "$`a*b_1`$"
            && snapshot.Blocks[0].Inlines.Any(i => i.Kind == MarkdownInlineKind.Token),
            "Math swallowed a price, literal dollar, code or inline token.");
        Check(MarkdownDocumentSnapshot.Parse(prose).Blocks[0].Inlines.All(i => i.Kind != MarkdownInlineKind.Math)
            && !new MarkdownEditor().TryInsertBlock("math"), "The default configuration enabled math.");

        foreach (var literal in new[] { "$", "$$", "x$y$", "$7 (USD$)", "$ x$", "$x $", "$x\ny$", "a $$x$$ b", @"$x\$" })
        {
            Check(Parse(literal).Blocks.SelectMany(b => b.Inlines).All(i => i.Kind != MarkdownInlineKind.Math),
                "Unexpected equation in " + literal);
        }

        Check(config.GetCodeLanguages().Count(l => l.Matches("math")) == 1
            && !new MarkdownConfiguration().GetCodeLanguages().Any(l => l.Matches("math")),
            "The math language suggestion did not follow the configured renderer.");
        const string blocks = "$$x=y$$\r\n\r\n$$\r\nz^2\r\n$$\r\n\r\n~~~Math\r\nx\r\n~~~\r\n\r\n~~~mermaid\r\ngraph LR\r\n~~~";
        var doc = Parse(blocks);
        Check(doc.Blocks[0].Inlines.Single().Text == "x=y" && doc.Blocks[1].ExtensionId == "math-display"
            && doc.Blocks[2].ExtensionId == "math" && doc.Blocks[3].ExtensionId == "mermaid" && doc.Text == blocks,
            "Display equations, language matching or another block extension changed.");
        Check(Parse("$$\nunfinished\n\n# Next").Outline.Count == 1, "An open display swallowed a heading.");
        var host = new MarkdownConfiguration
        {
            BlockExtensions = (MarkdownBlockExtension[])[new("host", MarkdownBlockSyntax.CodeFence("math"), _ => null)],
            MathRenderer = renderer,
        };
        Check(MarkdownDocumentSnapshot.Parse("```math\nx\n```", host).Blocks[0].ExtensionId == "host"
            && config.BlockExtensions.Count == 1, "Math overrode explicit registrations.");

        var reserved = new MarkdownConfiguration
        {
            MathRenderer = renderer,
            BlockExtensions = (MarkdownBlockExtension[])[new("math-display", MarkdownBlockSyntax.CodeFence("graph"))]
        };
        Check(MarkdownDocumentSnapshot.Parse("A $x_i$.", reserved).Blocks[0].Inlines.Any(i => i.Kind == MarkdownInlineKind.Math),
            "An explicit display registration disabled inline math.");

        var editor = new MarkdownEditor { Configuration = config };
        foreach (var tag in new[] { "code", "kbd" })
        {
            editor.LoadSource($"<{tag}>$HOME</{tag}> vs <{tag}>foo$</{tag}> then $x$.");
            Check(editor.Session.Document.Text == "$HOME vs foo$ then $x$."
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

        foreach (var formula in new[] { "$`a*b_1`$", "$a*b*c$", @"$x+\$5+y_i$", @"$x \$ \alpha$", @"$$\sqrt{x_1}$$",
                     @"$\begin{pmatrix}a&b\\c&d\end{pmatrix}$", @"$\frac{x_1}{y_2}$" })
        {
            editor.LoadSource("");
            Type(formula);
            Check(editor.Text == formula && editor.Session.Document.Parts[0].HasMath
                && editor.Selection.ActiveSourceOffset == formula.Length, "Typing corrupted " + formula + " into " + editor.Text);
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
            Check(editor.Session.Document.Text == text && !editor.Session.Document.Parts[0].HasMath,
                "A literal dollar changed subsequent prose formatting.");
        }

        foreach (var batch in new[] { "A $x_1$ B $y_2$", @"$x_1$ ", @"$\sqrt{x_i}$ and $x+\$5$." })
        {
            editor.LoadSource("Replace me");
            Check(editor.TrySetSelection(new(editor.Document, 0, editor.Text.Length)), "Could not select the placeholder.");
            editor.Session.Replace(batch, typing: true);
            Check(editor.Text == batch && editor.Session.Document.Parts[0].HasMath, "Batched input changed " + batch + " to " + editor.Text);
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
        var device = CanvasDevice.GetSharedDevice();
        using var braces = renderer.CreateGeometry(device, @"\left\{ x \right.", 16, false, out _, out _);
        Check(braces is not null, "A visible brace was mistaken for a group.");
        foreach (var invalid in new[] { @"\badcommand{", new string('x', 2049), new string('{', 33) + "x" + new string('}', 33),
                     string.Concat(Enumerable.Repeat(@"\alpha ", 129)) })
        {
            using var rejected = renderer.CreateGeometry(device, invalid, 16, false, out _, out _);
            Check(rejected is null, "Invalid or oversized input did not fall back to source.");
        }
    }

    private async Task MathEquations()
    {
        MathSyntax();
        var page = new MarkdownMathExample { Width = 740 };
        this._window.Content = page;
        var editor = (MarkdownEditor)page.FindName("Editor");
        var viewer = (MarkdownViewer)page.FindName("Reader");
        var toggle = (ToggleSwitch)page.FindName("RenderMath");
        var reader = await WaitForReader(viewer);
        var highContrast = new AccessibilitySettings().HighContrast;
        var original = editor.Text;
        var first = original.IndexOf("$P=", StringComparison.Ordinal);

        static Image? Equation(MarkdownEditor surface) => Visuals<Image>(surface).FirstOrDefault(i =>
            AutomationProperties.GetAutomationId(i) == "MarkdownEquation" && i is { IsLoaded: true, Source: WriteableBitmap });
        static bool HasMath(MarkdownEditor surface) =>
            surface.Layout?.Boxes.Any(b => b.Part.HasMath && b.Part.Runs.Any(r =>
                r.Math is not null && b.Layout.GetInlineObject(r.Start) is not null)) == true;

        await WaitFor(() => HasMath(editor) && HasMath(reader) && (Equation(reader) is null) == highContrast,
            () => "The Gallery example did not render math in both controls.");
        Check(Equation(editor) is null && (highContrast || AutomationProperties.GetName(Equation(reader)!).Contains(@"\sqrt")),
            "The example ignored ShowCodePreviews or lost its accessible equation label.");
        toggle.IsOn = false;
        await WaitFor(() => !HasMath(editor) && !HasMath(reader) && Equation(reader) is null,
            () => "Disabling math retained an old preview.");
        Check(editor.Text == original && !editor.TryInsertBlock("math"), "Disabling math changed the source or retained the command.");
        toggle.IsOn = true;
        page.Width = 380;
        await WaitFor(() => HasMath(editor) && HasMath(reader) && (Equation(reader) is null) == highContrast,
            () => "Re-enabling math lost the equation in the narrow example.");

        editor.FocusDocument();
        editor.SetCaretFromSourceOffset(first + 2);
        await WaitFor(() => editor.Layout?.EditingMath?.From == first, () => "The active equation did not reveal its source.");
        Check(reader.Layout!.EditingMath is null && editor.Selection.ActiveSourceOffset == first + 2, "The viewer followed the editor caret.");
        editor.Session.Replace(@"\alpha_i", typing: true);
        Check(editor.Text == original.Insert(first + 2, @"\alpha_i") && editor.Undo() && editor.Text == original,
            "Editing a formula escaped LaTeX or changed its source on undo.");

        foreach (var reverse in new[] { false, true })
        {
            var a = first + 1;
            var b = first + 2;
            Check(editor.TrySetSelection(new(editor.Document, reverse ? b : a, reverse ? a : b))
                && editor.Layout?.EditingMath?.From == first, "Selecting a formula character hid its source.");
            editor.Session.Replace(@"Q_i", typing: true);
            Check(editor.Text == original.Remove(a, b - a).Insert(a, "Q_i") && editor.Undo() && editor.Text == original,
                "Replacing a selection changed the surrounding formula.");
            await WaitFor(() => editor.Layout?.EditingMath?.From == first && editor.Selection.IsBackward == reverse,
                () => "Undo did not reveal the original selection.");
        }

        if (!highContrast)
        {
            viewer.FontSize = 30;
            var wide = string.Concat(Enumerable.Repeat("x+y+z+", 250)) + "1";
            editor.LoadSource("$$\n" + wide + "\n$$");
            await WaitFor(() => Equation(reader) is { } image && AutomationProperties.GetName(image).Trim() == wide,
                () => "Changing the preview size left a display equation blank.");
            viewer.ClearValue(Control.FontSizeProperty);
        }

        editor.LoadSource("~~~math\nx^2\n~~~");
        bool ShowsFence() => (Equation(reader) is null) == highContrast
            && reader.Layout?.Boxes is [{ IsReplacement: var replaced }] && replaced != highContrast;
        await WaitFor(ShowsFence, () => "A valid fence lost its preview or contrast theme fallback.");
        editor.SetCaretFromSourceOffset(8);
        editor.Session.Replace(@"\badcommand", typing: true);
        await WaitFor(() => Equation(reader) is null && reader.Layout?.Boxes is [{ IsReplacement: false }],
            () => "An invalid edit left a stale image or hid the source.");
        Check(editor.Undo(), "Could not undo a math edit.");
        await WaitFor(ShowsFence, () => "Undo did not restore the display.");

        editor.LoadSource("");
        const string paste = "$x$ and $y$";
        editor.Session.Paste(paste, markdown: false, plainText: true);
        Check(editor.Session.Document.Text == paste && !editor.Session.Document.Parts[0].HasMath,
            "Literal paste unexpectedly created math.");
        editor.LoadSource("");
        Check(editor.TryInsertBlock("math") && editor.Document.Blocks.Single().ExtensionId == "math"
            && editor.Undo() && editor.Text == "", "Equation insertion did not undo as one edit.");
    }
}
