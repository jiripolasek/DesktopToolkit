// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownViewer
{
    /// <summary>Identifies the ViewportRenderingThreshold dependency property.</summary>
    public static readonly DependencyProperty ViewportRenderingThresholdProperty = DependencyProperty.Register(
        nameof(ViewportRenderingThreshold), typeof(int), typeof(MarkdownViewer), new PropertyMetadata(0, OnContentChanged));

    private Grid? _surface;
    private MarkdownEditor? _viewport;

    /// <summary>Gets or sets the source length at which to force viewport layout. Zero uses automatic virtualization.</summary>
    /// <remarks>Both full and windowed layouts use the same Win2D renderer.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The threshold is negative.</exception>
    public int ViewportRenderingThreshold
    {
        get => (int)this.GetValue(ViewportRenderingThresholdProperty);
        set => this.SetValue(ViewportRenderingThresholdProperty, value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value)));
    }

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        var root = this.XamlRoot?.Size ?? default;
        var initialHeight = Math.Ceiling(this.FontSize * 1.5) + this.Padding.Top + this.Padding.Bottom;
        var width = double.IsFinite(availableSize.Width) ? availableSize.Width : root.Width > 0 ? root.Width : this.FontSize;
        var height = double.IsFinite(availableSize.Height) ? availableSize.Height : root.Height > 0 ? root.Height : initialHeight;
        // Bound the child canvas too when a scrolling parent offers an infinite viewport.
        var desired = base.MeasureOverride(new(width, height));
        if (this._viewport is null)
        {
            return desired;
        }

        this._viewport.SetViewerMeasureWidth(width);
        var content = this._viewport.ViewerContentSize;
        var overlay = this._findHost?.DesiredSize ?? default;
        // Give the first draw a viewport, including for an empty document.
        desired.Width = Math.Min(width, Math.Max(overlay.Width, content.Height > 0 ? Math.Max(1, content.Width) : width));
        desired.Height = Math.Min(height, Math.Max(overlay.Height, content.Height > 0 ? content.Height : initialHeight));
        return desired;
    }

    private void UpdateViewport()
    {
        if (this._viewport is null)
        {
            // The local style keeps host editor styles off the viewer's canvas.
            this._viewport = new MarkdownEditor { Style = new(typeof(MarkdownEditor)), IsViewerSurface = true, IsReadOnly = true };
            this._viewport.ViewerContentSizeChanged = this.InvalidateMeasure;
            this._viewport.Session.Recovery = this.Recovery;
            this.UpdateBlockRenderer();
            this._surface!.Children.Add(this._viewport);
        }

        var viewport = this._viewport;
        AutomationProperties.SetName(viewport, AutomationProperties.GetName(this));
        viewport.FontSize = this.FontSize;
        viewport.FontFamily = this.FontFamily;
        viewport.Foreground = this.Foreground;
        viewport.Background = this.Background;
        viewport.SetViewerPadding(this.Padding);
        viewport.MaxContentWidth = this.ContentWidthLimit;
        viewport.ResourceOwnerId = this.ResourceOwnerId;
        if (viewport.Configuration != this.Configuration)
        {
            viewport.Configuration = this.Configuration;
        }

        if (viewport.RenderResources != this.RenderResources)
        {
            viewport.RenderResources = this.RenderResources;
        }

        if (viewport.DocumentUri != this.DocumentUri)
        {
            viewport.DocumentUri = this.DocumentUri;
        }

        viewport.SetViewerThreshold(this.ViewportRenderingThreshold);
        var current = viewport.Session.Document;
        if (current.Snapshot != this.Document || current.ShowFrontMatter != this.ShowFrontMatter)
        {
            if (current.Snapshot != this.Document)
            {
                viewport.CloseSourceSurface();
            }

            viewport.Session.Present(this.Document, this.ShowFrontMatter);
        }
    }

    private void DetachViewport()
    {
        if (this._viewport is not { } viewport)
        {
            return;
        }

        this._viewport = null;
        viewport.ViewerContentSizeChanged = null;
        viewport.SetViewerBlockRenderer(null);
        viewport.Session.Recovery = new();
        viewport.Configuration = null;
        this._surface?.Children.Remove(viewport);
        this._surface = null;
    }
}
