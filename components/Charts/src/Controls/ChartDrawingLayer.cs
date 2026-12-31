// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Charts;

// The canvas belongs to one loaded lifetime. Only the drawing callback changes between frames.
internal class ChartDrawingLayer
{
    private CanvasControl? _surface;
    private Action<CanvasDrawingSession>? _draw;
    private bool _preview;

    private Thickness _surfaceMargin;

    protected Thickness SurfaceMargin
    {
        get => this._surfaceMargin;
        set
        {
            this._surfaceMargin = value;
            if (this._surface is { } surface && surface.Margin != value)
            {
                surface.Margin = value;
            }
        }
    }

    public ChartDrawingLayer()
    {
        this.Host.Loaded += this.OnLoaded;
        this.Host.Unloaded += this.OnUnloaded;
    }

    public Grid Host { get; } = new() { IsHitTestVisible = false };

    public static bool Fits(Canvas plot)
    {
        var scale = plot.XamlRoot?.RasterizationScale ?? 1;
        return plot.ActualWidth * scale is > 0 and <= 4096 && plot.ActualHeight * scale is > 0 and <= 4096;
    }

    public Grid Attach(Canvas plot, Action<CanvasDrawingSession> draw, int layer = 0)
    {
        this.SetContent(plot, draw, layer);
        plot.Children.Add(this.Host);
        this.Invalidate();
        return this.Host;
    }

    public void Update(Canvas plot, Action<CanvasDrawingSession> draw, int zIndex, Rect? clip)
    {
        this.SetContent(plot, draw, zIndex);
        this.Host.Clip = clip is { } bounds ? new RectangleGeometry { Rect = bounds } : null;
        this.ResetPreview();
        this.Invalidate();
    }

    protected void SetContent(Canvas plot, Action<CanvasDrawingSession> draw, int zIndex)
    {
        this._draw = draw;
        this.Host.Width = plot.ActualWidth;
        this.Host.Height = plot.ActualHeight;
        this.Host.Opacity = 1;
        Canvas.SetZIndex(this.Host, zIndex);
    }

    protected void ResetPreview()
    {
        if (this._preview && this._surface is { } surface)
        {
            ElementCompositionPreview.GetElementVisual(surface).TransformMatrix = Matrix4x4.Identity;
            this._preview = false;
        }
    }

    public void Preview(Matrix4x4 transform)
    {
        if (this._surface is { } surface)
        {
            ElementCompositionPreview.GetElementVisual(surface).TransformMatrix = transform;
            this._preview = true;
        }
    }

    public void Invalidate() => this._surface?.Invalidate();

    public void Detach(Canvas plot)
    {
        this._draw = null;
        this.Host.Loaded -= this.OnLoaded;
        this.Host.Unloaded -= this.OnUnloaded;
        this.ReleaseSurface();
        plot.Children.Remove(this.Host);
    }

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        if (this._surface is null)
        {
            this._surface = new CanvasControl { IsHitTestVisible = false, Margin = this.SurfaceMargin };
            this._surface.Draw += this.OnDraw;
            this.Host.Children.Add(this._surface);
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        if (!this.Host.IsLoaded)
        {
            this.ReleaseSurface();
        }
    }

    protected virtual void ReleaseResources()
    {
    }

    private void ReleaseSurface()
    {
        this.ReleaseResources();
        if (this._surface is { } surface)
        {
            this._surface = null;
            this._preview = false;
            surface.Draw -= this.OnDraw;
            this.Host.Children.Remove(surface);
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
