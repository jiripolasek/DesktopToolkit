// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private const VirtualKeyModifiers CtrlAlt = VirtualKeyModifiers.Control | VirtualKeyModifiers.Menu;

    // Hosts can rebind, clear, and reset command shortcuts. Block styles toggle across the selection.
    private async Task EditorShortcuts()
    {
        var view = this.ClipboardEditor();
        view.Text = "Hello";
        await WaitFor(() => view.IsLoaded, () => "The editor did not load.");
        var shortcuts = view.Shortcuts;
        shortcuts.Reset();

        Check(
            shortcuts[MarkdownEditorCommand.Heading2] == new MarkdownShortcut(VirtualKey.Number2, CtrlAlt)
            && shortcuts.GetText(MarkdownEditorCommand.Heading2) == "Ctrl+Alt+2"
            && shortcuts.GetText(MarkdownEditorCommand.BulletedList) == "Ctrl+Shift+8",
            "Default shortcuts changed: " + shortcuts.GetText(MarkdownEditorCommand.Heading2));
        Check(
            Throws<ArgumentException>(() => shortcuts[MarkdownEditorCommand.Bold] = new MarkdownShortcut(VirtualKey.A))
            && Throws<ArgumentException>(() => shortcuts[MarkdownEditorCommand.Bold] = new MarkdownShortcut(
                VirtualKey.A, VirtualKeyModifiers.Windows | VirtualKeyModifiers.Control))
            && Throws<ArgumentOutOfRangeException>(() => _ = shortcuts[(MarkdownEditorCommand)999]),
            "An unusable shortcut or command was accepted.");

        // Taking another command's key moves it, and raises one change.
        var changes = 0;
        shortcuts.Changed += (_, _) => changes++;
        shortcuts[MarkdownEditorCommand.Bold] = new(VirtualKey.Number2, CtrlAlt);
        Check(
            changes == 1 && shortcuts[MarkdownEditorCommand.Heading2] is null && shortcuts.GetText(MarkdownEditorCommand.Heading2) == "",
            "The reassigned key stayed on its old command.");
        view.Session.Select(0, 5);
        Check(
            view.HandleKey(VirtualKey.Number2, true, false, true) && view.Text == "**Hello**",
            "The rebound key did not run Bold: " + view.Text);
        Check(!view.HandleKey(VirtualKey.B, true, false) && view.Text == "**Hello**", "The old Bold key still ran.");

        // A cleared shortcut leaves the key unhandled, while the command still runs from code.
        view.Text = "Hello";
        shortcuts.Clear(MarkdownEditorCommand.Heading1);
        Check(!view.HandleKey(VirtualKey.Number1, true, false, true) && view.Text == "Hello", "A cleared shortcut still ran.");
        Check(
            view.ExecuteCommand(MarkdownEditorCommand.Heading1) && view.Text == "# Hello",
            "ExecuteCommand ignored a command without a shortcut.");
        shortcuts.ClearAll();
        Check(
            !view.HandleKey(VirtualKey.Number0, true, false, true) && view.HandleKey(VirtualKey.Z, true, false),
            "ClearAll removed undo, which is not a command shortcut.");
        shortcuts.Reset();
        Check(
            shortcuts[MarkdownEditorCommand.Bold] == new MarkdownShortcut(VirtualKey.B, VirtualKeyModifiers.Control)
            && shortcuts[MarkdownEditorCommand.Heading1] is not null, "Reset did not restore the defaults.");

        // One block: a style toggles, and another heading level switches instead.
        view.Text = "Text";
        Check(
            Key(VirtualKey.Number2) && view.Text == "## Text" && Key(VirtualKey.Number2) && view.Text == "Text",
            "Heading 2 did not toggle: " + view.Text);
        view.Text = "### Text";
        Check(Key(VirtualKey.Number2) && view.Text == "## Text", "Heading 2 did not replace heading 3: " + view.Text);
        view.SetHeadingLevel(2);
        Check(view.Text == "## Text", "SetHeadingLevel toggled off its own level.");

        // Several blocks: first every block gets the style, then all return to body text.
        const string plain = "A\n\nB\n\nC";
        view.Text = plain;
        SelectAll();
        Check(Key(VirtualKey.Number2) && view.Text == "## A\n\n## B\n\n## C", "Not every block became a heading: " + view.Text);
        Check(view.Session.Selection.End == view.Session.Document.Text.Length, "The selection did not follow the styled blocks.");
        Check(Key(VirtualKey.Number2) && view.Text == plain, "Headings were not all removed: " + view.Text);
        view.Undo();
        Check(view.Text == "## A\n\n## B\n\n## C", "Removing several headings took more than one undo step: " + view.Text);
        view.Undo();
        Check(view.Text == plain, "Adding several headings took more than one undo step: " + view.Text);

        view.Text = "## A\n\n### B\n\nC";
        SelectAll();
        Check(Key(VirtualKey.Number2) && view.Text == "## A\n\n## B\n\n## C", "Mixed blocks were not all set to heading 2: " + view.Text);

        // A selection ending at the start of a block leaves that block alone.
        view.Text = plain;
        var second = view.Session.Document.Parts.Single(p => p.Text == "B");
        view.Session.Select(0, second.Start);
        Check(Key(VirtualKey.Number3) && view.Text == "### A\n\nB\n\nC", "A block after the selection was styled: " + view.Text);

        // Blocks that cannot take a style are skipped.
        const string code = "A\n\n```\ncode\n```\n\nB";
        view.Text = code;
        SelectAll();
        Check(
            Key(VirtualKey.Number1) && view.Text == "# A\n\n```\ncode\n```\n\n# B",
            "A code block was styled or blocked the others: " + view.Text);
        Check(Key(VirtualKey.Number1) && view.Text == code, "Headings around a code block were not removed: " + view.Text);

        // Lists and quotes follow the same rule, and Normal text clears every block.
        view.Text = plain;
        SelectAll();
        Check(
            view.HandleKey(VirtualKey.Number8, true, true) && view.Session.Document.Parts.All(p => p.Kind == CanvasParagraphKind.List),
            "Not every block became a bullet: " + view.Text);
        Check(
            view.HandleKey(VirtualKey.Number8, true, true) && view.Session.Document.Parts.All(p => p.Kind == CanvasParagraphKind.Paragraph),
            "Bullets were not all removed: " + view.Text);
        view.Text = "## A\n\n> B\n\n- C";
        SelectAll();
        Check(
            Key(VirtualKey.Number0) && view.Session.Document.Parts.All(p => p.Kind == CanvasParagraphKind.Paragraph && p.Heading == 0),
            "Normal text did not clear every block: " + view.Text);
        Check(Key(VirtualKey.Number0), "Normal text on body text reported no command.");

        shortcuts.Reset();
        Console.WriteLine("PASS EditorShortcuts");

        bool Key(VirtualKey key)
        {
            return view.HandleKey(key, true, false, true);
        }

        void SelectAll()
        {
            view.Session.Select(0, view.Session.Document.Text.Length);
        }
    }

    private static bool Throws<T>(Action action)
        where T : Exception
    {
        try
        {
            action();
            return false;
        }
        catch (T)
        {
            return true;
        }
    }
}
