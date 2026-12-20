// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Net;
using System.Text;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Windows.Graphics;
using Windows.Storage;
using Windows.Storage.Streams;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task RepeatReview(MarkdownEditor editor)
    {
        var failures = new List<string>();
        var s = editor.Session;
        var config = new MarkdownConfiguration();
        editor.Configuration = config;
        this._window.Content = editor;
        await WaitFor(() => editor.IsLoaded, () => "Editor did not load.");

        CanvasParagraph Part(string text)
        {
            return s.Document.Parts.Single(p => p.Text == text);
        }

        void At(int at)
        {
            s.Select(at, at);
        }

        void Require(bool success)
        {
            Check(
                success, editor.Text + " | " + string.Join(" / ", s.Document.Parts.Select(p => $"{p.Kind}({p.Text})")) + " " + s.Selection);
        }

        void Scenario(string name, Action test)
        {
            try
            {
                test();
                Console.WriteLine("PASS " + name);
            }
            catch (Exception e)
            {
                failures.Add(name + ": " + e.Message);
            }
        }

        Scenario(
            "UnderscoreBoundaries", () =>
            {
                foreach (var marker in new[] { "_", "__" })
                {
                    var style = marker.Length == 1 ? MarkdownStyle.Italic : MarkdownStyle.Bold;
                    foreach (var (source, caret, forward) in new[]
                             {
                                 ("a " + marker + "word" + marker, 1, true), (marker + "word" + marker + " b", 5, false)
                             })
                    {
                        s.Load(source);
                        At(caret);
                        s.Delete(forward);
                        Require(
                            s.Document.Parts.Single().Runs.Any(r => r.Text == "word" && r.Style.HasFlag(style))
                            && !s.Document.Text.Contains('_'));
                        editor.Undo();
                        Require(editor.Text == source && s.Selection.Active == caret);
                    }

                    s.Load(marker + "word" + marker + ".");
                    At(4);
                    s.Replace("x", typing: true);
                    Require(
                        s.Document.Text == "wordx."
                        && s.Document.Parts.Single().Runs.Any(r => r.Text.Contains("word") && r.Style.HasFlag(style)));
                }
            });
        Scenario(
            "MultilineContainerPaste", () =>
            {
                foreach (var prefix in new[] { "- ", "> ", "> - ", "> > " })
                {
                    foreach (var rich in new[] { false, true })
                    {
                        s.Load(prefix + "beforeafter");
                        At(6);
                        s.Paste(rich ? "**first**\n\nsecond" : "first\nsecond", rich);
                        var first = s.Document.Parts.First(p => p.Text.Contains("first"));
                        var last = s.Document.Parts.First(p => p.Text.Contains("second"));
                        Require(
                            last.Text.EndsWith("after")
                            && (prefix.Contains('-')
                                ? last.Item is not null && first.Item == last.Item
                                : last.Quote == first.Quote && last.Quote is not null));
                        editor.Undo();
                        Require(editor.Text == prefix + "beforeafter");
                    }
                }
            });
        Scenario(
            "LiteralPasteAndUrls", () =>
            {
                const string literal = "1. One\n# Title\n- Two";
                foreach (var plain in new[] { false, true })
                {
                    s.Load("");
                    s.Paste(literal, false, plain);
                    Require(
                        s.Document.Parts.All(p => p.Kind == CanvasParagraphKind.Paragraph)
                        && s.Document.Parts.Select(p => p.Text).SequenceEqual(literal.Split('\n')));
                }

                const string url = "https://example.org/find?a=1&b=2";
                foreach (var typed in new[] { false, true })
                {
                    s.Load("");
                    if (typed)
                    {
                        foreach (var c in url)
                        {
                            s.Replace(c.ToString(), typing: true);
                        }
                    }
                    else
                    {
                        s.Paste(url, false);
                    }

                    Require(editor.Text == url && s.Document.Parts[0].Markup.Any(g => g.Address == url));
                }

                s.Load("");
                foreach (var c in "&copy;")
                {
                    s.Replace(c.ToString(), typing: true);
                }

                Require(s.Document.Text == "&copy;");
            });
        Scenario(
            "CodeAndFootnoteContinuation", () =>
            {
                s.Load("    abcd");
                At(2);
                editor.HandleKey(VirtualKey.Enter, false, false);
                Require(editor.Text == "    ab\n    cd" && s.Document.Parts.Single().Kind == CanvasParagraphKind.Code);
                s.Load("~~~~cs\nab");
                At(2);
                editor.HandleKey(VirtualKey.Enter, true, false);
                s.Replace("outside", typing: true);
                Require(Part("outside").Kind == CanvasParagraphKind.Paragraph && Part("ab").Fence?.ClosingFencedCharCount == 4);
                s.Load("See[^n].\n\n[^n]: note");
                At(Part("note").End);
                editor.HandleKey(VirtualKey.Enter, false, false);
                s.Replace("more", typing: true);
                Require(
                    Part("more").Footnote is not null && Part("note").Footnote == Part("more").Footnote && !editor.Text.Contains("<span>"));
            });
        Scenario(
            "DefinitionBoundariesAndDrag", () =>
            {
                foreach (var markdown in new[] { true, false })
                {
                    var f = MarkdownFeatures.GitHub | (markdown ? MarkdownFeatures.DefinitionLists : MarkdownFeatures.None);
                    s.SetFeatures(f, f);
                    s.Load("## Term\nFollowing paragraph");
                    At(2);
                    s.InsertDefinitionList();
                    Require(Part("Following paragraph").Definition is null && Part("Term").Definition is not null);
                    editor.Undo();
                    Require(editor.Text == "## Term\nFollowing paragraph");
                }

                s.SetFeatures(MarkdownFeatures.All, MarkdownFeatures.All);
                s.Load("Alpha\n:   meaning\n\nTarget: here");
                var term = Part("Alpha");
                var target = Part("Target: here").End;
                s.Select(term.Start, term.End);
                Require(s.MoveSelection(target, true, false));
                Require(
                    Part("Target: hereAlpha").Definition is null
                    && s.Document.Parts.Any(p => p.Definition is { Term: true } && p.Length == 0));
            });
        Scenario(
            "HtmlTextAndRichCellClipboard", () =>
            {
                const string phrase = "don't caf\u00e9 \U0001f680";
                s.Load("<p>x</p>");
                At(1);
                s.Replace(phrase, typing: true);
                Require(editor.Text == "<p>x" + phrase + "</p>");
                foreach (var space in new[] { "\u00a0", "&nbsp;" })
                {
                    s.Load("<p>10" + space + "km</p>");
                    Require(s.Document.Text == "10\u00a0km");
                }

                foreach (var body in new[] { "<p>leftright</p>", "\n\nleftright\n\n" })
                {
                    s.Load("<table><tr><td>" + body + "</td><td>other</td></tr></table>");
                    At(Part("leftright").Start + 4);
                    s.Paste(@"\*literal\* &lt;b&gt;" + "\n\n**bold**", true);
                    var first = Part("left*literal* <b>");
                    Require(
                        first.Cell == Part("boldright").Cell
                        && first.Runs.All(r => !r.Style.HasFlag(MarkdownStyle.Italic))
                        && Part("boldright").Runs.Any(r => r.Style.HasFlag(MarkdownStyle.Bold)));
                }
            });
        Scenario(
            "MetadataSourceAndKeyboard", () =>
            {
                s.SetFeatures(MarkdownFeatures.GitHub, MarkdownFeatures.GitHub);
                s.Load("---\nx: y\n---\n\nBody");
                var large = "keys: [" + string.Join(", ", Enumerable.Range(0, 300)) + "]";
                Require(s.ReplaceFrontMatter(large) && editor.Text.EndsWith("---\n\nBody") && editor.Text.Contains(large));
                Require(!s.ReplaceFrontMatter(large + "\nbroken: ["));
                editor.Undo();
                Require(editor.Text == "---\nx: y\n---\n\nBody");
                s.Load("Body");
                Require(s.InsertFrontMatter(large) && editor.Text.EndsWith("Body"));
                s.Load("ab");
                At(1);
                s.ReplaceSource("\U0001f680x");
                Require(s.Selection.Active == 0);
                Require(!editor.Input.IsTextPredictionEnabled && !editor.HandleKey(VirtualKey.B, true, true));
                editor.IsReadOnly = true;
                try
                {
                    Require(
                        !editor.HandleKey(VirtualKey.B, true, false)
                        && !editor.HandleKey(VirtualKey.V, true, false)
                        && editor.HandleKey(VirtualKey.A, true, false));
                }
                finally
                {
                    editor.IsReadOnly = false;
                }
            });
        Scenario(
            "ClipboardMarkupAndImageAttributes", () =>
            {
                var html = MarkdownSyntax.ClipboardHtml(
                    "<javascript:example> [kept](javascript:example) <kbd>Esc</kbd> [ok](https://example.org)", null);
                var nodes = MarkdownContentLimits.ParseHtml(html)!.DocumentNode;
                Check(
                    nodes.Descendants("a").All(n => n.GetAttributeValue("href", "").StartsWith("https://", StringComparison.Ordinal))
                    && nodes.Descendants("a").Any()
                    && nodes.Descendants("kbd").Single().InnerText == "Esc", html);
                var sized = new MarkdownImageSource("image", "", Width: "200px", Height: "80PX");
                Check(
                    sized.Measure(null, 350, 20) == new Size(200, 80) && MarkdownImageSource.ValidDimension("12.5px", false),
                    "Pixel units were ignored.");
                var img = MarkdownElementEdit.HtmlImage(new("image", "old"), "<img src='image' alt='old'>");
                s.Load(img.LinkMarkup(true, "2*3*4", "a.png", ""));
                Require(s.Document.Parts[0].Runs.Single().Image?.Label == "2*3*4");
                var remote = new Uri("https://example.org/readme.md");
                Check(
                    MarkdownMedia.Resolve("http://localhost/image", remote, true) is null
                    && !MarkdownMedia.IsPublicImageAddress(IPAddress.Loopback)
                    && !MarkdownMedia.IsPublicImageAddress(IPAddress.Parse("fd00::1"))
                    && !MarkdownMedia.IsPublicImageAddress(IPAddress.Parse("172.16.0.1"))
                    && MarkdownMedia.IsPublicImageAddress(IPAddress.Parse("1.1.1.1")), "Remote image address policy is inconsistent.");
                Check(
                    MarkdownSyntax.Parse("tool://docs/start", MarkdownFeatures.ToolkitExtensions)!.Descendants<LinkInline>()
                        .Any(l => l.Url == "tool://docs/start"), "Toolkit-only custom links were lost.");
                var line = "x" + string.Concat(Enumerable.Repeat("^(", 12000)) + "end";
                Check(MarkdownSyntax.Parse(line, MarkdownFeatures.ToolkitExtensions) is not null, "Unclosed superscripts failed to parse.");
            });

        try
        {
            var file = await StorageFile.GetFileFromPathAsync(Path.Combine(AppContext.BaseDirectory, "Assets", "StoreLogo.png"));
            var calls = 0;
            config.ImportImageAsync = (_, _) =>
            {
                calls++;
                return Task.FromResult<MarkdownImageSource?>(new("image.png", "Raster"));
            };
            foreach (var text in new[] { "left\tright", "single" })
            {
                var cells = new DataPackage();
                cells.SetText(text);
                cells.SetBitmap(RandomAccessStreamReference.CreateFromFile(file));
                if (text == "single")
                {
                    cells.SetHtmlFormat(HtmlFormatHelper.CreateHtmlFormat("<table><tr><td>single</td></tr></table>"));
                }

                s.Load("");
                await editor.PasteAsync(cells.GetView());
                Require(s.Document.Text == text && calls == 0);
            }

            Console.WriteLine("PASS SpreadsheetClipboardPrecedence");
        }
        catch (Exception e)
        {
            failures.Add("SpreadsheetClipboardPrecedence: " + e.Message);
        }

        try
        {
            const string svg
                = "<!DOCTYPE svg PUBLIC \"-//W3C//DTD SVG 1.1//EN\" \"http://www.w3.org/Graphics/SVG/1.1/DTD/svg11.dtd\"><svg xmlns='http://www.w3.org/2000/svg' width='20' height='10'><rect width='20' height='10' fill='red'/></svg>";
            using var input = new MemoryStream(Encoding.UTF8.GetBytes(svg));
            var filtered = MarkdownContentLimits.ReadSvg(input, default);
            Check(!Encoding.UTF8.GetString(filtered.Content).Contains("DOCTYPE"), "A renderer received the original DTD.");
            config.OpenImageAsync = (_, _) => Task.FromResult<Stream?>(new MemoryStream(Encoding.UTF8.GetBytes(svg)));
            var request = MarkdownMedia.ImageRequest(new("badge", "Badge"), null, null, config);
            foreach (var renderer in new IMarkdownSvgRenderer[] { WindowsSvgRenderer.Instance, new SkiaSvgRenderer() })
            {
                var callbackOnUi = false;
                using var data = await MarkdownMedia.OpenImageDataAsync(request, config.OpenImageAsync, default);
                var parsed = await MarkdownSvgDocument.ReadAsync(data!, default);
                var raster = await parsed.RenderAsync(
                    renderer, request, 1.5, 500, default, _ =>
                    {
                        callbackOnUi = editor.DispatcherQueue.HasThreadAccess;
                        return new Size(200.5, 100.25);
                    });
                SizeInt32 pixels = raster.PixelSize;
                Check(
                    callbackOnUi
                    && raster.IntrinsicSize == new Size(20, 10)
                    && pixels is { Width: 301, Height: 151 }
                    && raster.Pixels.Length == pixels.Width * pixels.Height * 4,
                    "SVG rendering must measure on the UI thread and round the scaled layout size up to whole pixels.");
            }

            var package = await new MarkdownClipboard("", "![Badge](badge)", "badge").PackageAsync(null, MarkdownFeatures.GitHub, config);
            Check(
                package.GetView().Contains("image/svg+xml") && !package.GetView().Contains(StandardDataFormats.Bitmap),
                "Extensionless SVG copy lost its media type.");
            Console.WriteLine("PASS SvgDoctypeAndMeasurement");
        }
        catch (Exception e)
        {
            failures.Add("SvgDoctypeAndMeasurement: " + e.Message);
        }

        try
        {
            var viewer = new MarkdownViewer { Width = 440, Height = 320, Configuration = new() };
            this._window.Content = viewer;
            await WaitFor(() => viewer.IsLoaded, () => "Viewer did not load.");
            foreach (var source in new[]
                     {
                         "<details><summary><img src='ms-appx:///Assets/StoreLogo.png' alt='Logo'> Label</summary>Body</details>",
                         "<table><tr><td><details><summary><img src='ms-appx:///Assets/StoreLogo.png' alt='Logo'> Label</summary>Body</details></td></tr></table>"
                     })
            {
                viewer.Text = source;
                var surface = await WaitForReader(viewer);
                await WaitFor(
                    () => surface.Layout?.Boxes.Any(b =>
                              b.Part.IsSummary && b.Pictures.Any(p => p.Image.Label == "Logo" && surface.LoadedImage(p.Image) is not null))
                          == true, () => "Summary image missing: " + source);
                var button = Visuals<MarkdownDisclosureButton>(viewer).Single();
                ((IExpandCollapseProvider)FrameworkElementAutomationPeer.CreatePeerForElement(button)
                    .GetPattern(PatternInterface.ExpandCollapse)).Expand();
                Check(
                    Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(button) == "Logo Label" && viewer.Text == source,
                    "The disclosure lost the image alternative text or edited its source.");
            }

            viewer.Text = "## Navigation\n\n1. one\n2.\n3. three\n\nUse <code>x</code> or <kbd>Esc</kbd>.";
            var reader = await WaitForReader(viewer);
            Check(
                reader.Layout!.Boxes.Any(b => b.Part.Marker == "2.") && reader.Layout.Boxes.Any(b => b.InlineCode?.Count == 2),
                "Missing empty list marker or inline code background.");
            viewer.Text = "## Navigation";
            await WaitForReader(viewer);
            var peer = ReaderPeer(reader);
            Check(
                peer.Nodes.Any(n => n.GetHeadingLevel() == AutomationHeadingLevel.Level2 && n.GetName() == "Navigation"),
                "Narrator did not receive the heading name and level.");
            reader.SelectAll();
            Check(reader.FindSelection() == "Navigation", "The heading navigation stop changed the selected text.");
            viewer.Text = "# First\n\n<table><tr><td><h2>Cell heading</h2></td></tr></table>\n\n### Last";
            await WaitForReader(viewer);
            var headings = peer.Nodes.Where(n => n.GetHeadingLevel() != AutomationHeadingLevel.None).Select(n => n.GetName());
            Check(
                headings.SequenceEqual(new[] { "First", "Cell heading", "Last" }), "Nested heading order: " + string.Join(", ", headings));
            Console.WriteLine("PASS ViewerSummaryImagesAndText");
        }
        catch (Exception e)
        {
            failures.Add("ViewerSummaryImagesAndText: " + e);
        }

        if (failures.Count > 0)
        {
            throw new InvalidOperationException(string.Join(Environment.NewLine, failures));
        }
    }
}
