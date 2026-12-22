// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.Graphics.Canvas.Text;
using Windows.Foundation;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasLayout
{
    private (CanvasDrawingSession Drawing, Color Ink, int Start, int End)? _mathSession;

    internal CanvasTextRun? EditingMath { get; set; }

    private int EditingOffset(CanvasParagraph part) =>
        part.HasMath && this.EditingMath is { } run && part.Runs.Any(item => ReferenceEquals(item, run)) ? run.Start : -1;

    private MathSlot? MeasureMath(CanvasTextRun run, float em, float width)
    {
        if (width <= 0 || this._document?.Snapshot.Registry?.MathRenderer is not { } renderer || run.Math is not { } math)
        {
            return null;
        }

        try
        {
            var outline = renderer.CreateGeometry(this._device, math.Expression, em, math.Display, out var natural, out var baseline);
            if (outline is null)
            {
                return null;
            }

            if (!(natural.Width is > 0 and <= float.MaxValue && natural.Height is > 0 and <= float.MaxValue
                  && baseline >= 0 && baseline <= natural.Height))
            {
                outline.Dispose();
                return null;
            }

            var scale = (float)Math.Min(1, width / natural.Width);
            var slotWidth = math.Display ? width : natural.Width * scale;
            var padding = math.Display ? em * .4f : 0;
            return new(this, run.Start, run.Text.Length, outline, new(slotWidth, natural.Height * scale + 2 * padding),
                baseline * scale + padding, scale, new((float)(slotWidth - natural.Width * scale) / 2, padding));
        }
        catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
        {
            this.Recovery?.Report(MarkdownFailureStage.Host, "CreateGeometry", MarkdownRecovery.Skipped, error, run.From, run.To - run.From);
            return null;
        }
    }

    internal sealed partial class MathSlot(MarkdownCanvasLayout owner, int start, int length, CanvasGeometry outline,
        Size size, float baseline, float scale, Vector2 inset) : ICanvasTextInlineObject, IDisposable
    {
        public Size Size => size;
        public float Baseline => baseline;
        public bool SupportsSideways => false;
        public Rect DrawBounds => new(0, 0, size.Width, size.Height);
        public CanvasLineBreakCondition BreakBefore => CanvasLineBreakCondition.Neutral;
        public CanvasLineBreakCondition BreakAfter => CanvasLineBreakCondition.Neutral;

        public void Draw(ICanvasTextRenderer renderer, Vector2 point, bool sideways, bool rtl, object brush)
        {
            if (owner._mathSession is not { } frame)
            {
                return;
            }

            var selected = frame.Start < start + length && frame.End > start;
            var previous = frame.Drawing.Transform;
            try
            {
                point.X -= rtl ? (float)size.Width : 0;
                frame.Drawing.Transform = Matrix3x2.CreateScale(scale) * Matrix3x2.CreateTranslation(point + inset) * previous;
                frame.Drawing.FillGeometry(outline, selected ? owner._ink.SelectedText : frame.Ink);
            }
            finally
            {
                frame.Drawing.Transform = previous;
            }
        }

        public void Dispose() => outline.Dispose();
    }
}
