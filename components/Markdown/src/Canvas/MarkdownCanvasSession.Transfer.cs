// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;
using System.Text;
using Markdig.Extensions.Alerts;
using Markdig.Extensions.Footnotes;
using Markdig.Extensions.Yaml;
using Markdig.Syntax;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasSession
{
    internal BlockMove? PrepareBlockMove(CanvasBlock block, CanvasBlock? parent, int index)
    {
        return this.Execute(draft => draft.PrepareBlockMoveCore(block, parent, index));
    }

    private BlockMove? PrepareBlockMoveCore(CanvasBlock block, CanvasBlock? parent, int index)
    {
        if (parent == block.Parent)
        {
            return this.PrepareBlockMove(block, index);
        }

        var doc = this.Document;
        var children = parent?.Children ?? doc.Blocks;
        if (!doc.Editing
            || block.Document != doc
            || parent is not null && parent.Document != doc
            || block.IsPipeCellContent
            || block.Syntax is YamlFrontMatterBlock
            || index < 0
            || index > children.Count
            || index == 0 && children.FirstOrDefault()?.Syntax is YamlFrontMatterBlock)
        {
            return null;
        }

        for (var ancestor = parent; ancestor is not null; ancestor = ancestor.Parent)
        {
            if (ancestor == block || ancestor.IsPipeCellContent)
            {
                return null;
            }
        }

        var htmlItem = block.HtmlTag?.Name == "li" && parent?.HtmlTag?.Name is "ul" or "ol";
        var item = block.Syntax is ListItemBlock;
        var intoList = parent?.Syntax is ListBlock;
        if (!htmlItem && (intoList ? !item : parent is not null && !parent.AcceptsMarkdown))
        {
            return null;
        }

        if (block.DefinitionFields is not null || !htmlItem && !item && block.Parent is { AcceptsMarkdown: false })
        {
            return null;
        }

        if (parent?.Syntax is ListItemBlock && index == 0 && children.Count > 0)
        {
            return null;
        }

        var removed = item && block.Siblings.Count == 1 ? block.Parent! : block;
        if (removed != block && !intoList)
        {
            // The final item takes its list with it.
            if (removed.Parent == parent && index > removed.Index)
            {
                index--;
            }

            return this.PrepareBlockMove(removed, parent, index);
        }

        var source = doc.Source;
        var newline = doc.Newline;
        var nestedHtmlList = removed is { HtmlTag.Name: "ul" or "ol", Parent.HtmlTag.Name: "li" };
        var lineStart = doc.LineStart(removed.From);
        var start = htmlItem || nestedHtmlList && !source.AsSpan(lineStart, removed.From - lineStart).Trim().IsEmpty
            ? removed.From
            : lineStart;
        var end = removed.To;
        if (start < doc.BodyStart
            || end <= start
            || end > source.Length
            || !htmlItem && !nestedHtmlList && doc.LineEnd(end) != end
            || !TryCut(out var cutFrom, out var cutTo, out var keep))
        {
            return null;
        }

        var oldPrefix = nestedHtmlList && start < removed.From ? source[start..removed.From] : BodyPrefix(removed.Parent);
        var prefix = BodyPrefix(parent);
        // An item nested under another item starts a tight sublist.
        var gap = intoList || (item || block.Syntax is ListBlock) && parent?.Syntax is ListItemBlock
            ? newline
            : newline + prefix.TrimEnd() + newline;
        var marker = "";
        var oldMarkerLength = 0;
        if (parent?.Syntax is ListBlock list && block.Syntax is ListItemBlock entry)
        {
            var column = entry.Span.Start;
            while (column < end && char.IsAsciiDigit(source[column]))
            {
                column++;
            }

            oldMarkerLength = column + 1 - entry.Span.Start;
            if (oldMarkerLength < 1 || column >= end)
            {
                return null;
            }

            marker = list.IsOrdered && int.TryParse(list.OrderedStart, out var ordinal)
                ? ((ordinal + index) % 1000000000).ToString(CultureInfo.InvariantCulture) + list.OrderedDelimiter
                : source[list.Span.Start].ToString();
        }

        var at = 0;
        var before = "";
        var after = "";
        if (htmlItem)
        {
            at = index < children.Count ? children[index].From : parent!.HtmlTag!.CloseStart;
        }
        else if (index < children.Count)
        {
            at = doc.LineStart(children[index].From);
            after = gap;
        }
        else if (children.Count > 0)
        {
            at = children[^1].To;
            before = gap;
        }
        else if (parent?.Syntax is ExtensionContainer container)
        {
            at = doc.LineStart(container.ClosingStart);
            after = newline;
        }
        else if (parent?.Syntax is QuoteBlock quote)
        {
            at = parent.To;
            if (quote is AlertBlock)
            {
                before = newline;
            }
            else
            {
                before = source[at - 1] == '>' ? " " : "";
            }
        }
        else if (parent?.Syntax is ListItemBlock)
        {
            at = parent.To;
            before = source[at - 1] is ' ' or '\t' ? "" : " ";
        }
        else if (parent?.Syntax is Footnote)
        {
            at = parent.To;
            before = gap;
        }
        else if (parent?.BodyTag is { } tag)
        {
            at = tag.CloseStart;
            before = doc.MissingBlockSeparator(at, true);
            after = gap;
        }
        else
        {
            return null;
        }

        if (at < doc.BodyStart || at > source.Length || at > cutFrom && at < cutTo)
        {
            return null;
        }

        var order = children.ToList();
        order.Insert(index, block);
        var result = new StringBuilder(source.Length + 32);
        var state = doc.DetailsState.HasOverrides ? new MarkdownDetailsState() : doc.DetailsState;
        if (at <= cutFrom)
        {
            Copy(0, at);
            Insert();
            Copy(at, cutFrom);
            result.Append(keep);
            Copy(cutTo, source.Length);
        }
        else
        {
            Copy(0, cutFrom);
            result.Append(keep);
            Copy(cutTo, at);
            Insert();
            Copy(at, source.Length);
        }

        var candidate = result.ToString();
        if (candidate == source)
        {
            return null;
        }

        return this.ValidateBlockMove(block, this.Project(candidate, state), parent, order, removed);

        void Copy(int from, int to)
        {
            if (from == to)
            {
                return;
            }

            doc.DetailsState.CopyRangeTo(state, from, to, result.Length);
            result.Append(source, from, to - from);
        }

        void Insert()
        {
            result.Append(before);
            var firstInline = children.Count == 0 && parent?.Syntax is ListItemBlock or QuoteBlock and not AlertBlock;
            if (htmlItem || !firstInline && marker.Length == 0 && oldPrefix == prefix && source.AsSpan(start).StartsWith(oldPrefix))
            {
                Copy(start, end);
                result.Append(after);
                return;
            }

            for (var line = start; line < end;)
            {
                var eol = Math.Min(end, doc.LineEnd(line));
                var content = StripPrefix(source, line, eol, oldPrefix);
                if (line == start && removed.Parent?.Syntax is QuoteBlock quote && doc.LineStart(quote.Span.Start) == start)
                {
                    content = AfterQuotePrefix(source, quote.Span.Start, eol, 1);
                }
                else if (line == start && removed.Parent?.Syntax is ListItemBlock entry && doc.LineStart(entry.Span.Start) == start)
                {
                    content = Math.Min(eol, entry.Span.Start + MarkdownBlockFormat.ContentWidth(entry, source));
                }

                if (line != start || !firstInline)
                {
                    result.Append(content == eol ? prefix.TrimEnd() : prefix);
                }

                if (marker.Length > 0 && content < eol)
                {
                    if (line == start)
                    {
                        result.Append(marker);
                        content = block.Syntax.Span.Start + oldMarkerLength;
                    }
                    else
                    {
                        var shift = marker.Length - oldMarkerLength;
                        if (shift > 0)
                        {
                            result.Append(' ', shift);
                        }

                        while (shift++ < 0 && content < eol && source[content] == ' ')
                        {
                            content++;
                        }
                    }
                }

                var next = eol == end ? end : eol + MarkdownCodeLine.BreakLength(source.AsSpan(eol));
                Copy(content, next);
                line = next;
            }

            result.Append(after);
        }

        bool TryCut(out int from, out int to, out string replacement)
        {
            from = start;
            to = end;
            replacement = "";
            if (htmlItem)
            {
                return true;
            }

            if (removed.Parent?.BodyTag is { } container && (start < container.OpenEnd || end > container.CloseStart))
            {
                return false;
            }

            var siblings = removed.Siblings;
            var i = removed.Index;
            if (i + 1 < siblings.Count && doc.LineStart(siblings[i + 1].From) is var next && Separator(end, next))
            {
                to = next;
            }
            else if (i > 0 && siblings[i - 1].To is var prev && Separator(prev, start))
            {
                from = prev;
            }
            else if (removed.Parent?.Syntax is QuoteBlock quote)
            {
                // Keep the opening marker, including the alert kind and any outer list marker.
                var opening = doc.LineStart(quote.Span.Start);
                if (opening == start)
                {
                    replacement = source[start..(quote.Span.Start + 1)];
                }
                else if (quote is AlertBlock && Separator(doc.LineEnd(opening), start))
                {
                    from = doc.LineEnd(opening);
                }
            }
            else if (removed.Parent?.Syntax is ListItemBlock entry && doc.LineStart(entry.Span.Start) == start)
            {
                from = Math.Min(end, entry.Span.Start + MarkdownBlockFormat.ContentWidth(entry, source));
            }
            else if (removed.Parent?.Syntax is ExtensionContainer owner
                     && doc.LineStart(owner.ClosingStart) is var closing
                     && Separator(end, closing))
            {
                to = closing;
            }
            else if (removed.Parent?.Syntax is Footnote
                     && removed.Parent.First < removed.First
                     && doc.LineEnd(doc.Parts[removed.Parent.First].To) is var label
                     && Separator(label, start))
            {
                from = label;
            }
            else if (removed.Parent?.BodyTag is { } body)
            {
                if (Separator(end, body.CloseStart))
                {
                    to = body.CloseStart;
                }
            }

            return from <= to;
        }

        bool Separator(int from, int to)
        {
            return from <= to && source.AsSpan(from, to - from).Trim(" \t\r\n>").IsEmpty;
        }
    }

    private static string BodyPrefix(CanvasBlock? parent)
    {
        for (var group = parent; group is not null; group = group.Parent)
        {
            var doc = group.Document;
            switch (group.Syntax)
            {
                case QuoteBlock quote:
                    return doc.ContinuationPrefix(quote, quote.Span.Start + 1) + " ";
                case ListItemBlock item:
                    return doc.ContinuationPrefix(item, item.Span.Start)
                           + new string(' ', MarkdownBlockFormat.ContentWidth(item, doc.Source));
                case Footnote:
                    return "    ";
            }
        }

        return "";
    }

    private static int StripPrefix(string source, int start, int end, string prefix)
    {
        if (source.AsSpan(start, end - start).StartsWith(prefix))
        {
            return start + prefix.Length;
        }

        // A blank quote line can omit its final space, and prose can continue lazily.
        var at = start;
        foreach (var c in prefix)
        {
            if (at == end)
            {
                break;
            }

            if (c == '>' && source[at] != '>')
            {
                break;
            }

            if (c != '>' && source[at] is not (' ' or '\t'))
            {
                continue;
            }

            at++;
        }

        return at;
    }
}
