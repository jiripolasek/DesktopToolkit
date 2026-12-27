// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Foundation;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private const string MissingImagesSample = "![Release overview](missing%20overview.png)\n\n"
                                               + "| Tool |\n| --- |\n| [<img src='missing%20icon.png' alt='Tool icon' height='16'> Tool guide](#tools) |";

    private async Task LocalIconsAndMissingImages()
    {
        var directory = Directory.CreateTempSubdirectory("markdown-icons-");
        var file = Path.Combine(directory.FullName, "Tool Icon.png");
        try
        {
            File.Copy(Path.Combine(AppContext.BaseDirectory, "Assets", "StoreLogo.png"), file);
            var location = new Uri(Path.Combine(directory.FullName, "README.md"));
            foreach (var basis in new[] { location, new Uri(location.AbsoluteUri) })
            {
                const string encoded = "name%2520%23%25.png";
                var request = MarkdownMedia.Request(encoded, basis);
                Check(
                    request.Address == encoded && request.ResolvedUri?.LocalPath == Path.Combine(directory.FullName, "name%20#%.png"),
                    "A percent escape in a local filename was decoded twice or treated as a fragment.");
            }

            var source = MissingImagesSample
                         + "\n| <img src='Tool%20Icon.png' alt='Encoded' height='16'> Encoded |"
                         + "\n| <img src='Tool Icon.png' alt='Plain' height='16'> Plain |";
            var gate = new TaskCompletionSource<Stream?>(TaskCreationOptions.RunContinuationsAsynchronously);
            var measured = new HashSet<string>();
            var editor = new MarkdownEditor { Width = 360, Height = 350, DocumentUri = location, Text = source };
            var viewer = new MarkdownViewer { Width = 360, Height = 350, DocumentUri = location, Text = source };
            var options = new MarkdownConfiguration
            {
                OpenImageAsync = (request, _) =>
                    request.Address.StartsWith("missing", StringComparison.Ordinal) ? gate.Task : Task.FromResult<Stream?>(null),
            };
            viewer.Configuration = options;
            editor.Configuration = new()
            {
                OpenImageAsync = options.OpenImageAsync,
                MeasureImage = layout =>
                {
                    if (layout.IntrinsicSize is { Width: 50 })
                    {
                        measured.Add(layout.Image.Label);
                    }

                    return layout.DefaultSize;
                }
            };
            var host = new StackPanel { Orientation = Orientation.Horizontal };
            host.Children.Add(editor);
            host.Children.Add(viewer);
            this._window.Content = host;
            var reader = await WaitForReader(viewer);

            int Ready()
            {
                var pixels = Math.Min(50, Math.Round(16 * reader.XamlRoot.RasterizationScale));
                return ReaderPictures(reader).Count(p => reader.LoadedImage(p.Image)?.SizeInPixels.Width
                                                         == (p.Image.Height == "16" ? pixels : 50));
            }

            await WaitFor(
                () => Ready() == 2 && measured.Contains("Encoded") && measured.Contains("Plain"),
                () => "Encoded or literal space failed to load.");
            Check(!Visuals<MarkdownImageFallback>(host).Any(), "Pending images were marked unavailable.");
            gate.SetResult(null);
            foreach (var control in new FrameworkElement[] { editor, viewer })
            {
                var markers = () => Visuals<MarkdownImageFallback>(control).ToArray();
                await WaitFor(
                    () => markers().Count(m => m.ActualWidth > 0) == 2,
                    () => "Expected two missing image indicators in " + control.GetType().Name);
                var compact = markers().Single(m => m.ActualWidth == 16);
                var full = markers().Single(m => m != compact);
                Check(
                    compact.ActualHeight == 16
                    && compact.RetryButton.Visibility == Visibility.Collapsed
                    && full.RetryButton.Visibility == (control == viewer ? Visibility.Visible : Visibility.Collapsed)
                    && ((StackPanel)compact.FindName("Words")).Visibility == Visibility.Collapsed
                    && ToolTipService.GetToolTip(compact) is string tip
                    && tip.Contains("Tool icon")
                    && tip.Contains("missing%20icon.png")
                    && Visuals<TextBlock>(full).Any(t => t.Text == "Release overview" && t.ActualWidth > 0)
                    && AutomationProperties.GetName(full).Contains("Image unavailable"),
                    "A missing image lost its message, source, or dimensions.");
            }

            var repaired = source.Replace("missing%20overview.png", "Tool%20Icon.png").Replace("missing%20icon.png", "Tool%20Icon.png");
            viewer.Text = editor.Text = repaired;
            await WaitFor(
                () => Ready() == 4
                      && measured.Contains("Release overview")
                      && measured.Contains("Tool icon")
                      && !Visuals<MarkdownImageFallback>(host).Any(), () => "Repairing an image URL left a stale error.");
        }
        finally
        {
            this._window.Content = new Grid();
            File.Delete(file);
            directory.Delete();
        }

        Console.WriteLine("PASS LocalIconPathsAndMissingImageIndicators");
    }

    private async Task CanvasImageProperties(MarkdownEditor view)
    {
        const string tag
            = "<IMG data-keep='a > b' SRC='icons/logo.png?a=1&amp;b=2' alt='A &amp; B' TITLE=\"Pin\" WIDTH = '080' HEIGHT=24 />";
        const string document = "<table data-owner='garden'>\r\n<tr><td><a href='guide.md'>"
                                + tag
                                + "</a></td><td>other</td></tr>\r\n</table>";
        var session = view.Session;
        view.Width = 490;
        view.Text = document;
        var imageAt = session.Document.Text.IndexOf('\uFFFC');
        session.Select(imageAt + 1, imageAt);
        view.FocusDocument();
        await WaitFor(
            () => view.SelectedImageBounds() is { Width: 80, Height: 24 }, () => $"Unexpected bounds {view.SelectedImageBounds()}");
        var tagButton = view.ImagePropertiesButton;
        await WaitFor(
            () => tagButton.Content is Border { ActualWidth: > 0 } && tagButton.ActualWidth >= 28,
            () => "The image actions tag did not reach layout.");
        Check(
            tagButton.Style == view.ColumnHandle.Style
            && tagButton.Content is Border imageMark
            && view.ColumnHandle.Content is Border tableMark
            && imageMark.Style == tableMark.Style
            && imageMark.ActualWidth == tableMark.Width
            && imageMark.ActualHeight == tableMark.Height
            && tagButton.ActualHeight >= 24
            && tagButton.IsTabStop
            && !string.IsNullOrEmpty(AutomationProperties.GetName(tagButton)),
            "The image tag lost its shared grip appearance or its accessible target.");
        var target = MarkdownElementEdit.ForCanvas(MarkdownElementKind.Image, session);
        Check(
            target is { Label: "A & B", Title: "Pin", Address: "icons/logo.png?a=1&b=2", Picture.Width: "080", Picture.Height: "24" }
            && target.Markdown == tag
            && session.Copy() is { Text: "", Markdown: tag },
            $"Parsed {target.Picture}, source [{target.Markdown}], clipboard [{session.Copy()?.Markdown}].");
        var edited = target.ImageMarkup("A | \"C\"", target.Address, target.Title, "96", "");
        const string expected
            = "<IMG data-keep='a > b' SRC='icons/logo.png?a=1&amp;b=2' alt='A &#124; &quot;C&quot;' TITLE=\"Pin\" WIDTH = '96' />";
        Check(edited == expected, edited);
        session.ApplyElement(target, edited);
        Check(view.Text == document.Replace(tag, expected) && session.Selection == new CanvasSelection(imageAt, imageAt + 1), view.Text);
        view.Undo();
        Check(
            view.Text == document && session.Selection == new CanvasSelection(imageAt + 1, imageAt),
            "Undo lost exact source or directed selection.");
        view.Redo();
        Check(session.Copy()?.Markdown == expected, "Redo included neighboring text.");
        view.Undo();
        var bounds = view.SelectedImageBounds()!.Value;
        session.Select(0, session.Document.Text.Length);
        var menu = view.ContextMenuAt(new(bounds.X + 2, bounds.Y + 2))!;

        bool Has(MenuFlyout flyout, string id)
        {
            return flyout.Items.OfType<MenuFlyoutItem>().Any(x => AutomationProperties.GetAutomationId(x) == id);
        }

        Check(
            session.Selection == new CanvasSelection(imageAt, imageAt + 1)
            && Has(menu, "CopyImageAddress")
            && Has(menu, "ResetImageSize")
            && Has(menu, "ImageProperties")
            && Has(menu, "CanvasCopyAddress"), "Right-click did not target the linked picture in its table cell.");
        Check(view.StartImageResize(), "The image grip did not start a drag.");
        view.PreviewImageResize(16, 0);
        var sizeText = "96 \u00D7 29";
        await WaitFor(
            () => Visuals<TextBlock>(view).Any(t => t.Text == sizeText && t.ActualWidth > 0),
            () => "Resize feedback did not display the dimensions.");
        Check(
            tagButton.Visibility == Visibility.Collapsed && view.Text == document,
            "Resize feedback exposed the properties action or changed the source.");
        Check(
            view.HandleKey(VirtualKey.Escape, false, false) && view.Text == document && tagButton.Visibility == Visibility.Visible,
            "Escape did not restore the image tag after resizing.");
        Check(view.StartImageResize(), "The image grip did not recover after Escape.");
        var fontSize = view.FontSize;
        view.FontSize = fontSize + 1;
        view.PreviewImageResize(16, 0);
        view.EndImageResize(true);
        Check(view.Text == document, "A resize committed against an invalidated layout.");
        view.FontSize = fontSize;
        await WaitFor(() => view.SelectedImageBounds() is { Width: 80 }, () => "The picture did not reappear after resetting layout.");
        Check(view.StartImageResize(), "The image grip did not recover after resetting layout.");
        view.PreviewImageResize(16, 0);
        view.EndImageResize(true);
        Check(view.Text == document.Replace("'080' HEIGHT=24", "'96' HEIGHT=29"), view.Text);
        view.Undo();
        Check(view.Text == document, "Resizing did not undo in one step.");
        view.StartImageResize();
        view.PreviewImageResize(50, 0);
        view.IsReadOnly = true;
        view.EndImageResize(true);
        var readerMenu = view.ContextMenuAt(new(bounds.X + 4, bounds.Y + 4))!;
        Check(
            view.Text == document
            && !view.StartImageResize()
            && view.ImagePropertiesButton.Visibility == Visibility.Collapsed
            && Has(readerMenu, "CopyImageAddress")
            && !Has(readerMenu, "ImageProperties")
            && !Has(readerMenu, "ResetImageSize"), "Read-only allowed resizing.");
        view.IsReadOnly = false;
        Console.WriteLine("PASS CanvasHtmlImageSourceAndResize");

        Invoke(view.ImagePropertiesButton);

        ContentDialog? Dialog()
        {
            return VisualTreeHelper.GetOpenPopupsForXamlRoot(view.XamlRoot).SelectMany(p => Visuals<ContentDialog>(p.Child))
                .FirstOrDefault();
        }

        await WaitFor(
            () => Dialog() is { } open && Visuals<Button>(open).Any(b => b.Name == "PrimaryButton"),
            () => "Adorner did not open image properties.");
        var dialog = Dialog()!;
        var width = FindField(dialog, "ImageWidth");
        var height = FindField(dialog, "ImageHeight");
        Check(
            width.Text == "080" && height.Text == "24" && FindField(dialog, "OptionalTitle").Text == "Pin",
            "Dialog fields lost authored values.");
        width.Text = "120q";
        await WaitFor(() => !dialog.IsPrimaryButtonEnabled, () => "An invalid dimension enabled Apply.");
        width.Text = "50%";
        height.Text = "";
        await WaitFor(() => dialog.IsPrimaryButtonEnabled, () => "Percentage width with automatic height was rejected.");
        Invoke(Visuals<Button>(dialog).Single(b => b.Name == "PrimaryButton"));
        await WaitFor(
            () => Dialog() is null && view.Text == document.Replace("'080' HEIGHT=24", "'50%'"),
            () => "Dialog changed unexpected source: " + view.Text);
        view.FocusDocument();
        Check(view.HandleKey(VirtualKey.F10, false, true), "The keyboard context menu did not open.");

        MenuFlyoutItem? Reset()
        {
            return VisualTreeHelper.GetOpenPopupsForXamlRoot(view.XamlRoot).SelectMany(p => Visuals<MenuFlyoutItem>(p.Child))
                .FirstOrDefault(m => AutomationProperties.GetAutomationId(m) == "ResetImageSize");
        }

        await WaitFor(() => Reset() is { IsLoaded: true }, () => "The image menu did not offer Reset image size.");
        Invoke(Reset()!);
        await WaitFor(() => Reset() is null, () => "The image menu did not close after Reset.");
        await WaitFor(
            () => view.Text == document.Replace(" WIDTH = '080' HEIGHT=24", ""), () => "Reset discarded other attributes: " + view.Text);
        view.Undo();
        Check(view.Text == document.Replace("'080' HEIGHT=24", "'50%'"), "Reset could not be undone.");
        Console.WriteLine("PASS CanvasImageDialogAndKeyboardMenu");

        const string reference = "| Icon | Notes |\n| --- | --- |\n| [![a *note*][icon]](guide.md) | next |\n\n[icon]: badge.png \"Title\"";
        view.Text = reference;
        imageAt = session.Document.Text.IndexOf('\uFFFC');
        session.Select(imageAt, imageAt + 1);
        target = MarkdownElementEdit.ForCanvas(MarkdownElementKind.Image, session);
        Check(
            target.Address == "badge.png"
            && target.Title == "Title"
            && target.ImageMarkup(target.Label, target.Address, target.Title, "", "") == "![a *note*][icon]",
            "Opening a reference-style image rewrote it.");
        session.ApplyElement(target, target.ImageMarkup(target.Label, target.Address, target.Title, "100", ""));
        const string sized = "<img src=\"badge.png\" alt=\"a note\" title=\"Title\" width=\"100\">";
        Check(view.Text == reference.Replace("![a *note*][icon]", sized) && session.Copy()?.Markdown == sized, view.Text);
        var dest = session.Document.Parts.First(p => p.Text == "next");
        Check(
            session.MoveImage(dest.End, true) && view.Text.Contains("next[" + sized + "](guide.md)"),
            "Move lost the size or its enclosing link.");
        view.Undo();
        var fragment = session.Copy()!;
        session.Select(dest.End, dest.End);
        await view.PasteAsync(fragment.Package(null).GetView());
        Check(view.Text.Contains("next" + sized + " |"), "Image-only paste lost its size or introduced neighboring text: " + view.Text);
        var ratio = new Size(240, 80);
        Check(
            new MarkdownImageSource("", "", Width: "50%").Measure(ratio, 300, 34) == new Size(150, 50)
            && new MarkdownImageSource("", "", Height: "50").Measure(ratio, 100, 34).Width == 100
            && new MarkdownImageSource("", "", Width: "1000", Height: "600").Measure(ratio, 200, 34) == new Size(200, 120)
            && new MarkdownImageSource("", "", Width: "0").Measure(ratio, 200, 34) == new Size(0, 0),
            "Image geometry did not preserve the intended dimensions.");
        const string unquoted = "<img src=folder/ alt>";
        var src = MarkdownImageSource.FromHtml(HtmlAgilityPack.HtmlNode.CreateNode(unquoted));
        var update = (src with { Label = "Icon", Width = "32" }).ToHtml(unquoted, src);
        Check(update == "<img src=folder/ alt=\"Icon\" width=\"32\">", update);
        const string trailingSlash = "<img src=folder/>";
        src = MarkdownImageSource.FromHtml(HtmlAgilityPack.HtmlNode.CreateNode(trailingSlash));
        Check(
            (src with { Width = "32" }).ToHtml(trailingSlash, src) == "<img src=folder/ width=\"32\">",
            "Adding width changed an unquoted URL.");
        const string duplicate = "<img src='x' Width=75 width='60' data-scale='on'>";
        src = MarkdownImageSource.FromHtml(HtmlAgilityPack.HtmlNode.CreateNode(duplicate));
        Check(
            src.Width == "75" && (src with { Width = "94" }).ToHtml(duplicate, src) == "<img src='x' Width=94 data-scale='on'>",
            "Duplicate dimensions were ambiguous.");
        view.Text = "| Preview |\n| --- |\n| Here |";
        var end = session.Document.Parts.Last().End;
        session.Select(end, end);
        target = MarkdownElementEdit.ForCanvas(MarkdownElementKind.Image, session);
        session.ApplyElement(target, target.ImageMarkup("A|B", "images/pin.png", "", "", "40"));
        Check(
            view.Text.EndsWith("Here<img src=\"images/pin.png\" alt=\"A&#124;B\" height=\"40\"> |", StringComparison.Ordinal)
            && session.Document.Parts.Last().Runs.Last().Image is { Label: "A|B", Height: "40" },
            "Inserting a sized image split the pipe table.");
        Console.WriteLine("PASS CanvasSizedMarkdownImageClipboardAndMovement");

        view.IsCompact = true;
        var decoded = false;
        view.Configuration = new()
        {
            MeasureImage = layout =>
            {
                decoded |= layout.IntrinsicSize.HasValue;
                return layout.DefaultSize;
            },
        };
        view.Text = "<img src='ms-appx:///Assets/StoreLogo.png' width='12' height='12'>";
        session.Select(0, 1);
        await WaitFor(
            () => decoded && view.SelectedImageBounds() is { Width: 12, Height: 12 } && tagButton.ActualWidth > 0,
            () => "The small inline image did not reach layout.");
        var icon = view.SelectedImageBounds()!.Value;
        var left = Canvas.GetLeft(tagButton);
        var top = Canvas.GetTop(tagButton);
        Check(
            left >= 0
            && top >= 0
            && left + tagButton.ActualWidth <= view.ActualWidth
            && (left >= icon.Right
                || top + tagButton.ActualHeight <= icon.Top
                || left + tagButton.ActualWidth <= icon.Left
                || top >= icon.Bottom), "The properties target covered the small image or extended outside the editor.");
        Console.WriteLine("PASS CanvasImageSmartTag");
    }

    private async Task ViewerHtmlImageDimensions(MarkdownEditor view)
    {
        const string badge = "<img src='StoreLogo.png' width='76' height='23' alt='Toolkit logo'>";
        var viewer = new MarkdownViewer
        {
            Width = 390,
            Height = 340,
            DocumentUri = new Uri("ms-appx:///Assets/"),
            Text = "<p align='center'><a href='https://example.org/guide'>"
                   + badge
                   + "</a></p>\n\n"
                   + "Guide <a href='https://example.org/guide'>"
                   + badge
                   + "</a> here.\n\n| Icon |\n| --- |\n| <img src='StoreLogo.png' width='44' alt='Package'> |"
        };
        this._window.Content = viewer;
        var surface = await WaitForReader(viewer);

        bool Fits(string label, double w, double h, int count = 1)
        {
            return ReaderPictures(surface)
                       .Count(p => p.Image.Label == label && Math.Abs(p.Size.Width - w) <= 1 && Math.Abs(p.Size.Height - h) <= 1)
                   == count;
        }

        var rows = surface.Layout!.Boxes;
        Check(
            rows.Take(2).All(b => b.Part.Markup.Any(m => m.Address == "https://example.org/guide"))
            && rows[0].Layout.HorizontalAlignment == Microsoft.Graphics.Canvas.Text.CanvasHorizontalAlignment.Center,
            "The image link or alignment was lost.");
        await WaitFor(() => Fits("Toolkit logo", 76, 23, 2) && Fits("Package", 44, 44), () => "The image attributes were ignored.");
        viewer.Text
            = "| Native Windows controls | State |\n| --- | --- |\n| [<img src='StoreLogo.png' width='50%' alt='Preview'>](#here) | Ready |";
        await WaitForReader(viewer);
        var owner = surface.Layout!.Boxes.Single(b => b.Pictures.Count > 0);
        Check(
            Math.Abs(owner.Pictures[0].Size.Width - (owner.Bounds.Width - 16) / 2) <= 1,
            "The image did not use half of the cell content width.");
        viewer.Text = "<table><tr><th rowspan='2'>Icon</th><td><a href='https://example.org/guide'>"
                      + badge
                      + "</a></td></tr><tr><td>Next</td></tr></table>";
        await WaitForReader(viewer);
        Check(
            surface.Layout!.Boxes.Any(b => b.Part.RowSpan == 2) && Fits("Toolkit logo", 76, 23),
            "The HTML table lost its span or badge size.");
        viewer.Text = "<img src='StoreLogo.png' width='50%' alt='Gallery'>";
        await WaitForReader(viewer);

        bool HalfWidth()
        {
            return surface.Layout?.Boxes.FirstOrDefault() is { } row
                   && row.Pictures.FirstOrDefault() is { } picture
                   && Math.Abs(picture.Size.Width - row.Bounds.Width / 2) <= 1;
        }

        Check(HalfWidth(), "The percentage image did not use the content width.");
        viewer.Width = 280;
        await WaitFor(
            () => surface.ActualWidth <= 280 && surface.Layout?.Boxes[0].Bounds.Width < 280 && HalfWidth(),
            () => "The image did not follow a narrower width.");
        this._window.Content = view;
        await WaitFor(() => view.Layout?.Boxes.Count > 0, () => "The canvas did not return.");
        Console.WriteLine("PASS ViewerHtmlImageDimensionsAndLinks");
    }

    private async Task StandaloneImageSizing(MarkdownEditor editor)
    {
        const string source = "<p align='center'>\n  <picture>\n    <source media='(prefers-color-scheme: light)' srcset='Helpers.png' />\n"
                              + "    <img src='./Helpers.png' alt='Hero' />\n  </picture>\n</p>\n<h1 align='center'><span>Project</span></h1>\n\n"
                              + "[![Banner](Helpers.png)](#project)\n\nBeside ![Inline](Helpers.png) text.\n\n| Icon |\n| --- |\n| ![Cell](Helpers.png) |";
        var location = new Uri(Path.Combine(AppContext.BaseDirectory, "Assets", "README.md"));
        editor.Width = 420;
        editor.DocumentUri = location;
        editor.Text = source;

        MarkdownCanvasLayout.Box Box(string label)
        {
            return editor.Layout!.Boxes.Single(b => b.Pictures.Any(p => p.Image.Label == label));
        }

        Size Picture(string label)
        {
            return Box(label).Pictures.Single().Size;
        }

        await WaitFor(
            () => Picture("Hero") == new Size(288, 192) && Picture("Banner") == new Size(288, 192),
            () => $"Natural canvas hero {Picture("Hero")}, linked banner {Picture("Banner")}.");
        editor.Reveal(Box("Cell").Part.Start);
        await WaitFor(
            () => Fits(Picture("Inline"), 51) && Fits(Picture("Cell"), 30),
            () => $"Canvas thumbnails measured {Picture("Inline")} in prose and {Picture("Cell")} in a cell.");
        editor.Width = 210;
        await WaitFor(
            () => Box("Hero").Bounds.Width < 210 && Fits(Picture("Hero"), Box("Hero").Bounds.Width),
            () => $"Canvas hero {Picture("Hero")} in {Box("Hero").Bounds}.");

        var viewer = new MarkdownViewer { Width = 420, Height = 360, DocumentUri = location, Text = source };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);

        MarkdownCanvasLayout.Box Row(string label)
        {
            return reader.Layout!.Boxes.Single(b => b.Pictures.Any(p => p.Image.Label == label));
        }

        Size Displayed(string label)
        {
            return Row(label).Pictures.Single().Size;
        }

        await WaitFor(() => Fits(Displayed("Hero"), 288) && Fits(Displayed("Banner"), 288), () => "The viewer lost intrinsic image sizes.");
        reader.Reveal(Row("Cell").Part.Start);
        await WaitFor(() => Fits(Displayed("Inline"), 51) && Fits(Displayed("Cell"), 30), () => "The viewer lost its thumbnail sizes.");
        Check(
            Row("Hero").Part.Alignment == Markdig.Extensions.Tables.TableColumnAlign.Center && reader.Layout!.Boxes[1].Part.Heading == 1,
            "The picture and heading did not render as separate paragraphs.");
        viewer.Width = 210;
        await WaitFor(
            () => reader.Layout?.Boxes[0].Bounds.Width < 210
                  && Fits(Displayed("Hero"), Row("Hero").Bounds.Width)
                  && Fits(Displayed("Banner"), Row("Banner").Bounds.Width), () => "The images did not follow the narrower viewer.");
        this._window.Content = editor;
        Console.WriteLine("PASS StandaloneImageSizing");

        static bool Fits(Size size, double width)
        {
            return width > 0 && Math.Abs(size.Width - width) <= 1 && Math.Abs(size.Height - width * 2 / 3) <= 1;
        }
    }
}
