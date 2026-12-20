// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;
using System.Numerics;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Svg;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed class WindowsSvgRenderer : IMarkdownSvgRenderer
{
    internal static WindowsSvgRenderer Instance { get; } = new();

    public Task<MarkdownSvgRaster> RenderAsync(
        Stream source,
        MarkdownSvgRenderOptions options,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() => RenderCore(source, options, cancellationToken), cancellationToken);
    }

    private static async Task<MarkdownSvgRaster> RenderCore(
        Stream source,
        MarkdownSvgRenderOptions options,
        CancellationToken cancellationToken)
    {
        using var reader = XmlReader.Create(
            source,
            new XmlReaderSettings
            {
                Async = true,
                DtdProcessing = DtdProcessing.Ignore,
                XmlResolver = null,
                MaxCharactersInDocument = MarkdownContentLimits.SvgCharacters
            });
        var root = (await XDocument.LoadAsync(reader, LoadOptions.PreserveWhitespace, cancellationToken)).Root;
        if (root?.Name.LocalName != "svg")
        {
            throw new InvalidDataException("Expected an SVG root element.");
        }

        var ns = root.Name.Namespace;
        if (root.Descendants(ns + "text").Any(t => !string.IsNullOrWhiteSpace(t.Value)))
        {
            throw new NotSupportedException("SVG text requires a renderer with text support.");
        }

        // Direct2D ignores anchor subtrees. Preserve their artwork and presentation attributes.
        foreach (var link in root.Descendants(ns + "a").ToArray())
        {
            link.Name = ns + "g";
        }

        var size = Viewport((string?)root.Attribute("width"), (string?)root.Attribute("height"), (string?)root.Attribute("viewBox"));
        var pixels = options.GetPixelSize(size);
        using var stream = new MemoryStream();
        root.Save(stream, SaveOptions.DisableFormatting);
        stream.Position = 0;
        using var input = stream.AsRandomAccessStream();
        var device = CanvasDevice.GetSharedDevice();
        using var svg = await CanvasSvgDocument.LoadAsync(device, input).AsTask(cancellationToken);
        using var target = new CanvasRenderTarget(device, pixels.Width, pixels.Height, 96);
        using (var draw = target.CreateDrawingSession())
        {
            draw.Clear(Microsoft.UI.Colors.Transparent);
            draw.Transform = Matrix3x2.CreateScale((float)(pixels.Width / size.Width), (float)(pixels.Height / size.Height));
            draw.DrawSvg(svg, size);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new(size, pixels, target.GetPixelBytes());
    }

    internal static Size Viewport(string? widthText, string? heightText, string? viewBox)
    {
        var box = viewBox?.Split([' ', ',', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        var viewBoxWidth = box is { Length: 4 } ? Length(box[2]) : null;
        var viewBoxHeight = box is { Length: 4 } ? Length(box[3]) : null;
        var width = Length(widthText);
        var height = Length(heightText);
        var ratio = viewBoxWidth / viewBoxHeight;
        return new(width ?? height * ratio ?? viewBoxWidth ?? 300, height ?? width / ratio ?? viewBoxHeight ?? 150);
    }

    private static double? Length(string? attribute)
    {
        var value = attribute.AsSpan().Trim();
        var end = value.Length;
        while (end > 0 && char.IsAsciiLetter(value[end - 1]))
        {
            end--;
        }

        var scale = value[end..] switch
        {
            "" or "px" => 1d,
            "pt" => 96d / 72,
            "pc" => 16,
            "in" => 96,
            "cm" => 96 / 2.54,
            "mm" => 96 / 25.4,
            "Q" or "q" => 96 / 101.6,
            _ => 0,
        };
        if (!double.TryParse(value[..end], NumberStyles.Float, CultureInfo.InvariantCulture, out var length))
        {
            return null;
        }

        var pixels = length * scale;
        return pixels > 0 && double.IsFinite(pixels) ? pixels : null;
    }
}
