// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private static Task CollectGarbageAsync()
    {
        return Task.Run(() =>
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        });
    }

    private async Task ViewerImageLayoutReset()
    {
        var requests = 0;
        var viewer = new MarkdownViewer
        {
            Width = 320,
            Height = 200,
            Text = "| Icon |\n| --- |\n| ![Cell](cell) |",
        };
        var bytes = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Assets", "Helpers.png"));
        viewer.Configuration = new()
        {
            OpenImageAsync = (_, _) =>
            {
                requests++;
                viewer.RefreshRendering();
                return Task.FromResult<Stream?>(new MemoryStream(bytes, writable: false));
            },
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        var image = ReaderPictures(reader).Single().Image;
        var expected = Math.Round(30 * viewer.XamlRoot.RasterizationScale);
        uint? Width() => reader.LoadedImage(image)?.SizeInPixels.Width;
        string State() => $"Decoded {Width()} pixels, expected {expected}, requests {requests}.";
        await WaitFor(() => Width() is not null, State);
        Check(requests == 1 && Width() == expected, State());
    }

    private async Task ViewerImageClipping()
    {
        var requests = new List<(string Address, bool Preload)>();
        var viewer = new MarkdownViewer
        {
            Width = 300,
            Height = 240,
            Padding = new(0),
            Text = "![Top](top)\n\n![Bottom](bottom)",
            IsImagePreloadingEnabled = true,
            Configuration = new()
            {
                MeasureImage = _ => new(220, 90),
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
            Width = 350,
            Height = 200,
            Content = new StackPanel { Children = { new Border { Height = 950 }, viewer, new Border { Height = 400 } } },
        };
        this._window.Content = page;
        var reader = await WaitForReader(viewer);
        string State() => $"Page {page.VerticalOffset}, reader {reader.ScrollOffset}, requests {string.Join(", ", requests)}.";
        await Task.Delay(150);
        Check(requests.Count == 0, State());
        page.ChangeView(null, 790, null, true);
        await WaitFor(() => viewer.GetImageLoadStates().Values.Contains(MarkdownImageLoadState.Ready), State);
        Check(requests is [("top", false)], State());
        page.ChangeView(null, 950, null, true);
        await WaitFor(() => viewer.GetImageLoadStates().Values.Count(s => s == MarkdownImageLoadState.Ready) == 2, State);
        Check(reader.ScrollOffset == 0 && requests is [("top", false), ("bottom", false)], State());
    }

    private async Task ViewerImageDefaultSizing()
    {
        foreach (var (inline, fixedInline) in new[] { (true, false), (true, true), (false, false) })
        {
            var requests = new List<(int Width, int Height)>();
            var viewer = new MarkdownViewer
            {
                Width = 320,
                Height = 220,
                Padding = new(0),
                Text = inline ? "See ![Photo](p)" : "![Photo](p)",
                Configuration = new()
                {
                    MeasureImage = inline
                        ? layout => fixedInline && layout.Placement == MarkdownImagePlacement.Inline ? new(68, 34) : layout.DefaultSize
                        : _ => new(96, 48),
                    OpenImageAsync = async (request, token) =>
                    {
                        requests.Add((request.DesiredPixelWidth, request.DesiredPixelHeight));
                        // The server caps thumbnail variants and has no original size metadata.
                        var width = request.DesiredPixelHeight > 0 ? (inline ? 68u : 96u) : (uint)request.DesiredPixelWidth;
                        return await ViewerThumbnailAsync(width, width / 2, token);
                    },
                },
            };
            this._window.Content = viewer;
            var reader = await WaitForReader(viewer);
            var image = ReaderPictures(reader).Single().Image;
            string State() => $"Inline {inline}, fixed {fixedInline}, requests {string.Join(", ", requests)}, "
                              + $"pixels {reader.LoadedImage(image)?.SizeInPixels.Width}.";
            await WaitFor(() => reader.LoadedImage(image) is not null, State);
            await Task.Delay(300);
            Check(requests.Count == 1, State());
            if (inline)
            {
                viewer.Text = "![Photo](p)";
            }
            else
            {
                viewer.Configuration.MeasureImage = layout => layout.DefaultSize;
            }

            var target = (int)Math.Ceiling(320 * viewer.XamlRoot.RasterizationScale);
            await WaitFor(() => reader.LoadedImage(image)?.SizeInPixels.Width == target, State);
            Check(requests.Count == 2 && requests[1] == (target, 0), State());
        }
    }

    private async Task ViewerImageStalledRead()
    {
        using var stream = new StalledImageStream();
        try
        {
            var (viewer, reader) = await LoadAndRemove();
            for (var i = 0; i < 10 && (viewer.IsAlive || reader.IsAlive); i++)
            {
                await Task.Delay(60);
                await CollectGarbageAsync();
            }

            Check(!viewer.IsAlive && !reader.IsAlive && !stream.CanRead,
                $"Stalled read retained viewer={viewer.IsAlive}, reader={reader.IsAlive}, stream={stream.CanRead}.");
        }
        finally
        {
            stream.Pending.TrySetResult(0);
        }

        async Task<(WeakReference, WeakReference)> LoadAndRemove()
        {
            var viewer = new MarkdownViewer
            {
                Width = 320,
                Height = 200,
                Text = "![Stall](stall)",
                Configuration = new()
                {
                    ViewerImageLoading = new() { Timeout = TimeSpan.FromMilliseconds(250) },
                    OpenImageAsync = (_, _) => Task.FromResult<Stream?>(stream),
                },
            };
            this._window.Content = viewer;
            var reader = await WaitForReader(viewer);
            await WaitFor(() => stream.Token.IsCancellationRequested
                                && viewer.GetImageLoadStates().Values.Contains(MarkdownImageLoadState.TimedOut),
                () => "The viewer did not time out during the stream read.");
            this._window.Content = new Grid();
            return (new(viewer), new(reader));
        }
    }

    private sealed class StalledImageStream : MemoryStream
    {
        public TaskCompletionSource<int> Pending { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public CancellationToken Token { get; private set; }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            this.Token = cancellationToken;
            return new(this.Pending.Task);
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ControlTemplate))]
    private async Task ViewerImageRetemplate()
    {
        var viewer = new MarkdownViewer
        {
            Width = 340,
            Height = 145,
            Text = string.Concat(Enumerable.Repeat("Paragraph.\n\n", 14)) + "![Last](last)",
            Configuration = new() { OpenImageAsync = (_, _) => Task.FromResult<Stream?>(ImageLogo()) },
        };
        var states = viewer.GetImageLoadStates();
        viewer.ImageLoadStatesChanged += (_, _) => states = viewer.GetImageLoadStates();
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        string State() => $"Reported {string.Join(", ", states.Values)}, actual {string.Join(", ", viewer.GetImageLoadStates().Values)}.";
        var scroll = ViewerScroll(viewer);
        await WaitFor(() => scroll.ScrollableHeight > 150, State);
        scroll.ChangeView(null, scroll.ScrollableHeight, null, true);
        await WaitFor(() => states.Values.Contains(MarkdownImageLoadState.Ready), State);
        viewer.Template = (ControlTemplate)this.Resources["InsetViewerTemplate"];
        viewer.ApplyTemplate();
        var replacement = await WaitForReader(viewer);
        await WaitFor(() => states.Count == 0 && viewer.GetImageLoadStates().Count == 0, State);
        Check(replacement != reader && replacement.ScrollOffset == 0, State());
        scroll = ViewerScroll(viewer);
        scroll.ChangeView(null, scroll.ScrollableHeight, null, true);
        await WaitFor(() => states.Values.Contains(MarkdownImageLoadState.Ready), State);
    }

    private async Task ViewerImageQueuedRetry()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var attempts = 0;
        var viewer = new MarkdownViewer
        {
            Width = 360,
            Height = 160,
            Padding = new(0),
            IsImagePreloadingEnabled = true,
            Text = "![A](a)\n\n![C](c) ![D](d) ![E](e) ![B](b)",
            Configuration = new()
            {
                MeasureImage = m => m.Image.Label switch { "A" => new(210, 190), "B" => new(148, 52), _ => new(38, 52) },
                GetImageMetadata = image => new(canPreload: image.Label == "B"),
                OpenImageAsync = async (request, token) =>
                {
                    if (request.Address == "b")
                    {
                        attempts++;
                        if (request.IsPreload)
                        {
                            throw new IOException("Transient preload failure.");
                        }
                    }
                    else
                    {
                        await gate.Task.WaitAsync(token);
                    }

                    return ImageLogo();
                },
            },
        };
        this._window.Content = viewer;
        try
        {
            var reader = await WaitForReader(viewer);
            var image = ReaderPictures(reader).Single(p => p.Image.Label == "B").Image;
            MarkdownImageLoadState Status() => viewer.GetImageLoadStates().GetValueOrDefault(image);
            string State() => $"State {Status()}, attempts {attempts}, item {reader.ImageItemStatus(image)}, retry {reader.ImageRetryButtons.Count()}.";
            await WaitFor(() => Status() == MarkdownImageLoadState.Failed, State);
            bool Queued() => Status() == MarkdownImageLoadState.Queued && reader.ImageItemStatus(image) == WinUIResourceStrings.Get("ImageLoading")
                             && !reader.ImageRetryButtons.Any();
            viewer.Height = 280;
            await WaitFor(Queued, State);

            // Hiding a queued retry must not start another speculative request.
            viewer.Height = 160;
            await WaitFor(() => Status() == MarkdownImageLoadState.Failed, State);
            viewer.Height = 280;
            await WaitFor(Queued, State);
            Check(attempts == 1 && !reader.IsImageUnavailable(image), State());
            gate.TrySetResult();
            await WaitFor(() => Status() == MarkdownImageLoadState.Ready, State);
            Check(attempts == 2 && reader.ImageItemStatus(image).Length == 0, State());
        }
        finally
        {
            gate.TrySetResult();
        }
    }
}
