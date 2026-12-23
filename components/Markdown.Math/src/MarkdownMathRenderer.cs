// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using CSharpMath.Atom;
using CSharpMath.Display;
using CSharpMath.Rendering.BackEnd;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.UI.Xaml;
using Windows.UI.ViewManagement;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Renders LaTeX equations offline as monochrome Win2D outlines using bundled math fonts.</summary>
/// <remarks>
/// Assign an instance to <see cref="MarkdownConfiguration.MathRenderer"/> before loading Markdown.
/// Unsupported expressions retain their source. Each expression is limited to 2,048 UTF-16 code units,
/// 32 nested groups, and 128 command or script markers.
/// </remarks>
public sealed partial class MarkdownMathRenderer : IMarkdownMathRenderer
{
    /// <inheritdoc />
    public MarkdownMathGeometry? CreateGeometry(CanvasDevice device, string expression, MarkdownMathRenderOptions options)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentNullException.ThrowIfNull(options);
        var fontSize = options.FontSize;
        if (!WithinLimits(expression) || !(fontSize > 0 && fontSize <= 512))
        {
            return null;
        }

        try
        {
            var (list, error) = LaTeXParser.MathListFromLaTeX(expression);
            if (list is null || error is not null)
            {
                return null;
            }

            // CSharpMath expects points. Win2D uses DIPs.
            var fonts = new Fonts([], fontSize * .75f);
            var line = Typesetter.CreateLine(
                list, fonts, TypesettingContext.Instance, options.IsDisplayStyle ? LineStyle.Display : LineStyle.Text);
            var width = line.Width + 2;
            var height = line.Ascent + line.Descent + 2;
            if (!(width is > 2 and <= 32768 && height is > 2 and <= 4096))
            {
                return null;
            }

            var baseline = Math.Clamp(line.Ascent + 1, 0, height);
            using var path = new CanvasPathBuilder(device);
            path.SetFilledRegionDetermination(CanvasFilledRegionDetermination.Winding);
            line.Draw(new GraphicsContext(new MathCanvas(path, baseline, width, height), null));
            return new(CanvasGeometry.CreatePath(path), new(width, height), baseline);
        }
        catch (Exception error) when (error is not OutOfMemoryException && !device.IsDeviceLost(error.HResult))
        {
            return null;
        }
    }

    /// <inheritdoc />
    public FrameworkElement? CreatePreview(MarkdownBlockContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (new AccessibilitySettings().HighContrast)
        {
            return null;
        }

        var preview = new Preview(this, context);
        return preview.HasPreview || context.Block.IsFencedCode ? preview : null;
    }

    private static bool WithinLimits(string source)
    {
        if (source.Length is 0 or > 2048)
        {
            return false;
        }

        var depth = 0;
        var commands = 0;
        for (var i = 0; i < source.Length; i++)
        {
            var c = source[i];
            if (c == '{' && ++depth > 32 || c == '}' && --depth < 0 || c is '\\' or '^' or '_' && ++commands > 128)
            {
                return false;
            }

            // A monochrome outline cannot separate a background fill from its text.
            if (c == '\\' && source.AsSpan(i).StartsWith(@"\colorbox", StringComparison.Ordinal))
            {
                return false;
            }

            // Escaped braces are visible characters.
            if (c == '\\' && i + 1 < source.Length && source[i + 1] is '{' or '}' or '\\')
            {
                i++;
            }
        }

        return depth == 0;
    }
}
