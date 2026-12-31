// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.Graphics.Canvas;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Charts;

// Reuse drawing hosts in paint order, releasing any unused slots even on an early return.
internal sealed partial class ChartDrawingFrame : IDisposable
{
    private readonly Canvas _plot;
    private readonly List<ChartDrawingLayer> _layers;
    private int _used;

    public ChartDrawingFrame(Canvas plot, List<ChartDrawingLayer> layers)
    {
        this._plot = plot;
        this._layers = layers;
        var children = plot.Children;
        if (layers.Count == 0)
        {
            children.Clear();
            return;
        }

        var slot = layers.Count - 1;
        for (var i = children.Count - 1; i >= 0; i--)
        {
            if (slot >= 0 && children[i] == layers[slot].Host)
            {
                slot--;
            }
            else
            {
                children.RemoveAt(i);
            }
        }
    }

    public int Count => this._used;

    public ChartDrawingLayer Add(Action<CanvasDrawingSession> draw, int zIndex = 0, Rect? clip = null)
    {
        var layer = this.Acquire<ChartDrawingLayer>();
        layer.Update(this._plot, draw, zIndex, clip);
        return layer;
    }

    // Each presenter uses a single layer type throughout the lifetime of its plot.
    public T Acquire<T>() where T : ChartDrawingLayer, new()
    {
        var children = this._plot.Children;
        var pending = this._layers.Count - this._used;
        T layer;
        if (pending == 0)
        {
            layer = new T();
            this._layers.Add(layer);
            children.Add(layer.Host);
        }
        else
        {
            layer = (T)this._layers[this._used];
            // Insert this frame's preceding XAML marks before the remaining hosts without unloading Win2D.
            var end = children.Count - pending;
            for (var i = children.IndexOf(layer.Host); i < end; i++)
            {
                var mark = children[i + pending];
                children.RemoveAt(i + pending);
                children.Insert(i, mark);
            }
        }

        this._used++;
        return layer;
    }

    public static void Clear(Canvas plot, List<ChartDrawingLayer> layers) => Trim(plot, layers, 0);

    public void Dispose() => Trim(this._plot, this._layers, this._used);

    private static void Trim(Canvas plot, List<ChartDrawingLayer> layers, int count)
    {
        while (layers.Count > count)
        {
            var last = layers.Count - 1;
            layers[last].Detach(plot);
            layers.RemoveAt(last);
        }
    }
}
