// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Numerics;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Windows.System;
using DispatcherQueueTimer = Microsoft.UI.Dispatching.DispatcherQueueTimer;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class ColumnListView
{
    /// <summary>Raised when a row drag starts. Populate the data package or cancel the drag.</summary>
    public event EventHandler<ColumnDragItemsStartingEventArgs>? DragItemsStarting;

    /// <summary>Identifies the <see cref="CanDragItems" /> dependency property.</summary>
    public static readonly DependencyProperty CanDragItemsProperty = DependencyProperty.Register(
        nameof(CanDragItems), typeof(bool), typeof(ColumnListView), new PropertyMetadata(false));

    /// <summary>Identifies the <see cref="IsDragSelectionEnabled" /> dependency property.</summary>
    public static readonly DependencyProperty IsDragSelectionEnabledProperty = DependencyProperty.Register(
        nameof(IsDragSelectionEnabled), typeof(bool), typeof(ColumnListView),
        new PropertyMetadata(true, (owner, _) => ((ColumnListView)owner).EndSelectionDrag()));

    /// <summary>Identifies the IsDragHandle attached property.</summary>
    public static readonly DependencyProperty IsDragHandleProperty = DependencyProperty.RegisterAttached(
        "IsDragHandle", typeof(bool), typeof(ColumnListView), new PropertyMetadata(false));

    private SelectionDrag? _selectionDrag;
    private DispatcherQueueTimer? _selectionScrollTimer;
    private int _selectionAnchor = -1;

    /// <summary>Allows mouse drags from any column when <see cref="DragItemsStarting" /> is handled. Defaults to false.</summary>
    public bool CanDragItems
    {
        get => (bool)this.GetValue(CanDragItemsProperty);
        set => this.SetValue(CanDragItemsProperty, value);
    }

    private bool CanStartItemDrag => this.CanDragItems && this.DragItemsStarting is not null;

    /// <summary>Allows mouse rectangle selection in multiple and extended selection modes.</summary>
    public bool IsDragSelectionEnabled
    {
        get => (bool)this.GetValue(IsDragSelectionEnabledProperty);
        set => this.SetValue(IsDragSelectionEnabledProperty, value);
    }

    /// <summary>Returns whether the element is marked as a row drag handle.</summary>
    public static bool GetIsDragHandle(DependencyObject element)
    {
        return (bool)element.GetValue(IsDragHandleProperty);
    }

    /// <summary>Marks the part of an item template that raises DragStarting after a mouse drag.</summary>
    public static void SetIsDragHandle(DependencyObject element, bool value)
    {
        element.SetValue(IsDragHandleProperty, value);
    }

    /// <summary>At drag start, keeps a selected group or selects the pressed item and returns it alone.</summary>
    public IReadOnlyList<object> PrepareItemDrag(object item)
    {
        return this.PrepareItemDragAt(this.FindItemIndex(item));
    }

    private IReadOnlyList<object> PrepareItemDragAt(int index)
    {
        if (index < 0)
        {
            return [];
        }

        var current = this.Items.Items[index];
        if (this.SupportsMultipleSelection
            && this.Items.SelectedRanges.Any(range => index >= range.FirstIndex && (long)index - range.FirstIndex < range.Length))
        {
            return this.GetSelectedItems().ToArray();
        }

        if (this.Items.SelectionMode != ListViewSelectionMode.None)
        {
            this.Items.SelectedIndex = index;
            this._selectionAnchor = index;
        }

        return new[] { current };
    }

    private void InitializeDragSelection()
    {
        this.Items.AddHandler(PointerPressedEvent, new PointerEventHandler(this.SelectionPressed), true);
        this.Items.PointerExited += this.SelectionPointerExited;
        this.Items.AddHandler(PointerMovedEvent, new PointerEventHandler(this.SelectionMoved), true);
        this.Items.AddHandler(PointerReleasedEvent, new PointerEventHandler(this.SelectionReleased), true);
        this.Items.AddHandler(PointerCanceledEvent, new PointerEventHandler(this.SelectionCanceled), true);
        this.Items.AddHandler(PointerCaptureLostEvent, new PointerEventHandler(this.SelectionCaptureLost), true);
        this.Items.PreviewKeyDown += (_, args) =>
        {
            if (args.Key == VirtualKey.Escape && this._selectionDrag is { Active: true } drag)
            {
                this.ApplySelectionBand(drag, [], VirtualKeyModifiers.Shift);
                this.EndSelectionDrag();
                args.Handled = true;
            }
            else
            {
                this.SelectionModifierChanged(args.Key, true);
            }
        };
        this.Items.PreviewKeyUp += (_, args) => this.SelectionModifierChanged(args.Key, false);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewItem))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ButtonBase))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ScrollBar))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Thumb))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBox))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(RichEditBox))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(PasswordBox))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Hyperlink))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ScrollViewer))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBlock))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(RichTextBlock))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Image))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(IconElement))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Shape))]
    internal bool TryGetDragSource(DependencyObject? source, Point position, out ListViewItem? item, out FrameworkElement? handle)
    {
        item = null;
        handle = null;
        var canDrag = this.CanStartItemDrag;
        var hitContent = false;
        for (; source is not null && source != this.Items; source = VisualTreeHelper.GetParent(source))
        {
            if (source is UIElement { CanDrag: true })
            {
                return false;
            }

            if (source is ListViewItem row)
            {
                item = row;
                if (hitContent)
                {
                    handle ??= row;
                }

                return !this.Items.CanDragItems && !this.Items.CanReorderItems;
            }

            if (source is FrameworkElement element && GetIsDragHandle(element))
            {
                handle ??= element;
            }
            else if (source is ButtonBase or ScrollBar or Thumb or TextBox or RichEditBox or PasswordBox or Hyperlink
                     or Control { IsTabStop: true } and not ScrollViewer or TextBlock { IsTextSelectionEnabled: true }
                     or RichTextBlock { IsTextSelectionEnabled: true })
            {
                return false;
            }
            else if (canDrag && !hitContent && handle is null)
            {
                hitContent = source switch
                {
                    Image or IconElement or Shape => true,
                    TextBlock text => !string.IsNullOrWhiteSpace(text.Text)
                                      && this.HitsText(text, position, text.ContentStart, text.ContentEnd),
                    RichTextBlock rich => this.HitsText(rich, position, rich.ContentStart, rich.ContentEnd),
                    _ => false
                };
            }
        }

        return true;
    }

    private bool HitsText(FrameworkElement text, Point position, TextPointer first, TextPointer last)
    {
        // Stretched cells include blank space on either side of the rendered line.
        var point = this.Items.TransformToVisual(text).TransformPoint(position);
        var start = first.GetCharacterRect(LogicalDirection.Forward);
        var end = last.GetCharacterRect(LogicalDirection.Backward);
        return point.Y >= start.Top
               && point.Y < end.Bottom
               && (start.Top != end.Top || (point.X >= Math.Min(start.X, end.X) && point.X < Math.Max(start.X, end.X)));
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(DependencyObject))]
    private void SelectionPressed(object sender, PointerRoutedEventArgs args)
    {
        var point = args.GetCurrentPoint(this.Items);
        if (args.Pointer.PointerDeviceType != PointerDeviceType.Mouse
            || point.Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed
            || this.Items.Items.Count == 0)
        {
            return;
        }

        this.EndSelectionDrag();
        this.StopSlowClick();
        if (!this.TryGetDragSource(args.OriginalSource as DependencyObject, point.Position, out var item, out var handle))
        {
            return;
        }

        var rowIndex = item is null ? -1 : this.Items.IndexFromContainer(item);
        if (item is not null && rowIndex < 0)
        {
            return;
        }

        var scroll = this._itemsScroll;
        if (handle is null
            && (!this.IsDragSelectionEnabled
                || !this.SupportsMultipleSelection
                || scroll is null
                || this._selectionLayer is null
                || this._selectionRectangle is null))
        {
            return;
        }

        var position = point.Position;
        var origin = new Point(position.X + (scroll?.HorizontalOffset ?? 0), position.Y + (scroll?.VerticalOffset ?? 0));
        var anchor = this._selectionAnchor >= 0 ? this._selectionAnchor : this.Items.SelectedIndex;
        var bounds = handle is null ? new SelectionBounds() : null;
        var start = bounds is not null ? this.RowsAt(origin.Y, bounds) : (rowIndex, rowIndex + 1);
        if (start is not { } startRows)
        {
            return;
        }

        this._selectionDrag = new SelectionDrag(
            args.Pointer, item, origin, position, startRows, args.KeyModifiers, anchor,
            handle is null ? this.Items.SelectedRanges.ToArray() : [], handle, bounds);
        if (bounds is not null)
        {
            this.Items.LayoutUpdated += this.SelectionLayoutUpdated;
            this.Items.ContainerContentChanging += this.SelectionContainerChanged;
        }
    }

    private async void SelectionMoved(object sender, PointerRoutedEventArgs args)
    {
        if (this._selectionDrag is not { } drag || drag.Pointer.PointerId != args.Pointer.PointerId)
        {
            return;
        }

        var point = args.GetCurrentPoint(this.Items);
        if (!point.Properties.IsLeftButtonPressed)
        {
            this.EndSelectionDrag();
            return;
        }

        drag.Position = point.Position;
        drag.Modifiers = args.KeyModifiers;
        if (!drag.Active)
        {
            if (Math.Abs(drag.Position.X - drag.PressPosition.X) < ColumnHeaderRow.DragThreshold
                && Math.Abs(drag.Position.Y - drag.PressPosition.Y) < ColumnHeaderRow.DragThreshold)
            {
                return;
            }

            // Let the row or grip keep pointer capture until the gesture crosses the drag threshold.
            drag.Item?.ReleasePointerCapture(args.Pointer);
            if (drag.Handle is { } handle)
            {
                this.EndSelectionDrag();
                handle.ReleasePointerCapture(args.Pointer);
                args.Handled = true;
                if (handle.IsLoaded && ItemIdentityComparer.Instance.Equals(drag.PressedItem, drag.Item?.Content))
                {
                    await this.StartItemDragAsync(drag, handle, args.GetCurrentPoint(null));
                }

                return;
            }

            drag.Active = true;
            this.Items.Focus(FocusState.Pointer);
            if (this._selectionLayer is not { } layer)
            {
                this.EndSelectionDrag();
                return;
            }

            layer.Visibility = Visibility.Visible;
            if (this._selectionScrollTimer is null)
            {
                this._selectionScrollTimer = this.DispatcherQueue.CreateTimer();
                this._selectionScrollTimer.Interval = TimeSpan.FromMilliseconds(32);
                this._selectionScrollTimer.Tick += this.ScrollDuringSelection;
            }

            this._selectionScrollTimer.Start();
        }

        this.UpdateSelectionDrag();
        args.Handled = true;
    }

    private async Task StartItemDragAsync(SelectionDrag drag, FrameworkElement handle, PointerPoint point)
    {
        var notify = this.CanStartItemDrag && drag.Item is not null;
        if (notify)
        {
            handle.DragStarting += Starting;
        }
        else if (handle == drag.Item)
        {
            // Only explicit handles can start their own drag without a list handler.
            return;
        }

        try
        {
            await handle.StartDragAsync(point);
        }
        catch (Exception ex) when (ex is OperationCanceledException || ex.HResult == unchecked((int)0x800704C7))
        {
            // WinUI can report a cancelled DragStarting event as ERROR_CANCELLED.
        }
        finally
        {
            if (notify)
            {
                handle.DragStarting -= Starting;
            }
        }

        void Starting(UIElement sender, DragStartingEventArgs args)
        {
            if (args.Cancel
                || this.RaiseDragItemsStarting(drag.Item, drag.PressedItem, args.Data, args.AllowedOperations) is not
                    { Cancel: false } request)
            {
                args.Cancel = true;
                return;
            }

            args.AllowedOperations = request.AllowedOperations;
        }
    }

    internal ColumnDragItemsStartingEventArgs? RaiseDragItemsStarting(
        ListViewItem? row,
        object? pressedItem,
        DataPackage data,
        DataPackageOperation allowedOperations)
    {
        if (!this.CanStartItemDrag || row is null || !ItemIdentityComparer.Instance.Equals(pressedItem, row.Content))
        {
            return null;
        }

        var index = this.Items.IndexFromContainer(row);
        var items = this.PrepareItemDragAt(index);
        // SelectionChanged can replace the source or detach the drag handler.
        if (items.Count == 0
            || !this.CanDragItems
            || this.DragItemsStarting is not { } starting
            || !row.IsLoaded
            || this.Items.IndexFromContainer(row) != index
            || !ItemIdentityComparer.Instance.Equals(pressedItem, row.Content))
        {
            return null;
        }

        var args = new ColumnDragItemsStartingEventArgs(items, data, allowedOperations);
        starting(this, args);
        return args;
    }

    private void SelectionPointerExited(object sender, PointerRoutedEventArgs args)
    {
        // Let the row clear its hover state before the list captures the pointer.
        if (this._selectionDrag is { Active: true } drag
            && drag.Pointer.PointerId == args.Pointer.PointerId
            && args.GetCurrentPoint(this.Items).Properties.IsLeftButtonPressed
            && !this.Items.CapturePointer(args.Pointer))
        {
            this.EndSelectionDrag();
        }
    }

    private void SelectionReleased(object sender, PointerRoutedEventArgs args)
    {
        if (this._selectionDrag is not { } drag || drag.Pointer.PointerId != args.Pointer.PointerId)
        {
            return;
        }

        if (drag.Active)
        {
            drag.Position = args.GetCurrentPoint(this.Items).Position;
            this.UpdateSelectionDrag();
            args.Handled = true;
        }

        if (ReferenceEquals(this._selectionDrag, drag) && !drag.Modifiers.HasFlag(VirtualKeyModifiers.Shift))
        {
            if (drag.LastRanges is { Count: > 0 } ranges)
            {
                this._selectionAnchor = Math.Clamp(drag.StartRows.First, ranges[0].First, ranges[^1].After - 1);
            }
            else if (!drag.Active && drag.Item is { } item)
            {
                this._selectionAnchor = this.Items.IndexFromContainer(item);
            }
        }

        this.EndSelectionDrag();
    }

    private void SelectionCanceled(object sender, PointerRoutedEventArgs args)
    {
        if (this._selectionDrag?.Pointer.PointerId == args.Pointer.PointerId)
        {
            this.EndSelectionDrag();
        }
    }

    private void SelectionModifierChanged(VirtualKey key, bool down)
    {
        var modifier = key switch
        {
            VirtualKey.Control or VirtualKey.LeftControl or VirtualKey.RightControl => VirtualKeyModifiers.Control,
            VirtualKey.Shift or VirtualKey.LeftShift or VirtualKey.RightShift => VirtualKeyModifiers.Shift,
            _ => VirtualKeyModifiers.None
        };
        if (modifier != VirtualKeyModifiers.None && this._selectionDrag is { Active: true } drag)
        {
            drag.Modifiers = down ? drag.Modifiers | modifier : drag.Modifiers & ~modifier;
            this.UpdateSelectionDrag();
        }
    }

    private void SelectionCaptureLost(object sender, PointerRoutedEventArgs args)
    {
        if (ReferenceEquals(args.OriginalSource, this.Items))
        {
            this.SelectionCanceled(sender, args);
        }
    }

    private void EndSelectionDrag()
    {
        var drag = this._selectionDrag;
        this._selectionDrag = null;
        if (drag?.Bounds is not null)
        {
            this.Items.LayoutUpdated -= this.SelectionLayoutUpdated;
            this.Items.ContainerContentChanging -= this.SelectionContainerChanged;
        }

        if (drag is { Active: true })
        {
            this._selectionScrollTimer?.Stop();
            this.Items.ReleasePointerCapture(drag.Pointer);
            if (this._selectionLayer is { } layer)
            {
                layer.Visibility = Visibility.Collapsed;
            }
        }
    }

    private void ScrollDuringSelection(DispatcherQueueTimer timer, object args)
    {
        if (this._selectionDrag is not { Active: true } drag || this._itemsScroll is not { } scroll)
        {
            return;
        }

        var x = Math.Clamp(scroll.HorizontalOffset + EdgeStep(drag.Position.X, scroll.ViewportWidth), 0, scroll.ScrollableWidth);
        var y = Math.Clamp(scroll.VerticalOffset + EdgeStep(drag.Position.Y, scroll.ViewportHeight), 0, scroll.ScrollableHeight);
        if (x != scroll.HorizontalOffset || y != scroll.VerticalOffset)
        {
            scroll.ChangeView(x, y, null, true);
        }

        static double EdgeStep(double position, double extent)
        {
            var zone = Math.Min(32, extent / 2);
            return Math.Clamp(position - zone, -32, 0) + Math.Clamp(position - (extent - zone), 0, 32);
        }
    }

    private void UpdateSelectionDrag()
    {
        if (this._selectionDrag is not { Active: true, Bounds: { } bounds } drag
            || this._itemsScroll is not { } scroll
            || this._selectionRectangle is not { } rectangle)
        {
            return;
        }

        var x = Math.Clamp(drag.Position.X, 0, scroll.ViewportWidth);
        var y = Math.Clamp(drag.Position.Y, 0, scroll.ViewportHeight);
        var originX = Math.Clamp(drag.Origin.X - scroll.HorizontalOffset, 0, scroll.ViewportWidth);
        var originY = Math.Clamp(drag.Origin.Y - scroll.VerticalOffset, 0, scroll.ViewportHeight);
        Canvas.SetLeft(rectangle, Math.Min(originX, x));
        Canvas.SetTop(rectangle, Math.Min(originY, y));
        rectangle.Width = Math.Max(1, Math.Abs(x - originX));
        rectangle.Height = Math.Max(1, Math.Abs(y - originY));

        if (this.RowsAt(y + scroll.VerticalOffset, bounds) is not { } end)
        {
            return;
        }

        var first = Math.Min(drag.StartRows.First, end.First);
        var after = Math.Max(drag.StartRows.After, end.After);
        var contentX = x + scroll.HorizontalOffset;
        var ranges = bounds.Intersections(first, after, Math.Min(drag.Origin.X, contentX), Math.Max(drag.Origin.X, contentX));
        if (ranges.Count > 0 && drag.Modifiers.HasFlag(VirtualKeyModifiers.Shift) && drag.Anchor >= 0)
        {
            ranges[0] = (Math.Min(ranges[0].First, drag.Anchor), ranges[0].After);
            ranges[^1] = (ranges[^1].First, Math.Max(ranges[^1].After, drag.Anchor + 1));
        }

        if (drag.LastRanges is null || drag.LastModifiers != drag.Modifiers || !drag.LastRanges.SequenceEqual(ranges))
        {
            drag.LastRanges = ranges;
            drag.LastModifiers = drag.Modifiers;
            this.ApplySelectionBand(drag, ranges, drag.Modifiers);
        }
    }

    private void SelectionLayoutUpdated(object? sender, object args)
    {
        if (this._selectionDrag?.Bounds is { } bounds)
        {
            bounds.CheckLayout = true;
        }
    }

    private void SelectionContainerChanged(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        this.InvalidateSelectionBounds();
    }

    private void InvalidateSelectionBounds()
    {
        if (this._selectionDrag?.Bounds is { } bounds)
        {
            bounds.Invalidated = true;
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(UIElement))]
    private void RefreshSelectionBounds(SelectionBounds bounds)
    {
        bounds.CheckLayout = false;
        if (this.Items.ItemsPanelRoot is not { } panel || this._itemsScroll?.Content is not UIElement content)
        {
            bounds.Rows.Clear();
            bounds.Panel = null;
            return;
        }

        var children = panel.Children;
        var panelOffset = panel.ActualOffset;
        var panelSize = panel.RenderSize;
        // Moving the rectangle also raises LayoutUpdated. Check layout values before measuring the rows again.
        if (!bounds.Invalidated
            && ReferenceEquals(bounds.Panel, panel)
            && bounds.ChildCount == children.Count
            && bounds.PanelOffset == panelOffset
            && bounds.PanelSize == panelSize
            && bounds.Rows.TrueForAll(row => row.Offset == row.Element.ActualOffset && row.Size == row.Element.RenderSize))
        {
            return;
        }

        bounds.Invalidated = false;
        bounds.Panel = panel;
        bounds.ChildCount = children.Count;
        bounds.PanelOffset = panelOffset;
        bounds.PanelSize = panelSize;
        bounds.PanelBounds = panel.TransformToVisual(content).TransformBounds(new Rect(0, 0, panel.ActualWidth, panel.ActualHeight));
        bounds.Rows.Clear();
        // Native AOT can expose the virtualizing panel as Panel. Its realized children still map to native item indices.
        foreach (var item in children)
        {
            var index = this.Items.IndexFromContainer(item);
            if (index < 0)
            {
                continue;
            }

            var size = item.RenderSize;
            var rect = size.Height > 0 ? item.TransformToVisual(content).TransformBounds(new Rect(default, size)) : Rect.Empty;
            bounds.Rows.Add(new SelectionRow(item, index, item.ActualOffset, size, rect));
            if (size.Height <= 0)
            {
                continue;
            }

            if (rect.Left == bounds.PanelBounds.Left && rect.Right == bounds.PanelBounds.Right)
            {
                bounds.CustomBounds.Remove(index);
            }
            else
            {
                bounds.CustomBounds[index] = (rect.Left, rect.Right);
            }
        }
    }

    // A point inside a row spans one index. A point in empty space is the gap before the next row.
    private (int First, int After)? RowsAt(double y, SelectionBounds bounds)
    {
        if (bounds.Invalidated || bounds.CheckLayout)
        {
            this.RefreshSelectionBounds(bounds);
        }

        var previous = -1;
        var next = int.MaxValue;
        var hit = -1;
        foreach (var row in bounds.Rows)
        {
            if (row.Size.Height <= 0)
            {
                continue;
            }

            if (y < row.Bounds.Top)
            {
                next = Math.Min(next, row.Index);
            }
            else if (y >= row.Bounds.Bottom)
            {
                previous = Math.Max(previous, row.Index);
            }
            else if (hit < 0)
            {
                hit = row.Index;
            }
            else
            {
                // A horizontal line must identify at most one row in a vertically stacked list.
                return null;
            }
        }

        if (hit >= 0)
        {
            return (hit, hit + 1);
        }

        var gap = next == int.MaxValue ? previous + 1 : next;
        return previous < 0 && next == int.MaxValue ? null : (gap, gap);
    }

    // Only change the native ranges where the desired selection differs, including virtualized rows between the endpoints.
    private void ApplySelectionBand(SelectionDrag drag, IReadOnlyList<(int First, int After)> ranges, VirtualKeyModifiers modifiers)
    {
        var extend = modifiers.HasFlag(VirtualKeyModifiers.Shift);
        var toggle = !extend && modifiers.HasFlag(VirtualKeyModifiers.Control);
        var current = this.Items.SelectedRanges.ToArray();
        var count = this.Items.Items.Count;
        var currentIndex = 0;
        var originalIndex = 0;
        var hitIndex = 0;
        for (var index = 0; index < count && ReferenceEquals(this._selectionDrag, drag);)
        {
            var next = count;
            var selected = IsSelectedAt(current, ref currentIndex, index, ref next);
            var previous = (extend || toggle) && IsSelectedAt(drag.OriginalSelection, ref originalIndex, index, ref next);
            while (hitIndex < ranges.Count && index >= ranges[hitIndex].After)
            {
                hitIndex++;
            }

            var inside = hitIndex < ranges.Count && index >= ranges[hitIndex].First;
            if (hitIndex < ranges.Count)
            {
                next = Math.Min(next, inside ? ranges[hitIndex].After : ranges[hitIndex].First);
            }

            var wanted = toggle ? previous ^ inside : previous || inside;
            if (selected != wanted)
            {
                var range = new ItemIndexRange(index, (uint)(next - index));
                if (wanted)
                {
                    this.Items.SelectRange(range);
                }
                else
                {
                    this.Items.DeselectRange(range);
                }
            }

            index = next;
        }

        static bool IsSelectedAt(ItemIndexRange[] ranges, ref int run, int index, ref int next)
        {
            while (run < ranges.Length && ranges[run].LastIndex < index)
            {
                run++;
            }

            if (run == ranges.Length)
            {
                return false;
            }

            var selected = ranges[run].FirstIndex <= index;
            next = Math.Min(next, selected ? ranges[run].LastIndex + 1 : ranges[run].FirstIndex);
            return selected;
        }
    }

    private sealed class SelectionDrag(
        Pointer pointer,
        ListViewItem? item,
        Point origin,
        Point pressPosition,
        (int First, int After) startRows,
        VirtualKeyModifiers modifiers,
        int anchor,
        ItemIndexRange[] originalSelection,
        FrameworkElement? handle,
        SelectionBounds? bounds)
    {
        internal readonly Pointer Pointer = pointer;
        internal readonly ListViewItem? Item = item;
        internal readonly FrameworkElement? Handle = handle;
        internal readonly object? PressedItem = item?.Content;
        internal readonly Point Origin = origin;
        internal readonly Point PressPosition = pressPosition;
        internal readonly (int First, int After) StartRows = startRows;
        internal readonly int Anchor = anchor;
        internal readonly ItemIndexRange[] OriginalSelection = originalSelection;
        internal readonly SelectionBounds? Bounds = bounds;
        internal VirtualKeyModifiers Modifiers = modifiers;
        internal Point Position = pressPosition;
        internal List<(int First, int After)>? LastRanges;
        internal VirtualKeyModifiers LastModifiers;
        internal bool Active;
    }

    private readonly record struct SelectionRow(UIElement Element, int Index, Vector3 Offset, Size Size, Rect Bounds);

    private sealed class SelectionBounds
    {
        internal readonly List<SelectionRow> Rows = [];
        internal readonly SortedDictionary<int, (double Left, double Right)> CustomBounds = [];
        internal Panel? Panel;
        internal Vector3 PanelOffset;
        internal Size PanelSize;
        internal Rect PanelBounds = Rect.Empty;
        internal int ChildCount;
        internal bool Invalidated = true;
        internal bool CheckLayout;

        // Keep measured exceptions as rows scroll out. Stretched rows share the panel's horizontal bounds.
        internal List<(int First, int After)> Intersections(int first, int after, double left, double right)
        {
            var ranges = new List<(int First, int After)>();
            var hitsPanel = left < this.PanelBounds.Right && right >= this.PanelBounds.Left;
            var start = first;
            foreach (var (index, bounds) in this.CustomBounds)
            {
                if (index >= after)
                {
                    break;
                }

                var hitsRow = bounds.Right > bounds.Left && left < bounds.Right && right >= bounds.Left;
                if (index < first || hitsRow == hitsPanel)
                {
                    continue;
                }

                if (!hitsPanel)
                {
                    ranges.Add((index, index + 1));
                }
                else if (start < index)
                {
                    ranges.Add((start, index));
                }

                start = index + 1;
            }

            if (hitsPanel && start < after)
            {
                ranges.Add((start, after));
            }

            return ranges;
        }
    }
}
