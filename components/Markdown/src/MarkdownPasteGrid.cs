// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Text;
using HtmlAgilityPack;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed class MarkdownPasteGrid
{
    private readonly List<string[]> _rows = [];

    internal IReadOnlyList<string[]> Rows => this._rows;

    internal int Columns => this._rows[0].Length;

    internal bool HasLineBreaks => this.Rows.Any(row => row.Any(value => value.AsSpan().ContainsAny('\r', '\n')));

    internal string ToPipeTable(string newline, bool escapeDollars)
    {
        static string Row(IEnumerable<string> fields)
        {
            return "| " + string.Join(" | ", fields) + " |";
        }

        var lines = this.Rows.Select(cells => Row(cells.Select(value => MarkdownTable.EscapePipes(MarkdownLiteral.Escape(value, escapeDollars)))))
            .ToList();
        lines.Insert(1, Row(Enumerable.Repeat("---", this.Columns)));
        return string.Join(newline, lines);
    }

    private bool Add(List<string> row)
    {
        if (row.Count == 0
            || this._rows.Count > 0 && row.Count != this.Columns
            || !MarkdownContentLimits.FitsTable(this._rows.Count + 1, row.Count))
        {
            return false;
        }

        this._rows.Add(row.ToArray());
        return true;
    }

    internal static MarkdownPasteGrid? FromText(string text)
    {
        if (text.Length > MarkdownContentLimits.ClipboardCharacters)
        {
            return null;
        }

        var grid = new MarkdownPasteGrid();
        var row = new List<string>();
        var value = new StringBuilder();
        var quoted = false;
        var closedQuote = false;
        for (var i = 0; i <= text.Length; i++)
        {
            var end = i == text.Length;
            var c = end ? '\0' : text[i];
            if (quoted)
            {
                if (end)
                {
                    return null;
                }

                if (c != '"')
                {
                    value.Append(c);
                    continue;
                }

                if (i + 1 < text.Length && text[i + 1] == '"')
                {
                    value.Append('"');
                    i++;
                    continue;
                }

                quoted = false;
                closedQuote = true;
                continue;
            }

            if (!end && c == '"' && value.Length == 0 && !closedQuote)
            {
                quoted = true;
                continue;
            }

            if (!end && c is not ('\t' or '\r' or '\n'))
            {
                if (closedQuote)
                {
                    return null;
                }

                value.Append(c);
                continue;
            }

            if (row.Count >= MarkdownContentLimits.TableColumns)
            {
                return null;
            }

            row.Add(value.ToString());
            value.Clear();
            closedQuote = false;
            if (c == '\t')
            {
                continue;
            }

            if (!grid.Add(row))
            {
                return null;
            }

            if (end)
            {
                break;
            }

            if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
            {
                i++;
            }

            if (i + 1 == text.Length)
            {
                break;
            }

            row.Clear();
        }

        return grid;
    }

    internal static MarkdownPasteGrid? FromTable(HtmlNode table)
    {
        var grid = new MarkdownPasteGrid();
        var rows = table.ChildNodes.Any(n => n.Name is "td" or "th")
            ? new[] { table }
            : table.ChildNodes.SelectMany(node =>
                node.Name is "thead" or "tbody" or "tfoot" ? node.Elements("tr") :
                node.Name == "tr" ? new[] { node } : Enumerable.Empty<HtmlNode>());
        foreach (var row in rows)
        {
            var values = new List<string>();
            foreach (var cell in row.ChildNodes.Where(c => c.Name is "td" or "th"))
            {
                if (values.Count >= MarkdownContentLimits.TableColumns
                    || cell.GetAttributeValue("rowspan", 1) != 1
                    || cell.GetAttributeValue("colspan", 1) != 1
                    || cell.Descendants("table").Any())
                {
                    return null;
                }

                values.Add(MarkdownHtmlPaste.VisibleText(cell));
            }

            if (!grid.Add(values))
            {
                return null;
            }
        }

        return grid._rows.Count > 0 ? grid : null;
    }
}
