// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task QuotedLists()
    {
        var view = new MarkdownEditor { Width = 580, Height = 480 };
        this._window.Content = view;
        var session = view.Session;
        var grip = view.BlockHandle;

        Rect Bounds(string text)
        {
            return view.Layout!.Boxes.First(b => b.Part.Text == text).Bounds;
        }

        CanvasParagraph Active()
        {
            return session.Document.PartAt(session.Selection.Active);
        }

        async Task Load(string text)
        {
            view.LoadSource(text);
            await WaitFor(() => view.Layout?.Boxes.Count > 0 && view.Text == text, () => "The document did not load: " + text);
        }

        void Caret(string text)
        {
            var part = session.Document.Parts.First(p => p.Text == text);
            session.Select(part.Start + part.Length, part.Start + part.Length);
        }

        void Enter(string expected, string message)
        {
            Check(view.HandleKey(VirtualKey.Enter, false, false) && view.Text == expected, message + ": " + view.Text);
        }

        // Every row of an alert's list has its own grip; the title row moves the whole alert.
        await Load("> [!NOTE]\n> Intro\n>\n> - One\n> - Two\n>   - Inner\n> - Three\n\nTail");
        foreach (var (text, name) in new[] { ("Intro", "Paragraph"), ("One", "List item"), ("Inner", "List item"), ("Three", "List item") })
        {
            var row = Bounds(text);
            view.HoverDocument(new(row.Left + 20, row.Top + 4));
            Check(
                grip.Visibility == Visibility.Visible
                && AutomationProperties.GetName(grip) == name + " actions"
                && Canvas.GetTop(grip) < row.Bottom
                && Canvas.GetTop(grip) + grip.Height > row.Top, "The grip did not target " + text);
        }

        var title = view.Layout!.AlertTitles.Single().Bounds;
        view.HoverDocument(new(title.Left + 10, title.Top + title.Height / 2));
        Check(AutomationProperties.GetName(grip) == "Alert actions", "The alert title did not target the alert.");

        // Enter on an empty item ends the list but stays in the quote, at any nesting.
        foreach (var (prefix, indent) in new[] { ("> [!NOTE]\n> ", "> "), ("> > ", "> > "), ("- Outer\n  > ", "  > "), ("> ", "> ") })
        {
            // The last case nests B and C under A, so the blank line leaves both lists.
            var inner = prefix == "> " && indent == "> " ? "  " : "";

            string Doc(string lines)
            {
                return prefix + lines.Replace("\n", "\n" + indent, StringComparison.Ordinal) + "\n\nTail";
            }

            var source = Doc("- A\n" + inner + "- B\n" + inner + "- C");
            var blank = Doc("- A\n" + inner + "- B\n\n\n\n" + inner + "- C").Replace(
                indent + "\n", indent.TrimEnd() + "\n", StringComparison.Ordinal);
            blank = blank.Replace(
                "\n" + indent.TrimEnd() + "\n" + indent.TrimEnd() + "\n", "\n" + indent.TrimEnd() + "\n" + indent + "\n",
                StringComparison.Ordinal);
            var typed = blank.Replace("\n" + indent + "\n", "\n" + indent + "x\n", StringComparison.Ordinal);
            await Load(source);
            Caret("B");
            Enter(Doc("- A\n" + inner + "- B\n" + inner + "- \n" + inner + "- C"), "Enter did not continue the quoted list");
            Enter(blank, "Enter on an empty quoted item left the quote");
            var quote = Active().Quote;
            Check(
                Active() is { Length: 0, BlankParagraphRange: not null, Kind: CanvasParagraphKind.Quote or CanvasParagraphKind.Alert }
                && quote is not null, "The blank line was not an editable paragraph in the quote.");
            session.Replace("x", typing: true);
            Check(
                view.Text == typed
                && Active().Block?.Parent is { } owner
                && owner == Active().Quote
                && owner.Syntax.GetType() == quote.Syntax.GetType(), "Typing did not fill the quoted blank paragraph: " + view.Text);
            view.Undo();
            Check(view.Text == blank && Active().BlankParagraphRange is not null, "Undo lost the quoted blank paragraph.");
            Check(
                view.HandleKey(VirtualKey.Back, false, false)
                && view.Text
                == Doc("- A\n" + inner + "- B\n\n" + inner + "- C").Replace(
                    indent + "\n", indent.TrimEnd() + "\n", StringComparison.Ordinal)
                && Active().Item is not null, "Backspace did not remove the quoted blank paragraph: " + view.Text);
            view.Undo();
            Check(view.Text == blank, "Undo did not restore the blank paragraph.");
        }

        // A second Enter on a blank paragraph in an alert adds another; at the alert's end, Enter leaves it.
        const string middle = "> [!NOTE]\n> - A\n> - B\n>\n> \n>\n> - C\n\nTail";
        await Load(middle);
        session.Select(
            session.Document.Parts.First(p => p.BlankParagraphRange is not null).Start,
            session.Document.Parts.First(p => p.BlankParagraphRange is not null).Start);
        Enter("> [!NOTE]\n> - A\n> - B\n>\n> \n>\n> \n>\n> - C\n\nTail", "Enter on a blank alert paragraph split the alert");
        Check(
            Active() is { BlankParagraphRange: not null, Kind: CanvasParagraphKind.Alert },
            "The second blank paragraph was not in the alert.");
        await Load("> [!NOTE]\n> - A\n> - B\n\nTail");
        Caret("B");
        Enter("> [!NOTE]\n> - A\n> - B\n> - \n\nTail", "Enter did not add an item");
        Enter("> [!NOTE]\n> - A\n> - B\n>\n> \n\nTail", "Enter on the last empty item left the alert");
        Check(Active() is { Kind: CanvasParagraphKind.Alert, Length: 0 }, "The caret was not in the alert.");
        Enter("> [!NOTE]\n> - A\n> - B\n\n\n\nTail", "Enter on the empty alert paragraph did not leave the alert");
        Check(Active() is { Quote: null, Length: 0 }, "The caret stayed in the alert.");

        // Enter between quoted paragraphs leaves a blank paragraph inside the alert.
        await Load("> [!NOTE]\n> Intro\n>\n> Second\n\nTail");
        Caret("Intro");
        Enter("> [!NOTE]\n> Intro\n>\n> \n>\n> Second\n\nTail", "Enter after a quoted paragraph split the alert");
        session.Replace("x", typing: true);
        Check(
            view.Text == "> [!NOTE]\n> Intro\n>\n> x\n>\n> Second\n\nTail" && Active().Kind == CanvasParagraphKind.Alert,
            "Typing left the alert: " + view.Text);

        // Dragged items keep their level across a quote edge unless moved sideways.
        foreach (var (source, item, below, shift, expected) in new[]
                 {
                     ("- X\n- Y\n\n> [!NOTE]\n> - A\n> - B\n\nTail", "X", "A", 0d, "- Y\n\n> [!NOTE]\n> - A\n> - X\n> - B\n\nTail"),
                     ("- X\n- Y\n\n> [!NOTE]\n> - A\n> - B\n\nTail", "X", "A", 16d, "- Y\n\n> [!NOTE]\n> - A\n>   - X\n> - B\n\nTail"),
                     ("- X\n- Y\n\n> [!NOTE]\n> - A\n> - B\n\nTail", "B", "Y", 0d, "- X\n- Y\n- B\n\n> [!NOTE]\n> - A\n\nTail"),
                     ("- X\n- Y\n\n> [!NOTE]\n> - A\n> - B\n\nTail", "B", "Y", 16d, "- X\n- Y\n  - B\n\n> [!NOTE]\n> - A\n\nTail"),
                     ("- X\n- Y\n\n> [!NOTE]\n> - A\n>   - N\n> - B\n\nTail", "N", "Y", 0d,
                         "- X\n- Y\n  - N\n\n> [!NOTE]\n> - A\n> - B\n\nTail"),
                     ("- X\n- Y\n\n> [!NOTE]\n> - A\n>   - N\n> - B\n\nTail", "N", "Y", -16d,
                         "- X\n- Y\n- N\n\n> [!NOTE]\n> - A\n> - B\n\nTail"),
                     ("- X\n- Y\n\n> - A\n> - B\n\nTail", "X", "B", 0d, "- Y\n\n> - A\n> - B\n> - X\n\nTail"),
                     ("- X\n- Y\n\n> - A\n> - B\n\nTail", "X", "B", -16d, "- Y\n\n> - A\n> - B\n\n- X\n\nTail"),
                     ("- X\n- Y\n\n<div>\n\n> - A\n> - B\n\n</div>\n\nTail", "X", "A", 0d,
                         "- Y\n\n<div>\n\n> - A\n> - X\n> - B\n\n</div>\n\nTail"),
                 })
        {
            await Load(source);
            var row = Bounds(item);
            view.HoverDocument(new(row.Left + 20, row.Top + 4));
            var origin = new Point(Canvas.GetLeft(grip) + grip.Width / 2, Canvas.GetTop(grip) + grip.Height / 2);
            Check(
                AutomationProperties.GetName(grip) == "List item actions" && view.BeginHandleDrag(grip, origin: origin),
                "Could not grab " + item);
            var drop = new Point(origin.X + shift, Bounds(below).Bottom - 2);
            view.UpdateHandleDrag(new(drop.X, drop.Y - view.ScrollOffset));
            Check(view.HandleDropMark is not null && view.Text == source, $"No drop preview for {item} below {below}.");
            Check(
                view.FinishHandleDrag(drop, true) && view.Text == expected, $"Dragging {item} below {below} by {shift} gave: " + view.Text);
            view.Undo();
            Check(view.Text == source && !session.CanUndo, "The quoted list move did not undo in one step.");
        }
    }
}
