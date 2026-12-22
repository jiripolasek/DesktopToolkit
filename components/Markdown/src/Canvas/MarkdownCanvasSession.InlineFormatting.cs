// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Text;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasSession
{
    private const MarkdownStyle Emphasis = MarkdownStyle.Bold | MarkdownStyle.Italic | MarkdownStyle.Strike;
    private const MarkdownStyle HtmlFormats = MarkdownStyle.Underline | MarkdownInlineHtml.Scripts;
    private const MarkdownStyle LiteralFormats = HtmlFormats | MarkdownStyle.Code;
    private TypingFormat? _typingFormat;
    private TypingFormat? _compositionFormat;

    private TypingFormat? CurrentTypingFormat =>
        this._typingFormat is { } format && format.Current == this.Document && format.Caret == this.Selection ? format : null;

    internal (MarkdownStyle Active, MarkdownStyle Available) InlineState()
    {
        var selection = this.Selection;
        var allowed = MarkdownStyle.Bold | MarkdownStyle.Italic | MarkdownStyle.Code;
        if (this.CanAuthor(MarkdownFeatures.Html))
        {
            allowed |= HtmlFormats;
        }

        if (this.CanAuthor(MarkdownFeatures.Strikethrough))
        {
            allowed |= MarkdownStyle.Strike;
        }

        allowed &= (MarkdownStyle)this.FormattingPolicy.TextFormats;
        var part = this.Document.PartAt(selection.Start);
        if (selection.Empty)
        {
            if (!AcceptsFormatting(part))
            {
                return default;
            }

            var local = selection.Active - part.Start;
            var run = part.Runs.FirstOrDefault(r => local >= r.Start && local < r.Start + r.Text.Length) ?? part.Runs.LastOrDefault();
            var active = run is { Image: null, FootnoteLink: null } ? run.Style : MarkdownStyle.Plain;
            if (this.CurrentTypingFormat is { } pending)
            {
                active = (active & ~pending.Mask) | pending.Desired;
            }

            if (part.UsesHtmlInlines && !this.CanAuthor(MarkdownFeatures.Html))
            {
                allowed &= ~MarkdownStyle.Code;
            }

            return (active & (Emphasis | LiteralFormats), active.HasFlag(MarkdownStyle.Code) ? allowed & LiteralFormats : allowed);
        }

        var common = Emphasis | LiteralFormats;
        var any = false;
        var hasProse = false;
        var codeAllowed = false;
        var allCode = true;
        foreach (var p in this.Document.Parts)
        {
            if (p.Start >= selection.End)
            {
                break;
            }

            if (p.End <= selection.Start || !AcceptsFormatting(p))
            {
                continue;
            }

            foreach (var r in p.Runs)
            {
                var start = p.Start + r.Start;
                var from = Math.Max(0, selection.Start - start);
                var to = Math.Min(r.Text.Length, selection.End - start);
                if (from >= to || r.Image is not null || r.Token is not null || r.FootnoteLink is not null || r.Text == "\n")
                {
                    continue;
                }

                var code = r.Style.HasFlag(MarkdownStyle.Code);
                codeAllowed |= !p.UsesHtmlInlines || this.CanAuthor(MarkdownFeatures.Html);
                allCode &= code;
                if (r.Text.AsSpan(from, to - from).IsWhiteSpace())
                {
                    continue;
                }

                any = true;
                common &= code ? r.Style | Emphasis : r.Style;
                hasProse |= !code;
            }
        }

        if (!codeAllowed)
        {
            allowed &= ~MarkdownStyle.Code;
        }

        if (!any)
        {
            return (allCode && codeAllowed ? MarkdownStyle.Code : 0, allowed & MarkdownStyle.Code);
        }

        if (!allCode)
        {
            common &= ~MarkdownStyle.Code;
        }

        return hasProse ? (common, allowed) : (common & LiteralFormats, allowed & LiteralFormats);
    }

    private MarkdownStyle RetainedInlineStyle(CanvasParagraph part, CanvasMarkup? split)
    {
        var start = this.Selection.Start - part.Start;
        var end = this.Selection.End - part.Start;
        var at = part.SourceAt(start);
        var styles = MarkdownStyle.Plain;
        foreach (var group in part.Markup)
        {
            if (split is { } link && group.From >= link.From && group.To <= link.To)
            {
                continue;
            }

            if (group.OpenEnd <= group.From
                || at < group.OpenEnd
                || at > group.CloseStart
                || start < group.Start
                || end > group.End
                || !this.Selection.Empty && start == group.Start && end == group.End)
            {
                continue;
            }

            styles |= MarkdownInlineHtml.OpeningStyle(this.Document.Source[group.From..group.OpenEnd]);
        }

        return styles;
    }

    private static bool AcceptsFormatting(CanvasParagraph part)
    {
        return part.Table?.IsFrontMatter != true
               && part.Kind is not (CanvasParagraphKind.Code or CanvasParagraphKind.Source or CanvasParagraphKind.Rule);
    }

    internal bool ToggleStyle(MarkdownStyle style)
    {
        return this.Execute(draft => draft.ToggleStyleCore(style));
    }

    /// <summary>Removes the given active inline styles as one undoable edit.</summary>
    internal bool ClearInlineStyles(MarkdownStyle styles)
    {
        return this.Execute(draft =>
        {
            var history = draft._undo;
            var removed = false;
            foreach (var style in Enum.GetValues<MarkdownStyle>())
            {
                if (style == MarkdownStyle.Plain || !styles.HasFlag(style) || !draft.InlineState().Active.HasFlag(style))
                {
                    continue;
                }

                draft.ToggleStyleCore(style);
                removed = true;
            }

            // Merge the per-style edits so a single undo restores every format.
            if (draft._undo.Count > history.Count + 1)
            {
                var first = draft._undo[history.Count];
                var last = draft._undo[^1];
                var after = draft.Document.Source;
                var original = after;
                for (var i = draft._undo.Count - 1; i >= history.Count; i--)
                {
                    var edit = draft._undo[i];
                    original = original[..edit.At] + edit.Removed + original[(edit.At + edit.Added.Length)..];
                }

                var left = original.AsSpan().CommonPrefixLength(after);
                var limit = Math.Min(original.Length, after.Length) - left;
                var suffix = 0;
                while (suffix < limit && original[^(suffix + 1)] == after[^(suffix + 1)])
                {
                    suffix++;
                }

                draft._undo = history.Add(
                    first with
                    {
                        At = left,
                        Removed = original[left..(original.Length - suffix)],
                        Added = after[left..(after.Length - suffix)],
                        After = last.After,
                        AfterSelectAll = last.AfterSelectAll,
                        AfterDetails = last.AfterDetails,
                        AfterBlock = last.AfterBlock,
                        ProseEscapes = last.ProseEscapes,
                        ClosingEscapes = last.ClosingEscapes,
                    });
            }

            return removed;
        });
    }

    private bool ToggleStyleCore(MarkdownStyle style)
    {
        var (active, available) = this.InlineState();
        if (style == MarkdownStyle.Plain || !available.HasFlag(style))
        {
            return false;
        }

        var apply = !active.HasFlag(style);
        var selection = this.Selection;
        if (selection.Empty)
        {
            var mask = (this.CurrentTypingFormat?.Mask ?? MarkdownStyle.Plain) | style;
            var desired = apply ? MarkdownInlineHtml.Combine(active, style) : active & ~style;
            if ((style & MarkdownInlineHtml.Scripts) != 0)
            {
                mask |= MarkdownInlineHtml.Scripts;
            }

            this._typing = false;
            var prior = this._undo.Count > 0 && this._undo[^1].ProseEscapes is { Count: > 0 } ? this._undo[^1] : null;
            this._typingFormat = new(this.Document, selection, mask, desired & mask, "", this.Document, selection, prior);
            this.Notify(this.SelectionChanged, nameof(this.SelectionChanged));
            return true;
        }

        var source = this.Document.Source;
        this.ApplyInlineFormat(style, apply);
        return this.Document.Source != source;
    }

    private void ApplyInlineFormat(MarkdownStyle style, bool apply, bool useHtml = false)
    {
        var selection = this.Selection;
        var doc = this.Document;
        var (tag, marker) = style switch
        {
            MarkdownStyle.Bold => ("strong", "**"),
            MarkdownStyle.Italic => ("em", "*"),
            MarkdownStyle.Strike => ("del", "~~"),
            MarkdownStyle.Code => ("code", "`"),
            MarkdownStyle.Superscript => ("sup", ""),
            MarkdownStyle.Subscript => ("sub", ""),
            _ => ("ins", ""),
        };
        var scripts = (style & MarkdownInlineHtml.Scripts) != 0;
        var parts = doc.Parts.Where(p => p.End > selection.Start && p.Start < selection.End && AcceptsFormatting(p));
        var edits = new List<(int From, int To, string Text, bool Opening)>();
        foreach (var part in parts)
        {
            var left = Math.Max(0, selection.Start - part.Start);
            var right = Math.Min(part.Length, selection.End - part.Start);
            if (style == MarkdownStyle.Code && part.UsesHtmlInlines && !this.CanAuthor(MarkdownFeatures.Html))
            {
                continue;
            }

            foreach (var group in part.Markup)
            {
                if (group.Start >= right
                    || group.End <= left
                    || group.OpenEnd <= group.From
                    || group.CloseStart < group.OpenEnd
                    || group.CloseStart >= group.To
                    || group.To > doc.Source.Length)
                {
                    continue;
                }

                if (style == MarkdownStyle.Code && group.IsCodeSpan)
                {
                    if (!apply)
                    {
                        var start = Math.Max(group.Start, left);
                        var end = Math.Min(group.End, right);
                        var plain = this.CodeToProse(part.Text[start..end], part);
                        edits.Add(
                            (group.From, group.To,
                                WriteCode(part.Text[group.Start..start], part) + plain + WriteCode(part.Text[end..group.End], part),
                                false));
                    }

                    continue;
                }

                var opening = doc.Source[group.From..group.OpenEnd];
                var name = MarkdownInlineHtml.Name(opening);
                var existing = MarkdownInlineHtml.OpeningStyle(opening);
                if (existing == style ? apply : !apply || !scripts || (existing & MarkdownInlineHtml.Scripts) == 0)
                {
                    continue;
                }

                // Keep a neutral boundary only around equations that would touch an adjacent word.
                if (!apply && part.HasMath && this.CanAuthor(MarkdownFeatures.Html))
                {
                    var before = group.From > 0 && char.IsLetterOrDigit(doc.Source[group.From - 1]);
                    var after = group.To < doc.Source.Length && char.IsLetterOrDigit(doc.Source[group.To]);
                    foreach (var run in part.RunsIn(group.Start, group.End))
                    {
                        if (run.Math is not null && left <= run.Start && right >= run.Start + run.Text.Length
                            && (before && run.From == group.OpenEnd || after && run.To == group.CloseStart))
                        {
                            edits.Add((run.From, run.From, "<span>", true));
                            edits.Add((run.To, run.To, "</span>", false));
                        }
                    }
                }

                var closing = doc.Source[group.CloseStart..group.To];
                edits.Add((group.From, group.OpenEnd, "", false));
                edits.Add((group.CloseStart, group.To, "", false));
                if (name.Length == 0 && opening[0] == '_')
                {
                    opening = closing = new string('*', opening.Length);
                }

                if (useHtml && name.Length == 0)
                {
                    opening = "<" + tag + ">";
                    closing = "</" + tag + ">";
                }

                Wrap(group.Start, Math.Min(left, group.End), opening, closing, null);
                if (name.Length > 0 && group.Start < left && right < group.End)
                {
                    opening = MarkdownHtmlList.ContinuationOpening(opening, name, null, true);
                }

                Wrap(Math.Max(right, group.Start), group.End, opening, closing, null);
            }

            if (apply)
            {
                if (style == MarkdownStyle.Code && !part.UsesHtmlInlines && !useHtml)
                {
                    this.AddCodeSpans(part, left, right, edits);
                }
                else
                {
                    var html = useHtml || part.UsesHtmlInlines || marker.Length == 0;
                    Wrap(left, right, html ? "<" + tag + ">" : marker, html ? "</" + tag + ">" : marker, style);
                }
            }

            void Wrap(int start, int end, string opening, string closing, MarkdownStyle? skip)
            {
                var spans = new List<(int From, int To)>();
                foreach (var run in part.Runs)
                {
                    var a = Math.Max(start, run.Start);
                    var b = Math.Min(end, run.Start + run.Text.Length);
                    if (a >= b
                        || run.Image is not null
                        || run.Token is not null
                        || run.FootnoteLink is not null
                        || skip is { } already
                        && (run.Style.HasFlag(already) || (already & Emphasis) != 0 && run.Style.HasFlag(MarkdownStyle.Code)))
                    {
                        continue;
                    }

                    var from = CanvasParagraph.SourceAt(run, a - run.Start);
                    var to = CanvasParagraph.SourceAt(run, b - run.Start);
                    if (spans.Count > 0 && spans[^1].To == from)
                    {
                        spans[^1] = (spans[^1].From, to);
                    }
                    else
                    {
                        spans.Add((from, to));
                    }
                }

                foreach (var span in spans)
                {
                    var (from, to) = span;
                    var open = opening;
                    var close = closing;
                    if (open[0] is '*' or '_' or '~')
                    {
                        while (from < to && char.IsWhiteSpace(doc.Source[from]))
                        {
                            from++;
                        }

                        while (to > from && char.IsWhiteSpace(doc.Source[to - 1]))
                        {
                            to--;
                        }

                        if (from == to)
                        {
                            continue;
                        }
                    }

                    // A Markdown code span must close before an HTML tag can take effect.
                    var code = part.Markup.FirstOrDefault(g => g.IsCodeSpan && g.OpenEnd <= from && to <= g.CloseStart);
                    if (code.To > code.From)
                    {
                        var ticks = doc.Source[code.From..code.OpenEnd].TrimEnd(' ');
                        if (from == code.OpenEnd)
                        {
                            from = code.From;
                        }
                        else
                        {
                            open = ticks + open + ticks;
                        }

                        if (to == code.CloseStart)
                        {
                            to = code.To;
                        }
                        else
                        {
                            close = ticks + close + ticks;
                        }
                    }

                    edits.Add((from, from, open, true));
                    edits.Add((to, to, close, false));
                }
            }
        }

        if (edits.Count == 0)
        {
            return;
        }

        var result = new StringBuilder(doc.Source);
        foreach (var edit in edits.OrderByDescending(e => e.From).ThenByDescending(e => e.To).ThenByDescending(e => e.Opening))
        {
            result.Remove(edit.From, edit.To - edit.From).Insert(edit.From, edit.Text);
        }

        var next = this.Project(result.ToString());
        var escapes = this.FormattingEscapes(edits);
        if (next.Text != doc.Text && apply && doc.Snapshot.Registry?.MathRenderer is not null
            && edits is [{ Opening: true } open, { Opening: false } close])
        {
            // Wrapping a dollar next to a word can turn prose into a complete equation.
            var start = open.From + open.Text.Length;
            var end = close.From + open.Text.Length;
            var selected = doc.Text[selection.Start..selection.End];
            if (selected is ['$', .., '$'] && doc.Source.AsSpan(open.From, close.From - open.From).SequenceEqual(MarkdownLiteral.Escape(selected)))
            {
                escapes = TrackEscapes(escapes, doc.Source[open.From..close.From], start);
            }

            next = this.CompleteEquations(next, start, ref end, ref escapes, out _);
        }

        if (next.Text != doc.Text)
        {
            if (marker.Length != 0 && !useHtml && this.CanAuthor(MarkdownFeatures.Html))
            {
                this.ApplyInlineFormat(style, apply, true);
            }

            return;
        }

        this.Record(doc.Source, next.Source, selection, selection, false, proseEscapes: escapes);
        this.Document = next;
        this.Changed?.Invoke(this, EventArgs.Empty);
    }

    private bool TypeWithFormat(TypingFormat format, string value, bool record, bool joinTyping = true)
    {
        var text = format.Text + value;
        var staged = this.Stage(format.Base, format.Start);
        var code = format.Mask.HasFlag(MarkdownStyle.Code) ? format.Desired.HasFlag(MarkdownStyle.Code) : (bool?)null;
        if (format.Prior is { } prior)
        {
            staged._undo = [prior];
        }

        var trackEscapes = format.Prior is not null || format.Base.Snapshot.Registry?.MathRenderer is not null && text.Contains('$');
        staged.ReplaceSelection(text, false, true, record: trackEscapes, 0, code);
        var end = staged.Selection.Active;
        if (end < text.Length || !staged.Document.Text.AsSpan(end - text.Length, text.Length).SequenceEqual(text))
        {
            return false;
        }

        var caret = staged.Selection;
        staged.Select(end - text.Length, end);
        foreach (var style in new[]
                 {
                     MarkdownStyle.Code, MarkdownStyle.Bold, MarkdownStyle.Italic, MarkdownStyle.Strike, MarkdownStyle.Underline,
                     MarkdownStyle.Superscript, MarkdownStyle.Subscript
                 })
        {
            if (format.Mask.HasFlag(style) && staged.InlineState().Active.HasFlag(style) != format.Desired.HasFlag(style))
            {
                staged.ApplyInlineFormat(style, format.Desired.HasFlag(style));
            }
        }

        var previous = this.Document.Source;
        var before = this.Selection;
        var word = joinTyping && !value.Any(char.IsWhiteSpace);
        if (record)
        {
            if (word && format.LastEdit is { } last && this._undo.Count > 0 && ReferenceEquals(last, this._undo[^1]))
            {
                this._undo = this._undo.RemoveAt(this._undo.Count - 1);
                previous = string.Concat(previous.AsSpan(0, last.At), last.Removed, previous.AsSpan(last.At + last.Added.Length));
                before = last.Before;
            }

            this.Record(previous, staged.Document.Source, before, caret, false,
                proseEscapes: staged._undo.Count > 0 ? staged._undo[^1].ProseEscapes : null);
        }

        this.Document = staged.Document;
        this.Selection = caret;
        this._typingFormat = format with
        {
            Text = text, Current = staged.Document, Caret = caret, LastEdit = record && word ? this._undo[^1] : null
        };
        this.Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private sealed record TypingFormat(
        MarkdownCanvasDocument Base,
        CanvasSelection Start,
        MarkdownStyle Mask,
        MarkdownStyle Desired,
        string Text,
        MarkdownCanvasDocument Current,
        CanvasSelection Caret,
        Edit? Prior,
        Edit? LastEdit = null);
}
