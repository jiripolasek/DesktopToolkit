// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Text;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>An editor command that can have a keyboard shortcut.</summary>
public enum MarkdownEditorCommand
{
    /// <summary>Turns the selected blocks into body paragraphs.</summary>
    NormalText,

    /// <summary>Toggles heading level 1 on the selected blocks.</summary>
    Heading1,

    /// <summary>Toggles heading level 2 on the selected blocks.</summary>
    Heading2,

    /// <summary>Toggles heading level 3 on the selected blocks.</summary>
    Heading3,

    /// <summary>Toggles heading level 4 on the selected blocks.</summary>
    Heading4,

    /// <summary>Toggles heading level 5 on the selected blocks.</summary>
    Heading5,

    /// <summary>Toggles heading level 6 on the selected blocks.</summary>
    Heading6,

    /// <summary>Toggles a bulleted list on the selected blocks.</summary>
    BulletedList,

    /// <summary>Toggles a numbered list on the selected blocks.</summary>
    NumberedList,

    /// <summary>Toggles a task list on the selected blocks.</summary>
    TaskList,

    /// <summary>Toggles a block quote on the selected blocks.</summary>
    Quote,

    /// <summary>Adds one quote level.</summary>
    IncreaseQuoteLevel,

    /// <summary>Removes one quote level.</summary>
    DecreaseQuoteLevel,

    /// <summary>Toggles bold text.</summary>
    Bold,

    /// <summary>Toggles italic text.</summary>
    Italic,

    /// <summary>Toggles underlined text.</summary>
    Underline,

    /// <summary>Toggles inline code.</summary>
    InlineCode,

    /// <summary>Inserts or edits a link.</summary>
    Link,

    /// <summary>Checks or clears the task at the caret.</summary>
    ToggleTask,

    /// <summary>Opens the Find bar.</summary>
    Find,

    /// <summary>Opens the Find bar with replacement controls.</summary>
    Replace,

    /// <summary>Edits YAML front matter when the caret is in it.</summary>
    EditFrontMatter,
}

/// <summary>A key with Ctrl, Shift, and Alt modifiers.</summary>
/// <param name="Key">The key that triggers the shortcut.</param>
/// <param name="Modifiers">Any combination of Control, Shift, and Menu (Alt).</param>
public readonly record struct MarkdownShortcut(VirtualKey Key, VirtualKeyModifiers Modifiers = VirtualKeyModifiers.None)
{
    private const VirtualKeyModifiers Supported = VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift | VirtualKeyModifiers.Menu;

    /// <summary>Gets whether the editor can use this shortcut without blocking typing.</summary>
    /// <remarks>A shortcut needs Ctrl unless its key is a function key. Alt is the left Alt key, because AltGr types characters.</remarks>
    public bool IsValid => (this.Modifiers & ~Supported) == 0
                           && !IsModifier(this.Key)
                           && this.Key != VirtualKey.None
                           && (this.Modifiers.HasFlag(VirtualKeyModifiers.Control) || IsFunctionKey(this.Key));

    /// <summary>Returns the shortcut as menu text, such as Ctrl+Alt+1.</summary>
    /// <returns>Modifier names followed by the key name.</returns>
    public override string ToString()
    {
        var text = new StringBuilder();
        if (this.Modifiers.HasFlag(VirtualKeyModifiers.Control))
        {
            text.Append("Ctrl+");
        }

        if (this.Modifiers.HasFlag(VirtualKeyModifiers.Menu))
        {
            text.Append("Alt+");
        }

        if (this.Modifiers.HasFlag(VirtualKeyModifiers.Shift))
        {
            text.Append("Shift+");
        }

        return text.Append(KeyName(this.Key)).ToString();
    }

    private static bool IsFunctionKey(VirtualKey key)
    {
        return key is >= VirtualKey.F1 and <= VirtualKey.F24;
    }

    private static bool IsModifier(VirtualKey key)
    {
        return key is VirtualKey.Control or VirtualKey.LeftControl or VirtualKey.RightControl or VirtualKey.Shift or VirtualKey.LeftShift
            or VirtualKey.RightShift or VirtualKey.Menu or VirtualKey.LeftMenu or VirtualKey.RightMenu or VirtualKey.LeftWindows
            or VirtualKey.RightWindows;
    }

    private static string KeyName(VirtualKey key)
    {
        return key switch
        {
            >= VirtualKey.Number0 and <= VirtualKey.Number9 => ((char)key).ToString(),
            >= VirtualKey.A and <= VirtualKey.Z => ((char)key).ToString(),
            >= VirtualKey.NumberPad0 and <= VirtualKey.NumberPad9 => "Num " + (key - VirtualKey.NumberPad0),
            (VirtualKey)186 => ";",
            (VirtualKey)187 => "=",
            (VirtualKey)188 => ",",
            (VirtualKey)189 => "-",
            (VirtualKey)190 => ".",
            (VirtualKey)191 => "/",
            (VirtualKey)192 => "`",
            (VirtualKey)219 => "[",
            (VirtualKey)220 => "\\",
            (VirtualKey)221 => "]",
            (VirtualKey)222 => "'",
            _ => key.ToString(),
        };
    }
}

/// <summary>The keyboard shortcuts of one editor. Hosts can rebind or remove any command shortcut.</summary>
/// <remarks>Text editing keys such as arrows, Enter, Tab, clipboard, undo, and redo are not part of this table.</remarks>
public sealed class MarkdownEditorShortcuts
{
    /// <summary>Occurs after any shortcut changes.</summary>
    public event EventHandler? Changed;

    private static readonly Dictionary<MarkdownEditorCommand, MarkdownShortcut> DefaultMap = new()
    {
        [MarkdownEditorCommand.NormalText] = new(VirtualKey.Number0, VirtualKeyModifiers.Control | VirtualKeyModifiers.Menu),
        [MarkdownEditorCommand.Heading1] = new(VirtualKey.Number1, VirtualKeyModifiers.Control | VirtualKeyModifiers.Menu),
        [MarkdownEditorCommand.Heading2] = new(VirtualKey.Number2, VirtualKeyModifiers.Control | VirtualKeyModifiers.Menu),
        [MarkdownEditorCommand.Heading3] = new(VirtualKey.Number3, VirtualKeyModifiers.Control | VirtualKeyModifiers.Menu),
        [MarkdownEditorCommand.Heading4] = new(VirtualKey.Number4, VirtualKeyModifiers.Control | VirtualKeyModifiers.Menu),
        [MarkdownEditorCommand.Heading5] = new(VirtualKey.Number5, VirtualKeyModifiers.Control | VirtualKeyModifiers.Menu),
        [MarkdownEditorCommand.Heading6] = new(VirtualKey.Number6, VirtualKeyModifiers.Control | VirtualKeyModifiers.Menu),
        [MarkdownEditorCommand.NumberedList] = new(VirtualKey.Number7, VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift),
        [MarkdownEditorCommand.BulletedList] = new(VirtualKey.Number8, VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift),
        [MarkdownEditorCommand.TaskList] = new(VirtualKey.Number9, VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift),
        [MarkdownEditorCommand.Quote] = new(VirtualKey.Q, VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift),
        [MarkdownEditorCommand.IncreaseQuoteLevel] = new((VirtualKey)221, VirtualKeyModifiers.Control),
        [MarkdownEditorCommand.DecreaseQuoteLevel] = new((VirtualKey)219, VirtualKeyModifiers.Control),
        [MarkdownEditorCommand.Bold] = new(VirtualKey.B, VirtualKeyModifiers.Control),
        [MarkdownEditorCommand.Italic] = new(VirtualKey.I, VirtualKeyModifiers.Control),
        [MarkdownEditorCommand.Underline] = new(VirtualKey.U, VirtualKeyModifiers.Control),
        [MarkdownEditorCommand.InlineCode] = new(VirtualKey.E, VirtualKeyModifiers.Control),
        [MarkdownEditorCommand.Link] = new(VirtualKey.K, VirtualKeyModifiers.Control),
        [MarkdownEditorCommand.ToggleTask] = new(VirtualKey.Space, VirtualKeyModifiers.Control),
        [MarkdownEditorCommand.Find] = new(VirtualKey.F, VirtualKeyModifiers.Control),
        [MarkdownEditorCommand.Replace] = new(VirtualKey.H, VirtualKeyModifiers.Control),
        [MarkdownEditorCommand.EditFrontMatter] = new(VirtualKey.F2),
    };

    private readonly Dictionary<MarkdownEditorCommand, MarkdownShortcut> _map = new(DefaultMap);

    /// <summary>Gets the shortcuts that a new editor uses.</summary>
    public static IReadOnlyDictionary<MarkdownEditorCommand, MarkdownShortcut> Defaults { get; } = DefaultMap.AsReadOnly();

    /// <summary>Gets or sets the shortcut of a command. Null removes the shortcut.</summary>
    /// <param name="command">The command to read or change.</param>
    /// <returns>The current shortcut, or null when the command has none.</returns>
    /// <remarks>Assigning a shortcut that another command uses removes it from that command.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The command is unknown.</exception>
    /// <exception cref="ArgumentException">The shortcut is not <see cref="MarkdownShortcut.IsValid"/>.</exception>
    public MarkdownShortcut? this[MarkdownEditorCommand command]
    {
        get
        {
            Validate(command);
            return this._map.TryGetValue(command, out var shortcut) ? shortcut : null;
        }
        set
        {
            Validate(command);
            if (value is { } shortcut)
            {
                if (!shortcut.IsValid)
                {
                    throw new ArgumentException(
                        "A shortcut needs Ctrl or a function key, and only Ctrl, Shift, and Alt modifiers.", nameof(value));
                }

                if (this._map.TryGetValue(command, out var current) && current == shortcut)
                {
                    return;
                }

                if (this.CommandFor(shortcut) is { } other)
                {
                    this._map.Remove(other);
                }

                this._map[command] = shortcut;
            }
            else if (!this._map.Remove(command))
            {
                return;
            }

            this.Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Removes the shortcut of a command, so its key reaches the host instead.</summary>
    /// <param name="command">The command to leave without a shortcut.</param>
    public void Clear(MarkdownEditorCommand command)
    {
        this[command] = null;
    }

    /// <summary>Removes every command shortcut.</summary>
    public void ClearAll()
    {
        if (this._map.Count == 0)
        {
            return;
        }

        this._map.Clear();
        this.Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Restores the default shortcut of every command.</summary>
    public void Reset()
    {
        this._map.Clear();
        foreach (var (command, shortcut) in DefaultMap)
        {
            this._map[command] = shortcut;
        }

        this.Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Finds the command that a shortcut runs.</summary>
    /// <param name="shortcut">The pressed key and modifiers.</param>
    /// <returns>The command, or null when the shortcut is not assigned.</returns>
    public MarkdownEditorCommand? CommandFor(MarkdownShortcut shortcut)
    {
        foreach (var (command, value) in this._map)
        {
            if (value == shortcut)
            {
                return command;
            }
        }

        return null;
    }

    /// <summary>Gets menu text for a command shortcut, or an empty string when it has none.</summary>
    /// <param name="command">The command to describe.</param>
    /// <returns>Text such as Ctrl+Alt+1.</returns>
    public string GetText(MarkdownEditorCommand command)
    {
        return this[command]?.ToString() ?? "";
    }

    private static void Validate(MarkdownEditorCommand command)
    {
        if (!Enum.IsDefined(command))
        {
            throw new ArgumentOutOfRangeException(nameof(command));
        }
    }
}
