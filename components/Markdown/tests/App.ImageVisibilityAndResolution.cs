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
                    var width = widths.Count == 2 ? 80u : (uint)request.DesiredPixelWidth;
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
        viewer.RefreshRendering();
        await WaitFor(() => widths.Count == 3 && reader.LoadedImage(image)?.SizeInPixels.Width == widths[2], State);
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
