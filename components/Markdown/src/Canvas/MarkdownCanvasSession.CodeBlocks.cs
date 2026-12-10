// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Markdig.Syntax;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasSession
{
    private bool InCodeBlock(CanvasParagraph part, bool includeSelectAll = false)
    {
        return (!this._wholeDocument || includeSelectAll)
               && part.Kind == CanvasParagraphKind.Code
               && this.Selection.End <= part.End
               && this.Selection.Start >= part.Start;
    }

    private static int CodeLineAt(List<MarkdownCodeLine> lines, int offset)
    {
        var lo = 0;
        var hi = lines.Count - 1;
        while (lo < hi)
        {
            var mid = lo + (hi - lo + 1) / 2;
            if (lines[mid].Start <= offset)
            {
                lo = mid;
            }
            else
            {
                hi = mid - 1;
            }
        }

        return lo;
    }

    private static int CodeLineEnd(CanvasParagraph part, int index)
    {
        return index + 1 < part.CodeLines!.Count ? part.CodeLines[index + 1].Start - 1 : part.Length;
    }

    internal bool IndentCodeBlock(CanvasParagraph part, bool outdent, int tabSize)
    {
        return this.Execute(draft => draft.IndentCodeBlockCore(part, outdent, tabSize));
    }

    private bool IndentCodeBlockCore(CanvasParagraph part, bool outdent, int tabSize)
    {
        if (!this.InCodeBlock(part, includeSelectAll: true))
        {
            return false;
        }

        var selection = this.Selection;
        var start = selection.Start - part.Start;
        var end = selection.End - part.Start;
        var first = part.Text.AsSpan(0, start).LastIndexOf('\n') + 1;
        if (!outdent && selection.Empty)
        {
            var column = 0;
            var text = part.Text.AsSpan(first, start - first);
            while (!text.IsEmpty)
            {
                column += text[0] == '\t' ? tabSize - column % tabSize : 1;
                text = text[StringInfo.GetNextTextElementLength(text)..];
            }

            this.ReplaceCodeBlock(part, new string(' ', tabSize - column % tabSize), true, false, 0);
            return true;
        }

        var edits = new List<CodeEdit>();
        for (var at = first;;)
        {
            if (!outdent)
            {
                edits.Add(new(at, at, new string(' ', tabSize)));
            }
            else
            {
                var stop = at;
                while (stop < part.Length && stop - at < tabSize && part.Text[stop] == ' ')
                {
                    stop++;
                }

                if (stop < part.Length && stop - at < tabSize && part.Text[stop] == '\t')
                {
                    stop++;
                }

                if (stop > at)
                {
                    edits.Add(new(at, stop, ""));
                }
            }

            var next = part.Text.IndexOf('\n', at);
            if (next < 0 || next + 1 >= end)
            {
                break;
            }

            at = next + 1;
        }

        if (edits.Count == 0)
        {
            return true;
        }

        int Map(int position)
        {
            var offset = position - part.Start;
            foreach (var edit in edits)
            {
                if (edit.From > offset)
                {
                    break;
                }

                position += edit.Text.Length - Math.Min(offset - edit.From, edit.To - edit.From);
            }

            return position;
        }

        this.EditCodeBlock(part, edits, new(Map(selection.Anchor), Map(selection.Active)), true, false, 0);
        return true;
    }

    private void BreakCodeBlock(CanvasParagraph part)
    {
        var offset = this.Selection.Start - part.Start;
        var start = part.Text.AsSpan(0, offset).LastIndexOf('\n') + 1;
        var indent = start;
        while (indent < offset && part.Text[indent] is ' ' or '\t')
        {
            indent++;
        }

        this.Replace("\n" + part.Text[start..indent]);
    }

    private int ReplaceCodeBlock(CanvasParagraph part, string value, bool record, bool typing, int trackedSource)
    {
        var text = value.ReplaceLineEndings("\n");
        var before = this.Selection;
        var after = before.Start + text.Length;
        if (part.Text.AsSpan(before.Start - part.Start, before.End - before.Start).SequenceEqual(text))
        {
            if (!before.Empty)
            {
                this.Select(after, after);
            }

            return trackedSource;
        }

        var edit = new CodeEdit(before.Start - part.Start, before.End - part.Start, text);
        return this.EditCodeBlock(part, [edit], new(after, after), record, typing && !text.Any(char.IsWhiteSpace), trackedSource);
    }

    private int EditCodeBlock(
        CanvasParagraph part,
        List<CodeEdit> edits,
        CanvasSelection after,
        bool record,
        bool typing,
        int trackedSource)
    {
        var doc = this.Document;
        var source = doc.Source;
        var physical = part.IsHtml ? this.HtmlCodeEdits(part, edits) : this.MarkdownCodeEdits(part, edits);
        var result = new StringBuilder(source.Length);
        var copied = 0;
        var mapped = trackedSource;
        foreach (var edit in physical)
        {
            result.Append(source.AsSpan(copied, edit.From - copied)).Append(edit.Text);
            copied = edit.To;
            if (trackedSource >= edit.To)
            {
                mapped += edit.Text.Length - (edit.To - edit.From);
            }
            else if (trackedSource > edit.From)
            {
                var old = source.AsSpan(edit.From, edit.To - edit.From);
                var leading = old.CommonPrefixLength(edit.Text);
                var tail = 0;
                while (tail < Math.Min(old.Length, edit.Text.Length) - leading && old[^(tail + 1)] == edit.Text[^(tail + 1)])
                {
                    tail++;
                }

                var local = trackedSource - edit.From;
                mapped += local <= leading ? 0 : edit.Text.Length - Math.Min(edit.To - trackedSource, tail) - local;
            }
        }

        var updated = result.Append(source.AsSpan(copied)).ToString();
        if (updated == source)
        {
            this.Select(after.Anchor, after.Active);
            return trackedSource;
        }

        var next = this.Project(updated);
        after = new(next.Snap(after.Anchor), next.Snap(after.Active));
        this.CommitEdit(next, after, record, typing);
        return mapped;
    }

    private List<CodeEdit> MarkdownCodeEdits(CanvasParagraph part, List<CodeEdit> edits)
    {
        var doc = this.Document;
        var source = doc.Source;
        var code = (CodeBlock)part.Block!.Syntax;
        var fence = part.Fence;
        var lines = part.CodeLines!;
        var prefix = MarkdownCodeLine.Prefix(source, code);
        var physical = new List<CodeEdit>(edits.Count + 2);
        var required = (int)(fence?.OpeningFencedCharCount ?? 0);
        foreach (var edit in edits)
        {
            var first = lines[CodeLineAt(lines, edit.From)];
            var lastIndex = CodeLineAt(lines, edit.To);
            var last = lines[lastIndex];
            var left = part.Text[first.Start..edit.From];
            var right = part.Text[edit.To..CodeLineEnd(part, lastIndex)];
            var changed = (left + edit.Text + right).Split('\n');
            if (fence is not null)
            {
                required = MarkdownBlockFormat.RequiredFenceLength(changed, fence.FencedChar, required);
            }
            else if (first.Start == 0 && changed[0].AsSpan().Trim(" \t").IsEmpty)
            {
                return [this.FenceIndentedCode(part, code, edits)];
            }

            var newline = source.AsSpan(first.End).StartsWith("\r\n") ? "\r\n" :
                first.End < source.Length && source[first.End] is '\n' or '\r' ? source[first.End].ToString() : doc.Newline;
            var replacement = new StringBuilder();
            var missingBody = fence is not null && code.Lines.Count == 0;
            if (missingBody && first.From == doc.LineEnd(part.From))
            {
                replacement.Append(newline);
            }

            if (first.TabSpaces > 0 && left.Length >= first.TabSpaces)
            {
                replacement.Append(source.AsSpan(first.From, first.Content + 1 - first.From));
                changed[0] = changed[0][first.TabSpaces..];
            }
            else if (fence is null && first.Start == 0)
            {
                replacement.Append(MarkdownCodeLine.Prefix(source, code, continuation: false));
            }
            else if (!missingBody
                     && first.TabSpaces == 0
                     && first.Content < first.End
                     && (left.AsSpan().ContainsAnyExcept(' ', '\t') || changed[0].Length == 0 || changed[0][0] is not (' ' or '\t')))
            {
                replacement.Append(source.AsSpan(first.From, first.Content - first.From));
            }
            else
            {
                replacement.Append(prefix);
            }

            replacement.AppendJoin(newline + prefix, changed);
            if (missingBody && first.From < source.Length)
            {
                replacement.Append(newline);
            }

            physical.Add(new(first.From, last.End, replacement.ToString()));
        }

        if (fence is not null && required > fence.OpeningFencedCharCount)
        {
            physical.Insert(0, new(part.From, part.From, new string(fence.FencedChar, required - fence.OpeningFencedCharCount)));
            if (fence.ClosingFencedCharCount > 0 && required > fence.ClosingFencedCharCount)
            {
                var close = part.To;
                while (char.IsWhiteSpace(source[close - 1]))
                {
                    close--;
                }

                physical.Add(new(close, close, new string(fence.FencedChar, required - fence.ClosingFencedCharCount)));
            }
        }

        return physical;
    }

    private CodeEdit FenceIndentedCode(CanvasParagraph part, CodeBlock code, List<CodeEdit> edits, string language = "")
    {
        var doc = this.Document;
        var lines = part.CodeLines!;
        var body = new StringBuilder();
        var copied = 0;
        foreach (var edit in edits)
        {
            body.Append(part.Text.AsSpan(copied, edit.From - copied)).Append(edit.Text);
            copied = edit.To;
        }

        var content = body.Append(part.Text.AsSpan(copied)).ToString().Split('\n');
        var marker = MarkdownBlockFormat.CreateCodeFence(content, this.CodeFenceStyle);
        var opening = MarkdownCodeLine.Prefix(doc.Source, code, continuation: false, asFence: true);
        var continuation = MarkdownCodeLine.Prefix(doc.Source, code, asFence: true);
        var separator = doc.Newline + continuation;
        var fencedBody = edits.Count == 0
            ? Regex.Replace(part.CodeBody, @"\r\n?|\n", m => m.Value + continuation)
            : string.Join(separator, content);
        return new(lines[0].From, lines[^1].End, opening + marker + language + separator + fencedBody + separator + marker);
    }

    private List<CodeEdit> HtmlCodeEdits(CanvasParagraph part, List<CodeEdit> edits)
    {
        var physical = new List<CodeEdit>();
        var doc = this.Document;
        var index = 0;
        var newline = doc.Newline + part.HtmlCodeContinuation;
        foreach (var edit in edits)
        {
            while (index < part.Runs.Count && part.Runs[index].Start + part.Runs[index].Text.Length <= edit.From)
            {
                index++;
            }

            var run = index < part.Runs.Count ? part.Runs[index] : null;
            var at = run is not null ? CanvasParagraph.SourceAt(run, edit.From - run.Start) :
                part.Runs.Count > 0 ? part.Runs[^1].To : part.Insertion;
            var insert = MarkdownInlineHtml.EncodeText(edit.Text).ReplaceLineEndings(newline);
            if (run is not null && IsSplitTab(run))
            {
                var left = edit.From - run.Start;
                var right = Math.Min(run.Text.Length, edit.To - run.Start);
                var column = 0;
                var start = doc.LineStart(run.From);
                foreach (var c in doc.Source.AsSpan(start, run.From - start))
                {
                    column += c == '\t' ? 4 - column % 4 : 1;
                }

                var prefix = 4 - column % 4 - run.Text.Length;
                physical.Add(new(run.From, run.To, new string(' ', prefix + left) + insert + run.Text[right..]));
                index++;
            }
            else if (insert.Length > 0)
            {
                physical.Add(new(at, at, insert));
            }

            for (var i = index; i < part.Runs.Count && part.Runs[i].Start < edit.To; i++)
            {
                run = part.Runs[i];
                var left = Math.Max(0, edit.From - run.Start);
                var right = Math.Min(run.Text.Length, edit.To - run.Start);
                if (IsSplitTab(run))
                {
                    physical.Add(new(run.From, run.To, run.Text[right..]));
                }
                else
                {
                    physical.Add(new(CanvasParagraph.SourceAt(run, left), CanvasParagraph.SourceAt(run, right), ""));
                }
            }
        }

        return physical;

        bool IsSplitTab(CanvasTextRun run)
        {
            return run.To == run.From + 1 && doc.Source[run.From] == '\t' && run.Text[0] == ' ';
        }
    }

    private readonly record struct CodeEdit(int From, int To, string Text);
}
