// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;
using System.Net;
using System.Text;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed class MarkdownTableClipboard
{
    private static readonly Field Covered = new("", "", [], false, 0, 0);

    private static readonly (MarkdownStyle Flag, string Tag)[] Formats =
    [
        (MarkdownStyle.Code, "code"), (MarkdownStyle.Bold, "strong"), (MarkdownStyle.Italic, "em"),
        (MarkdownStyle.Strike, "s"), (MarkdownStyle.Underline, "u"), (MarkdownStyle.Superscript, "sup"), (MarkdownStyle.Subscript, "sub"),
    ];

    private readonly Field?[,] _fields;
    private readonly int _rows;
    private readonly int _columns;

    private MarkdownTableClipboard(int rows, int columns)
    {
        this._rows = rows;
        this._columns = columns;
        this._fields = new Field?[rows, columns];
    }

    // A selection whose ends sit in different cells of one table covers the rectangle between them.
    internal static CanvasCellRange? CellRange(MarkdownCanvasDocument doc, CanvasSelection selection)
    {
        if (selection.Empty
            || doc.PartAt(selection.Start).Cell is not { } first
            || doc.PartAt(selection.End).Cell is not { } last
            || first == last)
        {
            return null;
        }

        var table = first.Table;
        while (!Contains(table, last.Table))
        {
            if (table.ParentCell is not { } parent)
            {
                return null;
            }

            table = parent.Table;
        }

        if (table.Root.IsFrontMatter || Owner(first, table) is not { } a || Owner(last, table) is not { } b || a == b)
        {
            return null;
        }

        return new(
            table, Math.Min(a.Row, b.Row), Math.Min(a.Column, b.Column), Math.Max(a.Row + a.RowSpan, b.Row + b.RowSpan),
            Math.Max(a.Column + a.ColumnSpan, b.Column + b.ColumnSpan));
    }

    internal static MarkdownClipboard? Selection(
        MarkdownCanvasDocument doc,
        CanvasSelection selection,
        bool rectangle = false,
        bool wholeDocument = false)
    {
        if (selection.Empty)
        {
            return null;
        }

        var firstPart = doc.PartAt(selection.Start);
        var lastPart = doc.PartAt(selection.End);
        var first = firstPart.CaptionFor ?? firstPart.Table;
        var last = lastPart.CaptionFor ?? lastPart.Table;
        if (first is null || last is null || first.Root != last.Root || first.Root.IsFrontMatter)
        {
            return null;
        }

        var table = first;
        while (!Contains(table, last))
        {
            table = table.ParentCell!.Table;
        }

        var all = selection.Start == table.FirstPart.Start && selection.End == table.LastPart.End;
        if (table.Cells.Count == 0
            || firstPart.Cell == lastPart.Cell && !(wholeDocument && all)
            || !all && (firstPart.CaptionFor is not null || lastPart.CaptionFor is not null))
        {
            return null;
        }

        if (wholeDocument && (doc.Parts[0] != table.FirstPart || doc.Parts[^1] != table.LastPart))
        {
            return null;
        }

        var cells = table.Cells.Where(c => c.LastPart.End >= selection.Start && c.FirstPart.Start <= selection.End);
        if (rectangle && !all)
        {
            var a = Owner(firstPart.Cell, table);
            var b = Owner(lastPart.Cell, table);
            if (a is null || b is null)
            {
                return null;
            }

            return Create(
                doc, table, Math.Min(a.Row, b.Row), Math.Min(a.Column, b.Column), Math.Max(a.Row + a.RowSpan, b.Row + b.RowSpan),
                Math.Max(a.Column + a.ColumnSpan, b.Column + b.ColumnSpan));
        }

        var included = cells.ToArray();
        if (included.Length == 0)
        {
            return null;
        }

        return Create(
            doc, table, included.Min(c => c.Row), included.Min(c => c.Column), included.Max(c => c.Row + c.RowSpan),
            included.Max(c => c.Column + c.ColumnSpan), all ? null : selection, wholeDocument ? doc.Source[doc.BodyStart..] : null);
    }

    private static bool Contains(CanvasTable ancestor, CanvasTable other)
    {
        for (CanvasTable? nested = other; nested is not null; nested = nested.ParentCell?.Table)
        {
            if (ancestor == nested)
            {
                return true;
            }
        }

        return false;
    }

    // The cell of the given table that holds a cell, possibly through nested tables.
    internal static CanvasTableCell? Owner(CanvasTableCell? cell, CanvasTable owner)
    {
        while (cell is not null && cell.Table != owner)
        {
            cell = cell.Table.ParentCell;
        }

        return cell;
    }

    internal static MarkdownClipboard? Scope(MarkdownCanvasDocument doc, CanvasTableCell cell, TablePart axis)
    {
        var table = cell.Table;
        if (table.Root.IsFrontMatter)
        {
            return null;
        }

        var top = axis == TablePart.Row ? cell.Row : 0;
        var left = axis == TablePart.Column ? cell.Column : 0;
        var bottom = axis == TablePart.Row ? top + 1 : table.Cells.Max(c => c.Row + c.RowSpan);
        var right = axis == TablePart.Column ? left + 1 : table.Cells.Max(c => c.Column + c.ColumnSpan);
        return Create(doc, table, top, left, bottom, right);
    }

    private static MarkdownClipboard Create(
        MarkdownCanvasDocument doc,
        CanvasTable table,
        int top,
        int left,
        int bottom,
        int right,
        CanvasSelection? selection = null,
        string? wholeSource = null)
    {
        var result = new MarkdownTableClipboard(bottom - top, right - left);
        var complete = selection is null;
        foreach (var cell in table.Cells)
        {
            var row = Math.Max(top, cell.Row);
            var column = Math.Max(left, cell.Column);
            var endRow = Math.Min(bottom, cell.Row + cell.RowSpan);
            var endColumn = Math.Min(right, cell.Column + cell.ColumnSpan);
            complete &= row == cell.Row
                        && column == cell.Column
                        && endRow == cell.Row + cell.RowSpan
                        && endColumn == cell.Column + cell.ColumnSpan;
            if (row >= endRow
                || column >= endColumn
                || selection is { } selected && (cell.LastPart.End < selected.Start || cell.FirstPart.Start > selected.End))
            {
                continue;
            }

            for (var y = row; y < endRow; y++)
            {
                for (var x = column; x < endColumn; x++)
                {
                    result._fields[y - top, x - left] = Covered;
                }
            }

            var runs = ReadCell(doc, cell, selection);
            var value = string.Concat(runs.Select(r => r.Text));
            var entire = selection is null || selection.Value.Start <= cell.FirstPart.Start && selection.Value.End >= cell.LastPart.End;
            var markdown = table.Syntax is not null && entire
                ? doc.Source[cell.From..cell.To]
                : MarkdownTable.EscapePipes(MarkdownLiteral.Escape(value));
            result._fields[row - top, column - left] = new(value, markdown, runs, cell.HeaderCell, endRow - row, endColumn - column);
        }

        // A pipe table inside a quote or list has container prefixes on its continuation lines.
        var raw = wholeSource
                  ?? (complete && (table.Syntax is null || table.Syntax.Parent is Markdig.Syntax.MarkdownDocument)
                      ?
                      doc.Source[table.SourceStart..table.SourceEnd]
                      : table.Syntax is null
                          ? result.Html(null, null, spreadsheet: false)
                          : result.PipeTable(doc.Newline));
        return new(result.TabSeparated(), raw, Table: result);
    }

    private static List<Run> ReadCell(MarkdownCanvasDocument doc, CanvasTableCell cell, CanvasSelection? selection)
    {
        var runs = new List<Run>();
        CanvasParagraph? previous = null;

        void Append(CanvasParagraph part)
        {
            if (selection is { } selected && (part.End < selected.Start || part.Start > selected.End))
            {
                return;
            }

            if (previous is not null)
            {
                var tab = previous.Table == part.Table && previous.Cell != part.Cell && previous.Row == part.Row;
                runs.Add(new(tab ? "\t" : "\n"));
            }

            previous = part;
            var links = part.Markup.Where(g => g.Address is not null).OrderBy(g => g.Start).ToArray();
            var linkIndex = 0;
            foreach (var run in part.Runs)
            {
                var from = Math.Max(run.Start, (selection?.Start ?? part.Start) - part.Start);
                var to = Math.Min(run.Start + run.Text.Length, (selection?.End ?? part.End) - part.Start);
                if (from >= to)
                {
                    continue;
                }

                while (linkIndex < links.Length && links[linkIndex].End <= from)
                {
                    linkIndex++;
                }

                var address = linkIndex < links.Length && links[linkIndex].Start <= from && to <= links[linkIndex].End
                    ? links[linkIndex].Address
                    : null;
                var text = run.Image?.Label ?? run.Text[(from - run.Start)..(to - run.Start)];
                if (text.Length > 0)
                {
                    var token = run.Token is not null ? doc.Source[run.From..run.To] : null;
                    runs.Add(new(text.Replace('\v', '\n').ReplaceLineEndings("\n"), run.Style, address, token));
                }
            }
        }

        void Visit(CanvasTableCell owner)
        {
            foreach (var content in owner.Content)
            {
                if (content is CanvasParagraph part)
                {
                    Append(part);
                }
                else if (content is CanvasTable nested)
                {
                    if (nested.Caption is not null)
                    {
                        Append(nested.Caption);
                    }

                    foreach (var child in nested.Cells)
                    {
                        Visit(child);
                    }
                }
            }
        }

        Visit(cell);
        return runs;
    }

    private string TabSeparated()
    {
        var text = new StringBuilder();
        for (var row = 0; row < this._rows; row++)
        {
            if (row > 0)
            {
                text.Append("\r\n");
            }

            for (var col = 0; col < this._columns; col++)
            {
                if (col > 0)
                {
                    text.Append('\t');
                }

                var value = this._fields[row, col]?.Text ?? "";
                if (this._columns == 1 && value.Length == 0)
                {
                    text.Append("\"\"");
                }
                else if (value.AsSpan().ContainsAny('\t', '\n', '"'))
                {
                    text.Append('"').Append(value.Replace("\"", "\"\"").ReplaceLineEndings("\r\n")).Append('"');
                }
                else
                {
                    text.Append(value);
                }
            }
        }

        return text.ToString();
    }

    private string PipeTable(string newline)
    {
        var text = new StringBuilder();
        for (var row = 0; row < this._rows; row++)
        {
            if (row > 0)
            {
                text.Append(newline);
            }

            text.Append('|');
            for (var col = 0; col < this._columns; col++)
            {
                text.Append(' ').Append(this._fields[row, col]?.Markdown).Append(" |");
            }

            if (row == 0)
            {
                text.Append(newline).Append('|');
                for (var col = 0; col < this._columns; col++)
                {
                    text.Append(" --- |");
                }
            }
        }

        return text.ToString();
    }

    internal string Html(Uri? location, MarkdownConfiguration? configuration, bool spreadsheet = true, Guid? ownerId = null)
    {
        var html = new StringBuilder("<table>");
        for (var row = 0; row < this._rows; row++)
        {
            html.Append("<tr>");
            for (var col = 0; col < this._columns; col++)
            {
                var cell = this._fields[row, col];
                if (ReferenceEquals(cell, Covered))
                {
                    continue;
                }

                if (cell is null)
                {
                    html.Append("<td></td>");
                    continue;
                }

                var tag = cell.Header ? "th" : "td";
                html.Append('<').Append(tag);
                if (cell.Rows > 1)
                {
                    html.Append(" rowspan=\"").Append(cell.Rows).Append('"');
                }

                if (cell.Columns > 1)
                {
                    html.Append(" colspan=\"").Append(cell.Columns).Append('"');
                }

                if (spreadsheet && !GeneralNumber(cell.Text))
                {
                    html.Append(" style=\"mso-number-format:'\\@'\"");
                }

                html.Append('>');
                AppendCellContent(html, cell.Runs, location, configuration, spreadsheet, ownerId);
                html.Append("</").Append(tag).Append('>');
            }

            html.Append("</tr>");
        }

        return html.Append("</table>").ToString();
    }

    private static void AppendCellContent(
        StringBuilder html,
        List<Run> runs,
        Uri? location,
        MarkdownConfiguration? configuration,
        bool spreadsheet,
        Guid? ownerId)
    {
        for (var start = 0; start < runs.Count;)
        {
            var address = runs[start].Address;
            var end = start + 1;
            while (end < runs.Count && runs[end].Address == address)
            {
                end++;
            }

            var target = address is null ? null : MarkdownSyntax.ClipboardAddress(address, location, false, configuration, ownerId);
            // Excel can link a whole cell only. Other HTML readers keep inline anchors.
            var partial = spreadsheet && (start != 0 || end != runs.Count);
            if (target is not null)
            {
                AppendAnchor("<a href=\"" + WebUtility.HtmlEncode(target) + "\">", partial);
            }

            for (var i = start; i < end; i++)
            {
                var run = runs[i];
                var value = WebUtility.HtmlEncode(spreadsheet ? run.Text : run.TokenSource ?? run.Text)
                    .ReplaceLineEndings(spreadsheet ? "<br style=\"mso-data-placement:same-cell\">" : "<br />");
                foreach (var (flag, name) in Formats)
                {
                    if ((run.Style & flag) != 0)
                    {
                        value = "<" + name + ">" + value + "</" + name + ">";
                    }
                }

                html.Append(value);
            }

            if (target is not null)
            {
                AppendAnchor("</a>", partial);
            }

            start = end;
        }

        void AppendAnchor(string tag, bool partial)
        {
            if (partial)
            {
                html.Append("<![if !excel]>");
            }

            html.Append(tag);
            if (partial)
            {
                html.Append("<![endif]>");
            }
        }
    }

    private static bool GeneralNumber(string text)
    {
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
               && double.IsFinite(number)
               && number.ToString("G", CultureInfo.InvariantCulture) == text
               && text.Count(char.IsAsciiDigit) <= 15;
    }

    private sealed record Run(string Text, MarkdownStyle Style = MarkdownStyle.Plain, string? Address = null, string? TokenSource = null);

    private sealed record Field(string Text, string Markdown, List<Run> Runs, bool Header, int Rows, int Columns);
}

internal readonly record struct CanvasCellRange(CanvasTable Table, int Top, int Left, int Bottom, int Right)
{
    internal bool Contains(CanvasTableCell? cell)
    {
        return MarkdownTableClipboard.Owner(cell, this.Table) is { } owner
               && owner.Row < this.Bottom
               && owner.Row + owner.RowSpan > this.Top
               && owner.Column < this.Right
               && owner.Column + owner.ColumnSpan > this.Left;
    }
}
