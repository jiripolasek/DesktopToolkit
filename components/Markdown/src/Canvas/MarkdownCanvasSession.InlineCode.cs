// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasSession
{
    private static string WriteCode(string text, CanvasParagraph? part = null)
    {
        if (text.Length == 0)
        {
            return "";
        }

        if (part?.UsesHtmlInlines == true)
        {
            return "<code>" + MarkdownInlineHtml.EncodeText(text) + "</code>";
        }

        return MarkdownLiteral.CodeSpan(text, part?.Table is not null);
    }

    private string CodeToProse(string text, CanvasParagraph part)
    {
        var plain = this.Encode(text, false, part, this.Document.Newline, literalPaste: true);
        if (part.UsesHtmlInlines)
        {
            return plain;
        }

        if (plain.Length > 0 && plain[0] is '#' or '+' or '-' or '=')
        {
            return "\\" + plain;
        }

        var i = 0;
        while (i < plain.Length && char.IsAsciiDigit(plain[i]))
        {
            i++;
        }

        return i > 0 && i < plain.Length && plain[i] is ('.' or ')') ? plain.Insert(i, "\\") : plain;
    }

    private void AddCodeSpans(CanvasParagraph part, int left, int right, List<(int From, int To, string Text, bool Opening)> edits)
    {
        var groups = part.Markup.Where(g => g.IsCodeSpan && g.End >= left && g.Start <= right).ToDictionary(g => g.Start);
        (int From, int To, int Start, int End, bool Changed)? pending = null;
        foreach (var run in part.Runs)
        {
            if (groups.TryGetValue(run.Start, out var code))
            {
                Include(code.From, code.To, code.Start, code.End, false);
                continue;
            }

            var start = Math.Max(left, run.Start);
            var end = Math.Min(right, run.Start + run.Text.Length);
            if (start >= end
                || run.Image is not null
                || run.Token is not null
                || run.FootnoteLink is not null
                || run.Style.HasFlag(MarkdownStyle.Code)
                || run.Text is "\n"
                || run.Text == " " && this.Document.Source.AsSpan(run.From, run.To - run.From).ContainsAny('\r', '\n'))
            {
                continue;
            }

            Include(CanvasParagraph.SourceAt(run, start - run.Start), CanvasParagraph.SourceAt(run, end - run.Start), start, end, true);
        }

        Flush();

        void Include(int from, int to, int start, int end, bool changed)
        {
            if (pending is { } previous && previous.To == from && previous.End == start)
            {
                pending = (previous.From, to, previous.Start, end, previous.Changed || changed);
                return;
            }

            Flush();
            pending = (from, to, start, end, changed);
        }

        void Flush()
        {
            if (pending is { Changed: true } span)
            {
                edits.Add((span.From, span.To, WriteCode(part.Text[span.Start..span.End], part), false));
            }
        }
    }

    private bool TryReplaceCode(CanvasParagraph part, string value, bool? asCode, bool typing, bool record, ref int trackedSource)
    {
        var before = this.Selection;
        var start = before.Start - part.Start;
        var end = before.End - part.Start;
        if (end > part.Length || value.AsSpan().ContainsAny('\r', '\n'))
        {
            return false;
        }

        var span = part.Markup.FirstOrDefault(g =>
            g.IsCodeSpan && g.Start <= start && end <= g.End && (!before.Empty || start < g.End || asCode == true || start == part.Length));
        if (!span.IsCodeSpan)
        {
            return false;
        }

        if (asCode is null && before.Empty && start == part.Length && value.Length > 0 && char.IsWhiteSpace(value[0]))
        {
            return false;
        }

        var left = part.Text[span.Start..start];
        var right = part.Text[end..span.End];
        var replacement = asCode == false
            ? WriteCode(left, part) + this.CodeToProse(value, part) + WriteCode(right, part)
            : WriteCode(left + value + right, part);
        var doc = this.Document;
        var next = this.Project(string.Concat(doc.Source.AsSpan(0, span.From), replacement, doc.Source.AsSpan(span.To)));
        if (next.Text != string.Concat(doc.Text.AsSpan(0, before.Start), value, doc.Text.AsSpan(before.End)))
        {
            return false;
        }

        var at = before.Start + value.Length;
        var after = new CanvasSelection(at, at);
        if (record)
        {
            this.Record(doc.Source, next.Source, before, after, typing && !value.Any(char.IsWhiteSpace));
        }

        if (trackedSource >= span.To)
        {
            trackedSource += replacement.Length - (span.To - span.From);
        }
        else if (trackedSource >= span.OpenEnd && trackedSource <= span.CloseStart)
        {
            var target = doc.PositionAtSource(trackedSource);
            if (target > before.Start)
            {
                target = Math.Max(before.Start, target - (before.End - before.Start)) + value.Length;
            }

            var targetPart = next.PartAt(target);
            trackedSource = targetPart.SourceAt(target - targetPart.Start, target > before.Start);
        }

        this.Document = next;
        this.Selection = after;
        this.Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }
}
