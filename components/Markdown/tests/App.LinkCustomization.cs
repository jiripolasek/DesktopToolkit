// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Runtime.InteropServices;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task GalleryLinkActions()
    {
        var sample = new Samples.MarkdownLinkActionsExample { Width = 440 };
        this._window.Content = sample;
        var viewer = Visuals<MarkdownViewer>(sample).Single();
        var reader = await WaitForReader(viewer);
        var layout = reader.Layout!;
        var boxes = layout.Boxes;
        var toggle = Visuals<ToggleSwitch>(sample).Single();
        var registryLink = boxes[0].Part.Markup.Single(markup => markup.Address is not null);
        var linkStart = boxes[0].Part.Start + registryLink.Start;
        var labelRange = ReaderPeer(reader).Range(linkStart, linkStart + 1);
        const int underlineAttribute = (int)AutomationTextAttributesEnum.UnderlineStyleAttribute;
        reader.UpdateMousePosition(null);
        Check(
            !toggle.IsOn && Equals(labelRange.GetAttributeValue(underlineAttribute), (int)AutomationTextDecorationLineStyle.None),
            "The Gallery did not start with the link underline hidden.");
        toggle.IsOn = true;
        Check(
            ReferenceEquals(reader.Layout, layout)
            && Equals(labelRange.GetAttributeValue(underlineAttribute), (int)AutomationTextDecorationLineStyle.Dash),
            "The Gallery switch did not restore the resting underline without reflow.");
        toggle.IsOn = false;
        Check(
            Equals(labelRange.GetAttributeValue(underlineAttribute), (int)AutomationTextDecorationLineStyle.None),
            "The Gallery switch did not hide the resting underline again.");
        Check(
            boxes[0].LinkGlyphs is [var registryIcon]
            && boxes[1].LinkGlyphs is [var webIcon]
            && registryIcon.Icon.Glyph != webIcon.Icon.Glyph
            && registryIcon.Icon.Placement == MarkdownLinkIconPlacement.BeforeLabel
            && webIcon.Icon.Placement == MarkdownLinkIconPlacement.AfterLabel
            && webIcon.SlotBounds.Width < registryIcon.SlotBounds.Width
            && webIcon.Foreground == (layout.Ink.IsHighContrast ? layout.Ink.Link : layout.Ink.SecondaryForeground),
            "The sample did not display a small, muted trailing icon for web links.");
        var imageIcons = boxes[2].LinkGlyphs.Select(glyph => glyph.Icon.Image).OfType<MarkdownImageSource>().ToArray();
        Check(imageIcons.Length == 2, "The Gallery did not set a bitmap and SVG icon.");
        Check(
            boxes[3].Part.Text == "Last check for Contoso settings returned Ready."
            && boxes[3].Part.Runs.Count(r => r.Token is not null) == 2
            && boxes[3].LinkGlyphs.Length == 0, "The Gallery lost its tokens or decorated them as ordinary links.");
        var review = boxes[4].Part;
        var person = review.Runs.Single(run => run.Text == "Maya Chen");
        var start = review.Start + person.Start;
        var end = start + person.Text.Length;
        Check(
            person.Token?.Style?.Icon?.Glyph == "\uE77B"
            && review.Markup.Any(mark => mark.ActivationAddress == "person:maya")
            && boxes[4].LinkGlyphs.Length == 0
            && review.Runs.Any(run => run.Text == "Logo.svg" && run.Token?.Style?.Icon?.Image is not null),
            "The Gallery did not convert the person link to one actionable badge.");
        if (!layout.Ink.IsHighContrast)
        {
            var green = Windows.UI.Color.FromArgb(255, 0x0F, 0x73, 0x4D);
            using var normal = RenderLinkSample(reader, _ => null);
            using var selected = RenderLinkSample(reader, _ => null, new(start, end));
            var area = layout.Rectangles(start, end).Single();
            var pixels = normal.GetPixelColors((int)area.Left, (int)area.Top, (int)area.Width, (int)area.Height);
            Check(
                pixels.Contains(green)
                && pixels.Any(color => color.R > 235 && color.G > 235 && color.B > 235)
                && !selected.GetPixelColors().Contains(green), "The badge lost its green fill, light text or selection colors.");
        }

        await WaitFor(
            () => imageIcons.All(image => reader.LoadedLinkIcon(image) is not null),
            () => "The Gallery did not load its embedded link artwork.");

        var web = LinkMenu(boxes[1].Part);
        var registry = LinkMenu(boxes[0].Part);
        Check(
            !web.Items.OfType<MenuFlyoutItem>().Any(item => item.Text == "Copy registry path")
            && registry.Items.OfType<MenuFlyoutItem>().Any(item => item.Text == "Copy registry path")
            && registry.Items.Any(item => AutomationProperties.GetAutomationId(item) == "CanvasCopyAddress"),
            "The registry action did not appear alongside the built-in actions for the sample's registry link.");

        Invoke(registry.Items.OfType<MenuFlyoutItem>().Single(item => AutomationProperties.GetAutomationId(item) == "CanvasOpenLink"));
        await WaitFor(
            () => Visuals<TextBlock>(sample).Any(text =>
                text.Visibility == Visibility.Visible && text.Text == "Registry key\nHKEY_CURRENT_USER\\Software\\Contoso\\My App"),
            () => "The sample did not preview the decoded registry key.");

        reader.Session.Select(start, end);
        Check(
            reader.ContextMenuAt(default, keyboard: true)!.Items.OfType<MenuFlyoutItem>().Any(item => item.Text == "View profile"),
            "The person badge did not offer a profile command.");
        var personNode = ReaderPeer(reader).Nodes.Single(node => node.GetName() == "Maya Chen");
        Check(
            personNode.GetHelpText().Contains("Product designer", StringComparison.Ordinal), "The profile had no accessible description.");
        personNode.Invoke();
        await WaitFor(
            () => Visuals<TextBlock>(sample).Any(text =>
                text.Visibility == Visibility.Visible && text.Text == "Maya Chen\nProduct designer at Contoso"),
            () => "The person badge did not preview the profile.");

        MenuFlyout LinkMenu(CanvasParagraph part)
        {
            var link = part.Markup.Single(group => group.Address is not null);
            var at = part.Start + link.Start + 1;
            reader.Session.Select(at, at);
            return reader.ContextMenuAt(default, keyboard: true)!;
        }
    }

    private async Task ViewerLinkContextMenu()
    {
        const string label = "Contoso settings";
        const string address = "regedit2://HKCU/Software/Contoso/My%20App?view=64";
        var destination = new Uri(address);
        MarkdownResourceRequest offered = default;
        string? text = null;
        var invocations = 0;
        var menuRequests = 0;
        var options = new MarkdownConfiguration
        {
            ResolveResource = request => request.Address == "key" ? destination : request.ResolvedUri,
            AddLinkContextMenuItems = (request, displayText, items) =>
            {
                menuRequests++;
                offered = request;
                text = displayText;
                var copyPath = new MenuFlyoutItem { Text = "Copy registry path" };
                copyPath.Click += (_, _) => invocations++;
                items.Add(copyPath);
            },
        };
        var viewer = new MarkdownViewer
        {
            Text = "Read [Contoso **settings**](key).",
            DocumentUri = new("https://example.test/guide.md"),
            Configuration = options,
            Width = 300,
            Height = 110,
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        var part = reader.Session.Document.Parts[0];
        var link = part.Markup.Single(group => group.Address == "key");
        var region = reader.Layout!.Rectangles(part.Start + link.Start, part.Start + link.End).First();
        var point = new Point(region.Left + region.Width / 2, region.Top + region.Height / 2);

        var pointerMenu = reader.ContextMenuAt(point)!;
        reader.Session.Select(part.Start + link.Start + 1, part.Start + link.Start + 1);
        var keyboardMenu = reader.ContextMenuAt(point, keyboard: true)!;
        foreach (var menu in new[] { pointerMenu, keyboardMenu })
        {
            Check(
                menu.Items.Any(item => AutomationProperties.GetAutomationId(item) == "CanvasOpenLink")
                && menu.Items.Any(item => AutomationProperties.GetAutomationId(item) == "CanvasCopyAddress"),
                "The host link action displaced a built-in action.");
            Invoke(menu.Items.OfType<MenuFlyoutItem>().Single(item => item.Text == "Copy registry path"));
        }

        await WaitFor(() => invocations == 2, () => "The host link actions were not invoked.");
        Check(
            offered.Kind == MarkdownResourceKind.Link
            && offered.Address == "key"
            && offered.DocumentUri == viewer.DocumentUri
            && offered.ResolvedUri == destination
            && text == label, $"The host received '{offered.ResolvedUri}' and '{text}'.");
        reader.Session.Select(part.Start, part.Start);
        Check(
            !reader.ContextMenuAt(point, keyboard: true)!.Items.OfType<MenuFlyoutItem>().Any(item => item.Text == "Copy registry path"),
            "The host link item appeared in a plain text context menu.");

        viewer.Text = "[Contoso settings](key)";
        await WaitForReader(viewer);
        var linkBox = reader.Layout!.Boxes.Single();
        var blank = new Point(linkBox.Origin.X + linkBox.Layout.LayoutBounds.Right + 40, point.Y);
        Check(
            reader.ContextMenuAt(blank)!.Items.All(item => AutomationProperties.GetAutomationId(item) != "CanvasOpenLink")
            && menuRequests == 2, "Blank space to the right of a link opened its context actions.");

        options.AddLinkContextMenuItems = (_, _, _) => throw new InvalidOperationException();
        Check(
            reader.ContextMenuAt(point)!.Items.Any(item => AutomationProperties.GetAutomationId(item) == "CanvasOpenLink")
            && viewer.Diagnostics.Any(d => d.Operation == nameof(MarkdownConfiguration.AddLinkContextMenuItems)),
            "A failed menu callback did not preserve the built-in actions.");

        options.AddLinkContextMenuItems = (_, _, _) => menuRequests++;
        options.ResolveResource = _ =>
        {
            options.AddLinkContextMenuItems = null;
            return destination;
        };
        await WaitForReader(viewer);
        Check(
            reader.ContextMenuAt(point)!.Items.Any(item => AutomationProperties.GetAutomationId(item) == "CanvasOpenLink")
            && menuRequests == 2, "Link resolution invoked a menu callback that the host had removed.");

        options.ResolveResource = null;
        options.AddLinkContextMenuItems = (_, _, items) =>
        {
            items.Add(new MenuFlyoutItem { Text = "Stale action" });
            options.AddLinkContextMenuItems = null;
        };
        await WaitForReader(viewer);
        Check(
            reader.ContextMenuAt(point)!.Items.OfType<MenuFlyoutItem>().All(item => item.Text != "Stale action"),
            "An action from a superseded callback remained in the menu.");
    }

    private async Task ViewerLinkIcons()
    {
        const string source = "[**Contoso** settings][target] continued\n\n[Contoso settings](other)\n\n[target]: registry:HKCU";
        var options = new MarkdownConfiguration();
        var viewer = new MarkdownViewer
        {
            Text = source,
            DocumentUri = new("https://example.test/guide.md"),
            Configuration = options,
            ViewportRenderingThreshold = 1,
            Width = 310,
            Height = 160,
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        var baseline = reader.Layout!.Boxes[0];
        var plainWidth = baseline.Layout.LayoutBounds.Width;
        var plainHeight = baseline.Layout.LayoutBounds.Height;
        var snapshot = viewer.Document;
        var plainText = baseline.Part.Text;
        options.LinkIcons = new Dictionary<string, MarkdownLinkIcon> { ["registry:"] = new("\uE713"), ["REGISTRY:hkcu"] = new("\uE8A7"), };
        await WaitFor(() => reader.Layout?.Boxes[0].LinkGlyphs.Length == 1, () => "The viewer did not draw the configured link glyph.");

        var layout = reader.Layout!;
        var box = layout.Boxes[0];
        var glyph = box.LinkGlyphs.Single();
        Check(
            viewer.Document == snapshot
            && box.Part.Text == plainText
            && box.Layout.LayoutBounds.Height == plainHeight
            && box.Layout.LayoutBounds.Width > plainWidth
            && layout.Boxes[1].LinkGlyphs.Length == 0
            && glyph.Icon.Glyph == "\uE8A7", "The icon changed the text, line height or the undecorated link.");
        var iconPoint = new Point(
            box.Origin.X + glyph.Bounds.X + glyph.Bounds.Width / 2, box.Origin.Y + glyph.Bounds.Y + glyph.Bounds.Height / 2);
        Check(
            reader.ContextMenuAt(iconPoint)!.Items.Any(item => AutomationProperties.GetAutomationId(item) == "CanvasOpenLink"),
            "The icon did not hit-test as part of the link.");

        using (var pixels = RenderLinkSample(reader, _ => null))
        {
            var x = (int)Math.Ceiling(box.Origin.X + glyph.Bounds.Left);
            var y = (int)Math.Ceiling(box.Origin.Y + glyph.Bounds.Top);
            Check(
                pixels.GetPixelColors(x, y, (int)glyph.Bounds.Width - 1, (int)glyph.Bounds.Height - 1).Any(pixel => pixel.A > 64),
                "The reserved icon space contained no drawn glyph.");
        }

        viewer.Width = Math.Ceiling(plainWidth) + viewer.Padding.Left + viewer.Padding.Right + 1;
        await WaitFor(
            () => reader.Layout?.Boxes[0] is { LinkGlyphs.Length: 1 } b && b.Layout.GetLineMetrics().Length > 1,
            () => "The decorated text did not wrap at a narrow width.");
        viewer.Text = source.Replace("[target]: registry:HKCU", "[target]: other", StringComparison.Ordinal);
        await WaitForReader(viewer);
        Check(reader.Layout!.Boxes[0].LinkGlyphs.Length == 0, "A new reference destination inherited a stale icon.");
        options.LinkIcons = new Dictionary<string, MarkdownLinkIcon>();
        await WaitFor(
            () => reader.Layout?.Boxes[0] is { } b && Math.Abs(b.Layout.LayoutBounds.Width - plainWidth) < .1,
            () => "Clearing the link icon rules did not restore the original text width.");

        viewer.Width = 310;
        viewer.Text = "[![Logo](ms-appx:///Assets/StoreLogo.png)](registry)\n\n[\u05E9\u05B8\u05DC\u05D5\u05DD](registry:rtl)";
        options.MeasureImage = _ => new(48, 48);
        reader = await WaitForReader(viewer);
        var plainImage = reader.Layout!.Boxes[0].Pictures.Single();
        options.LinkIcons = new Dictionary<string, MarkdownLinkIcon>
        {
            ["registry"] = new("\uE8A7"), ["registry:rtl"] = new("\uE8A7") { Placement = MarkdownLinkIconPlacement.AfterLabel },
        };
        await WaitFor(() => reader.Layout?.Boxes[1].LinkGlyphs.Length == 1, () => "The viewer did not decorate a right-to-left link.");
        layout = reader.Layout!;
        var rtlBox = layout.Boxes[1];
        var rtlGlyph = rtlBox.LinkGlyphs.Single();
        var trailing = rtlBox.Layout.GetCaretPosition(rtlGlyph.Start, true);
        Check(
            Math.Abs(rtlGlyph.SlotBounds.Left - trailing.X) < .1,
            "The trailing glyph was placed on the wrong side of the right-to-left label.");
        var linkedImage = layout.Boxes[0];
        Check(
            linkedImage.LinkGlyphs.Length == 1 && linkedImage.Pictures.Single().Size == plainImage.Size,
            "The linked image lost its icon or changed size.");
        var pictureBounds = layout.ImageBounds(linkedImage.Part, 0)!.Value;
        var pictureGlyph = linkedImage.LinkGlyphs.Single().SlotBounds;
        Check(
            pictureBounds.Left >= linkedImage.Origin.X + pictureGlyph.Right - .1
            && layout.CharacterAt(linkedImage, new(linkedImage.Origin.X + pictureGlyph.Left + 1, pictureBounds.Top + 20)) is
                { Picture: false }, "The linked icon and picture hit targets overlapped.");
        using var bitmap = CanvasBitmap.CreateFromColors(linkedImage.Layout.Device, [Microsoft.UI.Colors.Magenta], 1, 1);
        using var imagePixels = RenderLinkSample(reader, _ => bitmap);
        var imagePixel = imagePixels.GetPixelColors((int)pictureBounds.Right - 2, (int)pictureBounds.Top + 20, 1, 1).Single();
        Check(imagePixel == Microsoft.UI.Colors.Magenta, "The image was not drawn within its measured bounds.");
        using var selectedPixels = RenderLinkSample(reader, _ => bitmap, new(linkedImage.Part.Start, linkedImage.Part.End));
        var glyphX = (int)Math.Ceiling(linkedImage.Origin.X + pictureGlyph.Left);
        var glyphY = (int)Math.Ceiling(linkedImage.Origin.Y + pictureGlyph.Top);
        var glyphWidth = (int)Math.Floor(pictureGlyph.Width) - 1;
        var glyphHeight = (int)Math.Floor(pictureGlyph.Height) - 1;
        var normalGlyph = imagePixels.GetPixelColors(glyphX, glyphY, glyphWidth, glyphHeight);
        Check(
            normalGlyph.Any(color => color.A > 0)
            && normalGlyph.SequenceEqual(selectedPixels.GetPixelColors(glyphX, glyphY, glyphWidth, glyphHeight)),
            "An image-only selection changed its link icon foreground outside the highlight.");
    }

    private async Task ViewerLinkIconDecoration()
    {
        var trailingIcon = new MarkdownLinkIcon("\u25CF", "Segoe UI") { Placement = MarkdownLinkIconPlacement.AfterLabel };
        var leadingIcon = new MarkdownLinkIcon("\u25A0", "Segoe UI");
        var viewer = new MarkdownViewer
        {
            Text = """
                   [MMMM](https://github.com/example/project/issues/42)

                   [MMMM](https://github.com/example/project/pull/42)

                   [MMMM](https://github.com/example/project/wiki)

                   [MMMM](https://github.com/example/project/issues/43)
                   """,
            Width = 400,
            FontSize = 24,
            Configuration = new MarkdownConfiguration
            {
                LinkIcons = new Dictionary<string, MarkdownLinkIcon> { ["https:"] = new("\uE8A7") },
                LinkIconPatterns = (MarkdownLinkIconPattern[])
                [
                    new("https://github.com/example/project/issues/43", default),
                    new("HTTPS://GITHUB.COM/*/*/ISSUES/*", trailingIcon),
                    new("https://github.com/*/*/pull/*", leadingIcon),
                ],
            },
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        var boxes = reader.Layout!.Boxes;
        Check(
            boxes[0].LinkGlyphs.Single().Icon == trailingIcon
            && boxes[1].LinkGlyphs.Single().Icon == leadingIcon
            && boxes[2].LinkGlyphs.Single().Icon.Glyph == "\uE8A7"
            && boxes[3].LinkGlyphs.Length == 0, "The destination patterns did not select the expected icons or override the prefix rule.");

        using var pixels = RenderLinkSample(reader, _ => null);
        CheckDecoration(boxes[0], after: true);
        CheckDecoration(boxes[1], after: false);

        viewer.Width = 205;
        viewer.Text = "[A long label that wraps across multiple lines](https://github.com/example/project/issues/42)";
        await WaitForReader(viewer);
        await WaitFor(
            () => reader.Layout?.Boxes[0].LinkGlyphs is [var glyph] && glyph.SlotBounds.Top > 0,
            () => "The trailing icon did not reach the last line of the wrapped link.");

        void CheckDecoration(MarkdownCanvasLayout.Box box, bool after)
        {
            var glyph = box.LinkGlyphs.Single();
            var slot = glyph.SlotBounds;
            var line = box.Layout.GetLineMetrics().Single();
            Check(
                glyph.Start == (after ? box.Part.Text.Length - 1 : 0)
                && Math.Abs(glyph.Bounds.Y + glyph.Bounds.Height / 2 - slot.Y - slot.Height / 2) < .1,
                "The icon was not attached to the expected edge or centered on the line.");

            var label = box.Layout.GetCharacterRegions(0, box.Part.Text.Length).Single().LayoutBounds;
            var labelX = box.Origin.X + label.Left + (after ? 2 : slot.Width + 2);
            var slotX = (int)Math.Ceiling(box.Origin.X + slot.Left + 1);
            var y = (int)Math.Ceiling(box.Origin.Y + line.Baseline);
            var height = (int)Math.Floor(box.Origin.Y + slot.Bottom) - y;
            Check(
                pixels.GetPixelColors((int)labelX, y, 4, height).Any(pixel => pixel.A > 64)
                && pixels.GetPixelColors(slotX, y, (int)slot.Width - 2, height).All(pixel => pixel.A < 8),
                "The label lost its underline or the underline extended into the icon slot.");

            var iconPoint = new Point(
                box.Origin.X + glyph.Bounds.X + glyph.Bounds.Width / 2, box.Origin.Y + glyph.Bounds.Y + glyph.Bounds.Height / 2);
            Check(
                reader.ContextMenuAt(iconPoint)!.Items.Any(item => AutomationProperties.GetAutomationId(item) == "CanvasOpenLink"),
                "The icon did not hit-test as part of the link.");
        }
    }

    private static CanvasRenderTarget RenderLinkSample(
        MarkdownEditor reader,
        Func<MarkdownImageSource, CanvasBitmap?> image,
        CanvasSelection selection = default,
        Func<MarkdownImageSource, double, (CanvasBitmap Bitmap, Size Intrinsic)?>? linkIconBitmap = null,
        MarkdownCanvasLayout.LinkHover? hover = null,
        float dpi = 96)
    {
        var current = reader.Layout!;
        var pixels = new CanvasRenderTarget(
            current.Boxes[0].Layout.Device, (float)reader.ActualWidth, (float)Math.Ceiling(current.Height), dpi);
        using var drawing = pixels.CreateDrawingSession();
        drawing.Clear(Microsoft.UI.Colors.Transparent);
        drawing.TextAntialiasing = CanvasTextAntialiasing.Grayscale;
        current.Draw(drawing, reader.Session.Document, selection, 0, current.Height, false, false, false, image, linkIconBitmap, hover);
        return pixels;
    }

    private async Task ViewerAlignsLinkUnderlines()
    {
        foreach (var (family, size, label) in new[] { ("Segoe UI Variable Text", 16, "MMMMMMMM"), ("Cambria", 30, "**MMMMMMMM**"), })
        {
            var style = new MarkdownLinkStyle { Underline = MarkdownLinkUnderline.Dashed, HoverUnderline = MarkdownLinkUnderline.Solid };
            var configuration = new MarkdownConfiguration { LinkStyle = style };
            var viewer = new MarkdownViewer
            {
                Configuration = configuration,
                Text = $"[{label}](item:1)",
                FontFamily = new FontFamily(family),
                FontSize = size,
                Width = 380,
                Height = 145,
            };
            this._window.Content = viewer;
            var reader = await WaitForReader(viewer);
            var box = reader.Layout!.Boxes[0];
            var hover = new MarkdownCanvasLayout.LinkHover(box.Part, box.Part.Markup.Single(markup => markup.Address is not null));
            foreach (var dpi in new[] { 96f, 192f })
            {
                configuration.LinkStyle = style;
                using var dashed = RenderLinkSample(reader, _ => null, dpi: dpi);
                using var solid = RenderLinkSample(reader, _ => null, hover: hover, dpi: dpi);
                configuration.LinkStyle = style with { Underline = MarkdownLinkUnderline.Dotted };
                using var dotted = RenderLinkSample(reader, _ => null, dpi: dpi);

                var solidCenter = UnderlineCenter(solid, box, dpi);
                var dashedCenter = UnderlineCenter(dashed, box, dpi);
                var dottedCenter = UnderlineCenter(dotted, box, dpi);
                Check(
                    Math.Abs(solidCenter - dashedCenter) <= 1 && Math.Abs(solidCenter - dottedCenter) <= 1,
                    $"Underlines for {family} at {dpi} DPI were centered at solid {solidCenter:F2}, dashed {dashedCenter:F2}, dotted {dottedCenter:F2}.");
            }
        }

        static double UnderlineCenter(CanvasRenderTarget drawing, MarkdownCanvasLayout.Box box, float dpi)
        {
            var scale = dpi / 96;
            var label = box.Layout.GetCharacterRegions(0, box.Part.Length)[0].LayoutBounds;
            var line = box.Layout.GetLineMetrics()[0];
            var left = (int)Math.Ceiling((box.Origin.X + label.Left + 2) * scale);
            var right = (int)Math.Floor((box.Origin.X + label.Right - 2) * scale);
            var top = (int)Math.Ceiling((box.Origin.Y + label.Top + line.Baseline) * scale);
            var bottom = (int)Math.Floor((box.Origin.Y + label.Bottom) * scale);
            var pixels = drawing.GetPixelColors(left, top, right - left, bottom - top);
            var ink = 0;
            var weightedRows = 0;
            for (var index = 0; index < pixels.Length; index++)
            {
                var alpha = pixels[index].A;
                ink += alpha;
                weightedRows += alpha * (index / (right - left));
            }

            Check(ink > 0, "An underline did not draw below its text baseline.");
            return top + (double)weightedRows / ink;
        }
    }

    private async Task ViewerStylesLinkLabels()
    {
        const string label = "MMMMMMMM";
        var hoverColor = Microsoft.UI.Colors.Magenta;
        var iconColor = Microsoft.UI.Colors.Gray;
        var patterns = new MarkdownLinkStylePattern[]
        {
            new(
                "ACTION:?",
                new()
                {
                    Underline = MarkdownLinkUnderline.Dashed,
                    HoverUnderline = MarkdownLinkUnderline.Solid,
                    HoverForeground = hoverColor
                }),
            new("action:*", new() { Underline = MarkdownLinkUnderline.None }),
            new("note:*", new() { Underline = MarkdownLinkUnderline.None, HoverUnderline = MarkdownLinkUnderline.Dotted }),
            new("https:*", new() { HoverForeground = hoverColor }), new("inline:*", new() { Underline = MarkdownLinkUnderline.None }),
        };
        var configuration = new MarkdownConfiguration
        {
            LinkStylePatterns = patterns,
            LinkIcons = new Dictionary<string, MarkdownLinkIcon>
            {
                ["action:"] = new("\u25CF", "Segoe UI") { Placement = MarkdownLinkIconPlacement.AfterLabel, FontScale = 0.6 },
                ["https:"] = new("\u25CF", "Segoe UI")
                {
                    Placement = MarkdownLinkIconPlacement.AfterLabel, FontScale = 0.6, Foreground = iconColor,
                },
            },
        };
        patterns[0] = default;
        var viewer = new MarkdownViewer
        {
            Text = $"[{label}](action:1)\n\n[{label}](note:1)\n\n[{label}](https://example.com)\n\n[MMMM<ins>MMMM</ins>](inline:1)",
            Width = 440,
            Height = 320,
            FontSize = 30,
            Configuration = configuration,
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        var layout = reader.Layout!;
        var action = layout.Boxes[0];
        var note = layout.Boxes[1];
        var external = layout.Boxes[2];
        var explicitUnderline = layout.Boxes[3];
        var before = action.Bounds;
        var arrangement = layout.ArrangementVersion;
        reader.UpdateMousePosition(null);
        var automation = new MarkdownCanvasAutomationPeer(reader);

        int UnderlineAt(MarkdownCanvasLayout.Box box, int at = 0)
        {
            return (int)automation.Range(box.Part.Start + at, box.Part.Start + at + 1).GetAttributeValue(40030);
        }

        Check(
            UnderlineAt(action) == (int)AutomationTextDecorationLineStyle.Dash
            && UnderlineAt(note) == (int)AutomationTextDecorationLineStyle.None
            && UnderlineAt(external) == (int)AutomationTextDecorationLineStyle.Single
            && UnderlineAt(explicitUnderline, 4) == (int)AutomationTextDecorationLineStyle.Single,
            "UI Automation did not report the configured and authored underline styles.");
        const int underlineAttribute = (int)AutomationTextAttributesEnum.UnderlineStyleAttribute;
        const int solid = (int)AutomationTextDecorationLineStyle.Single;
        var mixed = automation.Range(explicitUnderline.Part.Start, explicitUnderline.Part.End);
        var both = automation.Range(external.Part.Start, explicitUnderline.Part.End);
        Check(
            Equals(mixed.GetAttributeValue(underlineAttribute), DependencyProperty.UnsetValue)
            && both.FindAttribute(underlineAttribute, solid, backward: false)?.GetText(-1) == label
            && both.FindAttribute(underlineAttribute, solid, backward: true)?.GetText(-1) == "MMMM",
            "UI Automation did not expose a mixed range or find the first and last solid underlines.");

        using var normal = RenderLinkSample(reader, _ => null);
        var dashes = UnderlineColumns(normal, action, 0, label.Length);
        Check(
            dashes.Any(pixel => pixel)
            && dashes.Any(pixel => !pixel)
            && UnderlineColumns(normal, note, 0, label.Length).All(pixel => !pixel)
            && UnderlineColumns(normal, external, 0, label.Length).All(pixel => pixel),
            "Normal underlines did not distinguish dashed, hidden, and default links.");
        Check(
            UnderlineColumns(normal, explicitUnderline, 0, 4).All(pixel => !pixel)
            && UnderlineColumns(normal, explicitUnderline, 4, 4).All(pixel => pixel),
            "Hiding the link underline also removed the authored underline.");

        var actionPointer = LabelPoint(action);
        _ = reader.CursorAt(actionPointer, followLinks: true, out var hoverAction);
        _ = reader.CursorAt(actionPointer, followLinks: false, out var editingHover);
        _ = reader.CursorAt(new Point(action.Bounds.Right - 2, actionPointer.Y), followLinks: true, out var outsideHover);
        Check(hoverAction is { Start: 0 } && editingHover is null && outsideHover is null, "Hover did not follow hyperlink hit testing.");
        using var hovered = RenderLinkSample(reader, _ => null, hover: hoverAction);
        Check(
            UnderlineColumns(hovered, action, 0, label.Length).All(pixel => pixel)
            && UnderlineColumns(hovered, note, 0, label.Length).All(pixel => !pixel),
            "Hover did not apply the solid underline to only the pointed link.");
        if (!layout.Ink.IsHighContrast)
        {
            Check(
                hovered.GetPixelColors().Contains(hoverColor)
                && GlyphInk(normal, action) == layout.Ink.Link
                && GlyphInk(hovered, action) == hoverColor,
                "The hovered label and its inherited trailing glyph did not use the hover foreground.");
            _ = reader.CursorAt(LabelPoint(external), followLinks: true, out var hoverExternal);
            using var externalHovered = RenderLinkSample(reader, _ => null, hover: hoverExternal);
            Check(
                externalHovered.GetPixelColors().Contains(hoverColor) && GlyphInk(externalHovered, external) == iconColor,
                "The hover foreground replaced the explicit glyph foreground.");
            using var selected = RenderLinkSample(reader, _ => null, new(action.Part.Start, action.Part.End), hover: hoverAction);
            Check(
                !selected.GetPixelColors().Contains(hoverColor) && GlyphInk(selected, action) == layout.Ink.SelectedText,
                "Hover color overrode the selection foreground.");
        }

        _ = reader.CursorAt(LabelPoint(note), followLinks: true, out var hoverNote);
        using var dotted = RenderLinkSample(reader, _ => null, hover: hoverNote);
        var dots = UnderlineColumns(dotted, note, 0, label.Length);
        Check(
            dots.Any(pixel => pixel) && dots.Any(pixel => !pixel) && !dots.SequenceEqual(dashes),
            "The previously hidden link did not draw a dotted underline on hover.");
        Check(UnderlineColumns(dotted, action, 0, label.Length).SequenceEqual(dashes), "Hover left the previous link styled.");

        var slot = action.LinkGlyphs.Single().SlotBounds;
        var line = action.Layout.GetLineMetrics()[0];
        var y = (int)Math.Ceiling(action.Origin.Y + line.Baseline);
        foreach (var drawing in new[] { normal, hovered })
        {
            Check(
                drawing.GetPixelColors(
                    (int)Math.Ceiling(action.Origin.X + slot.Left + 1), y, (int)slot.Width - 2,
                    (int)Math.Floor(action.Origin.Y + slot.Bottom) - y).All(pixel => pixel.A < 8),
                "A link underline extended into the icon slot.");
        }

        Check(configuration.ShowLinkUnderlinesAtRest, "The default configuration hid resting underlines.");
        configuration.ShowLinkUnderlinesAtRest = false;
        using var hiddenAtRest = RenderLinkSample(reader, _ => null);
        using var hiddenThenHovered = RenderLinkSample(reader, _ => null, hover: hoverAction);
        Check(
            UnderlineColumns(hiddenAtRest, action, 0, label.Length).All(pixel => !pixel)
            && UnderlineColumns(hiddenAtRest, external, 0, label.Length).All(pixel => !pixel)
            && UnderlineColumns(hiddenAtRest, explicitUnderline, 4, 4).All(pixel => pixel)
            && UnderlineColumns(hiddenThenHovered, action, 0, label.Length).All(pixel => pixel)
            && UnderlineAt(action) == (int)AutomationTextDecorationLineStyle.None,
            "Hiding resting underlines missed a link, changed authored formatting, or hid the hover underline.");
        configuration.ShowLinkUnderlinesAtRest = true;
        using var restored = RenderLinkSample(reader, _ => null);
        Check(
            ReferenceEquals(reader.Layout, layout)
            && layout.ArrangementVersion == arrangement
            && UnderlineColumns(restored, action, 0, label.Length).SequenceEqual(dashes),
            "Restoring resting underlines reflowed the document or lost the link's patterned underline.");

        configuration.LinkStylePatterns = [];
        configuration.LinkStyle = new() { Underline = MarkdownLinkUnderline.None };
        using var updated = RenderLinkSample(reader, _ => null);
        Check(
            ReferenceEquals(reader.Layout, layout)
            && layout.ArrangementVersion == arrangement
            && action.Bounds == before
            && action.LinkGlyphs.Single().SlotBounds == slot
            && UnderlineColumns(updated, external, 0, label.Length).All(pixel => !pixel),
            "Updating the default link style changed geometry or left the old underline visible.");
        configuration.LinkStyle = new() { Underline = MarkdownLinkUnderline.Dotted };
        Check(
            UnderlineAt(external) == (int)AutomationTextDecorationLineStyle.Dot,
            "UI Automation did not report the updated dotted underline.");
        configuration.ShowLinkUnderlinesAtRest = false;
        _ = reader.CursorAt(LabelPoint(external), followLinks: true, out var hoverDotted);
        using var inheritedDotted = RenderLinkSample(reader, _ => null, hover: hoverDotted);
        var inheritedColumns = UnderlineColumns(inheritedDotted, external, 0, label.Length);
        Check(
            UnderlineAt(external) == (int)AutomationTextDecorationLineStyle.None
            && inheritedColumns.Any(pixel => pixel)
            && inheritedColumns.Any(pixel => !pixel), "With resting underlines hidden, a hovered link lost its inherited dotted style.");

        static Point LabelPoint(MarkdownCanvasLayout.Box box)
        {
            var region = box.Layout.GetCharacterRegions(0, 1)[0].LayoutBounds;
            return new(box.Origin.X + region.X + region.Width / 2, box.Origin.Y + region.Y + region.Height / 2);
        }

        static Windows.UI.Color GlyphInk(CanvasRenderTarget drawing, MarkdownCanvasLayout.Box box)
        {
            var glyph = box.LinkGlyphs.Single().Bounds;
            var x = (int)(box.Origin.X + glyph.X + glyph.Width / 2);
            var y = (int)(box.Origin.Y + glyph.Y + glyph.Height / 2);
            return drawing.GetPixelColors(x, y, 1, 1).Single();
        }

        static bool[] UnderlineColumns(CanvasRenderTarget drawing, MarkdownCanvasLayout.Box box, int start, int count)
        {
            var region = box.Layout.GetCharacterRegions(start, count)[0].LayoutBounds;
            var right = box.LinkGlyphs is [var icon] ? Math.Min(region.Right, icon.SlotBounds.Left) : region.Right;
            var left = (int)Math.Ceiling(box.Origin.X + region.Left + 2);
            var y = (int)Math.Ceiling(box.Origin.Y + region.Top + box.Layout.GetLineMetrics()[0].Baseline);
            var width = (int)Math.Floor(box.Origin.X + right - 2) - left;
            var height = (int)Math.Floor(box.Origin.Y + region.Bottom) - y;
            var colors = drawing.GetPixelColors(left, y, width, height);
            return Enumerable.Range(0, width).Select(x => Enumerable.Range(0, height).Any(row => colors[row * width + x].A > 64)).ToArray();
        }
    }

    private async Task ViewerUsesDefaultLinkHoverColor()
    {
        foreach (var (theme, color) in new[]
                 {
                     (ElementTheme.Light, Microsoft.UI.Colors.DarkBlue), (ElementTheme.Dark, Microsoft.UI.Colors.LightSkyBlue)
                 })
        {
            var viewer = new MarkdownViewer
            {
                Text = "[MMMM](https://example.com) [MMMM](https://example.org)",
                RequestedTheme = theme,
                Width = 370,
                Height = 145,
                FontSize = 28,
            };
            this._window.Content = viewer;
            var reader = await WaitForReader(viewer);
            var layout = reader.Layout!;
            var box = layout.Boxes[0];
            var first = box.Part.Markup.First(link => link.Address is not null);
            var bounds = box.Layout.GetCharacterRegions(first.Start, 1)[0].LayoutBounds;
            var point = new Point(box.Origin.X + bounds.X + bounds.Width / 2, box.Origin.Y + bounds.Y + bounds.Height / 2);
            reader.UpdateMousePosition(null);
            using var normal = RenderLinkSample(reader, _ => null);
            reader.UpdateMousePosition(point);
            if (layout.Ink.IsHighContrast)
            {
                Check(layout.Ink.LinkHoverForeground is null, "The default hover palette replaced the high contrast link color.");
                continue;
            }

            Check(reader.HoveredLink is { Start: 0 }, "A default link did not enter the hovered state.");
            using var hovered = RenderLinkSample(reader, _ => null, hover: reader.HoveredLink);
            Check(
                layout.Ink.LinkHoverForeground == color
                && !normal.GetPixelColors().Contains(color)
                && hovered.GetPixelColors().Contains(color)
                && hovered.GetPixelColors().Contains(layout.Ink.Link)
                && box.LinkStyles is null, "The default hover tint affected another link or generated underline styles for plain links.");

            reader.UpdateMousePosition(null);
            using var left = RenderLinkSample(reader, _ => null, hover: reader.HoveredLink);
            Check(left.GetPixelColors().SequenceEqual(normal.GetPixelColors()), "Leaving the link retained the hover color.");
        }
    }

    private async Task ViewerStylesVisibleLinkLabels()
    {
        var resolutions = 0;
        var viewer = new MarkdownViewer
        {
            Text = string.Join(' ', Enumerable.Range(0, 400).Select(i => $"[Item {i:D3}](action:{i})")),
            Width = 340,
            Height = 170,
            Configuration = new MarkdownConfiguration
            {
                LinkStylePatterns = (MarkdownLinkStylePattern[])[new("action:*", new() { Underline = MarkdownLinkUnderline.Dashed })],
                ResolveResource = request =>
                {
                    resolutions++;
                    return request.ResolvedUri;
                },
            },
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        await WaitFor(() => reader.Layout?.Boxes[0].LinkStyles?.Spans.Length > 0, () => "Visible link labels were not styled.");
        var top = reader.Layout!.Boxes[0];
        var last = top.Part.Markup.Last(link => link.Address is not null).Start;
        var firstStyles = top.LinkStyles!;
        Check(
            firstStyles.Spans.Length < 100 && firstStyles.Spans.All(span => span.Start < last),
            "Styling the visible part of a long paragraph evaluated all its links.");

        reader.Reveal(top.Part.Start + last, alignToTop: false);
        await WaitFor(
            () => reader.Layout?.Boxes[0].LinkStyles?.Spans.Any(span => span.Start == last) == true,
            () => "The bottom link did not get styled after scrolling.");
        var lastStyles = reader.Layout!.Boxes[0].LinkStyles!;
        Check(
            lastStyles.Spans.All(span => span.Start > 0) && ReferenceEquals(lastStyles.Lines, firstStyles.Lines) && resolutions == 0,
            "Scrolling rebuilt line metrics, retained the old style range, or resolved addresses.");
    }

    private async Task EditorStylesLinkHoverWithSiblingFocus(bool routed = false)
    {
        var previousWindow = routed ? GetForegroundWindow() : 0;
        var editor = new MarkdownEditor
        {
            Width = 390,
            Height = 140,
            Text = "[Preview](item:1)",
            Configuration = new MarkdownConfiguration { LinkStyle = new() { HoverUnderline = MarkdownLinkUnderline.Dashed } },
        };
        var sibling = new TextBox();
        this._window.Content = new StackPanel { Children = { sibling, editor } };
        await WaitFor(() => editor.Layout?.Boxes.Count == 1, () => "The editable link did not render.");
        if (routed)
        {
            this._window.Activate();
        }

        Check(sibling.Focus(FocusState.Programmatic), "Could not focus the sibling control.");
        var box = editor.Layout!.Boxes[0];
        var label = box.Layout.GetCharacterRegions(0, 1)[0].LayoutBounds;
        var pointer = new Point(box.Origin.X + label.Left + label.Width / 2, box.Origin.Y + label.Top + label.Height / 2);
        editor.UpdateMousePosition(pointer);
        if (routed)
        {
            await this.VerifyRoutedLinkHover(editor, sibling, previousWindow);
            return;
        }

        editor.RefreshPointerCursor(control: true);
        Check(
            editor.HoveredLink is { Start: 0 } && sibling.FocusState != FocusState.Unfocused,
            "Ctrl did not highlight the stationary link with focus on the sibling control.");
        editor.RefreshPointerCursor(control: false);
        Check(editor.HoveredLink is null, "Releasing Ctrl left the stationary link highlighted.");
        editor.UpdateMousePosition(null);
        editor.RefreshPointerCursor(control: true);
        Check(editor.HoveredLink is null, "A modifier change restored hover after the pointer left.");
    }

    private async Task VerifyRoutedLinkHover(MarkdownEditor editor, TextBox sibling, nint previousWindow)
    {
        var window = WinRT.Interop.WindowNative.GetWindowHandle(this._window);
        var pressed = false;
        try
        {
            await WaitFor(() => GetForegroundWindow() == window, () => "The live keyboard test needs the foreground test window.");
            Check(
                (GetAsyncKeyState((int)Windows.System.VirtualKey.Control) & 0x8000) == 0 && editor.HoveredLink is null,
                "Ctrl was already down before the live keyboard test.");
            SendTestControl(release: false);
            pressed = true;
            await WaitFor(() => editor.HoveredLink is { Start: 0 }, () => "Ctrl did not reach the editor from the shared XAML root.");
            SendTestControl(release: true);
            pressed = false;
            await WaitFor(() => editor.HoveredLink is null, () => "Releasing Ctrl left the stationary link highlighted.");
            Check(sibling.FocusState != FocusState.Unfocused, "Keyboard routing moved focus away from the sibling control.");
            Console.WriteLine("PASS RoutedLinkHoverWithSiblingFocus");
        }
        finally
        {
            if (pressed)
            {
                SendTestControl(release: true);
            }

            if (previousWindow != 0 && previousWindow != window && GetForegroundWindow() == window)
            {
                _ = SetForegroundWindow(previousWindow);
            }
        }
    }

    private static void SendTestControl(bool release)
    {
        var input = new TestKeyboardInput { Type = 1, VirtualKey = (ushort)Windows.System.VirtualKey.Control, Flags = release ? 2U : 0U, };
        Check(SendInput(1, in input, Marshal.SizeOf<TestKeyboardInput>()) == 1, "Could not send Ctrl to the test window.");
    }

    [LibraryImport("user32.dll")]
    private static partial uint SendInput(uint count, in TestKeyboardInput input, int size);

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    private static partial int SetForegroundWindow(nint window);

    [LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int key);

    private async Task ViewerStylesLinkLabelsAroundEmoji()
    {
        var configuration = new MarkdownConfiguration
        {
            EmojiProvider = new GEmojiSharpProvider(),
            LinkStyle = new() { Underline = MarkdownLinkUnderline.Dashed },
            OpenImageAsync = (_, _) => Task.FromResult(typeof(App).Assembly.GetManifestResourceStream("MarkdownToolkit.Helpers.png")),
        };
        var viewer = new MarkdownViewer
        {
            Text = "[Before :shipit: after](item:1)", Width = 390, Height = 140, Configuration = configuration
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        var box = reader.Layout!.Boxes[0];
        var emoji = box.Part.Runs.Single(run => run.EmojiArtwork is not null);
        await WaitFor(() => reader.LoadedImage(emoji.EmojiArtwork!) is not null, () => "The emoji artwork did not load.");
        box = reader.Layout!.Boxes[0];
        using (RenderLinkSample(reader, reader.LoadedImage))
        {
            Check(
                box.Pictures.Count == 1
                && !box.Layout.GetUnderline(emoji.Start)
                && box.LinkStyles!.Spans.Single().Underlines
                    .All(range => range.End <= emoji.Start || range.Start >= emoji.Start + emoji.Text.Length),
                "A custom underline included the inline artwork.");
        }

        configuration.OpenImageAsync = (_, _) => Task.FromException<Stream?>(new IOException("Offline fixture."));
        await WaitFor(
            () => reader.IsImageUnavailable(emoji.EmojiArtwork!) && reader.Layout?.Boxes[0].Pictures.Count == 0,
            () => "The emoji did not fall back to its shortcode.");
        box = reader.Layout!.Boxes[0];
        using (RenderLinkSample(reader, _ => null))
        {
            Check(
                box.LinkStyles!.Spans.Single().Underlines
                    .Any(range => range.Start <= emoji.Start && range.End >= emoji.Start + emoji.Text.Length),
                "The shortcode did not get its link underline when artwork became unavailable.");
        }
    }

    private async Task ViewerStylesLinkIcons()
    {
        const string key = "ExampleLinkIconForeground";
        var fallback = Microsoft.UI.Colors.DarkOrange;
        var light = Microsoft.UI.Colors.Purple;
        var icon = new MarkdownLinkIcon("\u25CF", "Segoe UI")
        {
            Placement = MarkdownLinkIconPlacement.AfterLabel, FontScale = 0.6, Foreground = fallback, ForegroundResourceKey = key,
        };
        var resources = new ResourceDictionary();
        resources.ThemeDictionaries["Light"] = new ResourceDictionary { [key] = new SolidColorBrush(light) };
        var viewer = new MarkdownViewer
        {
            Text = "[Styled](style:1)\n\n[Default](default:1)",
            Width = 400,
            FontSize = 30,
            RequestedTheme = ElementTheme.Light,
            RenderResources = resources,
            Configuration = new MarkdownConfiguration
            {
                LinkIcons = new Dictionary<string, MarkdownLinkIcon>
                {
                    ["style:"] = icon, ["default:"] = new("\u25CF", "Segoe UI") { FontScale = double.NaN },
                },
            },
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        var layout = reader.Layout!;
        var box = layout.Boxes[0];
        var styled = box.LinkGlyphs.Single();
        var standard = layout.Boxes[1].LinkGlyphs.Single();
        var expected = layout.Ink.IsHighContrast ? layout.Ink.Link : light;
        Check(
            Math.Abs(styled.Layout!.GetFontSize(0) - 18) < .1
            && Math.Abs(standard.Layout!.GetFontSize(0) - 21.6) < .1
            && styled.SlotBounds.Width < standard.SlotBounds.Width
            && styled.Foreground == expected, "The glyph did not use the scaled size, reserved width, or theme foreground.");

        using var unselected = RenderLinkSample(reader, _ => null);
        using var selected = RenderLinkSample(reader, _ => null, new(box.Part.Start, box.Part.End));
        var centerX = (int)(box.Origin.X + styled.Bounds.Left + styled.Bounds.Width / 2);
        var centerY = (int)(box.Origin.Y + styled.Bounds.Top + styled.Bounds.Height / 2);
        Check(
            unselected.GetPixelColors(centerX, centerY, 1, 1).Single() == expected
            && selected.GetPixelColors(centerX, centerY, 1, 1).Single() == layout.Ink.SelectedText,
            "The drawn glyph did not use its foreground or the selection foreground.");

        if (!layout.Ink.IsHighContrast)
        {
            viewer.RequestedTheme = ElementTheme.Dark;
            await WaitFor(
                () => reader.Layout?.Boxes[0].LinkGlyphs.Single().Foreground == fallback,
                () => "The glyph did not fall back to its explicit color after the theme changed.");
        }
    }

    private async Task ViewerLoadsImageLinkIcons()
    {
        const string bitmapPath = "icons/package.png";
        const string svgPath = "icons/vector.svg";
        const string svg
            = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 40 20'><rect width='40' height='20' fill='#00ff00'/></svg>";
        var bitmapIcon = MarkdownLinkIcon.FromImage(bitmapPath);
        var svgIcon = MarkdownLinkIcon.FromImage(svgPath) with { Placement = MarkdownLinkIconPlacement.AfterLabel };
        var loaded = new List<MarkdownImageRequest>();
        var resolved = new List<string>();
        var viewer = new MarkdownViewer
        {
            Text = "[One](png:1) and [Two](png:2)  \n" + string.Join("  \n", Enumerable.Repeat("Content", 10)) + "  \n[Vector](svg:1)",
            DocumentUri = new("https://example.test/guide/README.md"),
            Width = 385,
            Height = 170,
            FontSize = 24,
            Configuration = new MarkdownConfiguration
            {
                LinkIcons = new Dictionary<string, MarkdownLinkIcon> { ["png:"] = bitmapIcon },
                LinkIconPatterns = (MarkdownLinkIconPattern[])[MarkdownLinkIconPattern.FromCallback("svg:*", (_, _) => svgIcon)],
                ResolveResource = request =>
                {
                    if (request.Kind == MarkdownResourceKind.Image)
                    {
                        resolved.Add(request.Address);
                    }

                    return request.ResolvedUri;
                },
                OpenImageAsync = (request, _) =>
                {
                    loaded.Add(request);
                    return Task.FromResult<Stream?>(
                        request.Address switch
                        {
                            bitmapPath => typeof(App).Assembly.GetManifestResourceStream("MarkdownToolkit.Helpers.png"),
                            svgPath => new MemoryStream(System.Text.Encoding.UTF8.GetBytes(svg)),
                            _ => null,
                        });
                },
            },
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        await WaitFor(() => reader.LoadedLinkIcon(bitmapIcon.Image!) is not null, () => "The shared bitmap icon did not load.");

        var part = reader.Session.Document.Parts.Single();
        var firstBox = reader.Layout!.BoxFor(part);
        var firstVector = firstBox.LinkGlyphs.Single(glyph => glyph.Icon.Image == svgIcon.Image);
        var bitmapGlyph = firstBox.LinkGlyphs.First(glyph => glyph.Icon.Image == bitmapIcon.Image);
        var bitmap = reader.LoadedLinkIcon(bitmapIcon.Image!)!.Value;
        var pixelsWide = (uint)Math.Ceiling(bitmapGlyph.Bounds.Width * reader.XamlRoot.RasterizationScale);
        var target = part.Markup.Single(markup => markup.Address == "svg:1");
        Check(
            firstBox.LinkGlyphs.Count(glyph => glyph.Icon.Image == bitmapIcon.Image) == 2
            && firstBox.Origin.Y + firstVector.Bounds.Top > reader.ActualHeight
            && loaded.Select(request => request.Address).SequenceEqual(resolved)
            && loaded[0].DesiredPixelWidth == pixelsWide && loaded[0].DesiredPixelHeight == pixelsWide
            && resolved is [bitmapPath], "The layout loaded an offscreen icon or fetched a repeated bitmap more than once.");
        Check(
            bitmap.Intrinsic.Width == 288 && BitmapSide(bitmap.Bitmap) == pixelsWide,
            "The bitmap was retained at source resolution or lost its original dimensions.");

        viewer.FontSize = 30;
        await WaitFor(
            () => reader.LoadedLinkIcon(bitmapIcon.Image!) is { Bitmap: var larger } && BitmapSide(larger) > pixelsWide,
            () => "The bitmap thumbnail did not grow with the visible icon slot.");
        firstVector = reader.Layout!.BoxFor(part).LinkGlyphs.Single(glyph => glyph.Icon.Image == svgIcon.Image);
        var initialHeight = reader.Layout.Height;
        reader.Reveal(part.Start + target.Start, alignToTop: false);
        await WaitFor(
            () => reader.LoadedLinkIcon(svgIcon.Image!) is not null, () => "The SVG icon did not load when it entered the viewport.");
        var box = reader.Layout!.BoxFor(part);
        var vector = box.LinkGlyphs.Single(glyph => glyph.Icon.Image == svgIcon.Image);
        Check(
            Math.Abs(initialHeight - reader.Layout.Height) < .1
            && vector.SlotBounds == firstVector.SlotBounds
            && resolved is [bitmapPath, bitmapPath, svgPath]
            && loaded.Select(request => request.Address).SequenceEqual(resolved)
            && loaded.All(request => request.ResolvedUri == new Uri(viewer.DocumentUri!, request.Address)),
            "Loading an icon changed the layout or bypassed document image resolution.");

        using var pixels = RenderLinkSample(reader, _ => null, linkIconBitmap: (image, _) => reader.LoadedLinkIcon(image));
        var x = (int)(box.Origin.X + vector.Bounds.Left + vector.Bounds.Width / 2);
        var centerY = (int)(box.Origin.Y + vector.Bounds.Top + vector.Bounds.Height / 2);
        var topY = (int)Math.Ceiling(box.Origin.Y + vector.Bounds.Top + 1);
        Check(
            pixels.GetPixelColors(x, centerY, 1, 1).Single() == Microsoft.UI.Colors.Lime
            && pixels.GetPixelColors(x, topY, 1, 1).Single().A == 0
            && reader.ContextMenuAt(new(x, centerY))!.Items.Any(item => AutomationProperties.GetAutomationId(item) == "CanvasOpenLink"),
            "The SVG did not preserve its colors, aspect ratio, or link hit target.");

        viewer.Configuration!.LinkStyle = new() { HoverForeground = Microsoft.UI.Colors.Magenta };
        using var hovered = RenderLinkSample(
            reader, _ => null, linkIconBitmap: (image, _) => reader.LoadedLinkIcon(image), hover: new(part, target));
        Check(
            hovered.GetPixelColors(x, centerY, 1, 1).Single() == Microsoft.UI.Colors.Lime, "The hover foreground tinted the SVG artwork.");

        static uint BitmapSide(CanvasBitmap image)
        {
            return Math.Max(image.SizeInPixels.Width, image.SizeInPixels.Height);
        }
    }

    private async Task ViewerCancelsOffscreenLinkIconLoads()
    {
        const string owned = "link-art:owned.svg";
        const string second = "link-art:second.png";
        const string denied = "link-art:denied.svg";
        var owner = Guid.NewGuid();
        var pending = new TaskCompletionSource<Stream?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var checks = new List<string>();
        var requests = new List<string>();
        var attempts = new Dictionary<string, CancellationToken>();
        var canceled = new List<string>();
        var options = new MarkdownConfiguration
        {
            LinkIcons = new Dictionary<string, MarkdownLinkIcon>
            {
                ["owned:"] = MarkdownLinkIcon.FromImage(owned),
                ["second:"] = MarkdownLinkIcon.FromImage(second),
                ["denied:"] = MarkdownLinkIcon.FromImage(denied),
            },
            ResourceTransfer = new MarkdownResourceTransfer(
                new[] { "link-art:" }, (id, address) =>
                {
                    checks.Add(address);
                    return id == owner && address is owned or second;
                }),
            OpenImageAsync = async (request, cancellation) =>
            {
                requests.Add(request.Address);
                attempts.Add(request.Address, cancellation);
                using var registered = cancellation.Register(() =>
                {
                    canceled.Add(request.Address);
                    if (request.Address == owned)
                    {
                        throw new InvalidOperationException("Host cancellation failed.");
                    }
                });
                return await pending.Task;
            },
        };
        var viewer = new MarkdownViewer
        {
            Configuration = options,
            ResourceOwnerId = owner,
            Width = 380,
            Height = 160,
            Text = "[Owned](owned:1) [Second](second:1) [Denied](denied:1)\n\n" + string.Join("\n\n", Enumerable.Repeat("Content", 300)),
        };
        this._window.Content = viewer;
        try
        {
            var reader = await WaitForReader(viewer);
            await WaitFor(() => attempts.Count == 2 && checks.Contains(denied), () => "Visible slots did not check image ownership.");
            Check(requests.Count == 2 && !requests.Contains(denied), "A denied link image reached the host image provider.");

            reader.Reveal(reader.Session.Document.Parts[^1].Start, alignToTop: false);
            await WaitFor(
                () => attempts.Values.All(token => token.IsCancellationRequested) && reader.ScrollOffset > viewer.Height,
                () => "A host cancellation error stopped the scroll or left an evicted icon loading.");
            Check(
                canceled.Count == 2 && viewer.Diagnostics.Any(diagnostic => diagnostic.Operation == "CancelImageLoad"),
                "A failed host cancellation was not isolated and reported.");
        }
        finally
        {
            pending.TrySetResult(null);
        }
    }

    private async Task ViewerLoadsLinkIconsOnlyInParentViewport()
    {
        const double spacerHeight = 400;
        var pending = new TaskCompletionSource<Stream?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var requests = new List<CancellationToken>();
        var viewer = new MarkdownViewer
        {
            Text = "[Document](item:one)",
            Configuration = new MarkdownConfiguration
            {
                LinkIcons = new Dictionary<string, MarkdownLinkIcon> { ["item:"] = MarkdownLinkIcon.FromImage("link-art:one.svg") },
                OpenImageAsync = (_, cancellation) =>
                {
                    requests.Add(cancellation);
                    return pending.Task;
                },
            },
        };
        var page = new ScrollViewer
        {
            Width = 380,
            Height = 190,
            Content = new StackPanel
            {
                Children = { new Border { Height = spacerHeight }, viewer, new Border { Height = spacerHeight } }
            },
        };
        this._window.Content = page;
        try
        {
            var reader = await WaitForReader(viewer);
            await WaitFor(
                () => ViewerScroll(viewer).VerticalScrollMode == ScrollMode.Disabled && page.ScrollableHeight > spacerHeight,
                () => "The page did not take over scrolling for the unbounded viewer.");
            await Task.Delay(100);
            Check(requests.Count == 0, "The viewer requested an icon before the page scrolled it into view.");

            page.ChangeView(null, spacerHeight, null, true);
            await WaitFor(() => requests.Count == 1, () => "The visible link did not request its icon.");
            Check(
                reader.ScrollOffset == 0 && !requests[0].IsCancellationRequested, "The icon must load without changing the viewer offset.");

            page.ChangeView(null, 0, null, true);
            await WaitFor(() => requests[0].IsCancellationRequested, () => "Scrolling the viewer out of the page did not cancel its icon.");

            page.ChangeView(null, spacerHeight, null, true);
            await WaitFor(
                () => requests.Count == 2 && !requests[1].IsCancellationRequested,
                () => "Returning to the link did not start a fresh icon request.");
        }
        finally
        {
            pending.TrySetResult(null);
        }
    }

    private async Task ViewerReauthorizesLinkIconSvg()
    {
        const string address = "link-art:wide.svg";
        const string svg = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 1000 10'><rect width='1000' height='10'/></svg>";
        var icon = MarkdownLinkIcon.FromImage(address);
        var owner = Guid.NewGuid();
        var isOwned = true;
        var checks = 0;
        var opens = 0;
        var configuration = new MarkdownConfiguration
        {
            LinkIcons = new Dictionary<string, MarkdownLinkIcon> { ["link:"] = icon },
            ResourceTransfer = new MarkdownResourceTransfer(
                new[] { "link-art:" }, (id, candidate) =>
                {
                    checks++;
                    return isOwned && owner == id && candidate == address;
                }),
            OpenImageAsync = (_, _) =>
            {
                opens++;
                return Task.FromResult<Stream?>(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(svg)));
            },
        };
        var viewer = new MarkdownViewer
        {
            ResourceOwnerId = owner,
            Configuration = configuration,
            Text = "[Wide](link:1)",
            Width = 380,
            Height = 160,
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        await WaitFor(() => reader.LoadedLinkIcon(icon.Image!) is not null, () => "The owned SVG did not render.");
        var artwork = reader.LoadedLinkIcon(icon.Image!)!.Value;
        var bounds = reader.Layout!.Boxes[0].LinkGlyphs.Single().Bounds;
        var pixels = Math.Ceiling(bounds.Width * reader.XamlRoot.RasterizationScale);
        Check(
            artwork.Intrinsic == new Size(1000, 10) && artwork.Bitmap.SizeInPixels.Width <= pixels + 1,
            "A wide SVG expanded beyond the icon slot's raster size.");

        var priorChecks = checks;
        var replacement = new DeferredSvgRenderer();
        try
        {
            isOwned = false;
            configuration.SvgRenderer = replacement;
            await WaitFor(
                () => checks > priorChecks && reader.LoadedLinkIcon(icon.Image!) is null,
                () => "Rerasterization did not recheck ownership and remove the denied artwork.");
            Check(replacement.Calls.Count == 0 && opens == 1, "A renderer received cached private SVG bytes after ownership was revoked.");
        }
        finally
        {
            replacement.Reply.TrySetResult(new(new(1000, 10), new(1, 1), [0, 0, 0, 255]));
        }
    }

    private async Task ViewerKeepsThumbnailAfterFailedUpgrade()
    {
        var icon = MarkdownLinkIcon.FromImage("link-art:thumbnail.png");
        var opens = 0;
        var available = true;
        var viewer = new MarkdownViewer
        {
            Text = "[One](item:1) and [Two](item:2)",
            FontSize = 16,
            Width = 380,
            Height = 160,
            Configuration = new MarkdownConfiguration
            {
                LinkIcons = new Dictionary<string, MarkdownLinkIcon> { ["item:"] = icon },
                OpenImageAsync = (_, _) =>
                {
                    opens++;
                    return Task.FromResult(
                        available ? typeof(App).Assembly.GetManifestResourceStream("MarkdownToolkit.Helpers.png") : null);
                },
            },
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        await WaitFor(() => reader.LoadedLinkIcon(icon.Image!) is not null, () => "The original thumbnail did not load.");
        var original = reader.LoadedLinkIcon(icon.Image!)!.Value.Bitmap;
        var originalWidth = original.SizeInPixels.Width;

        available = false;
        viewer.FontSize = 32;
        await WaitFor(() => opens >= 2, () => "The larger slot did not request a thumbnail upgrade.");
        await Task.Delay(150);
        Check(
            opens == 2 && ReferenceEquals(reader.LoadedLinkIcon(icon.Image!)?.Bitmap, original),
            "A failed upgrade erased the working thumbnail or retried at every draw.");

        available = true;
        viewer.RefreshRendering();
        await WaitFor(
            () => opens == 3
                  && reader.LoadedLinkIcon(icon.Image!) is { Bitmap: var upgraded }
                  && upgraded.SizeInPixels.Width > originalWidth, () => "Refreshing did not retry the failed thumbnail upgrade.");
    }

    private async Task ViewerStopsSupersededLinkIconRequests()
    {
        var icon = MarkdownLinkIcon.FromImage("ms-appx:///Assets/StoreLogo.png");
        var resolved = 0;
        var opened = 0;
        var configuration = new MarkdownConfiguration();
        configuration.LinkIcons = new Dictionary<string, MarkdownLinkIcon> { ["item:"] = icon };
        configuration.ResolveResource = request =>
        {
            if (request.Kind == MarkdownResourceKind.Image)
            {
                resolved++;
                configuration.LinkIcons = new Dictionary<string, MarkdownLinkIcon>();
            }

            return request.ResolvedUri;
        };
        configuration.OpenImageAsync = (_, _) =>
        {
            opened++;
            return Task.FromResult<Stream?>(null);
        };
        var viewer = new MarkdownViewer
        {
            Text = "[Superseded](item:1)", Configuration = configuration, Width = 380, Height = 160,
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        await WaitFor(
            () => resolved > 0 && reader.Layout?.Boxes[0].LinkGlyphs.Length == 0, () => "The resolver did not remove the icon rule.");
        Check(
            opened == 0 && reader.LoadedLinkIcon(icon.Image!) is null,
            "The resolver caused a removed link icon to reach the image provider.");

        var file = new Uri(Path.Combine(AppContext.BaseDirectory, "Assets", "StoreLogo.png"));
        var request = new MarkdownImageRequest(new(file.AbsoluteUri, ""), file.AbsoluteUri, file, file);
        using var present = await MarkdownMedia.OpenImageDataAsync(request, null, CancellationToken.None);
        Check(present is not null, "The fallback fixture was unavailable.");

        var stillNeeded = true;
        using var skipped = (await MarkdownMedia.OpenAuthorizedImageDataAsync(
            request, (_, _) =>
            {
                stillNeeded = false;
                return Task.FromResult<Stream?>(null);
            }, CancellationToken.None, stillNeeded: () => ValueTask.FromResult(stillNeeded))).Stream;
        Check(!stillNeeded && skipped is null, "A superseded icon request continued into the built-in URI fallback.");
    }

    private async Task ViewerKeepsIconResponseThroughRefresh()
    {
        var icon = MarkdownLinkIcon.FromImage("link-art:refresh.png");
        var opens = 0;
        var configuration = new MarkdownConfiguration { LinkIcons = new Dictionary<string, MarkdownLinkIcon> { ["item:"] = icon }, };
        var viewer = new MarkdownViewer
        {
            Text = "[Refresh](item:1)", Configuration = configuration, Width = 370, Height = 145,
        };
        configuration.OpenImageAsync = (_, _) =>
        {
            opens++;
            viewer.RefreshRendering();
            return Task.FromResult(typeof(App).Assembly.GetManifestResourceStream("MarkdownToolkit.Helpers.png"));
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        await WaitFor(
            () => reader.LoadedLinkIcon(icon.Image!) is not null, () => "Refreshing in the provider discarded a needed icon response.");
        Check(opens == 1, "Refreshing in the provider reopened the same icon.");
    }

    private async Task EditorKeepsIconDuringReentrantEviction()
    {
        const string survivor = "[Survivor](stay:1)";
        var stay = MarkdownLinkIcon.FromImage("link-art:stay.png");
        var drop = MarkdownLinkIcon.FromImage("link-art:drop.png");
        var dropped = new TaskCompletionSource<Stream?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var surviving = new TaskCompletionSource<Stream?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var requests = new List<string>();
        CancellationToken? survivorToken = null;
        var editor = new MarkdownEditor { Text = "[Drop](drop:1) and " + survivor, Width = 380, Height = 160 };
        editor.Configuration = new MarkdownConfiguration
        {
            LinkIcons = new Dictionary<string, MarkdownLinkIcon> { ["drop:"] = drop, ["stay:"] = stay },
            OpenImageAsync = async (request, token) =>
            {
                requests.Add(request.Address);
                if (request.Address == drop.Image!.Url)
                {
                    using var registered = token.Register(() => editor.Text = survivor);
                    return await dropped.Task;
                }

                survivorToken = token;
                return await surviving.Task;
            },
        };
        this._window.Content = editor;

        try
        {
            await WaitFor(() => requests.Count == 2 && survivorToken.HasValue, () => "Both pending icons did not start loading.");
            editor.Text = "Remove both";
            await WaitFor(
                () => editor.Text == survivor && editor.Layout?.Boxes[0].LinkGlyphs is [var glyph] && glyph.Icon.Image == stay.Image,
                () => "Cancellation did not arrange the newest document.");
            Check(
                requests.Count == 2 && survivorToken is { IsCancellationRequested: false },
                "An obsolete eviction canceled the surviving icon.");

            surviving.SetResult(typeof(App).Assembly.GetManifestResourceStream("MarkdownToolkit.Helpers.png"));
            await WaitFor(() => editor.LoadedLinkIcon(stay.Image!) is not null, () => "The retained request did not publish its icon.");
        }
        finally
        {
            dropped.TrySetResult(null);
            surviving.TrySetResult(null);
        }
    }

    private async Task EditorKeepsLinkIconLoadsAcrossEdits()
    {
        const string shared = "icons:ready.png";
        const string held = "icons:pending.png";
        const string links = "[Ready](ready:1) and [Pending](pending:1)\n\n";
        var readyIcon = MarkdownLinkIcon.FromImage(shared);
        var pending = new TaskCompletionSource<Stream?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var opened = new List<string>();
        CancellationToken? pendingToken = null;
        var editor = new MarkdownEditor { Text = links + "First", Width = 390, Height = 185 };
        editor.Configuration = new MarkdownConfiguration
        {
            LinkIcons = new Dictionary<string, MarkdownLinkIcon>
            {
                ["ready:"] = readyIcon, ["pending:"] = MarkdownLinkIcon.FromImage(held),
            },
            OpenImageAsync = async (request, token) =>
            {
                opened.Add(request.Address);
                if (request.Address == shared)
                {
                    return typeof(App).Assembly.GetManifestResourceStream("MarkdownToolkit.Helpers.png");
                }

                Check(request.Address == held, "An unrelated image opened during the edit.");
                pendingToken = token;
                using var registered = token.Register(() => editor.Text = "Newest");
                return await pending.Task;
            },
        };
        this._window.Content = editor;
        try
        {
            await WaitFor(
                () => editor.LoadedLinkIcon(readyIcon.Image!) is not null && pendingToken.HasValue,
                () => "The editor did not start both visible image requests.");
            var ready = editor.LoadedLinkIcon(readyIcon.Image!)!.Value.Bitmap;
            editor.Text = links + "Changed";
            await WaitFor(
                () => editor.Layout?.Boxes.LastOrDefault()?.Part.Text == "Changed", () => "The editor did not arrange the edited text.");
            Check(
                opened.Count == 2
                && pendingToken is { IsCancellationRequested: false }
                && ReferenceEquals(editor.LoadedLinkIcon(readyIcon.Image!)?.Bitmap, ready),
                "Editing unrelated text restarted or discarded an image request.");

            editor.Text = "Intermediate";
            await WaitFor(
                () => editor.Layout?.Boxes.FirstOrDefault()?.Part.Text == "Newest", () => "Cancellation lost the newer editor revision.");
            Check(
                editor.Text == "Newest" && editor.Document?.Text == "Newest" && editor.Session.Document.Snapshot == editor.Document,
                "The newer editor revision did not reach all document surfaces.");
        }
        finally
        {
            pending.TrySetResult(null);
        }
    }

    private async Task EditorCancelsLinkIconLoadWithoutViewport(bool sourceFallback)
    {
        const double openHeight = 160;
        var icon = MarkdownLinkIcon.FromImage("link-art:recovery.png");
        var pending = new TaskCompletionSource<Stream?>(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken? pendingToken = null;
        var opens = 0;
        var editor = new MarkdownEditor { Text = "[Icon](item:1)", Width = 380, Height = openHeight };
        editor.Configuration = new MarkdownConfiguration
        {
            LinkIcons = new Dictionary<string, MarkdownLinkIcon> { ["item:"] = icon },
            OpenImageAsync = (_, token) =>
            {
                if (++opens == 1)
                {
                    pendingToken = token;
                    return pending.Task;
                }

                return Task.FromResult(typeof(App).Assembly.GetManifestResourceStream("MarkdownToolkit.Helpers.png"));
            },
        };
        this._window.Content = editor;

        try
        {
            await WaitFor(() => pendingToken.HasValue, () => "The initial icon request did not start.");
            if (sourceFallback)
            {
                editor.Recovery.Probe = (operation, _) =>
                {
                    if (operation == "LayoutDocument")
                    {
                        throw new InvalidOperationException();
                    }
                };
                editor.RefreshRendering();
                await WaitFor(() => editor.UsingSourceSurface, () => "The editor did not enter source recovery.");
            }
            else
            {
                editor.Height = 0;
                await WaitFor(() => editor.ViewportElement.ActualHeight < 1, () => "The editor remains drawable at zero height.");
                Check(editor.IsLoaded, "Setting the height unloaded the editor.");
            }

            await WaitFor(
                () => pendingToken is { IsCancellationRequested: true },
                () => "Losing the drawable viewport did not cancel the icon request.");

            var stream = new TrackedIconStream();
            pending.SetResult(stream);
            await WaitFor(() => stream.Released, () => "The editor retained the late image stream.");
            Check(opens == 1 && editor.LoadedLinkIcon(icon.Image!) is null, "An icon loaded without a drawable viewport.");

            if (sourceFallback)
            {
                editor.Recovery.Probe = null;
                editor.RefreshRendering();
            }
            else
            {
                editor.Height = openHeight;
            }

            await WaitFor(
                () => !editor.UsingSourceSurface && editor.LoadedLinkIcon(icon.Image!) is not null,
                () => "The icon did not reload after restoring the viewport.");
            Check(opens == 2, "Restoring the viewport opened an unexpected number of icon requests.");
        }
        finally
        {
            editor.Recovery.Probe = null;
            pending.TrySetResult(null);
        }
    }

    private async Task ViewerLinkIconsFollowViewport()
    {
        var resolveCalls = 0;
        var options = new MarkdownConfiguration
        {
            ResolveResource = request =>
            {
                resolveCalls++;
                return request.ResolvedUri;
            },
        };
        var rows = Enumerable.Range(0, 360).Select(i => $"| [Item {i:D3}](item:{i}) | Ready |");
        var viewer = new MarkdownViewer
        {
            Text = "| Item | State |\n| --- | --- |\n" + string.Join('\n', rows), Configuration = options, Width = 380, Height = 190,
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        var first = reader.Session.Document.Parts.Single(part => part.Text == "Item 000");
        var last = reader.Session.Document.Parts.Single(part => part.Text == "Item 359");
        var plainFirst = reader.Layout!.CellBounds(first);
        var plainLast = reader.Layout.CellBounds(last);
        var rules = new Dictionary<string, MarkdownLinkIcon> { ["item:"] = new("\uE8A7") };
        options.LinkIcons = rules;
        rules.Clear();
        await WaitFor(
            () => reader.Layout?.BoxFor(first).LinkGlyphs.Length == 1, () => "The visible table link did not match the saved rules.");
        Check(
            reader.Layout!.CellBounds(first) == plainFirst
            && reader.Layout.CellBounds(last) == plainLast
            && reader.Layout.BoxFor(last).LinkGlyphs.Length == 0
            && resolveCalls == 0, "An off-screen row was decorated or link icon rules changed the table geometry.");

        reader.Reveal(last.Start);
        await WaitFor(
            () => reader.Layout?.BoxFor(last).LinkGlyphs.Length == 1, () => "Scrolling did not decorate the newly realized link.");
        Check(
            reader.Layout!.BoxFor(first).LinkGlyphs.Length == 0 && resolveCalls == 0,
            "Link decoration reached an off-screen row or the URI resolver.");

        viewer.Text = "| Item |\n| --- |\n| [A tight link label](item:1) |";
        await WaitForReader(viewer);
        var cell = reader.Session.Document.Parts.Single(part => part.Text == "A tight link label");
        var wide = reader.Layout!.BoxFor(cell);
        Check(wide.LinkGlyphs.Length == 1, "The table link did not get an icon at a wide width.");
        var fontSize = wide.Layout.GetFontSize(0);
        var plainWidth = wide.Layout.LayoutBounds.Width - fontSize;
        var padding = reader.Layout.Metrics.CellPadding;
        viewer.Width = Math.Ceiling(plainWidth + padding.Left + padding.Right + viewer.Padding.Left + viewer.Padding.Right) + 1;
        await WaitFor(
            () => reader.Layout?.BoxFor(cell) is { } narrow && narrow.Layout.RequestedSize.Width < plainWidth + fontSize / 2,
            () => "The table cell did not reach a width that would wrap with an icon.");
        var tight = reader.Layout!.BoxFor(cell);
        Check(tight.LinkGlyphs.Length == 0 && tight.Layout.GetLineMetrics().Length == 1, "A table icon changed the cell's line wrapping.");
    }

    private async Task ViewerSelectsLinkIcons()
    {
        var owner = Guid.NewGuid();
        var calls = new List<(MarkdownResourceRequest Request, string Label)>();
        var resolved = new List<string>();
        var chosen = new MarkdownLinkIcon("\uE7E7") { Placement = MarkdownLinkIconPlacement.AfterLabel };
        var fallback = new MarkdownLinkIcon("\uE713");
        var laterPattern = new MarkdownLinkIcon("\uE946");
        var options = new MarkdownConfiguration
        {
            ResolveResource = request =>
            {
                resolved.Add(request.Address);
                return request.ResolvedUri;
            },
            ResourceTransfer
                = new MarkdownResourceTransfer(new[] { "local-person:" }, (id, address) => id == owner && address == "local-person:owned"),
            LinkIconPatterns = (MarkdownLinkIconPattern[])
            [
                MarkdownLinkIconPattern.FromCallback("person/*", Select),
                new("person/fallback", laterPattern),
                MarkdownLinkIconPattern.FromCallback("local-person:*", Select),
                MarkdownLinkIconPattern.FromCallback(@"item/*\?view=?", Select),
                new(@"literal:\*", laterPattern),
            ],
            LinkIcons = new Dictionary<string, MarkdownLinkIcon> { ["person/"] = fallback, ["https:"] = fallback },
        };
        var rows = Enumerable.Range(0, 360).Select(i => $"| [Person {i:D3}](person/row-{i:D3}) |");
        var viewer = new MarkdownViewer
        {
            Configuration = options,
            DocumentUri = new("https://example.test/guide/"),
            ResourceOwnerId = owner,
            Width = 400,
            Height = 270,
            Text = """
                   [**Alice**](person/alice)

                   [Fallback](person/fallback)

                   [Hidden](person/hidden)

                   [Error](person/error)

                   [Website](https://example.test/)

                   [Owned](local-person:owned)

                   [Blocked](local-person:blocked)

                   [Query](item/settings?view=1)

                   [No query](item/settingsxview=1)

                   [Literal](literal:*)

                   [No literal](literal:x)
                   """
                   + "\n\n| People |\n| --- |\n"
                   + string.Join('\n', rows),
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);

        Check(
            Icon("Alice") == chosen
            && Icon("Fallback") == laterPattern
            && Icon("Hidden") is null
            && Icon("Error") == fallback
            && Icon("Website") == fallback
            && Icon("Owned") == chosen
            && Icon("Blocked") is null
            && Icon("Query") == chosen
            && Icon("No query") is null
            && Icon("Literal") == laterPattern
            && Icon("No literal") is null,
            "The selector did not preserve pattern fallbacks, explicit suppression, or private resource ownership.");
        var alice = calls.Single(call => call.Request.Address == "person/alice");
        var owned = calls.Single(call => call.Request.Address == "local-person:owned");
        Check(
            alice.Label == "Alice"
            && alice.Request.Kind == MarkdownResourceKind.Link
            && alice.Request.DocumentUri == viewer.DocumentUri
            && alice.Request.ResolvedUri == new Uri("https://example.test/guide/person/alice")
            && owned.Request.ResolvedUri is null
            && owned.Request.ResourceOwnerId == owner, "The selector received an incorrect request or rendered label.");
        Check(
            resolved.All(address => address.StartsWith("person/", StringComparison.Ordinal) || address == "item/settings?view=1")
            && calls.All(call => call.Request.Address is not ("local-person:blocked" or "person/row-359"))
            && Icon("Person 359") is null
            && viewer.Diagnostics.Any(d => d.Operation == "SelectLinkIcon"),
            "The layout resolved an unrelated or off-screen link, or lost the host failure diagnostic.");

        var previousWidth = Box("Alice").Layout.RequestedSize.Width;
        viewer.Width = 350;
        await WaitFor(
            () => reader.Layout is not null && Box("Alice").Layout.RequestedSize.Width < previousWidth - 10,
            () => "The viewer did not remeasure at its new width.");
        Check(calls.Count(call => call.Request.Address == "person/alice") == 1, "Remeasuring invoked the selector twice for one link.");

        chosen = new("\uE8A7");
        viewer.RefreshRendering();
        await WaitFor(
            () => reader.Layout is not null && Icon("Alice") == chosen, () => "Refreshing did not pick up the host's changed icon.");
        reader.Reveal(Box("Person 359").Part.Start);
        await WaitFor(
            () => reader.Layout is not null && Icon("Person 359") == chosen,
            () => "Scrolling did not invoke the selector for the newly realized link.");

        MarkdownLinkIcon? Select(MarkdownResourceRequest request, string label)
        {
            calls.Add((request, label));
            return request.Address switch
            {
                "person/fallback" => null,
                "person/hidden" => default(MarkdownLinkIcon),
                "person/error" => throw new InvalidOperationException(),
                _ => chosen,
            };
        }

        MarkdownCanvasLayout.Box Box(string text)
        {
            return reader.Layout!.Boxes.Single(box => box.Part.Text == text);
        }

        MarkdownLinkIcon? Icon(string text)
        {
            return Box(text).LinkGlyphs is [var glyph] ? glyph.Icon : null;
        }
    }

    private async Task ViewerSelectsIconsWithinLongParagraph()
    {
        var addresses = new List<string>();
        var resolutions = 0;
        var links = Enumerable.Range(0, 360).Select(i => $"[Track {i:D3}](item:{i})");
        var viewer = new MarkdownViewer
        {
            Text = "Start <a href=\"item:empty\"></a> [ ](item:blank)  \n" + string.Join("  \n", links),
            Width = 380,
            Height = 190,
            Configuration = new MarkdownConfiguration
            {
                ResolveResource = request =>
                {
                    resolutions++;
                    return request.ResolvedUri;
                },
                LinkIconPatterns = (MarkdownLinkIconPattern[])
                [
                    MarkdownLinkIconPattern.FromCallback(
                        "item:*", (request, _) =>
                        {
                            addresses.Add(request.Address);
                            return int.TryParse(request.Address.AsSpan("item:".Length), out var index)
                                ? new MarkdownLinkIcon(((char)(0xE700 + index)).ToString())
                                : null;
                        }),
                ],
            },
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        var part = reader.Session.Document.Parts.Single();
        var last = part.Markup.Single(link => link.Address == "item:359");
        var firstHeight = reader.Layout!.Height;
        Check(
            addresses.Contains("item:0")
            && !addresses.Contains("item:359")
            && addresses.Count < 60
            && addresses.Count == resolutions
            && addresses.All(address => address is not ("item:empty" or "item:blank")),
            "The initially realized lines evaluated an empty or distant link.");

        reader.Reveal(part.Start + last.Start, alignToTop: false);
        await WaitFor(
            () => reader.Layout?.BoxFor(part).LinkGlyphs.Any(glyph => glyph.Start == last.Start) == true,
            () => "The distant link in the same paragraph did not get its icon on reveal.");
        var layout = reader.Layout!;
        Check(
            Math.Abs(layout.Height - firstHeight) < .1
            && layout.RealizedLinkIconLayoutCount == layout.BoxFor(part).LinkGlyphs.Length
            && layout.RealizedLinkIconLayoutCount < addresses.Count,
            "Scrolling changed the paragraph geometry or retained offscreen native glyph layouts.");

        reader.Reveal(part.Start, alignToTop: true);
        await WaitFor(
            () => reader.Layout?.BoxFor(part).LinkGlyphs.Any(glyph => glyph.Icon.Glyph == "\uE700") == true,
            () => "The first link did not regain its icon on reveal.");
        Check(addresses.Count(address => address == "item:0") == 1, "Revisiting a link invoked its selector again.");

        addresses.Clear();
        viewer.Width = 210;
        viewer.Text = string.Join(' ', links);
        await WaitForReader(viewer);
        var wrapped = reader.Session.Document.Parts.Single();
        var distant = wrapped.Markup.Single(link => link.Address == "item:359");
        Check(
            reader.Layout!.BoxFor(wrapped).LinkGlyphs.Length > 0 && !addresses.Contains("item:359"),
            "Natural wrapping suppressed the visible icons or realized a distant link.");

        reader.Reveal(wrapped.Start + distant.Start, alignToTop: false);
        await WaitFor(
            () => reader.ScrollOffset > 0 && reader.Layout?.BoxFor(wrapped).LinkGlyphs.Any(glyph => glyph.Start == distant.Start) == true,
            () => "Revealing the last naturally wrapped link did not scroll to its icon.");

        viewer.Width = 175;
        viewer.FontSize = 24;
        viewer.Text = string.Join(' ', Enumerable.Range(0, 1000).Select(i => $"[i](item:{i})"));
        await WaitForReader(viewer);
        var dense = reader.Session.Document.Parts.Single();
        var target = dense.Markup.Single(link => link.Address == "item:500");
        reader.Reveal(dense.Start + target.Start, alignToTop: true);
        await WaitFor(IsTargetVisible, () => "The dense paragraph lost the requested link icon during reflow.");
        await Task.Delay(150);
        Check(IsTargetVisible(), "Reflow moved the requested icon back out of the viewport.");

        bool IsTargetVisible()
        {
            if (reader.Layout?.BoxFor(dense) is not { } box)
            {
                return false;
            }

            var scrollTop = reader.ScrollOffset;
            return scrollTop > viewer.Height
                   && box.LinkGlyphs.Any(glyph =>
                       glyph.Start == target.Start
                       && box.Origin.Y + glyph.Bounds.Bottom > scrollTop
                       && box.Origin.Y + glyph.Bounds.Top < scrollTop + reader.ActualHeight);
        }
    }

    private async Task ViewerLinkSelectorInvalidation()
    {
        const string source = "[First](item:first)\n\n[Second](item:second)";
        var icon = new MarkdownLinkIcon("\uE8A7");
        var options = new MarkdownConfiguration();
        var viewer = new MarkdownViewer { Text = source, Configuration = options, Width = 400, Height = 200 };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        var calls = new List<string>();
        options.LinkIconPatterns = (MarkdownLinkIconPattern[])
        [
            MarkdownLinkIconPattern.FromCallback(
                "item:*", (request, _) =>
                {
                    calls.Add(request.Address);
                    viewer.Text = "Replacement";
                    return icon;
                }),
        ];
        await WaitFor(
            () => reader.Layout?.Boxes.SingleOrDefault(box => box.Part.Text == "Replacement") is not null,
            () => "Changing the document from a selector did not render the replacement.");
        Check(calls is ["item:first"], "The replaced document's second link still ran its selector.");

        options.LinkIconPatterns = Array.Empty<MarkdownLinkIconPattern>();
        viewer.Text = source;
        await WaitForReader(viewer);
        calls.Clear();
        options.ResolveResource = request =>
        {
            calls.Add(request.Address);
            options.LinkIconPatterns = Array.Empty<MarkdownLinkIconPattern>();
            return request.ResolvedUri;
        };
        options.LinkIconPatterns = (MarkdownLinkIconPattern[])
        [
            MarkdownLinkIconPattern.FromCallback(
                "item:*", (_, _) =>
                {
                    calls.Add("removed selector");
                    return icon;
                }),
        ];
        await WaitFor(
            () => calls.Count > 0 && reader.Layout?.Boxes.Count == 2, () => "The viewer did not render again after removing the selector.");
        Check(
            calls is ["item:first"]
            && reader.Layout!.Boxes.All(box => box.LinkGlyphs.Length == 0)
            && viewer.Diagnostics.All(issue => issue.Stage is not (MarkdownFailureStage.Layout or MarkdownFailureStage.Rendering)),
            "An invalidated selector ran or moved the viewer into layout recovery.");
    }

    private async Task ViewerLinkRulesPreserveSizingAndReveal()
    {
        var options = new MarkdownConfiguration();
        var viewer = new MarkdownViewer
        {
            Text = string.Join("\n\n", Enumerable.Repeat("Short text", 70)) + "\n\n## Finish",
            Height = 180,
            HorizontalAlignment = HorizontalAlignment.Left,
            Configuration = options,
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        var plainWidth = reader.ViewerContentSize.Width;
        options.LinkIcons = new Dictionary<string, MarkdownLinkIcon> { ["item:"] = new("\uE8A7") };
        await WaitForReader(viewer);
        Check(Math.Abs(reader.ViewerContentSize.Width - plainWidth) < .1, "An unmatched link rule changed the viewer's intrinsic width.");

        viewer.ViewportRenderingThreshold = 1;
        await WaitForReader(viewer);
        viewer.RefreshRendering();
        Check(viewer.ScrollToHeading(viewer.Document.Outline.Single()), "The viewer rejected a heading reveal after refreshing.");
        await WaitFor(() => reader.ScrollOffset > viewer.Height, () => "Refreshing swallowed the pending heading reveal.");

        const string longest = "[Longest example label](item:tail)";
        var widthViewer = new MarkdownViewer
        {
            Text = string.Join("\n\n", Enumerable.Repeat("Short text", 70)) + "\n\n" + longest,
            Height = 180,
            HorizontalAlignment = HorizontalAlignment.Left,
            Configuration = options,
        };
        this._window.Content = widthViewer;
        var widthReader = await WaitForReader(widthViewer);
        var widthBefore = widthReader.ViewerContentSize.Width;
        var last = widthReader.Session.Document.Parts[^1];
        Check(widthReader.Layout!.BoxFor(last).LinkGlyphs.Length == 0, "Intrinsic measurement realized the distant link icon early.");
        widthReader.Reveal(last.Start, alignToTop: false);
        await WaitFor(
            () => widthReader.ViewerContentSize.Width > widthBefore + 5, () => "The realized link icon did not grow the intrinsic width.");
        var widthAfter = widthReader.ViewerContentSize.Width;
        widthViewer.Text = longest;
        await WaitForReader(widthViewer);
        Check(
            Math.Abs(widthReader.ViewerContentSize.Width - widthAfter) < 1,
            "The same icon needed a different intrinsic width when initially visible.");
    }

    // INPUT with its keyboard union member on the x64 and ARM64 test hosts.
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    private struct TestKeyboardInput
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(8)] public ushort VirtualKey;
        [FieldOffset(12)] public uint Flags;
    }

    private sealed class TrackedIconStream : MemoryStream
    {
        internal bool Released { get; private set; }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                this.Released = true;
            }

            base.Dispose(disposing);
        }
    }
}
