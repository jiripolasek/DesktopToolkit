// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownEditor
{
    /// <summary>Copies the selection to the clipboard and removes it.</summary>
    /// <returns>True when the selection was copied and removed.</returns>
    public bool Cut()
    {
        return !this.IsReadOnly && !this.Session.Selection.Empty && this.CopySelection(true);
    }

    /// <summary>Copies the selection to the clipboard as Markdown, HTML, and plain text.</summary>
    /// <returns>True when the selection was placed on the clipboard.</returns>
    public bool Copy()
    {
        return !this.Session.Selection.Empty && this.CopySelection();
    }

    /// <summary>Pastes the best supported clipboard format at the selection.</summary>
    /// <returns>True when the clipboard content changed the document.</returns>
    public Task<bool> PasteAsync()
    {
        return this.PasteAsync(null);
    }

    /// <summary>Pastes literal clipboard text, bypassing rich formats, link handling and image import.</summary>
    /// <returns>True when the clipboard text changed the document.</returns>
    public Task<bool> PastePlainTextAsync()
    {
        return this.PasteAsync(null, plainText: true);
    }

    /// <summary>Selects the whole editable document.</summary>
    /// <returns>True when the selection changed.</returns>
    public bool SelectAll()
    {
        this.FlushInput();
        return this.Session.Document.Source.Length > this.Session.Document.BodyStart
               && this.Session.Select(0, this.Session.Document.Text.Length, entireDocument: true);
    }

    /// <summary>Removes inline formatting that covers the whole selection as one undoable edit.</summary>
    /// <returns>True when at least one format was removed.</returns>
    public bool ClearFormatting()
    {
        if (this.IsReadOnly)
        {
            return false;
        }

        this.FlushInput();
        var removed = this.Session.ClearInlineStyles((MarkdownStyle)MarkdownTextFormat.All);
        if (removed)
        {
            this.FocusDocument();
        }

        return removed;
    }
}
