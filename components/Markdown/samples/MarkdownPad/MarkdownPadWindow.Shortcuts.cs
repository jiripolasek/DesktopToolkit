// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownPad;

// Editor command shortcuts come from the editor's table; menus and tooltips read their labels from it.
public sealed partial class MarkdownPadWindow
{
    private void ConfigureShortcuts()
    {
        var shortcuts = this.Editor.Shortcuts;
        // The window owns Find and Replace, so they also work in source mode.
        shortcuts.Clear(MarkdownEditorCommand.Find);
        shortcuts.Clear(MarkdownEditorCommand.Replace);
        shortcuts.Changed += (_, _) => this.ApplyShortcutLabels();
        this.ApplyShortcutLabels();
    }

    private void ApplyShortcutLabels()
    {
        var shortcuts = this.Editor.Shortcuts;
        Item(this.LinkItem, MarkdownEditorCommand.Link);
        Item(this.BoldItem, MarkdownEditorCommand.Bold);
        Item(this.ItalicItem, MarkdownEditorCommand.Italic);
        Item(this.UnderlineItem, MarkdownEditorCommand.Underline);
        Item(this.CodeItem, MarkdownEditorCommand.InlineCode);
        var headings = new[]
        {
            this.HeadingItem0, this.HeadingItem1, this.HeadingItem2, this.HeadingItem3, this.HeadingItem4, this.HeadingItem5,
            this.HeadingItem6
        };
        for (var level = 0; level < headings.Length; level++)
        {
            Item(headings[level], HeadingCommand(level));
        }

        Tip(this.BoldButton, "Bold", MarkdownEditorCommand.Bold);
        Tip(this.ItalicButton, "Italic", MarkdownEditorCommand.Italic);
        Tip(this.UnderlineButton, "Underline", MarkdownEditorCommand.Underline);
        Tip(this.CodeButton, "Inline code", MarkdownEditorCommand.InlineCode);
        Tip(this.LinkButton, "Insert link", MarkdownEditorCommand.Link);

        void Item(MenuFlyoutItem item, MarkdownEditorCommand command)
        {
            item.KeyboardAcceleratorTextOverride = shortcuts.GetText(command);
        }

        void Tip(FrameworkElement element, string name, MarkdownEditorCommand command)
        {
            ToolTipService.SetToolTip(element, shortcuts[command] is { } shortcut ? name + " (" + shortcut + ")" : name);
        }
    }

    private static MarkdownEditorCommand HeadingCommand(int level)
    {
        return level == 0 ? MarkdownEditorCommand.NormalText : MarkdownEditorCommand.Heading1 + level - 1;
    }
}
