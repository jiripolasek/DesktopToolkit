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
    private async Task QuoteBlockGrips()
    {
        var view = new MarkdownEditor { Width = 580, Height = 540, Text = "Before\n\n> Quote\n\nTail" };
        this._window.Content = view;
        await WaitFor(() => view.Layout?.Boxes.Count == 3, () => "The quote did not load.");
        var grip = view.BlockHandle;

        static Point Center(Button handle)
        {
            return new(Canvas.GetLeft(handle) + handle.Width / 2, Canvas.GetTop(handle) + handle.Height / 2);
        }

        MarkdownCanvasLayout.Box Box(string text)
        {
            return view.Layout!.Boxes.Single(b => b.Part.Text == text);
        }

        Point At(string text)
        {
            var rect = Box(text).Bounds;
            return new(rect.Left + 45, rect.Top + rect.Height * .7);
        }

        void CheckGrip(string name, string text)
        {
            var rail = view.Layout!.BlockBounds(Box(text).Part.Quote!);
            Check(
                view.Handles.Single(h => h.Visibility == Visibility.Visible) == grip
                && AutomationProperties.GetName(grip) == name + " actions"
                && Canvas.GetLeft(grip) + grip.Width <= rail.Left,
                "Expected one gutter grip for " + name + ", got " + AutomationProperties.GetName(grip));
        }

        void Hover(string text, string name)
        {
            view.HoverDocument(At(text));
            CheckGrip(name, text);
            view.HoverDocument(Center(grip));
            CheckGrip(name, text);
        }

        void Drop(string expected)
        {
            var before = view.Text;
            var to = At("Tail");
            Check(view.BeginHandleDrag(grip), "Could not grab " + AutomationProperties.GetName(grip));
            view.UpdateHandleDrag(new(to.X, to.Y - view.ScrollOffset));
            Check(view.HandleDropMark is not null && view.Text == before, "The move did not preview.");
            Check(view.FinishHandleDrag(to, true) && view.Text == expected, "Wrong quote scope moved: " + view.Text);
            view.Undo();
            Check(view.Text == before && !view.Session.CanUndo, "One undo did not restore the exact quote.");
        }

        // Inside a quote the grip takes the hovered block; widening or the breadcrumb reaches the quote.
        Hover("Quote", "Paragraph");
        view.WidenSelection(Box("Quote").Part.Block!);
        view.WidenSelection(Box("Quote").Part.Block!);
        CheckGrip("Block quote", "Quote");
        Drop("Before\n\nTail\n\n> Quote");
        const string alert = "> [!TIP]\r\n> Body **rich**\r\n>\r\n> Second\r\n>\r\n> - [x] Done";
        view.LoadSource("Before\r\n\r\n" + alert + "\r\n\r\nTail");
        Hover("Second", "Paragraph");
        Hover("Done", "List item");
        Check(
            Math.Abs(Center(grip).Y - (Box("Done").Bounds.Top + Box("Done").Bounds.Height / 2)) < GripSlack(),
            "The item grip left its row.");
        // The title row belongs to the alert itself.
        var title = view.Layout!.AlertTitles.Single().Bounds;
        view.HoverDocument(new(title.Left + 10, title.Top + title.Height / 2));
        CheckGrip("Alert", "Second");
        Check(Math.Abs(Center(grip).Y - (title.Top + title.Height / 2)) < 1, "The whole alert grip did not stay on its title.");
        view.HoverDocument(Center(grip));
        CheckGrip("Alert", "Second");
        Drop("Before\r\n\r\nTail\r\n\r\n" + alert);
        view.LoadSource("> [!TIP]\n> First\n>\n> Second paragraph\n\nTail");
        var second = Box("Second paragraph");
        var body = new Point(second.Origin.X + 6, second.Origin.Y + 10);
        view.HoverDocument(body);
        for (var click = 1; click <= 3; click++)
        {
            view.BeginSelectionGesture(body, false, click);
            view.UpdateSelectionGesture(new(body.X + 1, body.Y));
            view.EndSelectionGesture(body, false);
            CheckGrip("Paragraph", second.Part.Text);
        }

        Check(
            view.Session.SelectedBlock == second.Part.Block
            && view.Session.Copy()?.Text == second.Part.Text
            && second.Bounds.Contains(new Point(second.Bounds.Left + 1, Center(grip).Y)),
            "The grip did not follow the selected paragraph.");
        view.HoverDocument(Center(grip));
        Drop("> [!TIP]\n> First\n\nTail\n\nSecond paragraph");
        view.HoverDocument(body);
        SelectQuotedParagraph(view, body);
        CheckGrip("Paragraph", second.Part.Text);
        view.BeginSelectionGesture(body, false);
        view.EndSelectionGesture(body, false);
        CheckGrip("Paragraph", second.Part.Text);
        // Even with a child selected, the title row targets the alert.
        SelectQuotedParagraph(view, body);
        var heading = view.Layout!.AlertTitles.Single().Bounds;
        view.HoverDocument(new(heading.Left + 10, heading.Top + heading.Height / 2));
        CheckGrip("Alert", second.Part.Text);

        const string nested = "> > Inside";
        view.LoadSource(nested + "\n\nTail");
        var root = view.Session.Document.Blocks[0];
        var bounds = view.Layout!.BlockBounds(root);
        var press = new Point(bounds.Left + 1, At("Inside").Y);
        view.BeginSelectionGesture(press, false);
        view.EndSelectionGesture(press, false);
        Check(view.Session.SelectedBlock == root, "Clicking the outer rail selected only its contents.");
        var end = At("Tail");
        view.BeginSelectionGesture(press, false);
        view.UpdateSelectionGesture(end);
        view.EndSelectionGesture(end, false);
        Check(view.Text == "Tail\n\n" + nested, "Dragging the outer rail detached a nested quote: " + view.Text);
        view.Undo();
        Check(view.Text == nested + "\n\nTail", "Undo lost a quote marker.");
        view.BeginSelectionGesture(press, false);
        view.EndSelectionGesture(press, false);
        var textOrigin = Box("Inside").Origin;
        view.BeginSelectionGesture(new(textOrigin.X + 4, textOrigin.Y + 8), false);
        view.UpdateSelectionGesture(end);
        view.EndSelectionGesture(end, false);
        Check(view.Text == "Tail\n\n" + nested, "Dragging a selected quote moved only its text.");
        view.Undo();
        view.HoverDocument(At("Tail"));
        Check(
            view.Handles.Single(h => h.Visibility == Visibility.Visible) == grip
            && AutomationProperties.GetName(grip) == "Paragraph actions", "A paragraph outside the quote kept the quote grip.");
        view.HoverDocument(At("Inside"));
        view.IsReadOnly = true;
        Check(grip.Visibility == Visibility.Collapsed, "Read-only mode kept a grip.");
        view.IsReadOnly = false;
        view.IsCompact = true;
        await WaitFor(() => view.Layout?.Boxes.Count == 2, () => "The compact quote did not load.");
        view.HoverDocument(At("Inside"));
        Check(grip.Visibility == Visibility.Collapsed, "Compact mode kept a grip.");
    }

    private static double GripSlack()
    {
        return MarkdownCanvasLayout.GripSize;
    }

    private static void SelectQuotedParagraph(MarkdownEditor view, Point point)
    {
        var actions = view.ContextMenuAt(point)!.Items.OfType<MenuFlyoutSubItem>().SelectMany(menu => menu.Items);
        Invoke(actions.OfType<MenuFlyoutItem>().Single(item => AutomationProperties.GetAutomationId(item) == "SelectBlock"));
    }
}
