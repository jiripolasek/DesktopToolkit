// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Charts;

public sealed partial class LiveAreaGraph
{
    // All reads and writes are under _syncRoot. The draw thread gets a separate snapshot.
    private sealed partial class SampleHistory : IReadOnlyList<GraphSample>
    {
        private GraphSample[] _items = [];
        private int _head;

        public int Count { get; private set; }

        public GraphSample this[int index]
        {
            get => this._items[this.Offset(index)];
            set => this._items[this.Offset(index)] = value;
        }

        public void Add(GraphSample sample)
        {
            if (this.Count == this._items.Length)
            {
                var expanded = new GraphSample[Math.Max(16, checked(this.Count * 2))];
                this.CopyTo(0, expanded, this.Count);
                this._items = expanded;
                this._head = 0;
            }

            this._items[this.Offset(this.Count)] = sample;
            this.Count++;
        }

        public void RemoveFirst()
        {
            this._items[this._head] = null!;
            this._head = this.Offset(1);
            this.Count--;
        }

        public void Clear()
        {
            this._items = [];
            this.Count = this._head = 0;
        }

        public void CopyTo(int start, GraphSample[] destination, int count)
        {
            if (count == 0)
            {
                return;
            }

            var index = this.Offset(start);
            var first = Math.Min(count, this._items.Length - index);
            this._items.AsSpan(index, first).CopyTo(destination);
            this._items.AsSpan(0, count - first).CopyTo(destination.AsSpan(first));
        }

        public int Bound(DateTimeOffset time, bool after)
        {
            var low = 0;
            var high = this.Count;
            while (low < high)
            {
                var middle = low + (high - low) / 2;
                var timestamp = this[middle].Timestamp;
                if (timestamp < time || (after && timestamp == time))
                {
                    low = middle + 1;
                }
                else
                {
                    high = middle;
                }
            }

            return low;
        }

        private int Offset(int index)
        {
            var remaining = this._items.Length - this._head;
            return index < remaining ? this._head + index : index - remaining;
        }

        public IEnumerator<GraphSample> GetEnumerator()
        {
            for (var i = 0; i < this.Count; i++)
            {
                yield return this[i];
            }
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => this.GetEnumerator();
    }
}
