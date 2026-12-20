// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private static void CanvasWordSelection(MarkdownEditor view)
    {
        var session = view.Session;

        Point At(int index, double fraction = .25)
        {
            var rect = view.Layout!.Rectangles(index, index + 1).Single();
            return new(rect.X + rect.Width * fraction, rect.Y + rect.Height / 2);
        }

        void Click(Point point, long? time)
        {
            view.BeginSelectionGesture(point, false, time);
            view.EndSelectionGesture(point, false);
        }

        const string source = "Before **highlighted** after the word.\n\nSecond paragraph.";
        view.LoadSource(source);
        var start = session.Document.Text.IndexOf("highlighted", StringComparison.Ordinal);
        var word = new CanvasSelection(start, start + "highlighted".Length);
        var point = At(start + 4, .75);
        var jitter = new Point(point.X + 1, point.Y);
        Click(point, 100);
        view.BeginSelectionGesture(point, false, 101);
        Check(session.Selection == word && session.Copy()?.Text == "highlighted", "The second press did not select the formatted word.");
        view.UpdateSelectionGesture(jitter);
        view.EndSelectionGesture(jitter, false);
        view.UpdateSelectionGesture(point);
        var automation = (ITextProvider)FrameworkElementAutomationPeer.CreatePeerForElement(view)!.GetPattern(PatternInterface.Text)!;
        Check(
            session.Selection == word && automation.GetSelection()[0].GetText(-1) == "highlighted",
            "Pointer jitter or release shortened the selected word.");

        view.LoadSource(source);
        Click(point, 200);
        view.BeginSelectionGesture(point, false, 201);
        var after = session.Document.Text.IndexOf("after", StringComparison.Ordinal);
        view.UpdateSelectionGesture(At(after + 2));
        Check(session.Selection == new CanvasSelection(word.Start, after + 5), "Dragging right selected part of a word.");
        view.UpdateSelectionGesture(At(2));
        Check(
            session.Selection == new CanvasSelection(word.End, 0),
            "Reversing direction lost the original word or selected a partial word.");
        view.UpdateSelectionGesture(At(start + 1));
        view.EndSelectionGesture(At(start + 1), false);
        Check(
            session.Selection == word && view.Text == source && !session.CanUndo,
            "Dragging back inside the word changed its range or edited the source.");
        Console.WriteLine("PASS CanvasDoubleClickWordStability");

        void ClickParagraph(string markdown, string text, string expected)
        {
            view.LoadSource(markdown);
            var index = session.Document.Text.IndexOf(text, StringComparison.Ordinal);
            var press = At(index + 1);
            Click(press, 100);
            Click(press, 101);
            Check(session.Copy()?.Text == text, "Double-click missed the word: " + text);
            view.BeginSelectionGesture(press, false, 102);
            view.UpdateSelectionGesture(new(press.X + 1, press.Y));
            view.EndSelectionGesture(press, false);
            Check(session.Copy()?.Text == expected, "Triple-click selected the wrong text: " + session.Copy()?.Text);
            Click(press, 103);
            Check(
                session.Selection.Empty && view.Text == markdown && !session.CanUndo,
                "A fourth click repeated the gesture or edited the document.");
        }

        var wrapped = string.Concat(Enumerable.Repeat("The survey continues. ", 16)) + "Dr. Jones confirmed the count.";
        ClickParagraph("Before\n\n" + wrapped.Replace("Jones", "**Jones**") + "\n\nAfter", "Jones", wrapped);
        Check(view.Layout!.Boxes.Single(b => b.Part.Text == wrapped).Layout.LineCount > 1, "The paragraph did not wrap.");
        ClickParagraph(
            "- [ ] Parent\n  - [x] A nested task. Still the same item.\n- Sibling", "nested", "A nested task. Still the same item.");
        ClickParagraph("| A | B |\n| --- | --- |\n| left | Two<br />cell lines. |", "lines", "Two\r\ncell lines.");
        ClickParagraph("~~~cs\nFirst line\nSecond line\nThird line\n~~~", "Second", "Second line");
        view.IsReadOnly = true;
        ClickParagraph("First sentence. Another sentence.\n\nNext paragraph.", "Another", "First sentence. Another sentence.");
        view.IsReadOnly = false;
        var wordPoint = At(2);
        var timeout = new Windows.UI.ViewManagement.UISettings().DoubleClickTime;
        Click(wordPoint, 100);
        Click(wordPoint, 101);
        Click(wordPoint, 102L + timeout);
        Check(session.Selection.Empty, "A delayed click expanded the word selection.");
        view.LoadSource(source);
        Click(point, 100);
        Click(point, 101);
        Click(At(after + 2), 102);
        Check(session.Selection.Empty, "Clicking elsewhere in the paragraph continued a multi-click.");
        Click(point, null);
        Click(point, 103);
        Check(session.Selection.Empty, "A non-mouse click armed word selection.");
        Console.WriteLine("PASS CanvasTripleClickParagraph");
    }

    private static void DeleteBlankParagraphBetweenBlocks(MarkdownEditor view)
    {
        const string task = "asdsd sadasds";
        const string body = "Stand in the same place each time.";
        const string list
            = "## Next visit\n\n- [x] Photograph the south wall.\n- [ ] Count the flowers at the north hedge.[^count]\n  - [x] " + task;
        const string tip = "> [!TIP]\n> "
                           + body
                           + "\n\n### Bullet list\n\n- dog\n- cat\n  - tyger\n\n[^count]: Count only flowers that have opened fully.";
        var session = view.Session;

        CanvasParagraph Part(string text)
        {
            return session.Document.Parts.Single(p => p.Text == text);
        }

        foreach (var newline in new[] { "\n", "\r\n" })
        {
            var original = (list + "\n\n\n\n" + tip).ReplaceLineEndings(newline);
            var expected = (list + "\n\n" + tip).ReplaceLineEndings(newline);
            foreach (var (key, fromBlank, endsInTask) in new[]
                     {
                         (VirtualKey.Back, true, true), (VirtualKey.Delete, true, false), (VirtualKey.Delete, false, true),
                         (VirtualKey.Back, false, false)
                     })
            {
                view.Text = original;

                int Neighbor()
                {
                    return endsInTask ? Part(task).End : Part(body).Start;
                }

                var caret = fromBlank ? session.Document.Parts.Single(p => p.Length == 0).Start : Neighbor();
                session.Select(caret, caret);
                Check(
                    view.HandleKey(key, false, false) && view.Text == expected,
                    key + " did not remove just the blank paragraph between the task and Tip.");
                var after = Neighbor();
                Check(
                    session.Selection == new CanvasSelection(after, after)
                    && Part(task).Depth == 2
                    && Part(body).Kind == CanvasParagraphKind.Alert,
                    "Deleting the gap changed its neighboring blocks or put the caret on the wrong side.");
                view.Undo();
                Check(
                    view.Text == original && session.Selection == new CanvasSelection(caret, caret),
                    "Undo lost the blank paragraph or its original caret.");
                view.Redo();
                Check(
                    view.Text == expected && session.Selection == new CanvasSelection(after, after),
                    "Redo did not restore the deletion and caret.");
            }
        }

        const string spacing = "\r\n\n\r\n \t\n\n\n";
        view.Text = list + spacing + tip;
        var first = session.Document.Parts.First(p => p.Length == 0);
        session.Select(first.Start, first.Start);
        view.HandleKey(VirtualKey.Delete, false, false);
        Check(
            view.Text == list + "\r\n\n\n\n" + tip && session.Document.Parts.Count(p => p.Length == 0) == 1,
            "Deleting one of two blanks changed the retained line endings or removed both paragraphs.");
        view.Undo();
        var selected = new CanvasSelection(Part(body).Start, Part(task).End);
        session.Select(selected.Anchor, selected.Active);
        view.HandleKey(VirtualKey.Back, false, false);
        Check(view.Text == list + "\r\n\n" + tip, "Deleting the selected blank paragraphs damaged the block separator.");
        view.Undo();
        Check(view.Text == list + spacing + tip && session.Selection == selected, "Undo lost the selected blank paragraphs.");

        view.Text = list + "\r\n\r\n\r\n";
        session.Select(session.Document.Text.Length, session.Document.Text.Length);
        view.HandleKey(VirtualKey.Back, false, false);
        Check(view.Text == list + "\r\n", "Deleting a trailing blank paragraph removed the final line ending.");
        view.Text = "\r\n\r\n" + tip;
        session.Select(0, 0);
        view.HandleKey(VirtualKey.Delete, false, false);
        Check(view.Text == tip && session.Selection.Active == Part(body).Start, "Deleting a leading blank paragraph damaged the Tip.");

        view.Text = "<details open>\n<summary>More</summary>\n\nBody\n\n</details>";
        var last = session.Document.Parts.Last(p => p.Length == 0 && p.Disclosure is not null);
        session.Select(last.End, last.End);
        view.HandleKey(VirtualKey.Back, false, false);
        Check(
            view.Text.EndsWith("Body\n</details>", StringComparison.Ordinal) && Part("Body").Disclosure is not null,
            "Deleting the last body paragraph joined text to the closing details tag.");
        Console.WriteLine("PASS CanvasDeleteBlankParagraphBetweenBlocks");
    }

    private static void CanvasEnterBeforeHeading(MarkdownEditor view)
    {
        var s = view.Session;

        void Enter()
        {
            Check(view.HandleKey(VirtualKey.Enter, false, false), "Enter was not handled.");
        }

        void Type(string value)
        {
            view.Input.Text = value;
            view.FlushInput();
        }

        CanvasParagraph Active()
        {
            return s.Document.PartAt(s.Selection.Active);
        }

        foreach (var (before, heading, after, level, title) in new[]
                 {
                     ("", "# **Field guide**", "", 1, "Field guide"),
                     ("Previous\r\n", "  #### [Field guide](guide.md) ####", "\r\n\r\nNext", 4, "Field guide"),
                     ("Before\n\n\n\n", "Field *guide*\n===========", "\n\nAfter", 1, "Field guide"),
                     ("", "Field guide\r\n-----------", "\r\n", 2, "Field guide"),
                 })
        {
            var source = before + heading + after;
            s.Load(source);
            var original = s.Document.Parts.Single(p => p.Heading == level);
            var count = s.Document.Parts.Count;
            s.Select(original.Start, original.Start);
            Enter();
            var blank = Active();
            var kept = s.Document.Parts.Single(p => p.Heading == level);
            Check(
                s.Document.Parts.Count == count + 1
                && blank is { Kind: CanvasParagraphKind.Paragraph, Length: 0 }
                && kept.Start == blank.End + 1
                && kept.Text == title
                && view.Text.EndsWith(heading + after, StringComparison.Ordinal),
                "Enter at the start of the heading lost its text, style or insertion point: " + view.Text);
            Type("Intro");
            Check(
                Active() is { Heading: 0, Text: "Intro" }
                && s.Document.Parts.Single(p => p.Heading == level).Text == title
                && view.Text.Contains("Intro" + s.Document.Newline + s.Document.Newline + heading, StringComparison.Ordinal),
                "Typing before a heading changed the heading: " + view.Text);
            view.Undo();
            Check(Active() is { Heading: 0, Length: 0 }, "Undo of typing left the new paragraph.");
            view.Undo();
            Check(
                view.Text == source && s.Selection == new CanvasSelection(original.Start, original.Start) && !s.CanUndo,
                "Undo of Enter did not restore the authored heading and caret.");
            view.Redo();
            Check(
                Active() is { Heading: 0, Length: 0 } && s.Document.Parts.Single(p => p.Heading == level).Text == title,
                "Redo did not restore the paragraph before the heading.");
        }

        foreach (var (source, level, title) in new[]
                 {
                     ("> - ## **Survey**\r\n>   - Child", 2, "Survey"), ("1. First\n\n   Survey\n   ======\n2. Next", 1, "Survey"),
                     ("> [!TIP]\n> Before\n> ### Survey\n> After", 3, "Survey"), ("> Previous\n>\n> \n>\n> ### Survey", 3, "Survey"),
                     ("<h4 id='survey'><em>Survey</em></h4>", 4, "Survey"),
                     ("<div align='center'><h2 id='survey'><b>Survey</b></h2></div>", 2, "Survey"),
                     ("<details open><summary>More</summary>\n\n## Survey\n\n</details>", 2, "Survey"),
                 })
        {
            s.Load(source);
            var original = s.Document.Parts.Single(p => p.Heading == level);
            var index = s.Document.Parts.IndexOf(original);
            var count = s.Document.Parts.Count;
            s.Select(original.Start, original.Start);
            Enter();
            Check(
                s.Document.Parts.Count == count + 1
                && Active() is { Heading: 0, Length: 0 }
                && s.Document.Parts.IndexOf(Active()) == index
                && s.Document.Parts[index + 1].Text == title
                && s.Document.Parts[index + 1].Heading == level,
                "Enter missed the paragraph before a nested heading: [" + s.Document.Text + "] in " + view.Text);
            Type("Intro");
            var kept = s.Document.Parts.Single(p => p.Heading == level);
            Check(
                Active() is { Heading: 0, Text: "Intro" }
                && kept.Text == title
                && kept.Start == Active().End + 1
                && kept.Item == Active().Item
                && kept.Quote == Active().Quote
                && kept.Disclosure == Active().Disclosure, "Typing moved the new paragraph or heading outside its container: " + view.Text);
            view.Undo();
            view.Undo();
            Check(
                view.Text == source && s.Selection == new CanvasSelection(original.Start, original.Start) && !s.CanUndo,
                "Undo changed the heading's original container: " + view.Text);
        }

        s.Load("## One two");
        s.Select(4, 0);
        Enter();
        Check(view.Text == "\n\n## two" && Active() is { Heading: 0, Length: 0 }, "Replacing a heading prefix lost the remaining heading.");
        view.Undo();
        Check(
            view.Text == "## One two" && s.Selection == new CanvasSelection(4, 0), "Undo of Enter did not restore the backward selection.");
        Console.WriteLine("PASS CanvasEnterBeforeHeading");
    }

    private async Task CanvasBasics(MarkdownEditor view)
    {
        var s = view.Session;

        void Key(VirtualKey key, bool control = false, bool shift = false)
        {
            Check(view.HandleKey(key, control, shift), key.ToString());
        }

        void Type(string value)
        {
            view.Input.Text = value;
            view.FlushInput();
        }

        void Pos(int at)
        {
            s.Select(at, at);
        }

        CanvasParagraph Active()
        {
            return s.Document.PartAt(s.Selection.Active);
        }

        foreach (var eol in new[] { "\r\n", "\n" })
        {
            var gap = eol + eol;
            view.Text = "First" + gap + "Second";
            Pos(5);
            Type(" ");
            Check(Active().Text == "First " && s.Selection.Active == 6, "A trailing space lost its caret.");
            Type(" ");
            Type("word");
            Check(view.Text == "First  word" + gap + "Second", view.Text);
            Key(VirtualKey.Enter);
            Check(Active().Length == 0 && s.Document.Parts.Count == 3, "Enter skipped the new paragraph between blocks: " + view.Text);
            Key(VirtualKey.Enter);
            Type("New");
            Check(view.Text == "First  word" + gap + gap + "New" + gap + "Second", view.Text);
            view.Undo();
            view.Undo();
            Check(Active().Length == 0 && s.Document.Parts.Count == 3, "Undo missed the empty paragraph.");
            Pos(2);
            Key(VirtualKey.Enter);
            Type("Start ");
            Check(view.Text.StartsWith("Fi" + gap + "Start rst", StringComparison.Ordinal), view.Text);
            view.Text = "**first**";
            Pos(5);
            Type(" ");
            Type("next");
            Check(view.Text == "**first** next", "Typing after bold text damaged its delimiter: " + view.Text);
        }

        view.Text = "";
        Key(VirtualKey.Enter);
        Type("Second");
        Check(view.Text == "\n\nSecond" && s.Document.Parts[0].Length == 0, view.Text);
        view.Text = "Before\n\n~~~txt\ncode\n~~~\n\nAfter";
        Pos(s.Document.Parts[1].End);
        Key(VirtualKey.Enter, control: true);
        Check(Active().Kind == CanvasParagraphKind.Paragraph && Active().Length == 0, "The insertion shortcut only navigated.");
        Type("Inserted");
        Check(view.Text == "Before\n\n~~~txt\ncode\n~~~\n\nInserted\n\nAfter", view.Text);
        Console.WriteLine("PASS CanvasSpacesAndParagraphs");

        const string notes
            = "Read[^field], then[^2], again[^field].\r\n\r\n[^2]: Second.\r\n\r\nLater.\r\n\r\n[^field]: **First**.  \r\nNext line.";
        view.Text = "";
        s.Paste(notes, markdown: false);
        Check(
            view.Text == notes && s.Document.Text == "Read1, then2, again1.\nSecond.\nLater.\nFirst.\nNext line.",
            "Pasted footnotes lost their source order or a hard break.");
        view.IsReadOnly = true;
        Check(
            s.Document.Text == "Read1, then2, again1.\nLater.\nFirst.\nNext line.\nSecond.",
            "Footnotes did not follow their first citation in reading mode.");
        view.IsReadOnly = false;
        view.Text = "";
        foreach (var c in "Read[^field].")
        {
            Type(c.ToString());
        }

        Key(VirtualKey.Enter);
        foreach (var c in "[^field]: Note.")
        {
            Type(c.ToString());
        }

        Check(
            view.Text == "Read[^field].\n\n[^field]: Note." && s.Document.Parts[0].Runs.Any(r => r.FootnoteLink?.Footnote.Order == 1),
            "Typing a reference followed by its definition did not resolve the reference.");
        view.Text = "Text";
        Pos(4);
        view.InsertFootnote();
        Check(Active().Footnote?.Order == 1 && view.Text == "Text[^1]\n\n[^1]: ", "Insert footnote did not place the caret in its note.");
        view.Undo();
        Check(view.Text == "Text" && s.Selection.Active == 4, "Undo left part of the footnote behind.");
        view.Text = "Two[^b][^a].\n\n[^a]: Alpha.\n[^b]: Beta.";
        Check(
            s.Document.Text == "Two12.\nAlpha.\nBeta." && s.Document.Parts[0].Runs.Count(r => r.FootnoteLink is not null) == 2,
            "Adjacent footnote references collapsed into one link.");

        foreach (var (source, offset, expected) in new[]
                 {
                     ("Before **bold**", 7, "Before \n\n**bold**"), ("**bold**", 0, "\n\n**bold**"),
                     ("**bold** after", 4, "**bold**\n\n after"), ("**bold**", 2, "**bo**\n\n**ld**"),
                     ("**bold words**", 5, "**bold** \n\n**words**"), ("**bold words**", 4, "**bold**\n\n **words**"),
                     ("[**bold**](guide.md)", 2, "[**bo**](guide.md)\n\n[**ld**](guide.md)"), ("- **bold**", 2, "- **bo**\n- **ld**"),
                 })
        {
            view.Text = source;
            Pos(offset);
            Key(VirtualKey.Enter);
            Check(view.Text == expected, $"Break at {offset} in [{source}] produced [{view.Text}].");
            var bold = string.Concat(
                s.Document.Parts.SelectMany(p => p.Runs).Where(r => r.Style.HasFlag(MarkdownStyle.Bold)).Select(r => r.Text));
            Check(
                !s.Document.Text.Contains("**") && bold.Replace(" ", "") == (source.Contains("words") ? "boldwords" : "bold"),
                "The displayed text lost bold formatting: " + s.Document.Text);
            view.Undo();
            Check(view.Text == source && s.Selection.Active == offset, "Undo lost formatting or caret.");
        }

        view.Text = "Before **bold**";
        Pos(7);
        Key(VirtualKey.Enter, shift: true);
        Check(view.Text == "Before   \n**bold**" && s.Document.Parts.Single().Runs.Last().Style.HasFlag(MarkdownStyle.Bold), view.Text);
        view.Text = "left **bold** right";
        var selected = s.Document.Text.IndexOf("bold", StringComparison.Ordinal);
        s.Select(selected, selected + 4);
        Key(VirtualKey.Enter);
        Check(view.Text == "left \n\n right", "Enter on a selection left empty delimiters: " + view.Text);
        view.Undo();
        Check(view.Text == "left **bold** right", "Replacing a selection with Enter was not a single undo.");
        Console.WriteLine("PASS CanvasBreaksPreserveInlineFormatting");

        foreach (var marker in new[] { "- [ ] ", "- [x] ", "- ", "> ", "### ", "~~~\n~~~", "<div></div>" })
        {
            foreach (var key in new[] { VirtualKey.Back, VirtualKey.Delete })
            {
                var source = "Before\n\n" + marker + "\n\nAfter";
                view.Text = source;
                var empty = s.Document.Parts.Single(p => p.Length == 0);
                Pos(empty.Start);
                Key(key);
                Check(
                    Active().Kind == CanvasParagraphKind.Paragraph && Active().Length == 0 && !Active().IsDiv,
                    marker + " remained active: " + view.Text);
                Type("Middle");
                Check(view.Text == "Before\n\nMiddle\n\nAfter", marker + " removal changed nearby text: " + view.Text);
                view.Undo();
                view.Undo();
                Check(view.Text == source, marker + " undo lost its markup.");
            }
        }

        view.Text = "- one\n- [ ] \n- three";
        Pos(s.Document.Parts[1].Start);
        Key(VirtualKey.Back);
        Type("Two");
        Check(view.Text == "- one\n\nTwo\n\n- three", "A blank task between siblings was not editable: " + view.Text);
        foreach (var single in new[] { "- ", "- [ ] ", "- [x] ", "1. " })
        {
            view.Text = single;
            Pos(0);
            Key(VirtualKey.Back);
            Check(
                view.Text == ""
                && s.Document.Parts.Count == 1
                && Active().Kind == CanvasParagraphKind.Paragraph
                && Active().Length == 0
                && s.Selection == new CanvasSelection(0, 0), "Backspace left a marker or extra line: " + view.Text);
            view.Undo();
            Check(view.Text == single && Active().Item is not null, "Undo did not restore the single empty item.");
            view.Redo();
            Type("plain");
            Check(view.Text == "plain" && Active().Item is null, "Typing after Backspace resumed the list.");
        }

        Console.WriteLine("PASS CanvasEmptyBlockDeletion");
        DeleteBlankParagraphBetweenBlocks(view);

        view.Text = "Hello **world**";
        Pos(2);
        view.SetHeadingLevel(3);
        Check(view.Text == "### Hello **world**" && Active().Heading == 3 && s.Selection.Active == 2, view.Text);
        view.SetHeadingLevel(0);
        Check(view.Text == "Hello **world**", view.Text);
        view.Text = "";
        view.SetHeadingLevel(2);
        Type("Heading");
        Key(VirtualKey.Enter);
        Type("Body");
        Check(view.Text == "## Heading\n\nBody" && Active().Heading == 0 && view.Document.Outline.Single().Level == 2, view.Text);
        var styles = view.CreateParagraphStyleFlyout();
        styles.ShowAt(view);
        await WaitFor(
            () => styles.Items.OfType<ToggleMenuFlyoutItem>().Any(i => AutomationProperties.GetAutomationId(i) == "Bullets"),
            () => "Paragraph style menu did not open.");
        CheckBlockShortcutLabels(styles);
        var bullet = styles.Items.OfType<ToggleMenuFlyoutItem>().Single(i => AutomationProperties.GetAutomationId(i) == "Bullets");
        ((IToggleProvider)FrameworkElementAutomationPeer.CreatePeerForElement(bullet)!.GetPattern(PatternInterface.Toggle)).Toggle();
        await WaitFor(() => Active().Item is not null, () => "The bulleted list command did not apply.");
        styles.Hide();
        Key(VirtualKey.Enter);
        Type("Next");
        Check(view.Text == "## Heading\n\n- Body\n- Next", view.Text);
        Console.WriteLine("PASS CanvasHeadingAndListCommands");
        BlockStyleShortcuts(view);

        foreach (var (prefix, nextMarker) in new[] { ("- ", "- "), ("1. ", "2. "), ("- [x] ", "- [ ] ") })
        {
            var original = prefix + "First";
            view.Text = original;
            Pos(s.Document.Text.Length);
            Key(VirtualKey.Enter);
            Check(view.Text == original + "\n" + nextMarker && Active().Item is not null && Active().Length == 0, view.Text);
            Key(VirtualKey.Enter);
            Check(view.Text == original + "\n\n" && Active().Kind == CanvasParagraphKind.Paragraph && Active().Item is null, view.Text);
            Type("Outside");
            Check(view.Text == original + "\n\nOutside" && Active().Item is null, view.Text);
            view.Undo();
            view.Undo();
            Check(view.Text == original + "\n" + nextMarker && Active().Item is not null, "Undo did not restore the final item.");
        }

        Console.WriteLine("PASS CanvasEnterExitsLastListItem");

        foreach (var marker in new[] { "-", "+", "*" })
        {
            view.Text = "";
            Type(marker);
            Check(Active() is { Item: not null, Length: 0 }, marker + " did not create an empty bullet.");
            Type("A");
            Type("pples");
            Check(
                view.Text == marker + " Apples" && Active() is { Item: not null, Text: "Apples" } && s.Selection.Active == Active().End,
                "Typing the first word lost the bullet or its caret: " + view.Text);
            view.Undo();
            Check(Active() is { Item: not null, Length: 0 }, "Undoing the label also removed the bullet.");
            view.Undo();
            Check(view.Text == "" && Active().Item is null, "Undoing the shortcut did not restore the paragraph.");
            view.Redo();
            view.Redo();
            Check(view.Text == marker + " Apples", "Redo lost the marker or its separator.");

            view.Text = "";
            Type(marker);
            Type(" ");
            Type("Apples");
            Check(view.Text == marker + " Apples" && Active().Text == "Apples", "An explicit space changed the label.");
            view.Text = "Before\r\n\r\nAfter";
            Pos(6);
            Key(VirtualKey.Enter);
            Type(marker + "Apples");
            Check(
                view.Text == "Before\r\n\r\n" + marker + " Apples\r\n\r\nAfter" && Active().Item is not null,
                "A batched text commit lost the bullet between paragraphs: " + view.Text);
        }

        view.Text = "";
        Type("-");
        Type("-");
        Type("-");
        Check(
            view.Text == "---" && s.Document.Parts.Any(p => p.Kind == CanvasParagraphKind.Rule),
            "Three dashes did not create a thematic break.");
        view.Text = "";
        Type("1");
        Type(".");
        Type("5");
        Check(view.Text == "1.5" && Active().Item is null, "Typing a decimal created a numbered list.");
        view.Text = "";
        s.Paste("-literal", markdown: false);
        Check(view.Text == "-literal" && Active().Item is null, "Plain-text paste triggered the typing shortcut.");
        view.Text = "";
        s.BeginComposition();
        s.Compose("-item", false);
        Check(Active() is { Item: not null, Text: "item" }, "The composition preview lost the bullet.");
        s.CancelComposition();
        Check(view.Text == "" && !s.CanUndo, "Cancelling a composed bullet changed the paragraph or history.");
        Console.WriteLine("PASS CanvasImmediateBulletTyping");

        view.Text = "";
        Type("*");
        Type(" ");
        Check(view.Text == "* " && Active().Item is not null && Active().Length == 0, "Asterisk and Space did not start a bullet.");
        Type("Parent");
        Key(VirtualKey.Enter);
        Key(VirtualKey.Tab);
        Check(Active() is { Depth: 2, Length: 0 } && s.Document.Parts[0].Depth == 1, "Tab did not nest the empty bullet.");
        Key(VirtualKey.Tab, shift: true);
        Check(view.Text == "* Parent\n* " && Active().Depth == 1, "Shift+Tab did not restore the empty sibling.");
        Key(VirtualKey.Tab);
        Type("x");
        Check(view.Text == "* Parent\n  * x" && Active().Text == "x", "Typing in the empty child changed its nesting or list spacing.");
        Key(VirtualKey.Back);
        Check(Active() is { Depth: 2, Length: 0 }, "Removing the label lost the child item.");
        Key(VirtualKey.Tab, shift: true);
        Check(view.Text == "* Parent\n* " && Active().Depth == 1, "The empty child could not be outdented after erasing its label.");
        Console.WriteLine("PASS CanvasEmptyBulletNestingAndAsteriskShortcut");

        const string optionalLabel = "(Optional) Open a followup issue";
        const string optionalTask = @"- [ ] \(Optional) Open a followup issue";
        view.Text = "";
        foreach (var ch in "- [ ] " + optionalLabel)
        {
            Type(ch.ToString());
        }

        Check(
            view.Text == optionalTask && Active().TaskOffset == 3 && Active().Text == optionalLabel,
            "The typed task did not round-trip its leading parenthesis.");
        view.Text = "";
        Type(@"* [X] \(Optional) Open a followup issue");
        Check(
            view.Text == "* [X] \\" + optionalLabel && Active().Text == optionalLabel,
            "A single text commit lost the task or doubled its escape.");
        view.Text = "";
        s.Paste(optionalTask, markdown: false);
        Check(view.Text == optionalTask && Active().TaskOffset == 3, "Pasting GitHub's task into an empty paragraph lost its checkbox.");
        s.Select(Active().Start, Active().Start + 1);
        Check(s.Copy()?.Text == "(", "Copying the first visible character included the escape.");
        Console.WriteLine("PASS CanvasParenthesizedTaskLabel");

        const string tasks = "- [x] Parent\n  - [ ] **Nested**\n\n    Follow-up text\n  - Plain bullet";
        var completed = tasks.Replace("[ ]", "[x]", StringComparison.Ordinal);
        view.Text = tasks;
        var continuation = s.Document.Parts.Single(p => p.Text == "Follow-up text");
        Pos(continuation.Start + 3);
        var taskCaret = s.Selection;
        Key(VirtualKey.Space, control: true);
        Check(view.Text == completed && s.Selection == taskCaret, "Ctrl+Space did not check the nested task from its continuation.");
        view.Undo();
        Check(view.Text == tasks && s.Selection == taskCaret, "Undo lost the task marker or caret.");
        var nested = s.Document.Parts.Single(p => p.Text == "Nested");
        Pos(nested.End);
        Key(VirtualKey.Space, control: true);
        var taskMenu = view.ContextMenuAt(new Point(), keyboard: true)!;
        var taskCommand = taskMenu.Items.OfType<ToggleMenuFlyoutItem>()
            .Single(i => AutomationProperties.GetAutomationId(i) == "ToggleTask");
        Check(
            taskCommand.IsChecked && taskCommand.KeyboardAcceleratorTextOverride == "Ctrl+Space",
            "The task context menu missed its state or shortcut.");
        var listMenu = view.CreateListStyleFlyout();
        listMenu.ShowAt(view);
        await WaitFor(() => listMenu.IsOpen, () => "The Lists menu did not open.");
        taskCommand = listMenu.Items.OfType<ToggleMenuFlyoutItem>().Single(i => AutomationProperties.GetAutomationId(i) == "ToggleTask");
        ((IToggleProvider)FrameworkElementAutomationPeer.CreatePeerForElement(taskCommand)!.GetPattern(PatternInterface.Toggle)).Toggle();
        listMenu.Hide();
        await WaitFor(() => view.Text == tasks, () => "The Lists command did not uncheck the task.");
        Pos(s.Document.Parts.Single(p => p.Text == "Plain bullet").End);
        Check(!view.HandleKey(VirtualKey.Space, true, false) && view.Text == tasks, "A plain nested bullet toggled its parent task.");
        Pos(s.Document.Parts.Single(p => p.Text == "Parent").End);
        view.IsReadOnly = true;
        Check(!view.HandleKey(VirtualKey.Space, true, false) && view.Text == tasks, "Ctrl+Space edited a read-only task.");
        view.IsReadOnly = false;
        Console.WriteLine("PASS CanvasTaskCheckboxKeyboardAndMenus");

        view.Text = "Move **this** to here.";
        s.Select(5, 9);

        Point Character(int at)
        {
            var rect = view.Layout!.Rectangles(at, at + 1).First();
            return new(rect.X + rect.Width / 4, rect.Y + rect.Height / 2);
        }

        var press = Character(6);
        var drop = Character(s.Document.Text.IndexOf("here", StringComparison.Ordinal));
        view.BeginSelectionGesture(press, false);
        view.UpdateSelectionGesture(drop);
        view.EndSelectionGesture(drop, false);
        Check(
            view.Text == "Move  to **this**here." && s.Copy()?.Text == "this",
            "Selected text drag lost its formatting or drop position: " + view.Text);
        view.Undo();
        Check(view.Text == "Move **this** to here." && s.Selection == new CanvasSelection(5, 9), "A drag was not one undo.");
        view.BeginSelectionGesture(press, false);
        view.UpdateSelectionGesture(drop);
        view.EndSelectionGesture(drop, true);
        Check(view.Text == "Move **this** to **this**here.", view.Text);
        view.Undo();
        view.BeginSelectionGesture(press, false);
        view.UpdateSelectionGesture(drop);
        Key(VirtualKey.Escape);
        view.EndSelectionGesture(drop, false);
        Check(view.Text == "Move **this** to here." && s.Copy()?.Text == "this", "Escape committed a drag.");
        Console.WriteLine("PASS CanvasDragSelectedText");


        const string pipe = "| Name | Value |\r\n|:---|---:|\r\n| **One** | a\\|b |\r\n| Two | line<br />two |";
        foreach (var field in new[] { "| A |\n|---|", "|A|\n|---|" })
        {
            view.Text = field;
            Pos(1);
            Type(" ");
            Type("word");
            Check(Active().Text == "A word" && s.Selection.Active == Active().End, "A space typed in a cell was lost: " + view.Text);
        }

        view.Text = pipe;

        CanvasParagraph Cell(int row, int column)
        {
            return s.Document.Parts.Single(p => p.Table is not null && p.Row == row && p.Column == column);
        }

        Pos(Cell(0, 1).Start);
        Key(VirtualKey.Down);
        Check(Active() == Cell(1, 1), "Down from the header missed the next row.");
        Key(VirtualKey.Down);
        Check(Active() == Cell(2, 1), "Down changed columns.");
        Key(VirtualKey.Down);
        Check(Active() == Cell(2, 1) && s.Selection.Active >= Cell(2, 1).Start + 5, "Down skipped the second line in a cell.");
        Key(VirtualKey.Up);
        Key(VirtualKey.Up);
        Check(Active() == Cell(1, 1), "Up missed the previous row.");
        var hover = view.Layout!.Bounds(Cell(1, 1));
        view.HoverDocument(new(hover.X + hover.Width / 2, hover.Y + 3));
        Check(
            view.RowHandle.Visibility == Visibility.Visible && view.ColumnHandle.Visibility == Visibility.Visible,
            "Table edge commands are hidden.");
        var flyout = (MenuFlyout)view.ColumnHandle.Flyout;
        flyout.ShowAt(view.ColumnHandle);
        await WaitFor(
            () => flyout.Items.OfType<MenuFlyoutItem>().Any(i => AutomationProperties.GetAutomationId(i) == "InsertColumnLeft"),
            () => "The column handle had no actions.");
        Invoke(flyout.Items.OfType<MenuFlyoutItem>().Single(i => AutomationProperties.GetAutomationId(i) == "InsertColumnLeft"));
        await WaitFor(() => s.Document.Parts.Count(p => p.Row == 0) == 3, () => "Clicking Insert column failed: " + view.Text);
        flyout.Hide();
        Check(Active() == Cell(1, 1) && Cell(1, 2).Text == "a|b", "Inserted column lost its neighbor.");
        view.Undo();

        bool Change(TablePart axis, TableChange op, int target)
        {
            return s.ChangeTable(Active(), axis, op, target);
        }

        Check(
            Change(TablePart.Column, TableChange.Move, 0)
            && view.Text.StartsWith("| Value | Name |\r\n|---:|:---|")
            && view.Text.Contains("| a\\|b | **One** |"), view.Text);
        Check(Change(TablePart.Column, TableChange.Delete, 0) && Cell(1, 0).Text == "One", view.Text);
        view.Undo();
        view.Undo();
        Check(Change(TablePart.Row, TableChange.Insert, 2) && Active() == Cell(2, 1), view.Text);
        Type("added");
        Check(Change(TablePart.Row, TableChange.Move, 1) && Cell(1, 1).Text == "added", view.Text);
        Check(Change(TablePart.Row, TableChange.Delete, 1) && view.Text == pipe, "Row operations changed other cells: " + view.Text);
        view.Text = "A | B\n---|---\none | two";
        Pos(Cell(0, 0).Start);
        Check(
            Change(TablePart.Column, TableChange.Insert, 0) && Cell(0, 0).Length == 0 && Cell(1, 1).Text == "one",
            "The empty first column of an unframed table was mistaken for an outer pipe: " + view.Text);
        view.Text = "<table><tr><th>A</th><th>B</th></tr><tr><td rowspan='2'><b>one</b></td><td>x</td></tr><tr><td>y</td></tr></table>";
        Pos(Cell(1, 1).Start);
        Check(Change(TablePart.Row, TableChange.Insert, 2) && Cell(1, 0).RowSpan == 3 && Cell(3, 1).Text == "y", view.Text);
        Check(Change(TablePart.Row, TableChange.Delete, 2) && Cell(1, 0).RowSpan == 2, view.Text);
        Pos(Cell(0, 1).Start);
        Check(Change(TablePart.Column, TableChange.Move, 0) && Cell(1, 1).RowSpan == 2, view.Text);
        Console.WriteLine("PASS CanvasTableArrowsAndStructure");

        var page = new Samples.MarkdownEditorExample { Width = 640 };
        this._window.Content = page;
        var editor = (MarkdownEditor)page.FindName("Editor");
        await WaitFor(() => editor.Layout is not null, () => "The source sample did not load.");
        var edit = Visuals<AppBarButton>(page).Single(b => AutomationProperties.GetAutomationId(b) == "CanvasEditSource");
        Check(
            !Visuals<TextBox>(page).Any(box => AutomationProperties.GetAutomationId(box) == "CanvasMarkdownSource"),
            "The sample created its source editor before opening source mode.");
        const string raw = "# One\r\n\r\nTwo\n\nThree";
        editor.Text = raw;
        var stylePicker = (DropDownButton)page.FindName("ParagraphStyles");
        await VerifyEditorMenuFocus(page, editor, stylePicker);
        editor.SetCaretFromSourceOffset(raw.IndexOf("One", StringComparison.Ordinal));
        Check(Equals(stylePicker.Content, "Heading 1"), "The bound style picker missed the heading.");
        editor.SetCaretFromSourceOffset(raw.IndexOf("Two", StringComparison.Ordinal));
        Check(Equals(stylePicker.Content, "Paragraph"), "The bound style picker missed the paragraph.");
        Invoke(edit);
        var sourceBox = (TextBox)page.FindName("SourceEditor");
        await WaitFor(
            () => sourceBox.ActualHeight > 300 && sourceBox.Visibility == Visibility.Visible,
            () => "Source did not occupy the document area.");
        Check(sourceBox.AcceptsReturn && sourceBox.SelectionStart == "# One\r\r".Length, "Source opened at the wrong caret.");
        sourceBox.SelectedText = "New\r\r";
        Invoke((AppBarButton)page.FindName("ApplySourceButton"));
        await WaitFor(() => editor.Visibility == Visibility.Visible, () => "Source did not apply.");
        Check(editor.Text == "# One\r\n\r\nNew\r\n\r\nTwo\n\nThree", "Source editing changed unrelated line endings: " + editor.Text);
        editor.Undo();
        Check(editor.Text == raw, "Source edit was not one undo.");
        Invoke(edit);
        await WaitFor(() => sourceBox.Visibility == Visibility.Visible, () => "Source did not reopen.");
        sourceBox.Text = "Discard";
        Invoke((AppBarButton)page.FindName("CloseSourceButton"));
        await WaitFor(() => editor.Visibility == Visibility.Visible, () => "Cancel did not restore the document.");
        Check(editor.Text == raw, "Cancel changed the formatted document.");
        this._window.Content = view;
        await WaitFor(() => view.Layout is not null, () => "Canvas did not return after the source test.");
        Console.WriteLine("PASS CanvasMultilineSourceEditing");
    }
}
