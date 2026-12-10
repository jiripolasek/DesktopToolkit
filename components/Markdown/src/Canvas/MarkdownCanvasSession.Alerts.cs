// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Text.RegularExpressions;
using Markdig.Extensions.Alerts;
using Markdig.Syntax;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasSession
{
    internal bool CanSetAlertKind(CanvasParagraph part, CanvasBlock? owner = null)
    {
        if (!this.CanAuthor(MarkdownFeatures.Alerts))
        {
            return false;
        }

        if ((owner ?? part.Quote) is { } quote)
        {
            return quote.Document == this.Document && quote.Parent is null;
        }

        return part is { Kind: CanvasParagraphKind.Paragraph, IsHtml: false, Table: null }
               && part.Block is null or { Parent: null, Syntax: ParagraphBlock };
    }

    internal bool SetAlertKind(CanvasParagraph part, MarkdownAlertKind? kind, CanvasBlock? owner = null)
    {
        return this.Execute(draft => draft.SetAlertKindCore(part, kind, owner));
    }

    private bool SetAlertKindCore(CanvasParagraph part, MarkdownAlertKind? kind, CanvasBlock? owner)
    {
        var doc = this.Document;
        var quote = owner ?? part.Quote;
        if (quote is not null && quote.Document != doc)
        {
            return false;
        }

        if (kind is null ? quote is not { Parent: null, Syntax: AlertBlock } : !this.CanSetAlertKind(part, owner))
        {
            return false;
        }

        var source = doc.Source;
        var token = kind?.ToString().ToUpperInvariant();
        int from, to;
        string replacement;
        if (quote?.Syntax is AlertBlock alert)
        {
            var current = alert.Kind.ToString();
            if (token is not null && token.Equals(current, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            // Markdig can store Kind in a separate buffer. The paragraph span addresses the original marker.
            var marker = "[!" + current + "]";
            var header = alert.OfType<ParagraphBlock>().FirstOrDefault(p =>
                source.AsSpan(p.Span.Start, doc.LineEnd(p.Span.Start) - p.Span.Start).TrimEnd().SequenceEqual(marker));
            if (header is null)
            {
                return false;
            }

            var start = header.Span.Start;
            if (token is not null)
            {
                from = start + 2;
                to = from + current.Length;
                replacement = token;
            }
            else
            {
                var end = doc.LineEnd(start);
                if (end < quote.To)
                {
                    from = doc.LineStart(start);
                    to = end + (source.AsSpan(end).StartsWith("\r\n") ? 2 : 1);
                    var nextLine = source.AsSpan(to, doc.LineEnd(to) - to).TrimStart();
                    replacement = nextLine.StartsWith(">") ? "" : source[from..start];
                }
                else
                {
                    from = start;
                    to = start + marker.Length;
                    replacement = "";
                }
            }
        }
        else
        {
            if (token is null)
            {
                return false;
            }

            from = quote?.From ?? part.Block?.From ?? part.From;
            var end = doc.LineEnd(from);
            var newline = end == source.Length ? doc.Newline : source.AsSpan(end).StartsWith("\r\n") ? "\r\n" : source[end].ToString();
            if (quote is not null)
            {
                to = from;
                replacement = source[from..(quote.Syntax.Span.Start + 1)] + " [!" + token + "]" + newline;
            }
            else
            {
                to = part.Block?.To ?? part.To;
                var body = Regex.Replace(source[from..to], @"\r\n?|\n", "$0> ");
                replacement = part.Prefix + "> [!" + token + "]" + newline + "> " + body + part.Suffix;
                if (part.Block is { } paragraph
                    && paragraph.Index + 1 < paragraph.Siblings.Count
                    && paragraph.Siblings[paragraph.Index + 1] is { Syntax: QuoteBlock } nextQuote
                    && source.AsSpan(to, nextQuote.From - to).SequenceEqual(newline))
                {
                    replacement += newline;
                }
            }
        }

        var next = this.Project(string.Concat(source.AsSpan(0, from), replacement, source.AsSpan(to)));
        if (next.Text != doc.Text)
        {
            return false;
        }

        this.Record(source, next.Source, this.Selection, this.Selection, false);
        this.Document = next;
        this.Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }
}
