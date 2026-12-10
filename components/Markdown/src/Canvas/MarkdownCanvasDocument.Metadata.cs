// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Markdig.Extensions.Tables;
using YamlDotNet.Core;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasDocument
{
    internal static CanvasTable AddMetadataTable(MarkdownYamlMap mapping, List<CanvasParagraph> parts, string source, int from, int to)
    {
        var table = new CanvasTable(from, to) { IsFrontMatter = true };
        var first = parts.Count;
        for (var row = 0; row < mapping.Fields.Count; row++)
        {
            var (key, value) = mapping.Fields[row];
            AddCell(table, key, row, 0, true);
            AddCell(table, value, row, 1, false);
        }

        table.PartCount = parts.Count - first;
        return table;

        void AddCell(CanvasTable owner, MarkdownYamlValue value, int row, int column, bool header)
        {
            var cell = new CanvasTableCell(owner, value.From, value.To, row, column, header) { Alignment = TableColumnAlign.Left };
            owner.Cells.Add(cell);
            if (value is MarkdownYamlMap { Fields.Count: > 0 } or MarkdownYamlSequence { Items.Count: > 0 })
            {
                var nested = new CanvasTable(value.From, value.To)
                {
                    IsFrontMatter = true, ParentCell = cell, HasHeaderRow = value is MarkdownYamlMap
                };
                cell.Content.Add(nested);
                var start = parts.Count;
                if (value is MarkdownYamlMap map)
                {
                    for (var i = 0; i < map.Fields.Count; i++)
                    {
                        AddCell(nested, map.Fields[i].Key, 0, i, true);
                    }

                    for (var i = 0; i < map.Fields.Count; i++)
                    {
                        AddCell(nested, map.Fields[i].Value, 1, i, false);
                    }
                }
                else if (value is MarkdownYamlSequence sequence)
                {
                    for (var i = 0; i < sequence.Items.Count; i++)
                    {
                        AddCell(nested, sequence.Items[i], 0, i, false);
                    }
                }

                nested.PartCount = parts.Count - start;
                return;
            }

            var scalar = value as MarkdownYamlScalar;
            var text = scalar?.Text ?? (value is MarkdownYamlMap ? "{}" : "[]");
            var part = new CanvasParagraph(value.From, value.To) { Cell = cell, MetadataScalar = scalar, Alignment = cell.Alignment };
            if (scalar is null)
            {
                part.Add(text, value.From, value.To, MarkdownStyle.Plain);
            }
            else
            {
                AddScalarText(part, scalar, source);
            }

            part.Seal();
            cell.Content.Add(part);
            parts.Add(part);
        }
    }

    private static void AddScalarText(CanvasParagraph part, MarkdownYamlScalar scalar, string source)
    {
        var from = scalar.From;
        var limit = scalar.To;
        if (scalar.Style is ScalarStyle.DoubleQuoted or ScalarStyle.SingleQuoted && limit - from >= 2)
        {
            from++;
            limit--;
        }

        part.Insertion = from;
        var raw = source.AsSpan(from, limit - from);
        if (raw.SequenceEqual(scalar.Text))
        {
            part.Add(scalar.Text, from, limit, MarkdownStyle.Plain);
            return;
        }

        if (scalar.Style is ScalarStyle.Folded or ScalarStyle.Literal)
        {
            var firstLine = raw.IndexOfAny('\r', '\n');
            if (firstLine >= 0)
            {
                from += firstLine + 1;
            }
        }

        for (var i = 0; i < scalar.Text.Length;)
        {
            var old = from;
            var length = 1;
            if (from < limit && scalar.Style == ScalarStyle.DoubleQuoted && source[from] == '\\' && from + 1 < limit)
            {
                var escape = source[from + 1];
                from = Math.Min(limit, from + (escape switch { 'x' => 4, 'u' => 6, 'U' => 10, _ => 2 }));
                if (escape == 'U' && char.IsHighSurrogate(scalar.Text[i]) && i + 1 < scalar.Text.Length)
                {
                    length = 2;
                }
            }
            else if (from + 1 < limit && scalar.Style == ScalarStyle.SingleQuoted && source.AsSpan(from, 2).SequenceEqual("''"))
            {
                from += 2;
            }
            else
            {
                var offset = source.AsSpan(from, limit - from).IndexOf(scalar.Text[i]);
                if (offset >= 0)
                {
                    from += offset;
                    old = from;
                    while (i + length < scalar.Text.Length
                           && from + length < limit
                           && source[from + length] == scalar.Text[i + length]
                           && source[from + length] is not ('\\' or '\'' or '\r' or '\n'))
                    {
                        length++;
                    }

                    from += length;
                }
            }

            part.Add(scalar.Text.Substring(i, length), old, from, MarkdownStyle.Plain);
            i += length;
        }
    }
}
