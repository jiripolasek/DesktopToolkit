// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>A scroll position expressed in Markdown source terms, so an editor and a viewer can follow each other.</summary>
/// <param name="SourceOffset">The source offset of the block at the top of the viewport.</param>
/// <param name="Progress">How far that block is scrolled out of view, from 0 to 1.</param>
/// <param name="IsAtEnd">True when the view is scrolled to the end of the document.</param>
public readonly record struct MarkdownScrollAnchor(int SourceOffset, double Progress, bool IsAtEnd = false);
