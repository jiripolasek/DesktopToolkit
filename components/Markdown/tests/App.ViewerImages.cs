// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task GalleryImageLoading()
    {
        var sample = new Samples.MarkdownImageLoadingExample { Width = 530 };
        var viewer = (MarkdownViewer)sample.FindName("Viewer");
        var preload = (ToggleSwitch)sample.FindName("Preload");
        var distance = (Slider)sample.FindName("Distance");
        var delay = (ComboBox)sample.FindName("Delay");
        var lake = (TextBlock)sample.FindName("LakeState");
        var coast = (TextBlock)sample.FindName("CoastState");
        var harbor = (TextBlock)sample.FindName("HarborState");
        var island = (TextBlock)sample.FindName("IslandState");
        var showLake = (HyperlinkButton)sample.FindName("ShowLake");
        var showCoast = (HyperlinkButton)sample.FindName("ShowCoast");
        var showHarbor = (HyperlinkButton)sample.FindName("ShowHarbor");
        var showIsland = (HyperlinkButton)sample.FindName("ShowIsland");
        var restart = (Button)sample.FindName("Restart");
        this._window.Content = new StackPanel { Children = { sample, sample.TakeSampleControls() } };
        var reader = await WaitForReader(viewer);
        var pictures = ReaderPictures(reader);
        var first = pictures[0].Image;
        var second = pictures[1].Image;

        double CoastTop() => reader.Layout!.Boxes.Single(box => box.RealizedPictures?.Any(p => p.Image == second) == true).Bounds.Top;

        string State() => $"Lake {lake.Text}, coast {coast.Text}, harbor {harbor.Text}, island {island.Text}, "
                          + $"offset {reader.ScrollOffset}, diagnostics {viewer.Diagnostics.Count}.";

        await WaitFor(() => lake.Text == "Loading...", State);
        Check(CoastTop() > 2 * viewer.ActualHeight && CoastTop() < 3 * viewer.ActualHeight,
            $"Expected the coast in the second viewport below the lake, got {CoastTop()}.");
        Check(!viewer.IsImagePreloadingEnabled && !distance.IsEnabled && distance.Value == 2
              && coast.Text == "Not requested" && delay.SelectedIndex == 1, State());
        delay.SelectedIndex = 0;
        await WaitFor(() => reader.LoadedImage(first) is not null, State, TimeSpan.FromSeconds(5));
        Check(coast.Text == "Not requested" && reader.LoadedImage(second) is null, State());
        Invoke(showCoast);
        await WaitFor(() => reader.ScrollOffset > 100 && coast.Text == "Loading...", State);
        Check(reader.LoadedImage(second) is null, "The on-demand run skipped the second placeholder.");

        preload.IsOn = true;
        await WaitFor(
            () => viewer.IsImagePreloadingEnabled && reader.ScrollOffset < 20 && lake.Text == "Loading..." && coast.Text == "Loading...",
            State);
        Check(reader.LoadedImage(first) is null, "Changing modes kept a cached image.");
        await WaitFor(() => reader.LoadedImage(first) is not null && reader.LoadedImage(second) is not null, State, TimeSpan.FromSeconds(5));
        Check(harbor.Text == "Not requested" && island.Text == "Not requested", State());
        var ready = reader.LoadedImage(second);
        Check(distance.IsEnabled, "Turning on preloading did not enable the slider.");
        distance.Value = 4;
        await WaitFor(() => viewer.ImagePreloadDistance == 4 && harbor.Text == "Loading...", State);
        distance.Value = 1.25;
        await WaitFor(() => viewer.ImagePreloadDistance == 1.25 && harbor.Text == "Not requested", State);
        Check(ReferenceEquals(ready, reader.LoadedImage(second)), "Shortening the distance cleared an already loaded image.");
        distance.Value = 2;
        Invoke(showCoast);
        await WaitFor(() => reader.ScrollOffset > 100 && harbor.Text == "Loading...", State);
        Check(coast.Text == "Ready" && ReferenceEquals(ready, reader.LoadedImage(second)), "The viewer reloaded a preloaded image.");
        distance.Value = 0;
        await WaitFor(() => harbor.Text == "Not requested" && island.Text == "Not requested", State);
        Check(reader.ScrollOffset > 100 && viewer.IsImagePreloadingEnabled, "Zero reset the position or the toggle.");
        distance.Value = 2;
        await WaitFor(() => harbor.Text == "Loading...", State);
        Invoke(showLake);
        await WaitFor(() => reader.ScrollOffset < 20 && harbor.Text == "Not requested" && island.Text == "Not requested", State);
        Invoke(showHarbor);
        await WaitFor(() => reader.ScrollOffset > CoastTop() && pictures.All(p => reader.LoadedImage(p.Image) is not null),
            State, TimeSpan.FromSeconds(5));
        var offset = reader.ScrollOffset;
        Invoke(showIsland);
        await WaitFor(() => reader.ScrollOffset > offset + 100 && island.Text == "Ready", State);

        Invoke(restart);
        await WaitFor(() => reader.ScrollOffset < 20 && lake.Text == "Loading..." && coast.Text == "Loading...", State);
        sample.Width = 300;
        preload.IsOn = false;
        await WaitFor(() => viewer.ActualWidth == 300 && reader.LoadedImage(first) is not null, State, TimeSpan.FromSeconds(5));
        Check(coast.Text == "Not requested" && reader.LoadedImage(second) is null && viewer.Diagnostics.Count == 0, State());
        preload.IsOn = true;
        await WaitFor(() => coast.Text == "Loading...", () => $"Coast at {CoastTop()} on narrow layout. {State()}");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ResourceDictionary))]
    private async Task ViewerImagePlaceholders()
    {
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var requests = 0;
        var sample = new Samples.MarkdownImageLoadingExample();
        var viewer = new MarkdownViewer
        {
            Width = 340,
            Height = 240,
            Text = "<img src='photo' alt='Northern coast' width='224' height='64'>\n\n"
                   + "Inline <img src='icon' alt='Map' width='18' height='18'> icon\n\n![Forest](forest)",
            Configuration = new()
            {
                OpenImageAsync = async (request, token) =>
                {
                    requests++;
                    await pending.Task.WaitAsync(token);
                    return request.Address != "icon" ? File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Assets", "StoreLogo.png"))
                        : throw new IOException();
                },
            },
        };
        this._window.Content = viewer;
        try
        {
            var reader = await WaitForReader(viewer);
            await WaitFor(() => requests == 3, () => "The viewer did not request all visible images.");
            var images = ReaderPictures(reader);
            var photo = images[0].Image;
            var icon = images[1].Image;
            Check(images[2].Size == new Size(208, 48), "The unsized image left no room for its alt text.");
            Check(!Visuals<MarkdownImageFallback>(viewer).Any()
                  && ReaderPeer(reader).Nodes.Any(node => node.GetName() == photo.Label && node.GetItemStatus() == "Loading image"),
                "A pending image lost its label or its loading status.");

            foreach (var theme in new[] { ElementTheme.Light, ElementTheme.Dark })
            {
                viewer.RequestedTheme = theme;
                await WaitForReader(viewer);
                var layout = reader.Layout!;
                using var pixels = RenderLinkSample(reader, reader.LoadedImage);
                var large = layout.ImageBounds(layout.Boxes[0].Part, images[0].Start)!.Value;
                var small = layout.ImageBounds(layout.Boxes[1].Part, images[1].Start)!.Value;
                Check(large.Width == 224 && large.Height == 64 && small.Width == 18 && small.Height == 18,
                    "The placeholders changed the authored dimensions.");
                Check(pixels.GetPixelColors((int)large.X + 34, (int)large.Y, 180, 64).Any(pixel => pixel.A > 100)
                      && pixels.GetPixelColors((int)small.X + 1, (int)small.Y + 1, 16, 16).Any(pixel => pixel.A > 100),
                    $"The {theme} placeholder was missing its alt text or compact icon.");
            }

            var templates = (ResourceDictionary)sample.Resources["PostcardPlaceholders"];
            await CollectGarbageAsync();
            viewer.Configuration!.Theme = templates;
            int CustomLoading() => Visuals<TextBlock>(viewer).Count(block => block.Text == "Fetching postcard" && block.ActualWidth > 0);
            await WaitFor(() => CustomLoading() == 2, () => "Expected templates on both large images and a compact inline indicator.");
            Check(!Visuals<TextBlock>(viewer).Any(block => block.Text == "Map" && block.ActualWidth > 0),
                "A full loading template covered the inline image.");

            pending.SetResult();
            await WaitFor(
                () => reader.LoadedImage(photo) is not null && reader.IsImageUnavailable(icon) && ReaderPictures(reader)[2].Size.Width == 50
                      && Visuals<MarkdownImageFallback>(viewer).SingleOrDefault()?.ActualWidth == 18 && CustomLoading() == 0,
                () => "Success and failure did not replace their respective placeholders.");
            var nodes = ReaderPeer(reader).Nodes;
            Check(nodes.Any(node => node.GetName() == photo.Label && node.GetItemStatus() == string.Empty)
                  && nodes.Any(node => node.GetName() == icon.Label && node.GetItemStatus() == "Image unavailable"),
                "Image completion did not clear loading or distinguish the failed image.");
            Check(requests == 3 && ReaderPictures(reader).Take(2).Select(p => p.Size).SequenceEqual(images.Take(2).Select(p => p.Size)),
                "A theme switch reloaded an image or the authored dimensions changed on completion.");
        }
        finally
        {
            pending.TrySetCanceled();
            // The x:Bind templates need their owning page while the viewer uses them.
            GC.KeepAlive(sample);
        }
    }

    private async Task ViewerImagePreloading()
    {
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = new List<(string Label, CancellationToken Token)>();
        var viewer = new MarkdownViewer
        {
            Width = 340,
            Height = 200,
            Padding = new(0),
            ViewportRenderingThreshold = 1,
            Text = "![Cover](cover)\n\n![Near](near)\n\n![Next](next)\n\n![Third](third)\n\n"
                   + string.Concat(Enumerable.Repeat("More content.\n\n", 50)) + "![Far](far)",
            Configuration = new()
            {
                MeasureImage = layout => layout.Image.Label == "Cover" ? new(240, 424) : new(42, 26),
                OpenImageAsync = async (request, token) =>
                {
                    calls.Add((request.Image.Label, token));
                    await pending.Task.WaitAsync(token);
                    return File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Assets", "StoreLogo.png"));
                },
            },
        };
        this._window.Content = viewer;
        try
        {
            var reader = await WaitForReader(viewer);
            await WaitFor(() => calls.Count != 0, () => "The cover did not load.");
            Check(!viewer.IsImagePreloadingEnabled && calls is [("Cover", _)],
                "The default viewer requested an offscreen image.");
            Check(reader.Layout!.Boxes[1].Bounds.Top > 2 * viewer.ActualHeight,
                "The next image must be more than one viewport below the visible area.");
            var revision = viewer.Document;
            viewer.IsImagePreloadingEnabled = true;
            await WaitFor(() => calls.Count >= 3, () => "The next images did not preload.");
            Check(calls is [("Cover", _), ("Near", _), ("Next", _)],
                "Preloading went beyond the nearest two images.");
            viewer.ClearValue(MarkdownViewer.IsImagePreloadingEnabledProperty);
            await WaitFor(() => calls[1].Token.IsCancellationRequested && calls[2].Token.IsCancellationRequested,
                () => "Disabling preloading did not release the pending requests.");
            Check(!calls[0].Token.IsCancellationRequested && viewer.Document == revision, "The visible image or document was replaced.");
            viewer.IsImagePreloadingEnabled = true;
            await WaitFor(() => calls.Count == 5, () => "Re-enabling preloading did not resume canceled requests.");
            var near = reader.Session.Document.Parts[1].Runs.Single().Image!;
            var scroll = ViewerScroll(viewer);
            scroll.ChangeView(null, reader.Layout!.Boxes[1].Bounds.Top + 1, null, true);
            await WaitFor(() => calls.Any(call => call.Label == "Third"), () => "The image window did not follow scrolling.");
            viewer.IsImagePreloadingEnabled = false;
            pending.SetResult();
            await WaitFor(() => reader.LoadedImage(near) is not null, () => "The revealed image failed to complete.");
            Check(!calls[3].Token.IsCancellationRequested && calls.Count(call => call.Label == "Near") == 2
                  && calls.All(call => call.Label != "Far"), "Scrolling discarded the preload or loaded a distant image.");
        }
        finally
        {
            pending.TrySetCanceled();
        }
    }

    private async Task ViewerImagePreloadDistance()
    {
        var calls = new List<CancellationToken>();
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var viewer = new MarkdownViewer
        {
            Width = 340,
            Height = 180,
            Padding = new(0),
            ViewportRenderingThreshold = 1,
            Text = string.Concat(Enumerable.Repeat("Along the trail.\n\n", 24)) + "![Harbor](harbor.svg)",
            Configuration = new()
            {
                OpenImageAsync = async (_, token) =>
                {
                    calls.Add(token);
                    await pending.Task.WaitAsync(token);
                    return typeof(App).Assembly.GetManifestResourceStream("MarkdownToolkit.PostcardHarbor.svg");
                },
            },
        };
        Check(viewer.ImagePreloadDistance == 2
              && Throws<ArgumentOutOfRangeException>(() => viewer.ImagePreloadDistance = -1)
              && Throws<ArgumentOutOfRangeException>(() => viewer.ImagePreloadDistance = double.NaN)
              && Throws<ArgumentOutOfRangeException>(() => viewer.ImagePreloadDistance = double.PositiveInfinity),
            "The preload distance must default to 2 and accept only finite nonnegative values.");
        viewer.ImagePreloadDistance = 6.5;
        this._window.Content = viewer;
        try
        {
            var reader = await WaitForReader(viewer);
            var last = reader.Layout!.Boxes[^1];
            var image = last.Part.Runs.Single().Image!;
            Check(last.RealizedPictures is null && last.Bounds.Top > 3 * viewer.ActualHeight && calls.Count == 0,
                "The distant paragraph was measured or loaded with preloading off.");
            viewer.IsImagePreloadingEnabled = true;
            await WaitFor(() => calls.Count == 1, () => "The viewer ignored an image beyond its text layout window.");
            viewer.ClearValue(MarkdownViewer.ImagePreloadDistanceProperty);
            await WaitFor(() => viewer.ImagePreloadDistance == 2 && calls[0].IsCancellationRequested,
                () => "Restoring the default distance did not cancel the distant preload.");
            viewer.SetValue(MarkdownViewer.ImagePreloadDistanceProperty, 6.5);
            await WaitFor(() => calls.Count == 2, () => "Changing only the preload distance did not restart the request.");
            pending.SetResult();
            await WaitFor(() => reader.LoadedImage(image) is not null, () => "The distant SVG did not decode.");
            Check(reader.Layout!.Boxes[^1].RealizedPictures is null && viewer.Diagnostics.Count == 0,
                "Preloading the SVG realized its paragraph or reported a diagnostic.");
        }
        finally
        {
            pending.TrySetCanceled();
        }
    }

    private async Task ViewerImageViewport()
    {
        var calls = new List<string>();
        var viewer = new MarkdownViewer
        {
            IsImagePreloadingEnabled = true,
            Text = "![First](one) ![Second](two)",
            Configuration = new(),
        };
        viewer.Configuration.OpenImageAsync = (request, _) =>
        {
            calls.Add(request.Image.Label);
            if (request.Image.Label == "First")
            {
                viewer.Text = "![Replacement](new) " + string.Concat(Enumerable.Repeat("long paragraph ", 200)) + "![Last](last)";
            }

            return Task.FromResult<Stream?>(new MemoryStream());
        };
        var page = new ScrollViewer
        {
            Width = 320,
            Height = 180,
            Content = new StackPanel { Children = { new Border { Height = 500 }, viewer, new Border { Height = 500 } } },
        };
        this._window.Content = page;
        await WaitForReader(viewer);
        await Task.Delay(100);
        Check(calls.Count == 0, "A viewer outside its parent's viewport opened an image.");
        page.ChangeView(null, 500, null, true);
        await WaitFor(() => calls.Contains("Replacement"), () => "The replacement document did not load.");
        await WaitFor(() => Visuals<MarkdownImageFallback>(viewer).Any(), () => "The failed image did not show its indicator.");
        Check(calls is ["First", "Replacement"], "A superseded document or a distant line started loading.");
        page.ChangeView(null, page.ScrollableHeight - 500, null, true);
        await WaitFor(() => calls is ["First", "Replacement", "Last"], () => "The last image in the paragraph never loaded.");
    }
}
