// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
using Markdig.Syntax.Inlines;
using Windows.Graphics.Imaging;

namespace JPSoftworks.DesktopToolkit.Controls;

internal readonly partial record struct MarkdownPictureSources(string? Light, string? Dark)
{
    private static readonly Lazy<HashSet<string>> RasterTypes = new(() => BitmapDecoder.GetDecoderInformationEnumerator()
        .SelectMany(decoder => decoder.MimeTypes).ToHashSet(StringComparer.OrdinalIgnoreCase));

    internal static MarkdownPictureSources FromHtml(HtmlNode image)
    {
        if (image.ParentNode?.Name != "picture")
        {
            return default;
        }

        var result = default(MarkdownPictureSources);
        for (var prev = image.PreviousSibling; prev is not null; prev = prev.PreviousSibling)
        {
            if (prev.Name == "source")
            {
                result = result.Prepend(prev);
            }
        }

        return result;
    }

    internal static MarkdownPictureSources FromInline(HtmlInline image)
    {
        var result = default(MarkdownPictureSources);
        for (var prev = image.PreviousSibling; prev is not null; prev = prev.PreviousSibling)
        {
            if (prev is LineBreakInline || prev is LiteralInline text && text.Content.AsSpan().Trim().IsEmpty)
            {
                continue;
            }

            if (prev is not HtmlInline html)
            {
                break;
            }

            if (html.Tag.StartsWith("<!--", StringComparison.Ordinal))
            {
                continue;
            }

            if (html.Tag.StartsWith("</", StringComparison.Ordinal))
            {
                break;
            }

            var name = MarkdownInlineHtml.Name(html.Tag);
            if (name == "picture" && !html.Tag.EndsWith("/>", StringComparison.Ordinal))
            {
                return result;
            }

            if (name != "source")
            {
                break;
            }

            result = result.Prepend(HtmlNode.CreateNode(html.Tag));
        }

        return default;
    }

    private MarkdownPictureSources Prepend(HtmlNode source)
    {
        var type = source.GetAttributeValue("type", "").Split(';')[0].Trim();
        if (type.Length != 0 && !type.Equals("image/svg+xml", StringComparison.OrdinalIgnoreCase) && !RasterTypes.Value.Contains(type))
        {
            return this;
        }

        var address = FirstCandidate(WebUtility.HtmlDecode(source.GetAttributeValue("srcset", "")));
        if (address is null)
        {
            return this;
        }

        var media = WebUtility.HtmlDecode(source.GetAttributeValue("media", "")).Trim();
        if (media.Length == 0)
        {
            return new(address, address);
        }

        var result = this;
        foreach (var query in media.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (query.Equals("all", StringComparison.OrdinalIgnoreCase) || query.Equals("screen", StringComparison.OrdinalIgnoreCase))
            {
                return new(address, address);
            }

            var match = ColorScheme().Match(query);
            if (!match.Success)
            {
                continue;
            }

            result = match.Groups[1].Value.Equals("light", StringComparison.OrdinalIgnoreCase)
                ? result with { Light = address }
                : result with { Dark = address };
        }

        return result;
    }

    [GeneratedRegex(
        @"^(?:(?:only\s+)?(?:screen|all)\s+and\s+)?\(\s*prefers-color-scheme\s*:\s*(light|dark)\s*\)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ColorScheme();

    private static string? FirstCandidate(ReadOnlySpan<char> candidates)
    {
        while (!(candidates = candidates.TrimStart(" \t\r\n\f,")).IsEmpty)
        {
            var end = candidates.IndexOfAny(" \t\r\n\f");
            var token = end < 0 ? candidates : candidates[..end];
            candidates = candidates[token.Length..];
            var url = token.TrimEnd(',');
            if (url.Length != token.Length || candidates.IsEmpty)
            {
                return url.ToString();
            }

            var comma = candidates.IndexOf(',');
            var descriptor = (comma < 0 ? candidates : candidates[..comma]).Trim();
            if (descriptor.IsEmpty || ValidDescriptor(descriptor))
            {
                return url.ToString();
            }

            if (comma < 0)
            {
                break;
            }

            candidates = candidates[(comma + 1)..];
        }

        return null;
    }

    internal static bool ValidDescriptor(ReadOnlySpan<char> descriptor)
    {
        return descriptor[^1] switch
        {
            'w' => uint.TryParse(descriptor[..^1], NumberStyles.None, CultureInfo.InvariantCulture, out var width) && width > 0,
            'x' => double.TryParse(descriptor[..^1], NumberStyles.Float, CultureInfo.InvariantCulture, out var density)
                   && double.IsFinite(density)
                   && density > 0,
            _ => false,
        };
    }
}
