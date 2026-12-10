// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Supplies a parsed Markdown block for optional native rendering.</summary>
public sealed class MarkdownBlockRenderingEventArgs : EventArgs
{
    /// <summary>Gets the snapshot's read-only description of the block being rendered.</summary>
    public MarkdownBlock Block { get; }

    /// <summary>Gets or sets a new element for this viewer. Leave null to continue with the configured factory and built-in renderer.</summary>
    public FrameworkElement? Element { get; set; }

    internal MarkdownBlockRenderingEventArgs(MarkdownBlock block)
    {
        this.Block = block;
    }
}
