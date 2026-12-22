// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.Immutable;
using System.Text;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasSession
{
    // Keep only escapes inserted by prose typing. Loaded and pasted Markdown is already source.
    private ImmutableList<int> MoveEscapes(int start, int end, int delta)
    {
        if (this._undo.Count == 0 || this._undo[^1].ProseEscapes is not { Count: > 0 } previous)
        {
            return [];
        }

        if (previous[^1] + 1 < start)
        {
            return previous;
        }

        var first = previous.BinarySearch(Math.Max(0, start - 1));
        first = first < 0 ? ~first : first;
        var moved = previous.RemoveRange(first, previous.Count - first);
        for (var i = first; i < previous.Count; i++)
        {
            if (previous[i] >= end)
            {
                moved = moved.Add(previous[i] + delta);
            }
        }

        return moved;
    }

    private static ImmutableList<int> TrackEscapes(ImmutableList<int> escapes, string inserted, int offset)
    {
        for (var i = 0; i + 1 < inserted.Length; i++)
        {
            if (inserted[i] == '\\' && (MarkdownLiteral.NeedsEscape(inserted[i + 1]) || inserted[i + 1] is '$' or '&' or '^'))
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
