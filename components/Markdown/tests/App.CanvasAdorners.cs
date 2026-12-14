// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Reflection;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task CanvasAdorners(MarkdownEditor view)
    {
        var session = view.Session;
        const string table = "| Name | State |\r\n| :--- | ---: |\r\n| **One** | a\\|b |\r\n| Two | two<br />lines |";
        const string fence = "~~~~mermaid config\r\nflowchart LR\r\n  A --> B\r\n~~~~";
        const string heading = "## Plan";
        const string gap = "\r\n\r\n";
        const string original = heading + gap + table + gap + fence + "\r\n";
        view.Height = 500;
        view.Width = 550;
        view.Text = original;
        view.Reveal(0);
        await WaitFor(
            () => view.Layout?.Boxes.Count == session.Document.Parts.Count && view.ActualHeight >= 495 && view.ScrollOffset == 0,
            () => "Adorner fixture did not arrange.");

        CanvasParagraph Part(string value)
        {
            return session.Document.Parts.Single(p => p.Text == value);
        }

        Point Inside(CanvasParagraph part)
        {
            var box = view.Layout!.Bounds(part);
            return new(box.Left + box.Width / 2, box.Top + box.Height / 2);
        }

        Button[] Grips()
        {
            return view.Handles.Where(h => h != view.RowHandle && h != view.ColumnHandle && h.Visibility == Visibility.Visible).ToArray();
        }

        void SelectWord()
        {
            var plan = Part("Plan");
            session.Select(plan.End, plan.Start + 1);
        }

        SelectWord();
        var selection = session.Selection;
        view.HoverDocument(null);
        Check(view.Handles.All(h => h.Visibility == Visibility.Collapsed), "The caret exposed a mouse handle.");
        view.HoverDocument(Inside(Part("two\nlines")));
        Check(session.Selection == selection && !session.CanUndo && view.Text == original, "Hover moved the caret or edited the document.");
        Check(
            AutomationProperties.GetName(Grips().Single()) == "Move table"
            && AutomationProperties.GetName(view.ColumnHandle).Contains('2')
            && AutomationProperties.GetName(view.RowHandle).Contains('2'), "Hover missed the table corner, row or column.");
        var corner = Grips().Single();
        var cursorProperty = typeof(UIElement).GetProperty("ProtectedCursor", BindingFlags.Instance | BindingFlags.NonPublic)!;

        InputSystemCursorShape? Cursor(Button button)
        {
            return (cursorProperty.GetValue(button) as InputSystemCursor)?.CursorShape;
        }

        void BeginMouseDrag(Button button, Point target, InputSystemCursorShape direction)
        {
            var resting = Cursor(button);
            Check(view.BeginHandleDrag(button) && Cursor(button) == resting, "Pressing a grip changed its cursor before dragging.");
            view.UpdateHandleDrag(new(target.X, target.Y - view.ScrollOffset));
            Check(Cursor(button) == direction, $"The active grip did not show {direction}.");
        }

        var gripIcon = corner.Content;
        var tableBounds = view.Layout!.TableBounds(Part("One").Table!);
        var hovered = view.Layout.Bounds(Part("two\nlines"));

        static Point Center(Button handle)
        {
            return new(Canvas.GetLeft(handle) + handle.Width / 2, Canvas.GetTop(handle) + handle.Height / 2);
        }

        Check(
            Center(corner) == new Point(tableBounds.Left, tableBounds.Top)
            && Center(view.RowHandle) == new Point(tableBounds.Left, hovered.Top + hovered.Height / 2)
            && Center(view.ColumnHandle) == new Point(hovered.Left + hovered.Width / 2, tableBounds.Top),
            "The grips are not centered on the table edges.");
        view.HoverDocument(new(Canvas.GetLeft(view.RowHandle) + 2, Canvas.GetTop(view.RowHandle) + 2));
        Check(AutomationProperties.GetName(view.ColumnHandle).Contains('2'), "Crossing onto the row handle retargeted the cell.");
        var menu = (MenuFlyout)view.ColumnHandle.Flyout;
        menu.ShowAt(view.ColumnHandle);
        await WaitFor(() => menu.Items.OfType<MenuFlyoutItem>().Any(), () => "Hover menu failed to open.");
        view.HoverDocument(Inside(Part("Name")));
        Invoke(menu.Items.OfType<MenuFlyoutItem>().Single(i => AutomationProperties.GetAutomationId(i) == "InsertColumnLeft"));
        await WaitFor(() => session.Document.Parts.Count(p => p.Table != null && p.Row == 0) == 3, () => "Hover command missed the table.");
        Check(Part("State").Column == 2 && Part("Name").Column == 0, "Menu targeted the caret or the cell under the open menu.");
        menu.Hide();
        view.Undo();
        await WaitFor(() => view.Text == original, () => "Table hover edit did not undo.");
        view.HoverDocument(Inside(Part("Plan")));
        await WaitFor(
            () => view.RowHandle.Visibility == Visibility.Collapsed
                  && Grips().Length == 1
                  && AutomationProperties.GetName(Grips()[0]).Contains("Heading"),
            () => "Leaving the table kept its handles: "
                  + string.Join(", ", view.Handles.Where(h => h.Visibility == Visibility.Visible).Select(AutomationProperties.GetName)));
        var cell = Part("One");
        var railX = Canvas.GetLeft(Grips().Single());
        Check(
            Grips().Single() == corner && corner.Content is PathIcon && corner.Content == gripIcon,
            "The heading and table must share their six-dot grip.");
        session.Select(cell.Start, cell.Start);
        Check(
            Canvas.GetLeft(corner) == railX && AutomationProperties.GetName(corner).Contains("Heading"),
            "Moving the caret moved the heading grip.");
        var context = view.ContextMenuAt(Inside(Part("Plan")), keyboard: true)!;
        var commands = context.Items.OfType<MenuFlyoutSubItem>().SelectMany(i => i.Items).OfType<MenuFlyoutItem>()
            .Select(AutomationProperties.GetAutomationId);
        Check(commands.Contains("MoveTableUp") && commands.Contains("InsertRowBelow"), "Keyboard actions followed the mouse.");
        Console.WriteLine("PASS CanvasHoverTargetsAndKeyboardActions");

        SelectWord();
        var grid = cell.Block!;
        var headingRect = view.Layout!.Bounds(Part("Plan"));
        var beforeHeading = new Point(headingRect.Left + 8, headingRect.Top + headingRect.Height / 3);
        var target = view.BlockDropAt(grid, beforeHeading);
        Check(
            target?.Index == 0 && target.Value.Mark.Height == 2 && view.BlockDropAt(grid, Inside(cell)) is null,
            "Whole-table drop targets are wrong.");
        view.HoverDocument(Inside(cell));
        var blockCursor = Cursor(corner);
        BeginMouseDrag(corner, beforeHeading, InputSystemCursorShape.SizeNorthSouth);
        Check(
            view.HandleDropMark is { } preview && preview == target?.Mark && view.Text == original && session.Selection == selection,
            "Preview changed the document or missed its insertion line.");
        Check(
            view.HandleKey(VirtualKey.Escape, false, false)
            && Cursor(corner) == blockCursor
            && !view.FinishHandleDrag(beforeHeading, true)
            && view.Text == original, "Releasing after Escape committed the block move.");
        Check(
            view.BeginHandleDrag(Grips().Single())
            && view.FinishHandleDrag(beforeHeading, true)
            && view.Text == table + gap + heading + gap + fence + "\r\n", "Whole-table drop changed Markdown: " + view.Text);
        Check(
            session.Copy()?.Text == "lan" && session.Selection.Anchor > session.Selection.Active,
            "Reorder lost the directed selection in another block.");
        Check(!session.MoveBlock(grid, 2), "A stale block changed the next document.");
        view.Undo();
        Check(view.Text == original && session.Selection == selection, "Undo did not restore the exact source or selection.");
        view.Redo();
        Check(view.Text.StartsWith(table, StringComparison.Ordinal), "Redo did not restore the table move.");
        view.Undo();
        Check(
            session.MoveBlock(session.Document.Blocks[2], 0) && view.Text == fence + gap + heading + gap + table + "\r\n",
            "Moving a fence changed its bytes.");
        Console.WriteLine("PASS CanvasWholeTableAndFenceReorder");

        view.Undo();
        var firstCell = view.Layout.Bounds(Part("One"));
        var rowTarget = new Point(firstCell.Left + 5, firstCell.Top + 2);
        view.HoverDocument(Inside(Part("Name")));
        var rowCursor = Cursor(view.RowHandle);
        Check(view.BeginHandleDrag(view.RowHandle), "The fixed header grip did not accept a press.");
        view.UpdateHandleDrag(new(rowTarget.X, rowTarget.Y - view.ScrollOffset));
        Check(
            Cursor(view.RowHandle) == rowCursor
            && view.HandleDropMark is null
            && !view.FinishHandleDrag(rowTarget, true)
            && view.Text == original, "Dragging the fixed header advertised or committed a move.");
        view.HoverDocument(Inside(Part("two\nlines")));
        BeginMouseDrag(view.RowHandle, rowTarget, InputSystemCursorShape.SizeNorthSouth);
        Check(
            view.FinishHandleDrag(rowTarget, true) && Cursor(view.RowHandle) == rowCursor && Part("Two").Row == 1 && Part("One").Row == 2,
            "Dragging the hovered row moved a different row.");
        view.Undo();
        view.HoverDocument(Inside(Part("two\nlines")));
        var columnTarget = new Point(firstCell.Left + 3, firstCell.Top + 5);
        var columnCursor = Cursor(view.ColumnHandle);
        BeginMouseDrag(view.ColumnHandle, columnTarget, InputSystemCursorShape.SizeWestEast);
        Check(
            view.FinishHandleDrag(columnTarget, true)
            && Cursor(view.ColumnHandle) == columnCursor
            && Part("State").Column == 0
            && Part("Name").Column == 1, "Dragging the hovered column missed its target.");
        Console.WriteLine("PASS CanvasHoverEdgeDragGestures");

        const string list = "3. [ ] first\n   - nested **bold**\n4. [x] second";
        const string quote = "> [!TIP]\n> One\n>\n> Two";
        view.Text = list + "\n\n" + quote + "\n\nTail";
        foreach (var text in new[] { "Tail", "nested bold", "second" })
        {
            var part = Part(text);
            var inside = Inside(part);
            view.HoverDocument(inside);
            var name = AutomationProperties.GetName(corner);
            Check(name.Contains(text == "Tail" ? "Paragraph" : "List item"), "The grip targeted a different block at " + text);
            foreach (var x in new[] { view.Layout!.Bounds(part).Left, railX + corner.Width + 2, Center(corner).X })
            {
                view.HoverDocument(new(x, inside.Y));
                Check(
                    Grips().Single() == corner
                    && corner.Content == gripIcon
                    && Canvas.GetLeft(corner) == railX
                    && AutomationProperties.GetName(corner) == name, "Crossing the gutter changed the grip for " + text);
            }
        }

        var aboveTail = view.Layout.Bounds(Part("Tail"));
        view.HoverDocument(new(railX, aboveTail.Top - 1));
        Check(
            Grips().Single() == corner && AutomationProperties.GetName(corner).Contains("Paragraph"),
            "The grip vanished in the gap above the paragraph.");
        view.HoverDocument(Inside(Part("second")));
        Check(AutomationProperties.GetName(corner).Contains("List item"), "The task grip must target the item.");
        var gripMenu = (MenuFlyout)corner.Flyout;
        gripMenu.ShowAt(corner);
        await WaitFor(() => gripMenu.Items.OfType<MenuFlyoutSubItem>().Any(), () => "The item grip did not offer its enclosing list.");
        var numbered = gripMenu.Items.OfType<MenuFlyoutSubItem>().Single(i => i.Text.Contains("Numbered"));
        Invoke(numbered.Items.OfType<MenuFlyoutItem>().Single(i => AutomationProperties.GetAutomationId(i) == "SelectBlock"));
        gripMenu.Hide();
        view.HoverDocument(Inside(Part("second")));
        await WaitFor(
            () => AutomationProperties.GetName(corner).Contains("Numbered"), () => "Selecting the list did not target it for dragging.");
        var tail = view.Layout!.Bounds(Part("Tail"));
        Check(
            view.BeginHandleDrag(corner)
            && view.FinishHandleDrag(new(tail.Left, tail.Bottom - 1), true)
            && view.Text == quote + "\n\nTail\n\n" + list, "The selected list did not move intact from the item grip.");
        view.Undo();
        view.HoverDocument(Inside(Part("second")));
        var item = Part("second").Block!.Scopes[^1];
        Check(view.BlockDropAt(item, Inside(Part("Tail"))) is { Parent: null }, "The root did not offer an insertion point for a task.");
        var sibling = view.Layout.Bounds(Part("first"));
        Check(
            view.BeginHandleDrag(corner)
            && view.FinishHandleDrag(new(sibling.Left, sibling.Top + 1), true)
            && view.Text.StartsWith("3. [x] second\n4. [ ] first\n   - nested **bold**", StringComparison.Ordinal),
            "Task item lost its subtree or numbering: " + view.Text);
        var paragraph = Part("Two").Block!;
        Check(
            session.MoveBlock(paragraph, 0) && view.Text.Contains("> [!TIP]\n> Two\n>\n> One", StringComparison.Ordinal),
            "Quote child lost its alert: " + view.Text);
        Check(
            session.MoveBlock(Part("One").Block!.Scopes[0], 0)
            && view.Text.StartsWith("> [!TIP]\n> Two\n>\n> One\n\n3.", StringComparison.Ordinal), "Moving an alert split its container.");
        Console.WriteLine("PASS CanvasNestedBlockReorder");

        const string html = "<table class='matrix'><tr><th rowspan='2'>A</th><td>B</td></tr><tr><td>C</td></tr></table>";
        view.Text = "Before\n\n" + html + "\n\nAfter";
        Check(session.MoveBlock(Part("A").Block!, 2) && view.Text == "Before\n\nAfter\n\n" + html, "Merged HTML table source changed.");
        const string details = "<details>\n<summary>More</summary>\n\n<div align='center'>\n\n## Inside\n\nBody\n\n</div>\n\n</details>";
        view.Text = "Before\n\n" + details + "\n\nAfter";
        Check(
            session.MoveBlock(Part("More").Block!.Scopes[0], 2) && view.Text == "Before\n\nAfter\n\n" + details,
            "Moving Markdown inside HTML detached its opening or closing tag: " + view.Text);
        view.Undo();
        view.SetCaretFromSourceOffset(view.Text.IndexOf("Inside", StringComparison.Ordinal));
        Check(
            session.MoveBlock(Part("Inside").Block!.Scopes[0], 2)
            && view.Text == "Before\n\nAfter\n\n" + details
            && session.Document.Disclosures.Single().Expanded, "Moving an expanded section lost its body or fold state.");
        view.Text = "Alpha\n# Between\nBeta";
        Check(
            session.MoveBlock(Part("Between").Block!, 0) && view.Text == "# Between\nAlpha\n\nBeta",
            "Touching paragraphs coalesced after a move: " + view.Text);
        view.Text = "- Alpha\n\nBetween\n\n- Beta";
        Check(
            session.MoveBlock(Part("Between").Block!, 2)
            && view.Text == "- Alpha\n\n<!-- -->\n\n- Beta\n\nBetween"
            && session.Document.Blocks.Count == 3, "Reordering a paragraph merged its neighboring lists: " + view.Text);
        view.Text = "First\n\n```cs\nunfinished";
        Check(
            !session.MoveBlock(session.Document.Blocks[1], 0) && !session.CanUndo && Part("First").Start == 0,
            "An unclosed fence swallowed the following block.");
        view.Text = "One\n\nTwo\n\n[ref]: https://example.org\n\nThree";
        Check(
            session.MoveBlock(Part("Three").Block!, 0) && view.Text == "Three\n\nOne\n\n[ref]: https://example.org\n\nTwo",
            "Reference definition was overwritten or moved.");
        view.IsReadOnly = true;
        view.HoverDocument(Inside(Part("One")));
        Check(
            view.Handles.All(h => h.Visibility == Visibility.Collapsed) && !session.MoveBlock(Part("One").Block!, 0),
            "Read-only content can be moved.");
        view.IsReadOnly = false;
        view.HoverDocument(null);
        Console.WriteLine("PASS CanvasMarkupBoundariesAndReadOnlyHandles");
        this.CanvasTaskIndent(view);
        await this.CanvasCaretAreaCursor(view);
        this.CanvasSelectionDragFeedback(view);
    }

    private async Task CanvasCaretAreaCursor(MarkdownEditor view)
    {
        const string source = "Read [notes](#target) here.\n\n![Logo](ms-appx:///Assets/StoreLogo.png)\n\n"
                              + "| Place | Time |\n| --- | --- |\n| | Noon |\n\n- [ ] Last item";
        view.LoadSource(source);
        var session = view.Session;
        await WaitFor(() => view.Layout?.Boxes.LastOrDefault()?.Part.Text == "Last item", () => "The cursor fixture did not arrange.");
        var layout = view.Layout!;
        var first = layout.Boxes[0];
        var task = layout.Boxes[^1];

        static Point Center(Rect r)
        {
            return new(r.X + r.Width / 2, r.Y + r.Height / 2);
        }

        var link = first.Part.Text.IndexOf("notes", StringComparison.Ordinal);
        var overLink = Center(layout.Rectangles(link, link + 1).Single());
        var afterText = new Point(first.Bounds.Right - 6, overLink.Y);
        var gap = new Point(afterText.X, (first.Bounds.Bottom + layout.Boxes[1].Bounds.Top) / 2);
        var emptyCell = layout.Boxes.Single(b => b.Part.Cell is not null && b.Part.Length == 0);
        var padding = new Point(emptyCell.Bounds.Right - 7, emptyCell.Bounds.Bottom - 2);
        var below = new Point(afterText.X, task.Bounds.Bottom + 12);
        var checkbox = new Point(task.Bounds.Left + 6, task.Origin.Y + 8);
        var picture = layout.Boxes.Single(b => b.Pictures.Count == 1);
        var onImage = Center(layout.ImageBounds(picture.Part, picture.Pictures[0].Start)!.Value);
        var beam = InputSystemCursorShape.IBeam;
        var hand = InputSystemCursorShape.Hand;
        foreach (var point in new[] { afterText, gap, new Point(2, overLink.Y), padding, below, new Point(checkbox.X, below.Y) })
        {
            Check(view.CursorAt(point, false) == beam, $"Writable document space at {point} lost the I-beam.");
        }

        Check(
            view.CursorAt(onImage, false) is null
            && view.CursorAt(checkbox, false) == hand
            && view.CursorAt(overLink, false) == beam
            && view.CursorAt(overLink, true) == hand
            && view.CursorAt(afterText, true) == beam, "An image, checkbox, or link cursor extended beyond its target.");
        view.SelectPoint(onImage, false);
        Check(view.CursorAt(onImage, false) == InputSystemCursorShape.Arrow, "A selected image did not advertise dragging.");
        view.SelectPoint(padding, false);
        Check(session.Selection.Active == emptyCell.Part.Start, "Cell padding did not place the caret in its cell.");
        view.SelectPoint(afterText, false);
        session.Replace("X");
        Check(view.Text == source.Replace("here.", "here.X"), "Typing after a short line went to the wrong position.");
        view.Undo();
        view.SelectPoint(below, false);
        session.Replace("X");
        Check(view.Text == source + "X", "Typing below the last item changed the wrong text.");
        view.Undo();
        view.IsReadOnly = true;
        Check(
            view.CursorAt(afterText, true) is null && view.CursorAt(below, true) is null && view.CursorAt(overLink, true) == hand,
            "Read-only whitespace acquired an editing cursor.");
        view.IsReadOnly = false;
        view.LoadSource("");
        await WaitFor(
            () => view.Layout?.Boxes is { Count: 1 } boxes && boxes[0].Part.Length == 0, () => "The empty editor did not arrange.");
        Check(view.CursorAt(new(300, 180), false) == beam, "The empty editor did not show an insertion cursor.");
        Console.WriteLine("PASS CanvasCaretAreaCursor");
    }

    private void CanvasSelectionDragFeedback(MarkdownEditor view)
    {
        const string source = "Move **this** to [here](#target).";
        view.LoadSource(source);
        var session = view.Session;
        var badge = Visuals<Border>(view).Single(b => b.Name == "SelectionDragBadge");
        var label = Visuals<TextBlock>(badge).Single(t => t.Name == "PART_DragLabel");
        var cursorProperty = typeof(UIElement).GetProperty("ProtectedCursor", BindingFlags.Instance | BindingFlags.NonPublic)!;

        InputSystemCursorShape? Cursor()
        {
            return (cursorProperty.GetValue(view.RowHandle.Parent) as InputSystemCursor)?.CursorShape;
        }

        Point Character(int at)
        {
            var rect = view.Layout!.Rectangles(at, at + 1).Single();
            return new(rect.X + rect.Width / 4, rect.Y + rect.Height / 2);
        }

        var press = Character(6);
        var link = Character(session.Document.Text.IndexOf("here", StringComparison.Ordinal));
        var drop = Character(1);
        var selected = new CanvasSelection(9, 5);
        session.Select(selected.Anchor, selected.Active);
        Check(
            view.CursorAt(press, false) == InputSystemCursorShape.Arrow && view.CursorAt(drop, false) == InputSystemCursorShape.IBeam,
            "The resting arrow did not match the selected glyphs.");
        view.BeginSelectionGesture(press, false);
        view.UpdateSelectionGesture(new(press.X + 1, press.Y));
        Check(badge.Visibility == Visibility.Collapsed && session.Selection == selected, "A press started a drag before the threshold.");
        view.UpdateSelectionGesture(drop);
        Check(
            Cursor() == InputSystemCursorShape.Arrow
            && badge.Visibility == Visibility.Visible
            && label.Text == "Move"
            && !badge.IsHitTestVisible,
            $"Expected Move feedback, got cursor {Cursor()}, badge {badge.Visibility}, label '{label.Text}', hit test {badge.IsHitTestVisible}, selection {session.Selection}.");
        view.RefreshPointerCursor(true);
        Check(Cursor() == InputSystemCursorShape.Arrow && label.Text == "Copy", "Ctrl did not change a stationary drag to Copy.");
        view.RefreshPointerCursor(false);
        Check(label.Text == "Move", "Releasing Ctrl did not restore Move.");
        view.UpdateSelectionGesture(press);
        Check(
            Cursor() == InputSystemCursorShape.UniversalNo && badge.Visibility == Visibility.Collapsed,
            "The source selection advertised a drop onto itself.");
        view.UpdateSelectionGesture(drop);
        view.EndSelectionGesture(drop, false);
        Check(
            view.Text == "M**this**ove  to [here](#target)." && badge.Visibility == Visibility.Collapsed,
            "Move feedback disagreed with the edit.");
        view.Undo();
        view.BeginSelectionGesture(press, false);
        view.UpdateSelectionGesture(drop, control: true);
        Check(Cursor() == InputSystemCursorShape.Arrow && label.Text == "Copy", "A Ctrl-drag did not advertise copying.");
        view.EndSelectionGesture(drop, true);
        Check(
            view.Text == "M**this**ove **this** to [here](#target)." && badge.Visibility == Visibility.Collapsed,
            "Copy feedback disagreed with the edit.");
        view.Undo();
        view.BeginSelectionGesture(press, false);
        view.UpdateSelectionGesture(drop);
        Check(
            view.HandleKey(VirtualKey.Escape, false, false)
            && view.Text == source
            && session.Selection == selected
            && badge.Visibility == Visibility.Collapsed, "Escape left drag feedback or altered the selection.");
        view.BeginSelectionGesture(press, false);
        view.UpdateSelectionGesture(new(-8, drop.Y));
        Check(Cursor() == InputSystemCursorShape.UniversalNo, "The editor advertised an outside drop.");
        view.EndSelectionGesture(new(-8, drop.Y), false);
        Check(view.Text == source && session.Selection == selected, "Releasing outside moved the selection.");
        var linkAt = session.Document.Text.IndexOf("here", StringComparison.Ordinal);
        session.Select(linkAt, linkAt + 4);
        Check(view.CursorAt(link, true) == InputSystemCursorShape.Arrow, "Ctrl changed a selected link into a navigation target.");
        view.BeginSelectionGesture(link, false);
        view.UpdateSelectionGesture(drop);
        view.IsReadOnly = true;
        Check(
            view.CursorAt(link, true) == InputSystemCursorShape.Hand
            && view.CursorAt(link, false) == InputSystemCursorShape.IBeam
            && badge.Visibility == Visibility.Collapsed, "Changing to read-only retained drag feedback.");
        view.IsReadOnly = false;
        var originalConfiguration = view.Configuration;
        view.Configuration = new() { WriteFeatures = MarkdownConfiguration.DefaultWriteFeatures & ~MarkdownFeatures.FrontMatter };
        const string metadata = "---\nname: Preview\n---\n\nKeep notes.";
        view.LoadSource(metadata);
        var field = session.Document.Parts.Single(p => p.Text == "Preview");
        var body = session.Document.Parts.Single(p => p.Text == "Keep notes.");
        session.Select(field.Start, field.End);
        view.BeginSelectionGesture(Character(field.Start + 1), false);
        var intoBody = Character(body.Start + 1);
        view.UpdateSelectionGesture(intoBody);
        Check(
            Cursor() == InputSystemCursorShape.UniversalNo && badge.Visibility == Visibility.Collapsed,
            "Protected metadata advertised a move.");
        view.RefreshPointerCursor(true);
        Check(label.Text == "Copy" && badge.Visibility == Visibility.Visible, "Protected text did not offer a copy when Ctrl changed.");
        view.EndSelectionGesture(intoBody, true);
        Check(view.Text == metadata.Replace("Keep notes.", "KPrevieweep notes."), "Copying protected text changed its source.");
        view.Configuration = originalConfiguration;
        Console.WriteLine("PASS CanvasSelectionDragFeedback");
    }

    private void CanvasTaskIndent(MarkdownEditor view)
    {
        var session = view.Session;

        CanvasParagraph Item(string label)
        {
            return session.Document.Parts.Single(p => p.Text == label);
        }

        double X(string label)
        {
            return view.Layout!.Caret(session.Document, Item(label).Start, false).X;
        }

        void Tab(bool shift = false)
        {
            Check(view.HandleKey(VirtualKey.Tab, false, shift), "Tab escaped the task list.");
        }

        foreach (var eol in new[] { "\n", "\r\n" })
        {
            var source = string.Join(eol, "- [x] First", "- [ ] Second", "  - [x] Child", "- [ ] Third");
            var indented = string.Join(eol, "- [x] First", "  - [ ] Second", "    - [x] Child", "- [ ] Third");
            view.Text = source;
            var firstX = X("First");
            var secondX = X("Second");
            var thirdX = X("Third");
            var childX = X("Child");
            var caret = Item("Second").Start + 2;
            session.Select(caret, caret);
            Tab();
            Check(
                view.Text == indented
                && Item("First").Depth == 1
                && Item("Second").Depth == 2
                && Item("Child").Depth == 3
                && Item("Third").Depth == 1, "Tab changed the wrong task subtree: " + view.Text);
            Check(
                X("First") == firstX
                && X("Third") == thirdX
                && X("Second") == secondX + MarkdownCanvasLayout.NestingIndent
                && X("Child") == childX + MarkdownCanvasLayout.NestingIndent
                && session.Selection == new CanvasSelection(caret, caret),
                "The task grips changed a neighbor's indentation or moved the caret.");
            view.Undo();
            Check(view.Text == source && X("Second") == secondX, "Undo did not restore the task layout.");
            view.Redo();
            Tab(true);
            Check(view.Text == source && X("First") == firstX && X("Child") == childX, "Shift+Tab did not restore the subtree.");
        }

        view.Text = "> 10.  [x] First\n> 11.  [ ] Second\n> 12.  [ ] Third";
        session.Select(Item("Second").Start, Item("Third").Start);
        Tab();
        Check(
            view.Text == "> 10.  [x] First\n>      1.  [ ] Second\n> 12.  [ ] Third" && Item("Second").Depth == Item("First").Depth + 1,
            "Quoted ordered tasks lost their prefix or included the next selection endpoint: " + view.Text);
        Tab(true);
        Check(view.Text == "> 10.  [x] First\n> 11.  [ ] Second\n> 12.  [ ] Third", "Shift+Tab changed the quoted list's spelling.");
        Console.WriteLine("PASS CanvasTaskIndentKeepsNeighborsAndCaret");
    }
}
