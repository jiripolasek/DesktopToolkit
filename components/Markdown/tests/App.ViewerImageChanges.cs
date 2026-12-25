// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task ViewerImageCollapse()
    {
        foreach (var hideParent in new[] { false, true })
        {
            var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var requests = new List<(string Address, CancellationToken Token)>();
            var viewer = new MarkdownViewer
            {
                Width = 400,
                Height = 260,
                Text = "![A](a)\n\n![B](b)",
                Configuration = new()
                {
                    ViewerImageLoading = new() { MaxConcurrentLoads = 1, OffscreenBitmapLimitInBytes = 0 },
                    MeasureImage = _ => new(220, 90),
                    OpenImageAsync = async (request, token) =>
                    {
                        requests.Add((request.Address, token));
                        await pending.Task.WaitAsync(token);
                        return ImageLogo();
                    },
                },
            };
            var parent = new Grid { Children = { viewer } };
            this._window.Content = parent;
            UIElement target = hideParent ? parent : viewer;
            try
            {
                await WaitForReader(viewer);
                string State() => $"Hide parent {hideParent}, requests {string.Join(", ", requests.Select(r => r.Address))}, "
                                  + $"states {string.Join(", ", viewer.GetImageLoadStates().Values)}.";
                await WaitFor(() => requests.Count == 1 && viewer.GetImageLoadStates().Values.Contains(MarkdownImageLoadState.Queued), State);
                target.Visibility = Visibility.Collapsed;
                await WaitFor(() => requests[0].Token.IsCancellationRequested && !viewer.GetImageLoadStates().Values.Contains(MarkdownImageLoadState.Queued), State);
                pending.SetResult();
                await Task.Delay(150);
                Check(requests.Count == 1, State());
                target.Visibility = Visibility.Visible;
                await WaitFor(() => viewer.GetImageLoadStates().Values.Count(s => s == MarkdownImageLoadState.Ready) == 2, State);
                Check(requests is [("a", _), ("a", _), ("b", _)], State());
            }
            finally
            {
                pending.TrySetCanceled();
            }
        }
    }

    private async Task ViewerImageHorizontalClip()
    {
        foreach (var bounded in new[] { false, true })
        {
            var requests = new List<(string Address, bool Preload)>();
            var viewer = new MarkdownViewer
            {
                Width = 560,
                Height = bounded ? 125 : double.NaN,
                Padding = new(0),
                Text = "![Left](a) ![Right](b)",
                IsImagePreloadingEnabled = true,
                Configuration = new()
                {
                    MeasureImage = _ => new(220, 80),
                    GetImageMetadata = _ => new(canPreload: false),
                    OpenImageAsync = (request, _) =>
                    {
                        requests.Add((request.Address, request.IsPreload));
                        return Task.FromResult<Stream?>(ImageLogo());
                    },
                },
            };
            var page = new ScrollViewer
            {
                Width = 180,
                Height = 200,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollMode = ScrollMode.Enabled,
                Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { new Border { Width = 900 }, viewer } },
            };
            this._window.Content = page;
            await WaitForReader(viewer);
            string State() => $"Bounded {bounded}, offset {page.HorizontalOffset}, requests {string.Join(", ", requests)}.";
            await Task.Delay(150);
            Check(requests.Count == 0, State());
            page.ChangeView(900, null, null, true);
            await WaitFor(() => viewer.GetImageLoadStates().Values.Contains(MarkdownImageLoadState.Ready), State);
            Check(requests is [("a", false)], State());
            page.ChangeView(1150, null, null, true);
            await WaitFor(() => viewer.GetImageLoadStates().Values.Count(s => s == MarkdownImageLoadState.Ready) == 2, State);
            Check(requests is [("a", false), ("b", false)], State());
        }
    }

    private async Task ViewerImageInflightResize()
    {
        foreach (var metadata in new[] { false, true })
        {
            var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var widths = new List<int>();
            var viewer = new MarkdownViewer
            {
                Width = 640,
                Height = 320,
                Padding = new(0),
                MaxContentWidth = 480,
                Text = "![Photo](photo)",
                Configuration = new()
                {
                    GetImageMetadata = metadata ? _ => new(new Size(3840, 1920)) : null,
                    OpenImageAsync = async (request, token) =>
                    {
                        widths.Add(request.DesiredPixelWidth);
                        await pending.Task.WaitAsync(token);
                        var width = (uint)request.DesiredPixelWidth;
                        return await ViewerThumbnailAsync(width, width / 2, token);
                    },
                },
            };
            this._window.Content = viewer;
            try
            {
                var reader = await WaitForReader(viewer);
                var image = ReaderPictures(reader).Single().Image;
                var scale = viewer.XamlRoot.RasterizationScale;
                uint? Decoded() => reader.LoadedImage(image)?.SizeInPixels.Width;
                string State() => $"Metadata {metadata}, requests {string.Join(", ", widths)}, decoded {Decoded()}, scale {scale}.";
                await WaitFor(() => widths.Count == 1, State);
                viewer.MaxContentWidth = 64;
                await WaitFor(() => ReaderPictures(reader).FirstOrDefault()?.Size.Width == 64, State);
                pending.SetResult();
                await WaitFor(() => Decoded() == Math.Round(64 * scale), State);
                viewer.MaxContentWidth = 400;
                await WaitFor(() => Decoded() >= Math.Round(400 * scale), State);
                await Task.Delay(300);
                Check(widths.Count == 2 && widths[0] == Math.Ceiling(480 * scale) && widths[1] == Math.Ceiling(400 * scale), State());
            }
            finally
            {
                pending.TrySetCanceled();
            }
        }
    }

    private async Task ViewerImageResponsiveSize()
    {
        var requests = new List<(int Width, int Height)>();
        var viewer = new MarkdownViewer
        {
            Width = 160,
            Height = 200,
            Padding = new(0),
            Text = "![Photo](photo)",
            Configuration = new()
            {
                MeasureImage = layout => layout.AvailableWidth < 300 ? new(80, 40) : layout.DefaultSize,
                OpenImageAsync = async (request, token) =>
                {
                    requests.Add((request.DesiredPixelWidth, request.DesiredPixelHeight));
                    var width = request.DesiredPixelHeight > 0 ? 80u : (uint)request.DesiredPixelWidth;
                    return await ViewerThumbnailAsync(width, width / 2, token);
                },
            },
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        var image = ReaderPictures(reader).Single().Image;
        string State() => $"Requests {string.Join(", ", requests)}, pixels {reader.LoadedImage(image)?.SizeInPixels.Width}.";
        await WaitFor(() => reader.LoadedImage(image)?.SizeInPixels.Width == 80, State);
        viewer.Width = 240;
        await WaitFor(() => reader.Layout?.Boxes[0].LayoutWidth == 240, State);
        await Task.Delay(350);
        Check(requests.Count == 1, State());

        var target = (int)Math.Ceiling(360 * viewer.XamlRoot.RasterizationScale);
        viewer.Width = 360;
        await WaitFor(() => reader.LoadedImage(image)?.SizeInPixels.Width == target, State);
        Check(requests.Count == 2 && requests[1] == (target, 0), State());
    }

    private async Task ViewerImageSvgMetadata()
    {
        var original = new Size(1200, 400);
        var pending = new TaskCompletionSource<Stream?>(TaskCreationOptions.RunContinuationsAsynchronously);
        Size? intrinsic = null;
        var viewer = new MarkdownViewer
        {
            Width = 320,
            Padding = new(0),
            VerticalAlignment = VerticalAlignment.Top,
            Text = "![Preview](preview.svg)",
            Configuration = new()
            {
                GetImageMetadata = _ => new(original),
                MeasureImage = layout =>
                {
                    intrinsic = layout.IntrinsicSize;
                    return layout.DefaultSize;
                },
                OpenImageAsync = (_, token) => pending.Task.WaitAsync(token),
            },
        };
        this._window.Content = new Grid { Children = { viewer } };
        try
        {
            var reader = await WaitForReader(viewer);
            var picture = ReaderPictures(reader).Single();
            var size = picture.Size;
            string State() => $"Intrinsic {intrinsic}, reserved {size}, actual {ReaderPictures(reader).FirstOrDefault()?.Size}, "
                              + $"decoded {reader.LoadedImage(picture.Image)?.SizeInPixels.Width}.";
            Check(size.Width == 320 && intrinsic == original, State());
            pending.SetResult(new MemoryStream("<svg xmlns='http://www.w3.org/2000/svg' width='48' height='16'><rect width='48' height='16'/></svg>"u8.ToArray()));
            await WaitFor(() => reader.LoadedImage(picture.Image) is not null, State);
            await WaitFor(() => ReaderPictures(reader).FirstOrDefault()?.Size == size && intrinsic == original
                                && reader.LoadedImage(picture.Image)?.SizeInPixels.Width >= 320, State);
        }
        finally
        {
            pending.TrySetCanceled();
        }
    }

    private async Task ViewerImageDocumentChange()
    {
        foreach (var loading in new[] { false, true })
        {
            var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var viewer = new MarkdownViewer
            {
                Width = 400,
                Height = 260,
                Text = "![A](a)\n\n![B](b)",
                Configuration = new()
                {
                    ViewerImageLoading = new() { MaxConcurrentLoads = 1 },
                    MeasureImage = _ => new(220, 90),
                    OpenImageAsync = async (_, token) =>
                    {
                        if (loading)
                        {
                            await pending.Task.WaitAsync(token);
                        }

                        return ImageLogo();
                    },
                },
            };
            this._window.Content = viewer;
            try
            {
                await WaitForReader(viewer);
                var notifications = new List<int>();
                string State() => $"Loading {loading}, states {string.Join(", ", viewer.GetImageLoadStates().Values)}, "
                                  + $"counts after removal {string.Join(", ", notifications)}.";
                await WaitFor(() => loading ? viewer.GetImageLoadStates().Values.Contains(MarkdownImageLoadState.Queued)
                    : viewer.GetImageLoadStates().Values.Count(s => s == MarkdownImageLoadState.Ready) == 2, State);
                viewer.ImageLoadStatesChanged += (_, _) => notifications.Add(viewer.GetImageLoadStates().Count);
                viewer.Text = "Empty";
                var immediate = viewer.GetImageLoadStates().Count;
                await WaitFor(() => notifications.Contains(0), State);
                Check(immediate == 0 && notifications.All(count => count == 0), $"Immediate count {immediate}. {State()}");
            }
            finally
            {
                pending.TrySetCanceled();
            }
        }
    }
}
