// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Markdig.Extensions.DefinitionLists;
using Markdig.Syntax;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private const string GlossaryHtml = "# Field glossary\n\n<dl>\n<div id='route'><dt>Transect</dt><dt>Survey route</dt>"
                                        + "<dd><p>A fixed route walked on <em>each visit</em>.</p><p>Record the conditions before starting.</p></dd></div>\n"
                                        + "<div id='plot'><dt>Quadrat</dt><dd>A marked plot used to count plants.</dd>"
                                        + "<dd>See the <a href='https://example.org/guide'>sampling guide</a>.</dd></div>\n</dl>";

    private const string GlossaryMarkdown = "# Field glossary\n\nTransect\nSurvey route\n: A fixed route walked on *each visit*.\n\n"
                                            + "    Record the conditions before starting.\n\nQuadrat\n:   A marked plot used to count plants.\n"
                                            + "~   See the [sampling guide][guide].\n\n[guide]: https://example.org/guide";

    private static void DeleteHtmlBlankAfterDefinitionList(MarkdownEditor view)
    {
        const string glossary = "### Field glossary\n\n<dl>\n<dt>Transect</dt>\n"
                                + "<dd>A fixed route walked on each visit so the counts can be compared.</dd>\n<dt>Quadrat</dt>\n"
                                + "<dd><p>A small marked plot used to count <em>every</em> plant in one area.</p></dd>\n</dl>";
        const string notation = "Field notation\n\nWater is H<sub>2</sub>O.";
        var session = view.Session;

        CanvasParagraph Description()
        {
            return session.Document.Parts.Last(p => p.Kind == CanvasParagraphKind.DefinitionDescription);
        }

        CanvasParagraph Notation()
        {
            return session.Document.Parts.Single(p => p.Text == "Field notation");
        }

        int Blank()
        {
            return session.Document.Parts.Single(p => p.Length == 0).Start;
        }

        foreach (var separator in new[] { "", "\r\n\r\n" })
        {
            var list = glossary.ReplaceLineEndings(separator.Length == 0 ? "\n" : "\r\n");
            var original = list + separator + "<p></p>" + separator + notation;
            var expected = list + separator + notation;
            foreach (var (key, fromBlank, previous) in new[]
                     {
                         (VirtualKey.Back, true, true), (VirtualKey.Delete, true, false), (VirtualKey.Delete, false, true),
                         (VirtualKey.Back, false, false)
                     })
            {
                view.Text = original;

                int Neighbor()
                {
                    return previous ? Description().End : Notation().Start;
                }

                var caret = fromBlank ? Blank() : Neighbor();
                session.Select(caret, caret);
                Check(
                    view.HandleKey(key, false, false) && view.Text == expected && session.Document.Parts.All(p => p.Length != 0),
                    key + " left the blank paragraph or changed the surrounding source: " + view.Text);
                var after = Neighbor();
                Check(
                    session.Selection == new CanvasSelection(after, after)
                    && Description().Runs.Any(r => r.Text == "every" && r.Style.HasFlag(MarkdownStyle.Italic)),
                    "Deleting the HTML paragraph changed the caret or formatting of the last definition.");
                view.Undo();
                Check(
                    view.Text == original && session.Selection == new CanvasSelection(caret, caret),
                    "Undo did not restore the empty HTML paragraph and caret.");
                view.Redo();
                Check(
                    view.Text == expected && session.Selection == new CanvasSelection(after, after),
                    "Redo did not restore the deletion and caret.");
            }
        }

        view.Text = glossary + "<P class='empty'> \t</P><p></p>" + notation;
        var first = session.Document.Parts.First(p => p.Length == 0);
        session.Select(first.Start, first.Start);
        view.HandleKey(VirtualKey.Delete, false, false);
        Check(
            view.Text == glossary + "<p></p>" + notation && session.Selection.Active == Blank(),
            "Deleting one of two empty HTML paragraphs should leave the caret in the other.");

        foreach (var (original, key, expected) in new[]
                 {
                     ("<p></p>\n\n" + glossary, VirtualKey.Back, glossary), (glossary + "<p></p>", VirtualKey.Delete, glossary),
                     ("<p></p>", VirtualKey.Delete, "")
                 })
        {
            view.Text = original;
            var caret = Blank();
            session.Select(caret, caret);
            view.HandleKey(key, false, false);
            Check(
                view.Text == expected && session.Selection.Active == Math.Max(0, caret - 1),
                key + " failed to remove an empty HTML paragraph at the document boundary: " + view.Text);
        }

        view.Text = "<div><b>Before</b><p></p><i>After</i></div>";
        session.Select(Blank(), Blank());
        view.HandleKey(VirtualKey.Delete, false, false);
        Check(
            session.Document.Text == "Before\nAfter" && view.Text == "<div><b>Before</b><p><i>After</i></p></div>",
            "Removing an empty paragraph joined the inline text on its two sides.");

        const string heading = "### Field notation";
        foreach (var eol in new[] { "\n", "\r\n" })
        {
            var gap = eol + eol;
            var list = glossary.ReplaceLineEndings(eol);
            var original = list + gap + heading;
            var wrapped = list.Replace("<dd><p>A small", "<dd>A small", StringComparison.Ordinal)
                .Replace("area.</p></dd>", "area.</dd>", StringComparison.Ordinal);
            view.Text = wrapped + gap + heading;
            session.Select(Description().End, Description().End);
            for (var i = 0; i < 3; i++)
            {
                view.HandleKey(VirtualKey.Enter, false, false);
            }

            var exited = list + gap + gap + heading;
            Check(
                view.Text == exited && session.Selection.Active == Blank() && Notation().Heading == 3,
                "Exiting the last definition lost the following heading or inserted a raw HTML paragraph: " + view.Text);
            foreach (var key in new[] { VirtualKey.Delete, VirtualKey.Back })
            {
                if (key == VirtualKey.Back)
                {
                    session.Select(Notation().Start, Notation().Start);
                }

                view.HandleKey(key, false, false);
                Check(
                    view.Text == original && Notation().Heading == 3 && session.Selection.Active == Notation().Start,
                    "Deleting the empty paragraph removed the heading marker: " + view.Text);
                view.Undo();
                Check(view.Text == exited && Notation().Heading == 3, "Undo after deleting a blank demoted its heading.");
            }
        }

        var degraded = glossary + "<p></p>" + notation;
        view.Text = degraded;
        var label = Notation();
        var paragraph = label.Block!;
        session.Select(label.Start + 3, label.Start + 3);
        Check(
            paragraph.Parent is null
            && paragraph.Selection == new CanvasSelection(label.Start, label.End)
            && view.Formatting.CanChangeParagraphStyle,
            "Text after the closing list tag had no independent formatting or block selection.");
        view.SetHeadingLevel(3);
        Check(
            view.Text == glossary + "<p></p>\n\n### " + notation
            && Notation().Heading == 3
            && session.Selection.Active == Notation().Start + 3,
            "Restoring the heading altered the glossary or moved its caret: " + view.Text);
        view.Undo();
        Check(
            view.Text == degraded && session.MoveBlock(Notation().Block!, Description().Definition!.Entry.Parent!.Index),
            "The paragraph after the list could not move independently.");
        Check(
            Notation().End < Description().Start && Description().Definition!.Entry.Parent!.HtmlTag?.Name == "dl",
            "Moving the paragraph carried the definition list along.");
        view.Undo();
        Check(
            view.Text == degraded && session.Selection.Active == Notation().Start + 3,
            "Undo did not restore the original compact markup and caret.");
        session.Select(Notation().Start + 8, Notation().Start + 8);
        view.HandleKey(VirtualKey.Enter, false, false);
        Check(
            view.Text == glossary + "<p></p>\n\nField no\n\ntation\n\nWater is H<sub>2</sub>O."
            && session.Document.PartAt(session.Selection.Active) is { Text: "tation", Block.Parent: null },
            "Enter in recovered text did not create two independent paragraphs: " + view.Text);
        Console.WriteLine("PASS DeleteHtmlBlankAfterDefinitionList");
    }

    private async Task CanvasDefinitions(MarkdownEditor view)
    {
        var s = view.Session;

        CanvasParagraph Active()
        {
            return s.Document.PartAt(s.Selection.Active);
        }

        void Key(VirtualKey key, bool shift = false)
        {
            Check(view.HandleKey(key, false, shift), key.ToString());
        }

        void At(string text, int offset = 0)
        {
            var part = s.Document.Parts.Single(p => p.Text == text);
            s.Select(part.Start + offset, part.Start + offset);
        }

        void Expect(CanvasParagraphKind kind, string text)
        {
            Check(
                Active().Kind == kind && Active().Text == text,
                $"Expected {kind} [{text}]. Found {Active().Kind} [{Active().Text}] at {s.Selection.Active} in [{view.Text}].");
        }

        const CanvasParagraphKind term = CanvasParagraphKind.DefinitionTerm;
        const CanvasParagraphKind description = CanvasParagraphKind.DefinitionDescription;
        var definitions = new MarkdownConfiguration();
        definitions.ReadFeatures |= MarkdownFeatures.DefinitionLists;
        definitions.WriteFeatures |= MarkdownFeatures.DefinitionLists;
        view.Configuration = null;
        DeleteHtmlBlankAfterDefinitionList(view);
        view.Text = GlossaryMarkdown;
        Check(
            !s.Document.Parts.Any(p => p.Definition is not null) && !view.Document.SyntaxTree!.Descendants<DefinitionList>().Any(),
            "GitHub mode interpreted an extension marker.");
        view.Configuration = definitions;
        Check(
            view.Text == GlossaryMarkdown && view.Document.SyntaxTree!.Descendants<DefinitionList>().Any(),
            "Opting in did not use the Markdig extension.");
        foreach (var sample in new[] { GlossaryMarkdown, GlossaryHtml })
        {
            view.Text = sample;
            var parts = s.Document.Parts.Where(p => p.Definition is not null).ToArray();
            Check(
                parts.Select(p => p.Text).SequenceEqual(
                    new[]
                    {
                        "Transect", "Survey route", "A fixed route walked on each visit.", "Record the conditions before starting.",
                        "Quadrat", "A marked plot used to count plants.", "See the sampling guide."
                    }), "Definition field text or paragraph boundaries differed: " + s.Document.Text);
            Check(
                parts.Select(p => p.Kind).SequenceEqual(new[] { term, term, description, description, term, description, description })
                && parts[0].Definition!.Entry == parts[3].Definition!.Entry
                && parts[2].Definition == parts[3].Definition
                && parts[5].Definition != parts[6].Definition
                && parts[4].Definition!.Entry == parts[6].Definition!.Entry
                && parts[6].Markup.Any(m => m.Address == "https://example.org/guide")
                && parts[2].Runs.Any(r => r.Style.HasFlag(MarkdownStyle.Italic)),
                "The editor lost an alias, alternate description, link, or emphasis.");
            At("Survey route", 3);
            var selection = s.Selection;
            var entry = Active().Definition!.Entry;
            Check(
                Active().Block!.Scopes.Contains(entry)
                && s.MoveBlock(entry, 1)
                && s.Document.Parts[1].Text == "Quadrat"
                && Active().Text == "Survey route", "Moving an entry detached its fields or caret: " + view.Text);
            view.Undo();
            Check(view.Text == sample && s.Selection == selection, "Undo changed the original spelling or selection after reordering.");
        }

        view.Text = "<dl>\r\n\r\n<dt>One<dt>Alias<dd>First<dd>Second\r\n\r\n<dt>Two<dd>Third</dl>";
        Check(
            s.Document.Parts.Count(p => p.Definition?.Term == true) == 3
            && s.Document.Parts[^1].Text == "Third"
            && s.Document.Parts[0].Definition!.Entry == s.Document.Parts[3].Definition!.Entry,
            "Omitted HTML end tags or blank lines lost fields.");
        view.Text = "Alias\n:literal\n\n~~~md\nTerm\n: value\n~~~";
        Check(
            !s.Document.Parts.Any(p => p.Definition is not null) && s.Document.Parts[^1].Text.Contains(": value"),
            "A literal colon or fenced example became a definition.");
        Console.WriteLine("PASS DefinitionDialectsAndWholeEntryMoves");

        foreach (var extended in new[] { false, true })
        {
            view.Configuration = extended ? definitions : null;
            view.Text = "";
            var styles = view.CreateParagraphStyleFlyout();
            styles.ShowAt(view);
            await WaitFor(
                () => styles.Items.OfType<MenuFlyoutItem>().Any(i => AutomationProperties.GetAutomationId(i) == "DefinitionList"),
                () => "The definition list command did not open.");
            Invoke(styles.Items.OfType<MenuFlyoutItem>().Single(i => AutomationProperties.GetAutomationId(i) == "DefinitionList"));
            styles.Hide();
            await WaitFor(() => Active().Kind == term, () => "The style command did not create a term: " + view.Text);
            s.Replace("Delta");
            Expect(term, "Delta");
            Key(VirtualKey.Enter);
            Expect(description, "");
            s.Replace("First");
            Key(VirtualKey.Enter);
            Expect(description, "");
            s.Replace("Second");
            Expect(description, "Second");
            Check(
                extended
                    ? view.Text == "Delta\n:   First\n\n    Second"
                    : view.Text == "<dl><dt>Delta</dt><dd><p>First</p><p>Second</p></dd></dl>",
                "Unexpected authored spelling: " + view.Text);
            At("Second", 3);
            Key(VirtualKey.Enter, true);
            Expect(description, "Sec\nond");
            view.Undo();
            At("Second", 6);
            var saved = view.Text;
            Key(VirtualKey.Enter);
            Key(VirtualKey.Enter);
            Expect(term, "");
            s.Replace("Echo");
            Check(
                !view.Text.Contains(CanvasDefinitionField.EmptyInline) && s.Document.Text == "Delta\nFirst\nSecond\nEcho\n",
                "The new entry retained draft content or discarded a paragraph: " + view.Text);
            view.Undo();
            Expect(term, "");
            Key(VirtualKey.Enter);
            Expect(CanvasParagraphKind.Paragraph, "");
            s.Replace("After");
            Check(
                s.Document.Text == "Delta\nFirst\nSecond\nAfter"
                && view.Text.StartsWith(extended ? saved : saved[..^5], StringComparison.Ordinal),
                "The empty term did not exit into an independent paragraph: " + view.Text);
            view.Text = "Keep **bold**";
            view.InsertDefinitionList();
            Expect(description, "");
            Check(
                s.Document.Parts[0].Runs.Any(r => r.Text == "bold" && r.Style.HasFlag(MarkdownStyle.Bold)),
                "Converting a paragraph lost inline formatting.");
            s.Replace("Main");
            s.AddDefinitionField(Active().Definition!, true);
            Expect(term, "");
            s.Replace("Alias");
            s.AddDefinitionField(Active().Definition!, false);
            Expect(description, "");
            s.Replace("Alternative");
            Check(
                s.Document.Text == "Keep bold\nAlias\nMain\nAlternative" && Active().Definition!.Entry.DefinitionFields!.Count == 4,
                view.Text);
            At("Alias");
            Key(VirtualKey.Enter);
            Expect(description, "Main");
            At("Keep bold");
            var label = Active();
            s.Select(label.Start, label.End);
            Key(VirtualKey.Back);
            Expect(term, "");
            s.Replace("Replacement");
            Check(s.Document.Text == "Replacement\nAlias\nMain\nAlternative", "Replacing a whole term damaged its entry: " + view.Text);
        }

        Console.WriteLine("PASS DefinitionAuthoringAndKeyboardInBothFormats");

        foreach (var extended in new[] { false, true })
        {
            view.Configuration = extended ? definitions : null;
            var original = extended ? "Oak\r\n: **bold**" : "<dl><dt>Oak</dt><dd id='note'><strong>bold</strong></dd></dl>";
            view.Text = original;
            At("bold", 2);
            Key(VirtualKey.Enter);
            var halves = s.Document.Parts.Skip(1).ToList();
            Check(
                halves.Count == 2
                && halves[0].Text == "bo"
                && halves[1].Text == "ld"
                && halves[0].Definition == halves[1].Definition
                && halves.All(p => p.Runs.All(r => r.Style.HasFlag(MarkdownStyle.Bold)))
                && s.Selection.Active == halves[1].Start, "Splitting formatted definition text lost its boundaries: " + view.Text);
            view.Undo();
            Check(view.Text == original, "Undo did not restore the formatted field and its attributes.");
            At("bold", 4);
            Key(VirtualKey.Enter);
            Key(VirtualKey.Back);
            Expect(description, "bold");
            Check(
                s.Document.Parts.Count == 2 && !view.Text.Contains(CanvasDefinitionField.EmptyInline),
                "Backspace left an empty draft paragraph.");
            view.Text = extended ? "Oak\n:   " : "<dl><dt>Oak</dt><dd></dd></dl>";
            At("Oak");
            Key(VirtualKey.Enter);
            Key(VirtualKey.Enter, true);
            Expect(description, "\n");
            s.Replace("Text");
            Expect(description, "\nText");
        }

        view.Text = "> Oak\r\n> : First";
        At("First", 5);
        Key(VirtualKey.Enter);
        s.Replace("Second");
        Expect(description, "Second");
        Check(
            view.Text == "> Oak\r\n> : First\r\n>\r\n>     Second" && Active().Definition == s.Document.Parts[1].Definition,
            "A paragraph split escaped its blockquote: " + view.Text);
        foreach (var source in new[]
                 {
                     "A\n: body\n\nB\n: next", "> A\n> : body\n>\n> B\n> : next",
                     "<dl id='terms' class='glossary'><dt>A</dt><dd>body</dd><dt>B</dt><dd>next</dd></dl>"
                 })
        {
            view.Text = source;
            At("body", 4);
            Key(VirtualKey.Enter);
            Key(VirtualKey.Enter);
            Expect(term, "");
            Key(VirtualKey.Enter);
            Expect(CanvasParagraphKind.Paragraph, "");
            s.Replace("Between");
            Check(
                s.Document.Text == "A\nbody\nBetween\nB\nnext"
                && (!source.StartsWith('>') || view.Document.SyntaxTree!.Single() is QuoteBlock),
                "Exiting a new entry in the middle misplaced the paragraph or its neighbors: " + view.Text);
            if (source.StartsWith('<'))
            {
                Check(
                    view.Text.Split("glossary").Length == 3 && view.Text.Split("terms").Length == 2,
                    "Splitting the list lost its class or duplicated its id.");
            }
        }

        foreach (var source in new[]
                 {
                     "A\n:   alpha\n\n    - inner\n\n    ~~~cs\n    code\n    ~~~\n\nB\n:   beta",
                     "<dl><dt>A</dt><dd>alpha<ul><li>inner</li></ul><pre>code</pre></dd><dt>B</dt><dd>beta</dd></dl>"
                 })
        {
            view.Text = source;
            var fields = s.Document.Parts;
            Check(
                fields[2].Kind == CanvasParagraphKind.List
                && fields[3].Kind == CanvasParagraphKind.Code
                && fields[2].Depth > fields[1].Depth
                && fields[3].Depth == fields[1].Depth
                && s.MoveBlock(fields[0].Definition!.Entry, 1)
                && s.Document.Text == "B\nbeta\nA\nalpha\ninner\ncode", "Reordering detached a list or code block from its definition.");
            view.Undo();
            Check(view.Text == source, "Undo changed nested definition markup.");
        }

        Console.WriteLine("PASS DefinitionRichSplitsJoinsAndNestedBlocks");

        view.Text = "Term\n: body";
        At("body", 2);
        s.Replace("X");
        view.Configuration = null;
        view.Undo();
        Check(
            view.Text == "Term\n: body" && view.Selection.ActiveSourceOffset == 9,
            "Undo after switching dialects lost the source position.");
        view.Configuration = definitions;
        view.Redo();
        Expect(description, "boXdy");
        var peer = (MarkdownCanvasAutomationPeer)FrameworkElementAutomationPeer.CreatePeerForElement(view);
        var termNode = peer.Nodes.Single(n => n.GetName() == "Term, Term");
        var definitionNode = peer.Nodes.Single(n => n.GetName() == "Description, boXdy");
        Check(
            termNode.ParentNode == definitionNode.ParentNode && definitionNode.TextRange.GetText(-1) == "boXdy",
            "Automation did not group a term with its description.");
        Console.WriteLine("PASS DefinitionSnapshotModeHistoryAndAutomation");

        var viewer = new MarkdownViewer { Width = 450, Height = 350 };
        this._window.Content = viewer;
        await WaitFor(() => viewer.IsLoaded, () => "Definition viewer failed to load.");
        viewer.ApplyTemplate();
        var reader = await WaitForReader(viewer);
        foreach (var sample in new[] { GlossaryMarkdown, GlossaryHtml })
        {
            var snapshot = MarkdownDocumentSnapshot.Parse(
                sample, sample == GlossaryMarkdown ? definitions.ReadFeatures : MarkdownFeatures.GitHub);
            viewer.Document = snapshot;
            await WaitForReader(viewer);
            var rows = reader.Layout!.Boxes;
            Check(
                viewer.Document == snapshot
                && rows.Count == 8
                && rows[1].Layout.GetFontWeight(0).Weight >= 700
                && rows[2].Layout.GetFontWeight(0).Weight >= 700
                && rows[3].Origin.X > rows[1].Origin.X
                && rows[3].Origin.X == rows[4].Origin.X
                && rows[^1].Part.Markup.Any(m => m.Address == "https://example.org/guide"),
                "The glossary lost term weight, indentation, or a link.");
        }

        viewer.Text = "Original\n: untouched";
        await WaitForReader(viewer);
        Check(reader.Layout!.Boxes.Count == 1, "The snapshot leaked its extension flag.");
        viewer.Configuration = definitions;
        await WaitForReader(viewer);
        Check(reader.Layout!.Boxes.Count == 2 && viewer.Text == "Original\n: untouched", "The dialect toggle rewrote the source.");
        viewer.Text = "<dl></dl>";
        await WaitForReader(viewer);
        Check(reader.Session.Document.Text.Length == 0, "Empty glossary markup was visible.");
        viewer.Text = CanvasDefinitionField.EmptyInline + "\n:   word<br />wrap\n\n    <br />";
        await WaitForReader(viewer);
        var draft = reader.Layout!.Boxes;
        Check(
            draft.Count == 3 && draft[0].Part.Text == "" && draft[1].Part.Text == "word\nwrap" && draft[2].Part.Text == "\n",
            "A draft term or a hard break became visible source.");
        this._window.Content = view;
        view.Configuration = null;
        await WaitFor(() => view.IsLoaded, () => "Editor did not return after the definition viewer.");
        Console.WriteLine("PASS NativeDefinitionViewer");
    }
}
