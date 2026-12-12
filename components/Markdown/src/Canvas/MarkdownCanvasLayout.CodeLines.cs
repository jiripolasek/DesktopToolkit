// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Text;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasLayout
{
    private CanvasTextFormat? _lineNumberFormat;

    private float MinimumNumberedCodeWidth => 2 * this._size * this._metrics.CodeScale;

    private float CodeGutterWidth(CanvasParagraph part, float available)
    {
        if (!this.ShowCodeLineNumbers || part.Kind != CanvasParagraphKind.Code || part.Table is not null)
        {
            return 0;
        }

        var em = this._size * this._metrics.CodeScale;
        var count = part.CodeLines?.Count ?? 1 + part.Text.AsSpan().Count('\n');
        var digits = 2;
        for (; count >= 100; count /= 10)
        {
            digits++;
        }

        // Keep the text column steady as a block grows from nine lines to ten.
        var width = MathF.Ceiling(em * (digits * this.CodeMetrics().Advance + 1));
        return available >= width + this.MinimumNumberedCodeWidth ? width : 0;
    }

    private static List<float> MeasureCodeLineNumbers(CanvasTextLayout layout)
    {
        var baselines = new List<float>();
        var top = 0f;
        var firstRow = true;
        foreach (var row in layout.GetLineMetrics())
        {
            if (firstRow)
            {
                baselines.Add(top + row.Baseline);
            }

            top += row.Height;
            firstRow = row.TerminalNewlineCount > 0;
        }

        return baselines;
    }

    private void DrawCodeLineNumbers(CanvasDrawingSession drawing, Box box, float scroll, double height)
    {
        var em = this._size * this._metrics.CodeScale;
        var format = this._lineNumberFormat ??= new CanvasTextFormat
        {
            FontFamily = this._metrics.CodeFont,
            FontSize = em * .9f,
            HorizontalAlignment = CanvasHorizontalAlignment.Right,
            WordWrapping = CanvasWordWrapping.NoWrap,
        };
        var gutter = box.CodeGutter;
        var lines = box.CodeLineNumbers;
        var metrics = this.CodeMetrics();
        var origin = gutter.Y - scroll - metrics.Baseline * format.FontSize;
        var lineHeight = metrics.Height * format.FontSize;
        var first = lines.BinarySearch((float)(-origin - lineHeight));
        for (var i = first < 0 ? ~first : first; i < lines.Count && origin + lines[i] < height; i++)
        {
            var bounds = new Rect(gutter.Left, origin + lines[i], gutter.Width - em, lineHeight);
            drawing.DrawText((i + 1).ToString(CultureInfo.InvariantCulture), bounds, this._ink.SecondaryForeground, format);
        }
    }
}
