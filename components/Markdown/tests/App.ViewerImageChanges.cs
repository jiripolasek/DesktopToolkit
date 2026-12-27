// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task ViewerImageCollapse()
    {
        await this.ViewerImageProviderVisibilityChange();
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

    private async Task ViewerImageProviderVisibilityChange()
    {
        var parent = new Grid();
        var requests = new List<(string Address, CancellationToken Token)>();
        var viewer = new MarkdownViewer
        {
            Width = 400,
            Height = 260,
            Text = "![A](a)\n\n![B](b)",
            Configuration = new()
            {
                ViewerImageLoading = new() { MaxConcurrentLoads = 1 },
                MeasureImage = _ => new(50, 50),
                OpenImageAsync = (request, token) =>
                {
                    requests.Add((request.Address, token));
                    if (requests.Count == 1)
                    {
                        parent.Visibility = Visibility.Collapsed;
                        parent.Visibility = Visibility.Visible;
                    }

                    return Task.FromResult<Stream?>(ImageLogo());
                },
            },
        };
        parent.Children.Add(viewer);
        this._window.Content = parent;
        await WaitForReader(viewer);
        string State() => $"Requests {string.Join(", ", requests.Select(r => r.Address))}, "
                          + $"states {string.Join(", ", viewer.GetImageLoadStates().Values)}.";
        await WaitFor(() => viewer.GetImageLoadStates().Values.Count(s => s == MarkdownImageLoadState.Ready) == 2, State);
        // The restored viewer must restart with A before opening the fresh second image.
        Check(requests is [("a", _), ("a", _), ("b", _)] && requests[0].Token.IsCancellationRequested, State());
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

    private async Task ViewerImageClippedFallbacks()
    {
        var pending = new TaskCompletionSource<Stream?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var loading = (DataTemplate)this.Resources["WaitingForImage"];
        var viewer = new MarkdownViewer
        {
            Width = 560,
            Height = 260,
            VerticalAlignment = VerticalAlignment.Top,
            Padding = new(0),
            Text = "![Left](a) ![Right](b)\n\n![Loading](pending) text",
            RenderResources = new() { ["ImageLoadingTemplate"] = loading },
            Configuration = new()
            {
                MeasureImage = _ => new(220, 80),
                OpenImageAsync = (request, token) => request.Address == "pending"
                    ? pending.Task.WaitAsync(token)
                    : throw new FileNotFoundException(),
            },
        };
        var page = new ScrollViewer
        {
            Width = 180,
            Height = 185,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollMode = ScrollMode.Enabled,
            BringIntoViewOnFocusChange = false,
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children = { new Border { Width = 900, Height = 600 }, viewer },
            },
        };
        this._window.Content = page;
        try
        {
            var reader = await WaitForReader(viewer);
            bool Loading() => Visuals<ContentPresenter>(reader).Any(p => p.ContentTemplate == loading && p.ActualWidth > 0);
            string[] Actions() => ReaderPeer(reader).GetChildren().Where(peer => peer.GetAutomationId() == "RetryImage")
                .Select(peer => peer.GetName()).ToArray();
            string State() => $"Page ({page.HorizontalOffset}, {page.VerticalOffset}), retry {string.Join(", ", Actions())}, "
                              + $"loading {Loading()}, focus {reader.Input.FocusState}.";
            bool BothWarnings() => Loading() && Visuals<MarkdownImageFallback>(reader).Count() == 2
                                   && reader.ImageRetryButtons.Any(button => button.ActualWidth > 0)
                                   && Actions().SequenceEqual(new[] { ImageRetryName("Left") });
            async Task<Button> FocusLeftRetry()
            {
                var button = reader.ImageRetryButtons.Single();
                var focused = false;
                button.GotFocus += (_, _) => focused = true;
                Check(AutomationProperties.GetName(button) == ImageRetryName("Left") && button.Focus(FocusState.Keyboard), State());
                await WaitFor(() => focused && Equals(FocusManager.GetFocusedElement(viewer.XamlRoot), button), State);
                // Let the button's own keyboard focus request settle before scrolling.
                await Task.Delay(150);
                return button;
            }

            page.ChangeView(960, null, null, true);
            await WaitFor(BothWarnings, State);

            // Removing the focused warning can replace the layout before the second warning is removed.
            var refreshed = false;
            void RefreshOnFocus(UIElement sender, GettingFocusEventArgs args)
            {
                reader.Input.GettingFocus -= RefreshOnFocus;
                refreshed = true;
                viewer.RefreshRendering();
            }

            await FocusLeftRetry();
            reader.Input.GettingFocus += RefreshOnFocus;
            page.ChangeView(null, 105, null, true);
            await WaitFor(() => refreshed && reader.Input.FocusState != FocusState.Unfocused
                                && Loading() && !Visuals<MarkdownImageFallback>(reader).Any(), State);
            // Let deferred focus requests reach the outer scroller.
            await Task.Delay(350);
            Check(Math.Abs(page.HorizontalOffset - 960) < 1 && Math.Abs(page.VerticalOffset - 105) < 1, State());
            page.ChangeView(null, 0, null, true);
            await WaitFor(BothWarnings, State);
            var left = await FocusLeftRetry();

            // Part of the button is still visible. Keep its identity and focus.
            page.ChangeView(920, null, null, true);
            await WaitFor(() => Math.Abs(page.HorizontalOffset - 920) < 1 && Visuals<MarkdownImageFallback>(reader).Count() == 1, State);
            Check(reader.ImageRetryButtons.Single() == left && left.FocusState != FocusState.Unfocused, State());
            page.ChangeView(900, null, null, true);
            await WaitFor(() => reader.Input.FocusState != FocusState.Unfocused && !reader.ImageRetryButtons.Any(), State);
            Check(!Actions().Any() && Visuals<MarkdownImageFallback>(reader).Count() == 1, State());

            page.ChangeView(1150, null, null, true);
            await WaitFor(() => !Loading() && reader.ImageRetryButtons.Any(button => button.ActualWidth > 0), State);
            Check(Actions().SequenceEqual(new[] { ImageRetryName("Right") })
                  && Visuals<MarkdownImageFallback>(reader).Single().Image?.Url == "b", State());
            page.ChangeView(960, 105, null, true);
            await WaitFor(() => Loading() && !Visuals<MarkdownImageFallback>(reader).Any(), State);
            page.ChangeView(0, 0, null, true);
            await WaitFor(() => !Loading() && !reader.ImageRetryButtons.Any(), State);
            page.ChangeView(960, 0, null, true);
            await WaitFor(BothWarnings, State);

            // Hiding only the button can also reenter positioning through a host callback.
            var retry = reader.ImageRetryButtons.Single();
            var clipped = false;
            var token = retry.RegisterPropertyChangedCallback(UIElement.VisibilityProperty, (_, _) =>
            {
                if (!clipped && retry.Visibility == Visibility.Collapsed)
                {
                    clipped = true;
                    viewer.RefreshRendering();
                }
            });
            try
            {
                page.ChangeView(900, null, null, true);
                await WaitFor(() => clipped && Loading() && !reader.ImageRetryButtons.Any()
                                    && Visuals<MarkdownImageFallback>(reader).Count() == 1, State);
            }
            finally
            {
                retry.UnregisterPropertyChangedCallback(UIElement.VisibilityProperty, token);
            }

            page.ChangeView(960, null, null, true);
            await WaitFor(BothWarnings, State);
        }
        finally
        {
            pending.TrySetCanceled();
        }
    }

    private async Task ViewerImageOffscreenUpgrade()
    {
        await this.ViewerImageOffscreenUpgrade(false);
        await this.ViewerImageOffscreenUpgrade(true);
    }

    private async Task ViewerImageOffscreenUpgrade(bool preload)
    {
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var requests = new List<(int Width, CancellationToken Token)>();
        var previews = new List<(string Address, bool Preload)>();
        var viewer = new MarkdownViewer
        {
            Width = 400,
            Height = 220,
            Padding = new(0),
            MaxContentWidth = 128,
            IsImagePreloadingEnabled = preload,
            ImagePreloadDistance = 1,
            Text = "![Photo](photo)\n\n" + string.Concat(Enumerable.Repeat("Paragraph.\n\n", 40)) + "![A](a) ![B](b)",
            Configuration = new()
            {
                ViewerImageLoading = new() { OffscreenBitmapLimitInBytes = 0 },
                GetImageMetadata = image => image.Url == "photo" ? new(new Size(1600, 800)) : null,
                OpenImageAsync = async (request, token) =>
                {
                    if (request.Address != "photo")
                    {
                        previews.Add((request.Address, request.IsPreload));
                        return ImageLogo();
                    }

                    requests.Add((request.DesiredPixelWidth, token));
                    if (requests.Count > 1)
                    {
                        await pending.Task.WaitAsync(token);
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
            var scroll = ViewerScroll(viewer);
            MarkdownImageLoadState Status() => viewer.GetImageLoadStates().GetValueOrDefault(image);
            string State() => $"Preload {preload}, offset {scroll.VerticalOffset}, requests {string.Join(", ", requests.Select(r => r.Width))}, "
                              + $"state {Status()}, previews {string.Join(", ", previews)}.";
            await WaitFor(() => Status() == MarkdownImageLoadState.Ready, State);
            viewer.MaxContentWidth = 256;
            await WaitFor(() => requests.Count == 2, State);
            Check(requests[1].Width > requests[0].Width && reader.LoadedImage(image) is not null, State());
            scroll.ChangeView(null, 160, null, true);
            await WaitFor(() => requests[1].Token.IsCancellationRequested && Status() == MarkdownImageLoadState.Evicted, State);
            Check(reader.LoadedImage(image) is null && previews.Count == 0, State());

            if (preload)
            {
                // Expanding the range must leave both preload slots free for unseen images.
                viewer.ImagePreloadDistance = 24;
                await WaitFor(() => viewer.GetImageLoadStates().Values.Count(s => s == MarkdownImageLoadState.Ready) == 2, State);
                Check(previews is [("a", true), ("b", true)] && requests.Count == 2 && Status() == MarkdownImageLoadState.Evicted, State());
                return;
            }

            // A nearby request without a usable bitmap can still finish.
            scroll.ChangeView(null, 0, null, true);
            await WaitFor(() => requests.Count == 3, State);
            scroll.ChangeView(null, 160, null, true);
            await WaitFor(() => scroll.VerticalOffset >= 159, State);
            await Task.Delay(150);
            Check(!requests[2].Token.IsCancellationRequested && Status() == MarkdownImageLoadState.Loading, State());
            pending.SetResult();
            await WaitFor(() => Status() == MarkdownImageLoadState.Evicted, State);
            Check(requests.Count == 3 && !requests[2].Token.IsCancellationRequested, State());
        }
        finally
        {
            pending.TrySetCanceled();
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

    private async Task ViewerImageResponsiveBounds(bool badge = false, bool returnOriginal = false)
    {
        var small = badge ? new Size(104, 24) : new Size(80, 40);
        var requests = new List<(int Width, int Height)>();
        var viewer = new MarkdownViewer
        {
            MaxWidth = 600,
            Height = 430,
            Padding = new(0),
            Text = "![Photo](photo)",
            Configuration = new()
            {
                GetImageMetadata = badge ? null : _ => new(new Size(2400, 1200)),
                MeasureImage = layout => layout.AvailableWidth < 300 ? small : layout.DefaultSize,
                OpenImageAsync = async (request, token) =>
                {
                    requests.Add((request.DesiredPixelWidth, request.DesiredPixelHeight));
                    if (badge)
                    {
                        // The small server variant happens to match the pending placeholder.
                        return request.DesiredPixelHeight > 0
                            ? await ViewerThumbnailAsync(208, 48, token)
                            : await ViewerThumbnailAsync(1040, 240, token);
                    }

                    var width = returnOriginal ? 2400u : (uint)request.DesiredPixelWidth;
                    return await ViewerThumbnailAsync(width, width / 2, token);
                },
            },
        };
        var host = new Grid { Width = 260, Children = { viewer } };
        this._window.Content = host;
        var reader = await WaitForReader(viewer);
        var image = ReaderPictures(reader).Single().Image;
        var scale = viewer.XamlRoot.RasterizationScale;
        int Pixels(double dips) => (int)Math.Ceiling(dips * scale);
        string State() => $"Host {host.Width}, original {returnOriginal}, requests {string.Join(", ", requests)}, "
                          + $"pixels {reader.LoadedImage(image)?.SizeInPixels.Width}.";
        await WaitFor(() => reader.LoadedImage(image) is not null, State);
        Check(requests.Count == 1 && requests[0] == (Pixels(small.Width), Pixels(small.Height)), State());

        var first = reader.LoadedImage(image);
        host.Width = 360;
        await WaitFor(() => reader.LoadedImage(image) is { } bitmap && !ReferenceEquals(first, bitmap), State);
        var upgraded = reader.LoadedImage(image);
        Check(requests.Count == 2 && requests[1] == (Pixels(viewer.MaxWidth), 0), State());
        foreach (var width in new[] { 440, 520 })
        {
            host.Width = width;
            await WaitFor(() => ReaderPictures(reader) is [{ } picture] && picture.Size.Width == width, State);
            await Task.Delay(350);
            Check(ReaderPictures(reader).Single().HostSize is null && requests.Count == 2
                  && ReferenceEquals(upgraded, reader.LoadedImage(image)), State());
        }
    }

    private async Task ViewerImageFractionalWidth(bool custom)
    {
        var requests = new List<(int Width, int Height)>();
        var viewer = new MarkdownViewer
        {
            Width = custom ? double.NaN : 103.25,
            MaxWidth = 600,
            Height = 400,
            Padding = new(0),
            Text = "![Photo](photo)",
            Configuration = new()
            {
                MeasureImage = custom ? layout => layout.AvailableWidth < 300 ? new(103.75, 51.875) : layout.DefaultSize : null,
                OpenImageAsync = async (request, token) =>
                {
                    requests.Add((request.DesiredPixelWidth, request.DesiredPixelHeight));
                    var width = (uint)request.DesiredPixelWidth;
                    return await ViewerThumbnailAsync(width, width / 2, token);
                },
            },
        };
        var host = new Grid { Width = 260, Children = { viewer } };
        this._window.Content = host;
        var reader = await WaitForReader(viewer);
        var image = ReaderPictures(reader).Single().Image;
        var scale = viewer.XamlRoot.RasterizationScale;
        int Pixels(double dips) => (int)Math.Ceiling(dips * scale);
        string State() => $"Scale {scale}, requests {string.Join(", ", requests)}, pixels {reader.LoadedImage(image)?.SizeInPixels.Width}.";
        await WaitFor(() => reader.LoadedImage(image) is not null, State);
        Check(requests.Count == 1 && requests[0].Width == Pixels(custom ? 103.75 : 103.25), State());
        if (!custom)
        {
            viewer.Width = 520;
        }

        host.Width = 520;
        var target = Pixels(custom ? 600 : 520);
        await WaitFor(() => reader.LoadedImage(image)?.SizeInPixels.Width == target, State);
        await Task.Delay(350);
        Check(requests.Count == 2 && requests[1] == (target, 0) && ReaderPictures(reader).Single().Size.Width == 520, State());
    }

    private async Task ViewerImageReference(bool shared)
    {
        var requests = new List<string>();
        var source = "![Logo][id]\n\n" + (shared ? "![Logo](old.png)\n\n" : "") + "[id]: ";
        var viewer = new MarkdownViewer
        {
            Width = 320,
            Height = 220,
            Padding = new(0),
            Text = source + "old.png",
            Configuration = new()
            {
                MeasureImage = _ => new(100, 50),
                OpenImageAsync = (request, _) =>
                {
                    requests.Add(request.Address);
                    return Task.FromResult<Stream?>(ImageLogo());
                },
            },
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        string State() => $"Shared {shared}, requests {string.Join(", ", requests)}, states {string.Join(", ", viewer.GetImageLoadStates())}.";
        await WaitFor(() => viewer.GetImageLoadStates().Values.Contains(MarkdownImageLoadState.Ready), State);
        var original = reader.Layout!.Boxes[0].Pictures.Single().Image;
        var bitmap = reader.LoadedImage(original);
        Check(original.Url == "old.png" && bitmap is not null, State());

        viewer.Text = source + "new.png";
        await WaitFor(() => reader.Layout?.Boxes[0].Part.Runs[0].Image?.Url == "new.png", State);
        var pictures = ReaderPictures(reader);
        Check(pictures[0].Image.Url == "new.png", State());
        await WaitFor(() => reader.LoadedImage(pictures[0].Image) is not null, State);
        var states = viewer.GetImageLoadStates();
        Check(requests is ["old.png", "new.png"] && states.Count == (shared ? 2 : 1)
              && states[pictures[0].Image] == MarkdownImageLoadState.Ready, State());
        if (shared)
        {
            Check(pictures[1].Image == original && ReferenceEquals(bitmap, reader.LoadedImage(original)), State());
        }
    }

    private async Task ViewerImageLocalReferences(bool html)
    {
        static string Section(string url) => $"<details open>\n<summary>More</summary>\n[id]: {url}\n## ![Common](common.png) ![Logo][id]\n</details>";
        string Document(string url) => html
            ? $"<div><img src='common.png'><img src='{url}'><p>Between</p><img src='common.png'><img src='second.png'></div>"
            : Section(url) + "\n\n" + Section("second.png");

        var requests = new List<string>();
        var viewer = new MarkdownViewer
        {
            Width = 400,
            Height = 520,
            Padding = new(0),
            Text = Document("first.png"),
            Configuration = new()
            {
                MeasureImage = _ => new(100, 50),
                OpenImageAsync = (request, _) =>
                {
                    requests.Add(request.Address);
                    return Task.FromResult<Stream?>(ImageLogo());
                },
            },
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        string?[] Addresses() => ReaderPictures(reader).Select(p => p.Image.Url).ToArray();
        string State() => $"Requests {string.Join(", ", requests)}, pictures {string.Join(", ", Addresses())}.";
        var pictures = ReaderPictures(reader);
        Check(Addresses() is ["common.png", "first.png", "common.png", "second.png"], State());
        await WaitFor(() => pictures.All(p => reader.LoadedImage(p.Image) is not null), State);

        viewer.Text = Document("changed.png");
        await WaitFor(() => viewer.GetImageLoadStates().Any(pair =>
            pair.Key.Url == "changed.png" && pair.Value == MarkdownImageLoadState.Ready), State);
        Check(Addresses() is ["common.png", "changed.png", "common.png", "second.png"]
              && requests is ["common.png", "first.png", "second.png", "changed.png"] && viewer.GetImageLoadStates().Count == 3, State());
    }

    private async Task ViewerImageMeasureRefresh()
    {
        var requests = 0;
        var refreshed = false;
        var viewer = new MarkdownViewer
        {
            Width = 320,
            Height = 220,
            Padding = new(0),
            ViewportRenderingThreshold = 1,
            Text = "![Same](a)\n\nVisible\n\n" + string.Concat(Enumerable.Repeat("Paragraph.\n\n", 50)) + "Also ![Same](a)",
        };
        viewer.Configuration = new()
        {
            MeasureImage = layout =>
            {
                if (!refreshed && layout.Placement == MarkdownImagePlacement.Inline && layout.IntrinsicSize is not null)
                {
                    refreshed = true;
                    viewer.RefreshRendering();
                }

                return new(50, 50);
            },
            OpenImageAsync = (_, _) =>
            {
                requests++;
                return Task.FromResult<Stream?>(ImageLogo());
            },
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        string State() => $"Refreshed {refreshed}, requests {requests}, states {string.Join(", ", viewer.GetImageLoadStates())}.";
        await WaitFor(() => refreshed && reader.Layout?.Boxes.Count > 1
                            && viewer.GetImageLoadStates().Values.Contains(MarkdownImageLoadState.Ready), State);
        Check(requests == 1 && reader.Layout!.Boxes[^1].RealizedPictures is null, State());
    }

    private async Task ViewerImageVirtualSizing()
    {
        foreach (var gap in new[] { 9, 28 })
        {
            var requests = new List<(int Width, int Height)>();
            var viewer = new MarkdownViewer
            {
                Width = 320,
                Height = 320,
                Padding = new(0),
                ViewportRenderingThreshold = 1,
                Text = "![Same](a)\n\n" + string.Concat(Enumerable.Repeat("Paragraph.\n\n", gap)) + "![Same](a)",
                Configuration = new()
                {
                    MeasureImage = _ => new(100, 50),
                    OpenImageAsync = async (request, token) =>
                    {
                        requests.Add((request.DesiredPixelWidth, request.DesiredPixelHeight));
                        var width = request.DesiredPixelWidth == 0 ? 1600u : (uint)request.DesiredPixelWidth;
                        return await ViewerThumbnailAsync(width, width / 2, token);
                    },
                },
            };
            this._window.Content = viewer;
            var reader = await WaitForReader(viewer);
            var image = reader.Layout!.Boxes[0].Pictures.Single().Image;
            string State() => $"Gap {gap}, requests {string.Join(", ", requests)}.";
            await WaitFor(() => reader.LoadedImage(image) is not null, State);
            var bitmap = reader.LoadedImage(image);
            var scale = viewer.XamlRoot.RasterizationScale;
            Check(requests.Count == 1 && requests[0] == ((int)Math.Ceiling(100 * scale), (int)Math.Ceiling(50 * scale)), State());

            viewer.Height = 70;
            await WaitFor(() => viewer.ActualHeight == 70, State);
            viewer.Width = 360;
            await WaitFor(() => reader.Layout?.Boxes[0].LayoutWidth == 360 && reader.Layout.Boxes[^1].RealizedPictures is null, State);
            await Task.Delay(400);
            Check(requests.Count == 1 && ReferenceEquals(bitmap, reader.LoadedImage(image))
                  && reader.Layout.Boxes[^1].RealizedPictures is null, State());
        }
    }

    private async Task ViewerImageOffscreenTheme()
    {
        foreach (var fail in new[] { false, true })
        {
            var calls = new List<string>();
            var viewer = new MarkdownViewer
            {
                Width = 340,
                Height = 220,
                RequestedTheme = ElementTheme.Light,
                Text = "<picture><source media='(prefers-color-scheme: dark)' srcset='dark.png'>"
                       + "<img src='light.png' alt='Cover'></picture>\n\n" + string.Concat(Enumerable.Repeat("Text\n\n", 40)),
                Configuration = new()
                {
                    MeasureImage = _ => new(120, 60),
                    OpenImageAsync = (request, _) =>
                    {
                        calls.Add(request.Address);
                        if (fail && request.Address == "light.png")
                        {
                            throw new FileNotFoundException();
                        }

                        return Task.FromResult<Stream?>(ImageLogo());
                    },
                },
            };
            var states = viewer.GetImageLoadStates();
            viewer.ImageLoadStatesChanged += (_, _) => states = viewer.GetImageLoadStates();
            this._window.Content = viewer;
            var reader = await WaitForReader(viewer);
            var image = reader.Layout!.Boxes[0].Pictures.Single().Image;
            var scroll = ViewerScroll(viewer);
            var light = fail ? MarkdownImageLoadState.Failed : MarkdownImageLoadState.Ready;
            bool Reported(MarkdownImageLoadState state) => states.GetValueOrDefault(image) == state
                                                           && viewer.GetImageLoadStates().GetValueOrDefault(image) == state;
            string State() => $"Theme {viewer.ActualTheme}, requests {string.Join(", ", calls)}, state {states.GetValueOrDefault(image)}.";
            await WaitFor(() => Reported(light) && scroll.ScrollableHeight > 500, State);
            scroll.ChangeView(null, 500, null, true);
            await WaitFor(() => scroll.VerticalOffset > 400, State);
            await Task.Delay(150);
            viewer.RequestedTheme = ElementTheme.Dark;
            await WaitFor(() => Reported(MarkdownImageLoadState.NotRequested), State);
            viewer.RequestedTheme = ElementTheme.Light;
            await WaitFor(() => Reported(light), State);
            viewer.RequestedTheme = ElementTheme.Dark;
            await WaitFor(() => Reported(MarkdownImageLoadState.NotRequested), State);
            Check(calls is ["light.png"], State());
            scroll.ChangeView(null, 0, null, true);
            await WaitFor(() => Reported(MarkdownImageLoadState.Ready), State);
            Check(calls is ["light.png", "dark.png"], State());
        }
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
