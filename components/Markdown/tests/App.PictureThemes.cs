// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.Graphics.Canvas;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Foundation;
using Windows.Graphics.Imaging;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task PictureThemesAndLinkedBanner()
    {
        const string source = "<div align='center'><picture><source media='print' srcset='print.png'>"
                              + "<source type='text/plain' srcset='unsupported.txt'>"
                              + "<source media='( PREFERS-COLOR-SCHEME : LIGHT )' type='image/png' srcset='invalid.png 2q, StoreLogo.png 1x, large.png 2x'>"
                              + "<source media='(prefers-color-scheme: light)' srcset='later.png'><img src='Helpers.png' alt='Hero' data-id='hero'>"
                              + "<source srcset='after.png'></picture><p>PowerToys</p></div>\n\n"
                              + "| Icon |\n| --- |\n| <picture><source media='(prefers-color-scheme: dark)' srcset='StoreLogo.png'><img src='Helpers.png' alt='Cell'></picture> |\n\n"
                              + "[![Banner](StoreLogo.png) Release notes](#release)";
        var location = new Uri(Path.Combine(AppContext.BaseDirectory, "Assets", "README.md"));
        var requests = new List<MarkdownImageRequest>();
        var pending = new List<(TaskCompletionSource<Stream?> Reply, CancellationToken Token)>();
        var holdLight = false;
        var configuration = new MarkdownConfiguration
        {
            OpenImageAsync = (request, token) =>
            {
                requests.Add(request);
                if (!holdLight || request.Image.Label != "Hero" || request.Address != "StoreLogo.png")
                {
                    return Task.FromResult<Stream?>(null);
                }

                var reply = new TaskCompletionSource<Stream?>(TaskCreationOptions.RunContinuationsAsynchronously);
                pending.Add((reply, token));
                return reply.Task;
            }
        };
        var editor = new MarkdownEditor
        {
            Width = 370,
            Height = 460,
            DocumentUri = location,
            Text = source,
            Configuration = configuration
        };
        var viewer = new MarkdownViewer
        {
            Width = 370,
            Height = 460,
            DocumentUri = location,
            Text = source,
            Configuration = configuration
        };
        var host = new StackPanel { Orientation = Orientation.Horizontal, RequestedTheme = ElementTheme.Dark };
        host.Children.Add(editor);
        host.Children.Add(viewer);
        this._window.Content = host;

        Size? SizeOf(string label)
        {
            return editor.Layout?.Boxes.SelectMany(b => b.Pictures).FirstOrDefault(p => p.Image.Label == label)?.Size;
        }

        var reader = await WaitForReader(viewer);

        CanvasBitmap? ViewerImage(string label)
        {
            return ReaderPictures(reader).FirstOrDefault(p => p.Image.Label == label) is { } p ? reader.LoadedImage(p.Image) : null;
        }

        bool Shows(bool light)
        {
            return SizeOf("Hero") is { } hero
                   && hero.Width == (light ? 50 : 288)
                   && SizeOf("Cell") is { } cell
                   && cell.Width == (light ? 30 : 20)
                   && ViewerImage("Hero")?.SizeInPixels.Width == (light ? 50 : 288)
                   && ViewerImage("Cell")?.SizeInPixels.Width == Math.Min(light ? 288 : 50, Math.Round(cell.Width * viewer.XamlRoot.RasterizationScale));
        }

        string State()
        {
            return
                $"Canvas hero {SizeOf("Hero")}, cell {SizeOf("Cell")}. Viewer: "
                + string.Join(", ", viewer.GetImageLoadStates().Select(pair =>
                    $"{pair.Key.Label}={pair.Value} ({ViewerImage(pair.Key.Label)?.SizeInPixels.Width} px)"))
                + $". Active light requests {ActiveLightRequests()}/{pending.Count}. Requests: "
                + string.Join(", ", requests.Select(r => $"{r.Image.Label}={r.Address}"));
        }

        int ActiveLightRequests()
        {
            return pending.Count(attempt => !attempt.Token.IsCancellationRequested);
        }

        await WaitFor(() => Shows(false) && ViewerImage("Banner") is not null, State);
        var bannerBitmap = ViewerImage("Banner");
        var ordinaryLoads = requests.Count(r => r.Image.Label == "Banner");
        var revision = editor.Document;
        var darkText = editor.Layout!.Ink.Text;
        editor.Session.Select(0, 1);
        var selection = editor.Session.Selection;

        holdLight = true;
        host.RequestedTheme = ElementTheme.Light;
        await WaitFor(() => ActiveLightRequests() == 2, State);
        host.RequestedTheme = ElementTheme.Dark;
        await WaitFor(() => pending.All(p => p.Token.IsCancellationRequested) && Shows(false), State);
        holdLight = false;
        foreach (var attempt in pending)
        {
            attempt.Reply.SetResult(null);
        }

        host.RequestedTheme = ElementTheme.Light;
        await WaitFor(() => Shows(true), State);
        Check(editor.Layout!.Ink.Text.R < darkText.R, "The editor body text did not follow the light theme.");
        var image = editor.Session.Copy()!;
        var data = (await image.PackageAsync(location, configuration.ReadFeatures, configuration, editor.ActualTheme)).GetView();
        using (var stream = await (await data.GetBitmapAsync()).OpenReadAsync())
        {
            Check(
                (await BitmapDecoder.CreateAsync(stream)).PixelWidth == 50
                && image.ForTheme(editor.ActualTheme).ImageAddress == "StoreLogo.png", "Copy image picked the wrong theme variant.");
        }

        Check(
            requests.Where(r => r.Image.Label == "Hero").All(r =>
                r.Image.Url == "Helpers.png" && r.Image.Attributes["data-id"] == "hero" && r.ResolvedUri == new Uri(location, r.Address))
            && requests.All(r => r.Address is "StoreLogo.png" or "Helpers.png"),
            "Source order, resolution, or fallback image attributes changed.");
        host.RequestedTheme = ElementTheme.Dark;
        await WaitFor(() => Shows(false), State);
        Check(
            ReferenceEquals(ViewerImage("Banner"), bannerBitmap)
            && requests.Count(r => r.Image.Label == "Banner") == ordinaryLoads
            && editor.Document == revision
            && editor.Text == source
            && editor.Session.Selection == selection,
            $"Banner identity {ReferenceEquals(ViewerImage("Banner"), bannerBitmap)}, requests {requests.Count(r => r.Image.Label == "Banner")}/{ordinaryLoads}, revision {editor.Document == revision}, selection {editor.Session.Selection}/{selection}.");
        Console.WriteLine("PASS NativePictureFollowsInheritedTheme");

        var layout = editor.Layout!;
        var banner = layout.Boxes.Single(b => b.Pictures.Any(p => p.Image.Label == "Banner"));
        var start = banner.Pictures.Single().Start;
        Check(
            !banner.Layout.GetUnderline(start) && banner.Layout.GetUnderline(banner.Part.Text.IndexOf("Release", StringComparison.Ordinal)),
            "The link underline did not distinguish the picture from its adjacent link text.");
        var rect = layout.ImageBounds(banner.Part, start)!.Value;
        using var swatch = new CanvasRenderTarget(banner.Layout.Device, 2, 2, 96);
        var color = Microsoft.UI.Colors.DarkGreen;
        using (var paint = swatch.CreateDrawingSession())
        {
            paint.Clear(color);
        }

        using var pixels = new CanvasRenderTarget(banner.Layout.Device, (float)editor.ActualWidth, (float)Math.Ceiling(layout.Height), 96);
        using (var paint = pixels.CreateDrawingSession())
        {
            var at = banner.Part.Start + start;
            layout.Draw(paint, editor.Session.Document, new(at, at + 1), 0, layout.Height, false, false, true, _ => swatch);
        }

        var column = pixels.GetPixelColors((int)(rect.X + rect.Width / 2), (int)Math.Ceiling(rect.Top) + 2, 1, (int)rect.Height - 4);
        Check(column.All(c => c == color), "A decoration crossed the selected linked bitmap.");
        Console.WriteLine("PASS LinkedBannerHasNoTextDecoration");
    }
}
