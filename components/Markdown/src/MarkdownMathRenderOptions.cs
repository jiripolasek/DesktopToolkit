// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Specifies how to typeset one Markdown equation.</summary>
public sealed class MarkdownMathRenderOptions
{
    /// <summary>Gets the surrounding font size in DIPs.</summary>
    public float FontSize { get; init; } = 14;

    /// <summary>Gets whether to use display math spacing and operator sizes.</summary>
    public bool IsDisplayStyle { get; init; }
}
