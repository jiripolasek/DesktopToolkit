// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task ViewerImageMetadata()
    {
        Check(new MarkdownImageMetadata() is { OriginalSize: null, CanPreload: true }
              && Throws<ArgumentOutOfRangeException>(() => _ = new MarkdownImageMetadata(new Size(10, 0)))
              && Throws<ArgumentOutOfRangeException>(() => _ = new MarkdownImageMetadata(new Size(double.NaN, 10))),
            "Invalid image metadata defaults or validation.");
        foreach (var early in new[] { true, false })
        {
            var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var calls = new List<MarkdownImageRequest>();
            var original = new Size(4000, 3000);
            MarkdownImageMetadata? metadata = early ? new(original) : null;
            Size? measured = null;
            var viewer = new MarkdownViewer
            {
                Width = 400,
                Height = 220,
                Padding = new(0),
                MaxContentWidth = 160,
                Text = "![Photo](photo)\n\nCaption",
                Configuration = new()
                {
                    GetImageMetadata = _ => metadata,
                    MeasureImage = layout =>
                    {
                        measured = layout.IntrinsicSize;
                        return layout.DefaultSize;
                    },
                    OpenImageAsync = async (request, token) =>
                    {
                        calls.Add(request);
                        await pending.Task.WaitAsync(token);
                        metadata = new(original);
                        var width = (uint)request.DesiredPixelWidth * 2;
                        return await ViewerThumbnailAsync(width, width * 3 / 4, token);
                    },
                },
            };
            this._window.Content = viewer;
            var reader = await WaitForReader(viewer);
            var image = ReaderPictures(reader).Single().Image;
            var scale = viewer.XamlRoot.RasterizationScale;
            double Decoded() => reader.LoadedImage(image)?.SizeInPixels.Width ?? 0;
            string State() => $"Early {early}, measured {measured}, decoded {Decoded()}, requests {calls.Count}.";
            try
            {
                await WaitFor(() => calls.Count == 1, State);
                Check(!calls[0].IsPreload && calls[0].DesiredPixelWidth == Math.Ceiling(160 * scale)
                      && ReaderPictures(reader).Single().Size == new Size(160, early ? 120 : 48), State());
                var caption = reader.Layout!.Boxes[1].Bounds.Top;
                pending.SetResult();
                await WaitFor(() => Decoded() == Math.Round(160 * scale) && measured == original
                                    && ReaderPictures(reader).Single().Size == new Size(160, 120), State);
                Check((reader.Layout!.Boxes[1].Bounds.Top == caption) == early, State());
                viewer.MaxContentWidth = 240;
                await WaitFor(() => calls.Count == 2 && Decoded() == Math.Round(240 * scale), State);
                Check(measured == original && !calls[1].IsPreload, State());
            }
            finally
            {
                pending.TrySetCanceled();
            }
        }

        // A thumbnail loaded by the built-in loader can also have a known original size.
        var local = new MarkdownViewer
        {
            Width = 400,
            Height = 200,
            MaxContentWidth = 140,
            Text = "![Preview](ms-appx:///Assets/StoreLogo.png)",
            Configuration = new() { GetImageMetadata = _ => new(new Size(400, 400)) },
        };
        this._window.Content = local;
        var localReader = await WaitForReader(local);
        await WaitFor(() => local.GetImageLoadStates().Values.SingleOrDefault() == MarkdownImageLoadState.Ready
                            && ReaderPictures(localReader).Single().Size == new Size(140, 140),
            () => "A local thumbnail replaced its original dimensions.");

        // A provider returning a small original should never be asked for a sharper variant.
        var opens = 0;
        var small = new MarkdownViewer
        {
            Width = 400,
            Height = 180,
            MaxContentWidth = 120,
            Text = "![Icon](icon)",
            Configuration = new()
            {
                GetImageMetadata = _ => new(new Size(50, 50)),
                OpenImageAsync = (_, _) =>
                {
                    opens++;
                    return Task.FromResult<Stream?>(ImageLogo());
                },
            },
        };
        this._window.Content = small;
        var surface = await WaitForReader(small);
        await WaitFor(() => small.GetImageLoadStates().Values.SingleOrDefault() == MarkdownImageLoadState.Ready, () => "Icon did not load.");
        small.MaxContentWidth = 260;
        await Task.Delay(400);
        Check(opens == 1 && ReaderPictures(surface).Single().Size == new Size(50, 50), $"Small original opened {opens} times.");
    }

    private async Task ViewerImageVisibleOnly()
    {
        var pending = new TaskCompletionSource<Stream?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = new List<(string Address, bool Preload, CancellationToken Token)>();
        var viewer = new MarkdownViewer
        {
            Width = 340,
            Height = 160,
            Padding = new(0),
            IsImagePreloadingEnabled = true,
            Text = "![First](first)\n\n![Second](second)",
            Configuration = new()
            {
                ViewerImageLoading = new() { MaxConcurrentLoads = 1 },
                MeasureImage = _ => new(260, 240),
                GetImageMetadata = _ => new(canPreload: false),
                OpenImageAsync = (request, token) =>
                {
                    calls.Add((request.Address, request.IsPreload, token));
                    return request.Address == "first" ? pending.Task.WaitAsync(token) : throw new FileNotFoundException();
                },
            },
        };
        this._window.Content = viewer;
        try
        {
            var reader = await WaitForReader(viewer);
            var pictures = ReaderPictures(reader);
            string State() => string.Join(", ", calls.Select(call => $"{call.Address} (preload {call.Preload})"));
            await WaitFor(() => calls.Count == 1, State);
            ViewerScroll(viewer).ChangeView(null, reader.Layout!.Boxes[1].Bounds.Top + 2, null, true);
            await WaitFor(() => viewer.GetImageLoadStates().GetValueOrDefault(pictures[1].Image) == MarkdownImageLoadState.Failed, State);
            Check(calls is [("first", false, _), ("second", false, _)] && calls[0].Token.IsCancellationRequested
                  && !viewer.GetImageLoadStates().ContainsKey(pictures[0].Image), State());
        }
        finally
        {
            pending.TrySetCanceled();
        }
    }

    private async Task ViewerImageDirection()
    {
        foreach (var up in new[] { false, true })
        {
            var calls = new List<MarkdownImageRequest>();
            var viewer = new MarkdownViewer
            {
                Width = 340,
                Height = 160,
                Padding = new(0),
                ImagePreloadDistance = 5,
                Text = string.Join("\n\n", Enumerable.Range(0, 8).Select(i => $"![Photo {i}]({i})")),
                Configuration = new()
                {
                    ViewerImageLoading = new() { MaxConcurrentLoads = 1, OffscreenBitmapLimitInBytes = 0 },
                    MeasureImage = _ => new(260, 240),
                    OpenImageAsync = (request, _) =>
                    {
                        calls.Add(request);
                        return Task.FromResult<Stream?>(ImageLogo());
                    },
                },
            };
            this._window.Content = viewer;
            var reader = await WaitForReader(viewer);
            var pictures = ReaderPictures(reader);
            var scroll = ViewerScroll(viewer);
            string State() => $"Up {up}, offset {reader.ScrollOffset}, "
                              + string.Join(", ", calls.Select(r => $"{r.Address} ({r.IsPreload})"));
            await WaitFor(() => reader.LoadedImage(pictures[0].Image) is not null, State);
            if (up)
            {
                scroll.ChangeView(null, reader.Layout!.Boxes[7].Bounds.Top + 2, null, true);
                await WaitFor(() => reader.LoadedImage(pictures[7].Image) is not null, State);
            }

            // Place the nearer candidate behind the direction of travel.
            scroll.ChangeView(null, reader.Layout!.Boxes[3].Bounds.Top + (up ? 78 : 2), null, true);
            await WaitFor(() => reader.LoadedImage(pictures[3].Image) is not null, State);
            Check(calls.All(r => !r.IsPreload), State());
            calls.Clear();
            viewer.IsImagePreloadingEnabled = true;
            await WaitFor(() => calls.Count >= 2, State);
            Check(calls.All(r => r.IsPreload) && calls[0].Address == (up ? "2" : "4")
                  && calls[1].Address == (up ? "1" : "5"), State());
        }
    }

    private async Task GalleryImageMetadata()
    {
        var sample = new Samples.MarkdownImageLoadingExample { Width = 530 };
        var viewer = (MarkdownViewer)sample.FindName("Viewer");
        var scenario = (ComboBox)sample.FindName("Scenario");
        var reserve = (ToggleSwitch)sample.FindName("ReserveSpace");
        var preload = (ToggleSwitch)sample.FindName("Preload");
        var wait = (ToggleSwitch)sample.FindName("WaitForCoast");
        var coast = (TextBlock)sample.FindName("CoastState");
        var show = (HyperlinkButton)sample.FindName("ShowCoast");
        var outcomes = (TextBlock)sample.FindName("Outcomes");
        var last = (TextBlock)sample.FindName("RequestSize");
        ((ComboBox)sample.FindName("Delay")).SelectedIndex = 0;
        scenario.SelectedIndex = 6;
        this._window.Content = new StackPanel { Children = { sample, sample.TakeSampleControls() } };
        var reader = await WaitForReader(viewer);
        string State() => $"{outcomes.Text}, {last.Text}, coast {coast.Text}";
        bool Ready() => viewer.GetImageLoadStates().Values.SingleOrDefault() == MarkdownImageLoadState.Ready;
        var height = ReaderPictures(reader).Single().Size.Height;
        Check(height > 195 && !Ready(), State());
        await WaitFor(Ready, State);
        Check(ReaderPictures(reader).Single().Size.Height == height, "Known photo size moved on load.");
        reserve.IsOn = false;
        await WaitFor(() => ReaderPictures(reader) is [{ Size.Height: 48 }], State);
        await WaitFor(() => Ready() && ReaderPictures(reader).Single().Size.Height == height, State);

        scenario.SelectedIndex = 0;
        wait.IsOn = true;
        preload.IsOn = true;
        var calls = new List<MarkdownImageRequest>();
        var provider = viewer.Configuration!.OpenImageAsync!;
        viewer.Configuration.OpenImageAsync = (request, token) =>
        {
            calls.Add(request);
            return provider(request, token);
        };
        await WaitFor(() => viewer.GetImageLoadStates().Values.Contains(MarkdownImageLoadState.Ready), State);
        Check(calls is [{ Address: "lake.svg", IsPreload: false }] && coast.Text == "Not requested" && outcomes.Text.Contains("Preloads 0"), State());
        Invoke(show);
        await WaitFor(() => coast.Text == "Ready", State);
        Check(calls.Single(r => r.Address == "coast.svg") is { IsPreload: false }
              && calls.Any(r => r.IsPreload && r.Address == "harbor.svg"), State());
        wait.IsOn = false;
        await WaitFor(() => coast.Text == "Loading..." && outcomes.Text.Contains("Preloads 1"), State);
        Check(last.Text.Contains("preload for Coast"), State());
    }
}
