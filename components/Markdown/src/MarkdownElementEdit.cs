// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Text;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace JPSoftworks.DesktopToolkit.Controls;

internal enum MarkdownElementKind { Link, Image }

internal sealed class MarkdownElementEdit
{
    internal int Start { get; private init; }

    internal int End { get; private init; }

    internal bool IsImage { get; private init; }

    internal string Label { get; private init; } = string.Empty;

    internal string Address { get; private init; } = string.Empty;

    internal string Title { get; private init; } = string.Empty;

    internal MarkdownImageSource? Picture { get; private init; }

    internal string? ImageSourceText { get; private init; }

    internal bool IsHtmlImage => this.ImageSourceText is { } source && MarkdownImageSource.IsTag(source);

    internal bool IsToolkitSized =>
        !this.IsHtmlImage && this.Picture is { } picture && (picture.Width.Length != 0 || picture.Height.Length != 0);

    internal string LabelMarkup { get; private init; } = string.Empty;

    internal bool Existing { get; private init; }

    internal string Markdown => this.ImageSourceText ?? this.LinkMarkup(this.IsImage, this.Label, this.Address, this.Title);

    internal static MarkdownElementEdit ForCanvas(MarkdownElementKind kind, MarkdownCanvasSession session)
    {
        var doc = session.Document;
        var selection = session.Selection;
        var p = doc.PartAt(selection.Start);
        var left = selection.Start - p.Start;
        var right = selection.End - p.Start;
        var image = kind == MarkdownElementKind.Image;
        var run = p.Runs.FirstOrDefault(r => r.Image is not null && r.Start <= left && right <= r.Start + 1);
        var group = p.Markup.Where(g => g.Address is not null && g.Start <= left && right <= g.End).OrderBy(g => g.To - g.From)
            .FirstOrDefault();
        if (image && run?.Image is { } picture)
        {
            var raw = doc.Source[run.From..run.To];
            var imageNode = MarkdownImageSource.IsTag(raw)
                ? null
                : doc.Snapshot.SyntaxTree?.Descendants<LinkInline>()
                    .FirstOrDefault(n => n.IsImage && n.Span.Start == run.From && n.Span.End + 1 == run.To);
            var alt = imageNode is { FirstChild: { } first, LastChild: { } last }
                ? doc.Source[first.Span.Start..(last.Span.End + 1)]
                : EscapeLabel(picture.Label);
            return new()
            {
                Existing = true,
                IsImage = true,
                Start = run.From,
                End = run.To,
                Label = picture.Label,
                LabelMarkup = alt,
                Address = picture.Url ?? "",
                Title = picture.Title,
                Picture = picture,
                ImageSourceText = raw
            };
        }

        if (!image && group.Address is not null)
        {
            var label = p.Text[group.Start..group.End];
            var linkNode = doc.Snapshot.SyntaxTree?.Descendants<LinkInline>()
                .FirstOrDefault(n => !n.IsImage && n.Span.Start == group.From && n.Span.End + 1 == group.To);
            var raw = linkNode is { FirstChild: { } first, LastChild: { } last }
                ? doc.Source[first.Span.Start..(last.Span.End + 1)]
                : doc.Source[p.SourceAt(group.Start)..p.SourceAt(group.End, true)];
            return new()
            {
                Existing = true,
                Start = group.From,
                End = group.To,
                Label = label,
                LabelMarkup = raw,
                Address = group.Address,
                Title = Title(group.From, group.To)
            };
        }

        var selected = session.Copy();
        return new() { IsImage = image, Label = selected?.Text ?? "", LabelMarkup = selected?.Markdown ?? "" };

        string Title(int from, int to)
        {
            return doc.Snapshot.SyntaxTree?.Descendants<LinkInline>()
                       .FirstOrDefault(l => l.Span.Start == from && l.Span.End + 1 == to && l.IsImage == image)?.Title
                   ?? "";
        }
    }

    private static string EscapeLabel(string value)
    {
        var label = new StringBuilder(value.Length);
        foreach (var c in value)
        {
            if (c is '\\' or '[' or ']' or '*' or '_' or '~' or '^' or '\u0060' or '<' or '>' or '&' or ':')
            {
                label.Append('\\');
            }

            label.Append(c);
        }

        return label.ToString();
    }

    internal static string ImportedImage(MarkdownImageSource image, bool html)
    {
        if (html)
        {
            return EncodeLines(image.ToHtml(null, image));
        }

        return EncodeLines("![" + EscapeLabel(image.Label) + LinkClosing(EscapeEntities(image.Url!), EscapeEntities(image.Title)));

        static string EncodeLines(string value)
        {
            return value.Replace("\r", "&#13;").Replace("\n", "&#10;");
        }

        static string EscapeEntities(string value)
        {
            return System.Net.WebUtility.HtmlDecode(value) == value ? value : value.Replace("&", "&amp;");
        }
    }

    internal static MarkdownElementEdit HtmlImage(MarkdownImageSource image, string tag)
    {
        return new()
        {
            Existing = true,
            IsImage = true,
            Picture = image,
            ImageSourceText = tag,
            Label = image.Label,
            Address = image.Url ?? "",
            Title = image.Title,
            LabelMarkup = EscapeLabel(image.Label),
        };
    }

    internal string ImageMarkup(string label, string address, string title, string width, string height)
    {
        var original = this.Picture ?? new(this.Address, this.Label, this.Title);
        var updated = original with
        {
            Url = address == this.Address ? address : address.Trim(),
            Label = label,
            Title = title,
            Width = width,
            Height = height
        };
        if (this.ImageSourceText is { } raw && original == updated)
        {
            return raw;
        }

        if (this.IsToolkitSized
            && title.Length == 0
            && (width.Length > 0 || height.Length > 0)
            && width.All(char.IsAsciiDigit)
            && height.All(char.IsAsciiDigit))
        {
            var markup = this.LinkMarkup(true, label, address, title);
            return markup[..^1] + " =" + width + (height.Length > 0 ? "x" + height : "") + ")";
        }

        var tag = this.ImageSourceText is { } source && MarkdownImageSource.IsTag(source) ? source : null;
        return tag is not null || width.Length > 0 || height.Length > 0
            ? updated.ToHtml(tag, original)
            : this.LinkMarkup(true, label, address, title);
    }

    internal static MarkdownElementEdit Image(LinkInline image, string source)
    {
        return new()
        {
            IsImage = true,
            Existing = true,
            Address = image.Url ?? string.Empty,
            Title = image.Title ?? string.Empty,
            Picture = MarkdownImageSource.FromMarkdown(image),
            ImageSourceText = image.Reference is null ? source.Substring(image.Span.Start, image.Span.Length) : null,
            Label = MarkdownHeading.PlainText(image),
            LabelMarkup = image.FirstChild is { } first && image.LastChild is { } last
                ? source[first.Span.Start..(last.Span.End + 1)]
                : string.Empty,
        };
    }

    internal string LinkMarkup(bool image, string label, string address, string title)
    {
        var text = label == this.Label ? this.LabelMarkup : EscapeLabel(label);
        return (image ? "![" : "[") + text + LinkClosing(address, title);
    }

    internal static string LinkClosing(string address, string title)
    {
        var url = address.Trim().Replace("\\", "\\\\").Replace("<", "\\<").Replace(">", "\\>");
        if (url.Any(c => char.IsWhiteSpace(c) || c is '(' or ')' or '<' or '>'))
        {
            url = "<" + url + ">";
        }

        var suffix = title.Length == 0 ? string.Empty : " \"" + title.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        return "](" + url + suffix + ")";
    }
}
