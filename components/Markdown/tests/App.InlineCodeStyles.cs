// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using FontWeights = Microsoft.UI.Text.FontWeights;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task InlineCodeImages()
    {
        var viewer = new MarkdownViewer
        {
            Text = "Use `x` <img src='ms-appx:///Assets/StoreLogo.png' width='96' height='80'> here.  \none  \ntwo  \nthree  \nfour",
            Width = 400,
            RenderResources = new FluentMarkdownResources(),
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        var layout = reader.Layout!;
        Check(
            layout.Metrics.InlineCode.Padding == new Thickness(4, 1, 4, 1) && layout.Metrics.InlineCode.CornerRadius == new CornerRadius(4)
            && layout.Metrics.CodeRadius == 8,
            "The Fluent inline code padding or corner radii were not resolved.");
        var box = layout.Boxes.Single();
        var lines = box.Layout.GetLineMetrics();
        Check(
            lines.Length == 5 && lines[0].Height >= 80 && lines.Skip(1).All(line => line.Height < 32)
            && box.InlineCode is [var code] && code.Top >= 0 && code.Bottom <= lines[0].Height + .01,
            $"Inline code with an image produced line heights {string.Join(", ", lines.Select(line => line.Height))}.");
    }

    private async Task InlineCodeWrapping()
    {
        var identifier = new string('a', 180);
        foreach (var (text, width, padding) in new[] { (identifier, 117, 8), ("a bc def ghijk lmnopq rstuvw", 85, 9) })
        {
            var viewer = new MarkdownViewer
            {
                Text = $"`{text}`\n\n[`{text}`](https://example.org)",
                FontSize = 14,
                Width = width,
                RenderResources = new() { ["InlineCodePadding"] = new Thickness(padding, 0, padding, 0) },
                Configuration = new MarkdownConfiguration
                {
                    LinkIcons = new Dictionary<string, MarkdownLinkIcon> { ["https:"] = new("\uE8A7") },
                },
            };
            this._window.Content = viewer;
            var reader = await WaitForReader(viewer);
            var boxes = reader.Layout!.Boxes;
            Check(boxes.Count == 2 && boxes[1].LinkGlyphs.Length == 1, "The linked code lost its icon.");
            foreach (var box in boxes)
            {
                var lines = box.Layout.GetLineMetrics();
                Check(lines.Length > 1 && box.InlineCode?.Count == lines.Length, "Expected one decoration per wrapped line.");
                var start = 0;
                foreach (var line in lines)
                {
                    var end = start + line.CharacterCount;
                    var icon = start == 0 && box == boxes[1] ? box.LinkGlyphs[0].SlotBounds.Width : 0;
                    Check(
                        Math.Abs(box.Layout.GetLeadingCharacterSpacing(start) - padding - icon) < .01
                        && box.Layout.GetTrailingCharacterSpacing(end - 1) == padding,
                        $"Code fragment {start}..{end} lost its padding at width {width}.");
                    start = end;
                }
            }
        }
    }

    private async Task InlineCodeLayout()
    {
        var theme = new ResourceDictionary
        {
            ["InlineCodeFontSize"] = 12d,
            ["InlineCodeBorderBrush"] = new SolidColorBrush(Colors.Gray),
            ["InlineCodePadding"] = new Thickness(2, 0, 2, 1),
            ["InlineCodeCornerRadius"] = 2d,
        };
        var viewer = new MarkdownViewer
        {
            Configuration = new MarkdownConfiguration
            {
                Theme = theme,
                LinkIcons = new Dictionary<string, MarkdownLinkIcon> { ["https:"] = new("\uE8A7") },
            },
            Width = 210,
            Text = "[`x`](https://example.org)\n\n<code>html</code>\n\n`one two three four five six seven eight nine`\n\n"
                   + "| Header |\n| --- |\n| `a\\|b` |",
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        MarkdownCanvasLayout.Box Box(string text) => reader.Layout!.Boxes.Single(b => b.Part.Text == text);

        var link = Box("x");
        var icon = link.LinkGlyphs.Single();
        Check(
            Math.Abs(link.Layout.GetLeadingCharacterSpacing(0) - 3 - icon.SlotBounds.Width) < .1
            && link.Layout.GetTrailingCharacterSpacing(0) == 3 && Box("html").Layout.GetFontSize(0) == 12,
            "The link icon replaced inline padding or HTML code missed its style.");
        var cell = Box("a|b");
        Check(
            cell.InlineCode is [_] && cell.Layout.GetLeadingCharacterSpacing(0) == 3 && cell.Layout.GetTrailingCharacterSpacing(2) == 3
            && cell.Layout.GetLeadingCharacterSpacing(1) == 0 && cell.Layout.GetTrailingCharacterSpacing(1) == 0,
            "An escaped table pipe added spacing inside the code.");
        var wrapped = reader.Layout!.Boxes.Single(b => b.Part.Text.StartsWith("one ", StringComparison.Ordinal));
        Check(
            wrapped.InlineCode is { Count: > 1 } spans && spans.Count == wrapped.Layout.LineCount
            && spans.All(s => s.Top >= -.01 && s.Bottom <= wrapped.Bounds.Height + .01),
            "Wrapped code lost a line or exceeded the paragraph.");
        var index = 0;
        foreach (var line in wrapped.Layout.GetLineMetrics())
        {
            Check(
                wrapped.Layout.GetLeadingCharacterSpacing(index) == 3
                && wrapped.Layout.GetTrailingCharacterSpacing(index + line.CharacterCount - 1) == 3,
                "A wrapped code fragment touched its border.");
            index += line.CharacterCount;
        }

        viewer.RenderResources = new ResourceDictionary { ["InlineCodeBorderThickness"] = 0d, ["InlineCodePadding"] = 4d };
        await WaitFor(
            () => reader.Layout?.Boxes.Count > 0 && Box("html").Layout.GetLeadingCharacterSpacing(0) == 4,
            () => "Local padding and a zero-width border did not override the shared style.");
        Check(Box("html").Layout.GetFontSize(0) == 12, "Overriding one property discarded the shared font size.");
    }

    private async Task InlineCodeStyles()
    {
        const string source = "Use `MMMM` here.\n\n[`Link`](https://example.org)\n\n`x`\n\n~~~text\nblock\n~~~";
        var viewer = new MarkdownViewer { Text = source, FontSize = 18, Width = 400, RequestedTheme = ElementTheme.Light };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        var document = viewer.Document;
        MarkdownCanvasLayout.Box Box(int index) => reader.Layout!.Boxes[index];

        var original = Box(0).InlineCode!.Single();
        var originalWidth = Box(0).Layout.LayoutBounds.Width;
        var originalHeight = Box(0).Bounds.Height;
        var block = Box(3).Layout.LayoutBounds;
        using var defaults = RenderLinkSample(reader, _ => null);
        Check(
            Box(0).Layout.GetFontSize(4) == 18 && Box(0).Layout.GetFontWeight(4).Weight == FontWeights.Normal.Weight
            && reader.Layout!.Metrics.InlineCode.CornerRadius == new CornerRadius(6) && reader.Layout.Metrics.CodeRadius == 6
            && reader.Layout.Metrics.InlineCode.Insets == default,
            "Inline code changed its default font, corners or spacing.");

        var resources = new ResourceDictionary
        {
            ["InlineCodePadding"] = new Thickness(5, 6, 7, 8),
            ["InlineCodeBorderThickness"] = new Thickness(2, 3, 4, 5),
            ["InlineCodeCornerRadius"] = new CornerRadius(0, 6, 3, 2),
            ["CodeCornerRadius"] = 10d,
            ["InlineCodeBorderBrush"] = new SolidColorBrush(Colors.Green),
            ["InlineCodeBackground"] = new SolidColorBrush(Colors.Gold),
            ["InlineCodeForeground"] = new SolidColorBrush(Colors.Red),
            ["LinkForeground"] = new SolidColorBrush(Colors.Blue),
        };
        viewer.RenderResources = resources;
        await WaitFor(
            () => reader.Layout?.Boxes.Count == 4 && Box(0).Bounds.Height > originalHeight + 10,
            () => "Inline code insets were not measured.");
        var padded = Box(0).InlineCode!.Single();
        Check(
            reader.Layout!.Metrics.InlineCode.CornerRadius == new CornerRadius(0, 6, 3, 2) && reader.Layout.Metrics.CodeRadius == 10,
            "Inline and block code lost their independent corner overrides.");
        Check(
            Math.Abs(padded.Width - original.Width - 18) < .1 && Math.Abs(padded.Height - original.Height - 22) < .1
            && Math.Abs(Box(0).Layout.LayoutBounds.Width - originalWidth - 18) < .1
            && padded.Top >= -.01 && padded.Bottom <= Box(0).Bounds.Height + .01
            && Box(2).Layout.GetLeadingCharacterSpacing(0) == 7 && Box(2).Layout.GetTrailingCharacterSpacing(0) == 11,
            $"Expected padding and border around one span. Original {original}, padded {padded}.");
        resources["InlineCodeFontSize"] = 26d;
        resources["InlineCodeFontWeight"] = FontWeights.Bold;
        viewer.RefreshRendering();
        await WaitFor(
            () => reader.Layout?.Boxes.Count == 4 && Box(0).Layout.GetFontSize(4) == 26,
            () => "Inline code font size was not refreshed.");
        Check(
            Box(0).Layout.GetFontSize(0) == 18 && Box(0).Layout.GetFontWeight(4).Weight == FontWeights.Bold.Weight
            && Box(0).Layout.GetFontWeight(8).Weight == FontWeights.Normal.Weight
            && Box(3).Layout.LayoutBounds == block && Box(3).InlineCode is null && Box(3).Layout.GetFontSize(0) == 18,
            "Inline font overrides affected plain text or fenced code.");

        using var normal = RenderLinkSample(reader, _ => null);
        using var selected = RenderLinkSample(reader, _ => null, new(0, Box(2).Part.End));
        using var restored = RenderLinkSample(reader, _ => null);
        var colors = normal.GetPixelColors();
        if (!reader.Layout!.Ink.IsHighContrast)
        {
            Check(
                colors.Contains(Colors.Red) && colors.Contains(Colors.Blue) && colors.Contains(Colors.Gold)
                && colors.Contains(Colors.Green) && !selected.GetPixelColors().Contains(Colors.Red),
                "The code foreground, background, border, link or selection color was lost.");
        }
        else
        {
            Check(!colors.Contains(Colors.Red) && !colors.Contains(Colors.Green), "Inline colors overrode high contrast.");
        }

        Check(colors.SequenceEqual(restored.GetPixelColors()), "Selection left stale inline code or link colors.");
        reader.Session.Select(4, 8);
        Check(reader.Session.Copy() is { Text: "MMMM", Markdown: "`MMMM`" }, "Decoration changed the copied code.");
        reader.Session.Select(0, 0);

        resources["InlineCodeBorderBrush"] = "invalid";
        resources["InlineCodeBorderThickness"] = new Thickness(-1);
        resources["InlineCodePadding"] = new Thickness(1, double.NaN, 1, 1);
        resources["InlineCodeCornerRadius"] = double.PositiveInfinity;
        resources["CodeCornerRadius"] = -1d;
        resources["InlineCodeFontSize"] = 0d;
        resources["InlineCodeFontWeight"] = default(Windows.UI.Text.FontWeight);
        viewer.RefreshRendering();
        await WaitFor(
            () => reader.Layout?.Boxes.Count == 4 && Box(0).Layout.GetFontSize(4) == 18,
            () => "Invalid inline code size did not restore inherited text size.");
        Check(
            Box(0).InlineCode!.Single() == original && Box(0).Layout.GetFontWeight(4).Weight == FontWeights.Normal.Weight
            && reader.Layout!.Metrics.InlineCode.CornerRadius == new CornerRadius(6) && reader.Layout.Metrics.CodeRadius == 6,
            "An invalid metric changed inline code defaults.");

        viewer.RenderResources = null;
        await WaitFor(
            () => reader.Layout?.Boxes.Count == 4 && reader.Layout.Ink.InlineCodeBackground != Colors.Gold,
            () => "Clearing resources did not restore inline code colors.");
        using var reset = RenderLinkSample(reader, _ => null);
        Check(
            ReferenceEquals(document, viewer.Document) && viewer.Text == source
            && reset.GetPixelColors().SequenceEqual(defaults.GetPixelColors()),
            "Clearing inline code resources failed to restore the original render or changed the source.");
    }
}
