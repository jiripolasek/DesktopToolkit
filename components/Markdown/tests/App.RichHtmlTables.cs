// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task RichHtmlTableCellsAndCaptions()
    {
        const string firstRow = "<tr id='rich'><td align='right'><p>First</p><p>Second <b>bold</b></p>"
                                + "<ul><li>Third</li></ul></td><td>Before<table><caption>Inner</caption><tr><td>Nested</td></tr></table>After</td></tr>";
        const string lastRow = "<tr><td>Left</td><td>Right</td></tr>";
        const string source = "<table><caption><em>Coverage</em></caption><tr><th colspan='2'>Sites</th></tr>"
                              + firstRow
                              + lastRow
                              + "</table>";
        var editor = new MarkdownEditor { Text = source, Width = 540, Height = 480 };
        this._window.Content = editor;
        await WaitFor(
            () => editor.Layout?.Boxes.Count == 11, () => "The rich table editor did not arrange: " + editor.Session.Document.Text);
        var session = editor.Session;

        CanvasParagraph Part(string text)
        {
            return session.Document.Parts.Single(p => p.Text == text);
        }

        var first = Part("First");
        var second = Part("Second bold");
        var third = Part("Third");
        var nested = Part("Nested");
        var caption = Part("Coverage");
        var layout = editor.Layout!;
        Check(
            first.Cell == second.Cell
            && second.Cell == third.Cell
            && third.Marker.Length > 0
            && nested.Table!.ParentCell == Part("Before").Cell
            && caption.CaptionFor == first.Table, session.Document.Text);
        var cells = first.Table!.Cells;
        Check(
            cells.Count == 5 && cells[0].ColumnSpan == 2 && session.Document.Text.Contains("First\nSecond bold\nThird"),
            session.Document.Text);
        var firstBox = layout.Bounds(first);
        var secondBox = layout.Bounds(second);
        Check(
            layout.Bounds(caption).Bottom <= layout.CellBounds(cells[0]).Top
            && firstBox.Bottom <= secondBox.Top + .01
            && layout.Hit(new(secondBox.Left + 12, secondBox.Top + 6)).Part == second
            && layout.CellBounds(Part("Before")).Contains(new(layout.Bounds(nested).X + 1, layout.Bounds(nested).Y + 1)),
            "A cell block or nested table lacked its own hit target.");
        var peer = (MarkdownCanvasAutomationPeer)FrameworkElementAutomationPeer.CreatePeerForElement(editor)!;
        var grids = peer.Nodes.Where(n => n.Kind == AutomationControlType.Table).ToArray();
        var grid = (IGridProvider)grids.Single(n => n.ParentNode is null);
        Check(
            grids.Length == 2
            && grid.RowCount == 3
            && grid.ColumnCount == 2
            && peer.RangeFromChild(grid.GetItem(1, 0)).GetText(-1) == "First\nSecond bold\nThird",
            "UI Automation split one rich cell into several grid items.");
        session.Select(second.Start + 7, second.End);
        session.Replace("changed");
        Check(editor.Text == source.Replace("<b>bold</b>", "<b>changed</b>"), editor.Text);
        editor.Undo();
        second = Part("Second bold");
        session.Select(second.Start + 2, second.Start + 2);
        editor.HandleKey(VirtualKey.Tab, false, false);
        Check(session.Document.PartAt(session.Selection.Active) == Part("Before"), "Tab did not reach the next cell.");
        editor.HandleKey(VirtualKey.Tab, false, true);
        Check(
            session.Document.PartAt(session.Selection.Active) == Part("First"),
            "Shift+Tab did not reach the first paragraph of the previous cell.");
        var before = Part("Before");
        session.Select(before.Start, before.Start);
        editor.HandleKey(VirtualKey.Tab, false, false);
        Check(session.Document.PartAt(session.Selection.Active) == Part("Nested"), "Tab did not enter the nested grid.");
        editor.HandleKey(VirtualKey.Tab, false, false);
        Check(session.Document.PartAt(session.Selection.Active) == Part("Left"), "Tab returned to a cell it had already visited.");
        var after = Part("After");
        session.Select(after.Start + 2, after.Start + 2);
        editor.HandleKey(VirtualKey.Tab, false, false);
        Check(session.Document.PartAt(session.Selection.Active) == Part("Left"), "Tab after the inner table moved backward into it.");
        session.Select(after.Start, after.Start);
        editor.HandleKey(VirtualKey.Tab, false, true);
        Check(
            session.Document.PartAt(session.Selection.Active) == Part("Nested"), "Shift+Tab after the inner table skipped its last cell.");
        session.Select(second.Start + 2, second.Start + 2);
        Check(
            session.ChangeTable(second, TablePart.Row, TableChange.Move, 2)
            && editor.Text == source.Replace(firstRow + lastRow, lastRow + firstRow)
            && session.Selection.Active == Part("Second bold").Start + 2,
            "Moving the rich row changed its content, spans, or caret: " + editor.Text);
        editor.Undo();
        nested = Part("Nested");
        session.Select(nested.Start + 1, nested.Start + 1);
        Check(
            session.ChangeTable(nested, TablePart.Row, TableChange.Move, 2, nested.Table!.ParentCell)
            && editor.Text == source.Replace(firstRow + lastRow, lastRow + firstRow)
            && session.Selection.Active == Part("Nested").Start + 1, "Moving the containing table row lost the caret in the nested table.");
        editor.Undo();
        second = Part("Second bold");
        session.Select(second.Start, second.Start);
        session.Delete(false);
        Check(editor.Text == source.Replace("<p>First</p><p>Second", "<p>FirstSecond"), editor.Text);
        editor.Undo();
        session.Select(Part("First").Start + 2, Part("Second bold").Start + 3);
        session.Replace("X");
        Check(editor.Text == source.Replace("<p>First</p><p>Second", "<p>FiXond"), editor.Text);
        editor.Undo();
        Check(session.AddCellParagraph(Part("First").Cell!), "The rich cell did not accept another paragraph.");
        session.Replace("Fourth");
        Check(editor.Text == source.Replace("</ul></td>", "</ul><p>Fourth</p></td>"), editor.Text);
        session.Load(source);
        session.Select(Part("Nested").Start, Part("Nested").End);
        session.Replace("Edited");
        Check(editor.Text == source.Replace("<td>Nested</td>", "<td>Edited</td>"), editor.Text);
        await RichHtmlCellClipboard(editor);
        RichHtmlTableMoves(editor);
        var viewer = new MarkdownViewer { Text = source, Width = 540, Height = 480 };
        this._window.Content = viewer;
        var surface = await WaitForReader(viewer);
        var boxes = surface.Layout!.Boxes;
        var firstCell = boxes.Single(b => b.Part.Text == "First").Part.Cell;
        Check(
            boxes.Where(b => b.Part.Cell == firstCell).Select(b => b.Part.Text).SequenceEqual(new[] { "First", "Second bold", "Third" })
            && boxes.Single(b => b.Part.Text == "Third").Part.Marker.Length > 0
            && boxes.Count(b => b.Part.Text is "Coverage" or "Inner" or "Nested") == 3,
            "The viewer lost captions, a nested cell or the list marker.");
        const string split = "<table><tr><td>\n\n**Mapped** paragraph\n\n- alpha\n- beta\n\n</td><td>Static</td></tr></table>";
        session.Load(split);
        var formatted = Part("Mapped paragraph");
        Check(
            formatted.Cell == Part("beta").Cell
            && formatted.Cell != Part("Static").Cell
            && formatted.Runs[0].Style.HasFlag(MarkdownStyle.Bold), "Blank lines broke the HTML table around embedded Markdown.");
        session.Select(formatted.Start, formatted.Start + 6);
        session.Replace("Updated");
        Check(session.Document.Source == split.Replace("**Mapped**", "**Updated**"), session.Document.Source);
        viewer.Text = split;
        await WaitForReader(viewer);
        Check(
            surface.Layout!.Boxes.Single(b => b.Part.Text == "Mapped paragraph").Part.Cell is not null,
            "The cell lost its embedded Markdown.");
        viewer.Text = "<table><tr><td><p align='center'>Centered</p><p>Plain</p></td></tr></table>";
        await WaitForReader(viewer);
        var pair = surface.Layout!.Boxes;
        Check(
            pair.Count == 2
            && pair[0].Layout.HorizontalAlignment == Microsoft.Graphics.Canvas.Text.CanvasHorizontalAlignment.Center
            && pair[1].Layout.HorizontalAlignment == Microsoft.Graphics.Canvas.Text.CanvasHorizontalAlignment.Left,
            "Paragraph alignment leaked to its sibling.");
        Console.WriteLine("PASS RichHtmlTableCellsAndCaptions");
    }

    private static async Task RichHtmlCellClipboard(MarkdownEditor editor)
    {
        var session = editor.Session;

        CanvasParagraph Part(string value)
        {
            return session.Document.Parts.Single(p => p.Text == value);
        }

        session.Load("**first**\n\n_second_");
        session.Select(0, session.Document.Text.Length);
        var clipboard = session.Copy()!.Package(null).GetView();
        const string body = "<p id='lead'><i>left right</i></p>";
        const string source = "<table><caption>Words</caption><tr><td rowspan='2'>"
                              + body
                              + "</td><td>Other</td></tr><tr><td>Tail</td></tr></table>";
        session.Load(source);
        var at = Part("left right").Start + 5;
        session.Select(at, at);
        await editor.PasteAsync(clipboard);
        var pasted = "<p id='lead'><i>left </i><strong>first</strong></p>"
                     + session.Document.Newline
                     + "<p><em>second</em><i>right</i></p>";
        Check(
            editor.Text == source.Replace(body, pasted)
            && Part("left first").Cell == Part("secondright").Cell
            && Part("left first").RowSpan == 2
            && session.Selection.Active == Part("secondright").Start + 6,
            "Rich paste did not keep the two formatted paragraphs in the merged cell: " + editor.Text);
        editor.Undo();
        Check(editor.Text == source && session.Selection == new CanvasSelection(at, at) && !session.CanUndo, editor.Text);

        const string pair = "<p id='a'>LeftAA</p><p align='right'>BBRight</p>";
        session.Load(source.Replace(body, pair));
        var selection = new CanvasSelection(Part("BBRight").Start + 2, Part("LeftAA").Start + 4);
        session.Select(selection.Anchor, selection.Active);
        await editor.PasteAsync(clipboard);
        pasted = "<p id='a'>Left<strong>first</strong></p>" + session.Document.Newline + "<p align='right'><em>second</em>Right</p>";
        Check(editor.Text == source.Replace(body, pasted) && session.Selection.Active == Part("secondRight").Start + 6, editor.Text);
        editor.Undo();
        Check(
            editor.Text == source.Replace(body, pair) && session.Selection == selection && !session.CanUndo,
            "Undo lost the original paragraph attributes or directed selection.");

        session.Load(source.Replace(body, "leftright"));
        at = Part("leftright").Start + 4;
        session.Select(at, at);
        session.Paste("- Alpha\n- Beta", markdown: true);
        var cell = Part("left").Cell!;
        Check(
            cell.Content.OfType<CanvasParagraph>().Select(p => p.Text).SequenceEqual(new[] { "left", "Alpha", "Beta", "right" })
            && Part("Alpha").Marker.Length > 0
            && Part("Beta").Marker.Length > 0
            && !editor.Text.Contains("<br"), "A pasted list acquired formatting line breaks or escaped its original cell: " + editor.Text);
        editor.Undo();
        Check(editor.Text == source.Replace(body, "leftright") && session.Selection == new CanvasSelection(at, at), editor.Text);

        const string markdown = "<table><tr><td>\r\n\r\nFirst\r\n\r\nSecond\r\n\r\n</td><td>Other</td></tr></table>";
        session.Load(markdown);
        selection = new CanvasSelection(Part("Second").Start + 3, Part("First").Start + 2);
        session.Select(selection.Anchor, selection.Active);
        session.Paste("X", markdown: false, plainText: true);
        Check(
            editor.Text == markdown.Replace("First\r\n\r\nSecond", "FiXond") && Part("FiXond").Cell != Part("Other").Cell,
            "Plain paste left a selected Markdown paragraph boundary in its HTML cell: " + editor.Text);
        editor.Undo();
        Check(editor.Text == markdown && session.Selection == selection, editor.Text);
        await editor.PasteAsync(clipboard);
        Check(
            editor.Text == markdown.Replace("First\r\n\r\nSecond", "Fi<strong>first</strong>\r\n\r\n<em>second</em>ond")
            && Part("Fifirst").Cell == Part("secondond").Cell
            && Part("secondond").Runs[0].Style.HasFlag(MarkdownStyle.Italic)
            && session.Selection.Active == Part("secondond").Start + 6,
            "Rich Markdown paste lost its cell, block or inline formatting: " + editor.Text);
        editor.Undo();
        Check(editor.Text == markdown && session.Selection == selection && !session.CanUndo, editor.Text);
    }

    private static void RichHtmlTableMoves(MarkdownEditor editor)
    {
        var session = editor.Session;

        CanvasParagraph Part(string value)
        {
            return session.Document.Parts.Single(p => p.Text == value);
        }

        const string a = "<td data-side='a'><p>A</p><p><b>Detail</b></p></td>";
        const string b = "<td data-side='b'><table><tr><td>B</td></tr></table></td>";
        const string c = "<td>C</td>";
        const string d = "<td>D</td>";
        const string source = "<table><caption>Sites</caption><tr>" + a + b + "</tr><tr>" + c + d + "</tr></table>";
        session.Load(source);
        var at = Part("Detail").Start + 2;
        session.Select(at, at);
        Check(
            session.ChangeTable(Part("Detail"), TablePart.Column, TableChange.Move, 1)
            && editor.Text == source.Replace(a + b, b + a).Replace(c + d, d + c)
            && session.Selection.Active == Part("Detail").Start + 2, "Moving a column lost a nested cell or its source: " + editor.Text);
        editor.Undo();
        Check(editor.Text == source && session.Selection == new CanvasSelection(at, at), editor.Text);

        const string spanning = "<table><tbody><tr><td>A</td></tr><tr><td rowspan='0'><p>B</p></td></tr></tbody></table>";
        session.Load(spanning);
        Check(
            !session.ChangeTable(Part("B"), TablePart.Row, TableChange.Move, 0) && editor.Text == spanning && !session.CanUndo,
            "Moving a span to the top of its row group silently displaced another cell.");
        Check(
            session.ChangeTable(Part("B"), TablePart.Row, TableChange.Insert, 2)
            && editor.Text == spanning.Replace("</tbody>", "<tr></tr></tbody>")
            && Part("B").RowSpan == 2
            && Part("B").Table!.Cells.Count == 2, "Appending a row duplicated a cell covered by rowspan=0: " + editor.Text);
        editor.Undo();
        Check(editor.Text == spanning && !session.CanUndo, editor.Text);

        const string shorter = "<table><tr><td>A</td></tr><tr><td><p>B</p></td><td>C</td></tr></table>";
        session.Load(shorter);
        Check(
            !session.ChangeTable(Part("B"), TablePart.Column, TableChange.Move, 1) && editor.Text == shorter && !session.CanUndo,
            "A column moved in only one of the two rows.");
    }
}
