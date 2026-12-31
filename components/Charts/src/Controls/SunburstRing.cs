// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Buffers;
using System.Numerics;
using System.Runtime.CompilerServices;
using Microsoft.Graphics.Canvas;
using Windows.Graphics.DirectX;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Charts;

internal static class SunburstRing
{
    private const int BinCount = 4096;
    private static readonly ParallelOptions Options = new() { MaxDegreeOfParallelism = 4 };

    private readonly record struct Slice(float Start, float End, float Inset, Vector4 Paint);

    internal static CanvasBitmap? Create(CanvasDrawingSession session, List<(SunburstSector Sector, Color Color, int Branch)> sectors,
        ChartLegendHighlight branches, out Vector2 origin)
    {
        origin = default;
        if (sectors.Count < 4096)
        {
            return null;
        }

        var ring = sectors[0].Sector;
        var scale = session.Dpi / 96f;
        var outer = (float)ring.OuterRadius * scale;
        var inner = (float)ring.InnerRadius * scale;
        // Limit the bitmap to 8 MiB including the one-pixel antialiasing border.
        if (inner < 8 || outer > 722)
        {
            return null;
        }

        // Nested rings already share paths within each branch.
        foreach (var (sector, _, _) in sectors)
        {
            if (sector.InnerRadius != ring.InnerRadius || sector.OuterRadius != ring.OuterRadius)
            {
                return null;
            }
        }

        var left = (int)Math.Floor(ring.Center.X * scale - outer - 1);
        var top = (int)Math.Floor(ring.Center.Y * scale - outer - 1);
        origin = new Vector2(left / scale, top / scale);
        var size = 2 * (int)Math.Ceiling(outer) + 3;
        var cx = (float)(ring.Center.X * scale - left);
        var cy = (float)(ring.Center.Y * scale - top);
        var angle = (float)Math.IEEERemainder(ring.Start, Math.Tau);
        var pixels = ArrayPool<byte>.Shared.Rent(size * size * 4);
        var slices = ArrayPool<Slice>.Shared.Rent(sectors.Count);
        var bins = ArrayPool<int>.Shared.Rent(BinCount);
        try
        {
            var count = sectors.Count;
            for (var i = 0; i < count; i++)
            {
                var (sector, color, branch) = sectors[i];
                var start = sector.Start - ring.Start;
                var alpha = ChartColorSet.Fade(color, branches.GetOpacity(branch)).A / 255f;
                slices[i] = new Slice((float)start, (float)(start + sector.Sweep), (float)sector.SideInset * scale,
                    new Vector4(color.B, color.G, color.R, 255) * alpha);
            }

            // Index the first sector intersecting each angular interval.
            var index = 0;
            for (var i = 0; i < BinCount; i++)
            {
                while (index < count - 1 && slices[index].End < i * (MathF.Tau / BinCount))
                {
                    index++;
                }

                bins[i] = index;
            }

            Array.Clear(pixels, 0, size * size * 4);
            Parallel.For(0, size, Options, y => DrawRow(y, size, cx, cy, inner, outer, angle, pixels, slices, count, bins));
            return CanvasBitmap.CreateFromBytes(session, pixels, size, size,
                DirectXPixelFormat.B8G8R8A8UIntNormalized, session.Dpi, CanvasAlphaMode.Premultiplied);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(pixels);
            ArrayPool<Slice>.Shared.Return(slices);
            ArrayPool<int>.Shared.Return(bins);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void DrawRow(int y, int size, float cx, float cy, float inner, float outer, float angle,
        byte[] pixels, Slice[] slices, int count, int[] bins)
    {
        var dy = y + 0.5f - cy;
        for (var x = 0; x < size; x++)
        {
            var dx = x + 0.5f - cx;
            var r = MathF.Sqrt(dx * dx + dy * dy);
            if (r <= inner - 0.71f || r >= outer + 0.71f)
            {
                continue;
            }

            var theta = MathF.Atan2(dy, dx) - angle;
            if (theta < 0)
            {
                theta += MathF.Tau;
            }

            // Project the pixel onto the tangent to find every contributing slice.
            var a = Math.Max(Math.Abs(dx), Math.Abs(dy)) / r;
            var b = Math.Min(Math.Abs(dx), Math.Abs(dy)) / r;
            var half = 0.5f * (a + b);
            var width = half / r;
            var opacity = Coverage(Math.Min(outer - r, r - inner), a, b);
            var result = Vector4.Zero;
            // Keep source-over order even when the pixel crosses the start angle.
            if (theta + width > MathF.Tau)
            {
                Blend(theta - MathF.Tau);
            }

            Blend(theta);
            if (theta < width)
            {
                Blend(theta + MathF.Tau);
            }

            var offset = (y * size + x) * 4;
            result += new Vector4(0.5f);
            pixels[offset] = (byte)result.X;
            pixels[offset + 1] = (byte)result.Y;
            pixels[offset + 2] = (byte)result.Z;
            pixels[offset + 3] = (byte)result.W;

            void Blend(float center)
            {
                var bin = Math.Clamp((int)((center - width) * (BinCount / MathF.Tau)), 0, BinCount - 1);
                for (var i = bins[bin]; i < count; i++)
                {
                    ref readonly var slice = ref slices[i];
                    if (slice.Start >= center + width)
                    {
                        break;
                    }

                    var low = (slice.Start - center) * r + slice.Inset;
                    var high = (slice.End - center) * r - slice.Inset;
                    if (high <= -half || high <= low)
                    {
                        continue;
                    }

                    var area = (Coverage(high, a, b) - Coverage(low, a, b)) * opacity;
                    var source = slice.Paint * area;
                    result = source + result * (1 - source.W / 255);
                }
            }
        }
    }

    // Fraction of a square pixel on one side of a line with unit normal (a, b), a >= b >= 0.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float Coverage(float distance, float a, float b)
    {
        var d = Math.Abs(distance);
        if (d <= (a - b) * 0.5f)
        {
            return 0.5f + distance / a;
        }

        var t = (a + b) * 0.5f - d;
        var tail = t <= 0 ? 0 : t * t / (2 * a * b);
        return distance < 0 ? tail : 1 - tail;
    }
}
