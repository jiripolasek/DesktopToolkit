// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using JPSoftworks.DesktopToolkit.Controls.Samples;
using Markdig.Extensions.Tables;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task ToolkitDocumentAndResources()
    {
        var source = MarkdownToolkitExample.ReadSample();
        var normalized = source.ReplaceLineEndings("\n");
        var examples = normalized.IndexOf("# COMMENTS\n", StringComparison.Ordinal);
        Check(
            examples >= 0
            && Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized[examples..])))
            == "2409F753A400B6DA6AB24C5D00BE3ECBE8D748879884957BB3F22E739AE229A5", "The pinned upstream Markdown examples changed.");
        var configuration = new MarkdownConfiguration
        {
            ReadFeatures = MarkdownFeatures.GitHub | MarkdownFeatures.ToolkitExtensions,
            WriteFeatures = MarkdownFeatures.GitHub | MarkdownFeatures.ToolkitExtensions,
            OpenImageAsync = MarkdownToolkitExample.OpenSampleImage,
        };
        var document = MarkdownDocumentSnapshot.Parse(source, configuration);
        var tree = document.SyntaxTree!;
        var images = tree.Descendants<LinkInline>().Where(link => link.IsImage).Select(MarkdownImageSource.FromMarkdown).ToArray();
        Check(
            images.Length == 7
            && images.Where(i => i.Label == "SVG logo").Select(i => (i.Width, i.Height))
                .SequenceEqual(new[] { ("32", ""), ("", "64"), ("128", "64") }),
            "Toolkit images: " + string.Join(", ", images.AsEnumerable()));
        Check(
            tree.Descendants<EmphasisInline>().Any(e => e.DelimiterChar == '^' && e.Parent is EmphasisInline { DelimiterChar: '^' })
            && tree.Descendants<Table>().Any()
            && document.Outline.Any(h => h.Title == "IMAGES"), "Lost sample markup or outline.");
        Check(
            MarkdownDocumentSnapshot.Parse(source).SyntaxTree!.Descendants<LinkInline>().Count(l => l.IsImage) == 4,
            "Toolkit sizing leaked into GitHub mode.");
        using (var stream = typeof(MarkdownToolkitExample).Assembly.GetManifestResourceStream("MarkdownToolkit.SVG_logo.svg")!)
        using (var logo = (await new SkiaSvgRenderer().RenderAsync(stream, new())).ToCanvasBitmap(
                   Microsoft.Graphics.Canvas.CanvasDevice.GetSharedDevice()))
        {
            Check(
                logo.GetPixelColors().Any(c => c.A == 255 && c.R == 255 && c.G == 153 && c.B == 0),
                "The linked artwork in the original SVG drew no orange pixels.");
        }

        var gallery = new MarkdownToolkitExample();
        this._window.Content = gallery;
        await WaitFor(
            () => Visuals<MarkdownViewer>(gallery).FirstOrDefault() is { IsLoaded: true }, () => "The sample reader did not load.");
        var sampleViewer = Visuals<MarkdownViewer>(gallery).Single();
        Check(
            sampleViewer.Text == source && sampleViewer.ScrollToHeading(sampleViewer.Document.Outline.Single(h => h.Title == "IMAGES")),
            "The reader cannot navigate the upstream sample.");
        var sampleCanvas = await WaitForReader(sampleViewer);
        var imageParts = sampleCanvas.Session.Document.Parts.Where(p => p.Runs.Any(r => r.Image is not null)).ToArray();
        foreach (var part in imageParts)
        {
            sampleCanvas.Reveal(part.Start, alignToTop: true);
            await WaitFor(
                () => part.Runs.Where(r => r.Image is not null).All(r => sampleCanvas.LoadedImage(r.Image!) is not null),
                () => $"Image at {part.From}, scroll {sampleCanvas.ScrollOffset}, box {sampleCanvas.Layout!.Bounds(part)}. "
                      + string.Join(
                          ", ",
                          part.Runs.Where(r => r.Image is not null)
                              .Select(r => $"{r.Image!.Url} failed={sampleCanvas.IsImageUnavailable(r.Image)}")));
        }

        Check(imageParts.Sum(p => p.Runs.Count(r => r.Image is not null)) == 7, "The viewer lost a sample image.");
        var editor = new MarkdownEditor { Configuration = configuration, Text = source, Width = 680, Height = 480 };
        this._window.Content = editor;
        await WaitFor(() => editor.Layout?.Boxes.Count > 0, () => "The canvas did not lay out the sample.");
        var nested = editor.Layout!.Boxes.Single(b => b.Part.Text.StartsWith("Superscripts can even be nested", StringComparison.Ordinal));
        Check(
            nested.Layout.GetFontSize(nested.Part.Text.IndexOf("this", StringComparison.Ordinal))
            < nested.Layout.GetFontSize(nested.Part.Text.IndexOf("like", StringComparison.Ordinal)),
            "Nested superscripts lost their second level.");
        var sized = tree.Descendants<LinkInline>().First(link => link.IsImage && MarkdownImageSource.FromMarkdown(link).Width == "32");
        var target = MarkdownElementEdit.Image(sized, source);
        Check(
            target.ImageMarkup("SVG logo", target.Address, "", "48", "") == target.Markdown.Replace(" =32)", " =48)"),
            "Resizing lost the Toolkit spelling.");
        editor.SetCaretFromSourceOffset(source.IndexOf("Comments can be added", StringComparison.Ordinal));
        editor.Session.Replace("Edited ");
        Check(editor.Text.Contains("Edited Comments can be added", StringComparison.Ordinal), "Could not edit the original document.");
        editor.Undo();
        Check(
            editor.Text == source && editor.ScrollToHeading(editor.Document.Outline.Single(h => h.Title == "IMAGES")),
            "Undo or navigation lost source.");
        Console.WriteLine("PASS FullToolkitDocumentInReaderAndEditor");

        const string png
            = "<img SRC='same.asset' alt='Raster' title='Image title' width='80' data-format='png' srcset='first 1x, second 2x' data-note='A&amp;B'>";
        const string svg = "<img src='same.asset' alt='Vector' data-format='svg' height='32'>";
        const string markup = "[ " + png + " ](app:inspect)\n\n| Icon |\n| --- |\n| " + svg + " |\n\n```chart\nA -> B\n```";
        var location = new Uri("https://example.test/readme/");
        var requests = new List<MarkdownImageRequest>();
        var layouts = new List<MarkdownImageLayout>();
        bool blockCreated = false;
        MarkdownResourceRequest? activated = null;
        configuration.HandleLink = r =>
        {
            activated = r;
            return true;
        };
        configuration.OpenImageAsync = (r, token) =>
        {
            token.ThrowIfCancellationRequested();
            requests.Add(r);
            Stream? stream = r.Image.Attributes.GetValueOrDefault("DATA-format") switch
            {
                "png" => typeof(MarkdownToolkitExample).Assembly.GetManifestResourceStream("MarkdownToolkit.Helpers.png"),
                "svg" => NonSeekableSvg(),
                _ => null,
            };
            return Task.FromResult(stream);
        };
        configuration.MeasureImage = l =>
        {
            if (l.IntrinsicSize.HasValue)
            {
                layouts.Add(l);
            }

            return l.Image.Label == "Raster" ? new Size(72, 24) : new Size(48, 16);
        };

        bool Both()
        {
            return requests.Any(r =>
                       r.Image.Attributes.TryGetValue("srcset", out var candidates)
                       && candidates == "first 1x, second 2x"
                       && r.Image.OriginalHtml == png
                       && r.Image.Attributes["DATA-NOTE"] == "A&B"
                       && r.Image.Title == "Image title"
                       && r.Image.Width == "80"
                       && r.DocumentUri == location
                       && r.ResolvedUri?.AbsoluteUri == "https://example.test/readme/same.asset")
                   && requests.Any(r => r.Image.OriginalHtml == svg && r.Image.Height == "32")
                   && layouts.Any(l =>
                       l.Placement == MarkdownImagePlacement.Standalone && l.Image.Label == "Raster" && l.IntrinsicSize?.Width > 0)
                   && layouts.Any(l =>
                       l.Placement == MarkdownImagePlacement.TableCell
                       && l.Image.Label == "Vector"
                       && l.IntrinsicSize is { Width: 60, Height: 20 });
        }

        string State()
        {
            return "requests="
                   + string.Join(", ", requests.Select(r => r.Image.OriginalHtml ?? r.Image.Url))
                   + " sizes="
                   + string.Join(", ", layouts.Distinct().TakeLast(8).Select(l => $"{l.Image.Label} {l.IntrinsicSize} {l.Placement}"));
        }

        var viewer = new MarkdownViewer
        {
            Configuration = configuration,
            DocumentUri = location,
            Text = markup,
            Width = 500,
            Height = 360
        };
        viewer.BlockRendering += (_, args) =>
        {
            if (args.Block is not { IsFencedCode: true, CodeLanguage: "chart" })
            {
                return;
            }

            blockCreated = true;
            args.Element = new TextBlock { Text = "Chart supplied by host" };
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        await WaitFor(
            () => Both() && ReaderPictures(reader).Count(p => reader.LoadedImage(p.Image) is not null && p.Size.Width is 72 or 48) == 2,
            () => "Viewer " + State());
        Check(blockCreated, "The viewer did not invoke the host block renderer.");
        var scale = viewer.XamlRoot.RasterizationScale;
        Check(requests.Any(r => r.Image.Label == "Raster" && r.DesiredPixelWidth == Math.Ceiling(72 * scale)
                                && r.DesiredPixelHeight == Math.Ceiling(24 * scale)), "Missing custom image size.");
        ReaderPeer(reader).Nodes.Single(n => n.Kind == AutomationControlType.Hyperlink).Invoke();
        await WaitFor(() => activated?.Address == "app:inspect", () => "Linked image did not invoke the host.");
        var measure = configuration.MeasureImage;
        var originalRequests = requests.Count;
        configuration.MeasureImage = _ => new Size(40, 12);
        await WaitFor(
            () => ReaderPictures(reader).Count(p => p.Size.Width == 40) == 2, () => "The viewer did not remeasure its loaded images.");
        Check(requests.Count == originalRequests, "The viewer reloaded images for a layout change.");
        configuration.MeasureImage = measure;
        requests.Clear();
        layouts.Clear();
        activated = null;
        editor.Text = markup;
        editor.DocumentUri = location;
        this._window.Content = editor;
        await WaitFor(Both, () => "Canvas " + State());
        editor.OpenLink("relative/path");
        Check(
            activated?.Address == "relative/path" && activated?.ResolvedUri?.AbsoluteUri == "https://example.test/readme/relative/path",
            "Canvas link resolution lost its base URI.");
        var loads = requests.Count;
        configuration.MeasureImage = _ => new Size(40, 12);
        await WaitFor(
            () => editor.Layout?.Boxes.SelectMany(b => b.Pictures).Any(p => p.Size.Width == 40) == true,
            () => "Updated canvas sizing did not apply.");
        Check(requests.Count == loads && editor.Text == markup, "Changing image size reloaded bytes or rewrote the document.");
        foreach (var run in editor.Session.Document.Parts.SelectMany(part => part.Runs).Where(run => run.Image is not null))
        {
            var image = run.Image!;
            var authored = markup[run.From..run.To];
            var clipboard = MarkdownClipboard.Image(MarkdownElementEdit.HtmlImage(image, authored));
            var data = (await clipboard.PackageAsync(location, configuration.ReadFeatures, configuration)).GetView();
            var vector = image.Label == "Vector";
            Check(
                data.Contains(vector ? "image/svg+xml" : StandardDataFormats.Bitmap)
                && !data.Contains(StandardDataFormats.Text)
                && await MarkdownClipboard.ReadMarkdownAsync(data) == authored, "Copy image lost its type, attributes, or source.");
            if (!vector)
            {
                using var decoded = await (await data.GetBitmapAsync()).OpenReadAsync();
                Check(
                    decoded.Size > 0 && !await MarkdownMedia.IsSvgAsync(decoded, CancellationToken.None),
                    "Clipboard raster data could not be read.");
            }
        }

        Check(requests.Count > loads && requests.All(r => r.DesiredPixelWidth == 0 && r.DesiredPixelHeight == 0),
            "Editing and copying images should request originals.");
        Console.WriteLine("PASS SharedRasterAndSvgProviderWithAttributesInProseAndTables");

        var fallback = new MarkdownViewer
        {
            Width = 400,
            Height = 240,
            DocumentUri = new Uri("ms-appx:///Assets/"),
            Configuration = new() { OpenImageAsync = (_, _) => Task.FromResult<Stream?>(null), MeasureImage = l => l.DefaultSize },
            Text = "![Bitmap](StoreLogo.png) and ![Vector](info.svg)"
        };
        using (var check = await MarkdownMedia.OpenImageDataAsync(
                   MarkdownMedia.ImageRequest(new("info.svg", "Vector"), fallback.DocumentUri, null), fallback.Configuration.OpenImageAsync,
                   CancellationToken.None))
        {
            Check(
                check is not null
                && await MarkdownMedia.IsSvgAsync(check, CancellationToken.None)
                && (await WindowsSvgRenderer.Instance.RenderAsync(check.AsStreamForRead(), new())).IntrinsicSize == new Size(16, 16),
                "The built-in SVG stream lost its start position.");
        }

        this._window.Content = fallback;
        var fallbackSurface = await WaitForReader(fallback);
        await WaitFor(
            () => ReaderPictures(fallbackSurface).Count(p => fallbackSurface.LoadedImage(p.Image) is not null) == 2
                  && ReaderPictures(fallbackSurface).Any(p => p.Image.Label == "Vector" && Math.Abs(p.Size.Width - 16) < .1),
            () => "Built-in images after the host declined: "
                  + string.Join(
                      ", ",
                      ReaderPictures(fallbackSurface).Select(p =>
                          $"{p.Image.Label} {p.Size} loaded={fallbackSurface.LoadedImage(p.Image) is not null} failed={fallbackSurface.IsImageUnavailable(p.Image)}")),
            timeout: TimeSpan.FromSeconds(8));
        Console.WriteLine("PASS BuiltInRasterAndSvgFallback");
        await this.SvgSurvivesParagraphReflow();
        await this.SvgRendererCanBeReplaced();

        static Stream NonSeekableSvg()
        {
            var compressed = new MemoryStream();
            using (var zip = new GZipStream(compressed, CompressionLevel.Fastest, leaveOpen: true))
            {
                zip.Write(
                    "<svg xmlns='http://www.w3.org/2000/svg' width='60' height='20'><rect width='60' height='20' fill='red'/></svg>"u8);
            }

            compressed.Position = 0;
            return new GZipStream(compressed, CompressionMode.Decompress);
        }
    }
}
