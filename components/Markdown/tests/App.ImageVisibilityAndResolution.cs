// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private static Stream SmallVector() =>
        new MemoryStream("<svg xmlns='http://www.w3.org/2000/svg' width='48' height='16'><rect width='48' height='16'/></svg>"u8.ToArray());

    private async Task ViewerImageObsoleteUpgrade()
    {
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = new List<string>();
        var upgrading = default(CancellationToken);
        var viewer = new MarkdownViewer
        {
            Width = 400,
            Height = 110,
            Padding = new(0),
            MaxContentWidth = 160,
            Text = "![A](a)\n\n<img src='b' width='64' height='56'>",
            Configuration = new()
            {
                ViewerImageLoading = new() { MaxConcurrentLoads = 1, Timeout = Timeout.InfiniteTimeSpan },
                GetImageMetadata = _ => new(new Size(1600, 1400)),
                OpenImageAsync = async (request, token) =>
                {
                    calls.Add(request.Address);
                    if (calls.Count == 2)
                    {
                        upgrading = token;
                        await pending.Task.WaitAsync(token);
                    }

                    var width = (uint)request.DesiredPixelWidth;
                    return await ViewerThumbnailAsync(width, width * 7 / 8, token);
                },
            },
        };
        this._window.Content = viewer;
        try
        {
            var reader = await WaitForReader(viewer);
            var image = ReaderPictures(reader)[0].Image;
            string State() => $"Requests {string.Join(", ", calls)}, canceled {upgrading.IsCancellationRequested}, "
                              + $"states {string.Join(", ", viewer.GetImageLoadStates().Values)}.";
            await WaitFor(() => reader.LoadedImage(image) is not null, State);
            var first = reader.LoadedImage(image);
            viewer.MaxContentWidth = 280;
            await WaitFor(() => calls.Count == 2, State);
            Check(calls is ["a", "a"], State());
            viewer.MaxContentWidth = 80;
            viewer.Height = 300;
            await WaitFor(() => upgrading.IsCancellationRequested
                                && viewer.GetImageLoadStates().Values.Count(s => s == MarkdownImageLoadState.Ready) == 2, State);
            pending.SetResult();
            viewer.MaxContentWidth = 160;
            await Task.Delay(350);
            Check(ReferenceEquals(first, reader.LoadedImage(image)) && calls is ["a", "a", "b"], State());
        }
        finally
        {
            pending.TrySetCanceled();
        }
    }

    private async Task ViewerImageFailedUpgrade()
    {
        var held = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var widths = new List<int>();
        var viewer = new MarkdownViewer
        {
            Width = 400,
            Height = 44,
            Padding = new(0),
            MaxContentWidth = 100,
            Text = "![Photo](photo)\n\n![Held](held)",
            Configuration = new()
            {
                ViewerImageLoading = new() { MaxConcurrentLoads = 1 },
                GetImageMetadata = _ => new(new Size(1600, 800)),
                OpenImageAsync = async (request, token) =>
                {
                    if (request.Address == "held")
                    {
                        await held.Task.WaitAsync(token);
                    }
                    else
                    {
                        widths.Add(request.DesiredPixelWidth);
                        if (widths.Count == 2)
                        {
                            throw new IOException();
                        }
                    }

                    var width = (uint)request.DesiredPixelWidth;
                    return await ViewerThumbnailAsync(width, width / 2, token);
                },
            },
        };
        this._window.Content = viewer;
        try
        {
            var reader = await WaitForReader(viewer);
            var image = ReaderPictures(reader)[0].Image;
            string State() => $"Requests {string.Join(", ", widths)}, states {string.Join(", ", viewer.GetImageLoadStates().Values)}.";
            await WaitFor(() => reader.LoadedImage(image) is not null, State);
            var original = reader.LoadedImage(image);
            viewer.MaxContentWidth = 240;
            await WaitFor(() => widths.Count == 2 && viewer.GetImageLoadStates()[image] == MarkdownImageLoadState.Ready, State);

            // A queued upgrade has not started a different request.
            viewer.Height = 320;
            await WaitFor(() => viewer.GetImageLoadStates().Values.Contains(MarkdownImageLoadState.Loading), State);
            viewer.MaxContentWidth = 180;
            await WaitFor(() => viewer.GetImageLoadStates()[image] == MarkdownImageLoadState.Queued, State);
            viewer.MaxContentWidth = 240;
            await WaitFor(() => viewer.GetImageLoadStates()[image] == MarkdownImageLoadState.Ready, State);
            held.SetResult();
            await WaitFor(() => viewer.GetImageLoadStates().Values.Count(s => s == MarkdownImageLoadState.Ready) == 2, State);
            await Task.Delay(350);
            Check(widths.Count == 2 && ReferenceEquals(original, reader.LoadedImage(image)), State());

            viewer.RefreshRendering();
            await WaitFor(() => widths.Count == 3 && reader.LoadedImage(image)?.SizeInPixels.Width == widths[1], State);
            Check(widths[2] == widths[1], State());
        }
        finally
        {
            held.TrySetCanceled();
        }
    }

    private async Task ViewerImageShrinkExpand()
    {
        foreach (var (metadata, flexible, original) in new[]
                 {
                     (true, false, false), (false, false, false), (false, true, false), (true, true, false),
                     (false, true, true), (true, true, true),
                 })
        {
            var requests = new List<(int Width, int Height)>();
            var viewer = new MarkdownViewer
            {
                Width = flexible ? double.NaN : 200,
                Height = 230,
                Padding = new(0),
                Text = "![Photo](photo)",
                Configuration = new()
                {
                    GetImageMetadata = metadata ? _ => new(new Size(1600, 800)) : null,
                    MeasureImage = layout => layout.AvailableWidth >= 300 ? new(200, 100) : new(100, 50),
                    OpenImageAsync = async (request, token) =>
                    {
                        requests.Add((request.DesiredPixelWidth, request.DesiredPixelHeight));
                        if (request.DesiredPixelWidth == 0)
                        {
                            return ViewerPhoto();
                        }

                        var width = original ? 1600u : (uint)request.DesiredPixelWidth;
                        return await ViewerThumbnailAsync(width, width / 2, token);
                    },
                },
            };
            var column = new Grid { Width = 200, Children = { viewer } };
            this._window.Content = column;
            var reader = await WaitForReader(viewer);
            var image = ReaderPictures(reader).Single().Image;
            var scale = viewer.XamlRoot.RasterizationScale;
            int Pixels(int dips) => (int)Math.Ceiling(dips * scale);
            uint? Width() => reader.LoadedImage(image)?.SizeInPixels.Width;
            string State() => $"Metadata {metadata}, flexible {flexible}, original {original}, "
                              + $"requests {string.Join(", ", requests)}, pixels {Width()}.";
            await WaitFor(() => Width() == Pixels(100), State);
            if (!flexible)
            {
                viewer.Width = 80;
                await WaitFor(() => ReaderPictures(reader).Single().Size == new Size(80, 40), State);
                await Task.Delay(350);
                Check(requests.Count == 1, State());
                viewer.Width = 400;
            }

            column.Width = 400;
            await WaitFor(() => requests.Count >= 2, State);
            Check(requests[1] == (Pixels(200), Pixels(100)), State());
            await WaitFor(() => Width() == Pixels(200), State);
            if (flexible)
            {
                column.Width = 80;
                await WaitFor(() => ReaderPictures(reader).Single().Size == new Size(80, 40), State);
                await Task.Delay(350);
            }

            Check(requests.Count == 2, State());
            if (flexible)
            {
                // Start a new image clamped, then expand exactly to the host's target.
                viewer.Text = "![Next](next)";
                await WaitFor(() => requests.Count >= 3, State);
                Check(requests[2] == (Pixels(80), Pixels(40)), State());
                image = ReaderPictures(reader).Single().Image;
                await WaitFor(() => Width() == Pixels(80), State);
                Check(ReaderPictures(reader).Single().HostSize == new Size(100, 50), State());
                column.Width = 100;
                await WaitFor(() => requests.Count >= 4, State);
                Check(requests[3] == (Pixels(100), Pixels(50)), State());
                await WaitFor(() => Width() == Pixels(100), State);
                column.Width = 200;
                await WaitFor(() => reader.Layout?.Boxes[0].LayoutWidth == 200, State);
                await Task.Delay(350);
                Check(requests.Count == 4, State());
            }
        }
    }

    private async Task ViewerImageBadgeSizing()
    {
        var requests = new List<(int Width, int Height)>();
        var viewer = new MarkdownViewer
        {
            Height = 200,
            Padding = new(0),
            Text = "![Badge](badge)",
            Configuration = new()
            {
                MeasureImage = _ => new(160, 48),
                OpenImageAsync = async (request, token) =>
                {
                    requests.Add((request.DesiredPixelWidth, request.DesiredPixelHeight));
                    return await ViewerThumbnailAsync(160, 48, token);
                },
            },
        };
        var column = new Grid { Width = 400, Children = { viewer } };
        this._window.Content = column;
        var reader = await WaitForReader(viewer);
        var image = ReaderPictures(reader).Single().Image;
        string State() => $"Column {column.Width}, requests {string.Join(", ", requests)}.";
        await WaitFor(() => reader.LoadedImage(image) is not null, State);
        var original = reader.LoadedImage(image);
        var scale = viewer.XamlRoot.RasterizationScale;
        Check(requests.Single() == ((int)Math.Ceiling(160 * scale), (int)Math.Ceiling(48 * scale)), State());
        // The returned thumbnail, the host size and the pending placeholder coincide at 160 DIPs.
        foreach (var width in new[] { 160, 120, 400 })
        {
            column.Width = width;
            await WaitFor(() => reader.Layout?.Boxes[0].LayoutWidth == width, State);
            await Task.Delay(350);
            Check(requests.Count == 1 && ReferenceEquals(original, reader.LoadedImage(image)), State());
        }
    }

    private async Task ViewerImageThumbnailBounds()
    {
        foreach (var metadata in new[] { true, false })
        {
            var calls = new List<string>();
            var viewer = new MarkdownViewer
            {
                Width = 150,
                Height = 300,
                Padding = new(0),
                Text = "See ![Square](inline)\n\n| Badge |\n| --- |\n| ![Square](cell) |\n\nSee ![Wide](wide)",
                Configuration = new()
                {
                    GetImageMetadata = metadata ? image => new(new Size(1600, image.Url == "wide" ? 160 : 1600)) : null,
                    OpenImageAsync = async (request, token) =>
                    {
                        calls.Add(request.Address);
                        var ratio = request.Address == "wide" ? 10u : 1u;
                        var width = (uint)Math.Min(request.DesiredPixelWidth, request.DesiredPixelHeight * ratio);
                        return await ViewerThumbnailAsync(width, width / ratio, token);
                    },
                },
            };
            this._window.Content = viewer;
            var reader = await WaitForReader(viewer);
            string State() => $"Metadata {metadata}, requests {string.Join(", ", calls)}.";
            await WaitFor(() => viewer.GetImageLoadStates().Values.Count(s => s == MarkdownImageLoadState.Ready) == 3, State);
            var pictures = ReaderPictures(reader);
            var inline = reader.LoadedImage(pictures[0].Image);
            var cell = reader.LoadedImage(pictures[1].Image);
            var target = Math.Ceiling(200 * viewer.XamlRoot.RasterizationScale);
            viewer.Width = 200;
            await WaitFor(() => reader.LoadedImage(pictures[2].Image)?.SizeInPixels.Width == target, State);
            await Task.Delay(350);
            Check(calls.Count == 4 && calls[^1] == "wide"
                  && ReferenceEquals(inline, reader.LoadedImage(pictures[0].Image))
                  && ReferenceEquals(cell, reader.LoadedImage(pictures[1].Image)), State());
        }
    }

    private async Task ViewerImageStretchedThumbnail()
    {
        await this.ViewerImageCappedThumbnail();
        await this.ViewerImagePercentageThumbnail();
        foreach (var custom in new[] { false, true })
        {
            var requests = new List<(string Address, int Width, int Height)>();
            var viewer = new MarkdownViewer
            {
                Width = 320,
                Height = 300,
                Padding = new(0),
                Text = custom ? "![Wide](wide)\n\n![Tall](tall)"
                    : "<img src='wide' width='200' height='20'>\n\n<img src='tall' width='20' height='200'>",
                Configuration = new()
                {
                    GetImageMetadata = image => image.Url == "wide" ? new(new Size(1600, 1600)) : null,
                    MeasureImage = custom ? layout => layout.Image.Url == "wide" ? new(200, 20) : new(20, 200) : null,
                    OpenImageAsync = async (request, token) =>
                    {
                        requests.Add((request.Address, request.DesiredPixelWidth, request.DesiredPixelHeight));
                        // The server fits a square original inside both requested dimensions.
                        var side = (uint)Math.Min(request.DesiredPixelWidth, request.DesiredPixelHeight);
                        if (custom && request.DesiredPixelWidth < request.DesiredPixelHeight)
                        {
                            side--; // Allow one pixel of server rounding.
                        }

                        return await ViewerThumbnailAsync(side, side, token);
                    },
                },
            };
            this._window.Content = viewer;
            var reader = await WaitForReader(viewer);
            var pictures = ReaderPictures(reader);
            var pixels = (int)Math.Ceiling(200 * viewer.XamlRoot.RasterizationScale);
            string State() => $"Custom {custom}, requests {string.Join(", ", requests)}, expected {pixels} square.";
            await WaitFor(() => pictures.All(p => reader.LoadedImage(p.Image)?.SizeInPixels.Width == pixels), State);
            await Task.Delay(350);
            Check(ReaderPictures(reader) is [{ Size.Width: 200, Size.Height: 20 }, { Size.Width: 20, Size.Height: 200 }]
                  && requests.Count == 3 && requests.Contains(("wide", pixels, pixels))
                  && requests.Count(r => r.Address == "tall") == 2 && requests[^1] == ("tall", pixels, pixels), State());
        }
    }

    private async Task ViewerImagePercentageThumbnail()
    {
        foreach (var metadata in new[] { true, false })
        {
            var requests = new List<(int Width, int Height)>();
            var viewer = new MarkdownViewer
            {
                Height = 100,
                Padding = new(0),
                Text = "<img src='wide' width='50%' height='20'>",
                Configuration = new()
                {
                    GetImageMetadata = metadata ? _ => new(new Size(1600, 1600)) : null,
                    OpenImageAsync = async (request, token) =>
                    {
                        var width = request.DesiredPixelWidth;
                        var height = request.DesiredPixelHeight;
                        requests.Add((width, height));
                        var side = (uint)Math.Min(width > 0 ? width : 1600, height > 0 ? height : 1600);
                        return await ViewerThumbnailAsync(side, side, token);
                    },
                },
            };
            var column = new Grid { Width = 320, Children = { viewer } };
            this._window.Content = column;
            var reader = await WaitForReader(viewer);
            var image = ReaderPictures(reader).Single().Image;
            int Pixels(int dips) => (int)Math.Ceiling(dips * viewer.XamlRoot.RasterizationScale);
            string State() => $"Metadata {metadata}, column {column.Width}, requests {string.Join(", ", requests)}.";
            await WaitFor(() => reader.LoadedImage(image)?.SizeInPixels.Width == Pixels(160), State);
            Check(requests[0] == (Pixels(160), Pixels(metadata ? 160 : 20)) && requests[^1] == (Pixels(160), Pixels(160)), State());
            column.Width = 480;
            await WaitFor(() => reader.LoadedImage(image)?.SizeInPixels.Width == Pixels(240), State);
            await Task.Delay(350);
            Check(ReaderPictures(reader) is [{ Size.Width: 240, Size.Height: 20 }]
                  && requests.Count == (metadata ? 2 : 3) && requests[^1] == (Pixels(240), Pixels(240)), State());
        }
    }

    private async Task ViewerImageCappedThumbnail()
    {
        var requests = new List<(int Width, int Height)>();
        var viewer = new MarkdownViewer
        {
            Width = 400,
            Height = 320,
            Padding = new(0),
            Text = "![Cover](cover)",
            Configuration = new()
            {
                MeasureImage = layout => layout.AvailableWidth < 420 ? new(320, 260) : new(360, 260),
                OpenImageAsync = async (request, token) =>
                {
                    requests.Add((request.DesiredPixelWidth, request.DesiredPixelHeight));
                    if (requests.Count == 1)
                    {
                        return ImageLogo();
                    }

                    var side = (uint)Math.Min(request.DesiredPixelWidth, request.DesiredPixelHeight);
                    return await ViewerThumbnailAsync(side, side, token);
                },
            },
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        var image = ReaderPictures(reader).Single().Image;
        int Pixels(int dips) => (int)Math.Ceiling(dips * viewer.XamlRoot.RasterizationScale);
        string State() => $"Width {viewer.Width}, requests {string.Join(", ", requests)}.";
        await WaitFor(() => reader.LoadedImage(image) is not null, State);
        await Task.Delay(350);
        Check(requests.Count == 1 && requests[0] == (Pixels(320), Pixels(260)), State());
        viewer.Width = 460;
        await WaitFor(() => reader.LoadedImage(image)?.SizeInPixels.Width == Pixels(360), State);
        await Task.Delay(350);
        Check(requests.Count == 2 && requests[1] == (Pixels(360), Pixels(360)), State());
    }

    private async Task ViewerImageFixedHeight()
    {
        foreach (var metadata in new[] { true, false })
        {
            var calls = new List<string>();
            var viewer = new MarkdownViewer
            {
                Width = 56,
                Height = 46,
                Padding = new(0),
                Text = "<img src='thumb' height='80'>\n\n![Other](other)",
                Configuration = new()
                {
                    ViewerImageLoading = new() { MaxConcurrentLoads = 1 },
                    GetImageMetadata = metadata ? _ => new(new Size(1600, 1600)) : null,
                    OpenImageAsync = async (request, token) =>
                    {
                        calls.Add(request.Address);
                        var side = request.Address == "thumb" ? (uint)Math.Min(request.DesiredPixelWidth, request.DesiredPixelHeight) : 64u;
                        return await ViewerThumbnailAsync(side, side, token);
                    },
                },
            };
            this._window.Content = viewer;
            var reader = await WaitForReader(viewer);
            var image = ReaderPictures(reader)[0].Image;
            var scale = viewer.XamlRoot.RasterizationScale;
            uint? Width() => reader.LoadedImage(image)?.SizeInPixels.Width;
            string State() => $"Metadata {metadata}, requests {string.Join(", ", calls)}, pixels {Width()}.";
            await WaitFor(() => Width() == Math.Ceiling(56 * scale), State);
            viewer.Width = 160;
            await WaitFor(() => Width() == Math.Ceiling(80 * scale), State);
            var bitmap = reader.LoadedImage(image);
            viewer.Width = 280;
            await WaitFor(() => reader.Layout?.Boxes[0].LayoutWidth == 280, State);
            await Task.Delay(350);
            viewer.Height = 300;
            await WaitFor(() => viewer.GetImageLoadStates().Values.Count(s => s == MarkdownImageLoadState.Ready) == 2, State);
            Check(calls is ["thumb", "thumb", "other"] && ReferenceEquals(bitmap, reader.LoadedImage(image)), State());
        }
    }

    private async Task ViewerImageSharedSizing()
    {
        const string standalone = "![Same](p)";
        const string inline = "Also ![Same](p)";
        foreach (var (first, standaloneWidth) in new[] { (standalone, 100d), (inline, 100d), (standalone, 100.5) })
        {
            var requests = new List<(int Width, int Height)>();
            var viewer = new MarkdownViewer
            {
                Width = 400,
                Height = 280,
                Padding = new(0),
                Text = first + "\n\n" + (first == standalone ? inline : standalone),
                Configuration = new()
                {
                    MeasureImage = layout => layout.Placement == MarkdownImagePlacement.Standalone
                        ? new(standaloneWidth, standaloneWidth / 2)
                        : new(68, 34),
                    OpenImageAsync = async (request, token) =>
                    {
                        requests.Add((request.DesiredPixelWidth, request.DesiredPixelHeight));
                        var width = requests.Count == 1 ? 100u : (uint)request.DesiredPixelWidth;
                        return await ViewerThumbnailAsync(width, width / 2, token);
                    },
                },
            };
            this._window.Content = viewer;
            var reader = await WaitForReader(viewer);
            var image = ReaderPictures(reader)[0].Image;
            int Pixels(double value) => (int)Math.Ceiling(value * viewer.XamlRoot.RasterizationScale);
            string State() => $"First {first}, width {standaloneWidth}, requests {string.Join(", ", requests)}.";
            await WaitFor(() => reader.LoadedImage(image) is not null && ReaderPictures(reader).Length == 2, State);
            await Task.Delay(350);
            Check(requests.Count == 1 && requests[0] == (Pixels(standaloneWidth), Pixels(standaloneWidth / 2)), State());
            viewer.Width = 460;
            await WaitFor(() => reader.Layout?.Boxes[0].LayoutWidth == 460, State);
            await Task.Delay(350);
            Check(requests.Count == 1, State());
            viewer.Configuration.MeasureImage = _ => new(160, 80);
            await WaitFor(() => reader.LoadedImage(image)?.SizeInPixels.Width == Pixels(160), State);
            Check(requests.Count == 2 && requests[1] == (Pixels(160), Pixels(80)), State());
        }
    }

    private async Task ViewerImageSmallerUpgrade()
    {
        var widths = new List<int>();
        var viewer = new MarkdownViewer
        {
            Width = 400,
            Height = 240,
            Padding = new(0),
            MaxContentWidth = 160,
            Text = "![Photo](photo)",
            Configuration = new()
            {
                GetImageMetadata = _ => new(new Size(2000, 1000)),
                OpenImageAsync = async (request, token) =>
                {
                    widths.Add(request.DesiredPixelWidth);
                    var width = widths.Count is 2 or 3 ? 80u : (uint)request.DesiredPixelWidth;
                    return await ViewerThumbnailAsync(width, width / 2, token);
                },
            },
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        var image = ReaderPictures(reader).Single().Image;
        string State() => $"Requests {string.Join(", ", widths)}, decoded {reader.LoadedImage(image)?.SizeInPixels.Width}.";
        await WaitFor(() => reader.LoadedImage(image) is not null, State);
        var first = reader.LoadedImage(image);
        viewer.MaxContentWidth = 280;
        await WaitFor(() => widths.Count >= 2 && viewer.GetImageLoadStates()[image] == MarkdownImageLoadState.Ready, State);
        viewer.MaxContentWidth = 200;
        await WaitFor(() => ReaderPictures(reader) is [{ Size.Width: 200 }], State);
        await Task.Delay(50);
        viewer.MaxContentWidth = 280;
        await WaitFor(() => ReaderPictures(reader) is [{ Size.Width: 280 }], State);
        await Task.Delay(350);
        Check(widths.Count == 2 && ReferenceEquals(first, reader.LoadedImage(image)), State());
        viewer.MaxContentWidth = 320;
        await WaitFor(() => widths.Count == 3 && viewer.GetImageLoadStates()[image] == MarkdownImageLoadState.Ready, State);
        Check(widths[2] > widths[1] && ReferenceEquals(first, reader.LoadedImage(image)), State());
        viewer.RefreshRendering();
        await WaitFor(() => widths.Count == 4 && reader.LoadedImage(image)?.SizeInPixels.Width == widths[2], State);
    }

    private async Task ViewerImageVectorUpgrade()
    {
        foreach (var custom in new[] { false, true })
        {
            var calls = 0;
            var viewer = new MarkdownViewer
            {
                Width = 120,
                Height = 210,
                Padding = new(0),
                Text = "![Preview](preview.svg)",
                Configuration = new()
                {
                    GetImageMetadata = _ => new(new Size(1200, 400)),
                    MeasureImage = custom ? layout => layout.DefaultSize : null,
                    OpenImageAsync = (_, _) =>
                    {
                        calls++;
                        return Task.FromResult<Stream?>(SmallVector());
                    },
                },
            };
            this._window.Content = viewer;
            var reader = await WaitForReader(viewer);
            var image = ReaderPictures(reader).Single().Image;
            var scale = viewer.XamlRoot.RasterizationScale;
            uint? Width() => reader.LoadedImage(image)?.SizeInPixels.Width;
            string State() => $"Custom {custom}, scale {scale}, decoded {Width()}, provider requests {calls}.";
            await WaitFor(() => Width() == Math.Ceiling(120 * scale), State);
            viewer.Width = 360;
            await WaitFor(() => Width() >= Math.Ceiling(360 * scale), State);
            var wide = reader.LoadedImage(image);
            viewer.Width = 120;
            await Task.Delay(350);
            Check(calls == 1 && ReferenceEquals(wide, reader.LoadedImage(image)), State());
        }
    }

    private async Task ViewerImageSharedVectorFailure()
    {
        static void CheckTarget((Size Target, int Width, int Height) render, double scale, string state)
        {
            var width = Math.Ceiling(144 * scale);
            var height = Math.Ceiling(48 * scale);
            Check(render.Target == new Size(width / scale, height / scale)
                  && render.Width >= width && render.Height >= height, state);
        }

        // Independently rounded bounds can require a wider proportional raster.
        const double fractional = 1.4;
        var probe = new FailingUpgradeRenderer();
        using var source = SmallVector();
        var options = new MarkdownSvgRenderOptions { RasterizationScale = fractional, Measure = _ => new(202 / fractional, 68 / fractional) };
        var raster = await probe.RenderAsync(source, options, default);
        CheckTarget(probe.Renders.Single(), fractional, $"Fractional render {probe.Renders.Single()}.");
        Check(raster.PixelSize.Width > 202, "The proportional SVG must cover the rounded height.");

        const string standalone = "![Same](a.svg)";
        const string inline = "See ![Same](a.svg)";
        foreach (var first in new[] { inline, standalone })
        {
            var renderer = new FailingUpgradeRenderer();
            var viewer = new MarkdownViewer
            {
                Width = 180,
                Height = 250,
                Padding = new(0),
                Text = first + "\n\n" + (first == inline ? standalone : inline),
                Configuration = new()
                {
                    SvgRenderer = renderer,
                    MeasureImage = layout => layout.AvailableWidth < 300 ? new(48, 16)
                        : layout.Placement == MarkdownImagePlacement.Inline ? new(96, 32) : new(144, 48),
                    OpenImageAsync = (_, _) => Task.FromResult<Stream?>(SmallVector()),
                },
            };
            this._window.Content = viewer;
            var reader = await WaitForReader(viewer);
            var image = ReaderPictures(reader)[0].Image;
            string State() => $"First {first}, renders {string.Join(", ", renderer.Renders)}.";
            await WaitFor(() => reader.LoadedImage(image) is not null, State);
            var original = reader.LoadedImage(image);
            viewer.Width = 400;
            await WaitFor(() => renderer.Renders.Count >= 2, State);
            await Task.Delay(650);
            Check(renderer.Renders.Count == 2 && ReferenceEquals(original, reader.LoadedImage(image)), State());
            var upgrade = renderer.Renders[1];
            CheckTarget(upgrade, viewer.XamlRoot.RasterizationScale, State());
            renderer.AllowUpgrade = true;
            viewer.RefreshRendering();
            await WaitFor(() => reader.LoadedImage(image)?.SizeInPixels is { } pixels
                                && pixels.Width == upgrade.Width && pixels.Height == upgrade.Height, State);
            Check(renderer.Renders.Count == 3 && renderer.Renders[2] == upgrade, State());
        }
    }

    private sealed class FailingUpgradeRenderer : IMarkdownSvgRenderer
    {
        internal List<(Size Target, int Width, int Height)> Renders { get; } = [];
        internal bool AllowUpgrade { get; set; }

        public Task<MarkdownSvgRaster> RenderAsync(Stream source, MarkdownSvgRenderOptions options, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var size = new Size(48, 16);
            var pixels = options.GetPixelSize(size);
            this.Renders.Add((options.Measure?.Invoke(size) ?? size, pixels.Width, pixels.Height));
            if (this.Renders.Count > 1 && !this.AllowUpgrade)
            {
                throw new IOException("Cannot render a larger image.");
            }

            return Task.FromResult(new MarkdownSvgRaster(size, pixels, new byte[pixels.Width * pixels.Height * 4]));
        }
    }

    private async Task EditorImageVectorMetadata()
    {
        foreach (var vector in new[] { true, false })
        {
            var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var calls = 0;
            var editor = new MarkdownEditor
            {
                Width = 360,
                Height = 280,
                Padding = new(0),
                Text = "![Preview](preview)\n\nCaption",
                UseImageMetadataForLayout = true,
                Configuration = new()
                {
                    GetImageMetadata = _ => new(new Size(100, 200)),
                    OpenImageAsync = async (_, token) =>
                    {
                        calls++;
                        await pending.Task.WaitAsync(token);
                        return vector ? SmallVector() : await ViewerThumbnailAsync(48, 16, token);
                    },
                },
            };
            this._window.Content = editor;
            try
            {
                editor.Session.Select(0, 1);
                string State() => $"Vector {vector}, bounds {editor.SelectedImageBounds()}, requests {calls}.";
                await WaitFor(() => calls == 1 && editor.SelectedImageBounds() is { Width: 100, Height: 200 }, State);
                pending.SetResult();
                await WaitFor(() => editor.SelectedImageBounds() is { Width: 48, Height: 16 }, State);
                editor.UseImageMetadataForLayout = false;
                await WaitFor(() => editor.SelectedImageBounds() is { Width: 48, Height: 16 }, State);
                Check(calls == 1 && !editor.Undo(), State());
            }
            finally
            {
                pending.TrySetCanceled();
            }
        }
    }

    private async Task ViewerImageZeroArea()
    {
        var calls = new List<string>();
        var viewer = new MarkdownViewer
        {
            Width = 320,
            Height = 300,
            Padding = new(0),
            Text = "Top\n\n<img src='zero' width='0' height='0'>\n\n![Hidden](hidden)\n\n![Visible](visible)",
            Configuration = new()
            {
                GetImageMetadata = _ => new(canPreload: false),
                MeasureImage = layout => layout.Image.Url == "hidden" ? new(0, 0) : layout.DefaultSize,
                OpenImageAsync = (request, _) =>
                {
                    calls.Add(request.Address);
                    return Task.FromResult<Stream?>(ImageLogo());
                },
            },
        };
        this._window.Content = viewer;
        await WaitForReader(viewer);
        string State() => $"Requests {string.Join(", ", calls)}, states {string.Join(", ", viewer.GetImageLoadStates().Values)}.";
        await WaitFor(() => viewer.GetImageLoadStates().Values.Contains(MarkdownImageLoadState.Ready), State);
        Check(calls is ["visible"] && viewer.GetImageLoadStates().Count == 1, State());
        viewer.Configuration.MeasureImage = null;
        await WaitFor(() => viewer.GetImageLoadStates().Values.Count(s => s == MarkdownImageLoadState.Ready) == 2, State);
        Check(calls is ["visible", "hidden"], State());
    }

    private async Task ViewerImageVirtualizedZeroArea()
    {
        var requests = new List<MarkdownImageRequest>();
        var refreshed = false;
        var svgRefreshed = false;
        var viewer = new MarkdownViewer
        {
            Height = 180,
            Padding = new(0),
            ViewportRenderingThreshold = 1,
            IsImagePreloadingEnabled = true,
            ImagePreloadDistance = 6.5,
            Text = string.Concat(Enumerable.Repeat("Along the trail.\n\n", 24))
                   + "![Hidden](hidden)\n\n![Same](same)\n\nAlso ![Same](same)\n\n![Original](original)",
        };
        viewer.Configuration = new()
        {
            MeasureImage = layout =>
            {
                if (layout.Image.Url == "hidden")
                {
                    if (!refreshed)
                    {
                        refreshed = true;
                        viewer.RefreshRendering();
                    }

                    return new(0, 0);
                }

                if (layout.Image.Url == "same.svg" && layout.IntrinsicSize is { Width: 48, Height: 16 } && !svgRefreshed)
                {
                    svgRefreshed = true;
                    viewer.RefreshRendering();
                }

                return layout.Image.Label != "Same" ? layout.DefaultSize
                    : layout.Placement == MarkdownImagePlacement.Standalone ? new(0, 800) : new(40, 40);
            },
            OpenImageAsync = (request, _) =>
            {
                requests.Add(request);
                return Task.FromResult<Stream?>(request.Address == "same.svg" ? SmallVector() : ImageLogo());
            },
        };
        this._window.Content = new Grid { Width = 340, Children = { viewer } };
        var reader = await WaitForReader(viewer);
        string State() => $"Refreshed {refreshed}, requests {string.Join(", ", requests)}.";
        await WaitFor(() => viewer.GetImageLoadStates().Values.Count(s => s == MarkdownImageLoadState.Ready) == 2, State);
        var pixels = Math.Ceiling(40 * viewer.XamlRoot.RasterizationScale);
        Check(refreshed && reader.Layout!.Boxes.TakeLast(4).All(box => box.RealizedPictures is null)
              && requests.Count == 2 && requests.All(r => r.IsPreload)
              && requests.Any(r => r.Address == "same" && r.DesiredPixelWidth == pixels && r.DesiredPixelHeight == pixels)
              && requests.Any(r => r is { Address: "original", DesiredPixelWidth: 0, DesiredPixelHeight: 0 }), State());

        viewer.Text = viewer.Text.Replace("](same)", "](same.svg)", StringComparison.Ordinal);
        await WaitFor(() => viewer.GetImageLoadStates().Any(pair =>
            pair.Key.Url == "same.svg" && pair.Value == MarkdownImageLoadState.Ready), State);
        var svg = requests.Single(request => request.Address == "same.svg");
        var bitmap = reader.LoadedImage(svg.Image)!.SizeInPixels;
        var options = new MarkdownSvgRenderOptions { RasterizationScale = viewer.XamlRoot.RasterizationScale, Measure = _ => new(40, 40) };
        var expected = options.GetPixelSize(new(48, 16));
        Check(svgRefreshed && svg.IsPreload && bitmap.Width == expected.Width && bitmap.Height == expected.Height
              && reader.Layout!.Boxes.TakeLast(4).All(box => box.RealizedPictures is null),
            $"Shared SVG decoded at {bitmap.Width}x{bitmap.Height}, expected {expected.Width}x{expected.Height}. {State()}");

        viewer.Configuration.MeasureImage = null;
        await WaitFor(() => requests.Any(r => r is { Address: "hidden", IsPreload: true }), State);
    }

    private async Task ViewerLinkImagePartialClip()
    {
        var calls = new List<string>();
        var viewer = new MarkdownViewer
        {
            Width = 300,
            Height = 240,
            Padding = new(0),
            Text = "Top\n\nParagraph\n\nAnother\n\n[Bottom](link:bottom)",
            Configuration = new()
            {
                LinkIcons = new Dictionary<string, MarkdownLinkIcon> { ["link:"] = MarkdownLinkIcon.FromImage("link-art:one.svg") },
                OpenImageAsync = (request, _) =>
                {
                    calls.Add(request.Address);
                    return Task.FromResult<Stream?>(SmallVector());
                },
            },
        };
        var page = new ScrollViewer
        {
            Width = 350,
            Height = 200,
            Content = new StackPanel { Children = { new Border { Height = 950 }, viewer, new Border { Height = 400 } } },
        };
        this._window.Content = page;
        var reader = await WaitForReader(viewer);
        string State() => $"Offset {page.VerticalOffset}, link top {reader.Layout!.Boxes[^1].Bounds.Top}, requests {calls.Count}.";
        page.ChangeView(null, 790, null, true);
        await WaitFor(() => page.VerticalOffset >= 789 && reader.Layout!.Boxes[^1].Bounds.Top > 41, State);
        await Task.Delay(250);
        Check(calls.Count == 0, State());
        page.ChangeView(null, 950, null, true);
        await WaitFor(() => calls.Count == 1, State);
        Check(calls is ["link-art:one.svg"], State());
    }
}
