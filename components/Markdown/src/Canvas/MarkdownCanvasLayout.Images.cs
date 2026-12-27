// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Text;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasLayout
{
    private CanvasTextFormat? _imageLabelFormat;
    private ILookup<MarkdownImageSource, CanvasParagraph>? _imageParagraphs;

    internal bool HasPictures { get; private set; }

    internal Func<MarkdownImageSource, Size, bool>? ShowImagePlaceholder { get; init; }

    // Use the final line breaks, including any space reserved for link icons.
    private static void PositionPictures(CanvasTextLayout layout, List<Picture> pictures)
    {
        var index = 0;
        var end = 0;
        var top = 0f;
        foreach (var line in layout.GetLineMetrics())
        {
            end += line.CharacterCount;
            while (pictures[index].Start < end)
            {
                var picture = pictures[index++];
                picture.Top = top + line.Baseline - picture.Baseline;
                if (index == pictures.Count)
                {
                    return;
                }
            }

            top += line.Height;
        }
    }

    private IEnumerable<(Box Box, double Width, double Thumbnail)> ImageBoxes(MarkdownImageSource image, double widthLimit)
    {
        if (this._document is null)
        {
            yield break;
        }

        // Equal sources share one bitmap, including occurrences in unmeasured paragraphs.
        this._imageParagraphs ??= this._document.Parts.Where(part => part.HasPictures)
            .SelectMany(part => part.Runs.Where(run => run.Image is not null), (part, run) => (Part: part, Image: run.Image!))
            .ToLookup(item => item.Image, item => item.Part);
        var width = Math.Min(widthLimit, this._metrics.MaxContentWidth);
        foreach (var part in this._imageParagraphs[image])
        {
            if (!this._index.TryGetValue(part, out var box) || box.IsReplacement)
            {
                continue;
            }

            var thumbnail = part.Table is null ? this._metrics.InlineImageSize : this._metrics.CellImageSize;
            yield return (box, width, thumbnail);
        }
    }

    internal readonly record struct ImageSizeOverride(MarkdownImagePlacement Placement, double AvailableWidth, Size HostSize);

    internal (int Width, int Height) DesiredImagePixels(
        MarkdownImageSource image, Size? intrinsic, double widthLimit, double displayScale,
        bool hasMeasure, HashSet<ImageSizeOverride>? overrides)
    {
        var maxWidth = 0d;
        var maxHeight = 0d;
        foreach (var (box, width, thumbnail) in this.ImageBoxes(image, widthLimit))
        {
            var placement = box.Part.ImagePlacement;
            var bounds = image.RequestBounds(width, box.LayoutWidth, thumbnail, placement, intrinsic);
            if (hasMeasure)
            {
                // Measure only the image when the paragraph is outside the layout window.
                var picture = box.RealizedPictures?.Find(picture => picture.Image == image);
                var (size, hostSize) = picture is null
                    ? this._measureImage(image, box.LayoutWidth, thumbnail, placement)
                    : (picture.Size, picture.HostSize);
                if (size.Width <= 0 || size.Height <= 0)
                {
                    continue;
                }

                if (hostSize is { } target)
                {
                    bounds = MarkdownImageSource.CoverRequestBounds(size, intrinsic);
                    overrides?.Add(new(placement, box.LayoutWidth, target));
                }
            }

            maxWidth = Math.Max(maxWidth, bounds.Width);
            maxHeight = Math.Max(maxHeight, bounds.Height);
        }

        return (Pixels(maxWidth), Pixels(maxHeight));

        int Pixels(double size) => double.IsFinite(size) && size > 0 ? (int)Math.Clamp(Math.Ceiling(size * displayScale), 1, int.MaxValue) : 0;
    }

    internal Size? InitialSvgSize(
        MarkdownImageSource image, Size intrinsic, Func<MarkdownImageLayout, Size> measure, Func<bool> isCurrent)
    {
        foreach (var (box, _, thumbnail) in this.ImageBoxes(image, double.PositiveInfinity))
        {
            var size = image.Measure(intrinsic, box.LayoutWidth, thumbnail, box.Part.ImagePlacement, measure, recovery: this.Recovery);
            if (!isCurrent())
            {
                return null;
            }

            if (size.Width > 0 && size.Height > 0)
            {
                return size;
            }
        }

        // All occurrences can become hidden once the SVG dimensions are known.
        return new Size(1, 1);
    }

    internal double ImageDecodeScale(
        MarkdownImageSource image, Size intrinsic, Size source, double widthLimit, double displayScale,
        Func<MarkdownImageLayout, Size>? measure)
    {
        var scale = 0d;
        foreach (var (box, width, thumbnail) in this.ImageBoxes(image, widthLimit))
        {
            var placement = box.Part.ImagePlacement;
            // Reserve room for column growth when the host keeps the default size.
            var size = image.Measure(intrinsic, Math.Max(width, box.LayoutWidth), thumbnail, placement);
            if (measure is not null)
            {
                var measured = image.MeasureLayout(intrinsic, box.LayoutWidth, thumbnail, placement, measure, recovery: this.Recovery);
                var previous = box.RealizedPictures?.Find(picture => picture.Image == image)?.HostSize;
                if (measured.ResolveHostSize(previous) is not null)
                {
                    size = measured.Size;
                }
            }

            if (size.Width <= 0 || size.Height <= 0)
            {
                continue;
            }

            // The supplied bytes can already be a resized variant of the original.
            scale = Math.Max(scale, displayScale * Math.Max(size.Width / source.Width, size.Height / source.Height));
            if (scale >= 1)
            {
                return 1;
            }
        }

        return scale > 0 ? scale : 1;
    }

    internal IEnumerable<(MarkdownImageSource Image, double Distance, Size Size, bool Above)> ImagesInViewport(
        double top, double height, double margin, bool keepNearby, double left, double right, Func<bool> isCurrent)
    {
        var bottom = top + height;
        var clipped = left > 0 || double.IsFinite(right);
        var range = keepNearby ? Math.Max(margin, height) : margin;
        foreach (var box in this.VisibleBoxes(top - range, bottom + range))
        {
            if (box.IsReplacement || !box.Part.HasPictures)
            {
                continue;
            }

            if (box.RealizedPictures is not { } pictures)
            {
                // Use an unmeasured paragraph only when its entire estimate fits in the preload range.
                var bounds = box.Bounds;
                var gap = Math.Max(bounds.Top - bottom, top - bounds.Bottom);
                if (gap >= 0 && gap < margin && bounds.Top >= top - margin && bounds.Bottom <= bottom + margin)
                {
                    foreach (var run in box.Part.Runs)
                    {
                        if (run.Image is not { EmojiShortcode: null } image)
                        {
                            continue;
                        }

                        if (this._configuration?.MeasureImage is not null)
                        {
                            // Check this occurrence without realizing its paragraph or confusing zero area with unbounded hints.
                            var thumbnail = box.Part.Table is null ? this._metrics.InlineImageSize : this._metrics.CellImageSize;
                            var size = this._measureImage(image, box.LayoutWidth, thumbnail, box.Part.ImagePlacement).Size;
                            if (!isCurrent())
                            {
                                yield break;
                            }

                            if (size.Width <= 0 || size.Height <= 0)
                            {
                                continue;
                            }
                        }
                        else if (image.HasZeroDimension)
                        {
                            continue;
                        }

                        yield return (image, gap, default, bounds.Bottom <= top);
                    }
                }

                continue;
            }

            foreach (var picture in pictures)
            {
                if (picture.Size.Width <= 0 || picture.Size.Height <= 0)
                {
                    continue;
                }

                var y = box.Origin.Y + picture.Top;
                var distance = Math.Max(y - bottom, top - (y + picture.Size.Height));
                if (distance < 0 || distance < range && picture.Image.EmojiShortcode is null)
                {
                    if (clipped)
                    {
                        var bounds = ImageBounds(box, picture);
                        if (bounds.Right <= left || bounds.Left >= right)
                        {
                            continue;
                        }
                    }

                    yield return (picture.Image, distance, picture.Size, y + picture.Size.Height <= top);
                }
            }
        }
    }

    private void DrawImagePlaceholder(CanvasDrawingSession drawing, Rect bounds, string label)
    {
        var ink = this._ink.SecondaryForeground;
        var side = (float)Math.Min(bounds.Width, bounds.Height);
        var radius = Math.Min(4, side / 4);
        if (this._ink.IsHighContrast)
        {
            drawing.DrawRoundedRectangle(bounds, radius, radius, ink, 1);
        }
        else
        {
            var fill = ink;
            fill.A = (byte)(ink.A / 8);
            drawing.FillRoundedRectangle(bounds, radius, radius, fill);
        }

        if (side < 8)
        {
            return;
        }

        var textSize = this._size * .85f;
        var line = textSize * 1.5f;
        var showText = bounds.Width >= 96 && bounds.Height >= line;
        var hasLabel = !string.IsNullOrWhiteSpace(label);
        var twoLines = showText && hasLabel && bounds.Height >= 2 * line;
        var scale = Math.Min(1, (side - 2) / 16);
        var x = (float)(bounds.Left + (showText ? 18 : bounds.Width / 2));
        var y = (float)(bounds.Top + bounds.Height / 2) - (twoLines ? line / 2 : 0);
        for (var i = -1; i <= 1; i++)
        {
            drawing.FillCircle(x + i * 6 * scale, y, 2 * scale, ink);
        }

        if (showText)
        {
            this._imageLabelFormat ??= new()
            {
                FontFamily = this._font,
                FontSize = textSize,
                WordWrapping = CanvasWordWrapping.NoWrap,
                VerticalAlignment = CanvasVerticalAlignment.Center,
                TrimmingGranularity = CanvasTextTrimmingGranularity.Character,
                TrimmingSign = CanvasTrimmingSign.Ellipsis,
                Options = CanvasDrawTextOptions.Clip | CanvasDrawTextOptions.EnableColorFont,
            };
            var caption = twoLines || !hasLabel ? WinUIResourceStrings.Get("ImageLoading") : label;
            var text = new Rect(bounds.Left + 34, y - line / 2, bounds.Width - 44, line);
            drawing.DrawText(caption, text, this._ink.Text, this._imageLabelFormat);
            if (twoLines)
            {
                text.Y += line;
                drawing.DrawText(label, text, ink, this._imageLabelFormat);
            }
        }
    }
}
