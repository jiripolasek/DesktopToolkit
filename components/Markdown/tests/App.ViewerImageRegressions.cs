// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task PublicXamlConfiguration()
    {
        var resource = (MarkdownConfiguration)this.Resources["ImageConfiguration"];
        var options = resource.ViewerImageLoading;
        Check(options.MaxConcurrentLoads == 1 && options.OffscreenBitmapLimitInBytes == 8192 && options.Timeout == TimeSpan.FromSeconds(12),
            "WinUI did not apply the image limits declared in XAML.");
        var other = new MarkdownConfiguration();
        var configuration = new MarkdownConfiguration();
        configuration.ViewerImageLoading.MaxConcurrentLoads = 2;
        Check(other.ViewerImageLoading.MaxConcurrentLoads == 4, "The default image limits were shared between configurations.");
        Check(Throws<ArgumentNullException>(() => configuration.ViewerImageLoading = null!), "Null viewer options were accepted.");
        var old = configuration.ViewerImageLoading;
        configuration.ViewerImageLoading = options;
        var changes = 0;
        configuration.PropertyChanged += (_, args) => changes += args.PropertyName == nameof(configuration.ViewerImageLoading) ? 1 : 0;
        old.MaxConcurrentLoads++;
        Check(changes == 0, "A detached options object still notified the configuration.");

        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = new List<string>();
        configuration.OpenImageAsync = async (request, token) =>
        {
            calls.Add(request.Address);
            await pending.Task.WaitAsync(token);
            return ImageLogo();
        };
        configuration.MeasureImage = _ => new(240, 230);
        var viewer = new MarkdownViewer
        {
            Width = 340,
            Height = 190,
            IsImagePreloadingEnabled = true,
            Text = "![A](a)\n\n![B](b)",
            Configuration = configuration,
        };
        var states = viewer.GetImageLoadStates();
        viewer.ImageLoadStatesChanged += (_, _) => states = viewer.GetImageLoadStates();
        this._window.Content = viewer;
        try
        {
            await WaitForReader(viewer);
            string State() => $"{string.Join(", ", calls)}, notified {string.Join(", ", states.Values)}, "
                              + $"actual {string.Join(", ", viewer.GetImageLoadStates().Values)}";
            await WaitFor(() => calls.Count == 1 && states.Values.Contains(MarkdownImageLoadState.Queued), State);
            options.MaxConcurrentLoads = 2;
            await WaitFor(() => states.Values.Count(state => state == MarkdownImageLoadState.Loading) == 2, State);
            Check(calls is ["a", "b"] && changes == 1 && other.ViewerImageLoading.MaxConcurrentLoads == 4, State());
            options.MaxConcurrentLoads = 1;
            await WaitFor(() => states.Values.Contains(MarkdownImageLoadState.Queued), State);
            Check(calls.Count == 2 && changes == 2, State());
        }
        finally
        {
            pending.TrySetCanceled();
            options.MaxConcurrentLoads = 1;
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ResourceDictionary))]
    private async Task ViewerImageHeight()
    {
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var sample = new Samples.MarkdownImageLoadingExample();
        var viewer = new MarkdownViewer
        {
            Text = "# Heading\n\n![Failed](failed) ![Pending](pending)\n\n" + string.Concat(Enumerable.Repeat("Paragraph.\n\n", 12)),
            Padding = new(0),
            IsImagePreloadingEnabled = true,
            ImagePreloadDistance = 1,
            RenderResources = (ResourceDictionary)sample.Resources["PostcardPlaceholders"],
            Configuration = new()
            {
                MeasureImage = _ => new(150, 60),
                OpenImageAsync = async (request, token) =>
                {
                    if (request.Address == "failed")
                    {
                        throw new FileNotFoundException();
                    }

                    await pending.Task.WaitAsync(token);
                    return ImageLogo();
                },
            },
        };
        var page = new ScrollViewer
        {
            Width = 400,
            Height = 200,
            Content = new StackPanel { Children = { new Border { Height = 500 }, viewer, new Border { Height = 300 } } },
        };
        this._window.Content = page;
        try
        {
            var reader = await WaitForReader(viewer);
            string State() => $"Page {page.VerticalOffset}, reader {reader.ScrollOffset} x {reader.ActualHeight}, "
                              + $"{string.Join(", ", viewer.GetImageLoadStates().Values)}, retry {reader.ImageRetryButtons.Count()}.";
            page.ChangeView(null, 330, null, true);
            await WaitFor(() => reader.ActualHeight is > 0 and <= 31
                                && viewer.GetImageLoadStates().Values.Contains(MarkdownImageLoadState.Failed)
                                && viewer.GetImageLoadStates().Values.Contains(MarkdownImageLoadState.Loading), State);
            Check(!reader.ImageRetryButtons.Any(), State());
            page.ChangeView(null, 480, null, true);
            await WaitFor(() => reader.ActualHeight >= 179 && reader.ImageRetryButtons.Any(button => button.ActualWidth > 0)
                                && Visuals<TextBlock>(viewer).Any(text => text.Text == "Fetching postcard" && text.ActualWidth > 0), State);
            Check(reader.ScrollOffset == 0, State());
            page.ChangeView(null, 330, null, true);
            await WaitFor(() => reader.ActualHeight <= 31 && !reader.ImageRetryButtons.Any()
                                && !Visuals<TextBlock>(viewer).Any(text => text.Text == "Fetching postcard"), State);
        }
        finally
        {
            pending.TrySetCanceled();
            // The x:Bind templates need their owning page while the viewer uses them.
            GC.KeepAlive(sample);
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ResourceDictionary))]
    private async Task ViewerImageReturn(bool bounded)
    {
        var pending = new TaskCompletionSource<Stream?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        var sample = new Samples.MarkdownImageLoadingExample();
        var viewer = new MarkdownViewer
        {
            Text = "![Postcard](photo)" + (bounded ? string.Concat(Enumerable.Repeat("\n\nParagraph.", 22)) : string.Empty),
            Height = bounded ? 440 : double.NaN,
            Padding = new(0),
            RenderResources = (ResourceDictionary)sample.Resources["PostcardPlaceholders"],
            Configuration = new()
            {
                ViewerImageLoading = new() { OffscreenBitmapLimitInBytes = 0 },
                MeasureImage = _ => new(150, 60),
                OpenImageAsync = (_, token) => ++calls == 1 ? Task.FromResult<Stream?>(ImageLogo()) : pending.Task.WaitAsync(token),
            },
        };
        var page = new ScrollViewer
        {
            Width = 400,
            Height = 200,
            Content = new StackPanel { Children = { viewer, new Border { Height = 500 } } },
        };
        this._window.Content = page;
        try
        {
            var reader = await WaitForReader(viewer);
            bool HasPlaceholder() => Visuals<TextBlock>(viewer).Any(text => text.Text == "Fetching postcard" && text.ActualWidth > 0);
            MarkdownImageLoadState Status() => viewer.GetImageLoadStates().Values.SingleOrDefault();
            string State() => $"Page {page.VerticalOffset}, reader {reader.ScrollOffset} x {reader.ActualHeight}, "
                              + $"requests {calls}, state {Status()}, placeholder {HasPlaceholder()}.";
            await WaitFor(() => Status() == MarkdownImageLoadState.Ready && !HasPlaceholder(), State);
            var height = reader.ActualHeight;
            page.ChangeView(null, 300, null, true);
            await WaitFor(() => Status() == MarkdownImageLoadState.Evicted, State);
            await CollectGarbageAsync();
            page.ChangeView(null, 0, null, true);
            await WaitFor(() => Status() == MarkdownImageLoadState.Loading && HasPlaceholder(), State);
            Check(reader.ScrollOffset == 0 && reader.ActualHeight == height && calls == 2, State());
            Check(Visuals<TextBlock>(viewer).Any(text => text.Text == "Postcard"), "The reloaded template lost its image label.");
        }
        finally
        {
            pending.TrySetCanceled();
            // The x:Bind templates need their owning page while the viewer uses them.
            GC.KeepAlive(sample);
        }
    }

    private static string ImageRetryName(string label) => $"{WinUIResourceStrings.Get("RecoveryRetry")}, {label}";

    private async Task ViewerImageFocus()
    {
        var viewer = new MarkdownViewer
        {
            Width = 320,
            Height = 140,
            Padding = new(0),
            Text = "![First](one)\n\n![Second](two)",
            IsImagePreloadingEnabled = true,
            Configuration = new()
            {
                MeasureImage = _ => new(200, 190),
                OpenImageAsync = (_, _) => throw new FileNotFoundException(),
            },
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        var scroll = ViewerScroll(viewer);
        var target = reader.Layout!.Boxes[1].Bounds.Top + 1;
        var restored = false;
        string State() => $"Offset {scroll.VerticalOffset} of {target}, focus restored {restored}, "
                          + $"retry: {string.Join(", ", reader.ImageRetryButtons.Select(AutomationProperties.GetName))}";
        await WaitFor(() => viewer.GetImageLoadStates().Values.Count(state => state == MarkdownImageLoadState.Failed) == 2
                            && scroll.ScrollableHeight >= target && reader.ImageRetryButtons.Any(button => button.ActualWidth > 0), State);
        var first = reader.ImageRetryButtons.Single();
        Check(AutomationProperties.GetName(first) == ImageRetryName("First") && first.Focus(FocusState.Keyboard), State());
        reader.Input.GotFocus += (_, _) => restored = true;
        Check(scroll.ChangeView(null, target, null, true), State());
        await WaitFor(() => restored && reader.ImageRetryButtons.Any(button => AutomationProperties.GetName(button) == ImageRetryName("Second")), State);
        // Allow a caret reveal requested by GotFocus to reach the scroll viewer.
        await Task.Delay(150);
        Check(Math.Abs(scroll.VerticalOffset - target) < 1 && reader.ImageRetryButtons.Count() == 1, State());
        var second = reader.ImageRetryButtons.Single();
        Check(AutomationProperties.GetName(second) == ImageRetryName("Second") && !ReferenceEquals(first, second)
              && second.FocusState == FocusState.Unfocused && reader.Input.FocusState != FocusState.Unfocused,
            $"Focus moved to a different retry action. {State()}");

        // A later deliberate return to the document must reveal the caret normally.
        var focused = false;
        second.GotFocus += (_, _) => focused = true;
        Check(second.Focus(FocusState.Keyboard), State());
        await WaitFor(() => focused && Equals(FocusManager.GetFocusedElement(viewer.XamlRoot), second), State);
        Check(reader.FocusDocument(), State());
        await WaitFor(() => scroll.VerticalOffset < 1 && Equals(FocusManager.GetFocusedElement(viewer.XamlRoot), reader.Input), State);
    }

    private async Task ViewerImageRetryOrder()
    {
        var middle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var viewer = new MarkdownViewer
        {
            Width = 400,
            Height = 300,
            Padding = new(0),
            Text = "![First](one)\n\n![Second](two)\n\n![Third](three)",
            Configuration = new()
            {
                MeasureImage = _ => new(160, 50),
                OpenImageAsync = async (request, token) =>
                {
                    if (request.Address == "two")
                    {
                        await middle.Task.WaitAsync(token);
                    }

                    throw new FileNotFoundException();
                },
            },
        };
        var before = new Button();
        var page = new StackPanel { Children = { before, viewer } };
        var original = ToolkitLocalization.StringResourceLoader;
        var strings = new ImageStrings { Retry = "Erneut versuchen" };
        try
        {
            ToolkitLocalization.StringResourceLoader = strings;
            this._window.Content = page;
            var reader = await WaitForReader(viewer);
            var navigation = new FindNextElementOptions { SearchRoot = page };
            string State() => $"Retry buttons: {string.Join(", ", reader.ImageRetryButtons.Select(AutomationProperties.GetName))}.";
            async Task Move(FocusNavigationDirection direction, string expected)
            {
                var moved = await FocusManager.TryMoveFocusAsync(direction, navigation);
                var focused = FocusManager.GetFocusedElement(viewer.XamlRoot) as Button;
                var name = focused is null ? null : AutomationProperties.GetName(focused);
                Check(moved.Succeeded && name == expected, $"{direction} reached '{name}' instead of '{expected}'. {State()}");
            }

            await WaitFor(() => reader.ImageRetryButtons.Count(button => button.ActualWidth > 0) == 2, State);
            var firstName = $"{strings.Retry}, First";
            var secondName = $"{strings.Retry}, Second";
            var thirdName = $"{strings.Retry}, Third";
            var first = reader.ImageRetryButtons.Single(button => AutomationProperties.GetName(button) == firstName);
            Check(first.Focus(FocusState.Keyboard), State());
            middle.SetResult();
            await WaitFor(() => reader.ImageRetryButtons.Count(button => button.ActualWidth > 0) == 3, State);
            Check(Equals(FocusManager.GetFocusedElement(viewer.XamlRoot), first), State());
            var actions = ReaderPeer(reader).GetChildren().Where(peer => peer.GetAutomationId() == "RetryImage")
                .Select(peer => peer.GetName()).ToArray();
            Check(actions.SequenceEqual(new[] { firstName, secondName, thirdName }), $"Automation order: {string.Join(", ", actions)}.");
            Check(before.Focus(FocusState.Keyboard), State());
            await Move(FocusNavigationDirection.Next, firstName);
            await Move(FocusNavigationDirection.Next, secondName);
            await Move(FocusNavigationDirection.Next, thirdName);
            await Move(FocusNavigationDirection.Previous, secondName);
            await Move(FocusNavigationDirection.Previous, firstName);
        }
        finally
        {
            ToolkitLocalization.StringResourceLoader = original;
            middle.TrySetCanceled();
        }
    }

    private async Task ViewerImageSlots()
    {
        foreach (var fail in new[] { false, true })
        {
            var calls = new List<string>();
            var viewer = new MarkdownViewer
            {
                Width = 420,
                Height = 180,
                Padding = new(0),
                Text = "![A](a) ![B](b)\n\n![Cover](cover)\n\n![Next](next) ![D](d) ![E](e) ![F](f)",
                Configuration = new()
                {
                    ViewerImageLoading = new() { OffscreenBitmapLimitInBytes = 65536 },
                    MeasureImage = layout => layout.Image.Label == "Cover" ? new(320, 260) : new(42, 32),
                    OpenImageAsync = (request, _) =>
                    {
                        calls.Add(request.Address);
                        return fail && request.Address is "a" or "b"
                            ? throw new FileNotFoundException()
                            : Task.FromResult<Stream?>(ImageLogo());
                    },
                },
            };
            this._window.Content = viewer;
            var reader = await WaitForReader(viewer);
            string State() => $"Requests {string.Join(", ", calls)}, {string.Join(", ", viewer.GetImageLoadStates().Values)}.";
            await WaitFor(() => viewer.GetImageLoadStates().Values.Count(state =>
                state is MarkdownImageLoadState.Ready or MarkdownImageLoadState.Failed) == 3, State);
            var destination = reader.Layout!.Boxes[1].Bounds.Top + 1;
            ViewerScroll(viewer).ChangeView(null, destination, null, true);
            await WaitFor(() => Math.Abs(reader.ScrollOffset - destination) < 1, State);

            viewer.IsImagePreloadingEnabled = true;
            await WaitFor(() => calls.Contains("f") && !viewer.GetImageLoadStates().Values.Contains(MarkdownImageLoadState.Loading), State);
            viewer.Configuration!.ViewerImageLoading.OffscreenBitmapLimitInBytes = 0;
            await WaitFor(() => viewer.GetImageLoadStates().Values.Count(state => state == MarkdownImageLoadState.Ready) == 3, State);
            viewer.ImagePreloadDistance = 2.5;
            await Task.Delay(150);
            var retained = viewer.GetImageLoadStates().Where(pair => pair.Value == MarkdownImageLoadState.Ready);
            Check(retained.Select(pair => pair.Key.Url).ToHashSet().SetEquals(new[] { "cover", "next", "d" }), State());
            Check(calls is ["a", "b", "cover", "next", "d", "e", "f"], State());
        }
    }

    private static Stream ViewerPhoto() => File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Assets", "Markdown", "RedSquirrel.jpg"));

    private async Task ViewerImageDecode()
    {
        var calls = new List<MarkdownImageRequest>();
        var viewer = new MarkdownViewer
        {
            Width = 320,
            Height = 200,
            Padding = new(0),
            Text = "Text ![Inline](inline) and ![Shared](shared).\n\n| Cell |\n| --- |\n| ![Cell](cell) |\n\n"
                   + "<img src='fixed' width='96' alt='Fixed'>\n\n![Shared](shared)",
            IsImagePreloadingEnabled = true,
            ImagePreloadDistance = 6,
            Configuration = new()
            {
                OpenImageAsync = (request, _) =>
                {
                    calls.Add(request);
                    return Task.FromResult<Stream?>(ViewerPhoto());
                },
            },
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        var scale = viewer.XamlRoot.RasterizationScale;
        var pictures = ReaderPictures(reader);
        double Width(string label) => reader.LoadedImage(pictures.First(p => p.Image.Label == label).Image)?.SizeInPixels.Width ?? 0;
        string State() => $"Requests {string.Join(", ", calls)}. " + string.Join(", ", pictures.Select(p => $"{p.Image.Label} {Width(p.Image.Label)}"));
        await WaitFor(() => viewer.GetImageLoadStates().Values.Count(state => state == MarkdownImageLoadState.Ready) == 4, State);
        bool Requested(string address, int width, int height) => calls.Any(r => r.Address == address
            && r.DesiredPixelWidth == Math.Ceiling(width * scale) && r.DesiredPixelHeight == Math.Ceiling(height * scale));
        Check(Requested("inline", 240, 34) && Requested("cell", 240, 20) && Requested("fixed", 96, 0)
              && Requested("shared", 320, 0), State());
        Check(Width("Inline") == Math.Round(34 * scale * 1280 / 1070)
              && Width("Cell") == Math.Round(20 * scale * 1280 / 1070)
              && Width("Fixed") == Math.Round(96 * scale)
              && Width("Shared") == Math.Min(1280, Math.Round(320 * scale)), State());
        var scroll = ViewerScroll(viewer);
        string ScrollState() => $"Offset {reader.ScrollOffset} of {scroll.ScrollableHeight}, last picture {ReaderPictures(reader)[^1].Size}.";
        // Ready can precede the layout pass that replaces the placeholder and updates the scroll extent.
        await WaitFor(() => scroll.ScrollableHeight > 100 && ReaderPictures(reader)[^1].Size.Width > 250, ScrollState);
        scroll.ChangeView(null, scroll.ScrollableHeight, null, true);
        await WaitFor(() => reader.ScrollOffset > 100 && ReaderPictures(reader)[^1].Size.Width > 250, ScrollState);
        Check(calls.Count == 4, State());

        Size? intrinsic = null;
        viewer.Configuration.MeasureImage = layout =>
        {
            intrinsic = layout.IntrinsicSize;
            return new(96, 80);
        };
        viewer.Text = "![Custom](custom)";
        await WaitForReader(viewer);
        await WaitFor(() => ReaderPictures(reader) is [{ Image.Label: "Custom" } custom]
                            && reader.LoadedImage(custom.Image)?.SizeInPixels.Width == Math.Round(96 * scale)
                            && intrinsic == new Size(1280, 1070), () => $"Custom intrinsic {intrinsic}, calls {string.Join(", ", calls)}");
        Check(Requested("custom", 96, 80), State());
    }

    private static async Task<Stream> ViewerThumbnailAsync(uint width, uint height, CancellationToken token)
    {
        using var encoded = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, encoded);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, width, height, 96, 96, new byte[width * height * 4]);
        await encoder.FlushAsync();
        encoded.Seek(0);
        var stream = new MemoryStream();
        await encoded.AsStreamForRead().CopyToAsync(stream, token);
        stream.Position = 0;
        return stream;
    }

    private async Task ViewerImageRequestSize()
    {
        var calls = new List<(int Width, int Height)>();
        var viewer = new MarkdownViewer
        {
            Height = 180,
            MaxContentWidth = 128,
            Padding = new(0),
            Text = "![Photo](photo)",
            Configuration = new()
            {
                OpenImageAsync = async (request, token) =>
                {
                    var (_, address, _, _, _) = request;
                    Check(address == request.Image.Url, "The requested image address changed.");
                    calls.Add((request.DesiredPixelWidth, request.DesiredPixelHeight));
                    if (request.DesiredPixelWidth == 0)
                    {
                        return ViewerPhoto();
                    }

                    // Simulate a server that returns a resized image and caps its largest variant.
                    var limit = address == "custom" ? 96 : Math.Ceiling(192 * this._window.Content.XamlRoot.RasterizationScale);
                    var width = (uint)Math.Min(request.DesiredPixelWidth, limit);
                    return await ViewerThumbnailAsync(width, width / 2, token);
                },
            },
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        var image = ReaderPictures(reader).Single().Image;
        int Pixels(int width) => (int)Math.Ceiling(width * viewer.XamlRoot.RasterizationScale);
        double Width() => reader.LoadedImage(image)?.SizeInPixels.Width ?? 0;
        string State() => $"Size hints {string.Join(", ", calls)}, decoded width {Width()}.";
        await WaitFor(() => Width() == Pixels(128), State);
        Check(calls.Count == 1 && calls[0] == (Pixels(128), 0), State());
        for (var width = 144; width < 256; width += 16)
        {
            viewer.MaxContentWidth = width;
            await Task.Delay(45);
            Check(calls.Count == 1 && Width() == Pixels(128), State());
        }

        viewer.MaxContentWidth = 256;
        await WaitFor(() => Width() == Pixels(192), State);
        viewer.RefreshRendering();
        await Task.Delay(350);
        Check(calls.Count == 2 && calls[1] == (Pixels(256), 0), State());
        viewer.MaxContentWidth = double.PositiveInfinity;
        await WaitFor(() => Width() == 1280, State);
        Check(calls.Count == 3 && calls[^1] == (0, 0), State());

        // The returned image can have the same dimensions as the host's fixed layout.
        calls.Clear();
        viewer.Configuration.MeasureImage = _ => new(96, 48);
        viewer.Text = "![Custom](custom)";
        await WaitFor(() => ReaderPictures(reader) is [{ Image.Label: "Custom" } custom]
                            && reader.LoadedImage(custom.Image) is not null, State);
        await Task.Delay(350);
        Check(calls.Count == 1 && calls[0] == (Pixels(96), Pixels(48)), State());
    }

    private async Task ViewerImageResolution()
    {
        var calls = 0;
        var viewer = new MarkdownViewer
        {
            MaxContentWidth = 160,
            Height = 180,
            Padding = new(0),
            Text = "![Photo](photo)",
            Configuration = new()
            {
                OpenImageAsync = (_, _) => ++calls == 2 ? throw new IOException() : Task.FromResult<Stream?>(ViewerPhoto()),
            },
        };
        var host = new Grid { Width = 120, Children = { viewer } };
        this._window.Content = host;
        var reader = await WaitForReader(viewer);
        var image = ReaderPictures(reader).Single().Image;
        var scale = viewer.XamlRoot.RasterizationScale;
        double Width() => reader.LoadedImage(image)?.SizeInPixels.Width ?? 0;
        string State() => $"Requests {calls}, pixels {Width()}, layout {ReaderPictures(reader).Single().Size}, scale {scale}.";
        await WaitFor(() => Width() == Math.Round(160 * scale), State);
        var initial = reader.LoadedImage(image);
        host.Width = 380;
        await WaitFor(() => ReaderPictures(reader).Single().Size.Width >= 159, State);
        Check(calls == 1 && ReferenceEquals(initial, reader.LoadedImage(image)), State());

        viewer.MaxContentWidth = 280;
        await WaitFor(() => calls == 2 && viewer.GetImageLoadStates()[image] == MarkdownImageLoadState.Ready, State);
        await Task.Delay(150);
        Check(calls == 2 && ReferenceEquals(initial, reader.LoadedImage(image)) && !reader.IsImageUnavailable(image), State());
        viewer.RefreshRendering();
        await WaitFor(() => Width() == Math.Round(280 * scale), State);
        Check(calls == 3, State());

        viewer.MaxContentWidth = double.PositiveInfinity;
        viewer.Configuration.MeasureImage = layout => layout.DefaultSize;
        viewer.Text = "![Resizable](resizable)";
        await WaitForReader(viewer);
        await WaitFor(() => ReaderPictures(reader) is [{ Image.Label: "Resizable" } picture]
                            && reader.LoadedImage(picture.Image)?.SizeInPixels.Width == 1280, State);
    }

    private async Task ViewerImageQueuedSvg()
    {
        const string svg = "<svg xmlns='http://www.w3.org/2000/svg' width='48' height='16'><rect width='48' height='16'/></svg>";
        var pending = new TaskCompletionSource<Stream?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var viewer = new MarkdownViewer
        {
            Width = 340,
            Height = 280,
            Text = "![Vector](vector.svg)\n\n![Held](held)",
            Configuration = new()
            {
                ViewerImageLoading = new() { MaxConcurrentLoads = 1 },
                MeasureImage = _ => new(120, 60),
                OpenImageAsync = (request, token) => request.Address == "held"
                    ? pending.Task.WaitAsync(token)
                    : Task.FromResult<Stream?>(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(svg))),
            },
        };
        var states = viewer.GetImageLoadStates();
        viewer.ImageLoadStatesChanged += (_, _) => states = viewer.GetImageLoadStates();
        this._window.Content = viewer;
        try
        {
            var reader = await WaitForReader(viewer);
            var vector = ReaderPictures(reader)[0].Image;
            string State() => $"Vector notified {states.GetValueOrDefault(vector)}, actual {viewer.GetImageLoadStates().GetValueOrDefault(vector)}, "
                              + $"bitmap {reader.LoadedImage(vector) is not null}.";
            await WaitFor(() => states.GetValueOrDefault(vector) == MarkdownImageLoadState.Ready
                                && states.Values.Contains(MarkdownImageLoadState.Loading), State);

            // The held image prevents a new load from announcing the change for us.
            viewer.Configuration.MeasureImage = _ => new(126, 63);
            await WaitFor(() => states.GetValueOrDefault(vector) == MarkdownImageLoadState.Queued, State);
            Check(reader.LoadedImage(vector) is null && viewer.GetImageLoadStates()[vector] == MarkdownImageLoadState.Queued, State());
            pending.TrySetResult(ImageLogo());
            await WaitFor(() => states.Values.Count(state => state == MarkdownImageLoadState.Ready) == 2, State);
        }
        finally
        {
            pending.TrySetCanceled();
        }
    }

    private async Task ViewerImageQueuedTheme(bool fail)
    {
        var pending = new TaskCompletionSource<Stream?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = new List<string>();
        var loading = (DataTemplate)this.Resources["WaitingForImage"];
        var viewer = new MarkdownViewer
        {
            Width = 340,
            Height = 240,
            RequestedTheme = ElementTheme.Light,
            RenderResources = new() { ["ImageLoadingTemplate"] = loading },
            Text = "<picture><source media='(prefers-color-scheme: dark)' srcset='dark.png'>"
                   + "<img src='light.png' alt='Cover'></picture>\n\n![Held](held)",
            Configuration = new()
            {
                ViewerImageLoading = new() { MaxConcurrentLoads = 1 },
                MeasureImage = _ => new(120, 60),
                OpenImageAsync = (request, token) =>
                {
                    calls.Add(request.Address);
                    return request.Address switch
                    {
                        "held" => pending.Task.WaitAsync(token),
                        "light.png" when fail => throw new FileNotFoundException(),
                        _ => Task.FromResult<Stream?>(ImageLogo()),
                    };
                },
            },
        };
        var states = viewer.GetImageLoadStates();
        viewer.ImageLoadStatesChanged += (_, _) => states = viewer.GetImageLoadStates();
        this._window.Content = viewer;
        try
        {
            var reader = await WaitForReader(viewer);
            var cover = ReaderPictures(reader)[0].Image;
            var light = fail ? MarkdownImageLoadState.Failed : MarkdownImageLoadState.Ready;
            bool LoadingCover() => Visuals<ContentPresenter>(reader).Any(p =>
                p.ContentTemplate == loading && Equals(p.Content, cover) && p.ActualWidth > 0);
            bool ShowsLight() => states.GetValueOrDefault(cover) == light && reader.ImageRetryButtons.Any() == fail
                                 && (reader.LoadedImage(cover) is null) == fail && !LoadingCover();
            string State() => $"{string.Join(", ", calls)}, notified {states.GetValueOrDefault(cover)}, "
                              + $"status {reader.ImageItemStatus(cover)}, retry {reader.ImageRetryButtons.Any()}, "
                              + $"bitmap {reader.LoadedImage(cover) is not null}, loading template {LoadingCover()}.";
            await WaitFor(() => ShowsLight() && states.Values.Contains(MarkdownImageLoadState.Loading), State);
            var first = reader.LoadedImage(cover);
            viewer.RequestedTheme = ElementTheme.Dark;
            await WaitFor(() => states.GetValueOrDefault(cover) == MarkdownImageLoadState.Queued && reader.LoadedImage(cover) is null
                                && reader.ImageItemStatus(cover) == WinUIResourceStrings.Get("ImageLoading")
                                && !reader.ImageRetryButtons.Any() && LoadingCover(), State);
            viewer.RequestedTheme = ElementTheme.Light;
            await WaitFor(ShowsLight, State);
            Check(calls is ["light.png", "held"] && ReferenceEquals(first, reader.LoadedImage(cover)), State());
            viewer.RequestedTheme = ElementTheme.Dark;
            await WaitFor(() => states.GetValueOrDefault(cover) == MarkdownImageLoadState.Queued, State);
            pending.SetResult(ImageLogo());
            await WaitFor(() => states.GetValueOrDefault(cover) == MarkdownImageLoadState.Ready && !LoadingCover(), State);
            Check(calls is ["light.png", "held", "dark.png"] && !reader.ImageRetryButtons.Any(), State());
        }
        finally
        {
            pending.TrySetCanceled();
        }
    }

    private async Task ViewerImageQueuedUpgrade()
    {
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = new List<string>();
        var viewer = new MarkdownViewer
        {
            Width = 400,
            Height = 400,
            Padding = new(0),
            MaxContentWidth = 96,
            Text = "![First](first)\n\n![Second](second)",
            Configuration = new()
            {
                ViewerImageLoading = new() { MaxConcurrentLoads = 1 },
                MeasureImage = layout => layout.Image.Label == "Second" && layout.AvailableWidth <= 120 ? new(96, 80) : layout.DefaultSize,
                OpenImageAsync = async (request, token) =>
                {
                    calls.Add(request.Address);
                    if (calls.Count == 3)
                    {
                        await pending.Task.WaitAsync(token);
                    }

                    return ViewerPhoto();
                },
            },
        };
        var states = viewer.GetImageLoadStates();
        viewer.ImageLoadStatesChanged += (_, _) => states = viewer.GetImageLoadStates();
        this._window.Content = viewer;
        await WaitForReader(viewer);
        string State() => $"{string.Join(", ", calls)}, notified {string.Join(", ", states.Values)}, "
                          + $"actual {string.Join(", ", viewer.GetImageLoadStates().Values)}";
        bool BothReady() => states.Values.Count(state => state == MarkdownImageLoadState.Ready) == 2;
        await WaitFor(BothReady, State);
        try
        {
            // The held request leaves only the queued image changing state on subsequent resizes.
            for (var i = 0; i < 2; i++)
            {
                viewer.MaxContentWidth = 160;
                await WaitFor(() => calls.Count == 3 && states.Values.Contains(MarkdownImageLoadState.Queued), State);
                viewer.MaxContentWidth = 120;
                await WaitFor(() => states.Values.Contains(MarkdownImageLoadState.Ready), State);
            }
        }
        finally
        {
            pending.TrySetResult();
        }

        await WaitFor(BothReady, State);
        Check(calls is ["first", "second", "first"], State());
        viewer.MaxContentWidth = 192;
        await Task.Delay(70);
        viewer.Text = "No more pictures.";
        await Task.Delay(350);
        Check(calls.Count == 3, State());
    }

    private async Task ViewerImagePreloadBudget()
    {
        const int logoBytes = 50 * 50 * 4;
        foreach (var (budget, count) in new[] { (0, 6), (logoBytes, 8), (logoBytes - 1, 8) })
        {
            var calls = new List<string>();
            var viewer = new MarkdownViewer
            {
                Width = 340,
                Height = 140,
                Padding = new(0),
                IsImagePreloadingEnabled = true,
                ImagePreloadDistance = 16,
                Text = string.Join("\n\n", Enumerable.Range(0, count).Select(i => $"![Photo {i}]({i})")),
                Configuration = new()
                {
                    ViewerImageLoading = new() { OffscreenBitmapLimitInBytes = budget },
                    MeasureImage = _ => new(220, 180),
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
            string State() => $"Budget {budget}, calls {string.Join(", ", calls)}, {string.Join(", ", viewer.GetImageLoadStates().Values)}.";
            var initial = viewer.GetImageLoadStates();
            Check(initial.GetValueOrDefault(images[^1].Image) == MarkdownImageLoadState.NotRequested, State());
            var ahead = 2 + budget / logoBytes;
            for (var index = 0; index < count; index++)
            {
                var offset = reader.Layout!.Boxes[index].Bounds.Top + 1;
                scroll.ChangeView(null, offset, null, true);
                var last = Math.Min(index + ahead, count - 1);
                await WaitFor(() => Math.Abs(reader.ScrollOffset - offset) < 1
                                    && images[index..(last + 1)].All(picture => reader.LoadedImage(picture.Image) is not null), State);
                Check(calls.Count == last + 1, State());
            }

            Check(calls.SequenceEqual(Enumerable.Range(0, count).Select(i => i.ToString())) && !initial.ContainsKey(images[^1].Image), State());
        }
    }

    private async Task ViewerImageLocalization()
    {
        var viewer = new MarkdownViewer
        {
            Width = 400,
            Height = 250,
            Text = "![First](first)",
            Configuration = new()
            {
                MeasureImage = _ => new(240, 90),
                OpenImageAsync = (_, _) => throw new FileNotFoundException(),
            },
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        await WaitFor(() => reader.ImageRetryButtons.Any(button => button.ActualWidth > 0), () => "Missing retry button.");
        var fallback = Visuals<MarkdownImageFallback>(viewer).Single();
        var button = reader.ImageRetryButtons.Single();
        var original = ToolkitLocalization.StringResourceLoader;
        try
        {
            var strings = new ImageStrings();
            ToolkitLocalization.StringResourceLoader = strings;
            CheckStrings();
            strings.Caption = "Cannot display image";
            strings.Retry = "Reload";
            ToolkitLocalization.InvalidateStringResources();
            CheckStrings();

            void CheckStrings()
            {
                var name = $"{strings.Retry}, First";
                var description = $"{strings.Caption}\nFirst\nfirst";
                Check(Visuals<TextBlock>(fallback).Any(text => text.Text == strings.Caption)
                      && AutomationProperties.GetName(fallback) == description && ToolTipService.GetToolTip(fallback) as string == description
                      && AutomationProperties.GetName(button) == name && ToolTipService.GetToolTip(button) as string == name,
                    $"Stale image warning: {AutomationProperties.GetName(fallback)}, retry: {AutomationProperties.GetName(button)}.");
            }
        }
        finally
        {
            ToolkitLocalization.StringResourceLoader = original;
        }
    }

    private sealed class ImageStrings : IStringResourceLoader
    {
        public string Caption { get; set; } = "Image missing";

        public string Retry { get; set; } = "Try again";

        public string? GetString(string catalogName, string key) => key switch
        {
            "ImageUnavailable" => this.Caption,
            "RecoveryRetry" => this.Retry,
            _ => null,
        };
    }

    private async Task ViewerImageBadge()
    {
        var requests = 0;
        var viewer = new MarkdownViewer
        {
            Width = 320,
            Height = 160,
            Text = "Link [![Badge](badge)](#details) here.\n\n## Details",
            Configuration = new()
            {
                MeasureImage = _ => new(34, 34),
                OpenImageAsync = (_, _) => ++requests == 1 ? throw new FileNotFoundException() : Task.FromResult<Stream?>(ImageLogo()),
            },
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        await WaitFor(() => Visuals<MarkdownImageFallback>(viewer).Any(item => item.ActualWidth == 34), () => "Missing linked badge.");
        var warning = Visuals<MarkdownImageFallback>(viewer).Single();
        Check(!warning.IsHitTestVisible && !reader.ImageRetryButtons.Any(), "Retry covered the compact link.");
        var layout = reader.Layout!;
        var bounds = layout.ImageBounds(layout.Boxes[0].Part, ReaderPictures(reader)[0].Start)!.Value;
        var menu = reader.ContextMenuAt(new(bounds.X + 17, bounds.Y + 17))!;
        var commands = menu.Items.OfType<MenuFlyoutItem>().ToDictionary(AutomationProperties.GetAutomationId);
        Check(commands.ContainsKey("CanvasOpenLink") && commands.ContainsKey("RecoveryRetry"), "Missing open link or retry command.");
        Invoke(commands["RecoveryRetry"]);
        await WaitFor(() => requests == 2 && !Visuals<MarkdownImageFallback>(viewer).Any(), () => "The badge did not retry.");
    }
}
