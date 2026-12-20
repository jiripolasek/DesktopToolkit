// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Text;
using WinRT;
using AbiLineMetrics = ABI.Microsoft.Graphics.Canvas.Text.CanvasLineMetrics;

namespace JPSoftworks.DesktopToolkit.Controls;

internal static partial class MarkdownCanvasTextMetrics
{
    private static readonly Guid TextLayoutInterface = new("BAE63E54-48AE-4446-A2C7-B6EF93806C20");

    internal static unsafe CanvasLineMetrics[] GetLineMetrics(this CanvasTextLayout layout)
    {
        if (RuntimeFeature.IsDynamicCodeCompiled)
        {
            return layout.LineMetrics;
        }

        // Win2D's projected LineMetrics uses a non-blittable array marshaller that requires dynamic code on .NET 8.
        using var reference = ((IWinRTObject)layout).NativeObject.As(TextLayoutInterface);
        var instance = reference.ThisPtr;
        const int getLineMetricsSlot = 69; // ICanvasTextLayout::get_LineMetrics in Microsoft.Graphics.Canvas.h
        var getLineMetrics = (delegate* unmanaged[Stdcall]<nint, uint*, AbiLineMetrics**, int>)(*(nint**)instance)[getLineMetricsSlot];
        uint count = 0;
        AbiLineMetrics* native = null;
        try
        {
            ExceptionHelpers.ThrowExceptionForHR(getLineMetrics(instance, &count, &native));
            var lines = new CanvasLineMetrics[checked((int)count)];
            for (var i = 0; i < lines.Length; i++)
            {
                lines[i] = AbiLineMetrics.FromAbi(native[i]);
            }

            return lines;
        }
        finally
        {
            Marshal.FreeCoTaskMem((nint)native);
        }
    }

    internal static (float Offset, float Thickness) MeasureUnderline(CanvasDevice device, CanvasTextFormat format, string text)
    {
        using var sample = new CanvasTextLayout(device, text, format, 0, 0);
        sample.SetUnderline(0, text.Length, true);
        var renderer = new UnderlineMetricsRenderer();
        sample.DrawToTextRenderer(renderer, Vector2.Zero);
        return renderer.Metrics;
    }

    private sealed partial class UnderlineMetricsRenderer : ICanvasTextRenderer
    {
        internal (float Offset, float Thickness) Metrics { get; private set; }

        public float Dpi => 96;

        public bool PixelSnappingDisabled => true;

        public Matrix3x2 Transform => Matrix3x2.Identity;

        public void DrawUnderline(
            Vector2 point,
            float width,
            float thickness,
            float offset,
            float runHeight,
            CanvasTextDirection direction,
            object brush,
            CanvasTextMeasuringMode measuringMode,
            string locale,
            CanvasGlyphOrientation orientation)
        {
            this.Metrics = (offset, thickness);
        }

        public void DrawGlyphRun(
            Vector2 point,
            CanvasFontFace fontFace,
            float fontSize,
            CanvasGlyph[] glyphs,
            bool sideways,
            uint bidiLevel,
            object brush,
            CanvasTextMeasuringMode measuringMode,
            string locale,
            string text,
            int[] clusters,
            uint characterIndex,
            CanvasGlyphOrientation orientation)
        {
        }

        public void DrawInlineObject(
            Vector2 point,
            ICanvasTextInlineObject inlineObject,
            bool sideways,
            bool rightToLeft,
            object brush,
            CanvasGlyphOrientation orientation)
        {
        }

        public void DrawStrikethrough(
            Vector2 point,
            float width,
            float thickness,
            float offset,
            CanvasTextDirection direction,
            object brush,
            CanvasTextMeasuringMode measuringMode,
            string locale,
            CanvasGlyphOrientation orientation)
        {
        }
    }
}
