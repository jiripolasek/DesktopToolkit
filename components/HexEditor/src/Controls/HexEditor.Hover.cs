// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls;

public partial class HexEditor
{
    private readonly DispatcherTimer _hoverDelay = new();
    private readonly ToolTip _offsetTip = new() { Placement = PlacementMode.Bottom };
    private InputSystemCursor? _editCursor;
    private Point? _hoverPoint;
    private (long Offset, bool Ascii)? _hoverByte;
    private bool _menuOpen;

    private void InitializeHover()
    {
        this._hoverDelay.Tick += (_, _) =>
        {
            this._hoverDelay.Stop();
            if (this._hoverByte is { } hit && this._dragPointer is null && this.IsLoaded
                && (hit.Offset == this._buffer.Length ? this.AppendHover : hit.Ascii ? this.AsciiHover : this.HexHover) is { } mark)
            {
                this._offsetTip.PlacementRect = new Rect(Canvas.GetLeft(mark), Canvas.GetTop(mark), mark.Width, mark.Height);
                var text = this.FormatOffsetTooltip(hit.Offset);
                this._offsetTip.Content = text;
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(this._offsetTip, text);
                this._offsetTip.IsOpen = true;
            }
        };
    }

    private void Rows_PointerExited(object sender, PointerRoutedEventArgs args)
    {
        if (this.IsCurrentRows(sender))
        {
            this.ClearHover();
        }
    }

    private void Rows_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
    {
        if (this.IsCurrentRows(sender))
        {
            this._menuOffset = args.TryGetPosition(this.Rows, out var point) ? this.HitTestByte(point, exact: true)?.Offset : null;
        }
    }

    internal void HoverAt(Point point)
    {
        this._hoverPoint = point;
        this.UpdateHover();
    }

    private void ClearHover()
    {
        this._hoverPoint = null;
        this.HideHover();
    }

    private void HideHover()
    {
        this._hoverByte = null;
        this.ProtectedCursor = null;
        this._hoverDelay.Stop();
        this._offsetTip.IsOpen = false;
        if (this.HoverMarks is { } hover)
        {
            hover.Visibility = Visibility.Collapsed;
        }

        if (this.AppendHover is { } append)
        {
            append.Visibility = Visibility.Collapsed;
        }
    }

    private void UpdateHover(bool layoutChanged = false)
    {
        if (this._hoverPoint is not { } point || !this.IsLoaded || !this._templateReady || this._menuOpen)
        {
            return;
        }

        var hit = point.X >= 0 && point.X < this.Viewport.ViewportWidth && point.Y >= 0 && point.Y < this.Viewport.ViewportHeight
            ? this.HitTestByte(this.Viewport.TransformToVisual(this.Rows).TransformPoint(point), exact: true, includeAppend: true)
            : null;
        if (hit is not { } target)
        {
            if (this._hoverByte is not null || this.ProtectedCursor is not null)
            {
                this.HideHover();
            }

            return;
        }

        var cursor = this.IsEnabled && this._buffer.CanWriteByte(target.Offset)
            ? this._editCursor ??= InputSystemCursor.Create(InputSystemCursorShape.IBeam)
            : null;
        if (this.ProtectedCursor != cursor)
        {
            this.ProtectedCursor = cursor;
        }

        if (this.HoverMarks is not { } hover || this.HexHover is not { } hexHover
            || this.AsciiHover is not { } asciiHover || this.AppendHover is not { } appendHover)
        {
            return;
        }

        var append = target.Offset == this._buffer.Length;
        if (this._hoverByte != target || append != (appendHover.Visibility == Visibility.Visible))
        {
            this._hoverByte = target;
            this._offsetTip.IsOpen = false;
            this._hoverDelay.Stop();
            this._hoverDelay.Interval = TimeSpan.FromMilliseconds(Math.Max(1u, this._caretSettings.MouseHoverTime));
            this._hoverDelay.Start();
        }
        else if (!layoutChanged)
        {
            return;
        }

        var index = (int)(target.Offset / HexEditorRow.BytesPerRow - this._firstRow);
        var row = this.GetRow(index);
        var column = (int)(target.Offset % HexEditorRow.BytesPerRow);
        appendHover.Visibility = append ? Visibility.Visible : Visibility.Collapsed;
        hexHover.Visibility = asciiHover.Visibility = append ? Visibility.Collapsed : Visibility.Visible;
        if (append)
        {
            var character = target.Ascii ? HexEditorRow.AsciiStart(this._digits) + column : HexEditorRow.HexStart(this._digits) + column * 3;
            var cell = this.CellWidth;
            var origin = row.TransformToVisual(this.Rows).TransformPoint(new Point(character * cell, 0));
            PlaceMark(appendHover, new Rect(origin.X, origin.Y, (target.Ascii ? 1 : 2) * cell, row.ActualHeight));
            hover.Visibility = Visibility.Visible;
            return;
        }

        PlaceMark(hexHover, this.RangeBounds(row, HexEditorRow.HexStart(this._digits) + column * 3, 2));
        PlaceMark(asciiHover, this.RangeBounds(row, HexEditorRow.AsciiStart(this._digits) + column, 1));
        var selected = target.Offset >= this.SelectionStart && target.Offset - this.SelectionStart < this.SelectionLength;
        hexHover.ClearValue(Border.BorderBrushProperty);
        asciiHover.ClearValue(Border.BorderBrushProperty);
        if (selected)
        {
            var active = this._ascii ? asciiHover : hexHover;
            active.BorderBrush = row.TextHighlighters[ActiveHighlight].Foreground;
        }

        hover.Visibility = Visibility.Visible;
    }
}
