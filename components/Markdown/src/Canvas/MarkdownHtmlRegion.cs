// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using HtmlAgilityPack;
using Markdig.Helpers;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace JPSoftworks.DesktopToolkit.Controls;

internal static class MarkdownHtmlRegion
{
    internal static IEnumerable<Block> VisibleBlocks(IEnumerable<Block> ordered, Dictionary<Block, Region> regions)
    {
        var through = -1;
        foreach (var block in ordered)
        {
            if (block.Span.Start <= through)
            {
                continue;
            }

            if (regions.TryGetValue(block, out var region))
            {
                through = region.End.Span.End;
            }

            yield return block;
        }
    }

    internal static bool MayContainContainer(ReadOnlySpan<char> source)
    {
        return source.Contains("<ol", StringComparison.OrdinalIgnoreCase)
               || source.Contains("<ul", StringComparison.OrdinalIgnoreCase)
               || source.Contains("<dl", StringComparison.OrdinalIgnoreCase)
               || source.Contains("<details", StringComparison.OrdinalIgnoreCase)
               || source.Contains("<table", StringComparison.OrdinalIgnoreCase);
    }

    // GFM ends a raw HTML block at a blank line, including inside a list, disclosure or table.
    internal static Dictionary<Block, Region> JoinedBlocks(MarkdownDocument blocks, string source)
    {
        var joined = new Dictionary<Block, Region>();
        if (blocks.Count < 2 || !MayContainContainer(source))
        {
            return joined;
        }

        var preformatted = PreformattedContinuations(blocks, source);
        var inlineClosers = blocks.OfType<ParagraphBlock>().Where(p =>
            !preformatted.Contains(p)
            && p.Inline?.Any(i =>
                i is HtmlInline tag
                && tag.Tag.StartsWith("</", StringComparison.Ordinal)
                && MarkdownInlineHtml.Name(tag.Tag) is "details" or "table")
            == true).ToHashSet();
        var raw = blocks.Where(b => b is HtmlBlock || preformatted.Contains(b) || b is ParagraphBlock p && inlineClosers.Contains(p))
            .OrderBy(b => b.Span.Start).ToArray();
        var first = Array.FindIndex(raw, b => b is HtmlBlock && MayContainContainer(source.AsSpan(b.Span.Start, b.Span.Length)));
        var last = Array.FindLastIndex(
            raw,
            b => source.AsSpan(b.Span.Start, b.Span.Length).Contains("</ol", StringComparison.OrdinalIgnoreCase)
                 || source.AsSpan(b.Span.Start, b.Span.Length).Contains("</ul", StringComparison.OrdinalIgnoreCase)
                 || source.AsSpan(b.Span.Start, b.Span.Length).Contains("</dl", StringComparison.OrdinalIgnoreCase)
                 || source.AsSpan(b.Span.Start, b.Span.Length).Contains("</details", StringComparison.OrdinalIgnoreCase)
                 || source.AsSpan(b.Span.Start, b.Span.Length).Contains("</table", StringComparison.OrdinalIgnoreCase));
        if (first < 0 || last <= first)
        {
            return joined;
        }

        var start = raw[first].Span.Start;
        var end = raw[last].Span.End + 1;
        var markdown = blocks
            .Where(b => b is not (HtmlBlock or LinkReferenceDefinitionGroup or Markdig.Extensions.Footnotes.FootnoteGroup)
                        && !preformatted.Contains(b)
                        && !(b is ParagraphBlock p && inlineClosers.Contains(p))
                        && b.Span.Start >= start
                        && b.Span.End < end).OrderBy(b => b.Span.Start).ToArray();
        var fragment = Fragment(source, start, end, markdown, inlineClosers);
        var html = MarkdownContentLimits.ParseHtml(fragment, fixNestedTags: true);
        if (html is null)
        {
            return joined;
        }

        var ranges = new List<(int First, int Last)>();
        var slot = first;
        foreach (var node in html.DocumentNode.Descendants().Where(n => n.Name is "ul" or "ol" or "dl" or "details" or "table"))
        {
            if (node.EndNode is not { OuterStartIndex: >= 0 } close || close == node)
            {
                continue;
            }

            while (slot < last && raw[slot].Span.End < start + node.OuterStartIndex)
            {
                slot++;
            }

            var until = slot;
            while (until < last && raw[until].Span.End < start + close.OuterStartIndex)
            {
                until++;
            }

            if (until > slot)
            {
                if (ranges.Count > 0 && slot <= ranges[^1].Last)
                {
                    ranges[^1] = (ranges[^1].First, Math.Max(until, ranges[^1].Last));
                }
                else
                {
                    ranges.Add((slot, until));
                }
            }
        }

        foreach (var (a, b) in ranges)
        {
            joined[raw[a]] = new(
                raw[b], markdown.Where(m => m.Span.Start > raw[a].Span.End && m.Span.End < raw[b].Span.Start).ToArray(),
                fragment[(raw[a].Span.Start - start)..(raw[b].Span.End + 1 - start)]);
        }

        return joined;
    }

    // A blank line can make Markdig classify the rest of an open HTML pre as Markdown code.
    private static HashSet<Block> PreformattedContinuations(MarkdownDocument blocks, string source)
    {
        var result = new HashSet<Block>();
        if (!source.Contains("<pre", StringComparison.OrdinalIgnoreCase))
        {
            return result;
        }

        var ordered = blocks.Where(b => b is not (LinkReferenceDefinitionGroup or Markdig.Extensions.Footnotes.FootnoteGroup))
            .OrderBy(b => b.Span.Start).ToArray();
        var opening = -1;
        for (var i = 0; i < ordered.Length; i++)
        {
            var block = ordered[i];
            if (opening < 0 && block is not HtmlBlock)
            {
                continue;
            }

            var input = new StringSlice(source, block.Span.Start, block.Span.End);
            if (!input.AsSpan().Contains(opening < 0 ? "<pre" : "</pre", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            while (!input.IsEmpty)
            {
                var next = input.AsSpan().IndexOf('<');
                if (next < 0)
                {
                    break;
                }

                var at = input.Start + next;
                input.Start = at;
                if (!HtmlHelper.TryParseHtmlTag(ref input, out var tag))
                {
                    input.Start = at + 1;
                    continue;
                }

                if (MarkdownInlineHtml.Name(tag) != "pre")
                {
                    continue;
                }

                if (tag.StartsWith("</", StringComparison.Ordinal))
                {
                    if (opening < 0)
                    {
                        continue;
                    }

                    for (var j = opening + 1; j <= i; j++)
                    {
                        result.Add(ordered[j]);
                    }

                    opening = -1;
                }
                else if (opening < 0 && block is HtmlBlock && !tag.EndsWith("/>", StringComparison.Ordinal))
                {
                    opening = i;
                }
            }
        }

        return result;
    }

    // Preserve offsets while keeping tags in fenced code or inline Markdown out of the HTML parser.
    private static string Fragment(string source, int from, int to, Block[] markdown, HashSet<ParagraphBlock> inlineClosers)
    {
        if (markdown.Length == 0 && inlineClosers.Count == 0)
        {
            return source[from..to];
        }

        var chars = source.ToCharArray(from, to - from);
        foreach (var paragraph in inlineClosers)
        {
            if (paragraph.Span.Start < from || paragraph.Span.End >= to)
            {
                continue;
            }

            var tags = paragraph.Inline!.OfType<HtmlInline>().Select(tag => tag.Span.Start).ToHashSet();
            for (var i = paragraph.Span.Start; i <= paragraph.Span.End; i++)
            {
                if (source[i] == '<' && !tags.Contains(i))
                {
                    chars[i - from] = 'x';
                }
            }
        }

        foreach (var block in markdown)
        {
            var start = block.Span.Start - from;
            chars.AsSpan(start, block.Span.Length).Fill(' ');
            chars[start] = 'x';
        }

        return new string(chars);
    }

    internal sealed record Region(Block End, Block[] Markdown, string Html);
}
