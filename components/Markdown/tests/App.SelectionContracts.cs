// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private static Task PublicSelectionContracts(MarkdownEditor editor)
    {
        const string source = "## Header\r\n\r\nA **bold** word \U0001F680.";
        editor.LoadSource(source);
        var doc = editor.Document;
        var anchor = source.IndexOf("word", StringComparison.Ordinal) + 2;
        var active = source.IndexOf("Header", StringComparison.Ordinal) + 1;
        var events = new List<MarkdownSelection>();
        var boundSelections = new List<MarkdownSelection>();
        editor.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(editor.Selection))
            {
                boundSelections.Add(editor.Selection);
            }
        };
        editor.SelectionChanged += (_, _) =>
        {
            var selection = editor.Selection;
            Check(
                selection.Document == editor.Document && selection.ActiveSourceOffset <= editor.Text.Length,
                "The selection callback read endpoints from a different revision.");
            events.Add(selection);
        };
        editor.DocumentChanged += (_, _) => Check(
            editor.Selection.Document == editor.Document, "DocumentChanged read the previous selection revision.");

        Check(editor.TrySetSelection(new(doc, anchor, active)), "A host could not set a backward selection.");
        var saved = editor.Selection;
        Check(
            saved.AnchorSourceOffset == anchor
            && saved.ActiveSourceOffset == active
            && saved.IsBackward
            && !saved.IsCollapsed
            && events.Count == 1
            && editor.Formatting.HeadingLevel == 2, "The active heading or directed source range was lost.");
        Check(boundSelections.Single() == saved, "The binding and event observed different selections.");
        Check(
            editor.TrySetSelection(saved) && events.Count == 1 && !editor.Formatting.CanUndo,
            "An identical selection generated an edit or notification.");
        Check(
            editor.TrySetSelection(new(doc, active, anchor))
            && events.Count == 2
            && !editor.Selection.IsBackward
            && editor.Formatting.BlockKind == MarkdownBlockKind.Paragraph, "Reversing the same extent failed to publish the moving end.");
        editor.SetCaretFromSourceOffset(anchor);
        Check(
            events.Count == 3
            && editor.Selection.IsCollapsed
            && editor.Selection.ActiveSourceOffset == anchor
            && boundSelections.SequenceEqual(events), "Collapsing a stationary caret published the wrong change.");
        editor.IsReadOnly = true;
        Check(
            editor.TrySetSelection(saved)
            && editor.Selection.IsBackward
            && editor.Selection.ActiveSourceOffset == active
            && editor.Text == source, "Read-only mode could not restore the selection.");
        editor.IsReadOnly = false;
        var rocket = source.IndexOf("\U0001F680", StringComparison.Ordinal);
        Check(
            editor.TrySetSelection(new(doc, rocket + 1, rocket + 2))
            && editor.Selection.AnchorSourceOffset == rocket
            && editor.Selection.ActiveSourceOffset == rocket + 2, "A host range split a surrogate pair.");

        editor.TrySetSelection(saved);
        var count = events.Count;
        editor.Session.Replace("replacement");
        Check(
            events.Count == count + 1 && editor.Selection.IsCollapsed && !editor.TrySetSelection(saved) && events.Count == count + 1,
            "A committed replacement failed to invalidate exactly one selection revision.");
        editor.Undo();
        Check(
            events.Count == count + 2
            && editor.Text == source
            && editor.Selection.IsBackward
            && editor.Selection.AnchorSourceOffset == anchor
            && editor.Selection.ActiveSourceOffset == active
            && !editor.TrySetSelection(saved), "Undo failed to restore the direction or accepted the old revision with identical source.");
        editor.Redo();
        Check(events.Count == count + 3 && editor.Selection.IsCollapsed, "Redo failed to publish the committed caret.");

        editor.LoadSource("alpha");
        editor.SetCaretFromSourceOffset(2);
        var beforeIme = editor.Selection;
        count = events.Count;
        editor.Session.BeginComposition();
        editor.Session.Compose("XYZ", false);
        Check(
            editor.Selection == beforeIme && !editor.TrySetSelection(beforeIme) && events.Count == count && editor.Text == "alpha",
            "IME preedit leaked a transient selection or accepted an external restore.");
        editor.Session.CancelComposition();
        Check(editor.Selection.ActiveSourceOffset == 2 && events.Count == count, "Cancelling IME published a phantom caret move.");
        editor.Input.Text = "X";
        Check(
            !editor.TrySetSelection(beforeIme) && editor.Text == "alpha" && events.Count == count,
            "A restore redirected pending keyboard input.");
        editor.FlushInput();
        Check(editor.Text == "alXpha" && events.Count == count + 1, "The pending input did not commit at its original caret.");

        const string folded
            = "<details><summary>First</summary><p>one</p></details>\n\n<details><summary>Second</summary><p>two</p></details>";
        editor.LoadSource(folded);
        var ends = new MarkdownSelection(
            editor.Document, folded.IndexOf("two", StringComparison.Ordinal) + 2, folded.IndexOf("one", StringComparison.Ordinal) + 1);
        count = events.Count;
        Check(
            editor.TrySetSelection(ends)
            && editor.Session.Document.Disclosures.All(d => d.Expanded)
            && events.Count == count + 1
            && editor.Selection.AnchorSourceOffset == ends.AnchorSourceOffset
            && editor.Selection.ActiveSourceOffset == ends.ActiveSourceOffset
            && !editor.Formatting.CanUndo, "Restoring across closed details published intermediate selections or changed the source.");

        editor.Configuration = new();
        editor.LoadSource("---\ntitle: test\n---\n\nBody");
        var metadata = new MarkdownSelection(editor.Document, 11, 12);
        editor.Configuration.FrontMatterVisibility = MarkdownFrontMatterVisibility.Viewer;
        count = events.Count;
        Check(!editor.TrySetSelection(metadata) && events.Count == count, "A hidden metadata range moved the selection.");

        editor.LoadSource("<details><summary>More</summary><p>hidden before table</p></details>\n\n| A | B | C |\n|---|---|---|\n| cell |");
        var cells = editor.Session.Document.Parts.Where(p => p.Row == 1 && p.Column > 0).ToArray();
        Check(cells.Length == 2, "The sample did not produce both empty cells.");
        editor.Session.Select(cells[1].Start, cells[0].Start);
        var emptyCells = editor.Selection;
        editor.SetCaretFromSourceOffset(2);
        Check(
            emptyCells.IsBackward
            && !emptyCells.IsCollapsed
            && editor.TrySetSelection(emptyCells)
            && editor.Session.Selection == new CanvasSelection(cells[1].Start, cells[0].Start),
            "Empty cells sharing a source position lost their selection.");
        count = events.Count;
        editor.Session.SetDisclosure(editor.Session.Document.Disclosures.Single(), true);
        var shiftedCells = editor.Session.Document.Parts.Where(p => p.Row == 1 && p.Column > 0).ToArray();
        Check(
            events.Count == count && editor.Session.Selection == new CanvasSelection(shiftedCells[1].Start, shiftedCells[0].Start),
            "Expanding an earlier section changed the selected cells.");
        editor.SetCaretFromSourceOffset(2);
        Check(
            editor.TrySetSelection(emptyCells)
            && editor.Session.Selection == new CanvasSelection(shiftedCells[1].Start, shiftedCells[0].Start),
            "Expanding an earlier section collapsed the range between empty cells.");

        editor.LoadSource("<details><p>body</p></details>");
        var summary = editor.Selection;
        count = events.Count;
        Check(
            editor.TrySetSelection(summary) && !editor.Session.Document.Disclosures.Single().Expanded && events.Count == count,
            "Restoring the implicit summary expanded its body.");

        editor.LoadSource("");
        editor.Session.Replace("a", typing: true);
        Check(editor.TrySetSelection(editor.Selection), "The current caret could not be restored.");
        editor.Session.Replace("b", typing: true);
        editor.Undo();
        Check(editor.Text.Length == 0, "Restoring an identical caret interrupted typing undo.");

        editor.LoadSource("**only**");
        editor.Session.Select(0, 4, entireDocument: true);
        var all = editor.Selection;
        editor.SetCaretFromSourceOffset(3);
        Check(
            all.IsEntireDocument && editor.TrySetSelection(all) && editor.Session.Copy()?.Markdown == "**only**",
            "Select All lost its source semantics.");
        editor.Session.Replace("next");
        Check(editor.Text == "next", "Restoring Select All left the enclosing bold markup behind.");
        editor.Undo();
        Check(editor.Text == "**only**" && editor.Selection.IsEntireDocument, "Undo lost the explicit Select All range.");
        editor.Redo();
        Check(
            editor.Text == "next" && editor.Selection.IsCollapsed && !editor.Selection.IsEntireDocument,
            "Redo marked a single caret as Select All.");
        editor.Undo();
        editor.InsertTable();
        var cell = editor.Selection;
        var cellRange = editor.Session.Selection;
        editor.SetCaretFromSourceOffset(0);
        Check(
            !cell.IsEntireDocument && editor.TrySetSelection(cell) && editor.Session.Selection == cellRange,
            "The table command's selected header inherited the old Select All range.");
        editor.LoadSource("one two");
        editor.SetCaretFromSourceOffset(4);
        count = events.Count;
        Check(
            editor.HandleKey(Windows.System.VirtualKey.Left, control: false, shift: true)
            && events.Count == count + 1
            && editor.Selection.IsBackward
            && editor.Selection.AnchorSourceOffset == 4
            && editor.Selection.ActiveSourceOffset == 3, "Shift+Left did not publish the fixed anchor and moving caret.");
        editor.SelectionChanged += (_, _) =>
        {
            if (editor.Selection.ActiveSourceOffset == 1)
            {
                editor.SetCaretFromSourceOffset(5);
            }
        };
        editor.SetCaretFromSourceOffset(1);
        Check(
            editor.Selection.IsCollapsed && editor.Selection.ActiveSourceOffset == 5 && events[^1].ActiveSourceOffset == 5,
            "A reentrant host selection was overwritten.");
        return Task.CompletedTask;
    }

    private static Task PublicToolbarContracts(MarkdownEditor editor)
    {
        const string source = "### Heading\n\nBody\n\n1. number\n   - bullet\n     - [ ] check\n\n"
                              + "> [!TIP]\n> advice\n\n> quote\n\n~~~Example argument\nfirst code\n~~~\n\n~~~mermaid\nsecond code\n~~~\n\n"
                              + "~~~\nplain code\n~~~\n\n    indented\n\n| Header |\n|---|\n| <h4>cell heading</h4> |\n\n"
                              + "<ol><li>outer<ul><li>inner</li></ul></li></ol>\n\n<pre><code class='language-Foo'>html code</code></pre>";
        editor.LoadSource(source);

        void At(
            string text,
            MarkdownBlockKind kind,
            int level = 0,
            MarkdownListStyle list = MarkdownListStyle.None,
            string? language = null)
        {
            var at = editor.Text.IndexOf(text, StringComparison.Ordinal);
            Check(at >= 0, "Missing toolbar fixture: " + text);
            editor.SetCaretFromSourceOffset(at + 1);
            var state = editor.Formatting;
            Check(
                state.BlockKind == kind && state.HeadingLevel == level && state.ListStyle == list && state.CodeLanguage == language,
                $"{text}: expected {kind}/{level}/{list}/{language}, got {state.BlockKind}/{state.HeadingLevel}/{state.ListStyle}/{state.CodeLanguage}.");
        }

        At("Heading", MarkdownBlockKind.Heading, 3);
        At("Body", MarkdownBlockKind.Paragraph);
        At("number", MarkdownBlockKind.ListItem, list: MarkdownListStyle.Ordered);
        At("bullet", MarkdownBlockKind.ListItem, list: MarkdownListStyle.Unordered);
        At("check", MarkdownBlockKind.ListItem, list: MarkdownListStyle.Task);
        At("advice", MarkdownBlockKind.Alert);
        Check(editor.Formatting.AlertKind == MarkdownAlertKind.Tip, "The typed block lost its alert type.");
        At("quote", MarkdownBlockKind.BlockQuote);
        At("first code", MarkdownBlockKind.CodeBlock, language: "Example");
        var changes = new List<MarkdownFormattingState>();
        editor.FormattingChanged += (_, _) => changes.Add(editor.Formatting);
        At("second code", MarkdownBlockKind.CodeBlock, language: "mermaid");
        Check(changes.Count == 1 && changes[0].CodeLanguage == "mermaid", "A language-only move did not notify the toolbar.");
        Check(editor.SetCodeLanguage("json") && changes[^1].CodeLanguage == "json", "The language setter published stale formatting.");
        editor.Undo();
        Check(changes[^1].CodeLanguage == "mermaid", "Undo left the previous code language in the toolbar.");
        At("plain code", MarkdownBlockKind.CodeBlock);
        At("indented", MarkdownBlockKind.CodeBlock);
        At("Header", MarkdownBlockKind.TableCell);
        At("cell heading", MarkdownBlockKind.Heading, 4);
        At("outer", MarkdownBlockKind.ListItem, list: MarkdownListStyle.Ordered);
        At("inner", MarkdownBlockKind.ListItem, list: MarkdownListStyle.Unordered);
        At("html code", MarkdownBlockKind.CodeBlock, language: "Foo");

        editor.LoadSource(
            "---\ntitle: metadata\n---\n\n<details><summary>disclosure</summary>body</details>\n\n"
            + "<table><caption>caption</caption><tr><td>cell</td></tr></table>\n\n<dl><dt>term</dt><dd>description</dd></dl>\n\n"
            + "ref[^note]\n\n[^note]: footnote body\n\n***\n\n<iframe>fallback</iframe>");
        At("metadata", MarkdownBlockKind.FrontMatter);
        At("disclosure", MarkdownBlockKind.CollapsibleSection);
        At("caption</caption>", MarkdownBlockKind.TableCaption);
        At("term", MarkdownBlockKind.DefinitionTerm);
        At("description", MarkdownBlockKind.DefinitionDescription);
        At("footnote body", MarkdownBlockKind.Footnote);
        At("***", MarkdownBlockKind.ThematicBreak);
        At("fallback", MarkdownBlockKind.Source);

        editor.LoadSource("- [x] checklist\n\n  ~~~ps1\n  nested code\n  ~~~\n\n  continuation");
        At("nested code", MarkdownBlockKind.CodeBlock, list: MarkdownListStyle.Task, language: "ps1");
        At("continuation", MarkdownBlockKind.ListItem, list: MarkdownListStyle.Task);
        editor.IsReadOnly = true;
        At("nested code", MarkdownBlockKind.CodeBlock, list: MarkdownListStyle.Task, language: "ps1");
        Check(!editor.Formatting.CanChangeParagraphStyle, "A read-only toolbar advertised editing.");
        return Task.CompletedTask;
    }
}
