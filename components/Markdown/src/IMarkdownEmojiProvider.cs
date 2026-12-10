// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Resolves Markdown emoji shortcodes while parsing a document.</summary>
public interface IMarkdownEmojiProvider
{
    /// <summary>Resolves an exact shortcode, including both colons. Return null to use the built-in Unicode mapping.</summary>
    /// <param name="shortcode">Exact case-sensitive shortcode with both colons, such as <c>:shipit:</c>.</param>
    /// <returns>Unicode or artwork for this alias, or null to try the built-in Unicode mapping.</returns>
    /// <remarks>Lookups must be synchronous, thread-safe and stable for the lifetime of a snapshot. A failed lookup uses the built-in mapping. Artwork loads separately.</remarks>
    MarkdownEmoji? Resolve(string shortcode);
}

/// <summary>A system emoji or an inline image supplied for an emoji shortcode.</summary>
public sealed class MarkdownEmoji
{
    /// <summary>Gets the Unicode text element, or null for artwork.</summary>
    public string? Unicode { get; }

    /// <summary>Gets the artwork address, or null for a Unicode emoji.</summary>
    public Uri? ImageUri { get; }

    /// <summary>Gets the optional accessible name of the artwork. Its shortcode supplies the default.</summary>
    public string? Description { get; }

    private MarkdownEmoji(string? unicode, Uri? imageUri, string? description)
    {
        (this.Unicode, this.ImageUri, this.Description) = (unicode, imageUri, description);
    }

    /// <summary>Creates an emoji from one Unicode text element, including a multi-code-point sequence.</summary>
    /// <param name="unicode">One printable Unicode text element, which can contain several code points.</param>
    /// <returns>An emoji rendered with the system font.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="unicode"/> is null.</exception>
    /// <exception cref="ArgumentException">The value is empty, contains a control character or spans more than one text element.</exception>
    public static MarkdownEmoji FromUnicode(string unicode)
    {
        ArgumentException.ThrowIfNullOrEmpty(unicode);
        if (StringInfo.GetNextTextElementLength(unicode) != unicode.Length || unicode.Any(char.IsControl))
        {
            throw new ArgumentException("An emoji must be one printable text element.", nameof(unicode));
        }

        return new(unicode, null, null);
    }

    /// <summary>Creates an emoji whose artwork is loaded through the Markdown image loader.</summary>
    /// <param name="imageUri">Address to pass to the image loader.</param>
    /// <param name="description">Accessible label, or null to use the shortcode.</param>
    /// <returns>An emoji rendered as inline artwork.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="imageUri"/> is null.</exception>
    public static MarkdownEmoji FromImage(Uri imageUri, string? description = null)
    {
        ArgumentNullException.ThrowIfNull(imageUri);
        return new(null, imageUri, description);
    }
}
