// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Text.RegularExpressions;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace JPSoftworks.DesktopToolkit.Controls;

internal static class MarkdownGithubAutolinks
{
    private static readonly Regex Email = new(
        @"[a-zA-Z0-9._+-]+@[a-zA-Z0-9_-]+(?:\.[a-zA-Z0-9_-]+)+", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    private static readonly Regex Scheme = new(
        @"[A-Za-z][A-Za-z0-9+.\-]*://[^\s<>()\[\]`""]+", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    internal static void Apply(MarkdownDocument document, string source, MarkdownFeatures features)
    {
        var automatic = features.HasFlag(MarkdownFeatures.AutomaticLinks);
        var toolkit = features.HasFlag(MarkdownFeatures.ToolkitExtensions);
        if (!automatic && !toolkit)
        {
            return;
        }

        if (automatic && source.Contains(')'))
        {
            foreach (var link in document.Descendants<LinkInline>().Where(l => l.IsAutoLink).ToArray())
            {
                if (link.NextSibling is not LiteralInline tail
                    || tail.Span.Start != link.Span.End + 1
                    || !tail.Content.AsSpan().StartsWith(")")
                    || link.FirstChild is not LiteralInline label)
                {
                    continue;
                }

                var rest = tail.Content.AsSpan();
                var take = 0;
                while (take < rest.Length && rest[take] != '<' && !char.IsWhiteSpace(rest[take]))
                {
                    take++;
                }

                while (take > 0 && "?!.,:*_~".Contains(rest[take - 1]))
                {
                    take--;
                }

                if (take == 0 || rest[take - 1] == ')' || tail.Span.Length != rest.Length)
                {
                    continue;
                }

                link.Url += rest[..take].ToString();
                link.Span.End += take;
                label.Content = new(source, link.Span.Start, link.Span.End);
                label.Span = link.Span;
                if (take == rest.Length)
                {
                    tail.Remove();
                }
                else
                {
                    tail.Content.Start += take;
                    tail.Span.Start += take;
                }
            }
        }

        var emails = source.Contains('@');
        var schemes = toolkit && source.Contains("://", StringComparison.Ordinal);
        if (!emails && !schemes)
        {
            return;
        }

        if (toolkit && emails)
        {
            foreach (var masked in document.Descendants<LinkInline>().Where(l => !l.IsImage && !l.IsAutoLink && l.Url is not null))
            {
                if (Email.Match(masked.Url!) is { Success: true } match && match.Length == masked.Url!.Length)
                {
                    masked.Url = "mailto:" + masked.Url;
                    masked.SetData(typeof(MarkdownGithubAutolinks), MarkdownFeatures.ToolkitExtensions);
                }
            }
        }

        foreach (var paragraph in document.Descendants<LeafBlock>())
        {
            if (paragraph.Inline is not { } inline)
            {
                continue;
            }

            if (schemes)
            {
                Scan(inline, source, Scheme, customOnly: !automatic);
            }

            if (automatic && emails)
            {
                Scan(inline, source, Email);
            }
        }
    }

    private static void Scan(ContainerInline container, string source, Regex pattern, bool customOnly = false)
    {
        for (var node = container.FirstChild; node is not null;)
        {
            var next = node.NextSibling;
            if (node is LiteralInline first and not MarkdownMathInline
                && first.Span.Start >= 0
                && first.Span.End < source.Length
                && source.AsSpan(first.Span.Start, first.Span.Length).SequenceEqual(first.Content.AsSpan()))
            {
                var last = first;
                while (last.NextSibling is LiteralInline literal and not MarkdownMathInline
                       && literal.Span.Start == last.Span.End + 1
                       && literal.Span.End < source.Length
                       && source.AsSpan(literal.Span.Start, literal.Span.Length).SequenceEqual(literal.Content.AsSpan()))
                {
                    last = literal;
                }

                next = last.NextSibling;
                var from = first.Span.Start;
                var value = source.Substring(from, last.Span.End - from + 1);
                var cursor = 0;
                foreach (var match in pattern.EnumerateMatches(value))
                {
                    var end = match.Index + match.Length;
                    if (pattern == Email && value[end - 1] is '-' or '_')
                    {
                        continue;
                    }

                    if (pattern == Scheme)
                    {
                        while (end > match.Index && ".,;:!?".Contains(value[end - 1]))
                        {
                            end--;
                        }
                    }

                    var address = value[match.Index..end];
                    var toolkitScheme = false;
                    if (pattern == Scheme)
                    {
                        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri))
                        {
                            continue;
                        }

                        toolkitScheme = uri.Scheme is not ("http" or "https" or "ftp");
                        if (customOnly && !toolkitScheme)
                        {
                            continue;
                        }
                    }

                    if (cursor < match.Index)
                    {
                        first.InsertBefore(Literal(source, from + cursor, from + match.Index));
                    }

                    var link = new LinkInline
                    {
                        Url = pattern == Email ? "mailto:" + address : address,
                        IsAutoLink = true,
                        Span = new(from + match.Index, from + end - 1)
                    };
                    if (toolkitScheme)
                    {
                        link.SetData(typeof(MarkdownGithubAutolinks), MarkdownFeatures.ToolkitExtensions);
                    }

                    link.AppendChild(Literal(source, from + match.Index, from + end));
                    first.InsertBefore(link);
                    cursor = end;
                }

                if (cursor > 0)
                {
                    if (cursor < value.Length)
                    {
                        first.InsertBefore(Literal(source, from + cursor, from + value.Length));
                    }

                    for (var item = node; item != next;)
                    {
                        var following = item!.NextSibling;
                        item.Remove();
                        item = following;
                    }
                }
            }
            else if (node is ContainerInline nested and not LinkInline)
            {
                Scan(nested, source, pattern, customOnly);
            }

            node = next;
        }
    }

    private static LiteralInline Literal(string source, int from, int to)
    {
        return new(new Markdig.Helpers.StringSlice(source, from, to - 1)) { Span = new(from, to - 1) };
    }
}
