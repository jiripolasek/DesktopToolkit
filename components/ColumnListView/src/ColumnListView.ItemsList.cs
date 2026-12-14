// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class ColumnListView
{
    private sealed partial class ColumnItemsList : ListView
    {
        private readonly ColumnListView _owner;
        private readonly Dictionary<ListViewItem, ColumnRow?> _containers = [];
        private bool _refreshQueued;
        private bool _waitingForRowLayout;

        internal ColumnItemsList(ColumnListView owner)
        {
            this._owner = owner;
            this.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            this.FocusVisualPrimaryThickness = new Thickness(1);
            this.FocusVisualSecondaryThickness = default;
            this.IsTabStop = true;
            this.SelectionMode = ListViewSelectionMode.Extended;
            this.TabFocusNavigation = KeyboardNavigationMode.Local;
            this.Loaded += this.ListLoaded;
            this.Unloaded += this.ListUnloaded;
            this.ContainerContentChanging += this.ContainerChanging;
        }

        protected override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            this.ConnectScrollViewer();
            this.QueueRefresh();
        }

        protected override void OnItemTemplateChanged(DataTemplate oldItemTemplate, DataTemplate newItemTemplate)
        {
            this.DetachRows();
            base.OnItemTemplateChanged(oldItemTemplate, newItemTemplate);
            this.QueueRefresh();
        }

        [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewItem))]
        protected override void PrepareContainerForItemOverride(DependencyObject element, object item)
        {
            if (element is ListViewItem container)
            {
                this.ReleaseContainer(container);
                this._containers[container] = null;
            }

            base.PrepareContainerForItemOverride(element, item);
            this.QueueRefresh();
        }

        [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewItem))]
        protected override void ClearContainerForItemOverride(DependencyObject element, object item)
        {
            if (element is ListViewItem container)
            {
                this.ReleaseContainer(container);
            }

            base.ClearContainerForItemOverride(element, item);
        }

        [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewItem))]
        internal ColumnRow? RowFor(int index, object item)
        {
            // Editing can start as soon as the target enters layout.
            if (this.IsLoaded
                && this.ContainerFromIndex(index) is ListViewItem { ContentTemplateRoot: ColumnRow { IsLoaded: true } row } container
                && IsSameItem(row.DataContext, item))
            {
                this.AttachColumnRow(container, row);
                return row;
            }

            return null;
        }

        [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewItem))]
        private void ContainerChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            if (args.ItemContainer is not ListViewItem container)
            {
                return;
            }

            // WinUI can reuse a parked container for the same item without preparing it again.
            if (args.InRecycleQueue)
            {
                this.ReleaseContainer(container);
            }
            else
            {
                this._containers.TryAdd(container, null);
                this.QueueRefresh();
            }
        }

        [WinRT.DynamicWindowsRuntimeCast(typeof(ScrollViewer))]
        private void ConnectScrollViewer()
        {
            this._owner.SetItemsScrollViewer(this.GetTemplateChild("ScrollViewer") as ScrollViewer);
        }

        private void ListLoaded(object sender, RoutedEventArgs args)
        {
            this.ConnectScrollViewer();
            this.QueueRefresh();
        }

        private void ListUnloaded(object sender, RoutedEventArgs args)
        {
            if (ElementLifetime.IsConnected(this))
            {
                return;
            }

            this._owner.EndSelectionDrag();
            this._owner.SetItemsScrollViewer(null);
            this.SetWaitingForRowLayout(false);
            this.DetachRows();
        }

        private void DetachRows()
        {
            foreach (var container in this._containers.Keys.ToArray())
            {
                this.DetachRow(container);
                this._owner.DetachCompactRow(container);
            }
        }

        internal void QueueRefresh()
        {
            if (this.IsLoaded && !this._refreshQueued)
            {
                // Template roots are created during layout, after container preparation.
                this._refreshQueued = this.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, this.RefreshRows);
            }
        }

        private void SetWaitingForRowLayout(bool wait)
        {
            if (wait == this._waitingForRowLayout)
            {
                return;
            }

            this._waitingForRowLayout = wait;
            if (wait)
            {
                this.LayoutUpdated += this.PendingRowLayoutUpdated;
            }
            else
            {
                this.LayoutUpdated -= this.PendingRowLayoutUpdated;
            }
        }

        private void PendingRowLayoutUpdated(object? sender, object args)
        {
            this.QueueRefresh();
        }

        [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
        private void RefreshRows()
        {
            this._refreshQueued = false;
            if (!this.IsLoaded)
            {
                return;
            }

            var usesColumns = this._owner.ShowColumns || this._owner.CompactItemTemplate is null;
            var waitForLayout = false;
            foreach (var container in this._containers.Keys.ToArray())
            {
                if (!this._containers.ContainsKey(container) || this.IndexFromContainer(container) < 0)
                {
                    continue;
                }

                if (container.ContentTemplateRoot is not FrameworkElement { IsLoaded: true } root)
                {
                    // WinUI can use the compact template's ListViewItem as the row itself.
                    if (!usesColumns
                        && this._owner.EffectiveCheckBoxes == SelectionCheckBoxMode.Default
                        && container.IsLoaded
                        && !ReferenceEquals(container.ContentTemplate, this.ItemTemplate))
                    {
                        this._owner.AttachCompactRow(container, container);
                    }
                    else
                    {
                        waitForLayout = true;
                    }

                    continue;
                }

                if (usesColumns && root is ColumnRow row)
                {
                    this.AttachColumnRow(container, row);
                }
                else if (!usesColumns)
                {
                    this._owner.AttachCompactRow(container, root);
                }
            }

            this.SetWaitingForRowLayout(waitForLayout && this.IsLoaded);
        }

        private void AttachColumnRow(ListViewItem container, ColumnRow row)
        {
            if (this._containers.TryGetValue(container, out var attached) && ReferenceEquals(attached, row))
            {
                return;
            }

            this.DetachRow(container);
            this._containers[container] = row;
            row.Unloaded += this.RowUnloaded;
            this._owner.RegisterRow(row, container);
        }

        private void RowUnloaded(object sender, RoutedEventArgs args)
        {
            if (sender is ColumnRow { Container: { } container } row && !ElementLifetime.IsConnected(row))
            {
                this.DetachRow(container);
                this.QueueRefresh();
            }
        }

        private void DetachRow(ListViewItem container)
        {
            if (this._containers.TryGetValue(container, out var row) && row is not null)
            {
                this._containers[container] = null;
                this.UnregisterRow(row);
            }
        }

        private void ReleaseContainer(ListViewItem container)
        {
            this._owner.DetachCompactRow(container);
            if (this._containers.Remove(container, out var row) && row is not null)
            {
                this.UnregisterRow(row);
            }

            if (this._containers.Count == 0)
            {
                this.SetWaitingForRowLayout(false);
            }
        }

        private void UnregisterRow(ColumnRow row)
        {
            row.Unloaded -= this.RowUnloaded;
            this._owner.UnregisterRow(row);
        }
    }
}
