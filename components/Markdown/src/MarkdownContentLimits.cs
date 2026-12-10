// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Xml;
using HtmlAgilityPack;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace JPSoftworks.DesktopToolkit.Controls;

internal static class MarkdownContentLimits
{
    internal const int ClipboardCharacters = 2 * 1024 * 1024;
    internal const int HtmlDepth = 96;
    internal const int TableColumns = 256;
    internal const int TableSlots = 65536;
    internal const int ImageBytes = 32 * 1024 * 1024;
    internal const int ImagePixels = 32 * 1024 * 1024;
    internal const int SvgCharacters = 4 * 1024 * 1024;
    internal const int SvgNodes = 32768;

    internal static bool FitsTable(int rows, int columns)
    {
        return columns <= TableColumns && (long)rows * Math.Max(columns, 1) <= TableSlots;
    }

    internal static bool FitsRaster(uint width, uint height)
    {
        return (ulong)width * height <= ImagePixels;
    }

    internal static bool FitsTable(Markdig.Extensions.Tables.Table table)
    {
        return FitsTable(
            table.Count,
            Math.Max(
                table.ColumnDefinitions.Count,
                table.OfType<Markdig.Extensions.Tables.TableRow>().Select(row => row.Count).DefaultIfEmpty().Max()));
    }

    internal static HtmlDocument? ParseHtml(string source, bool fixNestedTags = false, int maxDepth = HtmlDepth)
    {
        var document = new HtmlDocument { OptionFixNestedTags = fixNestedTags, OptionMaxNestedChildNodes = maxDepth };
        try
        {
            document.LoadHtml(source);
            return document;
        }
        // HtmlAgilityPack reports its per-document depth limit with System.Exception.
        catch (Exception error) when (error.GetType() == typeof(Exception) || error is ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }

    internal static async Task<BitmapDecoder> ReadBitmapHeaderAsync(IRandomAccessStream stream, CancellationToken token)
    {
        if (stream.Size > ImageBytes)
        {
            throw new InvalidDataException("Image exceeds the encoded size limit.");
        }

        var decoder = await BitmapDecoder.CreateAsync(stream).AsTask(token);
        if (!FitsRaster(decoder.PixelWidth, decoder.PixelHeight))
        {
            throw new InvalidDataException("Image exceeds the decoded size limit.");
        }

        stream.Seek(0);
        return decoder;
    }

    internal static MarkdownSvgDocument ReadSvg(Stream source, CancellationToken token)
    {
        CheckSvg(source, token);
        using var reader = XmlReader.Create(
            source,
            new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null, MaxCharactersInDocument = SvgCharacters });
        if (reader.MoveToContent() != XmlNodeType.Element || reader.LocalName != "svg")
        {
            throw new InvalidDataException("Expected an SVG root element.");
        }

        var viewport = WindowsSvgRenderer.Viewport(
            reader.GetAttribute("width"), reader.GetAttribute("height"), reader.GetAttribute("viewBox"));
        using var content = new MemoryStream();
        using (var writer = XmlWriter.Create(
                   content, new XmlWriterSettings { Encoding = new System.Text.UTF8Encoding(false), OmitXmlDeclaration = true }))
        {
            writer.WriteNode(reader, true);
        }

        return new(content.ToArray(), viewport);
    }

    internal static void CheckSvg(Stream stream, CancellationToken token, int maxNodes = SvgNodes)
    {
        using var reader = XmlReader.Create(
            stream,
            new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null, MaxCharactersInDocument = SvgCharacters, });
        var count = 0;
        while (reader.Read())
        {
            token.ThrowIfCancellationRequested();
            if (++count > maxNodes || reader.Depth >= HtmlDepth)
            {
                throw new InvalidDataException("SVG exceeds the document limits.");
            }
        }

        stream.Position = 0;
    }
}
