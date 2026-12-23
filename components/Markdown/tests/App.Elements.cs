// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task ViewerDisplaysImagesTablesAndAnchors()
    {
        const string link = "https://example.org/guide";
        var viewer = new MarkdownViewer
        {
            Width = 280,
            Height = 150,
            DocumentUri = new Uri("ms-appx:///Assets/"),
            Text = $"[Jump](#later)\n\n[![Toolkit](StoreLogo.png)]({link})\n\n![Missing](missing.png)\n\n"
                   + "| Item | Quantity |\n| :--- | ---: |\n| **Rain<br />snow**<BR/>`<br>` | [two](https://example.org/2) |\n\n"
                   + "[![Jump to section](StoreLogo.png)](#later)\n\n"
                   + string.Concat(Enumerable.Repeat("A paragraph.\n\n", 12))
                   + "## Later\n\nEnd."
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        var scroll = ViewerScroll(viewer);
        var peer = ReaderPeer(reader);
        var badge = reader.Layout!.Boxes[1];
        Check(
            badge.Part.Markup.Any(m => m.Address == link) && badge.Pictures.Single().Image.Label == "Toolkit",
            "The badge lost its address or alternative text.");
        await WaitFor(
            () => ReaderPictures(reader).Any(p =>
                p.Image.Label == "Toolkit"
                && reader.LoadedImage(p.Image) is not null
                && Math.Abs(p.Size.Width - 50) <= 1
                && Math.Abs(p.Size.Height - 50) <= 1), () => "The relative image did not decode at its natural size.");
        var missing = reader.Session.Document.Parts[2];
        reader.Reveal(missing.Start);
        await WaitFor(
            () => reader.IsImageUnavailable(missing.Runs.Single().Image!) && peer.Nodes.Any(n => n.GetName() == "Missing"),
            () => "The failed image lost its accessible label.");
        var cells = reader.Layout!.Boxes.Where(b => b.Part.Cell is not null).ToArray();
        Check(
            cells.Length == 4
            && cells[0].Layout.GetFontWeight(0).Weight > cells[3].Layout.GetFontWeight(0).Weight
            && cells[1].Layout.HorizontalAlignment == Microsoft.Graphics.Canvas.Text.CanvasHorizontalAlignment.Right
            && cells[3].Part.Markup.Any(m => m.Address == "https://example.org/2")
            && cells[2].Layout.GetFontWeight(0).Weight == Microsoft.UI.Text.FontWeights.SemiBold.Weight
            && cells[2].Part.Text == "Rain\nsnow\n<br>"
            && cells[2].InlineCode?.Count > 0
            && cells[3].Bounds.Right <= viewer.Width, "The table lost alignment, wrapping, styles, or a cell link.");
        var jump = peer.Nodes.First(n => n.Kind == AutomationControlType.Hyperlink && n.GetName() == "Jump");
        jump.Invoke();
        await WaitFor(() => scroll.VerticalOffset > 100, () => "The fragment did not scroll into view.");
        viewer.DocumentUri = new Uri(Path.Combine(AppContext.BaseDirectory, "Assets", "README.md"));
        viewer.Text = "![Local](StoreLogo.png)";
        await WaitForReader(viewer);
        await WaitFor(
            () => ReaderPictures(reader).Any(p => reader.LoadedImage(p.Image) is not null), () => "Local README image did not decode.");
        viewer.Text = "| Image |\n| --- |\n| ![Logo](StoreLogo.png) |";
        await WaitForReader(viewer);
        await WaitFor(
            () => ReaderPictures(reader).Any(p =>
                reader.LoadedImage(p.Image) is not null
                && p.Size.Width <= MarkdownMedia.CellImageSize
                && p.Size.Height <= MarkdownMedia.CellImageSize), () => "The table thumbnail did not fit.");
        viewer.Text = "![Information](info.svg)";
        await WaitForReader(viewer);
        await WaitFor(
            () => ReaderPictures(reader).Any(p => reader.LoadedImage(p.Image) is not null && p.Size.Width > 0),
            () => "The SVG did not render.");
        viewer.Text = "![label](javascript:example)";
        await WaitForReader(viewer);
        await WaitFor(
            () => peer.Nodes.Any(n => n.GetName() == "label" && n.GetItemStatus().Length > 0),
            () => "The unsupported image lost its accessible fallback.");
    }

    private static void Invoke(FrameworkElement element)
    {
        ((IInvokeProvider)FrameworkElementAutomationPeer.CreatePeerForElement(element)!.GetPattern(PatternInterface.Invoke)).Invoke();
    }

    private static ScrollViewer ViewerScroll(MarkdownViewer viewer)
    {
        return Visuals<ScrollViewer>(ReaderCanvas(viewer)).First(s => s.Content is Canvas);
    }

    private static TextBox FindField(DependencyObject root, string id)
    {
        return Visuals<TextBox>(root).Single(f => AutomationProperties.GetAutomationId(f) == id);
    }

    private static IEnumerable<T> Visuals<T>(DependencyObject root)
        where T : DependencyObject
    {
        if (root is T match)
        {
            yield return match;
        }

        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            foreach (var child in Visuals<T>(VisualTreeHelper.GetChild(root, i)))
            {
                yield return child;
            }
        }
    }
}
