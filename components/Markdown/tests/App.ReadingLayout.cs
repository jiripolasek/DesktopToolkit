// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task ReadingLayout()
    {
        const string prose
            = "Alpha beta gamma delta epsilon zeta eta theta iota kappa lambda mu nu xi omicron pi rho sigma tau upsilon phi chi psi omega. "
              + "Alpha beta gamma delta epsilon zeta eta theta iota kappa lambda mu nu xi omicron pi rho sigma tau upsilon phi chi psi omega.";
        var view = new MarkdownEditor { Width = 1200, Height = 480, Text = prose + "\n\n```\ncode\nmore\n```" };
        this._window.Content = view;
        await WaitFor(
            () => view.Layout?.Boxes.Count > 1,
            () => "The reading sample did not load: "
                  + (view.Layout is null ? "no layout" : string.Join(" / ", view.Layout.Boxes.Select(b => b.Part.Text))));

        Rect Box(string text)
        {
            return view.Layout!.Boxes.First(b => b.Part.Text.StartsWith(text, StringComparison.Ordinal)).Bounds;
        }

        // A limited text column is centered, and the full width returns when the limit is cleared.
        var full = Box("Alpha");
        view.MaxContentWidth = 600;
        await WaitFor(
            () => view.Layout is { } layout && layout.Boxes.Count > 1 && Box("Alpha").Width <= 600,
            () => "The text column ignored the limit.");
        var limited = Box("Alpha");
        var right = view.ActualWidth - limited.Right;
        Check(
            limited.Width == view.MaxContentWidth
            && limited.Left > full.Left + 200
            && limited.Height > full.Height
            && Math.Abs(limited.Left - MarkdownCanvasLayout.GripSize - right) <= 1,
            $"The limited column was not centered: {limited} in {view.ActualWidth}");
        view.HoverDocument(new(limited.Left + 20, limited.Top + 4));
        Check(
            view.BlockHandle.Visibility == Visibility.Visible && Canvas.GetLeft(view.BlockHandle) + view.BlockHandle.Width <= limited.Left,
            "The grip did not follow the centered column.");
        view.MaxContentWidth = double.PositiveInfinity;
        await WaitFor(
            () => view.Layout is { Boxes.Count: > 1 } && Box("Alpha").Left == full.Left,
            () => "Clearing the limit did not restore the width.");

        // The viewer centers the column between its own margins.
        var reader = new MarkdownViewer { Width = 1200, Height = 300, Text = prose, MaxContentWidth = 600 };
        this._window.Content = reader;
        var surface = await WaitForReader(reader);
        var readerColumn = surface.Layout!.Boxes[0].Bounds;
        var readerRight = reader.ActualWidth - readerColumn.Right;
        Check(
            Math.Abs(readerColumn.Left - readerRight) <= 1
            && readerColumn.Width == limited.Width
            && readerColumn.Height == limited.Height
            && readerColumn.Top == limited.Top,
            $"The viewer column {readerColumn} should be centered in {reader.ActualWidth} DIPs with the editor's text metrics {limited}.");
        reader.MaxContentWidth = double.PositiveInfinity;
        await WaitFor(
            () => surface.Layout?.Boxes.FirstOrDefault()?.Bounds.Width > 900, () => "Clearing the viewer limit did not restore the width.");
        this._window.Content = view;
        await WaitFor(() => view.Layout is { Boxes.Count: > 1 }, () => "The editor did not return.");
        // The line spacing scale stretches prose but leaves code alone.
        var prose1 = Box("Alpha").Height;
        var code1 = Box("code").Height;
        view.RenderResources = new ResourceDictionary { ["LineSpacingScale"] = 2d };
        await WaitFor(
            () => view.Layout is { Boxes.Count: > 1 } && Box("Alpha").Height > prose1 * 1.7, () => "Line spacing did not scale prose.");
        Check(Math.Abs(Box("code").Height - code1) < 1, "Line spacing changed code blocks.");
        view.RenderResources = null;

        // (+) on the nearest row and column boundary inserts there.
        const string table = "| A | B |\n| --- | --- |\n| 1 | 2 |\n\nTail";
        view.LoadSource(table);
        await WaitFor(() => view.Layout?.Boxes.Any(b => b.Part.Text == "1") == true, () => "The table did not load.");
        var cell = Box("1");
        view.HoverDocument(new(cell.Right - 4, cell.Bottom - 4));
        var row = view.RowInsertHandle;
        var column = view.ColumnInsertHandle;
        Check(
            row.Visibility == Visibility.Visible
            && column.Visibility == Visibility.Visible
            && Math.Abs(Canvas.GetTop(row) + row.Height / 2 - cell.Bottom) < 1
            && Math.Abs(Canvas.GetLeft(column) + column.Width / 2 - cell.Right) < 1, "The (+) handles were not on the nearest boundaries.");
        var grid = view.Layout!.Boxes.Where(b => b.Part.Table is not null).Select(b => b.Bounds).Aggregate((a, b) =>
        {
            a.Union(b);
            return a;
        });
        Check(
            Math.Abs(Canvas.GetTop(column) + column.Height / 2 - grid.Top) < 3 && Canvas.GetLeft(row) + row.Width > grid.Left - 2,
            $"The (+) handles were not on the table edge: row {Canvas.GetLeft(row)}, column {Canvas.GetTop(column)}, table {grid}; "
            + string.Join(
                " | ",
                view.Handles.Where(h => h.Visibility == Visibility.Visible).Select(h =>
                    $"{Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(h)} {Canvas.GetLeft(h)},{Canvas.GetTop(h)} {h.Width}x{h.Height}")));
        view.ShowInsertMark(TablePart.Row);
        Check(
            view.InsertMark is { } line && Math.Abs(line.Y + 1 - cell.Bottom) < 1 && line.Width > cell.Width,
            "Hovering the row (+) did not mark its boundary.");
        view.ShowInsertMark(null);
        Check(view.InsertMark is null, "The insertion mark stayed after the pointer left.");
        var plus = new Point(Canvas.GetLeft(row) + row.Width / 2, Canvas.GetTop(row) + row.Height / 2);
        view.HoverDocument(plus);
        Check(
            row.Visibility == Visibility.Visible && Math.Abs(Canvas.GetTop(row) + row.Height / 2 - cell.Bottom) < 1,
            "Pointing at the (+) moved or hid it.");
        Check(
            view.InsertAtBoundary(TablePart.Row)
            && view.Text.Split('\n').Length == table.Split('\n').Length + 1
            && view.Text.IndexOf("| 1 | 2 |", StringComparison.Ordinal) < view.Text.IndexOf("\nTail", StringComparison.Ordinal) - 12,
            "The row was not inserted below: " + view.Text);
        view.Undo();
        Check(view.Text == table, "Inserting a row did not undo.");
        view.HoverDocument(new(cell.Right - 4, cell.Bottom - 4));
        // Cell 1 is in the first column, so its right boundary lies between A and B.
        Check(
            view.InsertAtBoundary(TablePart.Column)
            && view.Text.Split('\n')[0] == "| A |  | B |"
            && view.Text.Split('\n')[2] == "| 1 |  | 2 |", "The column was not inserted between A and B: " + view.Text);
        view.Undo();
        Check(view.Text == table, "Inserting a column did not undo.");

        // A header row cannot get a row above it, and read-only tables have no (+).
        var head = Box("A");
        view.HoverDocument(new(head.Left + 14, head.Top + 12));
        var model = row.Visibility == Visibility.Collapsed || Math.Abs(Canvas.GetTop(row) + row.Height / 2 - head.Top) > 1;
        Check(
            model && column.Visibility == Visibility.Visible && Math.Abs(Canvas.GetLeft(column) + column.Width / 2 - head.Left) < 1,
            "The header row offered an insertion above it, or the left column boundary was missing.");
        // Selecting across cells covers the rectangle between them, and Copy takes those cells.
        view.LoadSource("| A | B | C |\n| --- | --- | --- |\n| 1 | 2 | 3 |\n| 4 | 5 | 6 |");
        await WaitFor(() => view.Layout?.Boxes.Any(b => b.Part.Text == "5") == true, () => "The range table did not load.");
        var doc = view.Session.Document;
        var two = doc.Parts.First(p => p.Text == "2");
        var four = doc.Parts.First(p => p.Text == "4");
        view.Session.Select(two.Start, four.End);
        Check(
            MarkdownTableClipboard.CellRange(doc, view.Session.Selection) is { Top: 1, Left: 0, Bottom: 3, Right: 2 },
            "The cell range did not span 2 to 4.");
        Check(
            view.Session.Copy() is { } copied && copied.Text.ReplaceLineEndings("\n") == "1\t2\n4\t5",
            "Copy did not take the cell rectangle.");
        view.Session.Select(two.Start, two.End);
        Check(MarkdownTableClipboard.CellRange(doc, view.Session.Selection) is null, "A selection inside one cell became a cell range.");
        view.LoadSource(table);
        await WaitFor(() => view.Layout?.Boxes.Any(b => b.Part.Text == "1") == true, () => "The table did not reload.");
        view.IsReadOnly = true;
        view.HoverDocument(new(cell.Left + 4, cell.Top + 4));
        Check(row.Visibility == Visibility.Collapsed && column.Visibility == Visibility.Collapsed, "A read-only table showed (+) handles.");
    }
}
