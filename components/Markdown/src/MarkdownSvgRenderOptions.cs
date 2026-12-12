// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;
using Windows.Foundation;
using Windows.Graphics;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Describes the display and source of one SVG rendering request.</summary>
public sealed class MarkdownSvgRenderOptions
{
    internal const int MaximumSide = 4096;
    private const int MaximumPixels = 4 * 1024 * 1024;

    /// <summary>Gets the number of device pixels per logical pixel.</summary>
    public double RasterizationScale { get; init; } = 1;

    /// <summary>Gets the resolved address of the selected image, when known.</summary>
    public Uri? SourceUri { get; init; }

    /// <summary>Gets the attributes of the enclosing image element, when supplied by the host.</summary>
    public IReadOnlyDictionary<string, string> ImageAttributes { get; init; } = ReadOnlyDictionary<string, string>.Empty;

    /// <summary>Gets an optional function mapping the intrinsic viewport to a display size in logical pixels.</summary>
    /// <remarks>The function can run on a rendering thread. It should only use captured layout values.</remarks>
    public Func<Size, Size>? Measure { get; init; }

    /// <summary>Gets a proportional raster size, limited to 4096 pixels per side and 4,194,304 pixels in total.</summary>
    public SizeInt32 GetPixelSize(Size intrinsicSize)
    {
        MarkdownSvgRaster.ValidateSize(intrinsicSize);
        if (!double.IsFinite(this.RasterizationScale) || this.RasterizationScale <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(this.RasterizationScale));
        }

        var desired = this.Measure?.Invoke(intrinsicSize) ?? intrinsicSize;
        MarkdownSvgRaster.ValidateSize(desired);
        double width = intrinsicSize.Width;
        double height = intrinsicSize.Height;
        var scale = this.RasterizationScale * Math.Max(desired.Width / width, desired.Height / height);
        var limit = Math.Min(MaximumSide / Math.Max(width, height), Math.Sqrt(MaximumPixels / (width * height)));
        scale = Math.Min(scale, limit);
        var pixelWidth = Math.Clamp((int)Math.Ceiling(width * scale), 1, MaximumSide);
        var pixelHeight = Math.Clamp((int)Math.Ceiling(height * scale), 1, Math.Min(MaximumSide, MaximumPixels / pixelWidth));
        return new(pixelWidth, pixelHeight);
    }
}
