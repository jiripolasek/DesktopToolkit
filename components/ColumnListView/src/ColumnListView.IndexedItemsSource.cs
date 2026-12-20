// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections;
using System.Collections.Specialized;
using System.Runtime.CompilerServices;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class ColumnListView
{
    private sealed class ItemIdentityComparer : EqualityComparer<object>
    {
        internal static readonly ItemIdentityComparer Instance = new();

        public override bool Equals(object? left, object? right)
        {
            return ReferenceEquals(left, right)
                   || ((left is string or ValueType) && (right is string or ValueType) && object.Equals(left, right));
        }

        public override int GetHashCode(object item)
        {
            return item is string or ValueType ? item.GetHashCode() : RuntimeHelpers.GetHashCode(item);
        }
    }

    // Keep indexed access and let native scrolling find the exact instance first.
    private sealed partial class IndexedItemsSource(IList items) : IList, INotifyCollectionChanged
    {
        private NotifyCollectionChangedEventHandler? _collectionChanged;

        private IList MutableItems => items is Array ? throw new NotSupportedException() : items;

        public object? this[int index]
        {
            get => items[index];
            set => this.MutableItems[index] = value;
        }

        public int Count => items.Count;

        public bool IsReadOnly => items is Array || items.IsReadOnly;

        public bool IsFixedSize => items.IsFixedSize;

        public bool IsSynchronized => items.IsSynchronized;

        public object SyncRoot => items.SyncRoot;

        public bool Contains(object? value)
        {
            return items.Contains(value);
        }

        public int IndexOf(object? value)
        {
            var firstMatch = items.IndexOf(value);
            if (firstMatch < 0 || ItemIdentityComparer.Instance.Equals(items[firstMatch], value))
            {
                return firstMatch;
            }

            for (var index = firstMatch + 1; index < items.Count; index++)
            {
                if (ReferenceEquals(items[index], value))
                {
                    return index;
                }
            }

            return firstMatch;
        }

        public void CopyTo(Array array, int index)
        {
            items.CopyTo(array, index);
        }

        public IEnumerator GetEnumerator()
        {
            return items.GetEnumerator();
        }

        public int Add(object? value)
        {
            return this.MutableItems.Add(value);
        }

        public void Clear()
        {
            this.MutableItems.Clear();
        }

        public void Insert(int index, object? value)
        {
            this.MutableItems.Insert(index, value);
        }

        public void Remove(object? value)
        {
            this.MutableItems.Remove(value);
        }

        public void RemoveAt(int index)
        {
            this.MutableItems.RemoveAt(index);
        }

        public event NotifyCollectionChangedEventHandler? CollectionChanged
        {
            add
            {
                if (value is not null && this._collectionChanged is null && items is INotifyCollectionChanged observable)
                {
                    observable.CollectionChanged += this.SourceCollectionChanged;
                }

                this._collectionChanged += value;
            }

            remove
            {
                this._collectionChanged -= value;
                if (this._collectionChanged is null && items is INotifyCollectionChanged observable)
                {
                    observable.CollectionChanged -= this.SourceCollectionChanged;
                }
            }
        }

        private void SourceCollectionChanged(object? sender, NotifyCollectionChangedEventArgs args)
        {
            this._collectionChanged?.Invoke(this, args);
        }
    }
}
