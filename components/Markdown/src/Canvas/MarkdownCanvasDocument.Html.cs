// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Net;
using HtmlAgilityPack;
using Markdig.Extensions.Tables;
using Markdig.Helpers;
using Markdig.Syntax;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed record CanvasHtmlBlockRange(CanvasHtmlTag Tag, int First, int Last, TableColumnAlign? Alignment);

internal sealed partial class MarkdownCanvasDocument
{
    private Dictionary<Block, (CanvasHtmlTag Tag, Block End, TableColumnAlign? Alignment)> HtmlWrappers(IEnumerable<Block> blocks)
    {
        var result = new Dictionary<Block, (CanvasHtmlTag, Block, TableColumnAlign?)>();
        var open = new Stack<(Block Start, string Tag, int From, int OpenEnd, TableColumnAlign? Alignment)>();
        foreach (var block in blocks.OfType<HtmlBlock>())
        {
            var slice = new StringSlice(this.Source.Substring(block.Span.Start, block.Span.Length).Trim());
            if (!HtmlHelper.TryParseHtmlTag(ref slice, out var tag) || tag.EndsWith("/>", StringComparison.Ordinal))
            {
                continue;
            }

            var close = tag.StartsWith("</", StringComparison.Ordinal);
            var start = close ? 2 : 1;
            var end = start;
            while (end < tag.Length && char.IsAsciiLetter(tag[end]))
            {
                end++;
            }

            if (end == start || end >= tag.Length || tag[end] != '>' && !char.IsWhiteSpace(tag[end]))
            {
                continue;
            }

            var name = tag[start..end].ToLowerInvariant();
            if (name is not ("div" or "section" or "article" or "blockquote" or "ul" or "ol" or "dl" or "table")
                || !slice.AsSpan().Trim().IsEmpty)
            {
                continue;
            }

            var at = this.Source.IndexOf('<', block.Span.Start, block.Span.Length);
            if (!close)
            {
                if (open.Count >= MarkdownContentLimits.HtmlDepth)
                {
                    return [];
                }

                open.Push((block, name, at, at + tag.Length, name == "div" ? this.Alignment(MarkdownBlockFormat.DivAlignment(tag)) : null));
            }
            else if (open.TryPeek(out var prior) && prior.Tag == name)
            {
                open.Pop();
                result.Add(prior.Start, (new(name, prior.From, prior.OpenEnd, at, at + tag.Length), block, prior.Alignment));
            }
        }

        return result;
    }

    private bool AddHtml(
        int from,
        int to,
        CanvasBlock group,
        Block[]? markdown = null,
        int baseDepth = 0,
        string? html = null,
        bool splitRoots = false,
        MarkdownPipeCellBlocks? pipe = null,
        CanvasTableCell? pipeOwner = null)
    {
        markdown ??= [];
        Dictionary<int, MarkdownCodeLine>? codePrefixes = null;
        var parsed = pipe?.Html ?? MarkdownContentLimits.ParseHtml(html ?? this.Source[from..to], fixNestedTags: true);
        if (parsed is null)
        {
            this.AddRaw(from, to);
            return false;
        }

        static bool Ignored(HtmlNode n)
        {
            return n.NodeType == HtmlNodeType.Comment || n.NodeType == HtmlNodeType.Text && string.IsNullOrWhiteSpace(n.InnerText);
        }

        var roots = parsed.DocumentNode.ChildNodes.Where(n => !Ignored(n)).ToArray();
        // Sibling block elements written without blank lines, such as a README hero, become separate blocks.
        var separate = splitRoots
                       && roots.Length > 1
                       && roots.All(n => n.OriginalOuterLength > 0)
                       && roots.Any(n => IsBlock(n.Name) && n.EndNode is { OuterStartIndex: >= 0 } close && close != n);
        for (var i = 0; i < roots.Length; i++)
        {
            var node = roots[i];
            if (!separate)
            {
                // Adjacent inline roots, such as <br/>Text, form one paragraph like in a browser.
                if (i + 1 < roots.Length && IsProse(node) && IsProse(roots[i + 1]))
                {
                    var tail = node;
                    while (i + 1 < roots.Length && IsProse(roots[i + 1]))
                    {
                        tail = roots[++i];
                    }

                    var a = Math.Clamp(from + node.OuterStartIndex, from, to);
                    var b = Math.Clamp(from + tail.OuterStartIndex + tail.OriginalOuterLength, a, to);
                    var paragraph = new CanvasParagraph(a, b) { IsHtml = true, Depth = baseDepth, Insertion = a };
                    for (var child = node; child is not null && child != tail.NextSibling; child = child.NextSibling)
                    {
                        Inline(paragraph, child, MarkdownStyle.Plain);
                    }

                    this.Parts.Add(paragraph);
                }
                else
                {
                    Visit(node, group, baseDepth);
                }

                continue;
            }

            var start = from + node.OuterStartIndex;
            var last = node;
            var prose = node.NodeType == HtmlNodeType.Text || IsInline(node.Name);
            if (prose)
            {
                while (i + 1 < roots.Length && (roots[i + 1].NodeType == HtmlNodeType.Text || IsInline(roots[i + 1].Name)))
                {
                    last = roots[++i];
                }
            }

            var end = Math.Clamp(from + last.OuterStartIndex + last.OriginalOuterLength, start, to);
            Block syntax = prose ? new ParagraphBlock(null) { Span = new(start, end - 1) } : group.Syntax;
            var sibling = new CanvasBlock(this, syntax, group.Parent);
            if (prose)
            {
                var paragraph = new CanvasParagraph(start, end) { IsHtml = true, Depth = baseDepth };
                for (var child = node; child is not null && child != last.NextSibling; child = child.NextSibling)
                {
                    Inline(paragraph, child, MarkdownStyle.Plain);
                }

                this.Parts.Add(paragraph);
            }
            else
            {
                Visit(node, sibling, baseDepth);
            }

            sibling.Finish(range: (start, end));
        }

        return separate;

        static bool IsProse(HtmlNode node)
        {
            return node.NodeType == HtmlNodeType.Text
                   || node.NodeType == HtmlNodeType.Element && IsInline(node.Name) && node.OriginalOuterLength > 0;
        }

        bool OwnsRoot(HtmlNode node, CanvasBlock parent)
        {
            return node.ParentNode == parsed.DocumentNode && parent.Wrapper is null && (separate || roots.Length == 1);
        }

        void Visit(HtmlNode node, CanvasBlock parent, int depth)
        {
            if (Ignored(node))
            {
                return;
            }

            var first = this.Parts.Count;
            AddNode(node, parent, depth);
            if (node.NodeType == HtmlNodeType.Element && MarkdownBlockFormat.CanAlign(node.Name))
            {
                this.TrackHtmlBlock(CanvasHtmlTag.Read(node, from, to, this.Source), first, this.Alignment(Attr(node, "align")));
            }
        }

        void AddNode(HtmlNode node, CanvasBlock parent, int depth)
        {
            if (node.Name == "details" && node.EndNode is { } end && end != node && end.OuterStartIndex >= 0)
            {
                this.AddDetails(node, from, to, parent, depth, OwnsRoot(node, parent), markdown, Inline, Visit);
                return;
            }

            if (node.Name is "ul" or "ol" or "dl")
            {
                var whole = OwnsRoot(node, parent);
                if (node.Name == "dl")
                {
                    this.AddHtmlDefinitions(node, from, to, parent, depth, whole, markdown, Inline, Visit);
                }
                else
                {
                    this.AddHtmlList(node, from, to, parent, depth + 1, whole, markdown, Inline, Visit);
                }

                return;
            }

            if (node.Name == "table")
            {
                var firstCell = this.Parts.Count;
                var rows = node.Descendants("tr").Where(n => n.Ancestors("table").FirstOrDefault() == node).ToArray();
                var table = new CanvasTable(
                    from + node.OuterStartIndex, Math.Clamp(from + node.OuterStartIndex + node.OriginalOuterLength, from, to))
                {
                    HasHeaderRow = rows.Length > 0 && !rows[0].ChildNodes.Any(n => n.Name == "td"),
                };
                if (!MarkdownContentLimits.FitsTable(rows.Length, 1))
                {
                    this.AddRaw(table.SourceStart, table.SourceEnd);
                    return;
                }

                var fields = new List<(CanvasTableCell Cell, HtmlNode Field, CanvasHtmlTag Tag)>();
                var occupied = new Dictionary<int, int>();
                var groupEnd = 0;
                for (var row = 0; row < rows.Length; row++)
                {
                    if (row == groupEnd)
                    {
                        while (groupEnd < rows.Length && rows[groupEnd].ParentNode == rows[row].ParentNode)
                        {
                            groupEnd++;
                        }
                    }

                    var column = 0;
                    var rowTag = CanvasHtmlTag.Read(rows[row], from, table.SourceEnd, this.Source);
                    table.HtmlRows.Add(new(rowTag, groupEnd, rows[row].ParentNode?.Name == "thead"));
                    foreach (var field in rows[row].ChildNodes.Where(n => n.Name is "td" or "th"))
                    {
                        while (occupied.TryGetValue(column, out var until) && until > row)
                        {
                            column++;
                        }

                        var horizontal = Math.Clamp(field.GetAttributeValue("colspan", 1), 1, 1000);
                        if (!MarkdownContentLimits.FitsTable(rows.Length, column + horizontal))
                        {
                            this.AddRaw(table.SourceStart, table.SourceEnd);
                            return;
                        }

                        var remaining = groupEnd - row;
                        var vertical = field.GetAttributeValue("rowspan", 1);
                        var tag = CanvasHtmlTag.Read(field, from, rowTag.CloseStart, this.Source);
                        var cell = new CanvasTableCell(table, tag.From, tag.To, row, column, field.Name == "th")
                        {
                            RequestedRowSpan = vertical == 0 ? int.MaxValue : Math.Max(1, vertical),
                            RowSpan = Math.Clamp(vertical == 0 ? remaining : vertical, 1, remaining),
                            ColumnSpan = horizontal,
                            OpenEnd = tag.OpenEnd,
                            CloseStart = tag.CloseStart,
                            Alignment = ParseAlignment(Attr(field, "align")),
                        };
                        table.Cells.Add(cell);
                        for (var j = column; j < column + cell.ColumnSpan; j++)
                        {
                            occupied[j] = row + cell.RowSpan;
                        }

                        column += cell.ColumnSpan;
                        fields.Add((cell, field, tag));
                    }
                }

                var tableBlock = OwnsRoot(node, parent) ? parent : new CanvasBlock(this, parent.Syntax, parent);
                tableBlock.HtmlTag = CanvasHtmlTag.Read(node, from, to, this.Source);
                if (node.ChildNodes.FirstOrDefault(n => n.Name == "caption") is { } caption)
                {
                    var title = New(caption, depth);
                    title.CaptionFor = table;
                    title.Alignment = ParseAlignment(Attr(caption, "align")) ?? TableColumnAlign.Center;
                    Inline(title, caption, MarkdownStyle.Plain);
                    table.Caption = title;
                    this.Parts.Add(title);
                }

                foreach (var (cell, field, tag) in fields)
                {
                    var begin = this.Parts.Count;
                    if (markdown.Any(b => tag.OpenEnd <= b.Span.Start && b.Span.End < tag.CloseStart))
                    {
                        this.AddDetailsBody(field, null, from, tag, tableBlock, depth, markdown, Visit);
                    }
                    else if (field.ChildNodes.Any(n => IsBlock(n.Name)))
                    {
                        HtmlNode? first = null;
                        foreach (var child in field.ChildNodes)
                        {
                            if (IsBlock(child.Name))
                            {
                                Flush(child);
                                Visit(child, tableBlock, depth);
                            }
                            else if (first is null && !Ignored(child))
                            {
                                first = child;
                            }
                        }

                        Flush(null);

                        void Flush(HtmlNode? until)
                        {
                            if (first is null)
                            {
                                return;
                            }

                            var left = from + first.OuterStartIndex;
                            var right = until is null ? cell.CloseStart : from + until.OuterStartIndex;
                            var item = new CanvasParagraph(left, right) { IsHtml = true, Depth = depth };
                            for (var child = first; child is not null && child != until; child = child.NextSibling)
                            {
                                Inline(item, child, MarkdownStyle.Plain);
                            }

                            if (item.Length > 0)
                            {
                                this.Parts.Add(item);
                            }

                            first = null;
                        }
                    }

                    if (begin == this.Parts.Count)
                    {
                        var item = New(field, depth);
                        foreach (var child in field.ChildNodes)
                        {
                            Inline(item, child, MarkdownStyle.Plain);
                        }

                        this.Parts.Add(item);
                    }

                    this.AttachCellContent(cell, begin, depth);
                }

                table.PartCount = this.Parts.Count - firstCell;
                if (tableBlock != parent)
                {
                    tableBlock.Finish();
                }

                return;
            }

            if (node.Name is "div" or "section" or "article" or "blockquote"
                && markdown.Any(b =>
                    b.Span.Start >= from + node.InnerStartIndex && b.Span.Start < from + node.InnerStartIndex + node.InnerLength))
            {
                this.AddDetailsBody(node, null, from, CanvasHtmlTag.Read(node, from, to, this.Source), parent, depth, markdown, Visit);
                return;
            }

            if (node.Name is "div" or "section" or "article" or "details" or "blockquote" && node.ChildNodes.Any(n => IsBlock(n.Name)))
            {
                CanvasParagraph? pending = null;
                foreach (var child in node.ChildNodes)
                {
                    if (IsBlock(child.Name))
                    {
                        if (pending is { Length: > 0 })
                        {
                            this.Parts.Add(pending);
                        }

                        pending = null;
                        Visit(child, parent, depth);
                    }
                    else if (child.NodeType != HtmlNodeType.Comment
                             && (pending is not null
                                 || !string.IsNullOrWhiteSpace(child.InnerText)
                                 || child.Name == "img"
                                 || child.Descendants("img").Any()))
                    {
                        pending ??= New(node, depth);
                        Inline(pending, child, MarkdownStyle.Plain);
                    }
                }

                if (pending is { Length: > 0 })
                {
                    this.Parts.Add(pending);
                }

                return;
            }

            if (node.Name is "script" or "style" or "iframe" or "textarea" or "title" or "xmp" or "plaintext" or "noembed" or "noframes"
                || node.NodeType == HtmlNodeType.Element && !IsBlock(node.Name) && !IsInline(node.Name))
            {
                var a = Math.Clamp(from + node.OuterStartIndex, from, to);
                this.AddRaw(a, Math.Clamp(a + node.OriginalOuterLength, a, to));
                return;
            }

            if (node.Name == "details" && !node.HasChildNodes)
            {
                return;
            }

            var part = New(node, depth);
            if (node.Name.Length == 2 && node.Name[0] == 'h' && node.Name[1] is >= '1' and <= '6')
            {
                part.Kind = CanvasParagraphKind.Heading;
                part.Heading = node.Name[1] - '0';
            }
            else if (node.Name == "li")
            {
                part.Kind = CanvasParagraphKind.List;
                part.Marker = "\u2022";
                part.Depth++;
            }
            else if (node.Name == "blockquote")
            {
                part.Kind = CanvasParagraphKind.Quote;
                part.Depth++;
            }
            else if (node.Name == "pre")
            {
                part.Kind = CanvasParagraphKind.Code;
                if (group.Syntax is HtmlBlock { Parent: not MarkdownDocument } raw)
                {
                    part.HtmlCodeContinuation = this.ContinuationPrefix(raw, raw.Span.Start);
                    if (codePrefixes is null)
                    {
                        codePrefixes = [];
                        for (var i = 1; i < raw.Lines.Count; i++)
                        {
                            var line = MarkdownCodeLine.Read(this.Source, raw.Lines.Lines[i], 0, out _, part.HtmlCodeContinuation);
                            codePrefixes[line.From] = line;
                        }
                    }
                }

                var wrapper = node.Element("code");
                var bodyTag = CanvasHtmlTag.Read(wrapper ?? node, from, to, this.Source);
                part.Insertion = bodyTag.OpenEnd;
                if (this.Editing)
                {
                    part.HtmlCodeTags = wrapper is null ? (bodyTag, null) : (CanvasHtmlTag.Read(node, from, to, this.Source), bodyTag);
                }

                var classes = wrapper is not null ? Attr(wrapper, "class") + " " + Attr(node, "class") : Attr(node, "class");
                part.HtmlCodeLanguage = classes.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                    .FirstOrDefault(c => c.StartsWith("language-", StringComparison.OrdinalIgnoreCase) && c.Length > 9)?[9..];
            }
            else if (node.Name == "hr")
            {
                part.Kind = CanvasParagraphKind.Rule;
                part.Add("\uFFFC", part.From, part.To, MarkdownStyle.Layout);
            }

            if (part.Kind != CanvasParagraphKind.Rule)
            {
                Inline(part, node, MarkdownStyle.Plain);
            }

            this.Parts.Add(part);
        }

        CanvasParagraph New(HtmlNode node, int depth)
        {
            var a = Math.Clamp(from + node.OuterStartIndex, from, to);
            var b = Math.Clamp(a + node.OriginalOuterLength, a, to);
            CanvasParagraphRemoval? blank = null;
            var paragraph = this.Editing && node.Name == "p" ? CanvasHtmlTag.Read(node, from, to, this.Source) : null;
            if (paragraph is { } tag)
            {
                if (tag.CloseStart < tag.To && this.Source.AsSpan(tag.OpenEnd, tag.CloseStart - tag.OpenEnd).Trim(" \t\r\n").IsEmpty)
                {
                    var left = node.PreviousSibling;
                    var right = node.NextSibling;
                    while (left is not null && Ignored(left))
                    {
                        left = left.PreviousSibling;
                    }

                    while (right is not null && Ignored(right))
                    {
                        right = right.NextSibling;
                    }

                    var groupInlines = separate || node.ParentNode != parsed.DocumentNode;
                    if (left is not null
                        && right is not null
                        && !IsBlock(left.Name)
                        && !IsBlock(right.Name)
                        && (groupInlines || left.NodeType == HtmlNodeType.Text && right.NodeType == HtmlNodeType.Text))
                    {
                        // Keep the two anonymous HTML paragraphs separate when their intervening block disappears.
                        while (groupInlines && right.NextSibling is { } sibling && !IsBlock(sibling.Name))
                        {
                            right = sibling;
                        }

                        blank = new(tag.From, tag.To, Math.Clamp(from + right.OuterStartIndex + right.OriginalOuterLength, tag.To, to));
                    }
                    else
                    {
                        blank = this.HtmlBlankParagraphRange(tag.From, tag.To);
                    }
                }
            }

            return new(a, b)
            {
                Insertion = Math.Clamp(from + node.InnerStartIndex, a, b),
                IsHtml = true,
                PipeElement
                    = pipe is not null && node.NodeType == HtmlNodeType.Element
                        ? CanvasHtmlTag.Read(node, from, to, this.Source)
                        : null,
                IsDiv = node.Name == "div",
                Depth = depth,
                BlankParagraphRange = blank,
                HtmlParagraph = paragraph
            };
        }

        void Inline(CanvasParagraph part, HtmlNode node, MarkdownStyle style)
        {
            var left = Math.Clamp(from + node.OuterStartIndex, from, to);
            var right = Math.Clamp(left + node.OriginalOuterLength, left, to);
            if (node.NodeType == HtmlNodeType.Comment)
            {
                return;
            }

            if (node.NodeType == HtmlNodeType.Text)
            {
                if (part.Kind != CanvasParagraphKind.Code
                    && (part.HtmlItem is not null || part.Definition is not null)
                    && (node.NextSibling is null || IsBlock(node.NextSibling.Name)))
                {
                    var end = right;
                    while (end > left && this.Source[end - 1] is ' ' or '\t' or '\r' or '\n')
                    {
                        end--;
                    }

                    if (this.Source.AsSpan(end, right - end).IndexOfAny('\r', '\n') >= 0)
                    {
                        right = end;
                    }
                }

                if (pipe is not null)
                {
                    part.Cell = pipeOwner;
                    this.Inlines(part, pipe.Between(left, right), style);
                    return;
                }

                this.AddHtmlText(part, left, right, style, part.Kind == CanvasParagraphKind.Code, codePrefixes);
                return;
            }

            if (node.Name == "br")
            {
                part.Add("\n", left, right, style);
                return;
            }

            if (node.Name == "img")
            {
                part.Add("\uFFFC", left, right, style, MarkdownImageSource.FromHtml(node, this.Source[left..right]));
                return;
            }

            var first = part.Length;
            var flags = MarkdownInlineHtml.Combine(style, MarkdownInlineHtml.Style(node.Name));
            foreach (var child in node.ChildNodes)
            {
                Inline(part, child, flags);
            }

            if (first < part.Length && IsInline(node.Name))
            {
                part.AddMarkup(
                    new(
                        first, part.Length, left, right, node.Name == "a" ? Attr(node, "href") : null, from + node.InnerStartIndex,
                        node.EndNode is { OuterStartIndex: >= 0 } close && close != node
                            ? from + close.OuterStartIndex
                            : from + node.InnerStartIndex + node.InnerLength));
            }
        }
    }

    private void AttachCellContent(CanvasTableCell cell, int begin, int depth)
    {
        for (var i = begin; i < this.Parts.Count; i++)
        {
            var item = this.Parts[i];
            if (item.TableRoot is { } nested && nested != cell.Table)
            {
                nested.ParentCell = cell;
                cell.Content.Add(nested);
                i += nested.PartCount - 1;
            }
            else
            {
                item.Cell = cell;
                item.CellIndent = Math.Max(0, item.Depth - depth);
                item.Alignment ??= cell.Alignment;
                cell.Content.Add(item);
            }
        }
    }

    private CanvasParagraphRemoval HtmlBlankParagraphRange(int from, int to)
    {
        var before = this.Source.AsSpan(0, from).TrimEnd(" \t");
        var after = this.Source.AsSpan(to).TrimStart(" \t");
        if (before is [.., not ('\r' or '\n')] || after is [not ('\r' or '\n'), ..])
        {
            return new(from, to);
        }

        // A paragraph on its own line also owns one of the surrounding Markdown separators.
        from = before.Length;
        to = this.Source.Length - after.Length;
        var trailing = after.TrimStart(" \t\r\n").IsEmpty;
        for (var i = 0; i < 2; i++)
        {
            if (before is [.., not ('\r' or '\n')] || after is [not ('\r' or '\n'), ..])
            {
                break;
            }

            if (!before.IsEmpty)
            {
                before = before[..^(before.EndsWith("\r\n") ? 2 : 1)];
            }

            if (!after.IsEmpty)
            {
                after = after[(after.StartsWith("\r\n") ? 2 : 1)..];
            }

            if (trailing)
            {
                from = before.Length;
            }
            else
            {
                to = this.Source.Length - after.Length;
            }

            before = before.TrimEnd(" \t");
            after = after.TrimStart(" \t");
        }

        return new(from, to);
    }

    internal static bool IsBlock(string tag)
    {
        return tag is "p" or "div" or "section" or "article" or "summary" or "details" or "blockquote" or "pre" or "hr" or "ul" or "ol"
            or "li" or "dl" or "dt" or "dd" or "table" or "h1" or "h2" or "h3" or "h4" or "h5" or "h6";
    }

    private static bool IsInline(string tag)
    {
        return tag is "b" or "strong" or "em" or "i" or "s" or "strike" or "del" or "code" or "kbd" or "a" or "span" or "br" or "img"
            or "sub" or "sup" or "u" or "ins" or "picture" or "source" or "mark" or "small" or "dfn";
    }

    private static string Attr(HtmlNode node, string name)
    {
        return WebUtility.HtmlDecode(node.GetAttributeValue(name, ""));
    }

    private TableColumnAlign? Alignment(string? value)
    {
        return this.Snapshot.ReadFeatures.HasFlag(MarkdownFeatures.BlockAlignment) ? ParseAlignment(value) : null;
    }

    private static TableColumnAlign? ParseAlignment(string? value)
    {
        return value?.Trim().ToLowerInvariant() switch
        {
            "center" => TableColumnAlign.Center,
            "right" => TableColumnAlign.Right,
            "left" => TableColumnAlign.Left,
            _ => null,
        };
    }

    private void TrackHtmlBlock(CanvasHtmlTag tag, int first, TableColumnAlign? alignment)
    {
        if (MarkdownBlockFormat.CanAlign(tag.Name) && this.Parts.Count > first)
        {
            this.HtmlBlocks.Add(new(tag, first, this.Parts.Count - 1, alignment));
            this.InheritAlignment(first, alignment);
        }
    }

    internal CanvasHtmlBlockRange? HtmlBlockAt(CanvasSelection selection, bool divOnly = false)
    {
        return this.HtmlBlocks.FirstOrDefault(b =>
            (!divOnly || b.Tag.Name == "div") && selection.Start >= this.Parts[b.First].Start && selection.End <= this.Parts[b.Last].End);
    }

    private void InheritAlignment(int first, TableColumnAlign? alignment)
    {
        if (alignment is null)
        {
            return;
        }

        for (var i = first; i < this.Parts.Count; i++)
        {
            var part = this.Parts[i];
            if (part.Table is null)
            {
                part.Alignment ??= alignment;
            }
        }
    }

    private static bool HtmlWhitespace(char value)
    {
        return value is ' ' or '\t' or '\r' or '\n' or '\f';
    }

    private void AddHtmlText(
        CanvasParagraph part,
        int from,
        int to,
        MarkdownStyle style,
        bool preformatted,
        Dictionary<int, MarkdownCodeLine>? prefixes = null)
    {
        var prose = !preformatted && !style.HasFlag(MarkdownStyle.Code);
        var emojis = prose && this.Snapshot.ReadFeatures.HasFlag(MarkdownFeatures.EmojiShortcodes);
        var tokens = prose && this.Snapshot.Registry?.Tokens is { Count: > 0 } map ? map : null;
        var start = from;
        while (start < to)
        {
            var end = start;
            if (tokens is not null
                && this.Source[start] == '{'
                && MarkdownTokenParser.TryRead(this.Source, start, to, tokens, out var tokenEnd, out var token))
            {
                if (token is null)
                {
                    part.Add(this.Source[start..tokenEnd], start, tokenEnd, style);
                }
                else
                {
                    part.AddToken(token, start, tokenEnd, style);
                }

                start = tokenEnd;
                continue;
            }

            if (emojis
                && this.Source[start] == ':'
                && MarkdownEmojiParser.Read(
                    this.Source, start, to, start == from ? '\0' : this.Source[start - 1], this.Snapshot.ReadEmojiProvider) is { } emoji)
            {
                end = start + emoji.Match!.Length;
                var first = part.Length;
                part.Add(emoji.Content.ToString(), start, end, style, emoji: emoji);
                part.AddMarkup(new(first, part.Length, start, end));
                start = end;
                continue;
            }

            if (this.Source[start] == '&')
            {
                var semi = this.Source.IndexOf(';', start, Math.Min(to - start, 36));
                if (semi >= 0
                    && WebUtility.HtmlDecode(this.Source[start..(semi + 1)]) is { } decoded
                    && decoded != this.Source[start..(semi + 1)])
                {
                    var first = part.Length;
                    part.Add(preformatted ? decoded.ReplaceLineEndings("\n") : decoded, start, semi + 1, style);
                    if (decoded == ":" || decoded == "{" && tokens is not null)
                    {
                        part.AddMarkup(new(first, part.Length, start, semi + 1));
                    }

                    start = semi + 1;
                    continue;
                }
            }

            if (preformatted && this.Source[start] is '\r' or '\n')
            {
                end += MarkdownCodeLine.BreakLength(this.Source.AsSpan(start, to - start));
                if (prefixes is not null && prefixes.TryGetValue(end, out var line))
                {
                    end = Math.Min(line.Content, to);
                    part.Add("\n", start, end, style);
                    if (line.TabSpaces > 0 && end < to)
                    {
                        part.Add(new string(' ', line.TabSpaces), end, end + 1, style);
                        end++;
                    }
                }
                else
                {
                    part.Add("\n", start, end, style);
                }
            }
            else if (!preformatted && HtmlWhitespace(this.Source[start]))
            {
                while (end < to && HtmlWhitespace(this.Source[end]))
                {
                    end++;
                }

                if (part.Length > 0)
                {
                    part.Add(" ", start, end, style);
                }
            }
            else
            {
                end++;
                while (end < to
                       && this.Source[end] != '&'
                       && (!emojis || this.Source[end] != ':')
                       && (tokens is null || this.Source[end] != '{')
                       && (preformatted ? this.Source[end] is not ('\r' or '\n') : !HtmlWhitespace(this.Source[end])))
                {
                    end++;
                }

                part.Add(this.Source[start..end], start, end, style);
            }

            start = end;
        }
    }
}
