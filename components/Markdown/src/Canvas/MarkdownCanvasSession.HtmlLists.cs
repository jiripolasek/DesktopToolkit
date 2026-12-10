// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasSession
{
    private (int From, int To)? HtmlListJoin(CanvasParagraph left, CanvasParagraph right)
    {
        if (left.Table?.Syntax is not null && !this.CanAuthor(MarkdownPipeCellBlocks.Features))
        {
            return null;
        }

        if (left.HtmlItem is not { HtmlTag: { } a } first || right.HtmlItem is not { HtmlTag: { } b } second)
        {
            return null;
        }

        var source = this.Document.Source;
        var before = left.HtmlItemContainers;
        var after = right.HtmlItemContainers;
        if (first == second)
        {
            if (before.Count > 0
                && after.Count == before.Count
                && before[^1].Name == "p"
                && after[^1].Name == "p"
                && before[^1].To <= after[^1].From
                && before.SkipLast(1).SequenceEqual(after.SkipLast(1))
                && source.AsSpan(before[^1].To, after[^1].From - before[^1].To).Trim().IsEmpty)
            {
                return (before[^1].CloseStart, after[^1].OpenEnd);
            }

            return null;
        }

        if (first.Parent != second.Parent
            || second.Index != first.Index + 1
            || left != this.Document.Parts[first.Last]
            || right != this.Document.Parts[second.First])
        {
            return null;
        }

        var from = a.CloseStart;
        var to = b.OpenEnd;
        for (var i = 0; i < Math.Min(before.Count, after.Count); i++)
        {
            if (before[i].Name != after[i].Name
                || before[i].To > from
                || after[i].From < to
                || !source.AsSpan(before[i].To, from - before[i].To).Trim().IsEmpty
                || !source.AsSpan(to, after[i].From - to).Trim().IsEmpty)
            {
                break;
            }

            from = before[i].CloseStart;
            to = after[i].OpenEnd;
        }

        return (from, to);
    }

    private bool ContinueHtmlItem(CanvasParagraph part)
    {
        var doc = this.Document;
        var item = part.HtmlItem!;
        var tag = item.HtmlTag!;
        var local = this.Selection.Active - part.Start;
        if (part.Length == 0 && item.Index == item.Siblings.Count - 1 && this.ExitEmptyHtmlItem(part))
        {
            return true;
        }

        var gap = this.ItemSeparator(item);
        if (local == 0 && part.Length != 0 && part == doc.Parts[item.First])
        {
            var blank = "<li></li>" + gap;
            this.Splice(tag.From, tag.From, blank, caretSource: part.SourceAt(0) + blank.Length);
        }
        else if (local == part.Length
                 && part == doc.Parts[doc.Parts.FindLastIndex(item.Last, item.Last - item.First + 1, p => p.HtmlItem == item)])
        {
            var open = gap + "<li>";
            this.Splice(tag.To, tag.To, open + "</li>", caretSource: tag.To + open.Length);
        }
        else
        {
            var close = string.Concat(part.HtmlItemContainers.Reverse().Select(t => "</" + t.Name + ">"));
            var open = string.Concat(part.HtmlItemContainers.Select(t => "<" + t.Name + ">"));
            var boundary = part.IsHtml ? "" : doc.Newline + doc.Newline;
            this.SplitInline(part, boundary + close + "</li>" + gap + "<li>" + open + boundary, true);
        }

        return true;
    }

    private bool ExitEmptyHtmlItem(CanvasParagraph part)
    {
        var item = part.HtmlItem;
        if (part.Length != 0 || item is not null && item.First != item.Last)
        {
            return false;
        }

        var doc = this.Document;
        var list = item?.Parent ?? part.Block!;
        var tag = list.HtmlTag!;
        if (list.Parent?.HtmlTag?.Name == "li")
        {
            if (item is not null)
            {
                return this.IndentHtmlItems(part, true);
            }

            this.Splice(tag.From, tag.To, "");
            return true;
        }

        if (item is not null && item.Index < item.Siblings.Count - 1)
        {
            this.Splice(
                item.From, item.To, "", caretSource: doc.Parts[item.Siblings[item.Index + 1].First].SourceAt(0) - (item.To - item.From));
            return true;
        }

        var sole = item is null || item.Siblings.Count == 1;
        var from = sole ? tag.From : item!.From;
        var tail = doc.Source[(item?.To ?? tag.OpenEnd)..tag.CloseStart];
        var before = sole
            ? doc.Source[tag.OpenEnd..(item?.From ?? tag.OpenEnd)] + tail
            : tail + (tag.CloseStart == tag.To ? "</" + tag.Name + ">" : doc.Source[tag.CloseStart..tag.To]);
        if (sole && from == 0 && tag.To == doc.Source.Length && string.IsNullOrWhiteSpace(before))
        {
            this.Splice(0, tag.To, "");
        }
        else
        {
            this.Splice(from, tag.To, before + "<p></p>", caretSource: from + before.Length + 3);
        }

        return true;
    }

    private string ItemSeparator(CanvasBlock item)
    {
        var source = this.Document.Source;
        var siblings = item.Siblings;
        var from = item.Index > 0 ? siblings[item.Index - 1].To : item.Parent!.HtmlTag!.OpenEnd;
        var whitespace = source.AsSpan(from, item.From - from);
        if (whitespace.Trim().IsEmpty && whitespace.Length > 0)
        {
            return whitespace.ToString();
        }

        if (item.Index + 1 == siblings.Count)
        {
            return "";
        }

        whitespace = source.AsSpan(item.To, siblings[item.Index + 1].From - item.To);
        return whitespace.Trim().IsEmpty ? whitespace.ToString() : "";
    }

    private bool IndentHtmlItems(CanvasParagraph part, bool outdent)
    {
        var doc = this.Document;
        var source = doc.Source;
        var first = part.HtmlItem!;
        var list = first.Parent!;
        var tag = list.HtmlTag!;
        var last = first;
        if (!this.Selection.Empty)
        {
            var end = doc.PartAt(this.Selection.End - 1).Block;
            while (end is not null && end.Parent != list)
            {
                end = end.Parent;
            }

            if (end?.HtmlTag?.Name != "li" || end.Index < first.Index)
            {
                return true;
            }

            last = end;
        }

        string changed;
        int movedStart;
        if (outdent)
        {
            if (list.Parent is not { HtmlTag: { Name: "li" } ownerTag } owner)
            {
                return true;
            }

            var hasPrevious = first.Index > 0;
            var hasFollowing = last.Index + 1 < list.Children.Count;
            var previousEnd = hasPrevious ? first.Siblings[first.Index - 1].To : tag.OpenEnd;
            var lead = source[previousEnd..first.From];
            var tail = source[last.To..tag.CloseStart];
            var opening = source[tag.From..tag.OpenEnd];
            var closing = tag.CloseStart == tag.To ? "</" + tag.Name + ">" : source[tag.CloseStart..tag.To];
            var retained = hasPrevious ? source[tag.From..previousEnd] + (hasFollowing ? "" : tail) + closing : "";
            var children = hasFollowing
                ? MarkdownHtmlList.ContinuationOpening(opening, tag.Name, last.Siblings[last.Index + 1].HtmlOrdinal, hasPrevious)
                  + tail
                  + closing
                : "";
            var parentClose = source[tag.To..ownerTag.CloseStart]
                              + (ownerTag.CloseStart == ownerTag.To ? "</li>" : source[ownerTag.CloseStart..ownerTag.To]);
            var prefix = source[..tag.From] + retained + parentClose + lead;
            var lastTag = last.HtmlTag!;
            changed = prefix
                      + source[first.From..lastTag.CloseStart]
                      + children
                      + source[lastTag.CloseStart..last.To]
                      + (!hasPrevious && !hasFollowing ? tail : "")
                      + source[owner.To..];
            movedStart = prefix.Length;
        }
        else
        {
            if (first.Index == 0)
            {
                return true;
            }

            var previous = first.Siblings[first.Index - 1];
            if (previous.HtmlTag is not { Name: "li" } previousTag)
            {
                return true;
            }

            var existing = previous.Children.LastOrDefault()?.HtmlTag;
            if (existing?.Name != tag.Name || !source.AsSpan(existing.To, previousTag.CloseStart - existing.To).Trim().IsEmpty)
            {
                existing = null;
            }

            var at = existing?.CloseStart ?? previousTag.CloseStart;
            var prefix = source[..at] + (existing is null ? "<" + tag.Name + ">" : "") + source[previous.To..first.From];
            changed = prefix
                      + source[first.From..last.To]
                      + (existing is null ? "</" + tag.Name + ">" : "")
                      + source[at..previous.To]
                      + source[last.To..];
            movedStart = prefix.Length;
        }

        var next = this.Project(changed);
        var moved = next.Parts.FirstOrDefault(p => p.HtmlItem?.From == movedStart);
        if (moved is null || moved.Depth != part.Depth + (outdent ? -1 : 1))
        {
            return true;
        }

        var delta = moved.Start - doc.Parts[first.First].Start;
        var selection = new CanvasSelection(next.Snap(this.Selection.Anchor + delta), next.Snap(this.Selection.Active + delta));
        this.Record(source, changed, this.Selection, selection, false, keepSelectAll: false);
        this.Document = next;
        this.Selection = selection;
        this._wholeDocument = false;
        this.Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }
}
