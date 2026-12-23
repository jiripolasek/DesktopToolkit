// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Numerics;
using System.Runtime.InteropServices;
using Markdig.Extensions.Tables;
using Microsoft.Graphics.Canvas.Text;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasLayout
{
    private readonly Dictionary<ShapeKey, float> _cellHeights = [];
    private readonly Dictionary<CanvasTableCell, Rect> _cellBounds = [];
    private Dictionary<CellWidthKey, CellWidth> _cellWidths = [];
    private CanvasTextFormat? _cellWidthFormat;

    internal Rect CellBounds(CanvasParagraph part)
    {
        return part.Cell is { } cell ? this._cellBounds[cell] : this.Bounds(part);
    }

    internal Rect CellBounds(CanvasTableCell cell)
    {
        return this._cellBounds[cell];
    }

    private TableLayout MeasureTable(
        CanvasTable table,
        float width,
        Func<CanvasParagraph, float, float> measureHeight,
        Dictionary<CellWidthKey, CellWidth> previousWidths)
    {
        var cells = table.Cells;
        var columns = Math.Max(1, cells.Select(c => c.Column + c.ColumnSpan).DefaultIfEmpty().Max());
        var rows = cells.Select(c => c.Row + c.RowSpan).DefaultIfEmpty().Max();
        var desired = Enumerable.Repeat(56f, columns).ToArray();
        foreach (var cell in cells)
        {
            foreach (var item in cell.Content)
            {
                float naturalWidth;
                var columnLimit = 360f;
                if (item is CanvasParagraph p)
                {
                    var measured = this.MeasureCellWidth(p, width, previousWidths);
                    naturalWidth = measured.Natural + this.CellIndent(p);
                    columnLimit = measured.Limit;
                }
                else
                {
                    var nested = (CanvasTable)item;
                    naturalWidth = 64 * nested.Cells.Select(c => c.Column + c.ColumnSpan).DefaultIfEmpty(1).Max();
                }

                var perColumn = Math.Clamp(
                    (naturalWidth + (float)(this._metrics.CellPadding.Left + this._metrics.CellPadding.Right) + 10) / cell.ColumnSpan, 56,
                    columnLimit);
                for (var col = cell.Column; col < cell.Column + cell.ColumnSpan; col++)
                {
                    desired[col] = Math.Max(desired[col], perColumn);
                }
            }
        }

        var sum = desired.Sum();
        if (table.IsFrontMatter)
        {
            width = Math.Min(width, sum);
        }

        var equal = Math.Min(64, width / columns);
        var flexible = desired.Sum(w => Math.Max(0, w - equal));
        var edges = new float[columns + 1];
        for (var col = 0; col < columns; col++)
        {
            edges[col + 1] = edges[col]
                             + (sum <= width
                                 ? desired[col] + (width - sum) / columns
                                 : equal
                                   + Math.Max(0, width - equal * columns)
                                   * (flexible == 0 ? 1f / columns : Math.Max(0, desired[col] - equal) / flexible));
        }

        var starts = new int[cells.Count + 1];
        for (var i = 0; i < cells.Count; i++)
        {
            starts[i + 1] = starts[i] + cells[i].Content.Count;
        }

        var content = new CellContentLayout[starts[^1]];
        var heights = Enumerable.Repeat(this._size + 18, rows).ToArray();
        var order = Enumerable.Range(0, cells.Count);
        if (cells.Any(c => c.RowSpan > 1))
        {
            order = order.OrderBy(i => cells[i].RowSpan);
        }

        foreach (var index in order)
        {
            var cell = cells[index];
            var slot = starts[index];
            var inner = Math.Max(
                1,
                edges[cell.Column + cell.ColumnSpan]
                - edges[cell.Column]
                - (float)(this._metrics.CellPadding.Left + this._metrics.CellPadding.Right));
            var height = (float)(this._metrics.CellPadding.Top + this._metrics.CellPadding.Bottom)
                         + Math.Max(0, cell.Content.Count - 1) * this._metrics.ListGap;
            foreach (var item in cell.Content)
            {
                if (item is CanvasParagraph p)
                {
                    var indent = this.CellIndent(p, inner);
                    var body = measureHeight(p, Math.Max(1, inner - indent));
                    content[slot] = new(body + this.CodeHeaderHeight(p), indent, null);
                }
                else
                {
                    var nested = this.MeasureTable((CanvasTable)item, inner, measureHeight, previousWidths);
                    content[slot] = new(nested.Height, 0, nested);
                }

                height += content[slot++].Height;
            }

            var spanHeight = 0f;
            for (var row = cell.Row; row < cell.Row + cell.RowSpan; row++)
            {
                spanHeight += heights[row];
            }

            var extra = Math.Max(0, height - spanHeight) / cell.RowSpan;
            for (var row = cell.Row; row < cell.Row + cell.RowSpan; row++)
            {
                heights[row] += extra;
            }
        }

        var tops = new float[rows + 1];
        for (var row = 0; row < rows; row++)
        {
            tops[row + 1] = tops[row] + heights[row];
        }

        var captionHeight = table.Caption is { } title ? measureHeight(title, width) + this._metrics.ListGap : 0;
        return new(table, width, edges, tops, starts, content, captionHeight);
    }

    private CellWidth MeasureCellWidth(CanvasParagraph part, float width, Dictionary<CellWidthKey, CellWidth> previous)
    {
        List<(int Start, MarkdownImageSource Image, Size Size)>? pictures = null;
        var limit = 360f;
        var tokenSpacing = 0f;
        var inline = this._metrics.InlineCode;
        var styleCode = part.Kind is not (CanvasParagraphKind.Code or CanvasParagraphKind.Source)
                        && (inline.FontSize.HasValue || inline.FontWeight.HasValue || inline.HasHorizontalInsets);
        var measureCode = false;
        foreach (var run in part.Runs)
        {
            measureCode |= styleCode && run.Style.HasFlag(MarkdownStyle.Code);
            if (run.Token is { } token)
            {
                tokenSpacing += this.Tokens.AdditionalWidth(token, this._size);
            }

            if (run.Image is not { } image || image.Width.TrimEnd().EndsWith('%'))
            {
                continue;
            }

            var size = this._measureImage(image, width, this._metrics.CellImageSize, MarkdownImagePlacement.TableCell);
            (pictures ??= []).Add((run.Start, image, size));
            limit = Math.Max(limit, (float)size.Width + 26);
        }

        var key = part.HasMath
            ? new CellWidthKey(this._document!.Source[part.From..part.To], this._document.Snapshot.Registry?.MathRenderer)
            : new CellWidthKey(part.Text, null);

        // A plain cell and a styled code cell can contain identical text.
        var measured = measureCode ? null : this._cellWidths.GetValueOrDefault(key) ?? previous.GetValueOrDefault(key);
        if (measured is null || !CollectionsMarshal.AsSpan(pictures).SequenceEqual(CollectionsMarshal.AsSpan(measured.Pictures)))
        {
            this._cellWidthFormat ??= new CanvasTextFormat
            {
                FontFamily = this._font, FontSize = this._size, WordWrapping = CanvasWordWrapping.NoWrap
            };
            using var natural = new CanvasTextLayout(this._device, part.Text, this._cellWidthFormat, 1000, 1);
            if (pictures is not null)
            {
                foreach (var (start, image, size) in pictures)
                {
                    natural.SetInlineObject(start, 1, new Picture(start, image, size));
                }
            }

            if (measureCode)
            {
                foreach (var run in part.Runs.Where(r => r.Style.HasFlag(MarkdownStyle.Code)))
                {
                    this.ApplyInlineStyle(natural, run.Start, run.Text.Length, run.Style);
                }

                if (inline.HasHorizontalInsets)
                {
                    this.ReserveInlineCodeSpace(part, natural);
                }
            }

            List<MathSlot>? formulas = null;
            try
            {
                if (part.HasMath)
                {
                    foreach (var run in part.Runs)
                    {
                        if (run.Math is not null && this.MeasureMath(run, this._size) is { } formula)
                        {
                            (formulas ??= []).Add(formula);
                            natural.SetInlineObject(run.Start, run.Text.Length, formula);
                        }
                    }
                }

                measured = new((float)natural.LayoutBounds.Width, limit, pictures);
            }
            finally
            {
                formulas?.ForEach(slot => slot.Dispose());
            }
        }

        if (!measureCode)
        {
            this._cellWidths[key] = measured;
        }

        return tokenSpacing != 0 ? measured with { Natural = Math.Max(1, measured.Natural + tokenSpacing) } : measured;
    }

    private float CellIndent(CanvasParagraph part, float inner = float.PositiveInfinity)
    {
        if (this.Bullet(part) is { } bullet)
        {
            var inset = Math.Max(0, part.CellIndent - 1) * this._metrics.ListIndent + this._metrics.BulletIndent;
            // Shrink the leading indent before taking space from the marker.
            return Math.Min(inner - 1, bullet.Gutter + Math.Min(inset, Math.Max(0, inner / 3 - bullet.Gutter)));
        }

        var indent = part.CellIndent * this._metrics.ListIndent
                     + (part.IsSummary ? DisclosureIndent :
                         part.Marker.Length > 0 ? Math.Max(2, part.Marker.Length * this._size * .57f + 4 - this._metrics.ListIndent) : 0);
        return Math.Min(inner / 3, indent);
    }

    private void PlaceTable(TableLayout grid, float x, float y, Action<CanvasParagraph, float, Vector2, Rect> add)
    {
        if (grid.Table.Caption is { } title)
        {
            add(title, grid.Width, new(x, y), new(x, y, grid.Width, grid.CaptionHeight));
        }

        y += grid.CaptionHeight;
        this._tableBounds.Add(grid.Table, new(x, y, grid.Width, grid.Rows[^1]));
        for (var index = 0; index < grid.Table.Cells.Count; index++)
        {
            var cell = grid.Table.Cells[index];
            var left = x + grid.Columns[cell.Column];
            var top = y + grid.Rows[cell.Row];
            var width = grid.Columns[cell.Column + cell.ColumnSpan] - grid.Columns[cell.Column];
            var bottom = y + grid.Rows[cell.Row + cell.RowSpan];
            this._cellBounds.Add(cell, new(left, top, width, bottom - top));
            var cursor = top + (float)this._metrics.CellPadding.Top;
            var boundary = top;
            for (var i = 0; i < cell.Content.Count; i++)
            {
                var item = cell.Content[i];
                var layout = grid.Content[grid.CellStarts[index] + i];
                var next = i == cell.Content.Count - 1 ? bottom : cursor + layout.Height + this._metrics.ListGap / 2;
                if (item is CanvasParagraph p)
                {
                    add(
                        p, Math.Max(1, width - (float)(this._metrics.CellPadding.Left + this._metrics.CellPadding.Right) - layout.Indent),
                        new(left + (float)this._metrics.CellPadding.Left + layout.Indent, cursor + this.CodeHeaderHeight(p)),
                        new(left, boundary, width, next - boundary));
                }
                else
                {
                    this.PlaceTable(layout.Table!, left + (float)this._metrics.CellPadding.Left, cursor, add);
                }

                cursor += layout.Height + this._metrics.ListGap;
                boundary = next;
            }
        }
    }

    private readonly record struct CellContentLayout(float Height, float Indent, TableLayout? Table);

    private sealed record TableLayout(
        CanvasTable Table,
        float Width,
        float[] Columns,
        float[] Rows,
        int[] CellStarts,
        CellContentLayout[] Content,
        float CaptionHeight)
    {
        internal float Height => this.CaptionHeight + this.Rows[^1];
    }

    private readonly record struct CellWidthKey(string Text, IMarkdownMathRenderer? Renderer);

    private sealed record CellWidth(float Natural, float Limit, List<(int Start, MarkdownImageSource Image, Size Size)>? Pictures);
}
