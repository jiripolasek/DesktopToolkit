// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Buffers;
using System.Numerics;

namespace JPSoftworks.DesktopToolkit.Charts;

// Prefix bitmaps for each axis preserve source order and duplicate coordinates.
internal sealed partial class ScatterStripIndex : IDisposable
{
    private const int Bins = 8;
    private const int YBase = Bins + 1;
    private ulong[] _bits;
    private readonly int _stride;
    private readonly double _left;
    private readonly double _right;
    private readonly double _bottom;
    private readonly double _top;

    internal ScatterStripIndex(ReadOnlySpan<ScatterChartPoint> points, double left, double right, double bottom, double top)
    {
        this._left = left;
        this._right = right;
        this._bottom = bottom;
        this._top = top;
        this._stride = (points.Length + 63) / 64;
        var size = this._stride * 2 * YBase;
        this._bits = ArrayPool<ulong>.Shared.Rent(size);
        Array.Clear(this._bits, 0, size);
        for (var i = 0; i < points.Length; i++)
        {
            ref readonly var point = ref points[i];
            var bit = 1UL << (i & 63);
            var word = i / 64;
            this._bits[(Bin(point.X, left, right) + 1) * this._stride + word] |= bit;
            this._bits[(YBase + Bin(point.Y, bottom, top) + 1) * this._stride + word] |= bit;
        }

        // Each row contains all points through that bin, in 64-point words.
        for (var b = 2; b <= Bins; b++)
        {
            for (var i = b * this._stride; i < (b + 1) * this._stride; i++)
            {
                this._bits[i] |= this._bits[i - this._stride];
                var j = i + YBase * this._stride;
                this._bits[j] |= this._bits[j - this._stride];
            }
        }
    }

    public void Dispose()
    {
        if (this._bits.Length != 0)
        {
            ArrayPool<ulong>.Shared.Return(this._bits);
            this._bits = [];
        }
    }

    private static int Bin(double value, double min, double max)
    {
        return Math.Min(Bins - 1, (int)(ChartScale.Normalize(value, min, max) * Bins));
    }

    internal Candidates Find(double x0, double x1, double y0, double y1)
    {
        return new Candidates(this._bits, this._stride,
            Bin(x0, this._left, this._right), Bin(x1, this._left, this._right) + 1,
            YBase + Bin(y0, this._bottom, this._top), YBase + Bin(y1, this._bottom, this._top) + 1);
    }

    // Only the exact coordinate checks in the mask decide whether to draw a candidate.
    internal struct Candidates(ulong[] bits, int stride, int x0, int x1, int y0, int y1)
    {
        private ulong _pending;
        private int _word;

        internal int Next()
        {
            while (this._pending == 0)
            {
                if (this._word >= stride)
                {
                    return int.MaxValue;
                }

                var w = this._word++;
                this._pending = (bits[x1 * stride + w] & ~bits[x0 * stride + w])
                                & (bits[y1 * stride + w] & ~bits[y0 * stride + w]);
            }

            var index = (this._word - 1) * 64 + BitOperations.TrailingZeroCount(this._pending);
            this._pending &= this._pending - 1;
            return index;
        }
    }
}
