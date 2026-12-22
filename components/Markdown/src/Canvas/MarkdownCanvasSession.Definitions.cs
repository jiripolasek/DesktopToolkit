// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasSession
{
    private string EmptyDefinition =>
        this.CanAuthor(MarkdownFeatures.Html) ? CanvasDefinitionField.EmptyInline : CanvasDefinitionField.EmptyLink;

    private string InlineBreak => this.CanAuthor(MarkdownFeatures.Html) ? "<br />" : " ";

    internal bool InsertDefinitionList()
    {
        return this.ExecuteEdit(draft => draft.InsertDefinitionListCore());
    }

    private void InsertDefinitionListCore()
    {
        if (!this.CanAuthor(MarkdownFeatures.DefinitionLists) && !this.CanAuthor(MarkdownFeatures.Html))
        {
            return;
        }

        var doc = this.Document;
        var part = doc.PartAt(this.Selection.Active);
        var convert = part.Block?.Parent is null
                      && part.Table is null
                      && !part.IsHtml
                      && part.Kind is CanvasParagraphKind.Paragraph or CanvasParagraphKind.Heading;
        var root = part.Block;
        while (root?.Parent is { } parent)
        {
            root = parent;
        }

        var from = convert ? part.From : root?.To ?? part.To;
        var to = convert ? part.To : from;
        var body = "";
        if (convert && part.Length > 0)
        {
            var (start, end) = InlineBounds(part);
            body = doc.Source[start..end];
        }

        var lead = convert ? part.Prefix : doc.Newline + doc.Newline;
        string text;
        int caret;
        if (this.CanAuthor(MarkdownFeatures.DefinitionLists))
        {
            text = lead + (body.Length == 0 ? this.EmptyDefinition : body.ReplaceLineEndings(this.InlineBreak)) + doc.Newline + ":   ";
            caret = body.Length == 0 ? lead.Length : text.Length;
        }
        else
        {
            var html = body.Length == 0
                ? ""
                : MarkdownSyntax.HtmlFragment(
                    body + doc.Snapshot.ReferenceDefinitions, doc.Snapshot.ReadFeatures, doc.Snapshot.EmojiProvider,
                    math: doc.Snapshot.Registry?.MathRenderer is not null);
            if (html.StartsWith("<p>", StringComparison.Ordinal) && html.EndsWith("</p>", StringComparison.Ordinal))
            {
                html = html[3..^4];
            }

            text = lead + "<dl><dt>" + html + "</dt><dd></dd></dl>";
            caret = lead.Length + (body.Length == 0 ? "<dl><dt>".Length : "<dl><dt></dt><dd>".Length + html.Length);
        }

        if (convert)
        {
            text += part.Suffix;
        }

        if (!doc.Source.AsSpan(to).IsWhiteSpace() && !(convert && part.Suffix.Length > 0))
        {
            text += doc.MissingBlockSeparator(to, before: false);
        }

        this.Splice(from, to, text, caretSource: from + caret);
    }

    private static (int From, int To) InlineBounds(CanvasParagraph part)
    {
        var from = part.SourceAt(0);
        var to = part.SourceAt(part.Length, true);
        foreach (var group in part.Markup)
        {
            from = Math.Min(from, group.From);
            to = Math.Max(to, group.To);
        }

        return (from, to);
    }

    internal void AddDefinitionField(CanvasDefinitionField field, bool term)
    {
        this.Execute(draft => draft.AddDefinitionFieldCore(field, term));
    }

    private void AddDefinitionFieldCore(CanvasDefinitionField field, bool term)
    {
        var doc = this.Document;
        var fields = field.Entry.DefinitionFields!;
        var previous = term ? fields.LastOrDefault(f => f.Term) : fields[^1];
        var from = previous?.To ?? fields[0].From;
        if (field.Html)
        {
            var tag = term ? "dt" : "dd";
            var lead = field.Tag is null ? "<dt></dt>" : "";
            var tail = field.Tag is null && term ? "<dd></dd>" : "";
            var open = lead + "<" + tag + ">";
            this.Splice(from, from, open + "</" + tag + ">" + tail, caretSource: from + open.Length);
        }
        else
        {
            var next = doc.Newline + DefinitionPrefix(field);
            var fieldSource = term ? this.EmptyDefinition : ":   ";
            this.Splice(from, from, next + fieldSource, caretSource: from + next.Length + (term ? 0 : fieldSource.Length));
        }
    }

    private static string DefinitionPrefix(CanvasDefinitionField field)
    {
        var document = field.Entry.Document;
        var marker = field.Entry.DefinitionFields!.First(f => !f.Term).From;
        return document.Source[document.LineStart(marker)..marker];
    }

    private static string DefinitionParagraphBreak(CanvasDefinitionField field, string newline)
    {
        if (field.Html)
        {
            return newline + newline;
        }

        var prefix = DefinitionPrefix(field);
        return newline + prefix.TrimEnd() + newline + prefix + "    ";
    }

    private void BreakDefinition(CanvasParagraph part, bool hard)
    {
        var doc = this.Document;
        var field = part.Definition!;
        if (hard)
        {
            var lineBreak = part.IsHtml || this.CanAuthor(MarkdownFeatures.Html)
                ? "<br />"
                : "  " + doc.Newline + DefinitionPrefix(field) + "    ";
            var empty = CanvasDefinitionField.EmptyLength(doc.Source.AsSpan(part.Insertion));
            if (!part.IsHtml && part.Length == 0 && empty > 0)
            {
                this.Splice(part.Insertion, part.Insertion + empty, lineBreak);
            }
            else
            {
                this.SplitInline(part, lineBreak, false);
            }

            return;
        }

        if (field.Term)
        {
            if (part.Length == 0 && this.LeaveEmptyDefinition(part))
            {
                return;
            }

            var description = field.Entry.DefinitionFields!.FirstOrDefault(f => !f.Term);
            if (description is null)
            {
                this.AddDefinitionField(field, false);
            }
            else
            {
                var at = doc.Parts.First(p => p.Definition == description).Start;
                this.Select(at, at);
            }

            return;
        }

        if (part.Length == 0 && part == doc.Parts[field.Entry.Last])
        {
            this.NextDefinitionEntry(part);
            return;
        }

        var local = this.Selection.Active - part.Start;
        if (field.Html && part.IsHtml)
        {
            var wrapper = part.HtmlItemContainers.LastOrDefault();
            this.SplitInline(part, "</p><p>", true, wrapper?.Name == "p" ? null : InlineBounds(part));
        }
        else
        {
            var separator = DefinitionParagraphBreak(field, doc.Newline);
            if (!field.Html && local == 0 && part.Length > 0)
            {
                separator = this.EmptyDefinition + separator;
            }

            this.SplitInline(part, separator, true, emptyRight: local == part.Length ? this.EmptyDefinition : "");
        }
    }

    private void NextDefinitionEntry(CanvasParagraph part)
    {
        var doc = this.Document;
        var field = part.Definition!;
        var entry = field.Entry;
        var from = entry.To;
        var to = from;
        var index = doc.Parts.IndexOf(part);
        if (index > entry.First && doc.Parts[index - 1].Definition == field)
        {
            var empty = CanvasDefinitionField.EmptyLength(doc.Source.AsSpan(part.Insertion));
            if (part.IsHtml && part.HtmlItemContainers.LastOrDefault() is { Name: "p" } paragraph)
            {
                from = paragraph.From;
                to = paragraph.To;
            }
            else if (!part.IsHtml && empty > 0)
            {
                from = doc.LineEnd(doc.Parts[index - 1].BreakSourceAt(doc.Parts[index - 1].Length));
                to = part.Insertion + empty;
            }
        }

        var keep = doc.Source[to..entry.To];
        string before;
        string after;
        if (field.Html)
        {
            var wrapper = entry.HtmlTag;
            var open = wrapper is null
                ? ""
                : MarkdownHtmlList.ContinuationOpening(doc.Source[wrapper.From..wrapper.OpenEnd], "div", null, true);
            before = keep + open + "<dt>";
            after = "</dt><dd></dd>" + (wrapper is null ? "" : "</div>");
        }
        else
        {
            var prefix = DefinitionPrefix(field);
            before = keep + doc.Newline + prefix.TrimEnd() + doc.Newline + prefix;
            after = this.EmptyDefinition + doc.Newline + prefix + ":   ";
        }

        this.Splice(from, entry.To, before + after, caretSource: from + before.Length);
    }

    private bool LeaveEmptyDefinition(CanvasParagraph part)
    {
        var doc = this.Document;
        var field = part.Definition!;
        var entry = field.Entry;
        if (doc.Parts.Skip(entry.First).Take(entry.Last - entry.First + 1).Any(p => p.Length > 0)
            || entry.DefinitionFields!.Count(f => f.Term) > 1)
        {
            return false;
        }

        var list = entry.Parent!;
        var only = list.Children.Count == 1;
        var previous = entry.Index > 0 ? entry.Siblings[entry.Index - 1] : null;
        var next = entry.Index + 1 < entry.Siblings.Count ? entry.Siblings[entry.Index + 1] : null;
        if (field.Html && next is not null)
        {
            var tag = list.HtmlTag!;
            var opening = doc.Source[tag.From..tag.OpenEnd];
            var left = previous is null ? "" : "</dl>";
            var right = previous is null
                ? doc.Source[tag.From..entry.From]
                : MarkdownHtmlList.ContinuationOpening(opening, "dl", null, true);
            var start = previous is null ? tag.From : entry.From;
            if (list.Parent is null)
            {
                this.SpliceBlankParagraph(start, entry.To, left, right);
                return true;
            }

            this.Splice(start, entry.To, left + "<p></p>" + right, caretSource: start + left.Length + 3);
            return true;
        }

        var prefix = field.Html ? "" : DefinitionPrefix(field);
        var gap = doc.Newline + prefix.TrimEnd() + doc.Newline + prefix;
        if (!field.Html && (next is not null || prefix.Length > 0 && list.Parent is not null))
        {
            var start = previous?.To ?? entry.From;
            var lead = previous is null ? "" : gap;
            var blank = this.CanAuthor(MarkdownFeatures.Html) ? "<p></p>" : "";
            this.Splice(
                start, next?.From ?? entry.To, lead + blank + (next is null ? "" : gap),
                caretSource: start + lead.Length + (blank.Length == 0 ? 0 : 3));
            return true;
        }

        var from = only ? list.From : entry.From;
        var to = only ? list.To : entry.To;
        if (!field.Html && previous is not null && doc.Source.AsSpan(previous.To, from - previous.To).Trim().IsEmpty)
        {
            from = previous.To;
        }

        var keep = doc.Source[to..list.To];
        if (field.Html && list.Parent is null)
        {
            this.SpliceBlankParagraph(from, list.To, keep, "");
        }
        else if (field.Html && !(only && from == 0 && to == doc.Source.Length))
        {
            this.Splice(from, list.To, keep + "<p></p>", caretSource: from + keep.Length + 3);
        }
        else
        {
            var separator = only ? "" : doc.Newline + doc.Newline;
            this.Splice(from, list.To, keep + separator, caretSource: from + keep.Length + separator.Length);
        }

        return true;
    }

    private (int From, int To)? DefinitionJoin(CanvasParagraph left, CanvasParagraph right)
    {
        if (left.Definition is null
            || left.Definition != right.Definition
            || left.Kind != CanvasParagraphKind.DefinitionDescription
            || right.Kind != left.Kind)
        {
            return null;
        }

        if (left.IsHtml
            && right.IsHtml
            && left.HtmlItemContainers.LastOrDefault() is { Name: "p" } a
            && right.HtmlItemContainers.LastOrDefault() is { Name: "p" } b
            && a.To <= b.From
            && this.Document.Source.AsSpan(a.To, b.From - a.To).Trim().IsEmpty)
        {
            return (a.CloseStart, b.OpenEnd);
        }

        if (left.IsHtml || right.IsHtml)
        {
            return null;
        }

        var source = this.Document.Source;
        var emptyLeft = left.Length == 0 ? CanvasDefinitionField.EmptyLength(source.AsSpan(left.Insertion)) : 0;
        var emptyRight = right.Length == 0 ? CanvasDefinitionField.EmptyLength(source.AsSpan(right.Insertion)) : 0;
        var from = emptyLeft > 0 ? left.Insertion + emptyLeft : left.BreakSourceAt(left.Length);
        var to = emptyRight > 0 ? right.Insertion : right.BreakSourceAt(0);
        if (from > to)
        {
            return null;
        }

        var gap = source.AsSpan(from, to - from);
        if (!gap.Trim().IsEmpty && !gap.SequenceEqual(DefinitionParagraphBreak(left.Definition, this.Document.Newline)))
        {
            return null;
        }

        return (emptyLeft > 0 ? left.Insertion : from, to + emptyRight);
    }
}
