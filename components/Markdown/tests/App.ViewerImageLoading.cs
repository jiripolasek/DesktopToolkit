// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private static Stream ImageLogo() => File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Assets", "StoreLogo.png"));

    private async Task GalleryImageScenarios()
    {
        var sample = new Samples.MarkdownImageLoadingExample { Width = 530 };
        var viewer = (MarkdownViewer)sample.FindName("Viewer");
        var coast = (TextBlock)sample.FindName("CoastState");
        var lake = (TextBlock)sample.FindName("LakeState");
        var progress = (TextBlock)sample.FindName("Progress");
        var outcomes = (TextBlock)sample.FindName("Outcomes");
        var scenario = (ComboBox)sample.FindName("Scenario");
        var preload = (ToggleSwitch)sample.FindName("Preload");
        var retry = (Button)sample.FindName("Retry");
        var delay = (ComboBox)sample.FindName("Delay");
        var showCoast = (HyperlinkButton)sample.FindName("ShowCoast");
        var showIsland = (HyperlinkButton)sample.FindName("ShowIsland");
        this._window.Content = new StackPanel { Children = { sample, sample.TakeSampleControls() } };
        var reader = await WaitForReader(viewer);
        var limit = TimeSpan.FromSeconds(5);
        string State() => $"{coast.Text}, {progress.Text}, {outcomes.Text}, offset {reader.ScrollOffset}.";
        delay.SelectedIndex = 0;
        preload.IsOn = true;
        scenario.SelectedIndex = 1;
        await WaitFor(() => coast.Text == "Failed", State, limit);
        var requestSize = (TextBlock)sample.FindName("RequestSize");
        var scale = viewer.XamlRoot.RasterizationScale;
        Check(requestSize.Text.Contains($"{Math.Ceiling(480 * scale)} x {Math.Ceiling(196 * scale)} px"), requestSize.Text);
        Invoke(showCoast);
        await WaitFor(() => coast.Text == "Loading...", State);
        await WaitFor(() => coast.Text == "Ready", State, limit);
        Check(reader.LoadedImage(ReaderPictures(reader)[1].Image) is not null, "The Gallery reported Ready before decode.");

        scenario.SelectedIndex = 2;
        foreach (var enabled in new[] { true, false })
        {
            preload.IsOn = enabled;
            await WaitFor(() => lake.Text == "Ready", State, limit);
            Check(viewer.IsImagePreloadingEnabled == enabled && coast.Text == "Not requested", State());
            Invoke(showCoast);
            await WaitFor(() => coast.Text == "Timed out" && retry.IsEnabled, State, limit);
            Invoke(retry);
            await WaitFor(() => coast.Text == "Ready" && !retry.IsEnabled, State, limit);
        }

        scenario.SelectedIndex = 4;
        await WaitFor(() => coast.Text == "Failed" && lake.Text == "Loading..." && retry.IsEnabled
                            && Visuals<MarkdownImageFallback>(viewer).Count() == 1, State);
        Invoke(Visuals<MarkdownImageFallback>(viewer).Single().RetryButton);
        await WaitFor(() => coast.Text == "Loading..." && !Visuals<MarkdownImageFallback>(viewer).Any(), State);
        await WaitFor(() => coast.Text == "Ready" && lake.Text == "Ready" && !retry.IsEnabled, State, limit);

        ((ComboBox)sample.FindName("Cache")).SelectedIndex = 0;
        ((ComboBox)sample.FindName("Limit")).SelectedIndex = 1;
        scenario.SelectedIndex = 3;
        await WaitFor(() => progress.Text.Contains("Loading 2") && !progress.Text.Contains("Queued 0"), State, limit);
        Check(requestSize.Text.Contains($"{Math.Ceiling(136 * scale)} x {Math.Ceiling(56 * scale)} px"), requestSize.Text);
        Check(ReaderPictures(reader).Length == 60, $"Expected 60 images, got {ReaderPictures(reader).Length}.");
        // Jump once the first pair has decoded and the next pair is loading.
        await WaitFor(() =>
        {
            var states = viewer.GetImageLoadStates().Values;
            return states.Count(state => state == MarkdownImageLoadState.Ready) >= 2
                   && states.Count(state => state == MarkdownImageLoadState.Loading) == 2;
        }, State, limit);
        Invoke(showIsland);
        await WaitFor(() => !progress.Text.Contains("Evicted 0") && !outcomes.Text.Contains("Canceled 0"), State, limit);
        Check(reader.ScrollOffset > 500 && viewer.GetImageLoadStates().Values.Count(value => value == MarkdownImageLoadState.Loading) <= 2,
            State());
    }

    private async Task GalleryImageResize()
    {
        var sample = new Samples.MarkdownImageLoadingExample { Width = 530 };
        var viewer = (MarkdownViewer)sample.FindName("Viewer");
        var scenario = (ComboBox)sample.FindName("Scenario");
        var width = (Slider)sample.FindName("PhotoWidth");
        var outcomes = (TextBlock)sample.FindName("Outcomes");
        var requested = (TextBlock)sample.FindName("RequestSize");
        var restart = (Button)sample.FindName("Restart");
        var lake = (TextBlock)sample.FindName("LakeState");
        scenario.SelectedIndex = 5;
        this._window.Content = new StackPanel { Children = { sample, sample.TakeSampleControls() } };
        var reader = await WaitForReader(viewer);
        var image = ReaderPictures(reader).Single().Image;
        string State() => $"{outcomes.Text}, {requested.Text}, width {viewer.MaxContentWidth}, "
                          + string.Join(", ", viewer.GetImageLoadStates().Values);
        bool Ready() => viewer.GetImageLoadStates().GetValueOrDefault(image) == MarkdownImageLoadState.Ready;
        string Pixels(int dips) => $"{Math.Ceiling(dips * viewer.XamlRoot.RasterizationScale)} px";
        await WaitFor(Ready, State);
        var initial = reader.LoadedImage(image);
        Check(initial is not null && width.ActualWidth > 0 && outcomes.Text == "Requests 1    Width changes 0"
              && requested.Text.Contains(Pixels(160)), State());

        // The drag lasts longer than the delay, but no individual step does.
        for (var i = 1; i <= 8; i++)
        {
            width.Value = 160 + i * 16;
            await Task.Delay(45);
            Check(viewer.MaxContentWidth == width.Value && ReferenceEquals(initial, reader.LoadedImage(image)) && Ready(), State());
        }

        Check(outcomes.Text == "Requests 1    Width changes 8", State());
        await WaitFor(() => Ready() && !ReferenceEquals(initial, reader.LoadedImage(image)), State);
        Check(outcomes.Text == "Requests 2    Width changes 8" && requested.Text.Contains(Pixels(288)), State());

        width.Value = 320;
        await Task.Delay(70);
        width.Value = 128;
        await Task.Delay(350);
        Check(Ready() && outcomes.Text == "Requests 2    Width changes 10", State());
        Invoke(restart);
        await WaitFor(() => Ready() && outcomes.Text == "Requests 1    Width changes 0" && requested.Text.Contains(Pixels(128)), State);

        scenario.SelectedIndex = 0;
        await WaitFor(() => viewer.MaxContentWidth == 480 && width.Visibility == Visibility.Collapsed
                            && lake.Text == "Loading...", State);
    }

    private async Task ViewerRetriesTransientPreloads()
    {
        var calls = new List<string>();
        var viewer = new MarkdownViewer
        {
            Width = 340,
            Height = 180,
            Padding = new(0),
            IsImagePreloadingEnabled = true,
            Text = "![Cover](cover)\n\n![Transient](retry)\n\n![Missing](missing)\n\n" + string.Concat(Enumerable.Repeat("Text.\n\n", 12)),
            Configuration = new()
            {
                MeasureImage = layout => layout.Image.Label == "Cover" ? new(200, 240) : new(42, 26),
                OpenImageAsync = (request, _) =>
                {
                    calls.Add(request.Address);
                    return request.Address switch
                    {
                        "retry" => throw new IOException("Disconnected"),
                        "missing" => throw new FileNotFoundException(),
                        _ => Task.FromResult<Stream?>(ImageLogo()),
                    };
                },
            },
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        var scroll = ViewerScroll(viewer);
        string State() => string.Join(", ", calls);
        await WaitFor(() => viewer.GetImageLoadStates().Values.Count(state => state == MarkdownImageLoadState.Failed) == 2, State);
        Check(calls is ["cover", "retry", "missing"], State());
        var top = reader.Layout!.Boxes[1].Bounds.Top;
        scroll.ChangeView(null, top, null, true);
        await WaitFor(() => calls.Count == 4 && reader.IsImageUnavailable(ReaderPictures(reader)[1].Image), State);
        scroll.ChangeView(null, 0, null, true);
        await WaitFor(() => reader.ScrollOffset < 10, State);
        scroll.ChangeView(null, top, null, true);
        await WaitFor(() => reader.ScrollOffset >= top - 1, State);
        await Task.Delay(150);
        Check(calls is ["cover", "retry", "missing", "retry"], $"Unexpected reveal retry or permanent failure retry: {State()}.");
    }

    private async Task ViewerImageQueue()
    {
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = new List<(string Address, CancellationToken Token)>();
        var viewer = new MarkdownViewer
        {
            Width = 340,
            Height = 180,
            Padding = new(0),
            IsImagePreloadingEnabled = true,
            Text = "![A](a) ![B](b) ![C](c) ![D](d)\n\n" + string.Concat(Enumerable.Repeat("More.\n\n", 30)) + "![Last](last)",
            Configuration = new()
            {
                ViewerImageLoading = new() { MaxConcurrentLoads = 2, Timeout = Timeout.InfiniteTimeSpan },
                OpenImageAsync = async (request, token) =>
                {
                    calls.Add((request.Address, token));
                    await pending.Task.WaitAsync(token);
                    return ImageLogo();
                },
            },
        };
        this._window.Content = viewer;
        try
        {
            var reader = await WaitForReader(viewer);
            var scroll = ViewerScroll(viewer);
            string State() => string.Join(", ", calls.Select(call => $"{call.Address} canceled={call.Token.IsCancellationRequested}"));
            await WaitFor(() => viewer.GetImageLoadStates().Values.Count(state => state == MarkdownImageLoadState.Queued) == 2, State);
            Check(calls is [("a", _), ("b", _)], State());
            scroll.ChangeView(null, scroll.ScrollableHeight, null, true);
            await WaitFor(() => calls.Count >= 3, State);
            Check(calls is [("a", _), ("b", _), ("last", _)] && calls.Take(2).All(call => call.Token.IsCancellationRequested),
                $"The old viewport held loading slots or retained queued work: {State()}.");
            pending.SetResult();
            await WaitFor(() => reader.LoadedImage(ReaderPictures(reader)[^1].Image) is not null, State);
            scroll.ChangeView(null, 0, null, true);
            await WaitFor(() => viewer.GetImageLoadStates().Values.Count(state => state == MarkdownImageLoadState.Ready) == 5, State);
            Check(calls.Count == 7, State());
        }
        finally
        {
            pending.TrySetCanceled();
        }
    }

    private async Task ViewerImagePriority()
    {
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = new List<(string Address, CancellationToken Token)>();
        var viewer = new MarkdownViewer
        {
            Width = 340,
            Height = 180,
            Padding = new(0),
            IsImagePreloadingEnabled = true,
            Text = "![A](a)\n\n![B](b)\n\n![C](c)",
            Configuration = new()
            {
                ViewerImageLoading = new() { MaxConcurrentLoads = 1 },
                MeasureImage = _ => new(240, 230),
                OpenImageAsync = async (request, token) =>
                {
                    calls.Add((request.Address, token));
                    if (request.Address != "a")
                    {
                        await pending.Task.WaitAsync(token);
                    }

                    return ImageLogo();
                },
            },
        };
        var states = viewer.GetImageLoadStates();
        viewer.ImageLoadStatesChanged += (_, _) => states = viewer.GetImageLoadStates();
        this._window.Content = viewer;
        try
        {
            var reader = await WaitForReader(viewer);
            var pictures = ReaderPictures(reader);
            var b = pictures[1].Image;
            var c = pictures[2].Image;
            string State() => $"{string.Join(", ", calls.Select(call => call.Address))}: {string.Join(", ", states.Values)}.";
            await WaitFor(() => states.GetValueOrDefault(b) == MarkdownImageLoadState.Loading, State);
            Check(calls is [("a", _), ("b", _)], State());
            ViewerScroll(viewer).ChangeView(null, reader.Layout!.Boxes[2].Bounds.Top + 4, null, true);
            await WaitFor(() => states.GetValueOrDefault(c) == MarkdownImageLoadState.Loading, State);
            Check(calls is [("a", _), ("b", _), ("c", _)] && calls[1].Token.IsCancellationRequested
                  && states.TryGetValue(b, out var state) && state == MarkdownImageLoadState.Queued,
                $"The visible image did not take priority over a nearby preload. {State()}");
            pending.SetResult();
            await WaitFor(() => states.Values.Count(value => value == MarkdownImageLoadState.Ready) == 3, State);
            Check(calls.Count == 4 && calls[^1].Address == "b", $"The interrupted preload did not resume. {State()}");
        }
        finally
        {
            pending.TrySetCanceled();
        }
    }

    private async Task ViewerImageTemplates()
    {
        var sample = new Samples.MarkdownImageLoadingExample { Width = 530 };
        var viewer = (MarkdownViewer)sample.FindName("Viewer");
        var scenario = (ComboBox)sample.FindName("Scenario");
        var placeholders = (ComboBox)sample.FindName("Placeholders");
        var outcomes = (TextBlock)sample.FindName("Outcomes");
        this._window.Content = new StackPanel { Children = { sample, sample.TakeSampleControls() } };
        var reader = await WaitForReader(viewer);
        scenario.SelectedIndex = 4;
        bool Shows(string text) => Visuals<TextBlock>(viewer).Any(block => block.Text == text && block.ActualWidth > 0);
        string State() => $"{outcomes.Text}: {string.Join(", ", Visuals<TextBlock>(viewer).Select(block => block.Text))}";
        await WaitFor(() => Shows("Image unavailable") && outcomes.Text.Contains("Requests 4"), State);
        placeholders.SelectedIndex = 1;
        await WaitFor(() => Shows("Postcard unavailable") && Shows("Fetching postcard") && Shows("Mountain lake"), State);
        var button = reader.ImageRetryButtons.Single();
        Check(button.CornerRadius.TopLeft == 14 && Shows("Lighthouse at sunset") && outcomes.Text.Contains("Requests 4")
              && outcomes.Text.Contains("Canceled 0"), State());
        placeholders.SelectedIndex = 0;
        await WaitFor(() => Shows("Image unavailable") && !Shows("Fetching postcard") && !Shows("Postcard unavailable"), State);
        placeholders.SelectedIndex = 1;
        await WaitFor(() => Shows("Postcard unavailable") && Shows("Fetching postcard"), State);
        Invoke(reader.ImageRetryButtons.Single());
        await WaitFor(() => Shows("Lighthouse at sunset") && !Shows("Postcard unavailable") && !reader.ImageRetryButtons.Any(), State);
        await WaitFor(() => viewer.GetImageLoadStates().Values.Count(state => state == MarkdownImageLoadState.Ready) == 4
                            && !Shows("Fetching postcard"), State, TimeSpan.FromSeconds(6));
        Check(outcomes.Text.Contains("Requests 5") && outcomes.Text.Contains("Canceled 0"), State());

        scenario.SelectedIndex = 6;
        await WaitFor(() => viewer.GetImageLoadStates().Values.Contains(MarkdownImageLoadState.Loading)
                            && viewer.Text.Contains("Red squirrel"), State);
        Check(viewer.RenderResources is null && !Shows("Fetching postcard"), State());

        scenario.SelectedIndex = 4;
        await WaitFor(() => Shows("Postcard unavailable") && Shows("Fetching postcard"), State);
        Check(placeholders.SelectedIndex == 1, State());
    }

    private async Task ViewerImageRetry()
    {
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = new List<string>();
        var viewer = new MarkdownViewer
        {
            Width = 420,
            Height = 300,
            Text = "![Ready](ready)\n\n![Coast](coast)\n\nInline ![Map](map)\n\n![Busy](busy)",
            Configuration = new()
            {
                ViewerImageLoading = new() { MaxConcurrentLoads = 1 },
                MeasureImage = layout => layout.Image.Label == "Map" ? new(16, 16) : new(200, 44),
                OpenImageAsync = async (request, token) =>
                {
                    calls.Add(request.Address);
                    if (request.Address is "coast" or "map" && calls.Count(address => address == request.Address) == 1)
                    {
                        throw new FileNotFoundException();
                    }

                    if (request.Address == "busy")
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
            var reader = await WaitForReader(viewer);
            var pictures = ReaderPictures(reader);
            var ready = pictures[0].Image;
            var coast = pictures[1].Image;
            var map = pictures[2].Image;
            string State() => $"{string.Join(", ", calls)}: {string.Join(", ", viewer.GetImageLoadStates().Values)}";
            string[] Actions() => ReaderPeer(reader).GetChildren().Where(peer => peer.GetAutomationId() == "RetryImage")
                .Select(peer => peer.GetName()).ToArray();

            await WaitFor(() => calls.Count == 4 && reader.ImageRetryButtons.Count(button => button.ActualWidth > 0) == 2, State);
            var bitmap = reader.LoadedImage(ready);
            Check(bitmap is not null && Actions().SequenceEqual(new[] { ImageRetryName("Coast"), ImageRetryName("Map") }), State());
            Invoke(reader.ImageRetryButtons.First());
            await WaitFor(() => viewer.GetImageLoadStates().TryGetValue(coast, out var state)
                                && state == MarkdownImageLoadState.Queued && Actions().SequenceEqual(new[] { ImageRetryName("Map") }), State);
            Check(calls is ["ready", "coast", "map", "busy"] && reader.IsImageUnavailable(map), State());

            pending.SetResult();
            await WaitFor(() => reader.LoadedImage(coast) is not null && reader.ImageRetryButtons.Single().ActualWidth == 16, State);
            Invoke(reader.ImageRetryButtons.Single());
            await WaitFor(() => reader.LoadedImage(map) is not null && !reader.ImageRetryButtons.Any(), State);
            Check(calls is ["ready", "coast", "map", "busy", "coast", "map"] && ReferenceEquals(bitmap, reader.LoadedImage(ready)),
                $"Retry disturbed another image: {State()}.");
        }
        finally
        {
            pending.TrySetCanceled();
        }
    }

    private async Task ViewerImageTimeout()
    {
        var defaults = new MarkdownImageLoadingOptions();
        Check(defaults.MaxConcurrentLoads == 4 && defaults.OffscreenBitmapLimitInBytes == 64 * 1024 * 1024 && defaults.Timeout == TimeSpan.FromSeconds(30)
              && Throws<ArgumentOutOfRangeException>(() => _ = new MarkdownImageLoadingOptions { MaxConcurrentLoads = 0 })
              && Throws<ArgumentOutOfRangeException>(() => _ = new MarkdownImageLoadingOptions { OffscreenBitmapLimitInBytes = -1 })
              && Throws<ArgumentOutOfRangeException>(() => _ = new MarkdownImageLoadingOptions { Timeout = TimeSpan.Zero })
              && Throws<ArgumentOutOfRangeException>(() => _ = new MarkdownImageLoadingOptions { Timeout = TimeSpan.FromTicks(-1) })
              && Throws<ArgumentOutOfRangeException>(() => _ = new MarkdownImageLoadingOptions { Timeout = TimeSpan.FromMilliseconds(-2) })
              && new MarkdownImageLoadingOptions { Timeout = Timeout.InfiniteTimeSpan }.Timeout == Timeout.InfiniteTimeSpan,
            "The image limits did not use valid defaults or accepted invalid values.");
        var late = new TaskCompletionSource<Stream?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var tokens = new List<CancellationToken>();
        var viewer = new MarkdownViewer
        {
            Width = 340,
            Height = 180,
            Text = "![Stall](stall) ![Next](next)",
            Configuration = new()
            {
                ViewerImageLoading = new() { MaxConcurrentLoads = 1, Timeout = TimeSpan.FromMilliseconds(500) },
                OpenImageAsync = (_, token) =>
                {
                    tokens.Add(token);
                    return tokens.Count == 1 ? late.Task : Task.FromResult<Stream?>(ImageLogo());
                },
            },
        };
        this._window.Content = viewer;
        using var stale = ImageLogo();
        try
        {
            var reader = await WaitForReader(viewer);
            var pictures = ReaderPictures(reader);
            var first = pictures[0].Image;
            var next = pictures[1].Image;
            string State() => $"Requests {tokens.Count}, states {string.Join(", ", viewer.GetImageLoadStates().Values)}.";
            await WaitFor(() => tokens.Count == 2 && reader.LoadedImage(next) is not null, State, TimeSpan.FromSeconds(5));
            Check(tokens[0].IsCancellationRequested && reader.IsImageUnavailable(first)
                  && viewer.GetImageLoadStates()[first] == MarkdownImageLoadState.TimedOut, State());
            viewer.RefreshRendering();
            await WaitFor(() => reader.LoadedImage(first) is not null, State);
            var ready = reader.LoadedImage(first);
            late.SetResult(stale);
            await WaitFor(() => !stale.CanRead, () => "The viewer leaked a stream supplied after timeout.");
            Check(ReferenceEquals(ready, reader.LoadedImage(first)) && tokens.Count == 3, "A late result replaced the successful retry.");
        }
        finally
        {
            late.TrySetCanceled();
        }
    }

    private async Task ViewerImageCache()
    {
        var calls = new List<string>();
        var viewer = new MarkdownViewer
        {
            Width = 340,
            Height = 160,
            Padding = new(0),
            Text = "![A](a)\n\n![B](b)\n\n![C](c)\n\n![D](d)",
            Configuration = new()
            {
                ViewerImageLoading = new() { OffscreenBitmapLimitInBytes = 50 * 50 * 4 },
                MeasureImage = _ => new(240, 230),
                OpenImageAsync = (request, _) =>
                {
                    calls.Add(request.Address);
                    return Task.FromResult<Stream?>(ImageLogo());
                },
            },
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        var images = ReaderPictures(reader);
        var scroll = ViewerScroll(viewer);
        string State() => $"Calls {string.Join(", ", calls)}, states {string.Join(", ", viewer.GetImageLoadStates().Values)}.";
        async Task Visit(int index)
        {
            var offset = reader.Layout!.Boxes[index].Bounds.Top + 4;
            scroll.ChangeView(null, offset, null, true);
            await WaitFor(() => Math.Abs(reader.ScrollOffset - offset) < 1 && reader.LoadedImage(images[index].Image) is not null, State);
        }

        await Visit(0);
        await Visit(1);
        var b = reader.LoadedImage(images[1].Image);
        await Visit(2);
        Check(reader.LoadedImage(images[0].Image) is null && viewer.GetImageLoadStates()[images[0].Image] == MarkdownImageLoadState.Evicted
              && ReferenceEquals(b, reader.LoadedImage(images[1].Image)), State());
        await Visit(1);
        await Visit(0);
        Check(calls is ["a", "b", "c", "a"], $"Unexpected cache hit or reload. {State()}");
    }
}
