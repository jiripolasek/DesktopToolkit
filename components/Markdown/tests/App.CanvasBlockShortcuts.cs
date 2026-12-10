// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private static void BlockStyleShortcuts(MarkdownEditor view)
    {
        var session = view.Session;
        const string body = "Visit **the garden**.";
        var selection = new CanvasSelection(12, 6);
        view.Text = body;
        session.Select(selection.Anchor, selection.Active);
        for (var level = 1; level <= 6; level++)
        {
            var key = VirtualKey.Number0 + level;
            Check(
                view.HandleKey(key, true, false, true)
                && view.Text == new string('#', level) + " " + body
                && session.Selection == selection
                && view.Document.Outline.Single().Level == level, "Ctrl+Alt+" + level + " lost the heading or selection.");
        }

        Check(
            !view.HandleKey(VirtualKey.Number0, true, false)
            && !view.HandleKey(VirtualKey.Number0, true, true)
            && view.Text == "###### " + body, "Ctrl+0 or Ctrl+Shift+0 changed the paragraph style.");
        Check(view.HandleKey(VirtualKey.Number0, true, false, true) && view.Text == body, "Ctrl+Alt+0 did not restore body text.");
        view.Undo();
        Check(view.Text == "###### " + body && session.Selection == selection, "Undo lost the heading or reversed selection.");

        foreach (var (key, prefix) in new[]
                 {
                     (VirtualKey.Number7, "1. "), (VirtualKey.Number8, "- "), (VirtualKey.Number9, "- [ ] "), (VirtualKey.Q, "> ")
                 })
        {
            view.Text = body;
            session.Select(4, 4);
            Check(
                !view.HandleKey(key, false, true) && !view.HandleKey(key, true, false) && view.Text == body,
                "An unrelated chord applied " + prefix);
            Check(
                view.HandleKey(key, true, true) && view.Text == prefix + body && session.Selection.Active == 4,
                "Could not apply " + prefix);
            Check(view.HandleKey(key, true, true) && view.Text == body, "Could not toggle off " + prefix);
            view.Undo();
            Check(
                view.Text == prefix + body && view.HandleKey(VirtualKey.Number0, true, false, true) && view.Text == body,
                "Ctrl+Alt+0 failed on " + prefix);
        }

        view.Text = "> First  \r\n> **second**";
        Check(
            view.HandleKey(VirtualKey.Q, true, true) && view.Text == "First  \r\n**second**",
            "Removing a quote lost a hard break or kept its marker.");
        view.Text = "- First\n\n  Second";
        var continued = session.Document.Parts.Single(p => p.Text == "Second");
        session.Select(continued.Start + 2, continued.Start + 2);
        Check(
            view.HandleKey(VirtualKey.Number9, true, true)
            && view.Text == "- [ ] First\n\n  Second"
            && session.Selection.Active == continued.Start + 2, "Changing a continued list item lost its first paragraph or caret.");
        Check(
            view.HandleKey(VirtualKey.Number7, true, true)
            && view.Text == "1. First\n\n   Second"
            && session.Document.Parts[0].Item == session.Document.Parts[^1].Item, "The wider numbered marker detached the continuation.");
        view.Undo();
        Check(
            view.HandleKey(VirtualKey.Number2, true, false, true) && view.Text == "- [ ] First\n\n  ## Second",
            "Styling the second paragraph rewrote its sibling.");
        view.Text = "1. [x] Task";
        Check(
            view.HandleKey(VirtualKey.Number7, true, true) && view.Text == "1. Task", "Switching from a numbered task kept its checkbox.");
        view.Text = "";
        view.Input.Text = "Just typed";
        Check(
            view.HandleKey(VirtualKey.Number2, true, false, true) && view.Text == "## Just typed",
            "The shortcut ran ahead of pending input.");
        view.Text = "| Cell |\n| --- |";
        Check(!view.HandleKey(VirtualKey.Number1, true, false, true) && !session.CanUndo, "Heading formatting rewrote a table cell.");
        view.Text = "~~~mermaid\nflowchart LR\n~~~";
        Check(!view.HandleKey(VirtualKey.Q, true, true) && !session.CanUndo, "Quote formatting rewrote fenced code.");
        view.Text = body;
        view.IsReadOnly = true;
        Check(
            !view.HandleKey(VirtualKey.Number3, true, false, true) && view.Text == body,
            "A read-only paragraph accepted a heading shortcut.");
        view.IsReadOnly = false;
        var configuration = view.Configuration;
        view.Configuration = new MarkdownConfiguration { WriteFeatures = MarkdownFeatures.None };
        Check(!view.HandleKey(VirtualKey.Number9, true, true) && view.Text == body, "A shortcut bypassed the task-list write policy.");
        view.Text = "- [x] " + body;
        Check(view.HandleKey(VirtualKey.Number9, true, true) && view.Text == body, "The shortcut could not remove an existing task style.");
        view.Configuration = configuration;

        Console.WriteLine("PASS CanvasBlockStyleShortcuts");
    }

    private static void CheckBlockShortcutLabels(MenuFlyout menu)
    {
        var items = menu.Items.OfType<ToggleMenuFlyoutItem>().ToDictionary(AutomationProperties.GetAutomationId);
        foreach (var (id, shortcut) in new[]
                 {
                     ("Paragraph", "Ctrl+Alt+0"), ("Heading4", "Ctrl+Alt+4"), ("Bullets", "Ctrl+Shift+8"), ("Numbered", "Ctrl+Shift+7"),
                     ("TaskList", "Ctrl+Shift+9"), ("Quote", "Ctrl+Shift+Q")
                 })
        {
            Check(
                items[id].KeyboardAcceleratorTextOverride == shortcut && AutomationProperties.GetAcceleratorKey(items[id]) == shortcut,
                id + " did not expose " + shortcut + ". Menu label was " + items[id].KeyboardAcceleratorTextOverride);
        }
    }
}
