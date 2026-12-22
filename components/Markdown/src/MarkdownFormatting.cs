// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Net;
using System.Text;
using HtmlAgilityPack;
using Markdig.Extensions.Alerts;
using Markdig.Extensions.Tables;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Applies an editor formatting policy to existing Markdown on request.</summary>
public static class MarkdownFormatting
{
    /// <summary>Returns a copy with disallowed text and block styles removed in the configured reading dialect.</summary>
    /// <param name="markdown">Source to clean without modifying the original document.</param>
    /// <param name="configuration">Reading dialect and formatting policy that determine which styles to keep.</param>
    /// <returns>The cleaned Markdown, or the original string if no change could be made.</returns>
    /// <remarks>Unchanged source is returned directly. This method does not modify a control or its undo history.</remarks>
    /// <exception cref="ArgumentNullException">Either argument is null.</exception>
    public static string StripDisallowed(string markdown, MarkdownConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        ArgumentNullException.ThrowIfNull(configuration);
        return StripDisallowed(
            markdown, configuration.FormattingPolicy, configuration.ReadFeatures, configuration.EmojiProvider, configuration.Registry);
    }

    internal static string StripDisallowed(
        string source,
        MarkdownFormattingPolicy policy,
        MarkdownFeatures features,
        IMarkdownEmojiProvider? emoji,
        MarkdownExtensionRegistry? registry = null)
    {
        if (source.Length == 0 || policy == MarkdownFormattingPolicy.Default)
        {
            return source;
        }

        if (MarkdownSyntax.Parse(source, features, emoji, registry) is not { } tree)
        {
            return source;
        }

        var rewrite = new Rewrite(source, policy, features, emoji, registry);
        rewrite.Visit(tree, false);
        return rewrite.Finish();
    }

    private sealed class Rewrite(
        string source,
        MarkdownFormattingPolicy policy,
        MarkdownFeatures features,
        IMarkdownEmojiProvider? emoji,
        MarkdownExtensionRegistry? registry)
    {
        private readonly List<(int Start, int End, string Value)> _edits = [];
        private readonly List<int> _literalMarkers = [];
        private int[]? _lines;
        private int[]? _content;

        private void Edit(int start, int end, string value = "")
        {
            if (start >= 0 && end <= source.Length && start <= end && !source.AsSpan(start, end - start).SequenceEqual(value))
            {
                this._edits.Add((start, end, value));
            }
        }

        internal string Finish()
        {
            if (this._edits.Count == 0)
            {
                return source;
            }

            var output = new StringBuilder(source.Length);
            var position = 0;
            var markers = new HashSet<int>();
            var literalIndex = 0;
            this._literalMarkers.Sort();

            void Copy(int end)
            {
                var firstBreak = source.AsSpan(position, end - position).IndexOfAny('\r', '\n');
                var affectedEnd = firstBreak < 0 ? end : position + firstBreak;
                while (literalIndex < this._literalMarkers.Count && this._literalMarkers[literalIndex] < end)
                {
                    var literal = this._literalMarkers[literalIndex++];
                    if (position > 0 && literal >= position && literal < affectedEnd)
                    {
                        markers.Add(output.Length + literal - position);
                    }
                }

                output.Append(source, position, end - position);
            }

            foreach (var (start, end, value) in this._edits.OrderBy(e => e.Start).ThenByDescending(e => e.End))
            {
                if (start < position)
                {
                    continue;
                }

                Copy(start);
                output.Append(value);
                position = end;
            }

            Copy(source.Length);
            return ProtectMarkers(output.ToString(), markers);
        }

        private static string ProtectMarkers(string text, HashSet<int> markers)
        {
            if (markers.Count == 0)
            {
                return text;
            }

            var escapes = new List<int>();
            foreach (var at in markers)
            {
                var before = at - 1;
                while (before >= 0 && text[before] is ' ' or '\t' or '>')
                {
                    before--;
                }

                if (before >= 0 && text[before] is not ('\r' or '\n'))
                {
                    continue;
                }

                var eol = at;
                while (eol < text.Length && text[eol] is not ('\r' or '\n'))
                {
                    eol++;
                }

                var marker = MarkdownLiteral.BlockMarker(text.AsSpan(at, eol - at));
                if (marker >= 0)
                {
                    escapes.Add(at + marker);
                }
            }

            if (escapes.Count == 0)
            {
                return text;
            }

            var result = new StringBuilder(text.Length + escapes.Count);
            var position = 0;
            foreach (var at in escapes.Order())
            {
                result.Append(text, position, at - position).Append('\\');
                position = at;
            }

            return result.Append(text, position, text.Length - position).ToString();
        }

        internal void Visit(Block block, bool inTable)
        {
            if (block is HtmlBlock html)
            {
                this.HtmlBlock(html);
                return;
            }

            if (policy.BlockFormats != MarkdownBlockFormatOptions.All)
            {
                this.BlockStyle(block);
            }

            if (block is ContainerBlock container)
            {
                foreach (var child in container)
                {
                    this.Visit(child, inTable || block is Table);
                }
            }
            else if (block is LeafBlock { Inline: { } inline })
            {
                this.Inlines(inline, inTable);
            }
        }

        private void Inlines(ContainerInline parent, bool inTable)
        {
            for (var child = parent.FirstChild; child is not null; child = child.NextSibling)
            {
                var start = child.Span.Start;
                var end = child.Span.End + 1;
                switch (child)
                {
                    case LiteralInline when start >= 0
                                            && start < source.Length
                                            && (source[start] is '#' or '-' or '+' or '=' || char.IsAsciiDigit(source[start])):
                        this._literalMarkers.Add(start);
                        break;
                    case HtmlInline tag:
                        var name = MarkdownInlineHtml.Name(tag.Tag);
                        if (name is "code" or "kbd" && !tag.Tag.StartsWith("</", StringComparison.Ordinal))
                        {
                            var close = child.NextSibling;
                            while (close is not null
                                   && !(close is HtmlInline closing
                                        && closing.Tag.StartsWith("</", StringComparison.Ordinal)
                                        && MarkdownInlineHtml.Name(closing.Tag) == name))
                            {
                                close = close.NextSibling;
                            }

                            if (close is not null)
                            {
                                if (!policy.TextFormats.HasFlag(MarkdownTextFormat.InlineCode))
                                {
                                    this.Edit(
                                        start, close.Span.End + 1, Literal(WebUtility.HtmlDecode(source[end..close.Span.Start]), inTable));
                                }

                                child = close;
                                break;
                            }
                        }

                        if (this.DropTag(name))
                        {
                            this.Edit(start, end);
                        }

                        break;
                    case CodeInline code when !policy.TextFormats.HasFlag(MarkdownTextFormat.InlineCode):
                        this.Edit(start, end, Literal(code.Content, inTable));
                        break;
                    case EmphasisInline mark:
                        var format = mark.DelimiterChar switch
                        {
                            '~' => MarkdownTextFormat.Strikethrough,
                            '^' => MarkdownTextFormat.Superscript,
                            _ => mark.DelimiterCount == 2 ? MarkdownTextFormat.Bold : MarkdownTextFormat.Italic,
                        };
                        if (!policy.TextFormats.HasFlag(format))
                        {
                            var caret = mark.DelimiterChar == '^';
                            var grouped = caret && source.AsSpan(start).StartsWith("^(");
                            this.Edit(start, start + (grouped ? 2 : mark.DelimiterCount));
                            if (!caret || grouped)
                            {
                                this.Edit(end - (grouped ? 1 : mark.DelimiterCount), end);
                            }
                        }

                        this.Inlines(mark, inTable);
                        break;
                    case ContainerInline nested:
                        this.Inlines(nested, inTable);
                        break;
                }
            }
        }

        private string Literal(string value, bool inTable)
        {
            var escaped = MarkdownLiteral.EscapeBlockStarts(MarkdownLiteral.Escape(value, registry?.MathRenderer is not null), true);
            return inTable ? MarkdownTable.EscapePipes(escaped) : escaped;
        }

        private bool DropTag(string name)
        {
            if (name is "summary" or "pre")
            {
                return false;
            }

            var format = (MarkdownTextFormat)MarkdownInlineHtml.Style(name) & MarkdownTextFormat.All;
            return (format & ~policy.TextFormats) != 0;
        }

        private void HtmlBlock(HtmlBlock block)
        {
            var from = block.Span.Start;
            var to = block.Span.End + 1;
            var document = MarkdownContentLimits.ParseHtml(source[from..to]);
            if (document is null)
            {
                return;
            }

            foreach (var child in document.DocumentNode.ChildNodes)
            {
                VisitHtml(child);
            }

            void VisitHtml(HtmlNode node)
            {
                if (node.NodeType == HtmlNodeType.Text && node.ParentNode?.Name == "details")
                {
                    var start = from + node.OuterStartIndex;
                    var end = start + node.OriginalOuterLength;
                    if (start >= from && end <= to)
                    {
                        this.Edit(start, end, StripDisallowed(source[start..end], policy, features, emoji, registry));
                    }
                }

                if (node.NodeType != HtmlNodeType.Element)
                {
                    return;
                }

                var tag = CanvasHtmlTag.Read(node, from, to, source);
                var name = tag.Name;
                if (name is "script" or "style")
                {
                    return;
                }

                if (name is "pre" or "code" or "kbd")
                {
                    if (name == "pre" ? policy.Allows(MarkdownBlockFormatOptions.CodeBlocks) : !this.DropTag(name))
                    {
                        return;
                    }

                    var text = WebUtility.HtmlDecode(node.InnerText);
                    var value = node.ParentNode?.NodeType == HtmlNodeType.Document
                        ? Literal(text, false).ReplaceLineEndings(
                            source.AsSpan(from, to - from).Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n")
                        : MarkdownInlineHtml.EncodeText(text).ReplaceLineEndings("<br />");
                    this.Edit(tag.From, tag.To, value);
                    return;
                }

                var replace = name switch
                {
                    "h1" or "h2" or "h3" or "h4" or "h5" or "h6" when !policy.Allows(MarkdownBlockFormatOptions.Headings) => "p",
                    "blockquote" when !policy.Allows(MarkdownBlockFormatOptions.Blockquotes) => "div",
                    "ol" when !policy.Allows(MarkdownBlockFormatOptions.OrderedLists) => "div",
                    "ul" when !policy.Allows(MarkdownBlockFormatOptions.BulletedLists) => "div",
                    "li" when node.ParentNode?.Name == "ol" && !policy.Allows(MarkdownBlockFormatOptions.OrderedLists)
                              || node.ParentNode?.Name == "ul" && !policy.Allows(MarkdownBlockFormatOptions.BulletedLists) => "p",
                    "hr" when !policy.Allows(MarkdownBlockFormatOptions.ThematicBreaks) => "",
                    _ => this.DropTag(name) ? "" : null,
                };
                if (replace is not null)
                {
                    this.Edit(tag.From, tag.OpenEnd, replace.Length == 0 ? "" : "<" + replace + ">");
                    if (tag.CloseStart < tag.To)
                    {
                        this.Edit(tag.CloseStart, tag.To, replace.Length == 0 ? "" : "</" + replace + ">");
                    }
                }

                foreach (var child in node.ChildNodes)
                {
                    VisitHtml(child);
                }
            }
        }

        private void BlockStyle(Block block)
        {
            var start = block.Span.Start;
            var end = block.Span.End + 1;
            switch (block)
            {
                case HeadingBlock heading when !policy.Allows(MarkdownBlockFormatOptions.Headings):
                    if (heading.IsSetext)
                    {
                        var underline = end;
                        while (underline > start && source[underline - 1] is not ('\r' or '\n'))
                        {
                            underline--;
                        }

                        var marker = underline;
                        while (marker < end && source[marker] is not ('=' or '-'))
                        {
                            marker++;
                        }

                        this.Edit(marker, end);
                    }
                    else
                    {
                        var body = start;
                        while (body < source.Length && source[body] == '#')
                        {
                            body++;
                        }

                        while (body < source.Length && source[body] is ' ' or '\t')
                        {
                            body++;
                        }

                        this.Edit(start, body);
                        var line = end;
                        while (line < source.Length && source[line] is not ('\r' or '\n'))
                        {
                            line++;
                        }

                        if (source.AsSpan(end, line - end).Trim(" \t#").IsEmpty)
                        {
                            this.Edit(end, line);
                        }
                    }

                    break;
                case QuoteBlock or ListItemBlock:
                    this.ContainerPrefix(block);
                    break;
                case CodeBlock code when !policy.Allows(MarkdownBlockFormatOptions.CodeBlocks):
                    this.CodeBlock(code);
                    break;
                case ThematicBreakBlock when !policy.Allows(MarkdownBlockFormatOptions.ThematicBreaks):
                    this.Edit(start, end);
                    break;
            }
        }

        private void EnsureLines()
        {
            if (this._lines is not null)
            {
                return;
            }

            var starts = new List<int> { 0 };
            for (var at = 0; at < source.Length; at++)
            {
                var size = MarkdownCodeLine.BreakLength(source.AsSpan(at));
                if (size == 0)
                {
                    continue;
                }

                starts.Add(at + size);
                at += size - 1;
            }

            this._lines = starts.ToArray();
            this._content = this._lines.ToArray();
        }

        private int LineAt(int at)
        {
            var index = Array.BinarySearch(this._lines!, at);
            return index < 0 ? ~index - 1 : index;
        }

        private int LineEnd(int line)
        {
            var end = line + 1 < this._lines!.Length ? this._lines[line + 1] : source.Length;
            while (end > this._lines[line] && source[end - 1] is '\r' or '\n')
            {
                end--;
            }

            return end;
        }

        private void ContainerPrefix(Block block)
        {
            this.EnsureLines();
            var first = this.LineAt(block.Span.Start);
            var last = this.LineAt(Math.Max(block.Span.Start, block.Span.End));
            var item = block as ListItemBlock;
            var contentWidth = item is null ? 0 : MarkdownBlockFormat.ContentWidth(item, source);
            var strip = !policy.Allows(
                item is null ? MarkdownBlockFormatOptions.Blockquotes :
                item.Parent is ListBlock { IsOrdered: true } ? MarkdownBlockFormatOptions.OrderedLists :
                MarkdownBlockFormatOptions.BulletedLists);
            for (var line = first; line <= last; line++)
            {
                var from = this._content![line];
                var end = this.LineEnd(line);
                var at = from;
                if (item is null)
                {
                    while (at < end && source[at] is ' ' or '\t')
                    {
                        at++;
                    }

                    if (at == end || source[at] != '>')
                    {
                        continue;
                    }

                    at++;
                    if (at < end && source[at] is ' ' or '\t')
                    {
                        at++;
                    }

                    if (strip && block is AlertBlock && line == first && source.AsSpan(at, end - at).TrimStart().StartsWith("[!"))
                    {
                        at = end;
                    }
                }
                else if (line == first)
                {
                    at = item.Span.Start;
                    while (at < end && char.IsAsciiDigit(source[at]))
                    {
                        at++;
                    }

                    if (at < end)
                    {
                        at++;
                    }

                    while (at < end && source[at] is ' ' or '\t' && at - item.Span.Start < contentWidth)
                    {
                        at++;
                    }
                }
                else
                {
                    for (var width = 0; width < contentWidth && at < end && source[at] is ' ' or '\t'; at++)
                    {
                        width += source[at] == '\t' ? 4 - width % 4 : 1;
                    }
                }

                if (strip)
                {
                    this.Edit(from, at);
                }

                this._content[line] = at;
            }
        }

        private void CodeBlock(CodeBlock code)
        {
            this.EnsureLines();
            var first = this.LineAt(code.Span.Start);
            var last = this.LineAt(code.Span.End);
            if (code is FencedCodeBlock fence)
            {
                this.Edit(code.Span.Start, this.LineEnd(first));
                if (fence.ClosingFencedCharCount > 0)
                {
                    this.Edit(this._content![last], this.LineEnd(last));
                }
            }

            for (var i = 0; i < code.Lines.Count; i++)
            {
                var line = MarkdownCodeLine.Read(source, code.Lines.Lines[i], 0, out var value);
                var at = this._content![this.LineAt(line.Content)];
                this.Edit(at, line.End, Literal(value, false));
            }
        }
    }
}
