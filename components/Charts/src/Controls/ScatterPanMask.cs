// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Buffers;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;
using Windows.Foundation;
using Windows.Graphics.DirectX;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Charts;

// The series has one opaque color. Keep just coverage and tint it when copying to the canvas.
internal sealed partial class ScatterPanMask(int width, int height, Vector2 origin, double scale, bool wrapX, bool wrapY,
    bool compact) : IDisposable
{
    private const int MaxPreviewPixels = 2 * 1024 * 1024;

    private CanvasRenderTarget? _stamp;
    private ColorSourceEffect? _fill;
    private AlphaMaskEffect? _tint;
    private bool? _sorted;
    private ScatterStripIndex? _index;
    private Rect? _displayed;
    private byte[]? _preview;
    private int _x;
    private int _y;

    internal int Width { get; } = width;
    internal int Height { get; } = height;
    internal Vector2 Origin { get; } = origin;

    public void Dispose()
    {
        this._tint?.Dispose();
        this._fill?.Dispose();
        this._index?.Dispose();
        this._stamp?.Dispose();
    }

    internal bool WrapsBothAxes => wrapX && wrapY;
    internal bool Shifted => this._x != 0 || this._y != 0 || this.Bounds != this.Current;

    // The mask can advance while Composition is still moving the last canvas copy.
    internal Rect Bounds => this._displayed ?? this.Current;
    private Rect Current => new((this._x + 1) / scale - this.Origin.X, (this._y + 1) / scale - this.Origin.Y,
        (this.Width - 2) / scale, (this.Height - 2) / scale);

    internal static ScatterPanMask? Create(CanvasDrawingSession session, CartesianPlotLayout view,
        double left, double right, double bottom, double top,
        float radius, float width, float height, bool compact)
    {
        if (!session.Device.IsPixelFormatSupported(DirectXPixelFormat.A8UIntNormalized))
        {
            return null;
        }

        return Create(session.Dpi / 96d, view, left, right, bottom, top, radius, width, height, compact);
    }

    internal static ScatterPanMask? CreatePreview(CartesianPlotLayout view,
        double left, double right, double bottom, double top, float radius, float width, float height, double scale)
    {
        var mask = Create(scale, view, left, right, bottom, top, radius, width, height, compact: false);
        if (mask is not { WrapsBothAxes: true } || mask.Width * mask.Height > MaxPreviewPixels)
        {
            return null;
        }

        return mask;
    }

    private static ScatterPanMask? Create(double scale, CartesianPlotLayout view,
        double left, double right, double bottom, double top,
        float radius, float width, float height, bool compact)
    {
        var guard = (int)Math.Ceiling(radius * scale) + 2;
        var bounds = view.Bounds;
        // Keep optional padding from pushing an otherwise valid preview over its pixel budget.
        var pixels = width * scale * height * scale;
        var padding = pixels is > 0 and <= MaxPreviewPixels ? Math.Min(1.125, MaxPreviewPixels / pixels) : 1.125;
        var (w, x, horizontal) = Span(view.MapX(left), view.MapX(right), bounds.Left + bounds.Right, width * (width >= height ? padding : 1));
        var (h, y, vertical) = Span(view.MapY(top), view.MapY(bottom), bounds.Top + bounds.Bottom, height * (width < height ? padding : 1));
        if (w - 2 * guard < bounds.Width * scale || h - 2 * guard < bounds.Height * scale)
        {
            return null;
        }

        var origin = new Vector2((float)(x / scale), (float)(y / scale));
        return new ScatterPanMask(w, h, origin, scale, horizontal, vertical, compact);

        (int Size, double Offset, bool Wrap) Span(double first, double last, double center, double length)
        {
            // A wider cache reduces copies, but rasterizing too far ahead increases command memory.
            var limit = Math.Min(4096, Math.Floor(length * scale));
            var low = Math.Floor(first * scale) - guard;
            var high = Math.Ceiling(last * scale) + guard;
            if (!double.IsFinite(high - low) || high - low < 2 * guard)
            {
                return (0, 0, false);
            }

            var size = Math.Min(limit, high - low);
            var offset = Math.Clamp(Math.Round((size - center * scale) / 2), size - high, -low);
            return ((int)size, offset, size < high - low);
        }
    }

    internal CanvasRenderTarget Allocate(CanvasDrawingSession session)
    {
        var dip = 96f / session.Dpi;
        return new CanvasRenderTarget(session.Device, this.Width * dip, this.Height * dip,
            session.Dpi, DirectXPixelFormat.A8UIntNormalized, CanvasAlphaMode.Premultiplied);
    }

    internal bool NeedsRefill(Rect bounds, Vector2 shift)
    {
        return this.WrapsBothAxes && this._stamp is not null && this.Position(bounds, shift) != (this._x, this._y);
    }

    private (int X, int Y) Position(Rect bounds, Vector2 shift)
    {
        var x = !wrapX || (shift.X == 0 && this._x == 0)
            ? 0
            : Move(bounds.Left, bounds.Right, this.Origin.X - shift.X, this.Width, this._x);
        var y = !wrapY || (shift.Y == 0 && this._y == 0)
            ? 0
            : Move(bounds.Top, bounds.Bottom, this.Origin.Y - shift.Y, this.Height, this._y);
        return (x, y);

        int Move(double first, double last, double offset, int size, int current)
        {
            var min = (int)Math.Ceiling((last + offset) * scale) + 1 - size;
            var max = (int)Math.Floor((first + offset) * scale) - 1;
            var span = (last - first) * scale;
            var half = (max - min) / 2;
            if (!this.WrapsBothAxes || this._stamp is null)
            {
                var pad = Math.Min(half, (int)(span * (compact ? 0.1 : 0.25)));
                return Math.Clamp(current, min + pad, max - pad);
            }

            // Keep space for the canvas to translate while the next copy is queued.
            var ahead = Math.Min(half, (int)Math.Ceiling(span * (compact ? 0.1 : 0.22)));
            return current >= min + ahead && current <= max - ahead ? current : min + half;
        }
    }

    // The mask wraps like a ring buffer. Only the newly exposed strips need marker fills.
    internal bool Cover(CanvasRenderTarget? target, CartesianPlotLayout view, Vector2 shift, ScatterChartSeries series,
        float radius, bool square, double left, double right, double bottom, double top, bool border = false,
        bool indexUnsorted = false, bool preview = false)
    {
        // A mask spanning a whole axis can often pan without ever filling a strip.
        if (border && !this.WrapsBothAxes)
        {
            return false;
        }

        var bounds = view.Bounds;
        var (x, y) = this.Position(bounds, shift);
        if (!border && x == this._x && y == this._y)
        {
            return false;
        }

        // Use the same marker for the initial pan preview and incoming strips.
        var white = Color.FromArgb(255, 255, 255, 255);
        var half = (float)((Math.Ceiling(radius * scale) + 1) / scale);
        if (target is not null && this._stamp is null && radius * scale is >= 2 and <= 64 && CanvasSpriteBatch.IsSupported(target.Device))
        {
            this._stamp = new CanvasRenderTarget(target.Device, 2 * half, 2 * half, target.Dpi);
            using var marker = this._stamp.CreateDrawingSession();
            marker.Clear(default(Color));
            DrawMarker(marker, half, half);
        }

        if (target is not null && border && this._stamp is null)
        {
            return false;
        }

        if (target is not null && preview && !square && radius * scale <= 4 && series.Points.Count >= 16_384
            && this.Width * this.Height <= MaxPreviewPixels)
        {
            var pixels = this._preview ?? ArrayPool<byte>.Shared.Rent(this.Width * this.Height);
            try
            {
                if (this._preview is null)
                {
                    this.Rasterize(pixels, view, series, radius, left, right, bottom, top);
                }

                target.SetPixelBytes(pixels.AsBuffer(0, this.Width * this.Height));
            }
            finally
            {
                if (this._preview is null)
                {
                    ArrayPool<byte>.Shared.Return(pixels);
                }

                this._preview = null;
            }

            return true;
        }

        var sorted = this._sorted ??= IsSortedByX(series.PointSpan);
        // Build only on the first strip refill. Limit the rented bitmap to 512 KiB.
        if (indexUnsorted && !sorted && series.Points.Count is >= 16_384 and <= 200_000)
        {
            this._index ??= new ScatterStripIndex(series.PointSpan, left, right, bottom, top);
        }

        void DrawMarker(CanvasDrawingSession session, float cx, float cy)
        {
            if (square)
            {
                session.FillRectangle(cx - radius, cy - radius, 2 * radius, 2 * radius, white);
            }
            else
            {
                session.FillCircle(cx, cy, radius, white);
            }
        }

        using var buffer = target?.CreateDrawingSession();
        if (buffer is null)
        {
            // The worker prepares managed pixels and the first refill without touching Win2D.
            this._preview = new byte[this.Width * this.Height];
            this.Rasterize(this._preview, view, series, radius, left, right, bottom, top);
            if (RuntimeFeature.IsDynamicCodeCompiled)
            {
                RuntimeHelpers.PrepareDelegate((Action<Rect, Vector2>)DrawTile);
            }

            return true;
        }

        if (border)
        {
            if (preview)
            {
                buffer.Clear(default(Color));
            }

            this.Visit(0, 0, this.Width, this.Height, DrawTile);
            return true;
        }

        if (x != this._x)
        {
            var start = x > this._x ? Math.Max(x, this._x + this.Width) : x;
            this.Visit(start, y, Math.Min(this.Width, Math.Abs(x - this._x)), this.Height, DrawTile);
        }

        if (y != this._y)
        {
            var start = y > this._y ? Math.Max(y, this._y + this.Height) : y;
            var span = this.Width - Math.Abs(x - this._x);
            if (span > 0)
            {
                this.Visit(Math.Max(x, this._x), start, span, Math.Min(this.Height, Math.Abs(y - this._y)), DrawTile);
            }
        }

        this._x = x;
        this._y = y;
        return true;

        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        void DrawTile(Rect rect, Vector2 tile)
        {
            var origin = this.Origin - tile;
            buffer!.Antialiasing = CanvasAntialiasing.Aliased;
            using var clip = border ? null : buffer.CreateLayer(1f, rect);
            if (!border)
            {
                buffer.Blend = CanvasBlend.Copy;
                buffer.FillRectangle(rect, default(Color));
                buffer.Blend = CanvasBlend.SourceOver;
            }

            buffer.Antialiasing = CanvasAntialiasing.Antialiased;
            using var batch = this._stamp is null ? null : buffer.CreateSpriteBatch();
            var pad = radius + 1 / scale;
            var x0 = Math.Max(left, view.X.Interpolate((rect.Left - pad - origin.X - bounds.Left) / bounds.Width));
            var x1 = Math.Min(right, view.X.Interpolate((rect.Right + pad - origin.X - bounds.Left) / bounds.Width));
            var y0 = Math.Max(bottom, view.Y.Interpolate(1 - (rect.Bottom + pad - origin.Y - bounds.Top) / bounds.Height));
            var y1 = Math.Min(top, view.Y.Interpolate(1 - (rect.Top - pad - origin.Y - bounds.Top) / bounds.Height));
            var points = series.PointSpan;
            if (!(x0 <= x1 && y0 <= y1))
            {
                return;
            }

            var index = this._index;
            var candidates = index?.Find(x0, x1, y0, y1) ?? default;
            var first = sorted ? LowerBound(points, x0) : index is null ? 0 : candidates.Next();
            for (var i = first; i < points.Length; i = index is null ? i + 1 : candidates.Next())
            {
                ref readonly var point = ref points[i];
                if (sorted && point.X > x1)
                {
                    break;
                }

                if (point.X < x0 || point.X > x1 || point.Y < y0 || point.Y > y1 || series.IsMissing(i)
                    || (border && !preview && view.X.Contains(point.X) && view.Y.Contains(point.Y)))
                {
                    continue;
                }

                var cx = (float)view.MapX(point.X) + origin.X;
                var cy = (float)view.MapY(point.Y) + origin.Y;
                if (batch is null)
                {
                    DrawMarker(buffer, cx, cy);
                }
                else
                {
                    batch.Draw(this._stamp, new Vector2(cx - half, cy - half));
                }
            }
        }
    }

    // Upload the first mask once instead of submitting thousands of small circles through WinRT.
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void Rasterize(byte[] bytes, CartesianPlotLayout view, ScatterChartSeries series,
        float radius, double left, double right, double bottom, double top)
    {
        var width = this.Width;
        var height = this.Height;
        var edge = (float)(radius * scale) + 0.5f;
        Array.Clear(bytes, 0, width * height);
        var points = series.PointSpan;
        for (var i = 0; i < points.Length; i++)
        {
            ref readonly var point = ref points[i];
            if (point.X < left || point.X > right || point.Y < bottom || point.Y > top || series.IsMissing(i))
            {
                continue;
            }

            var cx = (float)((view.MapX(point.X) + this.Origin.X) * scale) - 0.5f;
            var cy = (float)((view.MapY(point.Y) + this.Origin.Y) * scale) - 0.5f;
            if (!(cx >= -edge && cx < width + edge && cy >= -edge && cy < height + edge))
            {
                continue;
            }

            var first = Math.Max(0, (int)MathF.Ceiling(cx - edge));
            var last = Math.Min(width - 1, (int)(cx + edge));
            var bottomRow = Math.Min(height - 1, (int)(cy + edge));
            for (var y = Math.Max(0, (int)MathF.Ceiling(cy - edge)); y <= bottomRow; y++)
            {
                var dy = y - cy;
                var row = y * width;
                for (var x = first; x <= last; x++)
                {
                    // Approximate edge coverage during motion. The settled draw uses Win2D.
                    var dx = x - cx;
                    var alpha = Math.Clamp(edge - MathF.Sqrt(dx * dx + dy * dy), 0, 1);
                    ref var pixel = ref bytes[row + x];
                    pixel += (byte)((255 - pixel) * alpha + 0.5f);
                }
            }
        }
    }

    private static bool IsSortedByX(ReadOnlySpan<ScatterChartPoint> points)
    {
        for (var i = 1; i < points.Length; i++)
        {
            if (points[i].X < points[i - 1].X)
            {
                return false;
            }
        }

        return true;
    }

    private static int LowerBound(ReadOnlySpan<ScatterChartPoint> points, double x)
    {
        var low = 0;
        var high = points.Length;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (points[middle].X < x)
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

    private void Visit(int x, int y, int width, int height, Action<Rect, Vector2> visit)
    {
        var right = x + width;
        var bottom = y + height;
        for (var j = y; j < bottom;)
        {
            var top = (j % this.Height + this.Height) % this.Height;
            var h = Math.Min(bottom - j, this.Height - top);
            for (var i = x; i < right;)
            {
                var left = (i % this.Width + this.Width) % this.Width;
                var w = Math.Min(right - i, this.Width - left);
                visit(new Rect(left / scale, top / scale, w / scale, h / scale),
                    new Vector2((float)((i - left) / scale), (float)((j - top) / scale)));
                i += w;
            }

            j += h;
        }
    }

    internal void Copy(CanvasDrawingSession session, CanvasRenderTarget source, Color color, Vector2 position)
    {
        this._displayed = this.Current;
        // A mask belongs to a single render target and paint until the next exact draw.
        this._fill ??= new ColorSourceEffect { Color = color };
        var mask = this._tint ??= new AlphaMaskEffect { Source = this._fill, AlphaMask = source };
        this.Visit(this._x, this._y, this.Width, this.Height, (rect, tile) =>
        {
            var offset = new Vector2((float)rect.Left, (float)rect.Top);
            session.DrawImage(mask, position - this.Origin + tile + offset, rect);
        });
    }
}
