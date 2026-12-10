// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Text.RegularExpressions;
using HtmlAgilityPack;

namespace JPSoftworks.DesktopToolkit.Controls;

internal enum TableChange { Insert, Delete, Move }

internal sealed class MarkdownCanvasTableEdit
{
    private readonly MarkdownCanvasDocument _doc;
    private readonly CanvasTable _table;
    private readonly IReadOnlyList<CanvasTableCell> _cells;
    private readonly IReadOnlyList<CanvasTableRow> _rows;
    private readonly bool _hasEmptySlots;
    private readonly int _end;

    internal int Rows { get; }

    internal int Columns { get; }

    internal MarkdownCanvasTableEdit(MarkdownCanvasDocument doc, CanvasTable table)
    {
        this._doc = doc;
        this._table = table;
        this._cells = table.Cells;
        this._end = table.SourceEnd;
        while (this._end > table.SourceStart && doc.Source[this._end - 1] is '\r' or '\n')
        {
            this._end--;
        }

        this._rows = table.HtmlRows;
        this.Rows = table.Syntax?.Count ?? this._rows.Count;
        this.Columns = this._cells.Select(p => p.Column + p.ColumnSpan).DefaultIfEmpty().Max();
        this._hasEmptySlots = this._cells.Sum(c => (long)c.RowSpan * c.ColumnSpan) < (long)this.Rows * this.Columns;
    }

    internal bool CanMove(TablePart axis, int index)
    {
        if (this._table.IsFrontMatter)
        {
            return false;
        }

        var row = axis == TablePart.Row;
        if (row && index == 0 && this._table.HasHeaderRow)
        {
            return false;
        }

        var count = row ? this.Rows : this.Columns;
        for (var target = 0; target < count; target++)
        {
            if (this.CanChange(axis, TableChange.Move, index, target))
            {
                return true;
            }
        }

        return false;
    }

    internal bool CanChange(TablePart axis, TableChange change, int index, int target)
    {
        if (this._table.IsFrontMatter)
        {
            return false;
        }

        var row = axis == TablePart.Row;
        var count = row ? this.Rows : this.Columns;
        var first = row && this._table.HasHeaderRow ? 1 : 0;
        if (index < 0 || index >= count)
        {
            return false;
        }

        if (change == TableChange.Insert)
        {
            return target >= first
                   && target <= count
                   && MarkdownContentLimits.FitsTable(row ? this.Rows + 1 : this.Rows, row ? this.Columns : this.Columns + 1);
        }

        if (index < first)
        {
            return false;
        }

        if (change == TableChange.Delete)
        {
            return count > 1;
        }

        if (target < first || target >= count || index == target)
        {
            return false;
        }

        if (this._table.Syntax is not null)
        {
            return true;
        }

        if (row && this._rows.Count > 0 && this._rows[index].Group != this._rows[target].Group)
        {
            return false;
        }

        foreach (var cell in this._cells)
        {
            var start = row ? cell.Row : cell.Column;
            var span = row ? cell.RowSpan : cell.ColumnSpan;
            var moved = Moved(start, index, target);
            if (row && Math.Min(cell.RequestedRowSpan, this._rows[start].Group - moved) != span)
            {
                return false;
            }

            for (var i = 1; i < span; i++)
            {
                if (Moved(start + i, index, target) != moved + i)
                {
                    return false;
                }
            }
        }

        return row || !this._hasEmptySlots || this.CanPlaceMovedColumns(index, target);
    }

    private bool CanPlaceMovedColumns(int from, int to)
    {
        var occupiedUntil = new int[this.Columns];
        foreach (var row in this._cells.GroupBy(c => c.Row))
        {
            var column = 0;
            foreach (var cell in row.OrderBy(c => Moved(c.Column, from, to)))
            {
                while (column < this.Columns && occupiedUntil[column] > cell.Row)
                {
                    column++;
                }

                if (column != Moved(cell.Column, from, to))
                {
                    return false;
                }

                for (var i = 0; i < cell.ColumnSpan; i++)
                {
                    occupiedUntil[column++] = cell.Row + cell.RowSpan;
                }
            }
        }

        return true;
    }

    private static int Moved(int i, int from, int to)
    {
        return i == from ? to : from < i && i <= to ? i - 1 : to <= i && i < from ? i + 1 : i;
    }

    internal string? Change(TablePart axis, TableChange change, int index, int target)
    {
        if (!this.CanChange(axis, change, index, target))
        {
            return null;
        }

        if (this._rows.Count > 0)
        {
            return this.ChangeHtml(axis, change, index, target);
        }

        var raw = this._doc.Source[this._table.SourceStart..this._end];
        var tokens = Regex.Split(raw, "(\r\n|\r|\n)");
        var lines = tokens.Where((_, i) => i % 2 == 0).ToList();
        if (lines.Count != this.Rows + 1)
        {
            return null;
        }

        if (axis == TablePart.Row)
        {
            if (change == TableChange.Delete)
            {
                lines.RemoveAt(index + 1);
            }
            else if (change == TableChange.Move)
            {
                var moved = lines[index + 1];
                lines.RemoveAt(index + 1);
                lines.Insert(target + 1, moved);
            }
            else
            {
                var template = lines[Math.Min(target + 1, lines.Count - 1)];
                var fields = new PipeRow(template);
                lines.Insert(target + 1, fields.Prefix + "| " + string.Join(" | ", Enumerable.Repeat("", this.Columns)) + " |");
            }
        }
        else
        {
            for (var i = 0; i < lines.Count; i++)
            {
                var row = new PipeRow(lines[i]);
                while (row.Fields.Count < this.Columns)
                {
                    row.Fields.Add(" ");
                }

                if (change == TableChange.Delete)
                {
                    row.Fields.RemoveAt(index);
                }
                else if (change == TableChange.Insert)
                {
                    row.Fields.Insert(target, i == 1 ? " --- " : "  ");
                }
                else
                {
                    var field = row.Fields[index];
                    row.Fields.RemoveAt(index);
                    row.Fields.Insert(target, field);
                }

                lines[i] = row.Serialize();
            }
        }

        var result = new System.Text.StringBuilder(lines[0]);
        for (var i = 1; i < lines.Count; i++)
        {
            result.Append(2 * i - 1 < tokens.Length ? tokens[2 * i - 1] : this._doc.Newline).Append(lines[i]);
        }

        return this._doc.Source[..this._table.SourceStart] + result + this._doc.Source[this._end..];
    }

    internal string? ExpandPipeTable(int rows, int columns)
    {
        if (this._table.Syntax is null
            || !MarkdownContentLimits.FitsTable(rows, columns)
            || this._hasEmptySlots
            || this._cells.Any(cell => cell.FirstPart.Prefix.Length != 0))
        {
            return null;
        }

        var raw = this._doc.Source[this._table.SourceStart..this._end];
        var tokens = Regex.Split(raw, "(\r\n|\r|\n)");
        if (tokens.Length != 2 * this.Rows + 1)
        {
            return null;
        }

        if (columns > this.Columns)
        {
            for (var token = 0; token < tokens.Length; token += 2)
            {
                var line = new PipeRow(tokens[token]);
                if (line.Fields.Count != this.Columns)
                {
                    return null;
                }

                line.Fields.AddRange(Enumerable.Repeat(token == 2 ? " --- " : "  ", columns - this.Columns));
                tokens[token] = line.Serialize();
            }
        }

        var result = new System.Text.StringBuilder(this._doc.Source[..this._table.SourceStart]);
        foreach (var token in tokens)
        {
            result.Append(token);
        }

        if (rows > this.Rows)
        {
            var newline = tokens[^2];
            var prefix = new PipeRow(tokens[^1]).Prefix;
            var emptyRow = prefix + "| " + string.Join(" | ", Enumerable.Repeat("", columns)) + " |";
            for (var row = this.Rows; row < rows; row++)
            {
                result.Append(newline).Append(emptyRow);
            }
        }

        return result.Append(this._doc.Source.AsSpan(this._end)).ToString();
    }

    private string ChangeHtml(TablePart axis, TableChange change, int index, int target)
    {
        var source = this._doc.Source;
        var edits = new List<(int Start, int End, string Value)>();

        string Raw(CanvasTableCell cell)
        {
            return source[cell.From..cell.To];
        }

        string Empty(int row)
        {
            return this._rows[row].HeaderGroup
                   || this._cells.Any(p => p.Row == row) && this._cells.Where(p => p.Row == row).All(p => p.HeaderCell)
                ? "<th></th>"
                : "<td></td>";
        }

        if (axis == TablePart.Row && change == TableChange.Move)
        {
            var node = this._rows[index].Tag;
            var at = target < index ? this._rows[target].Tag.From : this._rows[target].Tag.To;
            edits.Add((at, at, source[node.From..node.To]));
            edits.Add((node.From, node.To, ""));
        }
        else if (axis == TablePart.Row && change == TableChange.Insert)
        {
            var row = Math.Min(target, this.Rows - 1);
            var spans = this._cells.Where(p =>
                    p.Row < target
                    && this._rows[p.Row].Group == this._rows[row].Group
                    && (p.Row + p.RowSpan > target || target == this.Rows && p.Row + p.RowSpan == target && p.RequestedRowSpan > p.RowSpan))
                .ToArray();
            foreach (var cell in spans)
            {
                edits.Add((cell.From, cell.To, ResizeSpan(cell, "rowspan", cell.RowSpan + 1)));
            }

            var count = this.Columns - spans.Sum(p => p.ColumnSpan);
            var at = target == this.Rows ? this._rows[^1].Tag.To : this._rows[target].Tag.From;
            edits.Add((at, at, "<tr>" + string.Concat(Enumerable.Repeat(Empty(row), count)) + "</tr>"));
        }
        else if (axis == TablePart.Row)
        {
            foreach (var cell in this._cells.Where(p => p.Row <= index && p.Row + p.RowSpan > index && p.RowSpan > 1))
            {
                var value = ResizeSpan(cell, "rowspan", cell.RowSpan - 1);
                if (cell.Row < index)
                {
                    edits.Add((cell.From, cell.To, value));
                }
                else
                {
                    var at = this._cells.FirstOrDefault(p => p.Row == index + 1 && p.Column > cell.Column)?.From
                             ?? this._rows[index + 1].Tag.CloseStart;
                    edits.Add((at, at, value));
                }
            }

            edits.Add((this._rows[index].Tag.From, this._rows[index].Tag.To, ""));
        }
        else if (change == TableChange.Move)
        {
            foreach (var row in this._cells.GroupBy(p => p.Row))
            {
                var sorted = row.OrderBy(p => Moved(p.Column, index, target)).ToArray();
                var i = 0;
                foreach (var cell in row)
                {
                    var other = sorted[i++];
                    if (other != cell)
                    {
                        edits.Add((cell.From, cell.To, Raw(other)));
                    }
                }
            }
        }
        else if (change == TableChange.Delete)
        {
            foreach (var cell in this._cells.Where(p => p.Column <= index && p.Column + p.ColumnSpan > index))
            {
                edits.Add((cell.From, cell.To, cell.ColumnSpan == 1 ? "" : ResizeSpan(cell, "colspan", cell.ColumnSpan - 1)));
            }
        }
        else
        {
            var spans = this._cells.Where(p => p.Column < target && p.Column + p.ColumnSpan > target).ToArray();
            foreach (var cell in spans)
            {
                edits.Add((cell.From, cell.To, ResizeSpan(cell, "colspan", cell.ColumnSpan + 1)));
            }

            for (var row = 0; row < this.Rows; row++)
            {
                if (spans.Any(p => p.Row <= row && row < p.Row + p.RowSpan))
                {
                    continue;
                }

                var at = this._cells.FirstOrDefault(p => p.Row == row && p.Column >= target)?.From ?? this._rows[row].Tag.CloseStart;
                edits.Add((at, at, Empty(row)));
            }
        }

        var result = new System.Text.StringBuilder(source);
        foreach (var edit in edits.AsEnumerable().Reverse().OrderByDescending(e => e.Start).ThenByDescending(e => e.End))
        {
            result.Remove(edit.Start, edit.End - edit.Start).Insert(edit.Start, edit.Value);
        }

        return result.ToString();

        string ResizeSpan(CanvasTableCell cell, string name, int size)
        {
            var field = Raw(cell);
            var attribute = HtmlNode.CreateNode(source[cell.From..cell.OpenEnd]).Attributes[name];
            if (attribute is null || name == "rowspan" && cell.RequestedRowSpan > cell.RowSpan)
            {
                return field;
            }

            var at = attribute.ValueStartIndex;
            return field.Remove(at, attribute.ValueLength).Insert(at, size.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
    }

    private sealed class PipeRow
    {
        private readonly bool _leadingPipe;
        private readonly bool _trailingPipe;
        private readonly string _suffix = "";

        internal string Prefix { get; }

        internal List<string> Fields { get; } = [];

        internal PipeRow(string line)
        {
            var start = 0;
            while (start < line.Length && line[start] is ' ' or '\t' or '>')
            {
                start++;
            }

            this.Prefix = line[..start];
            var end = line.Length;
            while (end > start && line[end - 1] is ' ' or '\t')
            {
                end--;
            }

            this._suffix = line[end..];
            this._leadingPipe = start < end && line[start] == '|';
            if (this._leadingPipe)
            {
                start++;
            }

            var field = start;
            var slashes = 0;
            for (var i = start; i < end; i++)
            {
                if (line[i] == '|' && slashes % 2 == 0)
                {
                    this.Fields.Add(line[field..i]);
                    field = i + 1;
                    this._trailingPipe = field == end;
                }

                slashes = line[i] == '\\' ? slashes + 1 : 0;
            }

            if (!this._trailingPipe)
            {
                this.Fields.Add(line[field..end]);
            }
        }

        internal string Serialize()
        {
            var frame = this.Fields.Count == 1 || string.IsNullOrWhiteSpace(this.Fields[0]) || string.IsNullOrWhiteSpace(this.Fields[^1]);
            return this.Prefix
                   + (this._leadingPipe || frame ? "|" : "")
                   + string.Join("|", this.Fields)
                   + (this._trailingPipe || frame ? "|" : "")
                   + this._suffix;
        }
    }
}
