// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Charts;

internal enum ScatterCacheMode
{
    Direct,
    Compact,
    Auto,
    Performance
}

// Include centers just outside the view when part of their marker is visible.
internal readonly record struct ScatterMarkerRange(double Left, double Right, double Bottom, double Top)
{
    internal ScatterMarkerRange(ChartScale x, ChartScale y) : this(x.Minimum, x.Maximum, y.Minimum, y.Maximum)
    {
    }

    internal ScatterMarkerRange(CartesianPlotLayout view, double radius)
        : this(view.X.Interpolate(-radius / view.Bounds.Width), view.X.Interpolate(1 + radius / view.Bounds.Width),
            view.Y.Interpolate(-radius / view.Bounds.Height), view.Y.Interpolate(1 + radius / view.Bounds.Height))
    {
    }

    internal bool Contains(in ScatterChartPoint point)
    {
        return point.X >= this.Left && point.X <= this.Right && point.Y >= this.Bottom && point.Y <= this.Top;
    }
}

internal sealed class ScatterChartDrawing : ChartDrawingLayer
{
    internal const int MinimumAutoPoints = 4096;
    private const long AutoCacheLimit = 32 * 1024 * 1024;
    private const long CompactCacheLimit = 8 * 1024 * 1024;
    private static long _autoBytes;

    // At most four 2 MiB CPU previews can wait for a first pan.
    private const int MaxPreparedPans = 4;
    private static int _preparedPans;

    private readonly record struct Paint(ScatterChartSeries Series, Color Color, bool Square, float Radius,
        double Width, double Height, double Scale, ScatterMarkerRange Extent, ScatterCacheMode Mode);

    private Paint _paint;
    private CartesianPlotLayout _layout;
    private CartesianPlotLayout _anchor;
    private CanvasRenderTarget? _cache;
    private ScatterPanMask? _mask;
    private Vector2 _copyOffset;
    private Vector2? _refill;
    private bool _refillQueued;
    private Vector2 _overscan;
    private float _targetHeight;
    private Matrix4x4 _matrix;
    private Action? _afterDraw;
    private long _reservedBytes;
    private bool _valid;
    private bool _showingCache;
    private bool _transforming;
    private bool _restoreCenters;
    private bool _pending;
    private bool _prepareOnDraw;
    private DispatcherQueueTimer? _prepareTimer;
    private Task<PreparedPan>? _preparation;

    private sealed record PreparedPan(Paint Paint, CartesianPlotLayout Layout, ScatterPanMask Mask);

    internal List<Vector2> Centers { get; } = [];

    internal static ScatterCacheMode AutoCacheMode(long load, long high)
    {
        if (high == 0 || load < high)
        {
            return ScatterCacheMode.Auto;
        }

        // Keep a small pan buffer until load exceeds the GC threshold by another 5%.
        return load - high < high / 20 ? ScatterCacheMode.Compact : ScatterCacheMode.Direct;
    }

    internal static bool CanNavigate(ScatterCacheMode mode, int pointCount)
    {
        return mode == ScatterCacheMode.Performance
               || mode != ScatterCacheMode.Direct && pointCount >= MinimumAutoPoints;
    }

    internal static bool SameZoom(CartesianPlotLayout source, ChartScale x, ChartScale y)
    {
        return ChartScale.SameSpan(source.X, x) && ChartScale.SameSpan(source.Y, y);
    }

    internal bool UpdateMarkers(Canvas plot, ScatterChartSeries series, Color color,
        bool square, float radius, CartesianPlotLayout layout, (ChartScale X, ChartScale Y) extent,
        ScatterCacheMode mode, bool moving, bool pan, Action settle, bool interactive)
    {
        var next = new Paint(series, color, square, radius, plot.ActualWidth, plot.ActualHeight,
            plot.XamlRoot?.RasterizationScale ?? 1, new ScatterMarkerRange(extent.X, extent.Y), mode);
        var reusable = this._valid && this._paint == next;
        var unchanged = reusable && !this._transforming && !this._pending && this._layout.Bounds == layout.Bounds
                        && new ScatterMarkerRange(this._layout.X, this._layout.Y) == new ScatterMarkerRange(layout.X, layout.Y);
        var prepare = interactive && mode == ScatterCacheMode.Direct && !square && radius * next.Scale is >= 2 and <= 4
                      && series.Points.Count is >= 16_384 and <= 1_000_000;
        if (!unchanged || !prepare)
        {
            this._prepareTimer?.Stop();
            this._prepareOnDraw = prepare;
            if (!pan || mode != ScatterCacheMode.Auto)
            {
                this.ClearPreparation();
            }
        }

        this.SetContent(plot, this.Draw, 0);
        this._paint = next;
        this._layout = layout;
        this._restoreCenters = false;
        this._afterDraw = null;
        this._refill = null;
        var enabled = CanNavigate(mode, series.Points.Count);
        this._transforming = moving && enabled && reusable && this._cache is not null && this.TryTransform(layout, pan);
        if (this._transforming)
        {
            this.ShowPreview(settle);
            return pan;
        }

        var (overscan, margin, targetHeight) = enabled ? this.GetSurfaceLayout(next, reserve: true) : default;
        if (overscan != this._overscan || margin != this.SurfaceMargin || targetHeight != this._targetHeight)
        {
            this._overscan = overscan;
            this._targetHeight = targetHeight;
            this.SurfaceMargin = margin;
            this.DiscardTarget();
        }
        else if (unchanged)
        {
            if (prepare && this._prepareTimer?.IsRunning != true && this._preparation is null)
            {
                this.QueuePreparation();
            }

            return false;
        }

        if (overscan == Vector2.Zero)
        {
            this.ClearPreparation();
            this.ReleaseReservation();
            this.ApplyTransform();
        }

        this._valid = false;
        // A first pan can populate the mask directly from the series, before projecting hit targets.
        this._transforming = pan && this._cache is null && overscan != Vector2.Zero
                             && series.Points.Count >= MinimumAutoPoints;
        this.QueueDraw(pan ? settle : null);
        return this._transforming;
    }

    internal bool TryPan(Canvas plot, CartesianPlotLayout layout, ScatterCacheMode mode, Action settle)
    {
        var p = this._paint;
        if (!this._valid || this._cache is null || mode != p.Mode
            || p.Width != plot.ActualWidth || p.Height != plot.ActualHeight
            || p.Scale != plot.XamlRoot?.RasterizationScale || !this.TryTransform(layout, pan: true))
        {
            return false;
        }

        this._layout = layout;
        this._transforming = true;
        this.ShowPreview(settle);
        return true;
    }

    private void ShowPreview(Action settle)
    {
        if (this._showingCache && !this._pending)
        {
            this.ApplyTransform();
            settle();
        }
        else
        {
            this.QueueDraw(settle);
        }
    }

    private void QueueDraw(Action? afterDraw)
    {
        this._pending = true;
        this._afterDraw = afterDraw;
        this.Invalidate();
    }

    private (Vector2 Overscan, Thickness Margin, float TargetHeight) GetSurfaceLayout(Paint p, bool reserve)
    {
        var bounds = this._layout.Bounds;
        var fraction = p.Mode switch
        {
            ScatterCacheMode.Compact => 1d / 10,
            ScatterCacheMode.Auto => 1d / 6,
            _ => 0.25
        };
        var x = Pixels(bounds.Width, p.Width);
        var y = Pixels(bounds.Height, p.Height);
        if (x == 0 && y == 0)
        {
            return default;
        }

        // Use the space under the axes for overscan before growing the target.
        var left = Extra(x, bounds.Left);
        var right = Extra(x, p.Width - bounds.Right);
        var top = Extra(y, bounds.Top);
        var bottom = Extra(y, p.Height - bounds.Bottom);
        var targetHeight = (float)(p.Height + (top + bottom) / p.Scale);
        if (p.Mode != ScatterCacheMode.Performance)
        {
            // Budget for the BGRA fallback, including canvas growth under pressure.
            var width = (long)Math.Ceiling(p.Width * p.Scale);
            var height = (long)Math.Ceiling(p.Height * p.Scale);
            var area = (width + left + right) * (height + top + bottom);
            var compact = p.Mode == ScatterCacheMode.Compact;
            var extra = compact ? area - width * height : 0;
            var bytes = 4L * (area + extra);
            var delta = bytes - this._reservedBytes;
            var limit = compact ? CompactCacheLimit : AutoCacheLimit;
            if (reserve)
            {
                if (Interlocked.Add(ref _autoBytes, delta) > limit)
                {
                    Interlocked.Add(ref _autoBytes, -delta);
                    return default;
                }

                this._reservedBytes = bytes;
            }
            else if (Interlocked.Read(ref _autoBytes) + delta > limit)
            {
                return default;
            }
        }
        else
        {
            this.ReleaseReservation();

            // Keep the live canvas height. Shrinking it can spike GPU memory on the first pan redraw.
            bottom = 2 * y - top;
        }

        var margin = new Thickness(-left / p.Scale, -top / p.Scale, -right / p.Scale, -bottom / p.Scale);
        return (new Vector2((float)(x / p.Scale), (float)(y / p.Scale)), margin, targetHeight);

        int Extra(int pixels, double gap)
        {
            return Math.Max(0, pixels - (int)(Math.Max(0, gap) * p.Scale));
        }

        int Pixels(double span, double length)
        {
            var room = (4096 - Math.Ceiling(length * p.Scale)) / 2;
            return (int)Math.Max(0, Math.Min(fraction * span * p.Scale, room));
        }
    }

    private void ReleaseReservation()
    {
        if (this._reservedBytes != 0)
        {
            Interlocked.Add(ref _autoBytes, -this._reservedBytes);
            this._reservedBytes = 0;
        }
    }

    private bool TryTransform(CartesianPlotLayout current, bool pan)
    {
        this._refill = null;
        var source = this._anchor;
        var bounds = source.Bounds;
        var left = current.MapX(source.X.Minimum);
        var top = current.MapY(source.Y.Maximum);
        double sx = 1, sy = 1;
        if (pan)
        {
            // A pan immediately after a zoom must first draw at native resolution.
            if (!SameZoom(source, current.X, current.Y) || bounds.Width != current.Bounds.Width
                || bounds.Height != current.Bounds.Height)
            {
                return false;
            }
        }
        else
        {
            sx = (current.MapX(source.X.Maximum) - left) / bounds.Width;
            sy = (current.MapY(source.Y.Minimum) - top) / bounds.Height;
            if (!(sx is >= 0.5 and <= 4 && sy is >= 0.5 and <= 4))
            {
                return false;
            }
        }

        var pad = this._overscan;
        var margin = this.SurfaceMargin;
        var dx = left - margin.Left - sx * (bounds.Left - margin.Left);
        var dy = top - margin.Top - sy * (bounds.Top - margin.Top);
        if (pan && this._mask is { } mask)
        {
            // Stay below the projection clamp and keep 1/16-pixel precision at 4096 pixels per span.
            const int maxPanSpans = 128;
            if (Math.Abs(dx) > maxPanSpans * bounds.Width || Math.Abs(dy) > maxPanSpans * bounds.Height)
            {
                return false;
            }

            var available = mask.Bounds;
            var compact = this._paint.Mode == ScatterCacheMode.Compact;
            var offset = this._copyOffset;
            var moveX = dx - offset.X;
            var moveY = dy - offset.Y;
            var insideX = bounds.Left - dx >= available.Left && bounds.Right - dx <= available.Right;
            var insideY = bounds.Top - dy >= available.Top && bounds.Bottom - dy <= available.Bottom;
            // Keep the last fifth of the overscan for movement while Win2D schedules its draw.
            var copyX = !insideX || Math.Abs(moveX) > pad.X * 0.8;
            var copyY = !insideY || Math.Abs(moveY) > pad.Y * 0.8;
            if (copyX || copyY)
            {
                if (this._showingCache && !this._pending && insideX && insideY
                    && Math.Abs(moveX) <= pad.X && Math.Abs(moveY) <= pad.Y)
                {
                    this.Preview(Matrix4x4.CreateTranslation((float)moveX, (float)moveY, 0));
                }

                // Share one copy when both axes are approaching their edges.
                if (mask.WrapsBothAxes && this._showingCache && !this._pending)
                {
                    copyX |= Math.Abs((float)moveX) > Math.Max(pad.X * 0.5f, Math.Abs(this._matrix.M41));
                    copyY |= Math.Abs((float)moveY) > Math.Max(pad.Y * 0.5f, Math.Abs(this._matrix.M42));
                }

                if (copyX)
                {
                    offset.X = Center(dx, moveX, pad.X, available.Width - bounds.Width);
                }

                if (copyY)
                {
                    offset.Y = Center(dy, moveY, pad.Y, available.Height - bounds.Height);
                }

                this._copyOffset = offset;
                this._showingCache = false;
            }

            // Bias the next copy in the direction of travel while leaving room to reverse.
            float Center(double position, double delta, double margin, double spare)
            {
                var scale = this._paint.Scale;
                // Reserve half the border for reversals on the axis with extra mask coverage.
                var bias = compact && spare > 2 * margin ? 0.5 : 0.6;
                var lead = Math.Min(margin, Math.Max(0, spare / 2)) * bias;
                return (float)(Math.Round((position + Math.Clamp(delta, -lead, lead)) * scale) / scale);
            }

            // Prepare the next copy one pan step early. The visible canvas keeps its own bounds.
            var shift = offset;
            if (this._showingCache && !this._pending && mask.WrapsBothAxes)
            {
                shift.X = Predict(offset.X, moveX, this._matrix.M41, pad.X, available.Width - bounds.Width);
                shift.Y = Predict(offset.Y, moveY, this._matrix.M42, pad.Y, available.Height - bounds.Height);
            }

            float Predict(float origin, double move, float last, float margin, double spare)
            {
                var step = move - last;
                var next = move + step;
                return move * step > 0 && Math.Abs(step) <= margin * 0.5 && Math.Abs(next) > margin * 0.8
                    ? Center(origin + next, next, margin, spare)
                    : origin;
            }

            if ((!this._showingCache || shift != offset) && mask.NeedsRefill(bounds, shift))
            {
                this._refill = shift;
                if (!this._refillQueued)
                {
                    this._refillQueued = this.Host.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, this.Refill);
                }
            }

            dx -= offset.X;
            dy -= offset.Y;
        }
        else
        {
            if (this._mask is { Shifted: true } || left - pad.X * sx > current.Bounds.Left || top - pad.Y * sy > current.Bounds.Top
                || left + (bounds.Width + pad.X) * sx < current.Bounds.Right
                || top + (bounds.Height + pad.Y) * sy < current.Bounds.Bottom)
            {
                return false;
            }

            if (this._copyOffset != Vector2.Zero)
            {
                this._copyOffset = Vector2.Zero;
                this._showingCache = false;
            }
        }

        this._matrix = Matrix4x4.CreateTranslation((float)dx, (float)dy, 0);
        if (!pan)
        {
            this._matrix = Matrix4x4.CreateScale((float)sx, (float)sy, 1) * this._matrix;
        }

        return true;
    }

    // Coalesce movement and do optional work only when input and rendering leave time.
    private void Refill()
    {
        this._refillQueued = false;
        if (this._refill is not { } position || !this._transforming || !this._valid
            || this._mask is not { } mask || this._cache is not { } target)
        {
            return;
        }

        this._refill = null;
        var device = target.Device;
        try
        {
            this.Cover(mask, target, position);
        }
        catch (Exception ex) when (device.IsDeviceLost(ex.HResult))
        {
            this.DiscardTarget();
            device.RaiseDeviceLost();
        }
    }

    private void Cover(ScatterPanMask mask, CanvasRenderTarget target, Vector2 position)
    {
        var p = this._paint;
        mask.Cover(target, this._anchor, position, p.Series, p.Radius, p.Square,
            p.Extent.Left, p.Extent.Right, p.Extent.Bottom, p.Extent.Top,
            indexUnsorted: p.Mode == ScatterCacheMode.Performance);
    }

    private void ApplyTransform()
    {
        if (this.Host.Clip is not RectangleGeometry clip || clip.Rect != this._layout.Bounds)
        {
            this.Host.Clip = new RectangleGeometry { Rect = this._layout.Bounds };
        }

        if (this._transforming)
        {
            this.Preview(this._matrix);
        }
        else
        {
            this.ResetPreview();
        }
    }

    private void QueuePreparation()
    {
        this._prepareOnDraw = false;
        this._prepareTimer ??= ChartTimer.Create(this.Host.DispatcherQueue, this, static (owner, _, _) => owner.PreparePan());
        this._prepareTimer.Interval = TimeSpan.FromMilliseconds(250);
        this._prepareTimer.IsRepeating = false;
        this._prepareTimer.Start();
    }

    private void ClearPreparation()
    {
        if (this._preparation is not null)
        {
            this._preparation = null;
            Interlocked.Decrement(ref _preparedPans);
        }
    }

    private void PreparePan()
    {
        if (!this.Host.IsLoaded || !this._valid || this._pending || this._paint.Mode != ScatterCacheMode.Direct
            || this._preparation is not null)
        {
            return;
        }

        var memory = GC.GetGCMemoryInfo();
        if (AutoCacheMode(memory.MemoryLoadBytes, memory.HighMemoryLoadThresholdBytes) != ScatterCacheMode.Auto)
        {
            return;
        }

        // Use the immutable snapshot only. GPU resources and the reservation wait for navigation.
        var view = this._layout;
        var p = this._paint with { Mode = ScatterCacheMode.Auto };
        var (pad, margin, height) = this.GetSurfaceLayout(p, reserve: false);
        if (pad == Vector2.Zero)
        {
            return;
        }

        var width = (float)(p.Width - margin.Left - margin.Right);
        var mask = ScatterPanMask.CreatePreview(view, p.Extent.Left, p.Extent.Right, p.Extent.Bottom,
            p.Extent.Top, p.Radius, width, height, p.Scale);
        if (mask is null)
        {
            return;
        }

        if (Interlocked.Increment(ref _preparedPans) > MaxPreparedPans)
        {
            Interlocked.Decrement(ref _preparedPans);
            return;
        }

        this._preparation = Task.Run(() =>
        {
            mask.Cover(null, view, Vector2.Zero, p.Series, p.Radius, p.Square, p.Extent.Left, p.Extent.Right,
                p.Extent.Bottom, p.Extent.Top, border: true, preview: true);
            return new PreparedPan(p, view, mask);
        });
    }

    private ScatterPanMask? TakePreview(CanvasDrawingSession session, ScatterPanMask? mask)
    {
        var task = this._preparation;
        this.ClearPreparation();
        this._matrix = Matrix4x4.Identity;
        if (!this._transforming || mask is null || task is not { IsCompletedSuccessfully: true }
            || task.Result is not { } pan || pan.Paint != this._paint || pan.Paint.Scale != session.Dpi / 96d
            || mask.Width != pan.Mask.Width || mask.Height != pan.Mask.Height || pan.Layout.Bounds != this._layout.Bounds
            || !SameZoom(pan.Layout, this._layout.X, this._layout.Y) || !CanvasSpriteBatch.IsSupported(session.Device))
        {
            return mask;
        }

        // Start from the prepared viewport only if the first move leaves room on every edge.
        var dx = (float)(this._layout.MapX(pan.Layout.X.Minimum) - pan.Layout.Bounds.Left);
        var dy = (float)(this._layout.MapY(pan.Layout.Y.Maximum) - pan.Layout.Bounds.Top);
        var bounds = this._layout.Bounds;
        var available = pan.Mask.Bounds;
        if (Math.Abs(dx) < this._overscan.X * 0.5 && Math.Abs(dy) < this._overscan.Y * 0.5
            && bounds.Left - dx >= available.Left && bounds.Right - dx <= available.Right
            && bounds.Top - dy >= available.Top && bounds.Bottom - dy <= available.Bottom)
        {
            this._anchor = pan.Layout;
            this._matrix = Matrix4x4.CreateTranslation(dx, dy, 0);
            return pan.Mask;
        }

        return mask;
    }

    private void Draw(CanvasDrawingSession session)
    {
        var p = this._paint;
        var margin = this.SurfaceMargin;
        var origin = new Vector2((float)-margin.Left, (float)-margin.Top);
        var width = (float)(p.Width - margin.Left - margin.Right);
        var height = this._targetHeight;
        if (this._cache is { } old && (old.Device != session.Device || old.Dpi != session.Dpi))
        {
            this.DiscardTarget();
        }

        if (this._transforming && this._cache is { } saved)
        {
            if (this._mask is { } moving)
            {
                this._refill = null;
                this.Cover(moving, saved, this._copyOffset);
            }

            this.Copy(session, saved, origin + this._copyOffset);
            this._showingCache = true;
        }
        else
        {
            this._anchor = this._layout;
            if (this._overscan == Vector2.Zero)
            {
                if (this._restoreCenters)
                {
                    this.ProjectCenters();
                }

                this.DrawCenters(session);
                this._showingCache = true;
                if (this._prepareOnDraw)
                {
                    this.QueuePreparation();
                }
            }
            else
            {
                var mask = p.Series.Points.Count >= MinimumAutoPoints
                    ? ScatterPanMask.Create(session, this._anchor, p.Extent.Left, p.Extent.Right, p.Extent.Bottom,
                        p.Extent.Top, p.Radius, width, height, p.Mode == ScatterCacheMode.Compact)
                    : null;
                mask = this.TakePreview(session, mask);
                if (this._cache is { } previous && ((this._mask is null) != (mask is null)
                    || previous.SizeInPixels.Width != (uint)(mask?.Width ?? Math.Round(width * session.Dpi / 96))
                    || previous.SizeInPixels.Height != (uint)(mask?.Height ?? Math.Round(height * session.Dpi / 96))))
                {
                    this.DiscardTarget();
                }

                this._mask?.Dispose();
                this._mask = mask;
                this._copyOffset = Vector2.Zero;
                var target = this._cache ??= mask?.Allocate(session) ?? new CanvasRenderTarget(session.Device, width, height, session.Dpi);
                if (this._transforming && mask?.Cover(target, this._anchor, Vector2.Zero, p.Series, p.Radius, p.Square,
                    p.Extent.Left, p.Extent.Right, p.Extent.Bottom, p.Extent.Top, border: true, preview: true) == true)
                {
                    this.Copy(session, target, origin);
                    this._showingCache = true;
                }
                else
                {
                    this.DrawExactCache(session, target, origin);
                    this._showingCache = false;
                }
            }

            this._valid = true;
        }

        this._pending = false;
        this.ApplyTransform();
        var notify = this._afterDraw;
        this._afterDraw = null;
        notify?.Invoke();
    }

    private void DrawExactCache(CanvasDrawingSession session, CanvasRenderTarget target, Vector2 origin)
    {
        var p = this._paint;
        if (this._transforming)
        {
            // A device change or missing sprite support can leave a deferred pan without a cache.
            this._transforming = false;
            this.ProjectCenters();
        }

        var translation = this._mask?.Origin ?? origin;
        using var coverage = ScatterMarkerCoverage.Create(target, translation, p.Radius, p.Square, p.Series.Points.Count);
        using (var buffer = target.CreateDrawingSession())
        {
            buffer.Clear(default(Color));
            buffer.Transform = Matrix3x2.CreateTranslation(translation);
            this.DrawCachedMarkers(buffer, coverage, border: false);
        }

        // Keep the exact edge markers separate from the overscan used during motion.
        this.Copy(session, target, origin);
        session.Flush();
        if (this._mask?.Cover(target, this._anchor, Vector2.Zero, p.Series, p.Radius, p.Square,
            p.Extent.Left, p.Extent.Right, p.Extent.Bottom, p.Extent.Top, border: true) != true)
        {
            using var buffer = target.CreateDrawingSession();
            buffer.Transform = Matrix3x2.CreateTranslation(translation);
            this.DrawCachedMarkers(buffer, coverage, border: true);
        }
    }

    private void Copy(CanvasDrawingSession session, CanvasRenderTarget target, Vector2 position)
    {
        if (this._mask is { } mask)
        {
            mask.Copy(session, target, this._paint.Color, position);
        }
        else
        {
            session.DrawImage(target);
        }
    }

    private void DrawCachedMarkers(CanvasDrawingSession buffer, ScatterMarkerCoverage? coverage, bool border)
    {
        const int sampleStride = 5;
        var p = this._paint;
        var series = p.Series;
        var source = this._anchor;
        var bounds = source.Bounds;
        var visible = new ScatterMarkerRange(source, p.Radius);
        var area = this._mask?.Bounds ?? new Rect(bounds.Left - this._overscan.X, bounds.Top - this._overscan.Y,
            bounds.Width + 2 * this._overscan.X, bounds.Height + 2 * this._overscan.Y);
        var count = border ? series.Points.Count : this.Centers.Count;
        if (coverage is not null)
        {
            // Reserve a sample of markers in advance so sorted series can also skip covered points.
            for (var i = 0; i < count; i += sampleStride)
            {
                if (TryCenter(i, out var center))
                {
                    coverage.Include(center, required: true);
                }
            }
        }

        var fills = 0;
        for (var i = 0; i < count; i++)
        {
            if (TryCenter(i, out var center) && (coverage is null || i % sampleStride == 0 || coverage.Include(center)))
            {
                this.DrawCenter(buffer, center);
                if (this._mask is not null && ++fills % 4096 == 0)
                {
                    // Bound command memory when the alpha mask includes the entire series.
                    buffer.Flush();
                }
            }
        }

        bool TryCenter(int index, out Vector2 center)
        {
            if (!border)
            {
                center = this.Centers[index];
                return true;
            }

            center = default;
            ref readonly var point = ref series.PointSpan[index];
            if (series.IsMissing(index) || visible.Contains(point))
            {
                return false;
            }

            var x = source.MapX(point.X);
            var y = source.MapY(point.Y);
            if (x >= area.Left - p.Radius && x <= area.Right + p.Radius
                && y >= area.Top - p.Radius && y <= area.Bottom + p.Radius)
            {
                center = new Vector2((float)x, (float)y);
                return true;
            }

            return false;
        }
    }

    internal void ProjectCenters()
    {
        this._restoreCenters = false;
        this.Centers.Clear();
        var series = this._paint.Series;
        var visible = new ScatterMarkerRange(this._layout, this._paint.Radius);
        var points = series.PointSpan;
        for (var i = 0; i < points.Length; i++)
        {
            ref readonly var point = ref points[i];
            if (visible.Contains(point) && !series.IsMissing(i))
            {
                this.Centers.Add(new Vector2((float)this._layout.MapX(point.X), (float)this._layout.MapY(point.Y)));
            }
        }
    }

    private void DrawCenters(CanvasDrawingSession session)
    {
        foreach (var center in this.Centers)
        {
            this.DrawCenter(session, center);
        }
    }

    private void DrawCenter(CanvasDrawingSession session, Vector2 center)
    {
        var r = this._paint.Radius;
        if (this._paint.Square)
        {
            session.FillRectangle(center.X - r, center.Y - r, 2 * r, 2 * r, this._paint.Color);
        }
        else
        {
            session.FillCircle(center, r, this._paint.Color);
        }
    }

    private void DiscardTarget()
    {
        this._refill = null;
        this._mask?.Dispose();
        this._mask = null;
        this._cache?.Dispose();
        this._cache = null;
        this._copyOffset = Vector2.Zero;
        this._valid = false;
    }

    protected override void ReleaseResources()
    {
        this._prepareTimer?.Stop();
        this.ClearPreparation();
        this._prepareOnDraw = false;
        this.DiscardTarget();
        this.ReleaseReservation();
        this._overscan = Vector2.Zero;
        this._targetHeight = 0;
        this.SurfaceMargin = default;
        this._afterDraw = null;
        // A reload can draw the old layer without a layout pass after a deferred pan.
        this._restoreCenters |= this._transforming;
        this._showingCache = this._transforming = this._pending = false;
        this.Host.Clip = null;
    }
}
