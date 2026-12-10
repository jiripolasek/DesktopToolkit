// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task EdgeScroll()
    {
        var source = string.Join("\n\n", Enumerable.Range(1, 60).Select(i => "Line " + i));
        var view = new MarkdownEditor { Width = 480, Height = 300, Text = source };
        this._window.Content = view;
        await WaitFor(() => view.Layout?.Boxes.Count >= 60 && view.ActualHeight > 0, () => "The long document did not load.");
        var session = view.Session;
        var grip = view.BlockHandle;
        var height = view.ActualHeight;

        Rect Bounds(string text)
        {
            return view.Layout!.Boxes.First(b => b.Part.Text == text).Bounds;
        }

        Point Inside(string text)
        {
            return new(Bounds(text).Left + 20, Bounds(text).Top + Bounds(text).Height / 2);
        }

        int Index(string text)
        {
            return view.Text.Split("\n\n").ToList().IndexOf(text);
        }

        // A grip drag held past the bottom scrolls, keeps a drop mark on the visible edge, and drops where it stops.
        view.HoverDocument(Inside("Line 2"));
        Check(view.BeginHandleDrag(grip), "Could not grab the paragraph.");
        var x = Inside("Line 2").X;
        view.UpdateHandleDrag(new(x, height + 40));
        await WaitFor(() => view.ScrollOffset > 400, () => "Dragging past the bottom did not scroll: " + view.ScrollOffset);
        Check(
            view.HandleDropMark is { } mark && mark.Top > view.ScrollOffset + height - 60, "The drop mark did not follow the bottom edge.");
        view.UpdateHandleDrag(new(x, height / 2));
        var held = view.ScrollOffset;
        await Task.Delay(150);
        Check(Math.Abs(view.ScrollOffset - held) < 1, "The view kept scrolling with the pointer in the middle.");
        var lastInitiallyVisible = view.Layout!.VisibleBoxes(0, height).Last().Part;
        var initialFold = Index(lastInitiallyVisible.Text);
        Check(
            view.FinishHandleDrag(new(x, view.ScrollOffset + height / 2), true) && Index("Line 2") > initialFold && !session.CanRedo,
            "The paragraph did not drop below the fold: " + Index("Line 2"));
        view.Undo();
        Check(view.Text == source, "Undo did not restore the order.");

        // Releasing while past the edge drops at the edge mark; dragging up past the top scrolls back.
        view.HoverDocument(Inside(view.Layout!.VisibleBoxes(view.ScrollOffset + 40, view.ScrollOffset + 60).First().Part.Text));
        Check(view.BeginHandleDrag(grip), "Could not grab a lower paragraph.");
        view.UpdateHandleDrag(new(x, -40));
        var start = view.ScrollOffset;
        await WaitFor(() => view.ScrollOffset < start - 150, () => "Dragging past the top did not scroll up.");
        Check(
            view.FinishHandleDrag(new(x, view.ScrollOffset - 40), true) && view.Text != source,
            "Releasing past the top edge did not drop.");
        view.Undo();
        Check(view.Text == source, "Undo did not restore the order after an edge drop.");

        // Without a real drag, pressing near the edge never scrolls.
        view.Reveal(0, true);
        await WaitFor(() => view.ScrollOffset < 20, () => "The view did not return to the top.");
        var rest = view.ScrollOffset;
        var low = new Point(x, rest + height - 8);
        view.BeginSelectionGesture(low, false);
        view.UpdateSelectionGesture(new(low.X + 1, low.Y));
        // Returning to the top and revealing the caret may still be settling; after that nothing may scroll.
        var steady = 0;
        await WaitFor(
            () =>
            {
                steady = Math.Abs(view.ScrollOffset - rest) < 1 ? steady + 1 : 0;
                rest = view.ScrollOffset;
                return steady >= 3;
            }, () => "A click near the bottom edge kept scrolling: " + view.ScrollOffset);
        await Task.Delay(200);
        Check(Math.Abs(view.ScrollOffset - rest) < 1, "A click near the bottom edge kept scrolling.");
        view.EndSelectionGesture(low, false);

        // A text selection held past the bottom keeps extending as the content scrolls.
        var first = Inside("Line 1");
        view.BeginSelectionGesture(first, false);
        view.UpdateSelectionGesture(new(first.X, height + 30));
        await WaitFor(() => view.ScrollOffset > 300, () => "A selection drag past the bottom did not scroll.");
        var reach = session.Selection.End;
        await WaitFor(() => session.Selection.End > reach, () => "The selection stopped growing while the view scrolled.");
        view.EndSelectionGesture(new(first.X, view.ScrollOffset + height + 30), false);
        Check(
            session.Selection.Start < "Line 1".Length && session.Copy()?.Text.Contains("Line 12", StringComparison.Ordinal) == true,
            "The selection did not reach below the fold.");

        // Selected text dragged past the bottom moves below the fold.
        view.Reveal(0, true);
        await WaitFor(() => view.ScrollOffset < 20, () => "The view did not return to the top.");
        var line = session.Document.Parts.First(p => p.Text == "Line 1");
        session.Select(line.Start, line.End);
        var over = Inside("Line 1");
        view.BeginSelectionGesture(over, false);
        view.UpdateSelectionGesture(new(over.X, height + 30));
        await WaitFor(() => view.ScrollOffset > 300, () => "A text drag past the bottom did not scroll.");
        view.UpdateSelectionGesture(new(over.X, view.ScrollOffset + height / 2));
        var drop = new Point(over.X + 30, view.ScrollOffset + height / 2);
        view.UpdateSelectionGesture(drop);
        view.EndSelectionGesture(drop, false);
        Check(
            !view.Text.StartsWith("Line 1\n", StringComparison.Ordinal) && view.Text.Contains("Line 1", StringComparison.Ordinal),
            "The dragged text did not move below the fold: " + view.Text[..40]);
    }
}
