// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Brushes;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace JPSoftworks.DesktopToolkit.Charts;

// A patterned outline follows the perimeter so dash lengths and caps use the outline width.
internal static partial class ChartStrokeOutline
{
    internal static void Apply(Path outline, PathGeometry? centerline, double innerWidth, ChartPen? pen, double defaultThickness)
    {
        var thickness = pen?.Thickness ?? defaultThickness;
        var patterned = pen?.DashStyle is { Dashes.Count: > 0 };
        outline.StrokeThickness = patterned ? thickness : innerWidth + 2 * thickness;
        outline.Data = patterned && centerline is not null
            ? Perimeter(centerline, (float)(innerWidth + thickness), outline.StrokeStartLineCap, outline.StrokeLineJoin)
            : centerline;
        pen?.ApplyPattern(outline);
    }

    internal static void Draw(
        CanvasDrawingSession session,
        CanvasGeometry centerline,
        float innerWidth,
        ICanvasBrush brush,
        ChartPen pen,
        CanvasStrokeStyle? style)
    {
        var thickness = (float)(pen.Thickness ?? 1.5);
        if (pen.DashStyle is not { Dashes.Count: > 0 })
        {
            session.DrawGeometry(centerline, brush, innerWidth + 2 * thickness, style);
            return;
        }

        using var perimeter = Perimeter(centerline, innerWidth + thickness);
        session.DrawGeometry(perimeter, brush, thickness, style);
    }

    private static CanvasGeometry Perimeter(CanvasGeometry centerline, float width, CanvasStrokeStyle? style = null)
    {
        // Remove internal edges where the widened segments overlap at a join.
        using var stroke = style is null ? centerline.Stroke(width) : centerline.Stroke(width, style);
        return stroke.Outline();
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(LineSegment))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(PolyLineSegment))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(BezierSegment))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ArcSegment))]
    private static PathGeometry Perimeter(PathGeometry centerline, float width, PenLineCap cap, PenLineJoin join)
    {
        using var builder = new CanvasPathBuilder(null);
        foreach (var figure in centerline.Figures)
        {
            builder.BeginFigure(figure.StartPoint.ToVector2());
            foreach (var segment in figure.Segments)
            {
                switch (segment)
                {
                    case LineSegment line:
                        builder.AddLine(line.Point.ToVector2());
                        break;
                    case PolyLineSegment polyline:
                        foreach (var point in polyline.Points)
                        {
                            builder.AddLine(point.ToVector2());
                        }

                        break;
                    case BezierSegment curve:
                        builder.AddCubicBezier(curve.Point1.ToVector2(), curve.Point2.ToVector2(), curve.Point3.ToVector2());
                        break;
                    case ArcSegment arc:
                        builder.AddArc(
                            arc.Point.ToVector2(), (float)arc.Size.Width, (float)arc.Size.Height, 0,
                            arc.SweepDirection == SweepDirection.Clockwise
                                ? CanvasSweepDirection.Clockwise
                                : CanvasSweepDirection.CounterClockwise, arc.IsLargeArc ? CanvasArcSize.Large : CanvasArcSize.Small);
                        break;
                }
            }

            builder.EndFigure(figure.IsClosed ? CanvasFigureLoop.Closed : CanvasFigureLoop.Open);
        }

        var endCap = cap == PenLineCap.Round ? CanvasCapStyle.Round : CanvasCapStyle.Flat;
        using var style = new CanvasStrokeStyle
        {
            StartCap = endCap, EndCap = endCap, LineJoin = join == PenLineJoin.Round ? CanvasLineJoin.Round : CanvasLineJoin.Miter,
        };
        using var path = CanvasGeometry.CreatePath(builder);
        using var perimeter = Perimeter(path, width, style);
        using var lines = perimeter.Simplify(CanvasGeometrySimplification.Lines, Matrix3x2.Identity, 0.1f);
        var receiver = new OutlineReceiver();
        lines.SendPathTo(receiver);
        return receiver.Geometry;
    }

    private sealed partial class OutlineReceiver : ICanvasPathReceiver
    {
        private PathFigure _figure = null!;
        private PolyLineSegment _line = null!;

        internal PathGeometry Geometry { get; } = new();

        public void BeginFigure(Vector2 startPoint, CanvasFigureFill figureFill)
        {
            this._line = new PolyLineSegment();
            this._figure = new PathFigure { StartPoint = startPoint.ToPoint(), IsFilled = false, Segments = { this._line } };
        }

        public void AddLine(Vector2 endPoint)
        {
            this._line.Points.Add(endPoint.ToPoint());
        }

        public void EndFigure(CanvasFigureLoop figureLoop)
        {
            this._figure.IsClosed = true;
            this.Geometry.Figures.Add(this._figure);
        }

        public void SetFilledRegionDetermination(CanvasFilledRegionDetermination fill) { }

        public void SetSegmentOptions(CanvasFigureSegmentOptions options) { }

        public void AddArc(
            Vector2 endPoint,
            float radiusX,
            float radiusY,
            float rotationAngle,
            CanvasSweepDirection sweepDirection,
            CanvasArcSize arcSize)
        {
            throw new NotSupportedException();
        }

        public void AddCubicBezier(Vector2 controlPoint1, Vector2 controlPoint2, Vector2 endPoint)
        {
            throw new NotSupportedException();
        }

        public void AddQuadraticBezier(Vector2 controlPoint, Vector2 endPoint)
        {
            throw new NotSupportedException();
        }
    }
}
