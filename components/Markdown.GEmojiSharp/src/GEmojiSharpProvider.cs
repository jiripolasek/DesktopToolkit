// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using GEmojiSharp;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Resolves GitHub emoji aliases using the GEmojiSharp catalog.</summary>
/// <remarks>Unicode emoji use the system font. GitHub artwork uses the host's Markdown image loader.</remarks>
public sealed class GEmojiSharpProvider : IMarkdownEmojiProvider
{
    /// <inheritdoc/>
    public MarkdownEmoji? Resolve(string shortcode)
    {
        ArgumentNullException.ThrowIfNull(shortcode);
        if (shortcode.Length < 3 || shortcode[0] != ':' || shortcode[^1] != ':')
        {
            return null;
        }

        var entry = Emoji.Get(shortcode);
        if (!string.IsNullOrEmpty(entry.Raw))
        {
            return MarkdownEmoji.FromUnicode(entry.Raw);
        }

        if (string.IsNullOrEmpty(entry.Filename))
        {
            return null;
        }

        var address = new Uri("https://github.githubassets.com/images/icons/emoji/" + Uri.EscapeDataString(entry.Filename) + ".png");
        return MarkdownEmoji.FromImage(address, entry.Description);
    }
}
