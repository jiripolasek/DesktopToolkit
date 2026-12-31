// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Buffers;
using System.Numerics;
using Microsoft.Graphics.Canvas;

namespace JPSoftworks.DesktopToolkit.Charts;

// A temporary bit per target pixel for dense markers of a single opaque color.
internal sealed partial class ScatterMarkerCoverage : IDisposable
{
    private const int Padding = 16;
    private const int MaxWords = 1024 * 1024 / sizeof(uint);

    private readonly uint[] _bits;
    private readonly int _stride;
    private readonly int _width;
    private readonly int _height;
    private readonly float _scale;
    private readonly Vector2 _origin;
    private readonly uint[] _inside;
    private readonly uint[] _outside;

    private ScatterMarkerCoverage(int width, int height, Vector2 origin, float scale, float radius, bool square)
    {
        this._width = width;
        this._height = height;
        this._scale = scale;
        this._origin = origin;
        this._stride = Stride(width);

        // Allow two pixels for center rounding and antialiasing.
        this._inside = Rows(radius - 2, square);
        this._outside = Rows(radius + 2, square);
        var count = this._stride * this._height;
        this._bits = ArrayPool<uint>.Shared.Rent(count);
        Array.Clear(this._bits, 0, count);
    }

    public static ScatterMarkerCoverage? Create(CanvasRenderTarget target, Vector2 origin, float radius, bool square, int count)
    {
        var scale = target.Dpi / 96;
        var pixels = radius * scale;
        // Keep a useful solid core and fit the expanded footprint in a 32-bit row.
        if (count < 4096 || pixels is not (>= 6 and <= 13))
        {
            return null;
        }

        // Skip sparse layers and cap the temporary mask at one MiB.
        var size = target.SizeInPixels;
        var width = (int)size.Width;
        var height = (int)size.Height;
        return count * pixels * pixels >= width * height && Stride(width) * height <= MaxWords
            ? new ScatterMarkerCoverage(width, height, origin, scale, pixels, square)
            : null;
    }

    // The extra word allows a marker row to straddle a word boundary.
    private static int Stride(int width) => (width + 31) / 32 + 1;

    private static uint[] Rows(float radius, bool square)
    {
        var half = (int)radius;
        var rows = new uint[2 * half + 1];
        for (var y = -half; y <= half; y++)
        {
            var x = square ? half : (int)Math.Sqrt(radius * radius - y * y);
            rows[y + half] = ((1u << (2 * x + 1)) - 1) << (Padding - x);
        }

        return rows;
    }

    // Only the guaranteed opaque interior can hide another marker's entire antialiased footprint.
    public bool Include(Vector2 center, bool required = false)
    {
        var pixel = (center + this._origin) * this._scale;
        var x = (int)pixel.X;
        var y = (int)pixel.Y;
        if (x < Padding || x >= this._width - Padding || y < Padding || y >= this._height - Padding)
        {
            return true;
        }

        var index = y * this._stride + (x - Padding) / 32;
        var shift = (x - Padding) % 32;
        if (!required && this.Covers(index, shift))
        {
            return false;
        }

        var row = index - this._inside.Length / 2 * this._stride;
        foreach (var span in this._inside)
        {
            var mask = (ulong)span << shift;
            this._bits[row] |= (uint)mask;
            this._bits[row + 1] |= (uint)(mask >> 32);
            row += this._stride;
        }

        return true;
    }

    private bool Covers(int index, int shift)
    {
        var row = index - this._outside.Length / 2 * this._stride;
        foreach (var span in this._outside)
        {
            var mask = (ulong)span << shift;
            var bits = this._bits[row] | ((ulong)this._bits[row + 1] << 32);
            if ((bits & mask) != mask)
            {
                return false;
            }

            row += this._stride;
        }

        return true;
    }

    public void Dispose() => ArrayPool<uint>.Shared.Return(this._bits);
}
