// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task ListLevels()
    {
        var view = new MarkdownEditor { Width = 580, Height = 480, Text = "- One\n- Two\n  - Inner\n- Three\n\nTail" };
        this._window.Content = view;
        await WaitFor(() => view.Layout?.Boxes.Count == 5, () => "The list did not load.");
        var session = view.Session;

        Rect Bounds(string text)
        {
            return view.Layout!.Boxes.Single(b => b.Part.Text == text).Bounds;
        }

        void Caret(string text)
        {
            var at = session.Document.Parts.Single(p => p.Text == text).Start;
            session.Select(at, at);
        }

        // Switching a list type converts its whole level, not the nested one.
        Caret("Three");
        Check(
            view.ExecuteCommand(MarkdownEditorCommand.NumberedList) && view.Text == "1. One\n1. Two\n   - Inner\n1. Three\n\nTail",
            "Numbering did not convert the whole level: " + view.Text);
        view.Undo();
        Check(view.Text == "- One\n- Two\n  - Inner\n- Three\n\nTail" && !session.CanUndo, "The level switch was not one undo step.");
        Caret("Inner");
        Check(
            view.ExecuteCommand(MarkdownEditorCommand.TaskList) && view.Text == "- One\n- Two\n  - [ ] Inner\n- Three\n\nTail",
            "A nested switch touched its parent level: " + view.Text);
        view.Undo();
        Caret("Two");
        Check(
            view.ExecuteCommand(MarkdownEditorCommand.BulletedList) && !view.Text.Contains("- Two"),
            "Pressing the current type did not unset the item: " + view.Text);
        view.Undo();

        // A quoted paragraph opens a breadcrumb of the quote and itself from the grip column.
        view.LoadSource("> First\n>\n> Second\n\nTail");
        await WaitFor(() => view.Layout?.Boxes.Count == 3, () => "The quote did not load.");
        view.HoverDocument(new(Bounds("Second").Left + 20, Bounds("Second").Top + 4));
        view.HoverDocument(new(view.Layout!.RailLeft + 4, Bounds("Second").Top + 4));
        await WaitFor(() => view.CrumbsShown, () => "The quoted paragraph opened no breadcrumb.");
        Check(
            view.ScopeCrumbs.Count == 2
            && Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(view.ScopeCrumbs[0]) == session.Document.Blocks[0].Name,
            "The quote did not lead the breadcrumb.");

        // Dragging an item sideways picks its list level.
        const string flat = "- A\n- B\n- C\n\nTail";
        view.LoadSource(flat);
        await WaitFor(() => view.Layout?.Boxes.Count == 4, () => "The flat list did not load.");
        Check(Drag("C", "B", 16) == "- A\n- B\n  - C\n\nTail", "Dragging right in place did not nest the item: " + view.Text);
        view.Undo();
        Check(Drag("C", "C", 0) == flat, "A plain in-place drag moved the item: " + view.Text);
        Check(Drag("A", "C", 16) == "- B\n- C\n  - A\n\nTail", "Dropping right of the last item did not nest under it: " + view.Text);
        view.Undo();
        view.LoadSource("- A\n  - B\n- C\n\nTail");
        await WaitFor(() => view.Layout?.Boxes.Count == 4, () => "The nested list did not load.");
        Check(Drag("B", "B", -16) == "- A\n- B\n- C\n\nTail", "Dragging left did not outdent the item: " + view.Text);
        view.Undo();
        Check(Drag("C", "B", 0) == "- A\n  - B\n- C\n\nTail", "A vertical drag beside its own slot moved the item: " + view.Text);
        Check(Drag("C", "B", 16) == "- A\n  - B\n  - C\n\nTail", "Dragging one level right did not join the sublist: " + view.Text);
        view.Undo();
        Check(Drag("C", "B", 32) == "- A\n  - B\n    - C\n\nTail", "Dragging two levels right did not nest under B: " + view.Text);
        view.Undo();
        Check(Drag("C", "C", 16) == "- A\n  - B\n  - C\n\nTail", "Dragging right on its own row did not indent: " + view.Text);
        view.Undo();

        string Drag(string item, string below, double shift)
        {
            var target = Bounds(item);
            view.HoverDocument(new(target.Left + 20, target.Top + 4));
            var grip = view.BlockHandle;
            var origin = new Point(Canvas.GetLeft(grip) + grip.Width / 2, Canvas.GetTop(grip) + grip.Height / 2);
            Check(grip.Visibility == Visibility.Visible && view.BeginHandleDrag(grip, origin: origin), "Could not grab " + item);
            var drop = new Point(origin.X + shift, Bounds(below).Bottom - 2);
            view.UpdateHandleDrag(new(drop.X, drop.Y - view.ScrollOffset));
            view.FinishHandleDrag(drop, true);
            return view.Text;
        }
    }
}
