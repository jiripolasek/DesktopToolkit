// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownViewer
{
    /// <summary>Identifies the <see cref="IsImagePreloadingEnabled"/> dependency property.</summary>
    public static readonly DependencyProperty IsImagePreloadingEnabledProperty = DependencyProperty.Register(
        nameof(IsImagePreloadingEnabled), typeof(bool), typeof(MarkdownViewer), new PropertyMetadata(false, OnContentChanged));

    /// <summary>Identifies the <see cref="ImagePreloadDistance"/> dependency property.</summary>
    public static readonly DependencyProperty ImagePreloadDistanceProperty = DependencyProperty.Register(
        nameof(ImagePreloadDistance), typeof(double), typeof(MarkdownViewer), new PropertyMetadata(2d, OnContentChanged));

    /// <summary>Identifies the ViewportRenderingThreshold dependency property.</summary>
    public static readonly DependencyProperty ViewportRenderingThresholdProperty = DependencyProperty.Register(
        nameof(ViewportRenderingThreshold), typeof(int), typeof(MarkdownViewer), new PropertyMetadata(0, OnContentChanged));

    private readonly TranslateTransform _viewportPlacement = new();
    private readonly List<ScrollAncestor> _scrollAncestors = [];

    private Panel? _surface;
    private MarkdownEditor? _viewport;
    private (FrameworkElement Host, FrameworkElement Viewport)? _parentScroller;
    private Rect _parentViewport;
    private bool _scrollWithParent;
    private bool _unboundedMeasure;
    private bool _parentMeasureQueued;
    private bool _imageNotificationQueued;

    /// <summary>Occurs when document image load states change. Call <see cref="GetImageLoadStates"/> for the current snapshot.</summary>
    /// <remarks>Delivered on the UI thread. A single notification can cover changes to several images or skip intermediate states.</remarks>
    public event EventHandler? ImageLoadStatesChanged;

    /// <summary>Gets or sets whether to load nearby document images before they scroll into view. The default is false.</summary>
    /// <remarks>
    /// When enabled, the viewer can preload up to two nearby images at a time within <see cref="ImagePreloadDistance"/>.
    /// Visible requests take priority. Among nearby images, the viewer favors the direction of scrolling.
    /// The viewer pauses additional preloads when their results would not fit.
    /// Use <see cref="MarkdownConfiguration.GetImageMetadata"/> to exclude individual images.
    /// Preloading can call <see cref="MarkdownConfiguration.OpenImageAsync"/> or access the network before an image appears.
    /// Link icons and emoji artwork load only when visible.
    /// </remarks>
    public bool IsImagePreloadingEnabled
    {
        get => (bool)this.GetValue(IsImagePreloadingEnabledProperty);
        set => this.SetValue(IsImagePreloadingEnabledProperty, value);
    }

    /// <summary>Gets or sets the preload distance above and below the visible area in viewport heights. The default is 2.</summary>
    /// <remarks>
    /// Applies when <see cref="IsImagePreloadingEnabled"/> is true. Zero loads only visible images.
    /// When a parent scrolls the document, one unit is the height of the parent's viewport, even if only part
    /// of the viewer is visible. A fully hidden viewer makes no requests. Shortening the range cancels obsolete preloads.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The distance is negative or nonfinite.</exception>
    public double ImagePreloadDistance
    {
        get => (double)this.GetValue(ImagePreloadDistanceProperty);
        set => this.SetValue(ImagePreloadDistanceProperty, double.IsFinite(value) && value >= 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value)));
    }

    /// <summary>Returns a snapshot of document images requested or queued by this viewer, excluding link icons.</summary>
    /// <remarks>
    /// Call on the UI thread. Equal <see cref="MarkdownImageSource"/> values share one entry.
    /// Unrequested images and requests canceled before their first result are omitted. A missing key yields
    /// <see cref="MarkdownImageLoadState.NotRequested"/> with GetValueOrDefault. The snapshot does not update in place.
    /// </remarks>
    public IReadOnlyDictionary<MarkdownImageSource, MarkdownImageLoadState> GetImageLoadStates()
    {
        return this._viewport?.GetImageLoadStates() ?? new Dictionary<MarkdownImageSource, MarkdownImageLoadState>();
    }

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
        var viewportHeight = double.IsFinite(availableSize.Height) ? availableSize.Height : root.Height > 0 ? root.Height : initialHeight;
        this._unboundedMeasure = double.IsPositiveInfinity(availableSize.Height);
        var heightLimit = this.GetHeightLimit(viewportHeight);
        var measureHeight = double.IsFinite(heightLimit) ? heightLimit : viewportHeight;
        var desired = base.MeasureOverride(new(width, measureHeight));
        if (this._viewport is not { } viewport)
        {
            return desired;
        }

        var scrollWithParent = double.IsPositiveInfinity(heightLimit) && !viewport.UsingSourceSurface;
        this.SetParentScrolling(viewport, scrollWithParent);
        var widthLimit = this.Width > 0 ? Math.Min(this.Width, this.MaxWidth) : this.MaxWidth;
        viewport.SetViewerMeasureWidth(width, widthLimit);
        var content = viewport.ViewerContentSize;
        var overlay = this._findHost?.DesiredSize ?? default;
        var surfaceHeight = this._surface!.DesiredSize.Height;
        var templateHeight = Math.Max(0, desired.Height - Math.Max(surfaceHeight, overlay.Height));
        // Give the first draw a viewport, including for an empty document.
        desired.Width = Math.Min(width, Math.Max(overlay.Width, content.Height > 0 ? Math.Max(1, content.Width) : width));
        var documentHeight = content.Height > 0 ? content.Height : initialHeight;
        desired.Height = Math.Min(
            scrollWithParent ? heightLimit : measureHeight, Math.Max(overlay.Height, documentHeight) + templateHeight);
        if (scrollWithParent)
        {
            // Keep the Win2D surface viewport-sized when the document itself fills the page.
            viewport.Height = this.GetDrawingHeight(documentHeight, viewportHeight);
        }

        return desired;
    }

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        var size = base.ArrangeOverride(finalSize);
        this.PositionViewport();
        return size;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ScrollViewer))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ScrollView))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ScrollContentPresenter))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ScrollPresenter))]
    private double GetHeightLimit(double fallback)
    {
        var observed = 0;
        var limit = fallback;
        this._parentScroller = null;
        if (this._unboundedMeasure)
        {
            FrameworkElement? scrollPresenter = null;
            for (var parent = VisualTreeHelper.GetParent(this);
                 parent is FrameworkElement element;
                 parent = VisualTreeHelper.GetParent(parent))
            {
                var measuredLimit = GetAncestorHeightLimit(element);
                var canScroll = false;
                switch (element)
                {
                    case ScrollContentPresenter or ScrollPresenter:
                        scrollPresenter = element;
                        continue;
                    case ScrollViewer scroller:
                        this.ObserveScrollAncestor(
                            scroller, ref observed, ScrollViewer.VerticalScrollModeProperty,
                            ScrollViewer.VerticalScrollBarVisibilityProperty, measuredLimit);
                        canScroll = scroller.VerticalScrollMode != ScrollMode.Disabled
                                    && scroller.VerticalScrollBarVisibility != ScrollBarVisibility.Disabled;
                        break;
                    case ScrollView scroller:
                        this.ObserveScrollAncestor(
                            scroller, ref observed, ScrollView.VerticalScrollModeProperty, MaxHeightProperty, measuredLimit);
                        canScroll = scroller.VerticalScrollMode != ScrollingScrollMode.Disabled;
                        break;
                    case var _ when scrollPresenter is not null:
                        continue;
                    default:
                        this.ObserveScrollAncestor(element, ref observed, HeightProperty, MaxHeightProperty, measuredLimit);
                        break;
                }

                if (canScroll && double.IsFinite(measuredLimit))
                {
                    this._parentScroller = (element, scrollPresenter ?? element);
                    limit = double.PositiveInfinity;
                    break;
                }

                if (double.IsFinite(measuredLimit))
                {
                    limit = Math.Min(fallback, measuredLimit);
                    break;
                }

                scrollPresenter = null;
            }
        }

        this.StopObservingScrollAncestors(observed);
        return limit;
    }

    private static double GetAncestorHeightLimit(FrameworkElement element)
    {
        var explicitLimit = double.IsFinite(element.Height) ? Math.Min(element.Height, element.MaxHeight) : element.MaxHeight;
        var offeredHeight = LayoutInformation.GetAvailableSize(element).Height;
        return offeredHeight > 0 ? Math.Min(explicitLimit, offeredHeight) : explicitLimit;
    }

    private void ObserveScrollAncestor(
        FrameworkElement element,
        ref int index,
        DependencyProperty first,
        DependencyProperty second,
        double heightLimit)
    {
        if (!this.IsLoaded)
        {
            return;
        }

        if (index >= this._scrollAncestors.Count || this._scrollAncestors[index].Element != element)
        {
            this.StopObservingScrollAncestors(index);
            if (index == 0)
            {
                this.LayoutUpdated += this.OnScrollAncestorLayoutUpdated;
            }

            var firstToken = element.RegisterPropertyChangedCallback(first, this.OnScrollAncestorChanged);
            var secondToken = element.RegisterPropertyChangedCallback(second, this.OnScrollAncestorChanged);
            this._scrollAncestors.Add(new(element, first, firstToken, second, secondToken, heightLimit));
        }
        else
        {
            this._scrollAncestors[index] = this._scrollAncestors[index] with { HeightLimit = heightLimit };
        }

        index++;
    }

    private void StopObservingScrollAncestors(int start)
    {
        if (start == 0 && this._scrollAncestors.Count > 0)
        {
            this.LayoutUpdated -= this.OnScrollAncestorLayoutUpdated;
        }

        for (var index = this._scrollAncestors.Count - 1; index >= start; index--)
        {
            var ancestor = this._scrollAncestors[index];
            ancestor.Element.UnregisterPropertyChangedCallback(ancestor.FirstProperty, ancestor.FirstToken);
            ancestor.Element.UnregisterPropertyChangedCallback(ancestor.SecondProperty, ancestor.SecondToken);
            this._scrollAncestors.RemoveAt(index);
        }
    }

    private void OnScrollAncestorChanged(DependencyObject sender, DependencyProperty property)
    {
        this.InvalidateMeasure();
    }

    private void OnScrollAncestorLayoutUpdated(object? sender, object args)
    {
        if (this._parentMeasureQueued)
        {
            return;
        }

        // A fixed row can change the offered height without changing the stack's actual height.
        foreach (var ancestor in this._scrollAncestors)
        {
            if (ancestor.HeightLimit != GetAncestorHeightLimit(ancestor.Element))
            {
                this._parentMeasureQueued = this.DispatcherQueue.TryEnqueue(() =>
                {
                    this._parentMeasureQueued = false;
                    if (this.IsLoaded && this._unboundedMeasure)
                    {
                        this.InvalidateMeasure();
                    }
                });
                return;
            }
        }
    }

    private static double GetVisibleHeight(Rect viewport, double documentHeight)
    {
        return double.IsFinite(viewport.Top) && double.IsFinite(viewport.Height)
            ? Math.Max(0, Math.Min(documentHeight, viewport.Bottom) - Math.Max(0, viewport.Top))
            : 0;
    }

    private double GetDrawingHeight(double documentHeight, double fallback)
    {
        var visibleHeight = GetVisibleHeight(this._parentViewport, documentHeight);
        var viewportHeight = this._parentViewport.Height is > 0 and < double.PositiveInfinity ? this._parentViewport.Height : fallback;
        return Math.Min(documentHeight, visibleHeight >= 1 ? visibleHeight : viewportHeight);
    }

    private void SetParentScrolling(MarkdownEditor viewport, bool enabled)
    {
        if (this._scrollWithParent == enabled)
        {
            return;
        }

        this._scrollWithParent = enabled;
        this._viewportPlacement.Y = 0;
        viewport.VerticalAlignment = enabled ? VerticalAlignment.Top : VerticalAlignment.Stretch;
        viewport.RenderTransform = enabled ? this._viewportPlacement : null;
        viewport.SetViewerScrollHost(enabled ? this.ScrollParentTo : null);
        this.PositionFindBar();
        if (!enabled)
        {
            viewport.ClearValue(HeightProperty);
        }
    }

    private void OnEffectiveViewportChanged(FrameworkElement sender, EffectiveViewportChangedEventArgs args)
    {
        this._parentViewport = args.EffectiveViewport;
        this._viewport?.SetViewerImageClip(this._parentViewport);
        if (this._scrollWithParent
            && this._viewport is { } viewport
            && Math.Abs(viewport.Height - this.GetDrawingHeight(sender.ActualHeight, viewport.Height)) >= .5)
        {
            this.InvalidateMeasure();
        }

        this.PositionViewport();
    }

    private void PositionViewport()
    {
        if (this._scrollWithParent && this._viewport is { } viewport && this._surface is { } surface)
        {
            var documentHeight = surface.ActualHeight;
            var top = double.IsFinite(this._parentViewport.Top) ? this._parentViewport.Top : 0;
            var offset = Math.Clamp(top, 0, Math.Max(0, documentHeight - viewport.ActualHeight));
            // Place the reader over the document range it displays.
            this._viewportPlacement.Y = offset;
            var parentHeight = this._parentViewport.Height is > 0 and < double.PositiveInfinity ? this._parentViewport.Height : 0;
            viewport.SyncViewerScrollOffset(offset, GetVisibleHeight(this._parentViewport, documentHeight) >= 1, parentHeight);
            this.UpdateFindBarPlacement();
        }
    }

    private void ScrollParentTo(BringIntoViewOptions options, bool documentNavigation)
    {
        if (this._surface is not { } surface)
        {
            return;
        }

        if (documentNavigation
            && this._parentScroller is { Host: ScrollViewer { BringIntoViewOnFocusChange: false } scroller, Viewport: var viewport }
            && options.TargetRect is { } target)
        {
            scroller.UpdateLayout();
            if (this._surface != surface || this._parentScroller?.Host != scroller)
            {
                return;
            }

            var bounds = surface.TransformToVisual(viewport).TransformBounds(target);
            var top = bounds.Top + scroller.VerticalOffset;
            var bottom = bounds.Bottom + scroller.VerticalOffset;
            var offset = options.VerticalAlignmentRatio switch
            {
                0 => top,
                1 => bottom - scroller.ViewportHeight,
                _ => Math.Min(top, Math.Max(scroller.VerticalOffset, bottom - scroller.ViewportHeight)),
            };
            scroller.ChangeView(null, Math.Clamp(offset, 0, scroller.ScrollableHeight), null, true);
        }
        else
        {
            surface.StartBringIntoView(options);
        }
    }

    private void QueueImageNotification()
    {
        if (this.ImageLoadStatesChanged is not null && !this._imageNotificationQueued)
        {
            this._imageNotificationQueued = this.DispatcherQueue.TryEnqueue(() =>
            {
                this._imageNotificationQueued = false;
                this.Recovery.Observe(this.ImageLoadStatesChanged, handler => handler(this, EventArgs.Empty), nameof(this.ImageLoadStatesChanged));
            });
        }
    }

    private void UpdateViewport()
    {
        if (this._viewport is null)
        {
            // The local style keeps host editor styles off the viewer's canvas.
            this._viewport = new MarkdownEditor { Style = new(typeof(MarkdownEditor)), IsViewerSurface = true, IsReadOnly = true };
            this._viewport.ViewerContentSizeChanged = this.InvalidateMeasure;
            this._viewport.ViewerImageStatesChanged = this.QueueImageNotification;
            this._viewport.ViewerLineNumbersChanged = value => this.ShowCodeLineNumbers = value;
            this._viewport.Session.Recovery = this.Recovery;
            this.UpdateBlockRenderer();
            this._surface!.EffectiveViewportChanged += this.OnEffectiveViewportChanged;
            this._surface!.Children.Add(this._viewport);
        }

        var viewport = this._viewport;
        AutomationProperties.SetName(viewport, AutomationProperties.GetName(this));
        viewport.SetViewerFontSize(this.FontSize, this.ReadLocalValue(FontSizeProperty) != DependencyProperty.UnsetValue);
        viewport.FontFamily = this.FontFamily;
        viewport.Foreground = this.Foreground;
        viewport.Background = this.Background;
        viewport.SetViewerPadding(this.Padding);
        viewport.MaxContentWidth = this.ContentWidthLimit;
        viewport.CanToggleCodeLineNumbers = this.CanToggleCodeLineNumbers;
        viewport.ShowCodeLineNumbers = this.ShowCodeLineNumbers;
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
        var distance = this.ImagePreloadDistance;
        viewport.SetImagePreloadDistance(this.IsImagePreloadingEnabled && double.IsFinite(distance) && distance > 0 ? distance : 0);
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

        this.SetParentScrolling(viewport, false);
        this._parentScroller = null;
        this._parentViewport = default;
        this._surface!.EffectiveViewportChanged -= this.OnEffectiveViewportChanged;
        this._viewport = null;
        viewport.ViewerContentSizeChanged = null;
        viewport.ViewerImageStatesChanged = null;
        if (viewport.HasViewerImageStates)
        {
            this.QueueImageNotification();
        }

        viewport.ViewerLineNumbersChanged = null;
        viewport.SetViewerBlockRenderer(null);
        viewport.Session.Recovery = new();
        viewport.Configuration = null;
        this._surface?.Children.Remove(viewport);
        this._surface = null;
    }

    private readonly record struct ScrollAncestor(
        FrameworkElement Element,
        DependencyProperty FirstProperty,
        long FirstToken,
        DependencyProperty SecondProperty,
        long SecondToken,
        double HeightLimit);
}
