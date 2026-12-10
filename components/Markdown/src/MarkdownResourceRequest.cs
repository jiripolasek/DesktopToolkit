// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Windows.Foundation;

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
    Guid? ResourceOwnerId = null);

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
/// <param name="IntrinsicSize">The decoded dimensions, when available.</param>
/// <param name="AvailableWidth">The available document or cell width in device-independent pixels.</param>
/// <param name="Placement">The image's placement within the document.</param>
/// <param name="DefaultSize">The dimensions the built-in layout would use.</param>
public readonly record struct MarkdownImageLayout(
    MarkdownImageSource Image,
    Size? IntrinsicSize,
    double AvailableWidth,
    MarkdownImagePlacement Placement,
    Size DefaultSize);
