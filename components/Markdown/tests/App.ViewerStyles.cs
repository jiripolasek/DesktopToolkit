// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using FontWeights = Microsoft.UI.Text.FontWeights;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task EditorStylingSample()
    {
        var page = new Samples.MarkdownStylingExample { Width = 450 };
        var editor = (MarkdownEditor)page.FindName("Editor");
        var style = (ComboBox)page.FindName("TextStyle");
        var toggle = (ToggleSwitch)page.FindName("ShowArtwork");
        var artwork = (FrameworkElement)page.FindName("Artwork");
        this._window.Content = new StackPanel { Children = { page, page.TakeSampleControls() } };
        var custom = editor.RenderResources;
        var original = editor.Text;

        bool HasBullet(string symbol) => editor.Layout?.Boxes.Any(box => box.Marker.Symbol == symbol) == true;

        await WaitFor(() => HasBullet("\u2726") && artwork.ActualWidth > 0, () => "The custom style or artwork did not load.");
        Check(
            editor.Configuration?.MathRenderer is null && !artwork.IsHitTestVisible,
            "The styling sample enabled math or intercepted input.");
        editor.FocusDocument();
        editor.SetCaretFromSourceOffset(original.Length);
        editor.Session.Replace(" Extra.", typing: true);
        toggle.IsOn = false;
        Check(
            artwork.Visibility == Visibility.Collapsed && editor.Margin.Top == 0 && editor.RenderResources == custom,
            "Hiding the artwork changed the text style or left a gap.");
        style.SelectedIndex = 1;
        await WaitFor(() => HasBullet("\u2022"), () => "Fluent did not restore standard bullets.");
        Check(
            editor.RenderResources is FluentMarkdownResources && artwork.Visibility == Visibility.Collapsed,
            "Switching to Fluent failed or restored the artwork.");
        style.SelectedIndex = 0;
        toggle.IsOn = true;
        await WaitFor(() => HasBullet("\u2726") && artwork.Visibility == Visibility.Visible, () => "The custom style did not return.");
        Check(editor.RenderResources == custom && editor.Margin.Top > 0, "The restored style or artwork lost its layout.");
        Check(editor.Text == original + " Extra." && editor.Undo() && editor.Text == original, "Changing styles lost an edit or undo.");
    }

    private async Task ViewerReleaseNoteTypography()
    {
        const string notes = "## Highlights\n\n**Faster** startup.\n\nMore fixes.\n\n### Tools\n\n"
                             + "- **Search** files\n\n  And folders\n  - Settings\n- [x] Done\n\n12. Numbered\n\n"
                             + "<table><tr><td><ul><li><strong>Cell</strong></li></ul></td></tr></table>";
        var viewer = new MarkdownViewer { Text = notes, FontSize = 14, Width = 320, Height = 480 };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);

        MarkdownCanvasLayout.Box Box(string text) => reader.Layout!.Boxes.Single(b => b.Part.Text == text);

        double Gap(string first, string next) => Box(next).Bounds.Top - Box(first).Bounds.Bottom;

        double Inset(string text) => Box(text).Origin.X - Box(text).Bounds.Left;

        var task = Inset("Done");
        var number = Inset("Numbered");
        Check(
            Math.Abs(Gap("Highlights", "Faster startup.") - 16) < .01 && Inset("Search files") == 2 * viewer.FontSize
            && Box("Search files").Marker.Left == Box("Faster startup.").Origin.X + viewer.FontSize
            && Box("And folders").Origin.X == Box("Search files").Origin.X
            && Box("Settings").Origin.X == Box("Search files").Origin.X + reader.Layout!.Metrics.ListIndent
            && Box("Faster startup.").Layout.GetFontWeight(0).Weight == FontWeights.SemiBold.Weight
            && Box("Faster startup.").Layout.GetFontWeight(7).Weight == FontWeights.Normal.Weight,
            "The default heading gap, bullet gutter or strong text weight changed.");

        var style = new ResourceDictionary
        {
            ["HeadingSpacing"] = 12d,
            ["HeadingSpacingAfter"] = 4d,
            ["ParagraphSpacing"] = 8d,
            ["ListBulletIndent"] = 0d,
            ["ListBulletSpacing"] = 6d,
            ["BoldFontWeight"] = FontWeights.Bold,
        };
        viewer.RenderResources = style;
        await WaitFor(
            () => reader.Layout?.Boxes.Count > 0 && Math.Abs(Gap("Tools", "Search files") - 4) < .01,
            () => "The heading gap before a list was not applied.");
        var bullet = Inset("Search files");
        Check(
            Math.Abs(Gap("Highlights", "Faster startup.") - 4) < .01 && Math.Abs(Gap("Faster startup.", "More fixes.") - 8) < .01
            && Math.Abs(Gap("More fixes.", "Tools") - 12) < .01, "Heading and paragraph gaps interfered with each other.");
        Check(
            Box("Search files").Marker.Left == Box("Faster startup.").Origin.X && bullet is > 6 and < 18
            && Math.Abs(Inset("And folders") - bullet) < .01 && Math.Abs(Inset("Settings") - bullet) < .01
            && Math.Abs(Inset("Cell") - reader.Layout!.Metrics.CellPadding.Left - bullet) < .01
            && Inset("Done") == task && Inset("Numbered") == number, "Bullet spacing lost alignment or moved another marker.");
        Check(
            Box("Search files").Layout.GetFontWeight(0).Weight == FontWeights.Bold.Weight
            && Box("Cell").Layout.GetFontWeight(0).Weight == FontWeights.Bold.Weight
            && Box("Highlights").Layout.GetFontWeight(0).Weight == FontWeights.SemiBold.Weight,
            "The bold override missed strong text or changed the heading.");

        style["ListBulletIndent"] = 9d;
        style["ListBulletSpacing"] = 0d;
        style["HeadingSpacingAfter"] = 0d;
        viewer.RefreshRendering();
        await WaitFor(
            () => reader.Layout?.Boxes.Count > 0 && Box("Search files").Marker.Left == Box("Faster startup.").Origin.X + 9
                  && Math.Abs(Inset("Search files") - (9 + bullet - 6)) < .01,
            () => "Setting the indent and zero spacing did not leave just the bullet width after the indent.");
        Check(Math.Abs(Gap("Tools", "Search files")) < .01, "Zero heading spacing was ignored.");

        style["ListBulletIndent"] = -1d;
        style["ListBulletSpacing"] = -1d;
        style["HeadingSpacingAfter"] = double.NaN;
        style["BoldFontWeight"] = default(Windows.UI.Text.FontWeight);
        viewer.RefreshRendering();
        await WaitFor(
            () => reader.Layout?.Boxes.Count > 0 && Inset("Search files") == 2 * viewer.FontSize,
            () => "Negative bullet spacing was used.");
        Check(
            Math.Abs(Gap("Tools", "Search files") - 8) < .01
            && Box("Search files").Layout.GetFontWeight(0).Weight == FontWeights.SemiBold.Weight,
            "Invalid resources did not fall back to paragraph spacing and semibold text.");

        viewer.RenderResources = null;
        viewer.FontSize = 20;
        await WaitFor(
            () => reader.Layout?.Boxes.Count > 0 && Math.Abs(Gap("Tools", "Search files") - 16) < .01
                  && Inset("Search files") == 40 && Box("Search files").Marker.Left == Box("Faster startup.").Origin.X + 20,
            () => "Restoring defaults did not scale the bullet and text with the body font.");
    }

    private async Task MixedListLayout()
    {
        const string text = "- Parent\n  1. Number\n  2. Next\n- Tasks\n  - [x] Child\n\n"
                            + "<table><tr><td><ul><li>Outer<ol><li>Inner</li></ol></li></ul></td></tr></table>";
        var viewer = new MarkdownViewer { Text = text, Width = 480 };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        MarkdownCanvasLayout.Box Box(string text) => reader.Layout!.Boxes.Single(b => b.Part.Text == text);

        foreach (var size in new[] { 16, 20, 32 })
        {
            viewer.FontSize = size;
            await WaitFor(
                () => reader.Layout?.Boxes.Count > 0 && Box("Parent").Layout.GetFontSize(0) == size,
                () => "The list did not pick up the new font size.");
            CheckChild("Parent", "Number");
            CheckChild("Tasks", "Child");
            CheckChild("Outer", "Inner");
        }

        viewer.RenderResources = new() { ["ListIndent"] = 24d, ["List1BulletSymbol"] = ">>>" };
        await WaitFor(() => reader.Layout?.Boxes.Count > 0 && Box("Parent").Marker.Symbol == ">>>",
            () => "The custom bullet was not applied.");
        CheckChild("Parent", "Number");
        CheckChild("Tasks", "Child");
        CheckChild("Outer", "Inner");

        void CheckChild(string parent, string child)
        {
            var outer = Box(parent);
            var inner = Box(child);
            var indent = reader.Layout!.Metrics.ListIndent;
            Check(
                inner.Marker.Left > outer.Marker.Left && inner.Origin.X >= outer.Origin.X + indent - .01,
                $"{child} at {inner.Marker.Left}/{inner.Origin.X} lost its indent below {parent} at {outer.Marker.Left}/{outer.Origin.X}.");
        }
    }

    private async Task ViewerLevelStyles()
    {
        const string source = "# Title\n\nIntro\n\n## Changes\n\n- First\n\n  Continued\n  - Second\n    - Third\n\n"
                              + "### Tools\n\n###### Details\n\n**Strong**\n\n> - Quoted\n\n1. Ordered\n   - Child\n\n- [x] Done\n\n"
                              + "<table><tr><td><ul><li>Outer<ul><li>Inner</li></ul></li></ul></td></tr></table>";
        var resources = new ResourceDictionary
        {
            ["HeadingFontWeight"] = FontWeights.Medium,
            ["HeadingSpacing"] = 13d,
            ["HeadingSpacingAfter"] = 5d,
            ["Heading2FontWeight"] = FontWeights.Bold,
            ["Heading2Spacing"] = 7d,
            ["Heading2SpacingAfter"] = 0d,
            ["Heading2LineHeight"] = 2d,
            ["Heading6Spacing"] = 3d,
            ["ListBulletSymbol"] = "-",
            ["List1BulletSymbol"] = ">>>",
            ["List2BulletSymbol"] = "\u25C6",
        };
        var viewer = new MarkdownViewer { Text = source, Width = 400, FontSize = 14, RenderResources = resources };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        var document = viewer.Document;
        MarkdownCanvasLayout.Box Box(string text) => reader.Layout!.Boxes.Single(b => b.Part.Text == text);

        double Gap(string first, string next) => Box(next).Bounds.Top - Box(first).Bounds.Bottom;

        Check(
            Box("Title").Layout.GetFontWeight(0).Weight == FontWeights.Medium.Weight
            && Box("Changes").Layout.GetFontWeight(0).Weight == FontWeights.Bold.Weight
            && Box("Strong").Layout.GetFontWeight(0).Weight == FontWeights.SemiBold.Weight
            && Math.Abs(Box("Changes").Layout.LineSpacing - 42) < .01,
            "The level weight or line height was ignored, or the heading weight affected inline strong text.");
        Check(
            Math.Abs(Gap("Title", "Intro") - 5) < .01 && Math.Abs(Gap("Intro", "Changes") - 7) < .01
            && Math.Abs(Gap("Changes", "First")) < .01 && Math.Abs(Gap("Third", "Tools") - 13) < .01
            && Math.Abs(Gap("Tools", "Details") - 3) < .01,
            "The heading level did not control its own spacing.");
        Check(
            Box("First").Marker.Symbol == ">>>" && Box("Second").Marker.Symbol == "\u25C6" && Box("Third").Marker.Symbol == "-"
            && Box("First").Origin.X - Box("First").Marker.Left > viewer.FontSize
            && Box("Continued").Marker.Symbol == "" && Box("Continued").Origin.X == Box("First").Origin.X,
            "The bullet symbol, its measured width or the continuation indent was lost.");
        Check(
            Box("Quoted").Marker.Symbol == ">>>" && Box("Child").Marker.Symbol == "\u25C6"
            && Box("Outer").Marker.Symbol == ">>>" && Box("Inner").Marker.Symbol == "\u25C6"
            && Box("Ordered").Marker.Symbol == "1." && Box("Done").Part.TaskOffset >= 0
            && Box("Done").Marker.Symbol == Box("Done").Part.Marker,
            "List depth counted a quote or table, skipped an ordered parent or changed another marker.");

        resources["Heading2FontWeight"] = default(Windows.UI.Text.FontWeight);
        resources["Heading2Spacing"] = -1d;
        resources["Heading2SpacingAfter"] = double.NaN;
        resources["List1BulletSymbol"] = " ";
        resources["List2BulletSymbol"] = "a\nb";
        viewer.RefreshRendering();
        await WaitFor(
            () => reader.Layout?.Boxes.Count > 0 && Box("First").Marker.Symbol == "-" && Box("Second").Marker.Symbol == "-",
            () => "Invalid bullet symbols did not fall back to the shared symbol.");
        Check(
            Math.Abs(Gap("Intro", "Changes") - 13) < .01 && Math.Abs(Gap("Changes", "First") - 5) < .01
            && Box("Changes").Layout.GetFontWeight(0).Weight == FontWeights.Medium.Weight,
            "Invalid heading overrides did not fall back to shared settings.");

        viewer.RenderResources = null;
        await WaitFor(
            () => reader.Layout?.Boxes.Count > 0 && Box("First").Marker.Symbol == "\u2022" && Box("Inner").Marker.Symbol == "\u25E6",
            () => "Clearing resources did not restore Markdown and HTML bullets.");
        Check(
            ReferenceEquals(viewer.Document, document) && viewer.Text == source
            && Box("Changes").Layout.GetFontWeight(0).Weight == FontWeights.SemiBold.Weight
            && Math.Abs(Gap("Intro", "Changes") - 24) < .01 && Math.Abs(Gap("Changes", "First") - 16) < .01,
            "Level styling changed the source or persisted after reset.");
    }

    private async Task ViewerLevelColors()
    {
        var resources = new ResourceDictionary
        {
            ["HeadingForeground"] = new SolidColorBrush(Colors.Teal),
            ["Heading2Foreground"] = new SolidColorBrush(Colors.Red),
            ["MutedHeadingForeground"] = new SolidColorBrush(Colors.Maroon),
            ["LinkForeground"] = new SolidColorBrush(Colors.Blue),
            ["ListBulletSymbol"] = "\u25C6",
            ["ListBulletForeground"] = new SolidColorBrush(Colors.Green),
            ["List2BulletForeground"] = new SolidColorBrush(Colors.Purple),
        };
        var viewer = new MarkdownViewer
        {
            Text = "## MMMM [Link](https://example.org)\n\n###### Details\n\n- First\n  - Second\n\n1. Ordered\n\n- [x] Done",
            Width = 400, FontSize = 22, RenderResources = resources,
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        MarkdownCanvasLayout.Box Box(string text) => reader.Layout!.Boxes.Single(b => b.Part.Text == text);

        var ink = reader.Layout!.Ink;
        var heading = Box("MMMM Link").Part;
        using var normal = RenderLinkSample(reader, _ => null);
        using var selected = RenderLinkSample(reader, _ => null, new(heading.Start, heading.End));
        using var restored = RenderLinkSample(reader, _ => null);
        var colors = normal.GetPixelColors();
        Check(
            Box("Ordered").Marker.Foreground == ink.Text && Box("Done").Marker.Foreground == ink.Text
            && Box("First").Marker.Foreground == (ink.IsHighContrast ? ink.Text : Colors.Green)
            && Box("Second").Marker.Foreground == (ink.IsHighContrast ? ink.Text : Colors.Purple),
            "A bullet color missed its level or changed a number or task marker.");
        if (ink.IsHighContrast)
        {
            Check(!colors.Contains(Colors.Teal) && !colors.Contains(Colors.Red), "Heading colors overrode high contrast.");
            return;
        }

        Check(
            colors.Contains(Colors.Red) && colors.Contains(Colors.Blue) && colors.Contains(Colors.Teal)
            && colors.Contains(Colors.Green) && colors.Contains(Colors.Purple) && !colors.Contains(Colors.Maroon),
            "A shared or level brush failed to render or overrode a link.");
        Check(
            !selected.GetPixelColors().Contains(Colors.Red) && restored.GetPixelColors().SequenceEqual(colors),
            "Selection failed to hide or restore a heading or link color.");

        resources["Heading2Foreground"] = "invalid";
        resources["List2BulletForeground"] = 1d;
        viewer.RefreshRendering();
        await WaitFor(
            () => reader.Layout?.Boxes.Count > 0 && Box("Second").Marker.Foreground == Colors.Green,
            () => "An invalid bullet brush did not fall back to the shared foreground.");
        using var fallback = RenderLinkSample(reader, _ => null);
        Check(!fallback.GetPixelColors().Contains(Colors.Red), "An invalid heading brush retained its previous color.");

        viewer.RenderResources = new ResourceDictionary { ["MutedHeadingForeground"] = new SolidColorBrush(Colors.Maroon) };
        await WaitFor(
            () => reader.Layout?.Boxes.Count > 0 && Box("First").Marker.Foreground == ink.Text,
            () => "Clearing bullet colors did not restore the body foreground.");
        using var legacy = RenderLinkSample(reader, _ => null);
        Check(legacy.GetPixelColors().Contains(Colors.Maroon), "H6 lost the original muted heading brush.");
    }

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

    private async Task FluentReadingStyle()
    {
        const string source = "# Journal\n\nUse `date` here.\n\n- Entry\n\n~~~text\nfirst entry\n~~~";
        var fluent = new FluentMarkdownResources();
        Check(
            MarkdownConfiguration.FindResource(fluent, "CodeBlockBackground", "HighContrast") is null
            && MarkdownConfiguration.FindResource(fluent, "InlineCodeBackground", "HighContrast") is null
            && MarkdownConfiguration.FindResource(fluent, "LinkForeground", "HighContrast") is null,
            "Fluent must leave high contrast colors to the system.");
        var editor = new MarkdownEditor { Text = source, Height = 220, RenderResources = fluent, RequestedTheme = ElementTheme.Dark };
        var viewer = new MarkdownViewer { Document = editor.Document, RenderResources = fluent, RequestedTheme = ElementTheme.Light };
        this._window.Content = new StackPanel { Children = { viewer, editor } };
        var reader = await WaitForReader(viewer);
        await WaitFor(() => editor.Layout?.Boxes.Count > 0, () => "Fluent editor did not render.");
        foreach (var layout in new[] { reader.Layout!, editor.Layout! })
        {
            Check(
                layout.Boxes[0].Layout.GetFontSize(0) == 28 && layout.Boxes[1].Layout.GetFontSize(0) == 14
                && layout.Metrics.RuleThickness == 0
                && layout.Metrics.Headings[1].GapAfter == 4 && layout.Metrics.BulletIndent == 0
                && layout.Metrics.CodeRadius == 8 && layout.Metrics.InlineCode.CornerRadius == new CornerRadius(4),
                "The Fluent dictionary did not reach both controls.");
        }

        var light = reader.Layout!.Ink;
        var dark = editor.Layout!.Ink;
        if (!light.IsHighContrast)
        {
            Check(
                light.CodeBackground.R == 0 && dark.CodeBackground.R == 255
                && light.InlineCodeBackground.R == 0 && dark.InlineCodeBackground.R == 255 && light.Link != dark.Link,
                $"Fluent palette mismatch. Blocks {light.CodeBackground}/{dark.CodeBackground}, "
                + $"inline {light.InlineCodeBackground}/{dark.InlineCodeBackground}, links {light.Link}/{dark.Link}.");
            viewer.RequestedTheme = ElementTheme.Dark;
            await WaitFor(
                () => reader.Layout?.Ink.CodeBackground == dark.CodeBackground && reader.Layout.Ink.Link == dark.Link,
                () => "The viewer kept the previous Fluent palette.");
        }

        viewer.RenderResources = new FluentMarkdownResources { ["CodeCornerRadius"] = 0d, ["InlineCodeCornerRadius"] = 2d };
        await WaitFor(
            () => reader.Layout?.Metrics.CodeRadius == 0 && reader.Layout.Metrics.InlineCode.CornerRadius == new CornerRadius(2),
            () => "Local corner overrides did not take precedence over Fluent.");
        Check(
            reader.Layout!.Metrics.RuleThickness == 0 && editor.Layout!.Metrics.CodeRadius == 8
            && editor.Layout.Metrics.InlineCode.CornerRadius == new CornerRadius(4),
            "The local overrides replaced the preset or leaked to the editor.");

        viewer.FontSize = editor.FontSize = 16;
        viewer.RefreshRendering();
        editor.RefreshRendering();
        await WaitFor(
            () => reader.Layout?.Boxes[1].Layout.GetFontSize(0) == 16 && editor.Layout?.Boxes[1].Layout.GetFontSize(0) == 16,
            () => "An explicit 16-DIP size was mistaken for the style default.");
        viewer.FontSize = 19;
        editor.FontSize = 18;
        await WaitFor(
            () => reader.Layout?.Boxes[1].Layout.GetFontSize(0) == 19 && editor.Layout?.Boxes[1].Layout.GetFontSize(0) == 18,
            () => "The Fluent body size took precedence over FontSize.");
        viewer.ClearValue(Control.FontSizeProperty);
        editor.ClearValue(Control.FontSizeProperty);
        await WaitFor(
            () => reader.Layout?.Boxes[1].Layout.GetFontSize(0) == 14 && editor.Layout?.Boxes[1].Layout.GetFontSize(0) == 14,
            () => "Clearing FontSize did not restore Fluent body text.");
        viewer.RenderResources = null;
        editor.RenderResources = null;
        await WaitFor(
            () => reader.Layout?.Boxes[1].Layout.GetFontSize(0) == 16 && editor.Layout?.Boxes[1].Layout.GetFontSize(0) == 16,
            () => "Removing Fluent did not restore the GitHub body size.");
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
