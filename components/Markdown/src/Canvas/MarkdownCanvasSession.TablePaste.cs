// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Text;
using HtmlAgilityPack;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasSession
{
    internal bool PasteNewTable(MarkdownPasteGrid grid)
    {
        return this.Execute(draft => draft.PasteNewTableCore(grid));
    }

    private bool PasteNewTableCore(MarkdownPasteGrid grid)
    {
        var doc = this.Document;
        var selection = this.Selection;
        var part = doc.PartAt(selection.Start);
        if (!this.CanAuthor(MarkdownFeatures.PipeTables) || !this.CanAuthor(MarkdownFeatures.Html) && grid.HasLineBreaks)
        {
            return false;
        }

        var whole = this._wholeDocument && !selection.Empty;
        if (!whole
            && (part != doc.PartAt(selection.End)
                || part.Kind != CanvasParagraphKind.Paragraph
                || part.IsHtml
                || part.Table is not null
                || part.Definition is not null
                || part.Footnote is not null))
        {
            return false;
        }

        var from = whole ? doc.BodyStart : part.BreakSourceAt(selection.Start - part.Start);
        var to = whole ? doc.Source.Length : part.BreakSourceAt(selection.End - part.Start);
        var left = SplitFormattingAt(
            doc.Source, from,
            whole ? [] : part.Markup.Where(g => g.Start < selection.Start - part.Start && selection.Start - part.Start < g.End));
        var right = SplitFormattingAt(
            doc.Source, to,
            whole ? [] : part.Markup.Where(g => g.Start < selection.End - part.Start && selection.End - part.Start < g.End));
        var prefix = left.Closing + doc.Source[left.Left..from] + doc.MissingBlockSeparator(from, before: true);
        var suffix = doc.MissingBlockSeparator(to, before: false) + doc.Source[to..right.Right] + right.Opening;
        var table = grid.ToPipeTable(doc.Newline, doc.Snapshot.Registry?.MathRenderer is not null);
        var start = left.Left + prefix.Length;
        var source = doc.Source[..left.Left] + prefix + table + suffix + doc.Source[right.Right..];
        var next = this.Project(source);
        if (next.TableAt(start) is not { } inserted)
        {
            return false;
        }

        var caret = inserted.LastPart.End;
        this.CommitEdit(next, new(caret, caret));
        return true;
    }

    internal bool PasteGrid(MarkdownPasteGrid grid, bool expand = false)
    {
        return this.Execute(draft => draft.PasteGridCore(grid, expand));
    }

    private bool PasteGridCore(MarkdownPasteGrid grid, bool expand)
    {
        var doc = this.Document;
        if (doc.PartAt(this.Selection.Start).Cell is not { } start
            || start != doc.PartAt(this.Selection.End).Cell
            || start.Table.Root.IsFrontMatter
            || !doc.Editing)
        {
            return false;
        }

        var table = start.Table;
        var html = table.Syntax is null;
        var bottom = start.Row + grid.Rows.Count;
        var right = start.Column + grid.Columns;
        var edit = new MarkdownCanvasTableEdit(doc, table);
        if (right > edit.Columns || bottom > edit.Rows)
        {
            if (!expand
                || !this.CanAuthor(MarkdownFeatures.PipeTables)
                || edit.ExpandPipeTable(Math.Max(bottom, edit.Rows), Math.Max(right, edit.Columns)) is not { } expanded)
            {
                return false;
            }

            doc = this.Project(expanded);
            if (doc.TableAt(table.SourceStart) is not { } resized)
            {
                return false;
            }

            table = resized;
        }

        var cursor = 0;
        var written = 0;
        var result = new StringBuilder();
        var canBreak = this.CanAuthor(MarkdownFeatures.Html);
        foreach (var cell in table.Cells)
        {
            if (cell.Row >= bottom
                || cell.Column >= right
                || cell.Row + cell.RowSpan <= start.Row
                || cell.Column + cell.ColumnSpan <= start.Column)
            {
                continue;
            }

            if (cell.RowSpan != 1 || cell.ColumnSpan != 1 || cell.Content.Any(c => c is CanvasTable) || cell.FirstPart.Prefix.Length > 0)
            {
                return false;
            }

            var from = html ? cell.OpenEnd : cell.From;
            var to = html ? cell.CloseStart : cell.To;
            if (from < cursor || to < from || to > doc.Source.Length)
            {
                return false;
            }

            var value = grid.Rows[cell.Row - start.Row][cell.Column - start.Column];
            if (!canBreak && value.AsSpan().ContainsAny('\r', '\n'))
            {
                return false;
            }

            var encoded = html
                ? MarkdownInlineHtml.EncodeText(value).ReplaceLineEndings(MarkdownTable.LineBreak)
                : MarkdownTable.EscapePipes(this.EscapeProse(value, literalPaste: true));
            result.Append(doc.Source.AsSpan(cursor, from - cursor)).Append(encoded);
            cursor = to;
            written++;
        }

        if (written != grid.Rows.Count * grid.Columns)
        {
            return false;
        }

        var end = result.Length;
        var source = result.Append(doc.Source.AsSpan(cursor)).ToString();
        if (source == this.Document.Source)
        {
            return true;
        }

        var next = this.Project(source);
        var caret = next.PositionAtSource(end);
        this.CommitEdit(next, new(caret, caret));
        return true;
    }

    private (int From, int To, string Value, int Caret)? PasteCellBlocks(
        CanvasParagraph first,
        string html,
        StringBuilder remaining,
        int position)
    {
        if (html.StartsWith("<p>", StringComparison.Ordinal) && html.IndexOf("</p>", StringComparison.Ordinal) == html.Length - 4)
        {
            return null;
        }

        html = html.ReplaceLineEndings(this.Document.Newline);
        var nodes = MarkdownContentLimits.ParseHtml(html)?.DocumentNode.ChildNodes.Where(n =>
            n.NodeType != HtmlNodeType.Text || !string.IsNullOrWhiteSpace(n.InnerText)).ToArray();
        if (nodes is null || !nodes.Any(n => MarkdownCanvasDocument.IsBlock(n.Name)))
        {
            return null;
        }

        var doc = this.Selection.Empty ? this.Document : this.Project(remaining.ToString());
        var caret = this.Selection.Empty ? this.Selection.Start : doc.PositionAtSource(position);
        var part = doc.PartAt(caret);
        if (part.Cell is null)
        {
            return null;
        }

        if (!part.IsHtml && part.Table?.Syntax is null)
        {
            var localOffset = caret - part.Start;
            var boundary = part.BreakSourceAt(localOffset);
            var split = SplitFormattingAt(doc.Source, boundary, part.Markup.Where(g => g.Start < localOffset && localOffset < g.End));
            var value = new StringBuilder(split.Closing).Append(doc.Source.AsSpan(split.Left, boundary - split.Left));
            var gap = doc.Newline + doc.Newline;
            foreach (var node in nodes)
            {
                var prose = node.Name == "p" && node.Attributes.Count == 0;
                if (node != nodes[0] || !prose && localOffset > 0)
                {
                    value.Append(gap);
                }

                value.Append(
                    prose
                        ? html.AsSpan(node.InnerStartIndex, node.InnerLength)
                        : html.AsSpan(node.OuterStartIndex, node.OriginalOuterLength));
            }

            var endOfPaste = value.Length;
            if ((nodes[^1].Name != "p" || nodes[^1].Attributes.Count != 0) && localOffset < part.Length)
            {
                value.Append(gap);
            }

            value.Append(doc.Source.AsSpan(boundary, split.Right - boundary)).Append(split.Opening);
            return (split.Left, split.Right, value.ToString(), endOfPaste);
        }

        var source = doc.Source;
        var paragraph = part.PipeElement ?? part.HtmlParagraph ?? part.HtmlItemContainers.LastOrDefault(t => t.Name == "p");
        var (from, to) = paragraph is null ? InlineBounds(part) : (paragraph.OpenEnd, paragraph.CloseStart);
        var local = caret - part.Start;
        var at = Math.Clamp(part.BreakSourceAt(local), from, to);
        var formatting = SplitFormattingAt(source, at, part.Markup.Where(g => g.Start < local && local < g.End));
        var left = source[from..at] + formatting.Closing;
        var right = formatting.Opening + source[at..to];
        var opening = paragraph is null ? "<p>" : source[paragraph.From..from];
        var closing = paragraph is null || paragraph.CloseStart == paragraph.To ? "</p>" : source[to..paragraph.To];
        var firstNode = CanvasHtmlTag.Read(nodes[0], 0, html.Length, html);
        var lastNode = CanvasHtmlTag.Read(nodes[^1], 0, html.Length, html);
        var joinFirst = firstNode.Name == "p" && nodes[0].Attributes.Count == 0;
        var joinLast = lastNode.Name == "p" && nodes[^1].Attributes.Count == 0;
        var lastOpening = opening;
        var lastClosing = closing;
        if (joinFirst || left.Length > 0)
        {
            lastOpening = MarkdownHtmlList.ContinuationOpening(opening, paragraph?.Name ?? "p", null, split: true);
        }

        var last = this.Document.PartAt(this.Selection.End);
        if (first != last && last.HtmlParagraph is { } end && this.JoinedCellParagraphs(first, last))
        {
            lastOpening = this.Document.Source[end.From..end.OpenEnd];
            if (end.CloseStart < end.To)
            {
                lastClosing = this.Document.Source[end.CloseStart..end.To];
            }
        }

        var output = new StringBuilder(part.Prefix);
        if (joinFirst)
        {
            output.Append(opening).Append(left);
        }
        else if (left.Length > 0)
        {
            output.Append(opening).Append(left).Append(closing);
        }

        var begin = joinFirst ? firstNode.OpenEnd : 0;
        if (joinLast)
        {
            if (!joinFirst || nodes.Length > 1)
            {
                output.Append(html.AsSpan(begin, lastNode.From - begin)).Append(lastOpening);
            }

            output.Append(html.AsSpan(lastNode.OpenEnd, lastNode.CloseStart - lastNode.OpenEnd));
        }
        else
        {
            output.Append(html.AsSpan(begin));
        }

        var insertedEnd = output.Length;
        if (joinLast)
        {
            output.Append(right).Append(lastClosing);
        }
        else if (right.Length > 0)
        {
            output.Append(lastOpening).Append(right).Append(lastClosing);
        }

        output.Append(part.Suffix);
        return (paragraph?.From ?? from, paragraph?.To ?? to, output.ToString(), insertedEnd);
    }

    private bool JoinedCellParagraphs(CanvasParagraph first, CanvasParagraph last)
    {
        var parts = this.Document.Parts;
        for (var i = parts.IndexOf(first); i + 1 < parts.Count && this.CellParagraphJoin(parts[i], parts[i + 1]) is not null; i++)
        {
            if (parts[i + 1] == last)
            {
                return true;
            }
        }

        return false;
    }
}
