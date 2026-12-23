// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.Graphics.Canvas.Text;
using Microsoft.UI.Xaml;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.Text;

namespace JPSoftworks.DesktopToolkit.Controls;

internal readonly record struct CanvasInlineCodeStyle(
    float? FontSize,
    FontWeight? FontWeight,
    Color? Foreground,
    Thickness Padding,
    CornerRadius CornerRadius,
    Thickness BorderThickness,
    Color? BorderBrush)
{
    internal Thickness Insets => new(
        this.Padding.Left + this.BorderThickness.Left, this.Padding.Top + this.BorderThickness.Top,
        this.Padding.Right + this.BorderThickness.Right, this.Padding.Bottom + this.BorderThickness.Bottom);

    internal bool HasHorizontalInsets => this.Insets.Left + this.Insets.Right > 0;
}

internal sealed partial class MarkdownCanvasLayout
{
    private void ReserveInlineCodeSpace(CanvasParagraph part, CanvasTextLayout layout)
    {
        var inset = this._metrics.InlineCode.Insets;
        var spans = new List<(int Start, int End)>();
        for (var i = 0; i < part.Runs.Count; i++)
        {
            if (!IsCode(part.Runs[i]))
            {
                continue;
            }

            // Escapes and line endings can split one code span into several source runs.
            var start = part.Runs[i].Start;
            while (i + 1 < part.Runs.Count && IsCode(part.Runs[i + 1]))
            {
                i++;
            }

            spans.Add((start, part.Runs[i].Start + part.Runs[i].Text.Length));
        }

        var edges = new List<(int Start, int Length, float Leading, float Trailing)>();
        Apply(spans);
        if (layout.LineCount < 2)
        {
            return;
        }

        // Decorating a continuation can move a wrap. Bound the work for very long unbroken text.
        const int maxPasses = 4;
        var current = spans;
        for (var pass = 1; pass <= maxPasses; pass++)
        {
            var lines = layout.GetLineMetrics();
            var fragments = new List<(int Start, int End)>();
            var line = 0;
            var lineEnd = lines[0].CharacterCount;
            foreach (var (start, end) in spans)
            {
                var first = start;
                while (lineEnd < end && line + 1 < lines.Length)
                {
                    if (lineEnd > first)
                    {
                        fragments.Add((first, lineEnd));
                        first = lineEnd;
                    }

                    lineEnd += lines[++line].CharacterCount;
                }

                fragments.Add((first, end));
            }

            if (fragments.SequenceEqual(current))
            {
                return;
            }

            foreach (var edge in edges)
            {
                layout.SetCharacterSpacing(edge.Start, edge.Length, 0, 0, 0);
            }

            current = pass == maxPasses ? spans : fragments;
            Apply(current);
        }

        void AddEdges(int start, int end)
        {
            _ = layout.GetCaretPosition(start, false, out var first);
            _ = layout.GetCaretPosition(end - 1, true, out var last);
            var single = first.CharacterIndex == last.CharacterIndex;
            edges.Add((first.CharacterIndex, first.CharacterCount, (float)inset.Left, single ? (float)inset.Right : 0));
            if (!single)
            {
                edges.Add((last.CharacterIndex, last.CharacterCount, 0, (float)inset.Right));
            }
        }

        void Apply(List<(int Start, int End)> ranges)
        {
            edges.Clear();
            foreach (var (start, end) in ranges)
            {
                AddEdges(start, end);
            }

            foreach (var edge in edges)
            {
                layout.SetCharacterSpacing(edge.Start, edge.Length, edge.Leading, edge.Trailing, 0);
            }
        }

        static bool IsCode(CanvasTextRun run) => run.Image is null && run.Token is null && run.Style.HasFlag(MarkdownStyle.Code);
    }

    internal sealed partial class InlineCodeDecoration(List<Rect> bounds) : IDisposable
    {
        private CanvasGeometry? _background;
        private CanvasGeometry? _border;

        internal List<Rect> Bounds => bounds;

        public void Dispose()
        {
            this._background?.Dispose();
            this._border?.Dispose();
        }

        internal void Draw(CanvasDrawingSession drawing, Vector2 origin, CanvasInlineCodeStyle style, CanvasInk ink)
        {
            var corners = style.CornerRadius;
            var radius = (float)corners.TopLeft;
            if (corners.TopLeft == corners.TopRight && corners.TopLeft == corners.BottomLeft && corners.TopLeft == corners.BottomRight)
            {
                foreach (var span in bounds)
                {
                    drawing.FillRoundedRectangle(
                        new Rect(origin.X + span.X, origin.Y + span.Y, span.Width, span.Height),
                        radius, radius, ink.InlineCodeBackground);
                }
            }
            else
            {
                this._background ??= this.CreatePath(drawing, corners, default);
                drawing.FillGeometry(this._background, origin, ink.InlineCodeBackground);
            }

            if (style.BorderThickness != default)
            {
                this._border ??= this.CreatePath(drawing, corners, style.BorderThickness);
                drawing.FillGeometry(this._border, origin, style.BorderBrush ?? ink.Stroke);
            }
        }

        private CanvasGeometry CreatePath(CanvasDrawingSession drawing, CornerRadius corners, Thickness stroke)
        {
            using var path = new CanvasPathBuilder(drawing);
            path.SetFilledRegionDetermination(CanvasFilledRegionDetermination.Alternate);
            foreach (var rect in bounds)
            {
                AddRectangle(path, rect, corners, default);
                if (stroke != default)
                {
                    AddRectangle(path, rect, corners, stroke);
                }
            }

            return CanvasGeometry.CreatePath(path);
        }

        private static void AddRectangle(CanvasPathBuilder path, Rect rect, CornerRadius corners, Thickness inset)
        {
            var left = (float)(rect.Left + inset.Left);
            var top = (float)(rect.Top + inset.Top);
            var right = (float)(rect.Right - inset.Right);
            var bottom = (float)(rect.Bottom - inset.Bottom);
            if (left >= right || top >= bottom)
            {
                return;
            }

            var limit = Math.Min(rect.Width, rect.Height) / 2;
            var tl = Radius(corners.TopLeft, inset.Left, inset.Top);
            var tr = Radius(corners.TopRight, inset.Right, inset.Top);
            var br = Radius(corners.BottomRight, inset.Right, inset.Bottom);
            var bl = Radius(corners.BottomLeft, inset.Left, inset.Bottom);
            path.BeginFigure(left + tl.X, top);
            path.AddLine(right - tr.X, top);
            Arc(right, top + tr.Y, tr);
            path.AddLine(right, bottom - br.Y);
            Arc(right - br.X, bottom, br);
            path.AddLine(left + bl.X, bottom);
            Arc(left, bottom - bl.Y, bl);
            path.AddLine(left, top + tl.Y);
            Arc(left + tl.X, top, tl);
            path.EndFigure(CanvasFigureLoop.Closed);

            Vector2 Radius(double radius, double x, double y)
            {
                radius = Math.Min(radius, limit);
                return new(
                    (float)Math.Clamp(radius - x, 0, (right - left) / 2),
                    (float)Math.Clamp(radius - y, 0, (bottom - top) / 2));
            }

            void Arc(float x, float y, Vector2 radius)
            {
                if (radius.X > 0 && radius.Y > 0)
                {
                    path.AddArc(new(x, y), radius.X, radius.Y, 0, CanvasSweepDirection.Clockwise, CanvasArcSize.Small);
                }
                else
                {
                    path.AddLine(x, y);
                }
            }
        }
    }
}
