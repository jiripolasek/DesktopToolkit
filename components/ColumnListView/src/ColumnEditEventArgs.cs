// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>
///     Raised when the user confirms an inline edit with changed text. The host applies the change (for example a
///     rename) or sets <see cref="Cancel" /> with an optional <see cref="Error" /> to keep the editor open.
/// </summary>
public sealed class ColumnEditCommittingEventArgs(object item, string columnId, string oldText, string newText) : EventArgs
{
    /// <summary>Gets the row item being edited.</summary>
    public object Item { get; } = item;

    /// <summary>Gets the ID of the edited column.</summary>
    public string ColumnId { get; } = columnId;

    /// <summary>Gets the text shown when the editor opened.</summary>
    public string OldText { get; } = oldText;

    /// <summary>Gets the text proposed by the user.</summary>
    public string NewText { get; } = newText;

    /// <summary>Gets or sets whether the edit should stay open.</summary>
    public bool Cancel { get; set; }

    /// <summary>Shown beside the editor when <see cref="Cancel" /> is set.</summary>
    public string? Error { get; set; }
}

/// <summary>Provides details of a completed or abandoned inline edit.</summary>
public sealed class ColumnEditEndedEventArgs(object item, string columnId, bool committed, string text) : EventArgs
{
    /// <summary>Gets the row item being edited.</summary>
    public object Item { get; } = item;

    /// <summary>Gets the ID of the edited column.</summary>
    public string ColumnId { get; } = columnId;

    /// <summary>True when changed text was accepted; false for Escape, unchanged text or an abandoned edit.</summary>
    public bool Committed { get; } = committed;

    /// <summary>Gets the text when the editor closed.</summary>
    public string Text { get; } = text;
}
