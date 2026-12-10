// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task ViewerAppliesReadmeStylesAndOverrides()
    {
        const string source = "# Title\n\n> A fairly long quote that wraps across several lines when the available width shrinks.\n\n"
                              + "> [!TIP]\n> Try **this** and `that`.\n\n~~~txt\nplain code\n~~~\n\n~~~diagram\nchart input\n~~~";
        var viewer = new MarkdownViewer { Text = source, Width = 250, RequestedTheme = ElementTheme.Light };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);

        MarkdownCanvasLayout Layout()
        {
            return reader.Layout!;
        }

        MarkdownCanvasLayout.Box Box(string text)
        {
            return Layout().Boxes.Single(b => b.Part.Text.StartsWith(text, StringComparison.Ordinal));
        }

        var highContrast = new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast;
        Check(
            Layout().Metrics.RuleThickness == 1
            && Layout().Metrics.QuoteRailWidth == 4
            && Layout().Metrics.CodeRadius == 6
            && Layout().AlertTitles.Single().Label == "Tip"
            && Visuals<PathIcon>(reader).Any(icon => icon.Data is not null), "A rule, alert icon, or code panel was missing.");
        Check(
            (highContrast || Layout().Ink.Alerts["Tip"] == ColorsFromRgb(0x1A, 0x7F, 0x37)) && Box("Try").InlineCode?.Count == 1,
            "The alert or inline code did not use the theme.");
        var previous = Box("A fairly").Bounds.Height;
        viewer.Width = 140;
        await WaitFor(
            () => reader.Layout?.Boxes.FirstOrDefault(b => b.Part.Text.StartsWith("A fairly"))?.Bounds.Height > previous,
            () => "The quote did not reflow.");
        var code = Box("plain code");
        Check(
            code.Origin.Y >= code.Bounds.Top && code.Origin.Y + code.Layout.LayoutBounds.Height <= code.Bounds.Bottom + 1,
            "The code panel missed its text.");
        reader.Session.Select(Box("A fairly").Part.Start, code.Part.End);
        Check(
            reader.FindSelection().Contains("plain code") && reader.FindSelection().Contains("Try this"),
            "Selection did not span prose and code.");
        viewer.RequestedTheme = ElementTheme.Dark;
        if (!highContrast)
        {
            await WaitFor(
                () => reader.Layout?.Ink.Alerts["Tip"] == ColorsFromRgb(0x3F, 0xB9, 0x50), () => "The alert retained the light palette.");
        }

        var document = viewer.Document;
        var accent = new SolidColorBrush(Colors.Orange);
        viewer.BlockRendering += (_, e) =>
        {
            if (e.Block is { IsFencedCode: true, CodeLanguage: "diagram" } code)
            {
                Check(ReferenceEquals(code.Document, document), "A renderer received a separate snapshot.");
                e.Element = new TextBlock { Text = code.CodeBody, MaxWidth = 80 };
            }
        };
        var custom = new ResourceDictionary
        {
            ["Heading1Scale"] = 1.25,
            ["HeadingRuleThickness"] = 0d,
            ["QuoteRailWidth"] = 7d,
            ["TipForeground"] = accent,
            ["CodePadding"] = new Thickness(5),
            ["CodeFontFamily"] = new FontFamily("Courier New")
        };
        viewer.RenderResources = custom;
        await WaitFor(
            () => reader.Layout?.Metrics.QuoteRailWidth == 7
                  && reader.PreviewElements.OfType<TextBlock>().Any(t => t.Text == "chart input"),
            () => "The host replacement or style did not reach the canvas.");
        Check(
            Box("Title").Layout.GetFontSize(0) == 20
            && Layout().Metrics.RuleThickness == 0
            && Layout().Ink.Alerts["Tip"] == Colors.Orange
            && Box("plain code").Origin.X - Box("plain code").Bounds.Left == 5
            && Box("plain code").Layout.GetFontFamily(0) == "Courier New", "The per-viewer size, padding, font, or color was lost.");
        custom["Heading1Scale"] = 1.75;
        viewer.RefreshRendering();
        await WaitFor(
            () => reader.Layout?.Boxes.FirstOrDefault()?.Layout.GetFontSize(0) == 28, () => "The in-place style change did not apply.");
        Check(viewer.ScrollToHeading(document.Outline.Single()), "Refreshing lost the heading anchor.");
        viewer.RenderResources = null;
        await WaitFor(
            () => reader.Layout?.Boxes.FirstOrDefault()?.Layout.GetFontSize(0) == 32, () => "Default typography was not restored.");
        Check(ReferenceEquals(viewer.Document, document), "A style change replaced the document.");
    }

    private async Task ViewerStylesAreScopedPerInstance()
    {
        var kinds = new[] { "Note", "Tip", "Important", "Warning", "Caution" };
        var document = MarkdownDocumentSnapshot.Parse(
            string.Join("\n\n", kinds.Select(kind => $"> [!{kind.ToUpperInvariant()}]\n> Body.")));
        var left = new MarkdownViewer { Document = document, RequestedTheme = ElementTheme.Light };
        var right = new MarkdownViewer { Document = document, RequestedTheme = ElementTheme.Dark };
        var accent = new SolidColorBrush(Colors.Orange);
        var style = new ResourceDictionary();
        style.ThemeDictionaries["Dark"] = new ResourceDictionary { ["TipForeground"] = accent };
        right.RenderResources = style;
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(right, 1);
        grid.Children.Add(left);
        grid.Children.Add(right);
        this._window.Content = grid;
        var light = await WaitForReader(left);
        var dark = await WaitForReader(right);
        Check(
            light.Layout!.AlertTitles.Select(t => t.Label).SequenceEqual(kinds)
            && Visuals<PathIcon>(light).Count(icon => icon.Data is not null) == kinds.Length,
            "The default alert labels or icons were missing.");
        if (!new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast)
        {
            Check(
                light.Layout.Ink.Alerts.Values.Distinct().Count() == 5
                && dark.Layout!.Ink.Alerts["Tip"] == Colors.Orange
                && light.Layout.Ink.Alerts["Tip"] != Colors.Orange
                && light.Layout.Ink.Text != dark.Layout.Ink.Text, "The palettes leaked between instances.");
        }

        right.RequestedTheme = ElementTheme.Light;
        await WaitFor(
            () => dark.Layout?.Ink.Alerts["Tip"] == light.Layout.Ink.Alerts["Tip"], () => "The dark override survived the theme switch.");
    }

    private static Windows.UI.Color ColorsFromRgb(byte red, byte green, byte blue)
    {
        return Windows.UI.Color.FromArgb(255, red, green, blue);
    }
}
