// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Xml;
using SkiaSharp;
using Svg;
using Svg.Model;
using Svg.Skia;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Renders static SVG images with Svg.Skia and system fonts.</summary>
public sealed class SkiaSvgRenderer : IMarkdownSvgRenderer
{
    /// <inheritdoc/>
    public Task<MarkdownSvgRaster> RenderAsync(
        Stream source,
        MarkdownSvgRenderOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(options);
        return Task.Run(() => Rasterize(source, options, cancellationToken), cancellationToken);
    }

    private static MarkdownSvgRaster Rasterize(Stream input, MarkdownSvgRenderOptions options, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var svg = new SKSvg();
        var policy = new SvgDocumentLoadOptions
        {
            ProcessingMode = SvgProcessingMode.SecureStatic, ExternalResources = SvgExternalResourcePolicy.SameDocumentAndDataOnly,
        };
        using var xml = XmlReader.Create(input, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null });
        if (xml.MoveToContent() != XmlNodeType.Element || xml.LocalName != "svg")
        {
            throw new InvalidDataException("Expected an SVG root element.");
        }

        using var content = new MemoryStream();
        using (var writer = XmlWriter.Create(content))
        {
            writer.WriteNode(xml, true);
        }

        content.Position = 0;
        token.ThrowIfCancellationRequested();
        var picture = svg.Load(content, new SvgParameters(null, null, null, policy))
                      ?? throw new InvalidDataException("The SVG could not be rendered.");
        var bounds = picture.CullRect;
        var size = new Size(bounds.Width, bounds.Height);
        var pixels = options.GetPixelSize(size);
        token.ThrowIfCancellationRequested();
        using var bitmap = new SKBitmap(pixels.Width, pixels.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        canvas.Scale(pixels.Width / bounds.Width, pixels.Height / bounds.Height);
        canvas.Translate(-bounds.Left, -bounds.Top);
        canvas.DrawPicture(picture);
        token.ThrowIfCancellationRequested();
        return new(size, pixels, bitmap.Bytes);
    }
}
