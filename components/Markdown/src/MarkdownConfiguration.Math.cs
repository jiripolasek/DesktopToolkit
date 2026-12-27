// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownConfiguration
{
    /// <summary>Gets or sets the renderer that enables dollar expressions and math blocks. Null disables math.</summary>
    /// <remarks>
    /// The renderer enables inline dollar expressions, display equations
    /// and math code fences. Explicit block registrations take precedence.
    /// </remarks>
    public IMarkdownMathRenderer? MathRenderer
    {
        get => this.Registry?.MathRenderer;
        set
        {
            if (ReferenceEquals(this.MathRenderer, value))
            {
                return;
            }

            this.Registry = MarkdownExtensionRegistry.Create(this.BlockExtensions, this.InlineTokens, this.LinkTokenPatterns, value);
            this.Changed(nameof(this.MathRenderer));
        }
    }
}
