// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Specifies the underline drawn beneath a link label.</summary>
public enum MarkdownLinkUnderline
{
    /// <summary>A continuous underline.</summary>
    Solid,

    /// <summary>Leaves the link label without a link underline.</summary>
    None,

    /// <summary>An underline made of short dashes.</summary>
    Dashed,

    /// <summary>An underline made of dots.</summary>
    Dotted,
}

/// <summary>Controls the appearance of a link label in the viewer and editor.</summary>
public readonly record struct MarkdownLinkStyle
{
    /// <summary>Gets the normal underline. The default is solid.</summary>
    public MarkdownLinkUnderline Underline { get; init; }

    /// <summary>Gets the underline on pointer hover. Null keeps the normal underline.</summary>
    public MarkdownLinkUnderline? HoverUnderline { get; init; }

    /// <summary>Gets the link foreground on pointer hover. Null uses the theme.</summary>
    /// <remarks>
    /// Applies to the label and glyphs that inherit its foreground. High contrast and selection use the control's foreground colors.
    /// </remarks>
    public Color? HoverForeground { get; init; }

    /// <summary>Gets the label color.</summary>
    public Color? Foreground { get; init; }

    /// <summary>Gets the theme brush key that takes precedence over <see cref="Foreground"/>.</summary>
    public string? ForegroundResourceKey { get; init; }

    /// <summary>Gets the fill.</summary>
    public Color? Background { get; init; }

    /// <summary>Gets the theme brush key that takes precedence over <see cref="Background"/>.</summary>
    public string? BackgroundResourceKey { get; init; }

    /// <summary>Gets the theme brush key that takes precedence over <see cref="HoverForeground"/>.</summary>
    public string? HoverForegroundResourceKey { get; init; }

    /// <summary>Gets the fill on hover.</summary>
    public Color? HoverBackground { get; init; }

    /// <summary>Gets the theme brush key that takes precedence over <see cref="HoverBackground"/>.</summary>
    public string? HoverBackgroundResourceKey { get; init; }

    /// <summary>Gets the pointer hint. Null uses the authored Markdown link title.</summary>
    public string? ToolTip { get; init; }

    /// <summary>Gets the accessible description. Null uses the pointer hint.</summary>
    public string? AutomationDescription { get; init; }
}

/// <summary>Matches a link's entire authored destination to a label style.</summary>
/// <param name="Pattern">A case-insensitive pattern. Use * for any run, ? for one character, and a backslash to escape either.</param>
/// <param name="Style">The style used for a matching link.</param>
public readonly record struct MarkdownLinkStylePattern(string Pattern, MarkdownLinkStyle Style);
