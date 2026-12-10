// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownEditor
{
    /// <summary>Gets the command shortcuts of this editor. Rebind or clear entries to leave keys to the host.</summary>
    public MarkdownEditorShortcuts Shortcuts { get; } = new();

    /// <summary>Runs an editor command the same way its shortcut does.</summary>
    /// <param name="command">The command to run.</param>
    /// <returns>True if the command ran. False if it does not apply at the caret, the editor is read-only, or policy forbids it.</returns>
    /// <remarks>Block style commands toggle: blocks without the style get it, and once every selected block has it, they return to body text.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The command is unknown.</exception>
    public bool ExecuteCommand(MarkdownEditorCommand command)
    {
        if (!Enum.IsDefined(command))
        {
            throw new ArgumentOutOfRangeException(nameof(command));
        }

        if (command is MarkdownEditorCommand.Find or MarkdownEditorCommand.Replace)
        {
            return this.ShowFindBar(command == MarkdownEditorCommand.Replace);
        }

        if (this.IsReadOnly)
        {
            return false;
        }

        if (BlockStyle.For(command) is { } style)
        {
            return this.ApplyParagraphStyle(style);
        }

        this.FlushInput();
        switch (command)
        {
            case MarkdownEditorCommand.IncreaseQuoteLevel or MarkdownEditorCommand.DecreaseQuoteLevel:
                return this.Session.ChangeQuoteDepth(command == MarkdownEditorCommand.DecreaseQuoteLevel);
            case MarkdownEditorCommand.Bold: return this.ToggleBold();
            case MarkdownEditorCommand.Italic: return this.ToggleItalic();
            case MarkdownEditorCommand.Underline: return this.ToggleUnderline();
            case MarkdownEditorCommand.InlineCode: return this.ToggleInlineCode();
            case MarkdownEditorCommand.Link:
                _ = this.EditLinkAsync();
                return true;
            case MarkdownEditorCommand.ToggleTask:
                var document = this.Session.Document;
                if (document.TaskFor(document.PartAt(this.Session.Selection.Active)) is not { } task)
                {
                    return false;
                }

                this.Session.ToggleTask(task);
                return true;
            case MarkdownEditorCommand.EditFrontMatter:
                if (!this.Session.CanAuthor(MarkdownFeatures.FrontMatter)
                    || this.Session.Document.PartAt(this.Session.Selection.Active).Block?.Syntax is not Markdig.Extensions.Yaml
                        .YamlFrontMatterBlock)
                {
                    return false;
                }

                _ = this.EditFrontMatterAsync();
                return true;
            default:
                return false;
        }
    }

    // The command bound to a key with the modifiers currently held, or null. AltGr (Ctrl+RightAlt) never matches.
    private MarkdownEditorCommand? PressedCommand(VirtualKey key, bool control, bool shift, bool alt)
    {
        var modifiers = (control ? VirtualKeyModifiers.Control : 0)
                        | (shift ? VirtualKeyModifiers.Shift : 0)
                        | (alt ? VirtualKeyModifiers.Menu : 0);
        return this.Shortcuts.CommandFor(new(key, modifiers));
    }

    private static bool AltGrDown()
    {
        return Down(VirtualKey.RightMenu);
    }

    private void SetShortcutText(MenuFlyoutItem item, MarkdownEditorCommand command)
    {
        item.KeyboardAcceleratorTextOverride = this.Shortcuts.GetText(command);
        AutomationProperties.SetAcceleratorKey(item, item.KeyboardAcceleratorTextOverride);
    }
}
