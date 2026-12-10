// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;
using System.Text;
using Markdig.Extensions.Footnotes;
using Markdig.Helpers;
using Markdig.Syntax;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownEditor
{
    /// <summary>Inserts a numbered footnote and moves the caret into its definition.</summary>
    /// <returns>True if the reference and definition were inserted.</returns>
    public bool InsertFootnote()
    {
        if (this.IsReadOnly)
        {
            return false;
        }

        this.FlushInput();
        if (!this.Session.InsertFootnote())
        {
            return false;
        }

        this.FocusDocument();
        this.Reveal(this.Session.Selection.Active);
        return true;
    }

    private static FootnoteLink? FootnoteAt(CanvasParagraph part, int position, bool trailing)
    {
        var at = position - part.Start - (trailing ? 1 : 0);
        return part.Runs.FirstOrDefault(r => r.FootnoteLink is not null && r.Start <= at && at < r.Start + r.Text.Length)?.FootnoteLink;
    }

    private void GoToFootnote(Footnote note)
    {
        if (this.Session.Document.Parts.FirstOrDefault(p => p.Footnote == note) is not { } target)
        {
            return;
        }

        this.Session.Select(target.Start, target.Start);
        this.Reveal(target.Start);
    }
}

internal sealed partial class MarkdownCanvasDocument
{
    private void AddFootnote(Footnote note, CanvasBlock group, int depth)
    {
        var first = this.Parts.Count;
        var body = note.LabelSpan.End + 3;
        while (body < this.Source.Length && this.Source[body] is ' ' or '\t')
        {
            body++;
        }

        if (note.FirstOrDefault() is not ParagraphBlock { Span.IsEmpty: false })
        {
            this.Parts.Add(new(note.Span.Start, body) { Kind = CanvasParagraphKind.Footnote, Insertion = body, Depth = depth });
        }

        foreach (var child in note)
        {
            // Markdig may append a paragraph containing only generated return links.
            if (child.Span.IsEmpty)
            {
                continue;
            }

            if (child is ParagraphBlock paragraph)
            {
                var start = this.Parts.Count == first ? note.Span.Start : child.Span.Start;
                var bodyBlock = start == note.Span.Start ? null : new CanvasBlock(this, paragraph, group);
                var line = new CanvasParagraph(start, child.Span.End + 1)
                {
                    Kind = CanvasParagraphKind.Footnote, Insertion = child.Span.Start, Depth = depth
                };
                if (paragraph.Inline is { } inlines)
                {
                    this.Inlines(line, inlines, MarkdownStyle.Plain);
                }

                if (this.Editing)
                {
                    this.AddTrailingSpaces(line, this.LineEnd(line.To));
                }

                this.Parts.Add(line);
                bodyBlock?.Finish();
            }
            else
            {
                this.Visit(child, depth: depth + 1, parent: group);
            }
        }

        this.Parts[first].Marker = note.Order > 0 ? note.Order.ToString(CultureInfo.InvariantCulture) + "." : "[" + note.Label + "]";
        for (var i = first; i < this.Parts.Count; i++)
        {
            this.Parts[i].Footnote = note;
        }
    }
}

internal sealed partial class MarkdownCanvasSession
{
    internal bool CanInsertFootnote()
    {
        var part = this.Document.PartAt(this.Selection.End);
        var offset = this.Selection.End - part.Start;
        return this.CanAuthor(MarkdownFeatures.Footnotes) && this.AllowsFootnote(part, part.BreakSourceAt(offset));
    }

    private bool AllowsFootnote(CanvasParagraph part, int at)
    {
        return !part.IsHtml
               && part.Table?.IsFrontMatter != true
               && part.Kind is not (CanvasParagraphKind.Code or CanvasParagraphKind.Source or CanvasParagraphKind.Rule)
               && !part.Markup.Any(g => g.From < at && at < g.To && this.Document.Source[g.From] == (char)96);
    }

    internal bool InsertFootnote()
    {
        return this.ExecuteEdit(draft => draft.InsertFootnoteCore());
    }

    private void InsertFootnoteCore()
    {
        if (!this.CanInsertFootnote())
        {
            return;
        }

        var doc = this.Document;
        var part = doc.PartAt(this.Selection.End);
        var at = part.BreakSourceAt(this.Selection.End - part.Start);
        var number = 1;
        string reference;
        do
        {
            reference = "[^" + (number++).ToString(CultureInfo.InvariantCulture) + "]";
        } while (doc.Source.Contains(reference, StringComparison.Ordinal));

        var body = doc.Source.Insert(at, part.Length == 0 ? part.Prefix + reference + part.Suffix : reference);
        var gap = doc.Newline + doc.Newline;
        var separator = body.EndsWith(gap, StringComparison.Ordinal) ? "" :
            body.EndsWith(doc.Newline, StringComparison.Ordinal) ? doc.Newline : gap;
        var definition = reference + ": ";
        var next = this.Project(body + separator + definition);
        var target = NewDefinition(next);
        if (target is null)
        {
            // A trailing open fence or HTML block can consume an appended definition.
            next = this.Project(definition + gap + body);
            target = NewDefinition(next);
        }

        if (target is null)
        {
            return;
        }

        var caret = new CanvasSelection(target.Start, target.Start);
        this.Record(doc.Source, next.Source, this.Selection, caret, false, keepSelectAll: false);
        this.Document = next;
        this.Selection = caret;
        this._wholeDocument = false;
        this.Changed?.Invoke(this, EventArgs.Empty);

        CanvasParagraph? NewDefinition(MarkdownCanvasDocument document)
        {
            return document.Parts.FirstOrDefault(p => p.Footnote is { Order: > 0 } note && note.Label == reference[1..^1]);
        }
    }

    private static string AcceptFootnoteReferences(string source, int from, ref int caret)
    {
        var start = from;
        while (start > 0 && source[start - 1] is not ('\r' or '\n'))
        {
            start--;
        }

        var scan = start;
        while (scan < caret)
        {
            var open = source.IndexOf(@"\[^", scan, caret - scan, StringComparison.Ordinal);
            if (open < 0)
            {
                break;
            }

            scan = open + 3;
            if (open > 0 && source[open - 1] == '\\')
            {
                continue;
            }

            var end = source.AsSpan(scan, caret - scan).IndexOfAny("[]\r\n");
            if (end < 0)
            {
                break;
            }

            var close = scan + end;
            if (close <= scan || close < from || source[close] != ']' || source[close - 1] != '\\')
            {
                continue;
            }

            var token = new StringBuilder("[^");
            for (var i = scan; i < close - 1; i++)
            {
                if (source[i] == '\\' && i + 1 < close - 1)
                {
                    i++;
                }

                token.Append(source[i]);
            }

            var candidate = token.Append(']').ToString();
            var slice = new StringSlice(candidate);
            if (!LinkHelper.TryParseLabel(ref slice, false, out var label, out _) || !slice.IsEmpty || label.Length < 2)
            {
                continue;
            }

            var consumed = close + 1 - open;
            source = source.Remove(open, consumed).Insert(open, candidate);
            caret -= consumed - candidate.Length;
            from = open + candidate.Length;
            scan = from;
        }

        return source;
    }
}
