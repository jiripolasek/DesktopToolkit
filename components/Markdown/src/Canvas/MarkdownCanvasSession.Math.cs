// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.Immutable;
using System.Text;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasSession
{
    internal bool IsMathPaste(CanvasParagraph part)
    {
        if (this.Document.Snapshot.Registry?.MathRenderer is null || this._wholeDocument || part.UsesHtmlInlines)
        {
            return false;
        }

        var start = this.Selection.Start - part.Start;
        var end = this.Selection.End - part.Start;
        if (part.HasMath && part.Runs.Any(r => r.Math is not null && start > r.Start && end < r.Start + r.Text.Length))
        {
            return true;
        }

        // A freshly typed opening dollar does not have a math run yet.
        if (!this.Selection.Empty || start == 0 || part.Text[start - 1] != '$' || this._undo.Count == 0)
        {
            return false;
        }

        var at = part.SourceAt(start);
        var edit = this._undo[^1];
        return at > edit.At && at <= edit.At + edit.Added.Length && this.Document.Source[at - 1] == '$'
            && (at == 1 || this.Document.Source[at - 2] is not ('$' or '\\') && !char.IsLetterOrDigit(this.Document.Source[at - 2]))
            && !part.Runs.Any(r => r.Math is not null && r.Start + r.Text.Length == start);
    }

    // Keep only escapes inserted by prose typing. Loaded and pasted Markdown is already source.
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

    private static bool IsProseEscape(string source, int position) =>
        position >= 0 && position + 1 < source.Length && source[position] == '\\'
        && (MarkdownLiteral.NeedsEscape(source[position + 1]) || source[position + 1] is '$' or '&' or '^');

    private static ImmutableList<int> TrackEscapes(ImmutableList<int> escapes, string inserted, int offset)
    {
        for (var i = 0; i + 1 < inserted.Length; i++)
        {
            if (IsProseEscape(inserted, i))
            {
                var index = escapes.BinarySearch(offset + i);
                if (index < 0)
                {
                    escapes = escapes.Insert(~index, offset + i);
                }

                i++;
            }
        }

        return escapes;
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
    private MarkdownCanvasDocument CompleteEquations(MarkdownCanvasDocument next, int offset, ref int caret,
        ref ImmutableList<int> escapes)
    {
        var end = caret;
        var spans = EquationSpans(next, offset, end).OrderBy(s => s.From).ToArray();
        if (spans.Length == 0)
        {
            return next;
        }

        var source = new StringBuilder(next.Source.Length);
        var remaining = ImmutableList.CreateBuilder<int>();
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
            copied = position + 1;
            removed++;
            if (position < offset)
            {
                beforeStart++;
            }

            if (position < end)
            {
                beforeCaret++;
            }
        }

        if (removed == 0)
        {
            return next;
        }

        var restored = this.Project(source.Append(next.Source.AsSpan(copied)).ToString());
        if (EquationSpans(restored, offset - beforeStart, end - beforeCaret).Count() != spans.Length)
        {
            return next;
        }

        escapes = remaining.ToImmutable();
        caret -= beforeCaret;
        return restored;
    }

    private static IEnumerable<(int From, int To)> EquationSpans(MarkdownCanvasDocument document, int start, int end)
    {
        foreach (var part in document.Parts)
        {
            if (part.Block?.Syntax is ExtensionLeaf { Extension.Id: "math-display" } block
                && block.Extension.Syntax.Marker == "$$" && block.ClosingStart + 2 >= start && block.Span.Start <= end)
            {
                yield return (block.Span.Start, block.ClosingStart + 2);
            }

            if (part.HasMath)
            {
                foreach (var run in part.Runs)
                {
                    if (run.Math is not null && run.From <= end && run.To >= start)
                    {
                        yield return (run.From, run.To);
                    }
                }
            }
        }
    }
}
