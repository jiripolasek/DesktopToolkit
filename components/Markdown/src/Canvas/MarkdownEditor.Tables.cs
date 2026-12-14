// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownEditor
{
    private const double InsertHandleSize = 16;
    private (CanvasParagraph Cell, TablePart Axis, MarkdownCanvasTableEdit Model)? _tableDrag;
    private (CanvasParagraph Part, CanvasTableCell Cell, int Boundary)? _rowInsert;
    private (CanvasParagraph Part, CanvasTableCell Cell, int Boundary)? _columnInsert;
    private Rect _rowInsertReach;
    private Rect _columnInsertReach;
    private Rect? _insertMark;
    private TablePart? _insertAxis;

    internal Button RowInsertHandle { get; }

    internal Button ColumnInsertHandle { get; }

    internal Button[] InsertHandles { get; }

    // The table line a hovered (+) inserts at.
    internal Rect? InsertMark => this._insertMark;

    private (int Index, Rect Mark)? TableDropAt(Point point)
    {
        if (this.IsReadOnly || this._layout is null || this._tableDrag is not { } drag || drag.Cell.Table is not { } table)
        {
            return null;
        }

        var bounds = this._layout.TableBounds(table);
        if (!bounds.Contains(point) || this._layout.HoverAt(point)?.Cell is not { } cell)
        {
            return null;
        }

        while (cell.Table != table)
        {
            if (cell.Table.ParentCell is not { } parent)
            {
                return null;
            }

            cell = parent;
        }

        var box = this._layout.CellBounds(cell);
        var row = drag.Axis == TablePart.Row;
        var from = row ? drag.Cell.Row : drag.Cell.Column;
        var after = row ? point.Y > box.Y + box.Height / 2 : point.X > box.X + box.Width / 2;
        var boundary = row ? cell.Row + (after ? cell.RowSpan : 0) : cell.Column + (after ? cell.ColumnSpan : 0);
        var to = boundary > from ? boundary - 1 : boundary;
        if (!drag.Model.CanChange(drag.Axis, TableChange.Move, from, to))
        {
            return null;
        }

        var mark = row
            ? new Rect(bounds.Left, (after ? box.Bottom : box.Top) - 1, bounds.Width, 2)
            : new Rect((after ? box.Right : box.Left) - 1, bounds.Top, 2, bounds.Height);
        return (to, mark);
    }

    private void PositionTableHandles(CanvasParagraph? part)
    {
        if (part?.Table is not { IsFrontMatter: false } table || this._layout is not { } layout)
        {
            this.RowHandle.Visibility = this.ColumnHandle.Visibility = Visibility.Collapsed;
            this.PositionInsertHandles(null);
            return;
        }

        var grid = layout.TableBounds(table);
        var bounds = layout.CellBounds(part);
        Canvas.SetLeft(this.RowHandle, grid.Left - this.RowHandle.Width / 2);
        Canvas.SetTop(this.RowHandle, bounds.Y + (bounds.Height - this.RowHandle.Height) / 2);
        Canvas.SetLeft(this.ColumnHandle, bounds.X + (bounds.Width - this.ColumnHandle.Width) / 2);
        Canvas.SetTop(this.ColumnHandle, grid.Top - this.ColumnHandle.Height / 2);
        var rowName = part.IsTableHeaderRow
            ? WinUIResourceStrings.Get("HeaderRowActions")
            : WinUIResourceStrings.FormatDefault("RowActions", part.Row);
        AutomationProperties.SetName(this.RowHandle, rowName);
        ToolTipService.SetToolTip(this.RowHandle, part.IsTableHeaderRow ? rowName : WinUIResourceStrings.Get("TableEdgeHelp"));
        AutomationProperties.SetName(this.ColumnHandle, WinUIResourceStrings.FormatDefault("ColumnActions", part.Column + 1));
        this.RowHandle.Visibility = this.ColumnHandle.Visibility = Visibility.Visible;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
    private Button CreateInsertHandle(TablePart axis, string id)
    {
        var button = new Button
        {
            Style = (Style)this.Resources["MarkdownEditorInsertStyle"],
            Content = ((DataTemplate)this.Resources["MarkdownEditorInsertGlyphTemplate"]).LoadContent(),
            Width = InsertHandleSize,
            Height = InsertHandleSize,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new(0),
            Visibility = Visibility.Collapsed,
            IsTabStop = false,
        };
        var name = WinUIResourceStrings.Get(axis == TablePart.Row ? "InsertRowHere" : "InsertColumnHere");
        AutomationProperties.SetAutomationId(button, id);
        AutomationProperties.SetName(button, name);
        ToolTipService.SetToolTip(button, name);
        button.Click += (_, _) => this.InsertAtBoundary(axis);
        button.PointerEntered += (_, _) => this.ShowInsertMark(this._insertAxis = axis);
        button.PointerExited += (_, _) => this.ShowInsertMark(this._insertAxis = null);
        this._extent.Children.Add(button);
        return button;
    }

    // A (+) sits on the table edge at the row and column boundaries nearest the pointer.
    private void PositionInsertHandles(CanvasParagraph? part)
    {
        this._rowInsert = this._columnInsert = null;
        if (part?.Cell is { } cell && part.Table is { IsFrontMatter: false } table && !this.IsReadOnly && this._layout is { } layout)
        {
            var grid = layout.TableBounds(table);
            var bounds = layout.CellBounds(part);
            var pointer = this._hoverViewport is { } viewport
                ? new Point(viewport.X, viewport.Y + this.ScrollOffset)
                : new Point(bounds.X, bounds.Y);
            var model = new MarkdownCanvasTableEdit(this.Session.Document, cell.Table);
            var row = cell.Row + (pointer.Y > bounds.Y + bounds.Height / 2 ? cell.RowSpan : 0);
            var column = cell.Column + (pointer.X > bounds.X + bounds.Width / 2 ? cell.ColumnSpan : 0);
            if (model.CanChange(TablePart.Row, TableChange.Insert, cell.Row, row))
            {
                this._rowInsert = (part, cell, row);
            }

            if (model.CanChange(TablePart.Column, TableChange.Insert, cell.Column, column))
            {
                this._columnInsert = (part, cell, column);
            }

            var y = row == cell.Row ? bounds.Top : bounds.Bottom;
            var x = column == cell.Column ? bounds.Left : bounds.Right;
            var half = InsertHandleSize / 2;
            // Centered on the edge, or just outside it at the corner grip.
            var rowPlus = new Rect(grid.Left - half, y - half, InsertHandleSize, InsertHandleSize);
            if (this.Overlaps(rowPlus))
            {
                rowPlus.X = grid.Left - this.RowHandle.Width / 2 - 2 - InsertHandleSize;
            }

            var columnPlus = new Rect(x - half, grid.Top - half, InsertHandleSize, InsertHandleSize);
            if (this.Overlaps(columnPlus))
            {
                columnPlus.Y = grid.Top - this.ColumnHandle.Height / 2 - 2 - InsertHandleSize;
            }

            Canvas.SetLeft(this.RowInsertHandle, rowPlus.X);
            Canvas.SetTop(this.RowInsertHandle, rowPlus.Y);
            Canvas.SetLeft(this.ColumnInsertHandle, columnPlus.X);
            Canvas.SetTop(this.ColumnInsertHandle, columnPlus.Y);
            // The reach covers the gap back to the edge, so crossing it keeps the (+).
            this._rowInsertReach = new Rect(
                rowPlus.X - 4, rowPlus.Y - 4, Math.Max(grid.Left + 4, rowPlus.Right + 4) - rowPlus.X + 4, InsertHandleSize + 8);
            this._columnInsertReach = new Rect(
                columnPlus.X - 4, columnPlus.Y - 4, InsertHandleSize + 8, Math.Max(grid.Top + 4, columnPlus.Bottom + 4) - columnPlus.Y + 4);
        }

        this.RowInsertHandle.Visibility = this._rowInsert is null ? Visibility.Collapsed : Visibility.Visible;
        this.ColumnInsertHandle.Visibility = this._columnInsert is null ? Visibility.Collapsed : Visibility.Visible;
        this.ShowInsertMark(this._insertAxis);
    }

    private bool Overlaps(Rect plus)
    {
        // The (+) may cover the end of a row or column grip, but not the table's corner grip.
        foreach (var handle in this.Handles)
        {
            if (handle.Visibility != Visibility.Visible || handle == this.RowHandle || handle == this.ColumnHandle)
            {
                continue;
            }

            var box = new Rect(Canvas.GetLeft(handle) - 2, Canvas.GetTop(handle) - 2, handle.Width + 4, handle.Height + 4);
            box.Intersect(plus);
            if (!box.IsEmpty)
            {
                return true;
            }
        }

        return false;
    }

    internal void ShowInsertMark(TablePart? axis)
    {
        Rect? mark = null;
        if (axis is { } along
            && (along == TablePart.Row ? this.RowInsertHandle : this.ColumnInsertHandle).Visibility == Visibility.Visible
            && (along == TablePart.Row ? this._rowInsert : this._columnInsert) is { } target
            && this._layout is { } layout)
        {
            var grid = layout.TableBounds(target.Cell.Table);
            var bounds = layout.CellBounds(target.Part);
            mark = along == TablePart.Row
                ? new Rect(grid.Left, (target.Boundary == target.Cell.Row ? bounds.Top : bounds.Bottom) - 1, grid.Width, 2)
                : new Rect((target.Boundary == target.Cell.Column ? bounds.Left : bounds.Right) - 1, grid.Top, 2, grid.Height);
        }

        if (mark == this._insertMark)
        {
            return;
        }

        this._insertMark = mark;
        this._canvas?.Invalidate();
    }

    internal bool InsertAtBoundary(TablePart axis)
    {
        return (axis == TablePart.Row ? this._rowInsert : this._columnInsert) is { } target
               && this.EditTable(target.Part, axis, TableChange.Insert, target.Boundary, target.Cell);
    }

    private void AddTableActions(IList<MenuFlyoutItemBase> items, CanvasParagraph part, TablePart axis, CanvasTableCell? scope = null)
    {
        if ((scope ?? part.Cell) is not { } cell || cell.Table.Root.IsFrontMatter)
        {
            return;
        }

        var row = axis == TablePart.Row;
        var copyKey = row ? "CopyRow" : "CopyColumn";
        var copy = new MenuFlyoutItem { Text = WinUIResourceStrings.Get(copyKey) };
        AutomationProperties.SetAutomationId(copy, copyKey);
        copy.Click += (_, _) => this.CopyTableScope(cell, axis);
        items.Add(copy);
        if (this.IsReadOnly)
        {
            return;
        }

        items.Add(new MenuFlyoutSeparator());
        var model = new MarkdownCanvasTableEdit(this.Session.Document, cell.Table);
        var i = row ? cell.Row : cell.Column;
        Add(row ? "InsertRowAbove" : "InsertColumnLeft", TableChange.Insert, i);
        Add(row ? "InsertRowBelow" : "InsertColumnRight", TableChange.Insert, i + 1);
        items.Add(new MenuFlyoutSeparator());
        Add(row ? "MoveRowUp" : "MoveColumnLeft", TableChange.Move, i - 1);
        Add(row ? "MoveRowDown" : "MoveColumnRight", TableChange.Move, i + 1);
        items.Add(new MenuFlyoutSeparator());
        Add(row ? "DeleteRow" : "DeleteColumn", TableChange.Delete, i);

        void Add(string key, TableChange change, int target)
        {
            var item = new MenuFlyoutItem { Text = WinUIResourceStrings.Get(key), IsEnabled = model.CanChange(axis, change, i, target) };
            AutomationProperties.SetAutomationId(item, key);
            item.Click += (_, _) => this.EditTable(part, axis, change, target, cell);
            items.Add(item);
        }
    }

    private void CopyTableScope(CanvasTableCell cell, TablePart axis)
    {
        this.FlushInput();
        var doc = this.Session.Document;
        if (doc.TableAt(cell.Table.SourceStart) == cell.Table && MarkdownTableClipboard.Scope(doc, cell, axis) is { } fragment)
        {
            this.WriteClipboard(fragment);
        }
    }

    private bool EditTable(CanvasParagraph cell, TablePart axis, TableChange change, int target, CanvasTableCell? scope = null)
    {
        if (this.IsReadOnly || !this.Session.ChangeTable(cell, axis, change, target, scope))
        {
            return false;
        }

        this.FocusDocument();
        return true;
    }
}
