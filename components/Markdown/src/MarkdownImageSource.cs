// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.Frozen;
using System.Globalization;
using System.Net;
using System.Runtime.CompilerServices;
using HtmlAgilityPack;
using Markdig.Renderers.Html;
using Markdig.Syntax.Inlines;
using Microsoft.UI.Xaml;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Describes a Markdown or HTML image as authored in the document.</summary>
/// <param name="Url">The image destination before URI resolution.</param>
/// <param name="Label">The alternative text.</param>
/// <param name="Title">The optional title.</param>
/// <param name="Width">The authored width in pixels or as a percentage.</param>
/// <param name="Height">The authored height in pixels.</param>
public sealed record MarkdownImageSource(string? Url, string Label, string Title = "", string Width = "", string Height = "")
{
    private static readonly ConditionalWeakTable<string, FrozenDictionary<string, string>> Tags = new();

    /// <summary>Gets the original HTML opening tag, or null for Markdown image syntax.</summary>
    public string? OriginalHtml { get; internal init; }

    internal MarkdownPictureSources PictureSources { get; init; }

    internal double? WidthPercentage =>
        this.Width.AsSpan().TrimEnd().EndsWith("%", StringComparison.Ordinal) ? Length(this.Width, true) : null;

    /// <summary>Gets the original shortcode for provider-supplied emoji artwork, or null for a document image.</summary>
    public string? EmojiShortcode { get; internal init; }

    /// <summary>Gets all attributes of the HTML tag, with case-insensitive names and decoded values.</summary>
    public IReadOnlyDictionary<string, string> Attributes => this.OriginalHtml is { } tag
        ? Tags.GetValue(tag, static raw => ReadAttributes(HtmlNode.CreateNode(raw)))
        : FrozenDictionary<string, string>.Empty;

    internal string? AddressFor(ElementTheme theme)
    {
        return (theme == ElementTheme.Dark ? this.PictureSources.Dark : this.PictureSources.Light) ?? this.Url;
    }

    private static FrozenDictionary<string, string> ReadAttributes(HtmlNode node)
    {
        var attributes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var attribute in node.Attributes)
        {
            attributes.TryAdd(attribute.Name, WebUtility.HtmlDecode(attribute.Value) ?? "");
        }

        return attributes.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }

    internal static MarkdownImageSource FromMarkdown(LinkInline image)
    {
        var properties = image.TryGetAttributes()?.Properties;

        string Read(string key)
        {
            return properties?.FirstOrDefault(p => p.Key == key).Value ?? "";
        }

        return new(image.Url, MarkdownHeading.PlainText(image), image.Title ?? "", Read("width"), Read("height"));
    }

    internal static MarkdownImageSource FromHtml(HtmlNode node, string? original = null)
    {
        string Read(string name)
        {
            return WebUtility.HtmlDecode(
                node.Attributes.FirstOrDefault(a => a.Name.Equals(name, StringComparison.OrdinalIgnoreCase))?.Value ?? "");
        }

        return new(Read("src"), Read("alt"), Read("title"), Read("width"), Read("height"))
        {
            OriginalHtml = original ?? node.OuterHtml, PictureSources = MarkdownPictureSources.FromHtml(node),
        };
    }

    internal static MarkdownImageSource FromInline(HtmlInline image)
    {
        return FromHtml(HtmlNode.CreateNode(image.Tag), image.Tag) with { PictureSources = MarkdownPictureSources.FromInline(image) };
    }

    internal static bool IsTag(string source)
    {
        return source.StartsWith("<img", StringComparison.OrdinalIgnoreCase)
               && source.Length > 4
               && (char.IsWhiteSpace(source[4]) || source[4] is '/' or '>');
    }

    internal static bool ValidDimension(string text, bool width)
    {
        return string.IsNullOrWhiteSpace(text) || Length(text, width) is not null;
    }

    private static double? Length(string text, bool percent)
    {
        var value = text.AsSpan().Trim();
        if (value.IsEmpty)
        {
            return null;
        }

        var relative = percent && value[^1] == '%';
        if (relative)
        {
            value = value[..^1];
        }
        else if (value.EndsWith("px", StringComparison.OrdinalIgnoreCase))
        {
            value = value[..^2];
        }

        const NumberStyles style = NumberStyles.AllowDecimalPoint;
        return double.TryParse(value, style, CultureInfo.InvariantCulture, out var n) && double.IsFinite(n) ? n : null;
    }

    internal Size Measure(
        Size? intrinsic,
        double available,
        double thumbnail,
        MarkdownImagePlacement placement = MarkdownImagePlacement.Inline,
        Func<MarkdownImageLayout, Size>? measure = null,
        bool unavailable = false,
        MarkdownRecoveryLog? recovery = null,
        bool reservePlaceholder = false)
    {
        return this.MeasureLayout(intrinsic, available, thumbnail, placement, measure, unavailable, recovery, reservePlaceholder).Size;
    }

    internal readonly record struct Measurement(Size Size, Size? RequestedSize = null, bool UsesHostSize = false)
    {
        // A thumbnail can make the new default equal to a previously explicit target.
        internal Size? ResolveHostSize(Size? previous = null) =>
            this.UsesHostSize || this.RequestedSize == previous ? this.RequestedSize : null;
    }

    internal Measurement MeasureLayout(
        Size? intrinsic,
        double available,
        double thumbnail,
        MarkdownImagePlacement placement,
        Func<MarkdownImageLayout, Size>? measure,
        bool unavailable = false,
        MarkdownRecoveryLog? recovery = null,
        bool reservePlaceholder = false)
    {
        if (this.EmojiShortcode is not null)
        {
            var em = Math.Min(available, thumbnail);
            return unavailable ? default : new(new Size(em, em));
        }

        available = Math.Clamp(available, 1, 32768);
        var standalone = placement == MarkdownImagePlacement.Standalone;
        var placeholder = (unavailable || reservePlaceholder) && intrinsic is null;
        var size = placeholder && standalone && this.Width.Length == 0 && this.Height.Length == 0
            ? new Size(Math.Min(208, available), 48)
            : this.DefaultSize(intrinsic, available, thumbnail, standalone);
        if (measure is null)
        {
            return new(size);
        }

        Size requested;
        try
        {
            requested = measure(new(this, intrinsic, available, placement, size));
        }
        catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
        {
            recovery?.Report(MarkdownFailureStage.Host, "MeasureImage", MarkdownRecovery.Skipped, error);
            return new(size);
        }

        if (!double.IsFinite(requested.Width) || !double.IsFinite(requested.Height) || requested.Width < 0 || requested.Height < 0)
        {
            return new(size);
        }

        // Keep the callback's decision before fitting the image to the column.
        var fit = Math.Min(1, Math.Min(available / Math.Max(1, requested.Width), 32768 / Math.Max(1, requested.Height)));
        return new(new Size(requested.Width * fit, requested.Height * fit), requested, requested != size);
    }

    private const double ThumbnailWidth = 240;

    private double? AuthoredWidth(double available) =>
        this.WidthPercentage is { } percent ? available * (Math.Min(percent, 100) / 100) : Length(this.Width, false);

    internal bool HasZeroDimension => this.AuthoredWidth(1) == 0 || Length(this.Height, false) == 0;

    // A proportional server thumbnail must cover both axes of a stretched image.
    internal static Size CoverRequestBounds(Size size, Size? intrinsic)
    {
        if (intrinsic is not { Width: > 0, Height: > 0 } source || size.Width <= 0 || size.Height <= 0)
        {
            return size;
        }

        var ratio = source.Width / source.Height;
        return new(Math.Max(size.Width, size.Height * ratio), Math.Max(size.Height, size.Width / ratio));
    }

    // Keep unknown axes unbounded until the provider supplies the aspect ratio.
    internal Size RequestBounds(double available, double layoutWidth, double thumbnail, MarkdownImagePlacement placement, Size? intrinsic)
    {
        var width = this.AuthoredWidth(available);
        var height = Length(this.Height, false);
        if (height is not null && (width is not null || intrinsic is not null))
        {
            // Resolve a percentage against the current column when it has no width limit.
            var column = width is { } authored && !double.IsFinite(authored) ? layoutWidth : available;
            var size = this.Measure(intrinsic, column, thumbnail, placement);
            return width is null ? size : CoverRequestBounds(size, intrinsic);
        }

        if (width is null && height is null && placement != MarkdownImagePlacement.Standalone)
        {
            var maxWidth = Math.Min(ThumbnailWidth, available);
            if (intrinsic is not { Width: > 0, Height: > 0 } source)
            {
                return new(maxWidth, thumbnail);
            }

            // Fit each occurrence before combining bounds. The source may itself be a thumbnail.
            var ratio = source.Width / source.Height;
            return new(Math.Min(maxWidth, thumbnail * ratio), Math.Min(thumbnail, maxWidth / ratio));
        }

        return new(Math.Min(width ?? available, available), height ?? double.PositiveInfinity);
    }

    private Size DefaultSize(Size? intrinsic, double available, double thumbnail, bool standalone)
    {
        var w = this.AuthoredWidth(available);
        var h = Length(this.Height, false);

        var natural = intrinsic is { Width: > 0, Height: > 0 } value ? value : new Size(thumbnail, thumbnail);
        var ratio = natural.Width / natural.Height;
        if (w is null && h is null)
        {
            var maxWidth = standalone ? available : Math.Min(ThumbnailWidth, available);
            var maxHeight = standalone ? 32768 : thumbnail;
            var scale = Math.Min(1, Math.Min(maxHeight / natural.Height, maxWidth / natural.Width));
            return new(natural.Width * scale, natural.Height * scale);
        }

        var requestedWidth = Math.Clamp(w ?? h!.Value * ratio, 0, 1e9);
        var requestedHeight = Math.Clamp(h ?? requestedWidth / ratio, 0, 1e9);
        var fit = Math.Min(1, Math.Min(available / Math.Max(1, requestedWidth), 32768 / Math.Max(1, requestedHeight)));
        return new(requestedWidth * fit, requestedHeight * fit);
    }

    internal string ToHtml(string? original, MarkdownImageSource previous)
    {
        return MarkdownHtmlAttributes.Update(
            original ?? "<img>", original is null, ("src", previous.Url ?? "", this.Url ?? "", true),
            ("alt", previous.Label, this.Label, true), ("title", previous.Title, this.Title, false),
            ("width", previous.Width, this.Width, false), ("height", previous.Height, this.Height, false));
    }
}

internal static class MarkdownHtmlAttributes
{
    internal static string Update(string tag, bool writeAll, params (string Name, string Before, string Value, bool KeepEmpty)[] attributes)
    {
        var node = HtmlNode.CreateNode(tag);
        var edits = new List<(int Start, int Length, string Value)>();
        var added = new System.Text.StringBuilder();
        foreach (var attribute in attributes)
        {
            if (writeAll || attribute.Before != attribute.Value)
            {
                Set(attribute.Name, attribute.Value, attribute.KeepEmpty);
            }
        }

        if (added.Length > 0)
        {
            var tail = tag.LastIndexOf('>');
            if (tail < 0)
            {
                return tag;
            }

            if (tail > 0
                && tag[tail - 1] == '/'
                && !node.Attributes.Any(a => a.QuoteType == AttributeValueQuote.None && a.ValueStartIndex + a.ValueLength == tail))
            {
                tail--;
            }

            while (tail > 0 && char.IsWhiteSpace(tag[tail - 1]))
            {
                tail--;
            }

            edits.Insert(0, (tail, 0, added.ToString()));
        }

        foreach (var (start, length, value) in edits.OrderByDescending(e => e.Start))
        {
            tag = tag.Remove(start, length).Insert(start, value);
        }

        return tag;

        void Set(string name, string value, bool keepEmpty)
        {
            var encoded = WebUtility.HtmlEncode(value).Replace("|", "&#124;", StringComparison.Ordinal);
            var keep = keepEmpty || value.Length > 0;
            var found = false;
            foreach (var attr in node.Attributes.Where(a => a.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                var start = attr.StreamPosition;
                var nameEnd = start + name.Length;
                var bare = attr.QuoteType == AttributeValueQuote.WithoutValue;
                var quoted = attr.QuoteType is AttributeValueQuote.SingleQuote or AttributeValueQuote.DoubleQuote;
                var end = bare ? nameEnd : attr.ValueStartIndex + attr.ValueLength + (quoted ? 1 : 0);
                if (!keep || found)
                {
                    while (start > 0 && char.IsWhiteSpace(tag[start - 1]))
                    {
                        start--;
                    }

                    edits.Add((start, end - start, ""));
                }
                else if (bare)
                {
                    edits.Add((nameEnd, 0, "=\"" + encoded + "\""));
                }
                else
                {
                    var quote = !quoted && (encoded.Length == 0 || encoded.Any(c => char.IsWhiteSpace(c) || c is '=' or '\u0060' or '/'));
                    edits.Add((attr.ValueStartIndex, attr.ValueLength, quote ? "\"" + encoded + "\"" : encoded));
                }

                found = true;
            }

            if (!found && keep)
            {
                added.Append(' ').Append(name).Append("=\"").Append(encoded).Append('"');
            }
        }
    }
}
