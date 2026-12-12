// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Windows.UI;
using Windows.UI.Text;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Reusable appearance for a marker or a Markdown link shown as a badge.</summary>
/// <remarks>Selection and high contrast take precedence over custom colors.</remarks>
public sealed class MarkdownInlineTokenStyle
{
    /// <summary>Gets the optional glyph, bitmap or SVG beside the label.</summary>
    public MarkdownLinkIcon? Icon { get; init; }

    /// <summary>Gets the label color.</summary>
    public Color? Foreground { get; init; }

    /// <summary>Gets the theme brush key that takes precedence over <see cref="Foreground"/>.</summary>
    public string? ForegroundResourceKey { get; init; }

    /// <summary>Gets the fill.</summary>
    public Color? Background { get; init; }

    /// <summary>Gets the theme brush key that takes precedence over <see cref="Background"/>.</summary>
    public string? BackgroundResourceKey { get; init; }

    /// <summary>Gets the label color on hover.</summary>
    public Color? HoverForeground { get; init; }

    /// <summary>Gets the theme brush key that takes precedence over <see cref="HoverForeground"/>.</summary>
    public string? HoverForegroundResourceKey { get; init; }

    /// <summary>Gets the fill on hover.</summary>
    public Color? HoverBackground { get; init; }

    /// <summary>Gets the theme brush key that takes precedence over <see cref="HoverBackground"/>.</summary>
    public string? HoverBackgroundResourceKey { get; init; }

    /// <summary>Gets the outline color.</summary>
    public Color? BorderColor { get; init; }

    /// <summary>Gets the theme brush key that takes precedence over <see cref="BorderColor"/>.</summary>
    public string? BorderColorResourceKey { get; init; }

    /// <summary>Gets the outline width in DIPs. Zero hides the outline.</summary>
    public double BorderThickness { get; init; } = 1;

    /// <summary>Gets the corner radius in DIPs.</summary>
    public double CornerRadius { get; init; } = 4;

    /// <summary>Gets the space around the content in DIPs. Null uses font-relative spacing.</summary>
    public Thickness? Padding { get; init; }

    /// <summary>Gets the label size relative to the surrounding font size.</summary>
    public double FontScale { get; init; } = 1;

    /// <summary>Gets the optional label font weight.</summary>
    public FontWeight? FontWeight { get; init; }

    /// <summary>Gets the default pointer hint for badges using this style.</summary>
    public string? ToolTip { get; init; }

    /// <summary>Gets the default accessible description in addition to the label.</summary>
    public string? AutomationDescription { get; init; }
}

public sealed partial class MarkdownConfiguration
{
    private MarkdownInlineTokenStyle _inlineTokenStyle = new();

    /// <summary>Gets or sets the appearance of tokens without their own style.</summary>
    public MarkdownInlineTokenStyle InlineTokenStyle
    {
        get => this._inlineTokenStyle;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (this._inlineTokenStyle != value)
            {
                this._inlineTokenStyle = value;
                this.Changed(nameof(this.InlineTokenStyle));
            }
        }
    }
}
