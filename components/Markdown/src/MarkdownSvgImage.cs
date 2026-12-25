// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.Graphics.Canvas;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Foundation;
using Windows.Graphics.DirectX;
using Windows.Storage.Streams;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed record MarkdownSvgDocument(byte[] Content, Size Viewport)
{
    internal static async Task<MarkdownSvgDocument> ReadAsync(IRandomAccessStream source, CancellationToken token)
    {
        var input = source.AsStreamForRead(0);
        try
        {
            return await Task.Run(() => MarkdownContentLimits.ReadSvg(input, token), token);
        }
        finally
        {
            input.Position = 0;
        }
    }

    internal async Task<MarkdownSvgRaster> RenderAsync(
        IMarkdownSvgRenderer? renderer,
        MarkdownImageRequest request,
        double displayScale,
        double availableWidth,
        CancellationToken token,
        Func<MarkdownImageLayout, Size>? measure = null,
        MarkdownImagePlacement placement = MarkdownImagePlacement.Standalone,
        double thumbnail = MarkdownMedia.InlineImageSize,
        MarkdownRecoveryLog? recovery = null,
        Size? fitBounds = null,
        Size? originalSize = null,
        Size? renderSize = null)
    {
        Size Desired(Size natural)
        {
            var intrinsic = originalSize ?? natural;
            return request.Image.Measure(
                intrinsic, availableWidth > 0 ? availableWidth : intrinsic.Width, thumbnail, placement, measure, recovery: recovery);
        }

        var measured = renderSize;
        if (measured is null && fitBounds is null && measure is not null && request.Image.EmojiShortcode is null)
        {
            measured = Desired(this.Viewport);
        }

        var options = new MarkdownSvgRenderOptions
        {
            SourceUri = request.ResolvedUri,
            ImageAttributes = request.Image.Attributes,
            RasterizationScale = displayScale,
            Measure = natural =>
            {
                if (fitBounds is { } bounds)
                {
                    return MarkdownMedia.FitImage(natural, bounds);
                }

                if (measured is { } custom)
                {
                    return new(Math.Max(1, custom.Width), Math.Max(1, custom.Height));
                }

                var size = Desired(natural);
                return new(Math.Max(natural.Width, size.Width), Math.Max(natural.Height, size.Height));
            },
        };
        using var content = new MemoryStream(this.Content, writable: false);
        var raster = await (renderer ?? WindowsSvgRenderer.Instance).RenderAsync(content, options, token);
        token.ThrowIfCancellationRequested();
        return raster;
    }
}

internal static class MarkdownSvgImage
{
    internal static CanvasBitmap ToCanvasBitmap(this MarkdownSvgRaster raster, CanvasDevice device)
    {
        return CanvasBitmap.CreateFromBytes(
            device, raster.Pixels, raster.PixelSize.Width, raster.PixelSize.Height, DirectXPixelFormat.B8G8R8A8UIntNormalized);
    }

    internal static WriteableBitmap ToImageSource(this MarkdownSvgRaster raster)
    {
        var bitmap = new WriteableBitmap(raster.PixelSize.Width, raster.PixelSize.Height);
        raster.Pixels.CopyTo(bitmap.PixelBuffer);
        bitmap.Invalidate();
        return bitmap;
    }
}
