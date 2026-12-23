// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using Windows.UI.Text;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private const string NotationSample = "# Field notation\n\nWater is H<sub>2</sub>O. Plot area is recorded in m<sup>2</sup>.\n\n"
                                          + "Use x<sub>min</sub> and x<sup>n+1</sup> in calculations. <ins>Record the units</ins>.\n\n"
                                          + "| Quantity | Notation |\n| --- | --- |\n| Carbon dioxide | CO<sub>2</sub> |\n| Area | cm<sup>2</sup> |";

    private const string EmojiReadme
        = "## \u2728 What's new?\n\nTo see what's new, check out the [release notes](https://github.com/microsoft/PowerToys/releases/).\n\n"
          + "## \U0001F6E3\uFE0F Roadmap\n\nFor [v0.103](https://github.com/microsoft/PowerToys/milestone/47), we're working on a new Awake flyout, "
          + "improving Screen Ruler, and continuing to modernize more utilities with WinUI 3.\n\n"
          + "## \u2764\uFE0F PowerToys Community\n\nThe PowerToys team is extremely grateful to have the [support of an amazing active community](COMMUNITY.md).";

    private async Task CanvasInlineFormatting(MarkdownEditor view)
    {
        CanvasSystemEmoji(view);
        var session = view.Session;

        void Select(string text, bool reverse = false)
        {
            var at = session.Document.Text.IndexOf(text, StringComparison.Ordinal);
            Check(at >= 0, "Missing visible text: " + text);
            session.Select(reverse ? at + text.Length : at, reverse ? at : at + text.Length);
        }

        CanvasTextRun RunFor(string value)
        {
            return session.Document.Parts.SelectMany(p => p.Runs).Single(r => r.Text == value);
        }

        bool Style(string text, MarkdownStyle style)
        {
            return RunFor(text).Style.HasFlag(style);
        }

        const MarkdownStyle sup = MarkdownStyle.Superscript, sub = MarkdownStyle.Subscript, underline = MarkdownStyle.Underline;
        const string mixed = "A<SUP class='note'>[**rise**](https://example.org)</SUP> H<sub>2</sub>O <ins>added</ins>\n\n"
                             + "| Formula | Code |\n| --- | --- |\n| x<sub>low</sub> | `<sup>raw</sup>` |\n\n"
                             + "<dl><dt>Term</dt><dd><sup>a<sub>b</sub>c</sup></dd></dl>";
        view.Text = mixed;
        Check(
            Style("rise", sup | MarkdownStyle.Bold | MarkdownStyle.LinkLabel)
            && Style("2", sub)
            && Style("added", underline)
            && Style("low", sub)
            && Style("<sup>raw</sup>", MarkdownStyle.Code)
            && !Style("<sup>raw</sup>", sup)
            && Style("a", sup)
            && Style("b", sub)
            && !Style("b", sup)
            && Style("c", sup), "Nested HTML, a table, or inline code lost its style.");
        Select("rise");
        Check(
            session.Copy() is { Text: "rise" } copy && copy.Markdown.StartsWith("<SUP class='note'>", StringComparison.Ordinal),
            "Copy lost the styled link or exposed tags as plain text.");
        Select("is");
        var fragment = session.Copy()!;
        Check(
            fragment is { Text: "is", Markdown: "<SUP class='note'>is</SUP>" },
            "Partial copy lost the script or included unselected text.");
        var html = MarkdownSyntax.ClipboardHtml(fragment.Markdown + " `<sup>code</sup>`", null);
        Check(
            html.Contains("<sup>is</sup>", StringComparison.Ordinal)
            && html.Contains("&lt;sup&gt;code&lt;/sup&gt;", StringComparison.Ordinal)
            && !html.Contains("class=", StringComparison.Ordinal),
            "The public clipboard HTML lost the script or interpreted literal code: " + html);
        var automation = (MarkdownCanvasAutomationPeer)FrameworkElementAutomationPeer.CreatePeerForElement(view);
        Check(Equals(automation.GetSelection()[0].GetAttributeValue(40017), true), "The text range did not expose superscript.");
        view.Text = "CO2";
        Select("2", true);
        var before = session.Selection;
        var menu = view.CreateInlineFormattingFlyout();
        menu.ShowAt(view);
        await WaitFor(() => menu.IsOpen, () => "Formatting menu did not open.");
        var item = menu.Items.OfType<ToggleMenuFlyoutItem>().Single(i => AutomationProperties.GetAutomationId(i) == "Subscript");
        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(item);
        ((IToggleProvider)peer.GetPattern(PatternInterface.Toggle)).Toggle();
        menu.Hide();
        await WaitFor(() => view.Text == "CO<sub>2</sub>", () => "The subscript menu command did not format the chemical formula.");
        Check(session.Selection == before && Style("2", sub), "Selection direction changed after formatting.");
        view.ToggleSuperscript();
        Check(view.Text == "CO<sup>2</sup>" && Style("2", sup), "Switching scripts left overlapping tags.");
        view.Undo();
        Check(view.Text == "CO<sub>2</sub>" && session.Selection == before, "Undo lost the selected subscript.");
        view.ToggleSubscript();
        Check(view.Text == "CO2", "Toggling off left markup.");
        view.Text = "x<SuP class='note'>abc</SuP> [guide](https://example.org)";
        Select("b");
        view.ToggleSubscript();
        Check(
            session.Document.Text == "xabc guide" && Style("a", sup) && Style("b", sub) && Style("c", sup),
            "Switching part of a script changed its neighbors.");
        view.Undo();
        Check(view.Text.StartsWith("x<SuP class='note'>abc</SuP>"), "Undo changed the imported tag spelling.");
        Select("guide");
        Check(
            view.HandleKey(VirtualKey.U, true, false) && view.Text.EndsWith("[<ins>guide</ins>](https://example.org)"),
            "Underlining a link changed its destination.");
        view.Text = "<table><tr><td>H2O</td></tr></table>";
        Select("2");
        view.ToggleSubscript();
        Check(view.Text == "<table><tr><td>H<sub>2</sub>O</td></tr></table>", "The inline table editor changed cell boundaries.");
        view.Text = "Before `alpha` after";
        Select("lph");
        view.ToggleSuperscript();
        Check(
            session.Document.Text == "Before alpha after" && Style("lph", sup | MarkdownStyle.Code),
            "Formatting inside inline code exposed the tags.");
        Console.WriteLine("PASS CanvasScriptFormattingCommandsAndSource");

        view.Text = "Open [editor](guide.md) now";
        Select("editor", true);
        var codeSelection = session.Selection;
        Check(
            view.HandleKey(VirtualKey.E, true, false)
            && view.Text == "Open [`editor`](guide.md) now"
            && view.Formatting.ActiveFormats.HasFlag(MarkdownTextFormat.InlineCode)
            && session.Selection == codeSelection, "Ctrl+E lost the link, selection direction, or code state.");
        Select("dit");
        Check(session.Copy() is { Text: "dit", Markdown: "`dit`" }, "Partial code copy lost the literal text or code format.");
        view.ToggleInlineCode();
        Check(view.Text == "Open [`e`dit`or`](guide.md) now", "Partial code removal changed the rest of the link.");
        view.ToggleInlineCode();
        Check(view.Text == "Open [`editor`](guide.md) now", "Extending code did not join adjacent spans.");
        view.Undo();
        Check(view.Text == "Open [`e`dit`or`](guide.md) now", "Undo did not restore both code spans.");
        view.Text = @"Try \`a\*b\` here";
        Select("`a*b`");
        view.ToggleInlineCode();
        Check(view.Text == "Try `` `a*b` `` here" && Style("`a*b`", MarkdownStyle.Code), "Literal backticks or asterisks changed.");
        view.Text = "";
        session.Select(0, 0);
        view.ToggleInlineCode();
        session.Replace("-", typing: true);
        session.Replace(" `*x* | ", typing: true);
        Check(
            session.Document.Text == "- `*x* | "
            && view.Formatting.ActiveFormats.HasFlag(MarkdownTextFormat.InlineCode)
            && session.Document.Parts.Single().Kind == CanvasParagraphKind.Paragraph,
            "Typing code interpreted a list marker or punctuation.");
        view.HandleKey(VirtualKey.E, true, false);
        session.Replace("done", typing: true);
        Check(
            session.Document.Text == "- `*x* | done"
            && !view.Formatting.ActiveFormats.HasFlag(MarkdownTextFormat.InlineCode)
            && view.Text.EndsWith("``done", StringComparison.Ordinal), "Turning off code did not resume ordinary typing.");
        view.Text = "A `xy` B";
        session.Select(3, 3);
        session.Replace("`*_\\", typing: true);
        Check(session.Document.Text == "A x`*_\\y B" && Style("x`*_\\y", MarkdownStyle.Code), "Editing literal code injected escapes.");
        view.Text = "Run: ";
        session.Select(5, 5);
        view.ToggleInlineCode();
        var pasted = new Windows.ApplicationModel.DataTransfer.DataPackage();
        pasted.SetText(" a\nb ");
        pasted.SetData(MarkdownClipboard.MarkdownFormat, "**a**\nb");
        await view.PasteAsync(pasted.GetView());
        Check(
            view.Text == "Run: `  a b  `" && Style(" a b ", MarkdownStyle.Code),
            "Pasting into code lost spaces or inserted clipboard markup.");
        view.Undo();
        Check(view.Text == "Run: ", "Undo did not remove the pasted code in one step.");
        view.Text = "Run `abcd`";
        Select("ab");
        Check(
            session.MoveSelection(session.Document.Text.Length, trailing: true, copy: false)
            && view.Text == "Run `cdab`"
            && session.Copy() is { Text: "ab", Markdown: "`ab`" },
            "Dragging within a code span moved the wrong text or introduced delimiters.");
        view.Text = "| Expression | Kind |\n| --- | --- |\n| a\\|b | mask |";
        Select("a|b");
        view.ToggleInlineCode();
        Check(
            view.Text.Contains("| `a\\|b` | mask |", StringComparison.Ordinal) && session.Document.Parts.Count == 4,
            "A pipe in code split the table cell.");
        Select("|");
        Check(session.Copy() is { Text: "|", Markdown: "`|`" }, "Copy leaked the pipe table's structural escape.");
        view.ToggleInlineCode();
        Check(view.Text.Contains("| `a`\\|`b` |", StringComparison.Ordinal), "Unformatting the table pipe changed its neighbors.");
        view.Text = "<table><tr><td>H2O</td></tr></table>";
        Select("H2O");
        view.ToggleInlineCode();
        Check(view.Text == "<table><tr><td><code>H2O</code></td></tr></table>", "The HTML table did not use native code markup.");
        view.ToggleInlineCode();
        Check(view.Text == "<table><tr><td>H2O</td></tr></table>", "Inline code could not be removed from an HTML table.");
        view.IsReadOnly = true;
        Check(
            !view.HandleKey(VirtualKey.E, true, false) && !view.Formatting.AvailableFormats.HasFlag(MarkdownTextFormat.InlineCode),
            "The shortcut was available in read-only mode.");
        view.IsReadOnly = false;
        view.Text = "<img src='ms-appx:///Assets/StoreLogo.png' width='64' height='64'> Use `count`.";
        var imageLine = view.Layout!.Boxes.Single();
        Check(
            imageLine.InlineCode is [var codeInk]
            && codeInk.Height < 32
            && codeInk.Top > imageLine.Layout.GetLineMetrics()[0].Baseline - 32,
            "The inline code background grew to the adjacent image's height.");
        view.Text = "~~~cs\nvalue\n~~~";
        Select("value");
        Check(
            !view.HandleKey(VirtualKey.E, true, false) && !view.Formatting.AvailableFormats.HasFlag(MarkdownTextFormat.InlineCode),
            "An inline format was offered inside a fenced code block.");
        Console.WriteLine("PASS CanvasInlineCodeEditingAndClipboard");

        var viewer = new MarkdownViewer { Width = 500 };
        this._window.Content = viewer;
        await WaitFor(() => viewer.IsLoaded, () => "Notation viewer did not load.");
        viewer.ApplyTemplate();
        var reader = await WaitForReader(viewer);
        foreach (var sample in new[]
                 {
                     "x<sup>n+1</sup> + H<sub>min</sub>O, <ins>units</ins>",
                     "<p>x<sup>n+1</sup> + H<sub>min</sub>O, <ins>units</ins></p>"
                 })
        {
            viewer.Text = sample;
            await WaitForReader(viewer);
            var box = reader.Layout!.Boxes.Single();
            var subscript = box.Part.Text.IndexOf("min", StringComparison.Ordinal);
            Check(
                box.Scripts is { } scripts
                && scripts.Any(s => s.Offset < 0)
                && scripts.Any(s => s.Offset > 0)
                && box.Layout.GetFontSize(subscript) < viewer.FontSize
                && box.Part.Runs.Any(r => r.Style.HasFlag(MarkdownStyle.Underline)), "Script baselines, scaling, or underline were lost.");
            reader.Session.Select(box.Part.Start, box.Part.End);
            Check(reader.FindSelection() == "xn+1 + HminO, units", "Copying superscripts or subscripts changed the text.");
        }

        this._window.Content = view;
        await WaitFor(() => view.IsLoaded, () => "Notation editor did not return.");
        Console.WriteLine("PASS NativeViewerInlineScriptsAndUnderline");
    }

    private static void CanvasEmojiViewport(MarkdownEditor view)
    {
        CanvasEmojiStyles(view);
        const string earth = "\U0001F30D";
        var source = string.Concat(Enumerable.Range(0, 1000).Select(i => $"{i:D4} {earth} ")) + "tail";
        view.LoadSource(source);
        var layout = view.Layout!;
        var box = layout.Boxes.Single();
        const int height = 120;
        using var target = new CanvasRenderTarget(box.Layout.Device, (float)view.ActualWidth, height, 96);

        void Draw(double scroll, CanvasSelection selection = default)
        {
            using var drawing = target.CreateDrawingSession();
            drawing.Clear(Microsoft.UI.Colors.Transparent);
            layout.Draw(drawing, view.Session.Document, selection, scroll, height, false, false, false, _ => null);
            Check(box.EmojiLines is { Count: > 0 and < 20 }, "The color glyph cache must stay within the visible rows.");
        }

        for (var scroll = 0; scroll < layout.Height - height; scroll += height * 3)
        {
            Draw(scroll);
        }

        var last = source.LastIndexOf(earth, StringComparison.Ordinal);
        var region = box.Layout.GetCharacterRegions(last, earth.Length)[0].LayoutBounds;
        var offset = layout.Height - height;
        Draw(offset);
        var pixels = target.GetPixelColors(
            (int)(box.Origin.X + region.X), (int)(box.Origin.Y + region.Y - offset), (int)region.Width, (int)region.Height);
        Check(pixels.Any(c => c.A > 128 && c.B - c.R > 64), "The last emoji lost its color or moved away from its hit region.");
        var original = target.GetPixelBytes();
        Draw(offset, new(last, source.Length));
        Check(!original.SequenceEqual(target.GetPixelBytes()), "Selecting the last line did not change its rendering.");
        Draw(offset);
        Check(original.SequenceEqual(target.GetPixelBytes()), "Clearing the selection left stale colors on the last line.");
    }

    private async Task CanvasEmojiParagraphs()
    {
        const int width = 480, height = 180;
        var paragraph = string.Concat(Enumerable.Repeat("Earth \U0001F30D ", 160)).TrimEnd();
        var source = $"{paragraph}\n\n**{paragraph}**\n\n{paragraph}\n\n" + new string('a', 1024);
        var editor = new MarkdownEditor { Width = width, Height = height, Text = source };
        var viewer = new MarkdownViewer { Width = width, Height = height, Text = source };
        this._window.Content = new StackPanel { Children = { editor, viewer } };
        var reader = await WaitForReader(viewer);
        await WaitFor(() => editor.Layout is { Boxes.Count: 4 }, () => "The editor did not lay out the emoji paragraphs.");
        foreach (var surface in new[] { editor, reader })
        {
            var layout = surface.Layout!;
            var boxes = layout.Boxes;
            var first = boxes[0].EmojiLines!;
            var second = boxes[1].EmojiLines!;
            Check(ReferenceEquals(first, boxes[2].EmojiLines), "Identical paragraphs should share their shape.");
            using var target = new CanvasRenderTarget(boxes[0].Layout.Device, width, height, 96);

            void Draw(double scroll)
            {
                using var drawing = target.CreateDrawingSession();
                drawing.Clear(Microsoft.UI.Colors.Transparent);
                layout.Draw(drawing, surface.Session.Document, default, scroll, height, false, false, false, _ => null);
            }

            Draw(0);
            var original = target.GetPixelBytes();
            Check(first.Count > 0 && second.Count == 0, "Only the first paragraph should have commands.");
            Draw(boxes[1].Bounds.Top - height / 2);
            Check(first.Count > 0 && second.Count > 0, "Both visible paragraphs need commands.");
            Draw(boxes[1].Bounds.Top + height);
            Check(first.Count == 0 && second.Count > 0, "The offscreen paragraph retained its commands.");
            Draw(boxes[2].Bounds.Top + height);
            Check(first.Count > 0 && second.Count == 0, "The repeated paragraph did not replace the styled commands.");
            Draw(boxes[3].Bounds.Top);
            Check(first.Count == 0 && second.Count == 0, "A plain viewport retained emoji commands.");
            Draw(0);
            Check(first.Count > 0 && original.SequenceEqual(target.GetPixelBytes()), "Recreating emoji commands changed the rendering.");
        }
    }

    private static void CanvasEmojiStyles(MarkdownEditor view)
    {
        const string text = "same \U0001F30D";
        const string sample = $"{text}  \n**{text}**  \n_{text}_  \n~~{text}~~  \n<ins>{text}</ins>  \n`{text}`  \n";
        const int height = 160;

        byte[] Draw(int repeats, CanvasSelection selection)
        {
            view.LoadSource(string.Concat(Enumerable.Repeat(sample, repeats)) + "end");
            var layout = view.Layout!;
            var box = layout.Boxes.Single();
            Check((box.EmojiLines is not null) == (repeats == 32), "Expected only the long paragraph to use cached emoji lines.");
            using var target = new CanvasRenderTarget(box.Layout.Device, (float)view.ActualWidth, height, 96);
            using (var drawing = target.CreateDrawingSession())
            {
                drawing.Clear(Microsoft.UI.Colors.Transparent);
                layout.Draw(drawing, view.Session.Document, selection, 0, height, false, false, false, _ => null);
            }

            return target.GetPixelBytes();
        }

        foreach (var selection in new CanvasSelection[] { default, new(3, 35) })
        {
            Check(Draw(2, selection).SequenceEqual(Draw(32, selection)), "Cached emoji lines lost formatting or selection.");
        }

        view.RenderResources = new ResourceDictionary
        {
            ["InlineCodeFontSize"] = 14d,
            ["InlineCodeFontWeight"] = Microsoft.UI.Text.FontWeights.SemiBold,
            ["InlineCodeForeground"] = new SolidColorBrush(Microsoft.UI.Colors.Teal),
            ["InlineCodePadding"] = new Thickness(5, 0, 3, 0),
        };
        Check(Draw(2, default).SequenceEqual(Draw(32, default)), "Cached emoji lines lost inline code spacing or ink.");
        view.RenderResources = null;

        var paragraph = string.Concat(Enumerable.Repeat(text + " ", 150));
        foreach (var prefix in new[] { "\u05d0\u05d1 123 ", "[link](https://example.org) ", "x<sup>2</sup> " })
        {
            view.LoadSource(prefix + paragraph);
            Check(view.Layout!.Boxes.Single().EmojiLines is null, "Context-dependent text must use the full paragraph.");
        }
    }

    private static void CanvasSystemEmoji(MarkdownEditor view)
    {
        const string sparkles = "\u2728", road = "\U0001F6E3\uFE0F", heart = "\u2764\uFE0F";
        view.Text = EmojiReadme + $"\n\n## {sparkles} What's new?<sup>{heart}</sup><sub>{road}</sub>\n\n| Symbol |\n| --- |\n| {heart} |";
        var layout = view.Layout!;
        using var image = new CanvasRenderTarget(
            layout.Boxes[0].Layout.Device, (float)view.ActualWidth, (float)Math.Ceiling(layout.Height), 96);
        using (var drawing = image.CreateDrawingSession())
        {
            drawing.Clear(Microsoft.UI.Colors.Transparent);
            drawing.TextAntialiasing = CanvasTextAntialiasing.Grayscale;
            layout.Draw(drawing, view.Session.Document, default, 0, layout.Height, false, false, false, _ => null);
        }

        int ColorRows(MarkdownCanvasLayout.Box box, string emoji)
        {
            var at = box.Part.Text.IndexOf(emoji, StringComparison.Ordinal);
            var glyph = box.Layout.GetCharacterRegions(at, emoji.Length)[0].LayoutBounds;
            var x = (int)Math.Floor(box.Origin.X + glyph.X);
            var width = (int)Math.Ceiling(box.Origin.X + glyph.Right) - x;
            var y = Math.Max(0, (int)Math.Floor(box.Bounds.Top) - 4);
            var height = (int)Math.Ceiling(box.Bounds.Bottom) - y;
            var pixels = image.GetPixelColors(x, y, width, height);
            return Enumerable.Range(0, height).Count(row =>
                pixels.Skip(row * width).Take(width)
                    .Any(c => c.A > 128 && Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B)) > 64));
        }

        var headings = layout.Boxes.Where(box => box.Part.Heading > 0).ToArray();
        var first = ColorRows(headings[0], sparkles);
        Check(
            first > 2 && ColorRows(headings[1], road) > 2 && ColorRows(headings[2], heart) > 2 && ColorRows(layout.Boxes[^1], heart) > 2,
            "The canvas drew a system emoji in monochrome.");
        var scripted = headings[3];
        var besideScript = ColorRows(scripted, sparkles);
        Check(
            Math.Abs(besideScript - first) <= 1,
            $"A superscript redrew its neighbor's emoji on another baseline ({first} versus {besideScript} colored rows).");
        Check(ColorRows(scripted, heart) > 2 && ColorRows(scripted, road) > 2, "Raised or lowered emoji lost their colors.");
        Console.WriteLine("PASS CanvasSystemEmoji");
    }
}
