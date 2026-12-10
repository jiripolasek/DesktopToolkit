// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task BlockExtensionHandles()
    {
        var visit = Samples.MarkdownPreviewExample.VisitExample.ReplaceLineEndings("\r\n");
        const string gap = "\r\n\r\n";
        var original = "Before" + gap + visit + gap + "After";
        var view = new MarkdownEditor
        {
            Width = 560,
            Height = 540,
            Text = original,
            Configuration = new() { BlockExtensions = Samples.MarkdownPreviewExample.SampleBlocks() },
        };
        this._window.Content = view;
        var session = view.Session;
        await WaitFor(
            () => view.Layout?.BlockPreviews.Count == 2 && view.PreviewElements.All(e => e.IsLoaded),
            () => "The visit and task progress previews did not load.");

        Point Header(string id)
        {
            var rect = view.Layout!.BlockPreviews.Single(b => b.Preview.Block.ExtensionId == id).Bounds;
            return new(rect.Left + 18, rect.Top + rect.Height / 2);
        }

        var handle = view.BlockHandle;

        void Click(Point point)
        {
            view.BeginSelectionGesture(point, false);
            view.EndSelectionGesture(point, false);
        }

        MenuFlyoutItem Action(Point point, string id)
        {
            return view.ContextMenuAt(point)!.Items.OfType<MenuFlyoutItem>()
                .Single(item => AutomationProperties.GetAutomationId(item) == id);
        }

        var title = Header("visit");
        var visitBlock = session.Document.Blocks[1];
        view.HoverDocument(title);
        Check(
            handle.Visibility == Visibility.Visible
            && AutomationProperties.GetName(handle).Contains("Visit checklist")
            && Math.Abs(Canvas.GetTop(handle) + handle.Height / 2 - title.Y) < 1
            && view.Layout!.BlockBounds(visitBlock).Contains(title), "The Visit grip or its outline belongs to the first child.");
        view.HoverDocument(new(Canvas.GetLeft(handle) + 1, title.Y));
        Check(AutomationProperties.GetName(handle).Contains("Visit checklist"), "Crossing the rail lost the preview owner.");
        Click(title);
        var selected = view.Selection;
        Check(
            session.SelectedBlock == visitBlock
            && session.Selection == visitBlock.Selection
            && session.Copy()?.Markdown == visit
            && original[selected.AnchorSourceOffset..selected.ActiveSourceOffset] == visit,
            "Selecting the Visit header lost its delimiters, label or nested tasks.");
        var body = view.Layout!.Boxes[1].Bounds;
        var inside = new Point(body.Left + 12, body.Top + 10);
        Click(inside);
        Check(
            session.SelectedBlock is null
            && session.Selection.Empty
            && session.Document.PartAt(session.Selection.Active) == view.Layout.Boxes[1].Part,
            "Clicking selected text did not return to ordinary editing.");
        Check(view.TrySetSelection(selected) && session.SelectedBlock == visitBlock, "Restoring the selection lost the whole block.");
        view.HoverDocument(inside);
        Check(AutomationProperties.GetName(handle).Contains("Paragraph"), "The selected visit hid the paragraph grip.");
        var task = view.Layout.Boxes[2].Bounds;
        view.HoverDocument(new(task.Left + 30, task.Top + 8));
        var other = view.Layout.Boxes.Single(box => box.Part.Text == "North side of the hedge").Bounds;
        Check(
            AutomationProperties.GetName(handle).Contains("List item")
            && view.BeginHandleDrag(handle)
            && view.FinishHandleDrag(new(other.Left + 20, other.Bottom - 1), true)
            && view.Text.IndexOf("North side of the hedge", StringComparison.Ordinal)
            < view.Text.IndexOf("Record the", StringComparison.Ordinal)
            && view.Text.IndexOf("Record the", StringComparison.Ordinal) < view.Text.IndexOf("Photograph", StringComparison.Ordinal),
            "The selected visit intercepted a task move or split its neighbor's subtree.");
        view.Undo();
        Check(view.Text == original && session.Copy()?.Markdown == visit, "Undo lost the selected parent.");
        var after = view.Layout!.Boxes[^1].Bounds;
        var below = new Point(after.Left + 10, after.Bottom - 1);
        view.BeginSelectionGesture(inside, false);
        view.UpdateSelectionGesture(below);
        view.EndSelectionGesture(below, false);
        Check(view.Text == "Before" + gap + "After" + gap + visit, "Dragging selected text moved only the child.");
        view.Undo();
        session.Select(0, 0);
        var tail = view.Layout!.Boxes[^1].Bounds;
        var target = new Point(tail.Left + 10, tail.Bottom - 1);
        view.BeginSelectionGesture(title, false);
        view.UpdateSelectionGesture(target);
        Check(view.HandleDropMark is not null && view.Text == original, "A header drag did not preview the move.");
        view.EndSelectionGesture(target, false);
        Check(
            view.Text == "Before" + gap + "After" + gap + visit && session.Copy()?.Markdown == visit,
            "Dragging the header split its source or lost its selection.");
        view.Undo();
        Check(
            view.Text == original && !session.CanUndo && session.Copy()?.Markdown == visit,
            "Undo did not restore the selected block in one step.");
        Invoke(Action(Header("visit"), "MoveBlockUp"));
        Check(view.Text == visit + gap + "Before" + gap + "After", "Move up reordered the wrong block.");
        view.Undo();
        var progress = Header("checklist");
        Invoke(Action(progress, "SelectBlock"));
        Check(
            session.SelectedBlock?.Preview?.Block.ExtensionId == "checklist" && session.Copy()?.Markdown.StartsWith("- [x]") == true,
            "The nested progress header did not select the task list.");
        view.HoverDocument(progress);
        var first = view.Layout!.Boxes[1].Bounds;
        Check(
            view.BeginHandleDrag(handle)
            && view.FinishHandleDrag(new(first.Left + 10, first.Top + 1), true)
            && view.Text.StartsWith("Before" + gap + ":::visit Visit checklist\r\n- [x]")
            && view.Text.EndsWith("at midday.\r\n:::" + gap + "After"), $"The nested list did not move within its container. {view.Text}");
        view.Undo();
        Click(Header("visit"));
        session.Delete(false);
        Check(view.Text == "Before" + gap + "After", "Deleting the selected block left wrappers or damaged a neighbor.");
        view.Undo();
        Check(view.Text == original, "Undo did not restore the selected container.");
        view.BeginSelectionGesture(Header("visit"), false);
        view.UpdateSelectionGesture(target);
        Check(view.HandleKey(Windows.System.VirtualKey.Escape, false, false), "Escape did not cancel the header drag.");
        view.EndSelectionGesture(target, false);
        Check(view.Text == original && view.HandleDropMark is null, "Cancel committed a pending move.");
        view.IsReadOnly = true;
        view.HoverDocument(Header("visit"));
        Check(handle.Visibility == Visibility.Collapsed && !view.BeginHandleDrag(handle), "A read-only preview allowed a drag.");

        view.IsReadOnly = false;
        view.Configuration = new() { BlockExtensions = ExampleExtensions() };
        const string stacked = ":::box Demo\n::issue 7\n\nKeep\n:::\n\nAfter";
        view.LoadSource(stacked);
        Click(Header("issue"));
        Check(session.Copy()?.Markdown == "::issue 7", "A leaf selected its outer container.");
        Invoke(Action(Header("issue"), "MoveBlockDown"));
        Check(view.Text == ":::box Demo\nKeep\n\n::issue 7\n:::\n\nAfter", "Reordering a leaf moved its parent.");
        view.Undo();
        Click(Header("box"));
        session.Replace("New paragraph", typing: true);
        Check(view.Text == "New paragraph\n\nAfter", "Typing left an empty custom wrapper.");
        view.Undo();
        Check(view.Text == stacked, "Typing over a selected container did not undo.");
        view.LoadSource(":::box Empty\n:::\n\nAfter");
        Click(Header("box"));
        Check(!view.Selection.IsCollapsed && session.Copy()?.Markdown == ":::box Empty\n:::", "An empty wrapper could not be selected.");
        session.Delete(true);
        Check(view.Text == "After", "Deleting an empty wrapper damaged its next sibling.");
    }
}
