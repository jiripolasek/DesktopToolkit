// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private const string Checklist
        = "+ [X] __Ship__ [guide][ref].\r\n  - [ ] Child **label**\r\n  - [x] Tests\r\n+ [ ] Final\r\n\r\n[ref]: /guide 'Docs'";

    private async Task EditorTaskScroll()
    {
        var source = string.Concat(Enumerable.Repeat("Paragraph\n\n", 60)) + "- [ ] Finish review";
        var editor = new MarkdownEditor { Text = source, Width = 380, Height = 200 };
        var button = new Button();
        this._window.Content = new StackPanel { Children = { button, editor } };
        var session = editor.Session;
        var focused = false;
        editor.Input.GotFocus += (_, _) => focused = true;
        string State() => $"Offset {editor.ScrollOffset}, selection {session.Selection}, focus {editor.Input.FocusState}.";
        await WaitFor(() => editor.Layout is { Boxes.Count: > 60 }, State);
        Check(editor.FocusDocument(), State());
        await WaitFor(() => focused, State);
        session.Select(2, 2);
        var caret = session.Selection;
        editor.Reveal(session.Document.Parts[^1].Start, alignToTop: true);
        await WaitFor(() => editor.ScrollOffset > 3 * editor.ActualHeight, State);
        var offset = editor.ScrollOffset;

        async Task PressTask(string expected)
        {
            var box = editor.Layout!.Boxes.Single(b => b.Part.TaskOffset >= 0);
            var point = new Point(box.Bounds.Left + 6, box.Origin.Y + 8);
            Check(point.Y > offset && point.Y < offset + editor.ActualHeight, $"Task is outside the viewport. {State()}");
            Check(editor.TryToggleTaskMarker(box, point), $"The editor missed the checkbox. {State()}");
            await WaitFor(() => focused, State);
            // Let any queued focus and scroll requests reach the viewport.
            await Task.Delay(150);
            Check(editor.Text == expected && session.Selection == caret, $"Unexpected task state or caret. {State()}");
            Check(Math.Abs(editor.ScrollOffset - offset) < 1, $"Toggling a task scrolled from {offset}. {State()}");
        }

        await PressTask(source.Replace("[ ]", "[x]"));
        Check(button.Focus(FocusState.Keyboard), State());
        await WaitFor(() => editor.Input.FocusState == FocusState.Unfocused, State);
        focused = false;
        await PressTask(source);

        Check(editor.HandleKey(VirtualKey.Right, false, false), State());
        await WaitFor(() => editor.ScrollOffset < editor.ActualHeight && session.Selection.Active == caret.Active + 1, State);
    }

    private async Task ViewerShowsReadOnlyTaskStates()
    {
        var viewer = new MarkdownViewer { Text = Checklist, RenderResources = new ResourceDictionary { ["TaskCheckBoxSize"] = 24d } };
        this._window.Content = viewer;
        await WaitFor(() => viewer.IsLoaded, () => "Checklist viewer did not load.");
        var reader = await WaitForReader(viewer);
        var rows = reader.Layout!.Boxes.Where(b => b.Part.TaskOffset >= 0).ToArray();
        Check(
            reader.IsReadOnly && rows.Select(b => viewer.Text[b.Part.TaskOffset] != ' ').SequenceEqual(new[] { true, false, true, false }),
            "The reader lost its four read-only task states.");
        Check(
            rows[1].Bounds.Left > rows[0].Bounds.Left
            && rows[1].Part.AccessibleText == "Child label"
            && rows[0].Origin.X - rows[0].Bounds.Left >= 24, "The nested task lost its indent, sizing, or accessible text.");
    }
}
