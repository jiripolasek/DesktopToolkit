// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using HtmlAgilityPack;
using Markdig.Extensions.Tables;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed class MarkdownPipeCellBlocks(int start, int end, HtmlDocument html, Inline[] inlines)
{
    internal const MarkdownFeatures Features
        = MarkdownFeatures.HtmlBlocksInPipeTableCells | MarkdownFeatures.Html | MarkdownFeatures.PipeTables;

    internal int Start => start;

    internal int End => end;

    internal HtmlDocument Html => html;

    internal static Dictionary<TableCell, MarkdownPipeCellBlocks> Find(MarkdownDocumentSnapshot snapshot)
    {
        var result = new Dictionary<TableCell, MarkdownPipeCellBlocks>(CellComparer.Instance);
        if (!snapshot.ReadFeatures.HasFlag(Features) || !snapshot.Text.Contains('<') || snapshot.SyntaxTree is not { } tree)
        {
            return result;
        }

        foreach (var cell in tree.Descendants<TableCell>())
        {
            if (cell.FirstOrDefault() is LeafBlock { Inline: { } content } && Parse(content, snapshot.Text) is { } blocks)
            {
                result.Add(cell, blocks);
            }
        }

        return result;
    }

    private static MarkdownPipeCellBlocks? Parse(ContainerInline content, string source)
    {
        if (content.FirstChild is not { } first || content.LastChild is not { } last)
        {
            return null;
        }

        var from = first.Span.Start;
        var to = last.Span.End + 1;
        if (from < 0 || to <= from || to > source.Length || !source.AsSpan(from, to - from).Contains('<'))
        {
            return null;
        }

        char[]? fragment = null;
        var open = new Stack<string>();
        foreach (var node in content)
        {
            if (node is not HtmlInline tag)
            {
                continue;
            }

            var name = MarkdownInlineHtml.Name(tag.Tag);
            if (!IsSupported(name))
            {
                if (MarkdownCanvasDocument.IsBlock(name))
                {
                    return null;
                }

                continue;
            }

            if (tag.Tag.EndsWith("/>", StringComparison.Ordinal))
            {
                return null;
            }

            if (tag.Tag.StartsWith("</", StringComparison.Ordinal))
            {
                if (!open.TryPop(out var closing) || closing != name)
                {
                    return null;
                }
            }
            else
            {
                if (open.Count >= MarkdownContentLimits.HtmlDepth
                    || name == "li" && (!open.TryPeek(out var list) || list is not ("ul" or "ol")))
                {
                    return null;
                }

                open.Push(name);
            }

            if (fragment is null)
            {
                fragment = source[from..to].ToCharArray();
                // Only structural tokens recognized by Markdig participate in the HTML tree.
                fragment.AsSpan().Replace('<', 'x');
            }

            if (tag.Span.Start < from || tag.Span.End >= to)
            {
                return null;
            }

            source.AsSpan(tag.Span.Start, tag.Span.Length).CopyTo(fragment.AsSpan(tag.Span.Start - from));
        }

        if (fragment is null
            || open.Count != 0
            || MarkdownContentLimits.ParseHtml(new string(fragment), fixNestedTags: true) is not { } html)
        {
            return null;
        }

        return new(from, to, html, content.ToArray());
    }

    internal static string? BrowserBlocks(string markdown, MarkdownFeatures features, IMarkdownEmojiProvider? emoji, bool math)
    {
        var html = MarkdownSyntax.HtmlFragment(markdown, features, emoji, markdownCell: true, math: math);
        if (html.StartsWith("<p>", StringComparison.Ordinal) && html.IndexOf("</p>", StringComparison.Ordinal) == html.Length - 4)
        {
            return null;
        }

        var parsed = MarkdownContentLimits.ParseHtml(html);
        if (parsed is null
            || !parsed.DocumentNode.ChildNodes.Any(n => IsSupported(n.Name))
            || parsed.DocumentNode.Descendants().Any(n => MarkdownCanvasDocument.IsBlock(n.Name) && !IsSupported(n.Name)))
        {
            return null;
        }

        return html.ReplaceLineEndings("\n").Replace(">\n<", "><").Replace('\n', ' ').Replace("|", "&#124;");
    }

    private static bool IsSupported(string name)
    {
        return name is "p" or "ul" or "ol" or "li" or "blockquote" or "h1" or "h2" or "h3" or "h4" or "h5" or "h6";
    }

    internal IEnumerable<Inline> Between(int from, int to)
    {
        var low = 0;
        var high = inlines.Length;
        while (low < high)
        {
            var mid = low + (high - low) / 2;
            if (inlines[mid].Span.Start < from)
            {
                low = mid + 1;
            }
            else
            {
                high = mid;
            }
        }

        for (var i = low; i < inlines.Length && inlines[i].Span.End < to; i++)
        {
            yield return inlines[i];
        }
    }

    private sealed class CellComparer : IEqualityComparer<TableCell>
    {
        internal static readonly CellComparer Instance = new();

        public bool Equals(TableCell? left, TableCell? right)
        {
            return ReferenceEquals(left, right);
        }

        // Spans are fixed within a snapshot. Empty cells can share a source offset.
        public int GetHashCode(TableCell cell)
        {
            return cell.Span.Start;
        }
    }
}
