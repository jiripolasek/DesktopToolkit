// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Net;
using System.Text;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasSession
{
    private CanvasMarkup? EnclosingLink(CanvasParagraph part)
    {
        var left = this.Selection.Start - part.Start;
        var right = this.Selection.End - part.Start;
        foreach (var g in part.Markup)
        {
            if (g.Address is not null
                && g.OpenEnd > g.From
                && g.CloseStart >= g.OpenEnd
                && g.To > g.CloseStart
                && g.Start <= left
                && right <= g.End
                && (g.Start < left || right < g.End)
                && (this.Document.Source[g.From] == '['
                    || MarkdownInlineHtml.Name(this.Document.Source.AsSpan(g.From, g.OpenEnd - g.From)) == "a"))
            {
                return g;
            }
        }

        return null;
    }

    internal bool PasteBrowserMarkup(string markup, bool containsLink, string? plainText = null)
    {
        return this.ExecuteEdit(draft => draft.PasteBrowserMarkupCore(markup, containsLink), plainText);
    }

    private void PasteBrowserMarkupCore(string markup, bool containsLink)
    {
        var doc = this.Document;
        var part = doc.PartAt(this.Selection.Start);
        if (part.Table?.Syntax is not null
            && this.CanAuthor(MarkdownPipeCellBlocks.Features)
            && part.Cell == doc.PartAt(this.Selection.End).Cell
            && MarkdownPipeCellBlocks.BrowserBlocks(
                markup, this.AuthoringFeatures, doc.Snapshot.EmojiProvider, doc.Snapshot.Registry?.MathRenderer is not null) is { } blocks)
        {
            this._typingFormat = null;
            this.ReplaceSelection(markup, true, false, true, 0, pipeCellHtml: blocks);
            return;
        }

        if (!containsLink || this.EnclosingLink(part) is not { } link)
        {
            this._typingFormat = null;
            this.ReplaceSelection(markup, true, false, true, 0, browserMarkup: true);
            return;
        }

        // Split the original link so each surviving part retains its own destination.
        var left = this.Selection.Start - part.Start;
        var right = this.Selection.End - part.Start;
        var first = part.BreakSourceAt(left);
        var last = part.BreakSourceAt(right);
        var groups = part.Markup.Where(g => g.From >= link.From && g.To <= link.To);
        var begin = SplitFormattingAt(doc.Source, first, groups.Where(g => g.Start < left && left < g.End));
        var end = SplitFormattingAt(doc.Source, last, groups.Where(g => g.Start < right && right < g.End));
        var from = left == link.Start ? link.From : begin.Left;
        var to = right == link.End ? link.To : end.Right;
        var prefix = left == link.Start ? "" : begin.Closing + doc.Source[begin.Left..first];
        var suffix = right == link.End ? "" : doc.Source[last..end.Right] + end.Opening;
        var value = this.Encode(markup, true, part, doc.Newline);
        this.Splice(from, to, prefix + value + suffix, caretSource: from + prefix.Length + value.Length);
    }

    private bool TryPasteLink(CanvasParagraph part, string address, Func<string, bool>? shouldLink)
    {
        var selected = this.Selection;
        if (selected.End > part.End
            || !AcceptsFormatting(part)
            || part.UsesHtmlInlines && !this.CanAuthor(MarkdownFeatures.Html)
            || address.Length == 0
            || address.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)))
        {
            return false;
        }

        var left = selected.Start - part.Start;
        var right = selected.End - part.Start;
        if (part.Text.AsSpan(left, right - left).IsWhiteSpace()
            || part.Runs.Any(r =>
                r.Start < right && r.Start + r.Text.Length > left && (r.Image is not null || r.FootnoteLink is not null || r.Text == "\n")))
        {
            return false;
        }

        var doc = this.Document;
        bool link;
        try
        {
            link = shouldLink?.Invoke(address)
                   ?? (Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" && uri.Host.Length > 0);
        }
        catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
        {
            this.Recovery.Report(MarkdownFailureStage.Host, "ShouldLinkOnPaste", MarkdownRecovery.Skipped, error);
            link = false;
        }

        if (doc != this.Document || selected != this.Selection)
        {
            return true;
        }

        if (!link)
        {
            return false;
        }

        var groups = part.Markup.Where(g => g.Start < right && g.End > left).ToArray();
        if (groups.FirstOrDefault(g => g.Address is not null) is { Address: not null } existing)
        {
            if (existing.Start != left || existing.End != right)
            {
                return false;
            }

            if (existing.Address == address)
            {
                return true;
            }

            if (existing.OpenEnd > existing.From
                && MarkdownInlineHtml.Name(doc.Source.AsSpan(existing.From, existing.OpenEnd - existing.From)) == "a")
            {
                var tag = doc.Source[existing.From..existing.OpenEnd];
                var updated = MarkdownHtmlAttributes.Update(tag, false, ("href", existing.Address, address, true));
                this.Splice(existing.From, existing.OpenEnd, updated, caretSource: existing.CloseStart + updated.Length - tag.Length);
            }
            else
            {
                var target = MarkdownElementEdit.ForCanvas(MarkdownElementKind.Link, this);
                this.ApplyElement(target, target.LinkMarkup(false, target.Label, address, target.Title));
            }

            return true;
        }

        var from = part.SourceAt(left);
        var to = part.SourceAt(right, true);
        foreach (var group in groups.Where(g => left <= g.Start && g.End <= right))
        {
            from = Math.Min(from, group.From);
            to = Math.Max(to, group.To);
        }

        var begin = SplitFormattingAt(doc.Source, from, groups.Where(g => g.Start < left && g.End < right));
        var end = SplitFormattingAt(doc.Source, to, groups.Where(g => g.Start > left && g.End > right));
        if (begin.Right > end.Left)
        {
            return false;
        }

        var opening = part.UsesHtmlInlines ? "<a href=\"" + WebUtility.HtmlEncode(address) + "\">" : "[";
        var closing = part.UsesHtmlInlines ? "</a>" : MarkdownElementEdit.LinkClosing(address, "");
        if (part.Table?.Syntax is not null)
        {
            closing = MarkdownTable.EscapePipes(closing);
        }

        var label = new StringBuilder(doc.Source[begin.Right..end.Left]);
        if (!part.UsesHtmlInlines && part.Text.AsSpan(left, right - left).IndexOfAny('[', ']') >= 0)
        {
            foreach (var run in part.Runs.AsEnumerable().Reverse())
            {
                if (run.Style.HasFlag(MarkdownStyle.Code) || run.To - run.From != run.Text.Length)
                {
                    continue;
                }

                for (var i = Math.Min(right - run.Start, run.Text.Length) - 1; i >= Math.Max(0, left - run.Start); i--)
                {
                    if (run.Text[i] is '[' or ']')
                    {
                        label.Insert(run.From + i - begin.Right, '\\');
                    }
                }
            }
        }

        var next = this.Project(
            doc.Source[..begin.Left]
            + begin.Closing
            + doc.Source[begin.Left..from]
            + opening
            + doc.Source[from..begin.Right]
            + begin.Opening
            + label
            + end.Closing
            + doc.Source[end.Left..to]
            + closing
            + doc.Source[to..end.Right]
            + end.Opening
            + doc.Source[end.Right..]);
        var linked = next.PartAt(selected.Start);
        if (next.Text != doc.Text || !linked.Markup.Any(g => g.Address == address && g.Start == left && g.End == right))
        {
            return false;
        }

        var caret = new CanvasSelection(selected.End, selected.End);
        this.CommitEdit(next, caret);
        return true;
    }
}
