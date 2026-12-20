// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;
using Microsoft.UI.Xaml.Data;
using Windows.Foundation.Collections;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class ColumnListView
{
    private LocalSelectionOwner? _localSelectionOwner;
    private bool _selectionRefreshPending;
    private bool _selectionRefreshQueued;

    private void PrepareSelectionOwner(object? source)
    {
        this._selectionRefreshPending = false;
        if (source is ISelectionInfo)
        {
            this._localSelectionOwner = null;
        }
        else if (this._localSelectionOwner is null && this.Items.ItemsSource is ISelectionInfo)
        {
            // WinUI retains the last ISelectionInfo it saw when an ordinary source is assigned.
            this._localSelectionOwner = new LocalSelectionOwner();
            this.Items.ItemsSource = this._localSelectionOwner;
        }
        else
        {
            this._localSelectionOwner?.ClearSelection();
        }
    }

    private void UpdateLocalSelection(CollectionChange change, int index)
    {
        if (this._localSelectionOwner is not { } owner || !owner.OnItemsChanged(change, index, this.Items.Items.Count))
        {
            return;
        }

        this._selectionRefreshPending = true;
        if (this._selectionRefreshQueued)
        {
            return;
        }

        this._selectionRefreshQueued = this.DispatcherQueue.TryEnqueue(() =>
        {
            this._selectionRefreshQueued = false;
            if (this._selectionRefreshPending && this._localSelectionOwner is not null)
            {
                this._selectionRefreshPending = false;
                this.RefreshLocalSelection();
            }
        });
    }

    // A zero-length range refreshes the native selection properties and containers.
    private void RefreshLocalSelection()
    {
        this.Items.SelectRange(new ItemIndexRange(0, 0));
    }

    private sealed partial class LocalSelectionOwner : Collection<object>, ISelectionInfo
    {
        private SelectionRanges _ranges = new();

        internal int ItemCount { get; set; }

        public IReadOnlyList<ItemIndexRange> GetSelectedRanges()
        {
            return this._ranges;
        }

        public bool IsSelected(int index)
        {
            foreach (var range in this._ranges)
            {
                if (index < range.FirstIndex)
                {
                    break;
                }

                if (index < EndOf(range))
                {
                    return true;
                }
            }

            return false;
        }

        public void SelectRange(ItemIndexRange itemIndexRange)
        {
            var first = itemIndexRange.FirstIndex;
            var after = Math.Min(EndOf(itemIndexRange), this.ItemCount);
            if (first < 0 || first >= after)
            {
                return;
            }

            var next = new SelectionRanges();
            foreach (var range in this._ranges)
            {
                if (range.FirstIndex <= first)
                {
                    Append(next, range.FirstIndex, EndOf(range));
                }
                else
                {
                    Append(next, first, after);
                    first = range.FirstIndex;
                    after = EndOf(range);
                }
            }

            Append(next, first, after);
            this._ranges = next;
        }

        public void DeselectRange(ItemIndexRange itemIndexRange)
        {
            var first = itemIndexRange.FirstIndex;
            var after = EndOf(itemIndexRange);
            if (first < 0 || first >= after)
            {
                return;
            }

            var next = new SelectionRanges();
            foreach (var range in this._ranges)
            {
                Append(next, range.FirstIndex, Math.Min(EndOf(range), first));
                Append(next, Math.Max(range.FirstIndex, after), EndOf(range));
            }

            this._ranges = next;
        }

        internal void ClearSelection()
        {
            this._ranges = new SelectionRanges();
        }

        internal bool OnItemsChanged(CollectionChange change, int index, int itemCount)
        {
            this.ItemCount = itemCount;
            if (this._ranges.Count == 0)
            {
                return false;
            }

            if (change == CollectionChange.Reset)
            {
                this.ClearSelection();
                return true;
            }

            if (index >= EndOf(this._ranges[^1]) || (change == CollectionChange.ItemChanged && !this.IsSelected(index)))
            {
                return false;
            }

            var next = new SelectionRanges();
            foreach (var range in this._ranges)
            {
                var first = range.FirstIndex;
                var after = EndOf(range);
                Append(next, first, Math.Min(after, index));
                if (after > index)
                {
                    switch (change)
                    {
                        case CollectionChange.ItemInserted:
                            Append(next, Math.Max(first, index) + 1, after + 1);
                            break;
                        case CollectionChange.ItemRemoved:
                            Append(next, Math.Max(first, index + 1) - 1, after - 1);
                            break;
                        case CollectionChange.ItemChanged:
                            Append(next, Math.Max(first, index + 1), after);
                            break;
                    }
                }
            }

            this._ranges = next;
            return true;
        }

        private static int EndOf(ItemIndexRange range)
        {
            return (int)Math.Min(int.MaxValue, (long)range.FirstIndex + range.Length);
        }

        private static void Append(SelectionRanges ranges, int first, int after)
        {
            if (first >= after)
            {
                return;
            }

            if (ranges.Count > 0 && EndOf(ranges[^1]) >= first)
            {
                var previous = ranges[^1];
                ranges[^1] = new ItemIndexRange(previous.FirstIndex, (uint)(Math.Max(after, EndOf(previous)) - previous.FirstIndex));
            }
            else
            {
                ranges.Add(new ItemIndexRange(first, (uint)(after - first)));
            }
        }
    }

    [WinRT.GeneratedWinRTExposedType]
    private sealed partial class SelectionRanges : List<ItemIndexRange>, IReadOnlyList<ItemIndexRange>
    {
    }
}
