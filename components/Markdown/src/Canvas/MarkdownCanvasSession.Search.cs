// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Text;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasSession
{
    internal int ReplaceMatches(IReadOnlyList<MarkdownSearchMatch> results, string value)
    {
        return this.Execute(draft => draft.ReplaceMatchesCore(results, value));
    }

    private int ReplaceMatchesCore(IReadOnlyList<MarkdownSearchMatch> results, string value)
    {
        if (results.Count == 0 || !this.Document.Editing || results[0].Document != this.Document.Snapshot)
        {
            return 0;
        }

        var original = this.Document;
        var projection = results[0].Projection;
        if (projection.ShowFrontMatter != original.ShowFrontMatter)
        {
            return 0;
        }

        value = value.ReplaceLineEndings("\n");
        var matches = results.Where(m => m.Text != value).ToArray();
        if (matches.Length == 0)
        {
            return 0;
        }

        var expected = new StringBuilder(projection.Text.Length);
        var copied = 0;
        var caret = 0;
        foreach (var match in matches)
        {
            var start = match.Part.Start + match.Offset;
            var end = start + match.Length;
            if (match.Projection != projection || start < copied || !this.FrontMatterAllowsEdit(match.Part, new(start, end)))
            {
                return 0;
            }

            expected.Append(projection.Text.AsSpan(copied, start - copied)).Append(value);
            copied = end;
            if (match == matches[0])
            {
                caret = expected.Length;
            }
        }

        var desired = expected.Append(projection.Text.AsSpan(copied)).ToString();
        var staged = this.Stage(projection);
        var proposed = staged.BatchTextEdits(matches, value);
        if (proposed?.Text != desired)
        {
            // Use the ordinary editing commands for structural changes, metadata and code delimiters.
            for (var i = matches.Length - 1; i >= 0; i--)
            {
                var match = matches[i];
                var start = match.Part.Start + match.Offset;
                if (start > staged.Document.Text.Length
                    || !staged.Document.Text.AsSpan(start).StartsWith(match.Text, StringComparison.Ordinal))
                {
                    return 0;
                }

                staged.Select(start, start + match.Length);
                staged.Replace(value, record: false, literalPaste: true);
            }

            proposed = staged.Document;
            if (proposed.Text != desired)
            {
                return 0;
            }
        }

        var state = projection == original ? proposed.DetailsState : original.DetailsState.ForEdit(original.Source, proposed.Source);
        if (original.DetailsState.HasOverrides && projection.Disclosures.Count == proposed.Disclosures.Count)
        {
            state = new();
            for (var i = 0; i < projection.Disclosures.Count; i++)
            {
                var oldTag = projection.Disclosures[i].HtmlTag!;
                var newTag = proposed.Disclosures[i].HtmlTag!;
                original.DetailsState.CopyRangeTo(state, oldTag.From, oldTag.OpenEnd, newTag.From);
            }
        }

        var next = projection == original && state == proposed.DetailsState
            ? proposed
            : new MarkdownCanvasDocument(
                proposed.Snapshot, original.Editing, detailsState: state, showFrontMatter: original.ShowFrontMatter);
        var target = proposed.PartAt(caret);
        var offset = next == proposed ? caret : next.PositionAtSource(target.SourceAt(caret - target.Start, previous: true));
        offset = next.Snap(offset);
        this.CommitEdit(next, new(offset, offset));
        return matches.Length;
    }

    private MarkdownCanvasDocument? BatchTextEdits(MarkdownSearchMatch[] matches, string value)
    {
        var doc = this.Document;
        var physical = new List<CodeEdit>(matches.Length);
        foreach (var group in matches.GroupBy(m => m.Part))
        {
            var part = group.Key;
            if (part.TableRoot?.IsFrontMatter == true)
            {
                return null;
            }

            if (part.Kind == CanvasParagraphKind.Code)
            {
                var edits = group.Select(m => new CodeEdit(m.Offset, m.Offset + m.Length, value)).ToList();
                physical.AddRange(
                    part.IsHtml ? this.HtmlCodeEdits(part, edits) : this.MarkdownCodeEdits(part, MergeLineEdits(part, edits)));
                continue;
            }

            var codeSpans = new Dictionary<CanvasMarkup, List<CodeEdit>>();
            foreach (var match in group)
            {
                var left = match.Offset;
                var right = left + match.Length;
                var inline = part.Markup.FirstOrDefault(g => g.IsCodeSpan && !part.IsHtml && g.Start <= left && right <= g.End);
                if (inline.IsCodeSpan)
                {
                    if (!codeSpans.TryGetValue(inline, out var edits))
                    {
                        codeSpans.Add(inline, edits = []);
                    }

                    edits.Add(new(left, right, value));
                    continue;
                }

                var inserted = this.Encode(
                    value, false, part, doc.Newline, literalPaste: true, atLineStart: part.Text.AsSpan(0, left).Trim().IsEmpty);
                var segments = new List<(int From, int To)>();
                foreach (var run in part.Runs)
                {
                    var lo = Math.Max(left, run.Start);
                    var hi = Math.Min(right, run.Start + run.Text.Length);
                    if (lo < hi)
                    {
                        segments.Add((CanvasParagraph.SourceAt(run, lo - run.Start), CanvasParagraph.SourceAt(run, hi - run.Start)));
                    }
                }

                foreach (var mark in part.Markup)
                {
                    if (mark.Start >= left && mark.End <= right && (value.Length == 0 || mark.Start != left || mark.End != right))
                    {
                        segments.Add((mark.From, mark.To));
                    }
                }

                var first = true;
                var end = -1;
                foreach (var (from, to) in segments.OrderBy(s => s.From).ThenByDescending(s => s.To))
                {
                    if (to <= end)
                    {
                        continue;
                    }

                    physical.Add(new(Math.Max(from, end), to, first ? inserted : ""));
                    first = false;
                    end = to;
                }
            }

            foreach (var (span, edits) in codeSpans)
            {
                var body = EditedText(part.Text, span.Start, span.End, edits);
                physical.Add(new(span.From, span.To, WriteCode(body, part)));
            }
        }

        // Stable ordering preserves insert-before-remove operations in HTML code.
        var ordered = physical.OrderBy(e => e.From).ToList();
        var last = 0;
        var state = doc.DetailsState.HasOverrides ? new MarkdownDetailsState() : doc.DetailsState;
        var result = new StringBuilder(doc.Source.Length);
        foreach (var edit in ordered)
        {
            if (edit.From < last || edit.To < edit.From)
            {
                return null;
            }

            if (doc.DetailsState.HasOverrides)
            {
                doc.DetailsState.CopyRangeTo(state, last, edit.From, result.Length);
            }

            result.Append(doc.Source.AsSpan(last, edit.From - last)).Append(edit.Text);
            last = edit.To;
        }

        if (doc.DetailsState.HasOverrides)
        {
            doc.DetailsState.CopyRangeTo(state, last, doc.Source.Length, result.Length);
        }

        return this.Project(result.Append(doc.Source.AsSpan(last)).ToString(), state);
    }

    private static List<CodeEdit> MergeLineEdits(CanvasParagraph part, List<CodeEdit> edits)
    {
        var merged = new List<CodeEdit>();
        foreach (var line in edits.GroupBy(e => CodeLineAt(part.CodeLines!, e.From)))
        {
            var first = line.First();
            var last = line.Last();
            merged.Add(first == last ? first : new(first.From, last.To, EditedText(part.Text, first.From, last.To, line)));
        }

        return merged;
    }

    private static string EditedText(string text, int start, int end, IEnumerable<CodeEdit> edits)
    {
        var result = new StringBuilder();
        foreach (var edit in edits)
        {
            result.Append(text.AsSpan(start, edit.From - start)).Append(edit.Text);
            start = edit.To;
        }

        return result.Append(text.AsSpan(start, end - start)).ToString();
    }
}
