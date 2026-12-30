// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Charts;

// The host survives reparenting. A Win2D control belongs to just one loaded lifetime.
internal sealed class ChartDrawingLayer
{
    private readonly Grid _host = new() { IsHitTestVisible = false };
    private CanvasControl? _surface;
    private Action<CanvasDrawingSession>? _draw;

    public ChartDrawingLayer()
    {
        this._host.Loaded += this.OnLoaded;
        this._host.Unloaded += this.OnUnloaded;
    }

    public static bool Fits(Canvas plot)
    {
        var scale = plot.XamlRoot?.RasterizationScale ?? 1;
        return plot.ActualWidth * scale is > 0 and <= 4096 && plot.ActualHeight * scale is > 0 and <= 4096;
    }

    public Grid Attach(Canvas plot, Action<CanvasDrawingSession> draw, int layer = 0)
    {
        this._draw = draw;
        this._host.Width = plot.ActualWidth;
        this._host.Height = plot.ActualHeight;
        Canvas.SetZIndex(this._host, layer);
        plot.Children.Add(this._host);
        this.Invalidate();
        return this._host;
    }

    public void Invalidate() => this._surface?.Invalidate();

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        if (this._surface is null)
        {
            this._surface = new CanvasControl { IsHitTestVisible = false };
            this._surface.Draw += this.OnDraw;
            this._host.Children.Add(this._surface);
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        if (!this._host.IsLoaded && this._surface is { } surface)
        {
            this._surface = null;
            surface.Draw -= this.OnDraw;
            this._host.Children.Remove(surface);
            surface.RemoveFromVisualTree();
        }
    }

    private void OnDraw(CanvasControl sender, CanvasDrawEventArgs args)
    {
        if (sender == this._surface)
        {
            this._draw?.Invoke(args.DrawingSession);
        }
    }
}
