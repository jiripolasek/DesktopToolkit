// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Windows.Foundation;
using Windows.Graphics;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>A static SVG viewport and its tightly packed premultiplied BGRA8 pixels in top-to-bottom row order.</summary>
public sealed class MarkdownSvgRaster
{
    /// <summary>Gets the intrinsic viewport in logical pixels, independently of display scaling.</summary>
    public Size IntrinsicSize { get; }

    /// <summary>Gets the dimensions of the pixel buffer.</summary>
    public SizeInt32 PixelSize { get; }

    /// <summary>Gets the pixel buffer owned by this result.</summary>
    public byte[] Pixels { get; }

    /// <summary>Creates a result and takes ownership of the supplied pixel array.</summary>
    public MarkdownSvgRaster(Size intrinsicSize, SizeInt32 pixelSize, byte[] pixels)
    {
        ArgumentNullException.ThrowIfNull(pixels);
        ValidateSize(intrinsicSize);
        if (pixelSize.Width <= 0 || pixelSize.Height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(pixelSize));
        }

        var pixelCount = (long)pixelSize.Width * pixelSize.Height;
        if (pixels.Length % 4 != 0 || pixelCount != pixels.Length / 4)
        {
            throw new ArgumentException("Expected four bytes per pixel.", nameof(pixels));
        }

        this.IntrinsicSize = intrinsicSize;
        this.PixelSize = pixelSize;
        this.Pixels = pixels;
    }

    internal static void ValidateSize(Size size)
    {
        if (!double.IsFinite(size.Width) || !double.IsFinite(size.Height) || size.Width <= 0 || size.Height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(size), "Viewport dimensions must be positive and finite.");
        }
    }
}
