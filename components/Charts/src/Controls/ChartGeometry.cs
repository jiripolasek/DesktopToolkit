// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Charts;

// WinUI requires each fill, stroke and selection path to own its geometry.
internal static class ChartGeometry
{
    [WinRT.DynamicWindowsRuntimeCast(typeof(EllipseGeometry))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(RectangleGeometry))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(GeometryGroup))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(PathGeometry))]
    internal static Geometry Copy(Geometry geometry)
    {
        switch (geometry)
        {
            case EllipseGeometry dot:
                return new EllipseGeometry { Center = dot.Center, RadiusX = dot.RadiusX, RadiusY = dot.RadiusY };
            case RectangleGeometry square:
                return new RectangleGeometry { Rect = square.Rect };
            case GeometryGroup group:
                var copy = new GeometryGroup { FillRule = group.FillRule };
                foreach (var child in group.Children)
                {
                    copy.Children.Add(Copy(child));
                }

                return copy;
            case PathGeometry path:
                return Copy(path);
            default:
                throw new NotSupportedException("Unsupported chart geometry.");
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(LineSegment))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(PolyLineSegment))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(BezierSegment))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(QuadraticBezierSegment))]
    internal static PathGeometry Copy(PathGeometry source)
    {
        var path = new PathGeometry { FillRule = source.FillRule };
        foreach (var figure in source.Figures)
        {
            var copy = new PathFigure { StartPoint = figure.StartPoint, IsClosed = figure.IsClosed, IsFilled = figure.IsFilled };
            foreach (var segment in figure.Segments)
            {
                switch (segment)
                {
                    case LineSegment line:
                        copy.Segments.Add(new LineSegment { Point = line.Point });
                        break;
                    case PolyLineSegment polyline:
                        var lines = new PolyLineSegment();
                        foreach (var point in polyline.Points)
                        {
                            lines.Points.Add(point);
                        }

                        copy.Segments.Add(lines);
                        break;
                    case QuadraticBezierSegment bend:
                        copy.Segments.Add(new QuadraticBezierSegment { Point1 = bend.Point1, Point2 = bend.Point2 });
                        break;
                    case BezierSegment curve:
                        copy.Segments.Add(new BezierSegment { Point1 = curve.Point1, Point2 = curve.Point2, Point3 = curve.Point3 });
                        break;
                    default:
                        throw new NotSupportedException("Unsupported chart segment.");
                }
            }

            path.Figures.Add(copy);
        }

        return path;
    }
}
