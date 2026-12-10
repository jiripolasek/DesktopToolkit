// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;
using System.Text;
using Markdig.Extensions.Yaml;
using YamlDotNet.Core;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasSession
{
    internal bool ChangeMetadataField(CanvasParagraph part, bool add)
    {
        return this.Execute(draft => draft.ChangeMetadataFieldCore(part, add));
    }

    private bool ChangeMetadataFieldCore(CanvasParagraph part, bool add)
    {
        var doc = this.Document;
        if (!this.CanAuthor(MarkdownFeatures.FrontMatter)
            || !doc.Parts.Contains(part)
            || part.Cell is not { } cell
            || doc.Snapshot.SyntaxTree?.FirstOrDefault() is not YamlFrontMatterBlock block
            || MarkdownFrontMatter.Mapping(block) is not { } map)
        {
            return false;
        }

        while (cell.Table.ParentCell is { } parent)
        {
            cell = parent;
        }

        if (!cell.Table.IsFrontMatter || cell.Row >= map.Fields.Count)
        {
            return false;
        }

        var (key, value) = map.Fields[cell.Row];
        var at = 0;
        var end = 0;
        var replacement = "";
        var select = cell.Row;
        if (add)
        {
            var name = "field";
            for (var i = 2; map.Fields.Any(f => f.Key.Text == name); i++)
            {
                name = "field" + i.ToString(CultureInfo.InvariantCulture);
            }

            at = end = map.Flow ? map.To - 1 : MarkdownFrontMatter.Body(block, doc.Source).End;
            if (map.Flow)
            {
                var comma = doc.Source.AsSpan(map.From, at - map.From).TrimEnd().EndsWith(",");
                replacement = (comma ? " " : ", ") + name + ": ''";
            }
            else
            {
                replacement = name + ": " + doc.Newline;
            }

            select = map.Fields.Count;
        }
        else if (map.Fields.Count == 1)
        {
            end = doc.AfterFrontMatter(block);
            this.Splice(block.Span.Start, end, "");
            return true;
        }
        else if (map.Flow)
        {
            var last = cell.Row + 1 == map.Fields.Count;
            at = last ? ContentEnd(map.Fields[cell.Row - 1].Value) : key.From;
            end = last ? ContentEnd(value) : map.Fields[cell.Row + 1].Key.From;
        }
        else
        {
            at = doc.LineStart(key.From);
            end = ContentEnd(value);
            while (end > at && doc.Source[end - 1] is '\r' or '\n')
            {
                end--;
            }

            end = doc.LineEnd(end);
            if (end < doc.Source.Length)
            {
                end += doc.Source.AsSpan(end).StartsWith("\r\n") ? 2 : 1;
            }
        }

        if (at < 0 || end < at || end > doc.Source.Length)
        {
            return false;
        }

        var updated = this.Project(doc.Source.Remove(at, end - at).Insert(at, replacement));
        if (updated.Snapshot.SyntaxTree?.FirstOrDefault() is not YamlFrontMatterBlock nextBlock
            || MarkdownFrontMatter.Mapping(nextBlock) is not { } nextMap
            || nextMap.Fields.Count != map.Fields.Count + (add ? 1 : -1))
        {
            return false;
        }

        var target = updated.Parts[0].TableRoot?.CellAt(Math.Min(select, nextMap.Fields.Count - 1), 0)?.FirstPart;
        if (target is null)
        {
            return false;
        }

        var after = new CanvasSelection(target.Start, add ? target.End : target.Start);
        this.Record(doc.Source, updated.Source, this.Selection, after, false);
        this.Document = updated;
        this.Selection = after;
        this.Changed?.Invoke(this, EventArgs.Empty);
        return true;

        static int ContentEnd(MarkdownYamlValue node)
        {
            return node switch
            {
                MarkdownYamlMap { Flow: false, Fields.Count: > 0 } group => ContentEnd(group.Fields[^1].Value),
                MarkdownYamlSequence { Flow: false, Items.Count: > 0 } list => ContentEnd(list.Items[^1]),
                _ => node.To,
            };
        }
    }

    internal bool ReplaceFrontMatter(string body)
    {
        return this.Execute(draft => draft.ReplaceFrontMatterCore(body));
    }

    private bool ReplaceFrontMatterCore(string body)
    {
        if (!this.Document.ShowFrontMatter
            || !this.CanAuthor(MarkdownFeatures.FrontMatter)
            || this.Document.Snapshot.SyntaxTree?.FirstOrDefault() is not YamlFrontMatterBlock block)
        {
            return false;
        }

        var doc = this.Document;
        var (start, end) = MarkdownFrontMatter.Body(block, doc.Source);
        var replacement = body.ReplaceLineEndings(doc.Newline);
        if (!replacement.EndsWith(doc.Newline, StringComparison.Ordinal))
        {
            replacement += doc.Newline;
        }

        var proposed = string.Concat(doc.Source.AsSpan(0, start), replacement, doc.Source.AsSpan(end));
        var updated = this.Project(proposed);
        if (updated.Snapshot.SyntaxTree?.FirstOrDefault() is not YamlFrontMatterBlock header
            || header.Span.End != block.Span.End + proposed.Length - doc.Source.Length
            || MarkdownFrontMatter.Mapping(header) is null && !MarkdownFrontMatter.IsValidMapping(replacement))
        {
            return false;
        }

        if (proposed != doc.Source)
        {
            this.Splice(start, end, replacement, caretSource: start);
        }

        return true;
    }

    private bool FrontMatterAllowsEdit(CanvasParagraph part, CanvasSelection range)
    {
        var root = part.TableRoot;
        if (root?.IsFrontMatter != true && part.Block?.Syntax is not YamlFrontMatterBlock)
        {
            return true;
        }

        if (!this.CanAuthor(MarkdownFeatures.FrontMatter))
        {
            return false;
        }

        if (root?.IsFrontMatter != true)
        {
            return true;
        }

        return !range.Empty && range.Start == root.FirstPart.Start && range.End >= root.LastPart.End
               || part.MetadataScalar is not null && range.End <= part.End;
    }

    private int ReplaceMetadataSelection(CanvasParagraph part, string value, bool markdown, bool typing, bool record, int trackedSource)
    {
        var doc = this.Document;
        var before = this.Selection;
        if (!this.FrontMatterAllowsEdit(part, before))
        {
            return trackedSource;
        }

        var root = part.TableRoot!;
        if (before.Start == root.FirstPart.Start && before.End >= root.LastPart.End && !before.Empty)
        {
            var stop = root.SourceEnd;
            if (before.End > root.LastPart.End)
            {
                var last = doc.PartAt(before.End);
                stop = last.SourceAt(before.End - last.Start, true);
            }
            else if (value.Length == 0 && part.Block?.Syntax is YamlFrontMatterBlock header)
            {
                stop = doc.AfterFrontMatter(header);
            }

            var replacement = markdown ? value : MarkdownLiteral.Escape(value).ReplaceLineEndings(doc.Newline);
            this.Splice(root.SourceStart, stop, replacement);
            return trackedSource;
        }

        var scalar = part.MetadataScalar!;
        value = value.ReplaceLineEndings("\n");
        var left = before.Start - part.Start;
        var right = before.End - part.Start;
        var text = string.Concat(part.Text.AsSpan(0, left), value, part.Text.AsSpan(right));
        if (text == part.Text)
        {
            return trackedSource;
        }

        var expected = string.Concat(doc.Text.AsSpan(0, before.Start), value, doc.Text.AsSpan(before.End));
        var raw = doc.Source[scalar.From..scalar.To];
        MarkdownCanvasDocument? next = null;
        var from = part.SourceAt(left) - scalar.From;
        var to = (right == left ? part.SourceAt(left) : part.SourceAt(right, true)) - scalar.From;
        if (from >= 0 && to >= from && to <= raw.Length && scalar.Style != ScalarStyle.Any)
        {
            var insert = scalar.Style switch
            {
                ScalarStyle.DoubleQuoted => Quote(value)[1..^1],
                ScalarStyle.SingleQuoted => value.Replace("'", "''", StringComparison.Ordinal),
                _ => value,
            };
            next = TryWrite(raw[..from] + insert + raw[to..]);
        }

        next ??= TryWrite(WriteScalar(scalar, raw, text, doc.Newline));
        if (next is null)
        {
            var fallback = Quote(text);
            if (scalar.Style is ScalarStyle.Literal or ScalarStyle.Folded)
            {
                var firstLine = raw.AsSpan().IndexOfAny('\r', '\n');
                var comment = firstLine < 0 ? -1 : raw.AsSpan(0, firstLine).IndexOf('#');
                if (comment >= 0)
                {
                    fallback += " " + raw[comment..firstLine];
                }

                if (raw.EndsWith('\n') || raw.EndsWith('\r'))
                {
                    fallback += doc.Newline;
                }
            }

            next = TryWrite(fallback);
        }

        if (next is null)
        {
            return trackedSource;
        }

        var caret = before.Start + value.Length;
        var after = new CanvasSelection(caret, caret);
        if (record)
        {
            this.Record(doc.Source, next.Source, before, after, typing && !value.Any(char.IsWhiteSpace));
        }

        if (trackedSource >= scalar.To)
        {
            trackedSource += next.Source.Length - doc.Source.Length;
        }

        this.Document = next;
        this.Selection = after;
        this.Changed?.Invoke(this, EventArgs.Empty);
        return trackedSource;

        MarkdownCanvasDocument? TryWrite(string replacement)
        {
            if (raw.Length == 0 && scalar.From > 0 && !char.IsWhiteSpace(doc.Source[scalar.From - 1]))
            {
                replacement = " " + replacement;
            }

            var candidate = this.Project(string.Concat(doc.Source.AsSpan(0, scalar.From), replacement, doc.Source.AsSpan(scalar.To)));
            return candidate.Text == expected
                   && candidate.Parts.Count == doc.Parts.Count
                   && candidate.Parts[doc.Parts.IndexOf(part)].MetadataScalar?.Text == text
                ? candidate
                : null;
        }
    }

    private static string WriteScalar(MarkdownYamlScalar scalar, string original, string text, string newline)
    {
        if (scalar.Style is ScalarStyle.Folded or ScalarStyle.Literal)
        {
            var line = original.AsSpan().IndexOfAny('\r', '\n');
            if (line >= 0)
            {
                var bodyAt = line + (original.AsSpan(line).StartsWith("\r\n") ? 2 : 1);
                var indentEnd = bodyAt;
                while (indentEnd < original.Length && original[indentEnd] == ' ')
                {
                    indentEnd++;
                }

                var indent = original[bodyAt..indentEnd];
                var comment = original.AsSpan(0, line).IndexOf('#');
                var end = text.EndsWith('\n') ? text.EndsWith("\n\n", StringComparison.Ordinal) ? "|+" : "|" : "|-";
                var lines = text.EndsWith('\n') ? text[..^1] : text;
                return end
                       + (comment < 0 ? "" : " " + original[comment..line])
                       + newline
                       + indent
                       + lines.Replace("\n", newline + indent, StringComparison.Ordinal)
                       + newline;
            }
        }

        if (scalar.Style == ScalarStyle.Plain
            && text.Length > 0
            && text == text.Trim()
            && !text.Any(char.IsControl)
            && !"-?:,[]{}#&*!|>'\"%@\x60".Contains(text[0])
            && text.IndexOfAny([',', '[', ']', '{', '}']) < 0
            && !text.Contains(": ", StringComparison.Ordinal)
            && !text.Contains(" #", StringComparison.Ordinal)
            && !text.EndsWith(':'))
        {
            return text;
        }

        if (scalar.Style == ScalarStyle.SingleQuoted && !text.Any(char.IsControl))
        {
            return "'" + text.Replace("'", "''", StringComparison.Ordinal) + "'";
        }

        return Quote(text);
    }

    private static string Quote(string text)
    {
        var result = new StringBuilder("\"");
        foreach (var ch in text)
        {
            switch (ch)
            {
                case '\\': result.Append(@"\\"); break;
                case '"': result.Append("\\\""); break;
                case '\n': result.Append(@"\n"); break;
                case '\r': result.Append(@"\r"); break;
                case '\t': result.Append(@"\t"); break;
                default:
                    if (char.IsControl(ch) || ch is '\u2028' or '\u2029')
                    {
                        result.Append(@"\u").Append(((int)ch).ToString("X4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        result.Append(ch);
                    }

                    break;
            }
        }

        return result.Append('"').ToString();
    }
}
