// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.Graphics.Canvas;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private static async Task SkiaBadgeLabels()
    {
        var markdown = typeof(MarkdownConfiguration).Assembly;
        Check(
            typeof(IMarkdownSvgRenderer).Assembly == markdown
            && typeof(MarkdownSvgRenderOptions).Assembly == markdown
            && typeof(MarkdownSvgRaster).Assembly == markdown, "Host SVG contracts must ship in the Markdown assembly.");
        Check(
            typeof(SkiaSvgRenderer).Assembly.GetName().Name == "JPSoftworks.DesktopToolkit.Controls.Markdown.Skia",
            "The Skia implementation must ship in the optional Markdown.Skia assembly.");

        const string svg = "<svg xmlns='http://www.w3.org/2000/svg' width='160' height='28'><rect width='160' height='28' fill='#555'/>"
                           + "<g font-family='Verdana' font-size='100' fill='#fff' text-anchor='middle'>"
                           + "<text transform='scale(.1)' x='410' y='175' textLength='590'>LABEL</text>"
                           + "<text transform='scale(.1)' x='1160' y='175' textLength='530' font-weight='bold'>\u2605\u2605\U0001F49A</text></g></svg>";
        using var bytes = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(svg));
        using var badge = (await new SkiaSvgRenderer().RenderAsync(bytes, new())).ToCanvasBitmap(CanvasDevice.GetSharedDevice());
        bool Light(Windows.UI.Color color) => color.R > 180 && color.G > 180 && color.B > 180;
        var labelInk = badge.GetPixelColors(12, 7, 58, 13).Count(Light);
        var starInk = badge.GetPixelColors(88, 7, 31, 15).Count(Light);
        var heartInk = badge.GetPixelColors(119, 5, 29, 18).Count(c => c.G > c.R + 25 && c.G > c.B + 10);
        var gapInk = badge.GetPixelColors(72, 0, 12, 28).Count(Light);
        Check(
            labelInk > 20 && starInk > 8 && heartInk > 0 && gapInk == 0,
            $"Badge pixel counts: label {labelInk}, stars {starInk}, green heart {heartInk}, gap {gapInk}.");
    }
}
