// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;

namespace JPSoftworks.DesktopToolkit.Charts;

// The owning drawing surface releases all paths when it unloads or changes devices.
internal sealed partial class ChartGeometryCache<TKey> : IDisposable where TKey : notnull
{
    private readonly Dictionary<TKey, CanvasGeometry> _paths = [];
    private readonly Queue<TKey> _order = [];
    private CanvasDevice? _device;
    private int _limit;

    public void Begin(CanvasDevice device, ChartRenderingPreference preference)
    {
        var limit = preference switch
        {
            ChartRenderingPreference.PreferMemory => 0,
            ChartRenderingPreference.PreferPerformance => 512,
            _ => 128,
        };
        if (this._device != device || this._limit != limit)
        {
            this.Dispose();
            this._device = device;
            this._limit = limit;
        }
    }

    public Lease Get(TKey key, Func<CanvasDevice, TKey, CanvasGeometry> create)
    {
        if (this._paths.TryGetValue(key, out var path))
        {
            return new Lease(path, false);
        }

        path = create(this._device!, key);
        if (this._limit == 0)
        {
            return new Lease(path, true);
        }

        if (this._paths.Count == this._limit && this._paths.Remove(this._order.Dequeue(), out var oldest))
        {
            oldest.Dispose();
        }

        this._paths.Add(key, path);
        this._order.Enqueue(key);
        return new Lease(path, false);
    }

    public void Dispose()
    {
        foreach (var path in this._paths.Values)
        {
            path.Dispose();
        }

        this._paths.Clear();
        this._order.Clear();
        this._device = null;
    }

    internal readonly ref struct Lease(CanvasGeometry geometry, bool transient)
    {
        public CanvasGeometry Geometry => geometry;

        public void Dispose()
        {
            if (transient)
            {
                geometry.Dispose();
            }
        }
    }
}
