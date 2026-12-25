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

    private async Task ViewerImageShrinkExpand()
    {
        foreach (var metadata in new[] { true, false })
        {
            var requests = new List<(int Width, int Height)>();
            var viewer = new MarkdownViewer
            {
                Width = 200,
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
                        var width = (uint)request.DesiredPixelWidth;
                        return await ViewerThumbnailAsync(width, width / 2, token);
                    },
                },
            };
            this._window.Content = viewer;
            var reader = await WaitForReader(viewer);
            var image = ReaderPictures(reader).Single().Image;
            var scale = viewer.XamlRoot.RasterizationScale;
            uint? Width() => reader.LoadedImage(image)?.SizeInPixels.Width;
            string State() => $"Metadata {metadata}, requests {string.Join(", ", requests)}, pixels {Width()}.";
            await WaitFor(() => Width() == Math.Ceiling(100 * scale), State);
            viewer.Width = 80;
            await WaitFor(() => ReaderPictures(reader).Single().Size == new Size(80, 40), State);
            await Task.Delay(350);
            Check(requests.Count == 1, State());
            viewer.Width = 400;
            await WaitFor(() => Width() == Math.Ceiling(200 * scale), State);
            Check(requests.Count == 2, State());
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
