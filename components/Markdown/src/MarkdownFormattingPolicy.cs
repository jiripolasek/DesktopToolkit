// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Common Markdown block styles a host can allow authors to create.</summary>
[Flags]
public enum MarkdownBlockFormatOptions
{
    /// <summary>Ordinary paragraphs.</summary>
    None = 0,

    /// <summary>Headings at any level.</summary>
    Headings = 1,

    /// <summary>Unordered lists, including task lists when enabled.</summary>
    BulletedLists = 2,

    /// <summary>Numbered lists.</summary>
    OrderedLists = 4,

    /// <summary>Blockquotes, including alerts when enabled.</summary>
    Blockquotes = 8,

    /// <summary>Fenced, indented, and preformatted code blocks.</summary>
    CodeBlocks = 16,

    /// <summary>Horizontal thematic breaks.</summary>
    ThematicBreaks = 32,

    /// <summary>All supported block styles.</summary>
    All = Headings | BulletedLists | OrderedLists | Blockquotes | CodeBlocks | ThematicBreaks,
}

/// <summary>Controls text and paragraph styles introduced through formatted editing.</summary>
/// <param name="TextFormats">Allowed inline formats.</param>
/// <param name="BlockFormats">Allowed block styles. Paragraphs are always available.</param>
public sealed record MarkdownFormattingPolicy(
    MarkdownTextFormat TextFormats = MarkdownTextFormat.All,
    MarkdownBlockFormatOptions BlockFormats = MarkdownBlockFormatOptions.All)
{
    /// <summary>Allows every text and block style supported by the configured dialect.</summary>
    public static MarkdownFormattingPolicy Default { get; } = new();

    internal bool Allows(MarkdownBlockFormatOptions style)
    {
        return (this.BlockFormats & style) == style;
    }

    internal bool AllowsPrefix(string prefix)
    {
        return prefix.Length == 0
               || this.Allows(
                   prefix[0] switch
                   {
                       '#' => MarkdownBlockFormatOptions.Headings,
                       '>' => MarkdownBlockFormatOptions.Blockquotes,
                       '-' => MarkdownBlockFormatOptions.BulletedLists,
                       '1' => MarkdownBlockFormatOptions.OrderedLists,
                       _ => MarkdownBlockFormatOptions.None,
                   });
    }
}
