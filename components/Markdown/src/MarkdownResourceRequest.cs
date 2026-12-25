// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Windows.Foundation;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Identifies the use of a document resource.</summary>
public enum MarkdownResourceKind
{
    /// <summary>A navigable hyperlink.</summary>
    Link,

    /// <summary>An embedded image, including an SVG or picture source.</summary>
    Image,
}

/// <summary>A document resource before applying the built-in URI policy.</summary>
/// <param name="Kind">The kind of resource being resolved or activated.</param>
/// <param name="Address">The destination as interpreted by the Markdown parser.</param>
/// <param name="DocumentUri">The base URI supplied by the host, if any.</param>
/// <param name="ResolvedUri">Proposed absolute URI, or null if unresolved. The host must authorize it before opening it.</param>
/// <param name="ResourceOwnerId">The host-assigned draft owner, if any.</param>
public readonly record struct MarkdownResourceRequest(
    MarkdownResourceKind Kind,
    string Address,
    Uri? DocumentUri,
    Uri? ResolvedUri,
    Guid? ResourceOwnerId = null);

/// <summary>Places an icon relative to the link label in reading order.</summary>
public enum MarkdownLinkIconPlacement
{
    /// <summary>Positions the icon before the label.</summary>
    BeforeLabel,

    /// <summary>Positions the icon after the label.</summary>
    AfterLabel,
}

/// <summary>Describes a decorative font glyph or image drawn alongside a Markdown link.</summary>
/// <param name="Glyph">A single icon glyph.</param>
/// <param name="FontFamily">The font containing the glyph.</param>
public readonly record struct MarkdownLinkIcon(string Glyph, string FontFamily = "Segoe MDL2 Assets")
{
    internal const double DefaultFontScale = 0.72;

    /// <summary>Gets the bitmap or SVG source for an image icon.</summary>
    public MarkdownImageSource? Image { get; private init; }

    /// <summary>Gets the icon placement. Defaults to before the label.</summary>
    public MarkdownLinkIconPlacement Placement { get; init; }

    /// <summary>Gets the icon size relative to the adjacent font size. Defaults to 0.72.</summary>
    /// <remarks>Nonpositive or nonfinite values use the default.</remarks>
    public double FontScale { get; init; } = DefaultFontScale;

    /// <summary>Gets the glyph color. The link foreground is the default.</summary>
    public Color? Foreground { get; init; }

    /// <summary>Gets the key of a solid color brush in the Markdown theme.</summary>
    /// <remarks>
    /// For font glyphs, the brush takes precedence over <see cref="Foreground"/>. SecondaryLinkIconForeground has a muted default.
    /// Selection and high contrast use the control's foreground colors.
    /// </remarks>
    public string? ForegroundResourceKey { get; init; }

    /// <summary>Creates a bitmap or SVG icon loaded when it enters the viewport.</summary>
    /// <param name="address">The image address, resolved through the document's image pipeline.</param>
    /// <remarks>The artwork fits inside a square sized by <see cref="FontScale"/> and keeps its colors.</remarks>
    public static MarkdownLinkIcon FromImage(string address)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(address);
        return new("") { Image = new(address, "") };
    }
}

/// <summary>Matches a link's entire authored destination to an icon rule.</summary>
/// <param name="Pattern">A case-insensitive pattern. Use * for any run, ? for one character, and a backslash to escape either.</param>
/// <param name="Icon">The icon to use. A default icon suppresses fallback.</param>
public readonly record struct MarkdownLinkIconPattern(string Pattern, MarkdownLinkIcon Icon)
{
    internal Func<MarkdownResourceRequest, string, MarkdownLinkIcon?>? Selector { get; private init; }

    /// <summary>Creates a pattern that asks the host to choose an icon for a matched destination.</summary>
    /// <param name="pattern">The pattern matched against the entire authored destination.</param>
    /// <param name="selectIcon">
    /// Selects an icon from the resource request and rendered label. Return null to try later rules.
    /// Return an empty icon to suppress fallback.
    /// </param>
    /// <remarks>
    /// The callback runs synchronously on the UI thread when matching text is realized.
    /// The resolved URI may be null. Call RefreshRendering on the control after changing host icon data.
    /// </remarks>
    public static MarkdownLinkIconPattern FromCallback(string pattern, Func<MarkdownResourceRequest, string, MarkdownLinkIcon?> selectIcon)
    {
        ArgumentException.ThrowIfNullOrEmpty(pattern);
        ArgumentNullException.ThrowIfNull(selectIcon);
        return new(pattern, default) { Selector = selectIcon };
    }
}

/// <summary>Describes an image for layout and viewer preloading.</summary>
public sealed class MarkdownImageMetadata
{
    /// <summary>Creates a description for layout and preloading.</summary>
    /// <param name="originalSize">The original dimensions in pixels after orientation, or null if unknown.</param>
    /// <param name="canPreload">Whether the viewer may open the image before it is visible.</param>
    /// <exception cref="ArgumentOutOfRangeException">A supplied dimension is not positive and finite.</exception>
    public MarkdownImageMetadata(Size? originalSize = null, bool canPreload = true)
    {
        if (originalSize is { } size
            && (!double.IsFinite(size.Width) || !double.IsFinite(size.Height) || size.Width <= 0 || size.Height <= 0))
        {
            throw new ArgumentOutOfRangeException(nameof(originalSize));
        }

        this.OriginalSize = originalSize;
        this.CanPreload = canPreload;
    }

    /// <summary>Gets the original dimensions in pixels, even when the provider supplies a thumbnail.</summary>
    public Size? OriginalSize { get; }

    /// <summary>Gets whether the viewer may preload this image. The default is true.</summary>
    public bool CanPreload { get; }
}

/// <summary>Describes an authored raster or SVG image before its bytes are loaded.</summary>
/// <param name="Image">The image, including its HTML attributes.</param>
/// <param name="Address">The selected picture source or image address before URI resolution.</param>
/// <param name="DocumentUri">The base URI supplied by the host, if any.</param>
/// <param name="ResolvedUri">Proposed absolute image URI, or null if unresolved. It can be outside the built-in loader's policy.</param>
/// <param name="ResourceOwnerId">The host-assigned draft owner, if any.</param>
public readonly record struct MarkdownImageRequest(
    MarkdownImageSource Image,
    string Address,
    Uri? DocumentUri,
    Uri? ResolvedUri,
    Guid? ResourceOwnerId = null)
{
    /// <summary>Gets whether the viewer started this request for an offscreen image.</summary>
    /// <remarks>The value stays the same if the image becomes visible while the request is running.</remarks>
    public bool IsPreload { get; internal init; }

    /// <summary>Gets the desired width in physical pixels, or zero for no width constraint.</summary>
    public int DesiredPixelWidth { get; internal init; }

    /// <summary>Gets the desired height in physical pixels, or zero for no height constraint.</summary>
    public int DesiredPixelHeight { get; internal init; }
}

/// <summary>Supplies an image file or clipboard bitmap to the host for import.</summary>
/// <param name="Content">Encoded image data, readable until the callback returns. Clipboard bitmaps are PNG.</param>
/// <param name="FileName">The suggested file name, including its extension.</param>
/// <param name="ContentType">The image media type.</param>
/// <param name="SourceUri">The original file URI when one is available.</param>
/// <param name="DocumentUri">The destination document URI supplied by the host.</param>
/// <param name="ResourceOwnerId">The host-assigned draft owner, if any.</param>
public sealed record MarkdownImageImportRequest(
    Stream Content,
    string FileName,
    string ContentType,
    Uri? SourceUri,
    Uri? DocumentUri,
    Guid? ResourceOwnerId = null);

/// <summary>Identifies how an image participates in the document layout.</summary>
public enum MarkdownImagePlacement
{
    /// <summary>An image alongside text.</summary>
    Inline,

    /// <summary>An image occupying its own paragraph.</summary>
    Standalone,

    /// <summary>An image inside a table cell.</summary>
    TableCell,
}

/// <summary>Describes one image layout pass in the viewer or canvas editor.</summary>
/// <param name="Image">The authored image, including any width and height.</param>
/// <param name="IntrinsicSize">The reported original size, or the supplied image dimensions before local downsampling when known.</param>
/// <param name="AvailableWidth">The available document or cell width in device-independent pixels.</param>
/// <param name="Placement">The image's placement within the document.</param>
/// <param name="DefaultSize">The dimensions the built-in layout would use.</param>
public readonly record struct MarkdownImageLayout(
    MarkdownImageSource Image,
    Size? IntrinsicSize,
    double AvailableWidth,
    MarkdownImagePlacement Placement,
    Size DefaultSize);
