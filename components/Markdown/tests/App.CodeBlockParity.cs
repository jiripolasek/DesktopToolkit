// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Windows.ApplicationModel.DataTransfer;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task CodeBlockParity(MarkdownEditor view)
    {
        var session = view.Session;

        CanvasParagraph Code()
        {
            return session.Document.Parts.Single(p => p.Kind == CanvasParagraphKind.Code);
        }

        void Select(int anchor, int active)
        {
            session.Select(Code().Start + anchor, Code().Start + active);
        }

        CanvasSelection Local()
        {
            return new(session.Selection.Anchor - Code().Start, session.Selection.Active - Code().Start);
        }

        void Key(VirtualKey key, bool shift = false)
        {
            Check(view.HandleKey(key, false, shift), $"Code did not handle {key}, Shift={shift}.");
        }

        void UndoTo(string source, CanvasSelection selection)
        {
            var changed = view.Text;
            var after = Local();
            view.Undo();
            Check(view.Text == source && Local() == selection && !session.CanUndo, $"Undo returned [{view.Text}] at {Local()}.");
            view.Redo();
            Check(view.Text == changed && Local() == after, $"Redo returned [{view.Text}] at {Local()}.");
        }

        foreach (var (opening, prefix, closing) in new[]
                 {
                     ("Before\r\n\r\n", "    ", "\r\n\r\nAfter"), ("> 1. Item\r\n>\r\n", ">        ", "\r\n>\r\n> 2. Next"),
                     ("> 1. Item\r\n>\r\n>    ~~~\r\n", ">    ", "\r\n>    ~~~\r\n>\r\n> 2. Next"),
                     ("<pre class='sample'><code class='language-py'>", "", "</code></pre>"),
                     ("> - <pre><code>", ">   ", "</code></pre>\r\n\r\nNext"),
                     ("<table><tr><td>First</td><td><pre><code>", "", "</code></pre></td><td>Next</td></tr></table>"),
                 })
        {
            var initial = opening + (opening.Contains("<pre>") || opening.Contains("<pre ") ? "" : prefix);
            var source = initial + "    alpha\r\n" + prefix + "    beta\r\n" + prefix + "last" + closing;
            session.Load(source);
            Check(Code().Text == "    alpha\n    beta\nlast", "Incorrect projected code: [" + Code().Text + "] in " + source);
            Select(15, 5);
            Key(VirtualKey.Tab, shift: true);
            Check(
                view.Text == initial + "alpha\r\n" + prefix + "beta\r\n" + prefix + "last" + closing
                && Local() == new CanvasSelection(7, 1), "Outdenting a backward range changed its container: " + view.Text);
            UndoTo(source, new(15, 5));
            session.Load(source);
            Select(6, 6);
            Key(VirtualKey.Tab);
            Check(
                Code().Text.StartsWith("    al  pha", StringComparison.Ordinal) && Local() == new CanvasSelection(8, 8),
                "Tab left the code: " + view.Text);
            UndoTo(source, new(6, 6));
            session.Load(source);
            Select(9, 7);
            Key(VirtualKey.Enter);
            Check(
                view.Text == initial + "    alp\r\n" + prefix + "    \r\n" + prefix + "    beta\r\n" + prefix + "last" + closing
                && Local() == new CanvasSelection(12, 12), "Enter over a range lost indentation: " + view.Text);
            var inserted = view.Text;
            Check(
                Code().Text == "    alp\n    \n    beta\nlast" && Code().CodeBody.ReplaceLineEndings("\n") == Code().Text,
                "The blank code line lost its indentation: [" + Code().Text + "] in " + view.Text);
            if (Code().Block?.Syntax is Markdig.Syntax.CodeBlock parsed)
            {
                Check(
                    MarkdownCodeLine.Body(view.Text, parsed).ReplaceLineEndings("\n") == Code().Text,
                    "The viewer and editor disagree about code whitespace in " + view.Text);
            }

            session.Replace("x", typing: true);
            Check(
                view.Text == inserted.Replace(prefix + "    \r\n", prefix + "    x\r\n", StringComparison.Ordinal)
                && Code().Text == "    alp\n    x\n    beta\nlast", "Typing after Enter missed the blank line: " + view.Text);
            view.Undo();
            Check(view.Text == inserted && Local() == new CanvasSelection(12, 12), "Undo of typing lost the blank line.");
            UndoTo(source, new(9, 7));
        }

        foreach (var tail in new[] { "", "\r\n>\r\n> 2. Next" })
        {
            const string opening = "> 1. Item\r\n>\r\n>        ";
            var source = opening + "\tbuild" + tail;
            session.Load(source);
            Select(6, 6);
            Key(VirtualKey.Enter);
            Check(
                Code().Text == "\tbuild\n\t" && Code().CodeBody == "\tbuild\r\n\t",
                "The empty last code line lost its literal tab: [" + Code().Text + "]");
            session.Replace("x", typing: true);
            Check(
                view.Text == opening + "\tbuild\r\n>        \tx" + tail && Code().Text == "\tbuild\n\tx",
                "Typing on the last code line changed the surrounding list: " + view.Text);
            view.Undo();
            UndoTo(source, new(6, 6));
        }

        const string table = "<table>\r\n<tr><th>Step</th><th>Code</th><th>Next</th></tr>\r\n"
                             + "<tr><td>Read</td><td><pre><code class=\"language-csharp\">    reader.Read();\r\n"
                             + "    reader.Close();</code></pre></td><td>Review</td></tr>\r\n</table>\r\n";
        foreach (var spelling in new[] { table, table.Replace("\r\n</table>", "</table>", StringComparison.Ordinal) })
        {
            session.Load(spelling);
            Select(18, 18);
            Key(VirtualKey.Enter);
            const string text = "Step\tCode\tNext\nRead\t    reader.Read();\n    \n    reader.Close();\tReview";
            Check(
                view.Text == spelling.Replace("reader.Read();", "reader.Read();\r\n    ", StringComparison.Ordinal)
                && session.Document.Text == text
                && Code().Cell is not null, "A blank code line split the table: [" + session.Document.Text + "]");
            var reader = new MarkdownCanvasDocument(session.Document.Snapshot);
            Check(reader.Text == text, "The read-only table lost its code or following cell: [" + reader.Text + "]");
            UndoTo(spelling, new(18, 18));
        }

        const string wrapped = "<pre id='example'><code class='language-xml'><b>&lt;a&gt;</b>\r\n&amp; value</code></pre>";
        session.Load(wrapped);
        Select(6, 1);
        var literal = new DataPackage();
        literal.SetText("<tag>\n\t&");
        await view.PasteAsync(literal.GetView());
        Check(
            view.Text == "<pre id='example'><code class='language-xml'><b>&lt;&lt;tag&gt;\r\n\t&amp;</b>value</code></pre>"
            && Code().Text == "<<tag>\n\t&value", "Literal HTML paste lost an entity, tag or line: " + view.Text);
        UndoTo(wrapped, new(6, 1));

        const string splitTab = "> <pre><code>first\n>\tnext</code></pre>";
        session.Load(splitTab);
        Check(Code().Text == "first\n  next", "The quote's partial tab was not exposed as code indentation.");
        Select(7, 7);
        session.Replace("X", typing: true);
        Check(
            view.Text == "> <pre><code>first\n>  X next</code></pre>" && Code().Text == "first\n X next",
            "A character typed in a partial tab changed the quote prefix: " + view.Text);
        UndoTo(splitTab, new(7, 7));

        const string empty = "<table><tr><td><pre><code class='language-html'></code></pre></td><td>Next</td></tr></table>";
        session.Load(empty);
        Select(0, 0);
        Key(VirtualKey.Tab);
        Check(
            view.Text == empty.Replace("'></code>", "'>    </code>", StringComparison.Ordinal),
            "Tab missed the empty code wrapper: " + view.Text);
        Key(VirtualKey.Right);
        Check(session.Document.PartAt(session.Selection.Active).Text == "Next", "Right at the end of code did not reach the next cell.");
        view.Undo();
        Check(view.Text == empty && Local() == new CanvasSelection(0, 0), "Undo of empty code in a cell changed the table.");

        session.Load(empty.Replace("</code>", "x</code>", StringComparison.Ordinal));
        var tableSource = view.Text;
        Select(1, 1);
        Key(VirtualKey.Enter);
        Key(VirtualKey.Enter);
        session.Replace("second", typing: true);
        Check(
            Code().Cell is not null && Code().Text == "x\n\nsecond" && session.Document.Parts[^1].Text == "Next",
            "A blank code line split the HTML table.");
        view.Undo();
        view.Undo();
        view.Undo();
        Check(view.Text == tableSource && Local() == new CanvasSelection(1, 1), "Undo of blank code lines changed the table.");

        const string indented = "-     first\n      next\n\n- tail";
        session.Load(indented);
        Select(0, 0);
        Key(VirtualKey.Tab);
        Check(
            view.Text == "-         first\n      next\n\n- tail" && Code().Text == "    first\nnext",
            "Indentation consumed the list marker.");
        UndoTo(indented, new(0, 0));
        session.Load(indented);
        Select(0, 0);
        Key(VirtualKey.Enter);
        Check(
            Code().Fence is not null
            && Code().Text == "\nfirst\nnext"
            && view.Text.StartsWith("- ~~~", StringComparison.Ordinal)
            && session.Document.Parts[^1].Text == "tail", "The new empty first code line or the list marker was lost: " + view.Text);
        UndoTo(indented, new(0, 0));

        const string eof = "Before\n\n    alpha";
        session.Load(eof);
        Select(5, 5);
        Key(VirtualKey.Enter);
        Check(
            view.Text == eof + "\n    " && Code().Text == "alpha\n" && Code().CodeBody == "alpha\n" && Local() == new CanvasSelection(6, 6),
            "An indented block lost its empty last line: " + view.Text);
        Key(VirtualKey.Enter);
        session.Replace("next", typing: true);
        Check(
            view.Text == eof + "\n    \n    next" && Code().Text == "alpha\n\nnext",
            "Typing on an empty last code line escaped into prose.");
        view.Undo();
        view.Undo();
        view.Undo();
        Check(
            view.Text == eof && Local() == new CanvasSelection(5, 5) && !session.CanUndo,
            "Undo of trailing indented code lines lost source.");

        session.Load("    one\n    two");
        view.HandleKey(VirtualKey.A, true, false);
        Key(VirtualKey.Tab);
        Check(
            view.Text == "        one\n        two" && Local() == new CanvasSelection(4, 15), "Tab over all visible code left the block.");
        UndoTo("    one\n    two", new(0, 7));

        session.Load("    only");
        Select(4, 0);
        Key(VirtualKey.Delete);
        Check(Code().Text == "" && Code().Fence is not null, "Clearing an indented block lost its editing surface.");
        UndoTo("    only", new(4, 0));
    }
}
