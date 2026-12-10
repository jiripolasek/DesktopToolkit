// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>A read-only node in one revision of a Markdown document.</summary>
public abstract class MarkdownNode
{
    /// <summary>Gets the snapshot that owns this node.</summary>
    public MarkdownDocumentSnapshot Document { get; }

    /// <summary>Gets the zero-based UTF-16 offset in the original source.</summary>
    public int SourceStart { get; }

    /// <summary>Gets the length in UTF-16 code units. The generated footnote section has an empty span.</summary>
    public int SourceLength { get; }

    internal MarkdownNode(MarkdownDocumentSnapshot document, int start, int length)
    {
        this.Document = document;
        this.SourceStart = Math.Clamp(start, 0, document.Text.Length);
        this.SourceLength = Math.Clamp(length, 0, document.Text.Length - this.SourceStart);
    }

    /// <summary>Returns the original Markdown covered by the node, including its delimiters.</summary>
    /// <returns>The exact source slice, or an empty string for a node with no authored range.</returns>
    public string GetSourceText()
    {
        return this.Document.Text.Substring(this.SourceStart, this.SourceLength);
    }
}
