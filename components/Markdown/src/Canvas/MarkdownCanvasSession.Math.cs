// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.Immutable;
using System.Text;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasSession
{
    private const string EscapedBar = @"\\\|";

    internal bool IsInsideEquation(CanvasParagraph part)
    {
        return part.HasMath
               && !this._wholeDocument
               && part.Runs.Any(r =>
                   r.Math is not null
                   && this.Selection.Start > part.Start + r.Start
                   && this.Selection.End < part.Start + r.Start + r.Text.Length);
    }

    internal static string EquationPasteText(string text)
    {
        text = text.TrimEnd('\r', '\n');
        if (!text.Contains('%'))
        {
            return text.ReplaceLineEndings(" ");
        }

        // A LaTeX comment consumes its line ending. An escaped percent is literal.
        var result = new StringBuilder(text.Length);
        var space = false;
        foreach (var line in text.AsSpan().EnumerateLines())
        {
            if (space || result.Length > 0 && !line.IsEmpty && char.IsLetter(result[^1]) && char.IsLetter(line[0]))
            {
                result.Append(' ');
            }

            space = true;
            for (var i = 0; i < line.Length; i++)
            {
                if (line[i] == '%')
                {
                    // Infer a percentage only for single-line input such as "100%".
                    if (line.Length != text.Length || i == 0 || !char.IsDigit(line[i - 1]))
                    {
                        space = false;
                        break;
                    }

                    result.Append('\\');
                }

                result.Append(line[i]);
                if (line[i] == '\\' && i + 1 < line.Length)
                {
                    result.Append(line[++i]);
                }
            }
        }

        return result.ToString();
    }

    internal bool ShouldPasteMathText(CanvasParagraph part, string text, MarkdownHtmlPaste? html)
    {
        var line = text.AsSpan().TrimEnd("\r\n");
        if (!this.HasMathOpening(part, out var immediate, html) || line.IsEmpty || line.ContainsAny('\r', '\n'))
        {
            return false;
        }

        if (line.ContainsAny('\\', '^', '{'))
        {
            return html is null || !html.ContainsLink && !html.ContainsImageOrTable;
        }

        return (immediate || this.CurrentTypingFormat is not null) && (html is null || html.IsText(allowCode: immediate));
    }

    private bool HasMathOpening(CanvasParagraph part, out bool immediate, MarkdownHtmlPaste? html = null)
    {
        immediate = false;
        if (this.Document.Snapshot.Registry?.MathRenderer is null || !this.Selection.Empty || this._wholeDocument || part.UsesHtmlInlines)
        {
            return false;
        }

        var at = part.SourceAt(this.Selection.Start - part.Start);
        if (at <= part.From)
        {
            return false;
        }

        var prefix = this.Document.Source.AsSpan(0, at);
        var dollar = prefix[part.From..].LastIndexOf('$') + part.From;
        if (dollar < part.From
            || !part.Runs.Any(r => r.From <= dollar && dollar < r.To && r.Math is null && !r.Style.HasFlag(MarkdownStyle.Code)))
        {
            return false;
        }

        var body = prefix[(dollar + 1)..];
        if (body.ContainsAny('\r', '\n'))
        {
            return false;
        }

        var display = dollar > part.From && prefix[dollar - 1] == '$';
        var opening = display
            ? prefix[part.From..(dollar - 1)].Trim().IsEmpty
            : (dollar == 0 || prefix[dollar - 1] != '\\' && !char.IsLetterOrDigit(prefix[dollar - 1]))
              && (body.IsEmpty || !char.IsWhiteSpace(body[0]) && !MarkdownMathParser.LooksLikePrice(body));
        if (!opening)
        {
            return false;
        }

        // Prefer rich paste after variable names and prices such as "$HOME/bin/" and "Costs $5 / ".
        var typingStyle = this.CurrentTypingFormat?.Desired ?? MarkdownStyle.Plain;
        if (!display
            && body.Length >= 3
            && char.IsLetter(body[0])
            && char.IsLetter(body[1])
            && char.IsLetter(body[2])
            && ((typingStyle & Emphasis) == 0 || html is not null && !html.IsText(allowCode: false)))
        {
            return false;
        }

        if (!display
            && !body.IsEmpty
            && char.IsDigit(body[0])
            && !prefix[part.From..dollar].Trim().IsEmpty
            && body.TrimStart("0123456789.,").Trim(" \t*_~") is ['/'])
        {
            return false;
        }

        // Use the visible operator so trailing emphasis markers do not hide it.
        immediate = body.IsEmpty;
        var before = part.Text.AsSpan(0, this.Selection.Start - part.Start).TrimEnd();
        return immediate
               || before is [.., '=' or '+' or '-' or '*' or '/' or '^' or '_' or '(' or '[' or '{' or '<' or '>']
               || before is [.., ',']
               && (body.Count('(') > body.Count(')') || body.Count('[') > body.Count(']') || body.Count('{') > body.Count('}'));
    }

    // Track escapes added to literal input. Loaded and pasted Markdown is already source.
    private ImmutableList<int> MoveEscapes(int at, int inserted, List<(int From, int To)> removed)
    {
        if (this._undo.Count == 0 || this._undo[^1].ProseEscapes is not { Count: > 0 } previous)
        {
            return [];
        }

        var start = removed.Count == 0 ? at : Math.Min(at, removed[0].From);
        if (previous[^1] + 1 < start)
        {
            return previous;
        }

        var first = previous.BinarySearch(Math.Max(0, start - 1));
        first = first < 0 ? ~first : first;
        var moved = previous.RemoveRange(first, previous.Count - first);
        var range = 0;
        var deleted = 0;
        for (var i = first; i < previous.Count; i++)
        {
            var position = previous[i];
            while (range < removed.Count && removed[range].To <= position)
            {
                deleted += removed[range].To - removed[range].From;
                range++;
            }

            // Formatting delimiters and table separators can separate the removed spans.
            if (range < removed.Count && removed[range].From <= position + 1 || inserted > 0 && at == position + 1)
            {
                continue;
            }

            moved = moved.Add(position - deleted + (position >= at ? inserted : 0));
        }

        return moved;
    }

    private ImmutableList<int> FormattingEscapes(List<(int From, int To, string Text, bool Opening)> edits)
    {
        if (this._undo.Count == 0 || this._undo[^1].ProseEscapes is not { Count: > 0 } previous)
        {
            return [];
        }

        // Formatting changes delimiters on both sides of the retained text.
        var changes = edits.OrderBy(e => e.From).ToArray();
        var moved = ImmutableList.CreateBuilder<int>();
        var index = 0;
        var delta = 0;
        var removedTo = 0;
        foreach (var position in previous)
        {
            while (index < changes.Length && changes[index].From <= position)
            {
                var edit = changes[index++];
                delta += edit.Text.Length - (edit.To - edit.From);
                removedTo = Math.Max(removedTo, edit.To);
            }

            if (position >= removedTo && (index == changes.Length || changes[index].From > position + 1))
            {
                moved.Add(position + delta);
            }
        }

        return moved.ToImmutable();
    }

    private static bool IsProseEscape(string source, int position)
    {
        return position >= 0
               && position + 1 < source.Length
               && source[position] == '\\'
               && (MarkdownLiteral.NeedsEscape(source[position + 1]) || source[position + 1] is '$' or '&' or '^');
    }

    private static ImmutableList<int> TrackEscapes(ImmutableList<int> escapes, string inserted, int offset)
    {
        for (var i = 0; i + 1 < inserted.Length; i++)
        {
            if (IsProseEscape(inserted, i))
            {
                escapes = AddEscape(escapes, offset + i);
                i++;
            }
        }

        return escapes;
    }

    private static ImmutableList<int> TrackBrowserEscapes(ImmutableList<int> escapes, MarkdownCanvasDocument doc, int start, int end)
    {
        // Only track backslashes that the parser consumed as prose escapes.
        if (!doc.Source.AsSpan(start, end - start).Contains('\\'))
        {
            return escapes;
        }

        foreach (var part in doc.Parts)
        {
            if (part.To <= start || part.From >= end || part.Kind is CanvasParagraphKind.Code or CanvasParagraphKind.Source)
            {
                continue;
            }

            foreach (var run in part.Runs)
            {
                if (run.From >= start
                    && run.To <= end
                    && run.To == run.From + 2
                    && run.Text.Length == 1
                    && !run.Style.HasFlag(MarkdownStyle.Code)
                    && IsProseEscape(doc.Source, run.From)
                    && run.Text[0] == doc.Source[run.From + 1])
                {
                    escapes = AddEscape(escapes, run.From);
                }
            }
        }

        return escapes;
    }

    private static ImmutableList<int> AddEscape(ImmutableList<int> escapes, int position)
    {
        var index = escapes.BinarySearch(position);
        return index < 0 ? escapes.Insert(~index, position) : escapes;
    }

    private static string EscapeTypedDollars(string encoded, ReadOnlySpan<char> prefix)
    {
        var result = new StringBuilder(encoded.Length);
        // Prose encoding has doubled each literal backslash.
        var slashes = (prefix.Length - prefix.TrimEnd('\\').Length) * 2;
        foreach (var c in encoded)
        {
            if (c == '$' && slashes % 4 == 2)
            {
                result.Append('\\');
            }

            result.Append(c);
            slashes = c == '\\' ? slashes + 1 : 0;
        }

        return result.ToString();
    }

    // Wait for a complete equation before removing any Markdown escapes from its body.
    private MarkdownCanvasDocument CompleteEquations(
        MarkdownCanvasDocument next,
        int offset,
        ref int caret,
        ref ImmutableList<int> escapes,
        out ImmutableList<EquationEscape>? closingEscapes)
    {
        closingEscapes = null;
        var end = caret;
        var spans = EquationSpans(next, offset, end).OrderBy(s => s.From).ToArray();
        if (spans.Length == 0)
        {
            return next;
        }

        var source = new StringBuilder(next.Source.Length);
        var remaining = ImmutableList.CreateBuilder<int>();
        var closing = ImmutableList.CreateBuilder<EquationEscape>();
        var copied = 0;
        var span = 0;
        var removed = 0;
        var beforeCaret = 0;
        var beforeStart = 0;
        foreach (var position in escapes)
        {
            if (!IsProseEscape(next.Source, position))
            {
                continue;
            }

            while (span < spans.Length && position >= spans[span].To)
            {
                span++;
            }

            if (span == spans.Length || position < spans[span].From)
            {
                remaining.Add(position - removed);
                continue;
            }

            source.Append(next.Source, copied, position - copied);
            // In prose each pair of literal backslashes takes four source characters.
            var bar = spans[span].PipeCell
                      && next.Source.AsSpan(position).StartsWith(EscapedBar, StringComparison.Ordinal)
                      && (position - next.Source.AsSpan(0, position).TrimEnd('\\').Length) % 4 == 0;
            var escape = new EquationEscape(source.Length, bar);
            if (spans[span].To == end)
            {
                closing.Add(escape);
            }

            source.Append(escape.Latex);
            copied = position + escape.Prose.Length;
            removed += escape.Removed;
            if (position < offset)
            {
                beforeStart += escape.Removed;
            }

            if (position < end)
            {
                beforeCaret += escape.Removed;
            }
        }

        if (copied == 0)
        {
            return next;
        }

        var restored = this.Project(source.Append(next.Source.AsSpan(copied)).ToString());
        if (EquationSpans(restored, offset - beforeStart, end - beforeCaret).Count() != spans.Length)
        {
            return next;
        }

        closingEscapes = closing.Count == 0 ? null : closing.ToImmutable();
        escapes = remaining.ToImmutable();
        caret -= beforeCaret;
        return restored;
    }

    // A letter after a closing dollar can turn a just-completed equation back into prose.
    private MarkdownCanvasDocument RestoreClosingEscapes(
        CanvasParagraph part,
        MarkdownCanvasDocument next,
        ref int offset,
        ref int caret,
        out ImmutableList<int>? escapes)
    {
        escapes = null;
        var end = offset;
        if (this._undo.Count == 0
            || this._undo[^1] is not { ClosingEscapes: { } closing } last
            || last.After != this.Selection
            || !part.Runs.Any(r => r.Math is not null && r.To == end && r.From <= closing[0].Position)
            || EquationSpans(next, offset, offset).Any(s => s.From <= closing[0].Position))
        {
            return next;
        }

        var delta = closing.Sum(escape => escape.Removed);
        escapes = this.MoveEscapes(offset, caret - offset + delta, []);
        var source = new StringBuilder(next.Source.Length + delta);
        var copied = 0;
        foreach (var escape in closing)
        {
            source.Append(next.Source, copied, escape.Position - copied);
            escapes = AddEscape(escapes, source.Length);
            source.Append(escape.Prose);
            copied = escape.Position + escape.Latex.Length;
        }

        offset += delta;
        caret += delta;
        return this.Project(source.Append(next.Source.AsSpan(copied)).ToString());
    }

    private static IEnumerable<(int From, int To, bool PipeCell)> EquationSpans(MarkdownCanvasDocument document, int start, int end)
    {
        foreach (var part in document.Parts)
        {
            if (part.Block?.Syntax is ExtensionLeaf { Extension.Id: "math-display" } block
                && block.Extension.Syntax.Marker == "$$"
                && block.ClosingStart + 2 >= start
                && block.Span.Start <= end)
            {
                yield return (block.Span.Start, block.ClosingStart + 2, false);
            }

            if (part.HasMath)
            {
                foreach (var run in part.Runs)
                {
                    if (run.Math is not null && run.From <= end && run.To >= start)
                    {
                        yield return (run.From, run.To, part.Table?.Syntax is not null);
                    }
                }
            }
        }
    }

    private readonly record struct EquationEscape(int Position, bool Bar)
    {
        internal string Prose => this.Bar ? EscapedBar : @"\";

        internal string Latex => this.Bar ? MarkdownTable.DoubleBar : string.Empty;

        internal int Removed => this.Prose.Length - this.Latex.Length;
    }
}
