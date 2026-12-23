// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Brushes;
using Microsoft.Graphics.Canvas.Text;
using Windows.Foundation;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasLayout
{
    private (CanvasDrawingSession Drawing, Color Ink, int Start, int End)? _mathSession;

    internal CanvasTextRun? EditingMath { get; set; }

    private int EditingOffset(CanvasParagraph part)
    {
        return part.HasMath && this.EditingMath is { } run && part.Runs.Any(item => ReferenceEquals(item, run)) ? run.Start : -1;
    }

    private MathSlot? MeasureMath(CanvasTextRun run, float em, float? width = null)
    {
        if (width <= 0 || this._document?.Snapshot.Registry?.MathRenderer is not { } renderer || run.Math is not { } math)
        {
            return null;
        }

        try
        {
            if ((run.Style & MarkdownInlineHtml.Scripts) != 0)
            {
                em *= MarkdownInlineHtml.ScaleAt(run.ScriptDepth);
            }

            var outline = renderer.CreateGeometry(this._device, math.Expression, new() { FontSize = em, IsDisplayStyle = math.Display });
            if (outline is null)
            {
                return null;
            }

            var natural = outline.IntrinsicSize;
            var scale = width is { } available ? (float)Math.Min(1, available / natural.Width) : 1;
            var slotWidth = math.Display && width.HasValue ? width.Value : natural.Width * scale;
            var padding = math.Display ? em * .4f : 0;
            return new(
                this, run, outline, new(slotWidth, natural.Height * scale + 2 * padding), outline.Baseline * scale + padding, scale,
                new((float)(slotWidth - natural.Width * scale) / 2, padding));
        }
        catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
        {
            this.Recovery?.Report(
                MarkdownFailureStage.Host, "CreateGeometry", MarkdownRecovery.Skipped, error, run.From, run.To - run.From);
            return null;
        }
    }

    internal sealed partial class MathSlot(
        MarkdownCanvasLayout owner,
        CanvasTextRun run,
        MarkdownMathGeometry geometry,
        Size size,
        float baseline,
        float scale,
        Vector2 inset) : ICanvasTextInlineObject, IDisposable
    {
        internal CanvasTextRun Run => run;

        public Size Size => size;

        public float Baseline => baseline;

        public bool SupportsSideways => false;

        public Rect DrawBounds => new(0, 0, size.Width, size.Height);

        public CanvasLineBreakCondition BreakBefore => CanvasLineBreakCondition.Neutral;

        public CanvasLineBreakCondition BreakAfter => CanvasLineBreakCondition.Neutral;

        [WinRT.DynamicWindowsRuntimeCast(typeof(CanvasSolidColorBrush))]
        public void Draw(ICanvasTextRenderer renderer, Vector2 point, bool sideways, bool rtl, object brush)
        {
            if (owner._mathSession is not { } frame)
            {
                return;
            }

            var selected = frame.Start < run.Start + run.Text.Length && frame.End > run.Start;
            var ink = selected ? owner._ink.SelectedText :
                run.Style.HasFlag(MarkdownStyle.LinkLabel) ? (brush as CanvasSolidColorBrush)?.Color ?? owner._ink.Link : frame.Ink;
            var previous = frame.Drawing.Transform;
            try
            {
                point.X -= rtl ? (float)size.Width : 0;
                frame.Drawing.Transform = Matrix3x2.CreateScale(scale) * Matrix3x2.CreateTranslation(point + inset) * previous;
                frame.Drawing.FillGeometry(geometry.Outline, ink);
            }
            finally
            {
                frame.Drawing.Transform = previous;
            }
        }

        public void Dispose()
        {
            geometry.Dispose();
        }
    }
}
