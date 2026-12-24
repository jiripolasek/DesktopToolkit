// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task SvgSurvivesParagraphReflow()
    {
        var source = new TaskCompletionSource<Stream?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var requests = 0;
        var editor = new MarkdownEditor
        {
            Width = 320,
            Height = 160,
            Text = "Badge: ![Icon](badge.svg)",
            Configuration = new()
            {
                OpenImageAsync = (_, _) =>
                {
                    requests++;
                    return source.Task;
                },
            },
        };
        this._window.Content = editor;
        await WaitFor(() => requests > 0, () => "The editor did not request the inline SVG.");
        var image = ReaderPictures(editor).Single().Image;
        editor.SetCaretFromSourceOffset(0);
        source.SetResult(new MemoryStream("<svg xmlns='http://www.w3.org/2000/svg' width='16' height='16'/>"u8.ToArray()));

        // Editing the same paragraph replaces its text layout while the SVG is loading.
        foreach (var character in "Status ")
        {
            await Task.Yield();
            editor.Session.Replace(character.ToString(), typing: true);
        }

        await WaitFor(
            () => editor.LoadedImage(image) is not null || editor.IsImageUnavailable(image),
            () => "The inline SVG did not finish loading after the paragraph changed.");
        Check(requests == 1, "Editing the paragraph requested the same SVG again.");
        Check(
            editor.LoadedImage(image) is not null && ReaderPictures(editor).Single().Image == image,
            "Editing the paragraph lost the inline SVG.");
        Console.WriteLine("PASS SvgSurvivesParagraphReflow");
    }

    private async Task SvgRendererCanBeReplaced()
    {
        const string source = "<img src='badge.asset' alt='Label' width='96' data-kind='badge'>\n\n![Photo](photo.png)";
        const string svg = "<svg xmlns='http://www.w3.org/2000/svg' width='48' height='16'><text x='1' y='12'>BADGE</text></svg>";
        var location = new Uri("https://example.test/docs/readme.md");
        var delayed = new DeferredSvgRenderer();
        var rasterLoads = 0;
        var configuration = new MarkdownConfiguration
        {
            SvgRenderer = delayed,
            OpenImageAsync = (request, _) =>
            {
                if (request.Address == "badge.asset")
                {
                    return Task.FromResult<Stream?>(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(svg)));
                }

                rasterLoads++;
                return Task.FromResult(typeof(App).Assembly.GetManifestResourceStream("MarkdownToolkit.Helpers.png"));
            },
        };
        var sizes = new List<Windows.Foundation.Size>();
        configuration.MeasureImage = layout =>
        {
            if (layout.Image.Label == "Label" && layout.IntrinsicSize is { } size)
            {
                sizes.Add(size);
            }

            return layout.DefaultSize;
        };
        var editor = new MarkdownEditor
        {
            Width = 280,
            Height = 230,
            DocumentUri = location,
            Configuration = configuration,
            Text = source
        };
        var viewer = new MarkdownViewer
        {
            Width = 280,
            Height = 230,
            DocumentUri = location,
            Configuration = configuration,
            Text = source
        };
        var host = new StackPanel { Orientation = Orientation.Horizontal };
        host.Children.Add(editor);
        host.Children.Add(viewer);
        this._window.Content = host;
        await WaitFor(
            () => delayed.Calls.Count == 2 && rasterLoads == 2,
            () => "Both controls must render only the extensionless SVG with the custom renderer.");
        var snapshot = editor.Document;
        Check(
            delayed.Calls.All(call =>
                call.Options.SourceUri == new Uri(location, "badge.asset")
                && call.Options.ImageAttributes["data-kind"] == "badge"
                && call.Options.GetPixelSize(new(48, 16)).Width == (int)Math.Ceiling(96 * call.Options.RasterizationScale)),
            "The renderer lost the chosen URI, enclosing HTML attributes, or requested display size.");
        configuration.SvgRenderer = new SkiaSvgRenderer();
        await WaitFor(
            () => delayed.Calls.All(call => call.Token.IsCancellationRequested)
                  && sizes.Any(s => s.Width == 48 && s.Height == 16)
                  && ReaderPictures(ReaderCanvas(viewer)).Any(p =>
                      p.Image.Label == "Label" && ReaderCanvas(viewer).LoadedImage(p.Image)?.SizeInPixels.Width >= 96),
            () => "Replacing the renderer did not refresh the badge.");
        delayed.Reply.SetResult(new(new(13, 9), new(1, 1), [0, 0, 255, 255]));
        await Task.WhenAll(delayed.Calls.Select(call => call.Finished.Task));
        configuration.SvgRenderer = null;
        await WaitFor(
            () => Visuals<MarkdownImageFallback>(editor).Any() && Visuals<MarkdownImageFallback>(viewer).Any(),
            () => "The basic renderer silently dropped the SVG label or kept a stale image.");
        Check(
            rasterLoads == 2 && sizes.All(s => s.Width != 13) && ReferenceEquals(snapshot, editor.Document) && viewer.Text == source,
            "Switching renderers reloaded a raster, published a stale result, or replaced the document.");
        Console.WriteLine("PASS ReplaceSvgRendererInEditorAndViewer");
    }

    private sealed class DeferredSvgRenderer : IMarkdownSvgRenderer
    {
        internal TaskCompletionSource<MarkdownSvgRaster> Reply { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        internal List<(MarkdownSvgRenderOptions Options, CancellationToken Token, TaskCompletionSource Finished)> Calls { get; } = [];

        public async Task<MarkdownSvgRaster> RenderAsync(
            Stream source,
            MarkdownSvgRenderOptions options,
            CancellationToken cancellationToken)
        {
            Check(source.ReadByte() == '<', "The custom renderer did not receive the original SVG at its start.");
            var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            this.Calls.Add((options, cancellationToken, finished));
            try
            {
                return await this.Reply.Task;
            }
            finally
            {
                finished.SetResult();
            }
        }
    }
}
