// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private const string HtmlListSample = "# Field guide\n\n## Survey route\n\n"
                                          + "<ol start='3'>\n<li>Inspect the <strong>south wall</strong>.<ul><li>Count open flowers.</li>"
                                          + "<li>Photograph the first cluster.</li></ul></li>\n<li value='8'>Record the "
                                          + "<a href='https://example.org/notes'>field notes</a>.</li>\n<li>Schedule the next visit.</li>\n</ol>";

    private async Task CanvasHtmlLists(MarkdownEditor view)
    {
        var s = view.Session;

        void Caret(string text, int offset = 0)
        {
            var at = s.Document.Parts.Single(p => p.Text == text).Start + offset;
            s.Select(at, at);
        }

        void Key(VirtualKey key, bool shift = false)
        {
            Check(view.HandleKey(key, false, shift), "The editor did not handle " + key);
        }

        void Depths(params int[] depths)
        {
            Check(s.Document.Parts.Select(p => p.Depth).SequenceEqual(depths), "Unexpected list nesting in " + view.Text);
        }

        void Restored(string source, CanvasSelection selection)
        {
            view.Undo();
            Check(view.Text == source && s.Selection == selection, "Undo did not restore the list source and selection.");
        }

        view.Text = HtmlListSample;
        var entries = s.Document.Parts.Where(p => p.HtmlItem is not null).ToArray();
        Check(
            entries.Select(p => p.Marker).SequenceEqual(new[] { "3.", "\u25E6", "\u25E6", "8.", "9." })
            && entries.Select(p => p.Depth).SequenceEqual(new[] { 1, 2, 2, 1, 1 })
            && entries[0].Text == "Inspect the south wall."
            && entries[0].Runs.Any(r => r.Style.HasFlag(MarkdownStyle.Bold))
            && entries[3].Markup.Any(m => m.Address == "https://example.org/notes"),
            "HTML list numbering, nesting or inline formatting was lost.");
        var firstItem = entries[0].HtmlItem!;
        Check(
            s.MoveBlock(firstItem, 1)
            && s.Document.Parts.Where(p => p.HtmlItem != null).Select(p => p.Text).SequenceEqual(
                new[] { entries[3].Text, entries[0].Text, entries[1].Text, entries[2].Text, entries[4].Text }),
            "Moving an item lost its subtree.");
        view.Undo();
        Check(view.Text == HtmlListSample, "Moving an HTML item could not be undone.");
        view.Text = "<OL reversed type='A'><LI>First<LI value='27'>Second<LI>Third</OL>";
        Check(
            s.Document.Parts.Select(p => p.Marker).SequenceEqual(new[] { "C.", "AA.", "Z." })
            && s.Document.Parts.Select(p => p.Text).SequenceEqual(new[] { "First", "Second", "Third" }),
            "Optional list item end tags or reversed ordinals failed.");
        var spaced = "Before\r\n\r\n<ul>\r\n\r\n<li>First</li>\r\n\r\n<li>Next</li>\r\n\r\n</ul>\r\n\r\nAfter";
        view.Text = spaced;
        Check(
            s.Document.Parts.Select(p => p.Text).SequenceEqual(new[] { "Before", "First", "Next", "After" })
            && s.Document.Parts[1].HtmlItem?.Parent == s.Document.Parts[2].HtmlItem?.Parent
            && s.Document.Parts[1].Depth == 1
            && view.Text == spaced, "Blank lines broke the list or consumed surrounding Markdown.");
        Caret("First");
        Check(view.HandleKey(VirtualKey.Enter, true, false), "Ctrl+Enter was not handled.");
        s.Replace("Outside");
        Check(
            s.Document.Text == "Before\nFirst\nNext\nOutside\nAfter" && s.Document.Parts[3].Kind == CanvasParagraphKind.Paragraph,
            "Ctrl+Enter did not insert a paragraph after the entire HTML list.");
        Console.WriteLine("PASS CanvasHtmlListStructureAndNumbering");

        const string mixed
            = "<ol>\n<li>\n\n**Walk** the [route][map].\n\n</li>\n<li>\n\n~~~html\n<ul></ul>\n~~~\n\n</li>\n</ol>\n\n[map]: https://example.org/map";
        view.Text = mixed;
        var body = s.Document.Parts.Single(p => p.Text == "Walk the route.");
        Check(
            body is { IsHtml: false, Marker: "1.", HtmlItem: not null }
            && body.Runs[0].Style.HasFlag(MarkdownStyle.Bold)
            && s.Document.Parts.Single(p => p.FenceInfo == "html").Text == "<ul></ul>",
            "A Markdown block in a list lost its source language.");
        Caret(body.Text, 2);
        var mixedSelection = s.Selection;
        Key(VirtualKey.Enter);
        Check(
            s.Document.Parts.Where(p => p.HtmlItem is not null && p.Length > 0).Select(p => p.Text)
                .SequenceEqual(new[] { "Wa", "lk the route." })
            && s.Document.PartAt(s.Selection.Active).Runs[0].Style.HasFlag(MarkdownStyle.Bold),
            "Enter inside Markdown in an HTML item damaged formatting: " + view.Text);
        Restored(mixed, mixedSelection);
        Console.WriteLine("PASS CanvasMarkdownInsideHtmlList");

        const string rich = "<ol start='5'><li id='first'><p><strong>abcd</strong></p></li></ol>";
        view.Text = rich;
        Caret("abcd", 2);
        var before = s.Selection;
        Key(VirtualKey.Enter);
        Check(
            view.Text == "<ol start='5'><li id='first'><p><strong>ab</strong></p></li><li><p><strong>cd</strong></p></li></ol>"
            && s.Selection.Active == s.Document.Parts[1].Start, "Enter misplaced the caret or split markup incorrectly: " + view.Text);
        Restored(rich, before);
        Key(VirtualKey.Enter, true);
        Check(
            view.Text == rich.Replace("abcd", "ab<br />cd") && s.Document.Parts.Single().Text == "ab\ncd",
            "Shift+Enter left the list item.");
        Restored(rich, before);
        s.Select(1, 3);
        before = s.Selection;
        Key(VirtualKey.Enter);
        Check(
            s.Document.Text == "a\nd" && s.Document.Parts.All(p => p.HtmlItem is not null),
            "Enter on selected text did not split the item.");
        Restored(rich, before);
        view.Text = "<ul><li>A<ul><li>Child</li></ul></li></ul>";
        Caret("A", 1);
        Key(VirtualKey.Enter);
        Check(s.Document.Text == "A\nChild\n" && s.Document.PartAt(s.Selection.Active).Depth == 1, "Enter detached the existing children.");
        Key(VirtualKey.Enter);
        s.Replace("After");
        Check(
            s.Document.Text == "A\nChild\nAfter"
            && s.Document.Parts[^1].Kind == CanvasParagraphKind.Paragraph
            && view.Text.Contains("</ul><p>After</p>", StringComparison.Ordinal),
            "An empty final item did not exit into an editable paragraph.");
        foreach (var key in new[] { VirtualKey.Back, VirtualKey.Delete, VirtualKey.Enter })
        {
            view.Text = "<ul><li></li></ul>";
            Key(key);
            Check(view.Text == "" && s.Document.Parts.Single().Kind == CanvasParagraphKind.Paragraph, "Empty list did not exit on " + key);
        }

        view.Text = "<ol start='3'></ol>";
        s.Replace("First");
        Check(
            view.Text == "<ol start='3'><li>First</li></ol>" && s.Document.Parts.Single().Marker == "3.",
            "Typing did not create the first HTML item.");
        view.Undo();
        Key(VirtualKey.Enter);
        Check(view.Text == "", "An empty HTML list could not be exited.");
        Console.WriteLine("PASS CanvasHtmlListEnterAndExit");

        const string peers = "<ul class='route'><li>A</li>\r\n<li id='keep'><em>Bee</em><ol><li>Child</li></ol></li>\r\n<li>C</li></ul>";
        view.Text = peers;
        Caret("Bee", 1);
        before = s.Selection;
        Key(VirtualKey.Tab);
        Depths(1, 2, 3, 1);
        Check(
            s.Document.Text == "A\nBee\nChild\nC"
            && s.Selection == before
            && view.Text.Contains("<li id='keep'><em>Bee</em><ol><li>Child</li></ol></li>", StringComparison.Ordinal),
            "Indent rewrote the item or selection.");
        Key(VirtualKey.Tab, true);
        Check(view.Text == peers && s.Selection == before, "Outdent did not restore the authored list.");
        Key(VirtualKey.Tab);
        Restored(peers, before);
        var from = s.Document.Parts[1].Start;
        var to = s.Document.Parts[^1].End;
        s.Select(to, from);
        before = s.Selection;
        Key(VirtualKey.Tab);
        Depths(1, 2, 3, 2);
        Check(s.Selection == before, "Indent reversed the selection.");
        Restored(peers, before);
        view.Text = "<ul><li>P<ul><li>A</li><li>B</li><li>C</li></ul></li><li>D</li></ul>";
        Caret("B");
        Key(VirtualKey.Tab, true);
        Depths(1, 2, 1, 2, 1);
        Check(
            s.Document.Text == "P\nA\nB\nC\nD" && s.Document.Parts[3].HtmlItem?.Parent?.Parent == s.Document.Parts[2].HtmlItem,
            "Outdenting a middle child reordered its following siblings.");
        view.Text = "<ul><li>P<ol id='steps' type='i' start='7'><li>A</li><li>B</li><li>C</li></ol></li></ul>";
        Caret("B");
        Key(VirtualKey.Tab, true);
        Check(
            s.Document.Parts[3].Marker == "ix." && view.Text.Split("id=", StringSplitOptions.None).Length == 2,
            "Splitting an ordered sublist lost its numbering or duplicated its ID.");
        view.Text = "<ul><li>A<li>B<li>C</ul>";
        Caret("B");
        Key(VirtualKey.Tab);
        Depths(1, 2, 1);
        Key(VirtualKey.Back);
        Depths(1, 1, 1);
        view.Text = "<ul><li>A</li><li><b>B</b></li></ul>";
        Caret("B");
        Key(VirtualKey.Back);
        Check(view.Text == "<ul><li>A<b>B</b></li></ul>" && s.Selection.Active == 1, "Backspace did not join adjacent HTML items.");
        view.Text = "<ol><li><p>One</p></li><li><p><em>Two</em></p><p>Three</p></li></ol>";
        Caret("Two");
        Key(VirtualKey.Back);
        Check(
            view.Text == "<ol><li><p>One<em>Two</em></p><p>Three</p></li></ol>",
            "Backspace left two paragraphs at the joined item boundary.");
        Caret("Three");
        Key(VirtualKey.Back);
        Check(view.Text == "<ol><li><p>One<em>Two</em>Three</p></li></ol>", "Backspace could not join paragraphs within a list item.");
        Console.WriteLine("PASS CanvasHtmlListKeyboardNestingAndJoining");

        var viewer = new MarkdownViewer { Width = 440, Height = 300, Text = HtmlListSample };
        this._window.Content = viewer;
        await WaitFor(() => viewer.IsLoaded, () => "Native list viewer did not load.");
        viewer.ApplyTemplate();
        var reader = await WaitForReader(viewer);
        var lines = reader.Layout!.Boxes.Where(b => b.Part.HtmlItem is not null).ToArray();
        Check(
            lines.Select(b => b.Part.Marker).SequenceEqual(new[] { "3.", "\u25E6", "\u25E6", "8.", "9." })
            && lines[1].Origin.X > lines[0].Origin.X
            && lines[0].Part.Runs.Any(r => r.Style.HasFlag(MarkdownStyle.Bold))
            && lines[3].Part.Markup.Any(m => m.Address == "https://example.org/notes"),
            "List numbering, indentation, formatting or a link was lost.");
        viewer.Text = spaced;
        await WaitForReader(viewer);
        Check(reader.Layout!.Boxes.Count == 4 && reader.Layout.Boxes[2].Part.Marker == "\u2022", "A blank line interrupted the list.");
        viewer.Text = mixed;
        await WaitForReader(viewer);
        Check(
            reader.Layout!.Boxes[0].Part.Markup.Any(m => m.Address == "https://example.org/map")
            && reader.Layout.Boxes.Any(b => b.Part.Text == "<ul></ul>"), "The viewer lost the link or parsed the code as a list.");
        viewer.Text = "<ul></ul>";
        await WaitForReader(viewer);
        Check(reader.Session.Document.Text == "", "An empty list displayed its tags.");
        this._window.Content = view;
        await WaitFor(() => view.IsLoaded, () => "Editor did not return after the list viewer.");
        Console.WriteLine("PASS ViewerNativeHtmlLists");
    }
}
