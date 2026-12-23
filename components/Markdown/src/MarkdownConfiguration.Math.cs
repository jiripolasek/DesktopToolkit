// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownConfiguration
{
    /// <summary>Gets or initializes the renderer that enables dollar expressions and math blocks. Null disables math.</summary>
    /// <remarks>
    /// Supply the renderer before loading text. It enables inline dollar expressions, display equations
    /// and math code fences. Explicit block registrations take precedence.
    /// </remarks>
    public IMarkdownMathRenderer? MathRenderer
    {
        get => this.Registry?.MathRenderer;
        init => this.Registry = MarkdownExtensionRegistry.Create(this.BlockExtensions, this.InlineTokens, this.LinkTokenPatterns, value);
    }
}
