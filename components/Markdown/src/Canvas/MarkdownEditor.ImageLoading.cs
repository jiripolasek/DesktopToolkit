// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.Graphics.Canvas;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownEditor
{
    private const int MaxImagePreloads = 2;
    private const int ImageUpgradeDelayMs = 200;
    private DispatcherQueueTimer? _imageUpgradeTimer;
    private Dictionary<CanvasImage, ImageUpgrade>? _imageUpgrades;
    private readonly LinkedList<CanvasImage> _cachedImages = new();
    private Dictionary<MarkdownImageSource, ImageDemand> _viewerImages = [];
    private Dictionary<MarkdownImageSource, double>? _previousPreloadRange;
    private long _cachedImageBytes;
    private double _imagePreloadDistance;
    private (double Top, int Direction) _imageScroll;
    private bool _viewerImagesQueued;
    private Rect? _viewerImageClip;
    private List<(UIElement Element, long Token)>? _imageAncestors;
    private bool _imagesHidden;
    private (int Revision, ImageViewport Viewport, double PreloadMargin)? _viewerImageWindow;

    internal Action? ViewerImageStatesChanged { get; set; }

    internal bool HasViewerImageStates => this._viewerImages.Count > 0 || this._images.Count > 0;

    private MarkdownImageLoadingOptions ViewerImageLoading => this.Configuration?.ViewerImageLoading ?? MarkdownImageLoadingOptions.Default;

    internal IReadOnlyDictionary<MarkdownImageSource, MarkdownImageLoadState> GetImageLoadStates()
    {
        var states = new Dictionary<MarkdownImageSource, MarkdownImageLoadState>();
        foreach (var (image, entry) in this._images)
        {
            // An offscreen picture can retain a cached source from the previous theme.
            if (image.PictureSources != default && this.CurrentImage(image) is null)
            {
                continue;
            }

            states[image] = entry switch
            {
                { Loading: not null } => MarkdownImageLoadState.Loading,
                { Bitmap: not null } => MarkdownImageLoadState.Ready,
                { TimedOut: true } => MarkdownImageLoadState.TimedOut,
                { Unavailable: true } => MarkdownImageLoadState.Failed,
                _ => MarkdownImageLoadState.Evicted,
            };
        }

        foreach (var (image, demand) in this._viewerImages)
        {
            if (this.NeedsImage(image, demand))
            {
                states[image] = MarkdownImageLoadState.Queued;
            }
        }

        return states;
    }

    internal void SetImagePreloadDistance(double distance)
    {
        if (this._imagePreloadDistance != distance)
        {
            this._imagePreloadDistance = distance;
            this._canvas?.Invalidate();
        }
    }

    private double ImagePreloadMargin =>
        this._imagePreloadDistance * (this._viewerParentHeight > 0 ? this._viewerParentHeight : this._canvas!.ActualHeight);

    private readonly record struct ImageViewport(double Top, double Height, double Left = 0, double Right = double.PositiveInfinity)
    {
        internal bool Intersects(Rect bounds) =>
            bounds.Bottom > this.Top && bounds.Top < this.Top + this.Height && bounds.Right > this.Left && bounds.Left < this.Right;
    }

    private ImageViewport ViewerImageViewport
    {
        get
        {
            var height = this._canvas?.ActualHeight ?? 0;
            if (this._viewerImageClip is not { } clip)
            {
                return new(this.ScrollOffset, height);
            }

            var left = Math.Max(0, clip.Left);
            if (clip.Right <= left || left >= this.ActualWidth)
            {
                return default;
            }

            var right = clip.Right < this.ActualWidth ? clip.Right : double.PositiveInfinity;
            // Parent scrolling already accounts for the vertical clip in the canvas height and offset.
            if (this._viewerScrollHost is not null)
            {
                return new(this.ScrollOffset, height, left, right);
            }

            var top = Math.Max(0, clip.Top);
            return new(this.ScrollOffset + top, Math.Max(0, Math.Min(clip.Bottom, height) - top), left, right);
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(UIElement))]
    private void ObserveImageVisibility()
    {
        // Collapsing an ancestor can leave the canvas size and effective viewport unchanged.
        this._imageAncestors = [];
        for (UIElement? element = this; element is not null; element = VisualTreeHelper.GetParent(element) as UIElement)
        {
            var token = element.RegisterPropertyChangedCallback(VisibilityProperty, this.OnImageVisibilityChanged);
            this._imageAncestors.Add((element, token));
            this._imagesHidden |= element.Visibility == Visibility.Collapsed;
        }
    }

    private void StopObservingImageVisibility()
    {
        if (this._imageAncestors is { } ancestors)
        {
            this._imageAncestors = null;
            this._imagesHidden = false;
            foreach (var (element, token) in ancestors)
            {
                element.UnregisterPropertyChangedCallback(VisibilityProperty, token);
            }
        }
    }

    private void OnImageVisibilityChanged(DependencyObject sender, DependencyProperty property)
    {
        var hidden = this._imageAncestors?.Any(item => item.Element.Visibility == Visibility.Collapsed) == true;
        if (hidden != this._imagesHidden)
        {
            this._imagesHidden = hidden;
            this.RefreshImageViewport();
        }
    }

    internal void SetViewerImageClip(Rect clip)
    {
        var previous = this.ViewerImageViewport;
        this._viewerImageClip = clip;
        if (previous != this.ViewerImageViewport)
        {
            this.RefreshImageViewport();
        }
    }

    private void RefreshImageViewport()
    {
        if (this._imagesHidden || this.ViewerImageViewport.Height < 1)
        {
            this.ClearLinkIconImages();
            this.CancelViewerImages();
        }
        else
        {
            this._canvas?.Invalidate();
        }
    }

    private void QueueViewerImages()
    {
        var hasImages = this._layout is { HasPictures: true } or { HasWindowedLinkIcons: true } || this._linkIconImages.Count > 0;
        if (hasImages && this._imageAncestors is null && this.IsLoaded)
        {
            this.ObserveImageVisibility();
        }
        else if (!hasImages && this._imageAncestors is not null)
        {
            this.StopObservingImageVisibility();
        }

        // Providers can replace the document. Start them outside the Win2D draw callback.
        var viewport = this.ViewerImageViewport;
        if (!this._viewerImagesQueued && this.HasImageViewport && this._layout is { } layout
            && (layout.HasPictures || this._viewerImages.Count > 0)
            && this._viewerImageWindow != (layout.ArrangementVersion, viewport, this.ImagePreloadMargin))
        {
            this._viewerImagesQueued = this.DispatcherQueue.TryEnqueue(this.LoadViewerImages);
        }
    }

    private void LoadViewerImages()
    {
        this._viewerImagesQueued = false;
        if (!this.HasImageViewport || this._layout is not { } layout || this._arranging || this._arranged != this.Session.Document)
        {
            return;
        }

        var viewport = this.ViewerImageViewport;
        var (top, height, left, right) = viewport;
        var revision = layout.ArrangementVersion;
        var margin = this.ImagePreloadMargin;
        // A callback can hide and restore the viewer, clearing demand without changing the viewport.
        var expectedDemand = this._viewerImages;
        bool IsCurrent() => this._viewerImages == expectedDemand && this.HasImageViewport
                            && this._layout == layout && layout.ArrangementVersion == revision
                            && this._arranged == this.Session.Document && viewport == this.ViewerImageViewport
                            && margin == this.ImagePreloadMargin;

        var next = new Dictionary<MarkdownImageSource, ImageDemand>();
        Dictionary<MarkdownImageSource, double>? nearby = null;
        List<MarkdownImageSource>? finishing = null;
        // Offscreen upgrades are canceled. Their existing bitmaps must return to the cache.
        var keepNearby = margin < height && this._viewerImages.Any(pair =>
            pair.Value == ImageDemand.Visible && this._images.GetValueOrDefault(pair.Key) is { Loading: not null, Bitmap: null });
        var displayScale = this.XamlRoot?.RasterizationScale ?? 1;
        Dictionary<CanvasImage, ImageUpgrade>? upgrades = null;
        if (top != this._imageScroll.Top)
        {
            this._imageScroll = (top, top > this._imageScroll.Top ? 1 : -1);
        }

        foreach (var (image, distance, size, above) in layout.ImagesInViewport(top, height, margin, keepNearby, left, right, IsCurrent))
        {
            if (distance < 0)
            {
                nearby?.Remove(image);
                var first = next.TryAdd(image, ImageDemand.Visible);
                if (this.CurrentImage(image) is
                    { Resolution: not ImageResolution.Original, Bitmap: { } bitmap } thumbnail)
                {
                    var requested = thumbnail.RequestedPixels;
                    var vector = thumbnail.VectorDocument is not null;
                    // Check each local decode against the display and the shared provider bounds once.
                    var checkProvider = first && !vector && requested != default;
                    var needsPixels = false;
                    if (thumbnail.Downsampled || vector)
                    {
                        var pixels = bitmap.SizeInPixels;
                        needsPixels = size.Width * displayScale > pixels.Width + 1 || size.Height * displayScale > pixels.Height + 1;
                    }

                    if (!needsPixels && !checkProvider)
                    {
                        continue;
                    }

                    var desired = vector
                        ? (Width: (int)Math.Ceiling(size.Width * displayScale), Height: (int)Math.Ceiling(size.Height * displayScale))
                        : this.ImageRequestPixels(image, thumbnail);
                    // Measuring an offscreen occurrence can replace the layout we are enumerating.
                    if (!IsCurrent())
                    {
                        return;
                    }

                    if (vector && upgrades?.TryGetValue(thumbnail, out var other) == true)
                    {
                        // One raster must cover all visible occurrences of this vector.
                        desired = (Math.Max(desired.Width, other.Pixels.Width), Math.Max(desired.Height, other.Pixels.Height));
                    }

                    var stretched = thumbnail.SizeOverrides is not null || image.Width.Length > 0 && image.Height.Length > 0;
                    if (requested == default || !vector && needsPixels
                        || NeedsLargerImage(requested, desired, vector ? null : thumbnail.NaturalSize, stretched))
                    {
                        var upgrade = this._imageUpgrades?.TryGetValue(thumbnail, out var prior) == true && prior.Pixels == desired
                            ? prior
                            : new ImageUpgrade(desired, Environment.TickCount64 + ImageUpgradeDelayMs);
                        (upgrades ??= [])[thumbnail] = upgrade;
                    }
                }
            }
            else if (!next.ContainsKey(image) && distance < margin)
            {
                nearby ??= [];
                // Keep both sides in range, with nearest-first ordering on each side.
                var behind = above ? this._imageScroll.Direction > 0 : this._imageScroll.Direction < 0;
                var priority = behind ? distance + margin : distance;
                nearby[image] = Math.Min(priority, nearby.GetValueOrDefault(image, double.PositiveInfinity));
            }
            else if (keepNearby && this._viewerImages.TryGetValue(image, out var previous) && previous == ImageDemand.Visible
                     && this._images.GetValueOrDefault(image) is { Loading: not null, Bitmap: null } entry
                     && entry.Address == image.AddressFor(this.ActualTheme))
            {
                (finishing ??= []).Add(image);
            }
        }

        if (!IsCurrent())
        {
            return;
        }

        this.ScheduleImageUpgrades(upgrades);
        var preloadBytes = nearby is null ? 0 : this.AddImagePreloads(nearby, next);
        if (!IsCurrent())
        {
            return;
        }

        // A small scroll can leave a previously visible image loading if no other request needs its slot.
        if (finishing is not null)
        {
            var free = this.ViewerImageLoading.MaxConcurrentLoads - next.Count(pair =>
                this._images.GetValueOrDefault(pair.Key)?.Loading is not null || this.NeedsImage(pair.Key, pair.Value));
            foreach (var image in finishing)
            {
                if (free > 0 && next.TryAdd(image, ImageDemand.Visible))
                {
                    free--;
                }
            }
        }

        // Rebuild the queue from the current viewport, so a fast scroll never leaves a backlog.
        this._previousPreloadRange = nearby;
        this._viewerImageWindow = (revision, viewport, margin);
        expectedDemand = next;
        this.UpdateImageDemand(next, preloadBytes);
        if (!IsCurrent())
        {
            return;
        }

        var active = next.Keys.Count(image => this._images.GetValueOrDefault(image)?.Loading is not null);
        foreach (var (image, demand) in next)
        {
            if (active >= this.ViewerImageLoading.MaxConcurrentLoads)
            {
                break;
            }

            if (this.NeedsImage(image, demand))
            {
                var entry = this.GetImage(image, 0);
                this.ViewerImageStatesChanged?.Invoke();
                if (!IsCurrent())
                {
                    return;
                }

                if (entry.Loading is not null)
                {
                    active++;
                }
            }
        }
    }

    private readonly record struct ImageUpgrade((int Width, int Height) Pixels, long Due);

    private void ScheduleImageUpgrades(Dictionary<CanvasImage, ImageUpgrade>? upgrades)
    {
        // A queued upgrade can become unnecessary before a load slot opens.
        if (this._imageUpgrades is { } previous)
        {
            foreach (var entry in previous.Keys)
            {
                if (entry is { Resolution: ImageResolution.UpgradeRequested, Loading: null } && upgrades?.ContainsKey(entry) != true)
                {
                    entry.Resolution = ImageResolution.Reduced;
                    this.ViewerImageStatesChanged?.Invoke();
                }
            }
        }

        this._imageUpgrades = upgrades;
        this._imageUpgradeTimer?.Stop();
        if (upgrades is null)
        {
            this._imageUpgradeTimer = null;
            return;
        }

        // Wait outside the load queue. A redraw rechecks visibility and size before starting any request.
        var now = Environment.TickCount64;
        var earliest = long.MaxValue;
        foreach (var (entry, upgrade) in upgrades)
        {
            if (entry.Loading is not null)
            {
                continue;
            }

            // Compare failures only after all visible occurrences have contributed to the target.
            var failed = entry.FailedUpgradePixels == upgrade.Pixels;
            var resolution = !failed && upgrade.Due <= now ? ImageResolution.UpgradeRequested : ImageResolution.Reduced;
            if (entry.Resolution != resolution)
            {
                entry.Resolution = resolution;
                this.ViewerImageStatesChanged?.Invoke();
            }

            if (!failed && upgrade.Due > now)
            {
                earliest = Math.Min(earliest, upgrade.Due);
            }
        }

        if (earliest == long.MaxValue)
        {
            return;
        }

        if (this._imageUpgradeTimer is null)
        {
            this._imageUpgradeTimer = this.DispatcherQueue.CreateTimer();
            this._imageUpgradeTimer.IsRepeating = false;
            this._imageUpgradeTimer.Tick += (_, _) =>
            {
                this._viewerImageWindow = null;
                this._canvas?.Invalidate();
            };
        }

        this._imageUpgradeTimer.Interval = TimeSpan.FromMilliseconds(earliest - now);
        this._imageUpgradeTimer.Start();
    }

    private (int Width, int Height) ImageRequestPixels(
        MarkdownImageSource image, CanvasImage entry, HashSet<MarkdownCanvasLayout.ImageSizeOverride>? overrides = null)
    {
        if (entry.IsLinkIcon)
        {
            return ((int)entry.IconPixels, (int)entry.IconPixels);
        }

        var measure = this.Configuration?.MeasureImage;
        var intrinsic = entry.NaturalSize ?? this.ImageMetadata(image)?.OriginalSize;
        return this.IsViewerSurface && image.EmojiShortcode is null && this._layout is { } layout
            ? layout.DesiredImagePixels(image, intrinsic, this._viewerWidthLimit, this.XamlRoot?.RasterizationScale ?? 1,
                measure is not null, overrides)
            : default;
    }

    private static bool NeedsLargerImage(
        (int Width, int Height) previous, (int Width, int Height) desired, Size? intrinsic, bool stretched)
    {
        if (intrinsic is not { Width: > 0, Height: > 0 } size)
        {
            return desired.Width > previous.Width || desired.Height > previous.Height;
        }

        if (stretched && previous.Width > 0 && previous.Height > 0 && desired.Width > 0 && desired.Height > 0)
        {
            // A thumbnail touches a requested edge. A smaller original or capped variant already served this display size.
            var covered = size.Width + 1 < previous.Width && size.Height + 1 < previous.Height
                ? Math.Max(previous.Width / size.Width, previous.Height / size.Height)
                : Fit(previous);
            return (Fit(desired) - covered) * Math.Max(size.Width, size.Height) > 1;
        }

        // Server thumbnails fit both bounds, with zero leaving that axis unconstrained.
        return Fit(desired) > Fit(previous);

        double Fit((int Width, int Height) bounds) => Math.Min(
            bounds.Width == 0 ? double.PositiveInfinity : bounds.Width / size.Width,
            bounds.Height == 0 ? double.PositiveInfinity : bounds.Height / size.Height);
    }

    private long AddImagePreloads(
        Dictionary<MarkdownImageSource, double> nearby,
        Dictionary<MarkdownImageSource, ImageDemand> next)
    {
        var requests = new List<MarkdownImageSource>(MaxImagePreloads);
        var ready = new List<(MarkdownImageSource Image, long Bytes)>();
        // A reversal should not restart in-flight requests that are still in range.
        foreach (var (image, _) in nearby.OrderByDescending(pair => this.CurrentImage(pair.Key) is { Loading: not null, Bitmap: null })
                     .ThenBy(pair => pair.Value))
        {
            // An in-flight first load needs a slot. An upgrade already has a usable bitmap.
            var entry = this.CurrentImage(image);
            if (entry is null || entry.NeedsBitmap(ImageDemand.Preload))
            {
                if (requests.Count < MaxImagePreloads
                    && !(entry is { Evicted: true } && this._previousPreloadRange?.ContainsKey(image) == true)
                    && this.ImageMetadata(image)?.CanPreload != false)
                {
                    requests.Add(image);
                }
            }
            else if (entry.Bitmap is { } bitmap && this._viewerImages.GetValueOrDefault(image) == ImageDemand.Preload)
            {
                ready.Add((image, BitmapBytes(bitmap)));
            }
        }

        // Each request needs a reserved slot until its decoded size is known.
        var limit = this.ViewerImageLoading.OffscreenBitmapLimitInBytes;
        var reserved = 0L;
        var count = ready.Count + requests.Count;
        foreach (var (image, bytes) in ready.OrderBy(item => item.Bytes))
        {
            if (count <= MaxImagePreloads || reserved + bytes > limit)
            {
                break;
            }

            next.Add(image, ImageDemand.Preload);
            reserved += bytes;
            count--;
        }

        // Preserve unconsumed results before starting more work, even with a zero limit.
        var slots = MaxImagePreloads;
        foreach (var (image, _) in ready)
        {
            if (next.TryAdd(image, ImageDemand.Preload) && --slots == 0)
            {
                return reserved;
            }
        }

        foreach (var image in requests.Take(slots))
        {
            next.Add(image, ImageDemand.Preload);
        }

        return reserved;
    }

    private static long BitmapBytes(CanvasBitmap bitmap)
    {
        var pixels = bitmap.SizeInPixels;
        return (long)pixels.Width * pixels.Height * 4;
    }

    private bool NeedsImage(MarkdownImageSource image, ImageDemand demand)
    {
        if (!this._images.TryGetValue(image, out var entry))
        {
            return true;
        }

        return entry.Loading is null && (entry.Address != image.AddressFor(this.ActualTheme) || entry.NeedsBitmap(demand));
    }

    private void PruneViewerImageDemand(HashSet<MarkdownImageSource> present)
    {
        var count = this._viewerImages.Count;
        foreach (var image in this._viewerImages.Keys)
        {
            if (!present.Contains(image))
            {
                this._viewerImages.Remove(image);
                this._previousPreloadRange?.Remove(image);
            }
        }

        if (count != this._viewerImages.Count)
        {
            this._viewerImageWindow = null;
            this.ViewerImageStatesChanged?.Invoke();
        }
    }

    private void CancelViewerImages()
    {
        this._imageScroll = default;
        this.ScheduleImageUpgrades(null);
        this._previousPreloadRange = null;
        this._viewerImageWindow = null;
        if (this.IsViewerSurface && (this._imageFallbacks.Count > 0 || this._imagePlaceholders.Count > 0))
        {
            this.PositionImageFallbacks();
        }

        if (this._viewerImages.Count > 0)
        {
            this.UpdateImageDemand([]);
        }
    }

    private void UpdateImageDemand(Dictionary<MarkdownImageSource, ImageDemand> next, long preloadBytes = 0)
    {
        bool ObsoleteUpgrade(CanvasImage entry) =>
            entry is { Resolution: ImageResolution.UpgradeRequested, Bitmap: not null } && this._imageUpgrades?.ContainsKey(entry) != true;

        var previous = this._viewerImages;
        this._viewerImages = next;
        var spare = this.ViewerImageLoading.MaxConcurrentLoads;
        foreach (var (image, demand) in next)
        {
            if (!previous.ContainsKey(image))
            {
                this.QueueImageAutomation(image);
            }

            var entry = this._images.GetValueOrDefault(image);
            if (entry is not null)
            {
                this.RemoveFromImageCache(entry);
            }

            var loading = entry?.Loading is not null && !ObsoleteUpgrade(entry);
            if (demand == ImageDemand.Visible && (loading || this.NeedsImage(image, demand)))
            {
                spare--;
            }
        }

        List<CancellationTokenSource>? canceled = null;
        foreach (var image in previous.Keys)
        {
            var wanted = next.TryGetValue(image, out var demand);
            if (!wanted)
            {
                this.QueueImageAutomation(image);
            }

            if (!this._images.TryGetValue(image, out var entry))
            {
                continue;
            }

            if (entry.Loading is not null && (!wanted || ObsoleteUpgrade(entry) || entry.Address != image.AddressFor(this.ActualTheme)
                || demand == ImageDemand.Preload && spare-- <= 0))
            {
                (canceled ??= []).Add(entry.Loading);
                entry.Loading = null;
                if (entry.Resolution == ImageResolution.UpgradeRequested)
                {
                    entry.Resolution = ImageResolution.Reduced;
                }

                if (entry.Bitmap is null)
                {
                    entry.VectorDocument = null;
                }

                if (entry.NaturalSize is null)
                {
                    this._images.Remove(image);
                }
            }

            if (!wanted && entry.Bitmap is { } bitmap)
            {
                entry.CachedBytes = BitmapBytes(bitmap);
                this._cachedImageBytes += entry.CachedBytes;
                entry.CacheNode = this._cachedImages.AddLast(entry);
            }
        }

        this.TrimImageCache(preloadBytes);
        if (canceled is not null || previous.Count != next.Count || previous.Keys.Any(image => !next.ContainsKey(image)))
        {
            this.ViewerImageStatesChanged?.Invoke();
        }

        // Cancellation callbacks can replace the document or configuration.
        if (canceled is not null)
        {
            foreach (var loading in canceled)
            {
                this.CancelImageLoad(loading);
            }
        }
    }

    private void TrimImageCache(long preloadBytes = 0)
    {
        var budget = this.ViewerImageLoading.OffscreenBitmapLimitInBytes - preloadBytes;
        if (this._cachedImageBytes <= budget)
        {
            return;
        }

        while (this._cachedImageBytes > budget && this._cachedImages.First is { } oldest)
        {
            // Keep the intrinsic size so revisiting an evicted image does not move the document.
            oldest.Value.Evicted = true;
            this.ReleaseImage(oldest.Value);
            // Recreate loading templates even when only the outer page scrolled.
            this._imageFallbackViewport = null;
        }

        this.ViewerImageStatesChanged?.Invoke();
    }

    private void RemoveFromImageCache(CanvasImage entry)
    {
        if (entry.CacheNode is { } node)
        {
            this._cachedImageBytes -= entry.CachedBytes;
            entry.CachedBytes = 0;
            this._cachedImages.Remove(node);
            entry.CacheNode = null;
        }
    }

    private static bool IsTransientImageFailure(Exception error)
    {
        return error switch
        {
            HttpRequestException http => (int?)http.StatusCode is null or 408 or 429 or >= 500 and < 600,
            IOException and not (FileNotFoundException or DirectoryNotFoundException or PathTooLongException) => true,
            TimeoutException or OperationCanceledException => true,
            _ => false,
        };
    }

    private async Task LoadViewerBitmap(
        CanvasDevice device,
        MarkdownImageSource image,
        CanvasImage entry,
        string? address,
        CancellationTokenSource attempt)
    {
        var preload = this._viewerImages.GetValueOrDefault(image) == ImageDemand.Preload;
        var token = attempt.Token;
        var timeout = this.ViewerImageLoading.Timeout;
        // Only a load that acquired a slot supersedes a failed upgrade.
        (int Width, int Height)? upgrade = entry.Resolution == ImageResolution.UpgradeRequested && entry.Bitmap is not null
            && this._imageUpgrades?.TryGetValue(entry, out var target) == true ? target.Pixels : null;
        entry.FailedUpgradePixels = null;
        try
        {
            await this.LoadBitmap(device, image, entry, address, attempt, upgrade).WaitAsync(timeout, token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
        }
        catch (TimeoutException)
        {
            if (entry.Loading != attempt)
            {
                return;
            }

            // Detach before cancellation. A host may complete synchronously or ignore the token.
            entry.Loading = null;
            if (this.KeepReducedBitmap(image, entry, upgrade))
            {
                this.CancelImageLoad(attempt);
                return;
            }

            entry.Unavailable = true;
            entry.TimedOut = true;
            entry.RetryOnReveal = preload;
            entry.Bitmap?.Dispose();
            entry.Bitmap = null;
            entry.VectorDocument = null;
            this._viewerImageWindow = null;
            this.InvalidateImage(image, entry, true);
            this.CancelImageLoad(attempt);
        }
    }

    private bool KeepReducedBitmap(
        MarkdownImageSource image, CanvasImage entry, (int Width, int Height)? upgrade, CanvasBitmap? replacement = null)
    {
        if (upgrade is null || entry.Bitmap is not { } current)
        {
            return false;
        }

        if (replacement is not null)
        {
            var before = current.SizeInPixels;
            var after = replacement.SizeInPixels;
            if (after.Width >= before.Width && after.Height >= before.Height)
            {
                return false;
            }
        }

        entry.FailedUpgradePixels = upgrade;
        entry.Resolution = ImageResolution.Reduced;
        this._viewerImageWindow = null;
        this.InvalidateImage(image, entry, false);
        return true;
    }

    private enum ImageResolution
    {
        Original,
        Reduced,
        UpgradeRequested,
    }

    private enum ImageDemand
    {
        Visible,
        Preload,
    }
}
