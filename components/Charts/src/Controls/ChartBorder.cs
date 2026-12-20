// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace JPSoftworks.DesktopToolkit.Charts;

internal static class ChartBorder
{
    [WinRT.DynamicWindowsRuntimeCast(typeof(Grid))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Path))]
    private static Path? Edge(Border border)
    {
        return border.Child is Grid { Children.Count: 2 } grid ? grid.Children[1] as Path : border.Child as Path;
    }

    internal static double Width(Border border)
    {
        return Edge(border)?.StrokeThickness ?? border.BorderThickness.Left;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Grid))]
    private static Grid? Interior(Border border)
    {
        return border.Child is Grid grid ? grid.Children.Count == 0 ? grid : grid.Children[0] as Grid : null;
    }

    internal static double FillOpacity(Border border)
    {
        return Interior(border)?.Opacity ?? 1;
    }

    internal static Brush? Fill(Border border)
    {
        return border.Background ?? Interior(border)?.Background;
    }

    internal static void ApplyOpacity(Border border, double? opacity)
    {
        if (opacity is not < 1 || border.Background is not { } brush)
        {
            return;
        }

        border.Background = null;
        var layer = new Grid
        {
            Background = brush,
            CornerRadius = Inset(border.CornerRadius, border.BorderThickness.Left),
            Opacity = opacity.Value,
            IsHitTestVisible = false,
        };
        if (border.Child is { } edge)
        {
            border.Child = null;
            border.Child = new Grid { Children = { layer, edge } };
        }
        else
        {
            border.Child = layer;
        }
    }

    internal static CornerRadius Inset(CornerRadius corners, double inset)
    {
        return new(
            Math.Max(0, corners.TopLeft - inset), Math.Max(0, corners.TopRight - inset), Math.Max(0, corners.BottomRight - inset),
            Math.Max(0, corners.BottomLeft - inset));
    }

    internal static void ApplyPen(Border border, ChartPen? pen)
    {
        if (pen?.DashStyle is not { Dashes.Count: > 0 } || border.BorderThickness.Left == 0)
        {
            border.Child = null;
            return;
        }

        var edge = new Path
        {
            Stroke = border.BorderBrush,
            StrokeThickness = border.BorderThickness.Left,
            Stretch = Stretch.None,
            IsHitTestVisible = false,
        };
        pen.ApplyPattern(edge);
        border.BorderThickness = new Thickness(0);
        border.Child = edge;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Path))]
    internal static void Layout(Border border, double width, double height)
    {
        if (Interior(border) is { } layer)
        {
            layer.CornerRadius = Inset(border.CornerRadius, border.BorderThickness.Left);
        }

        if (Edge(border) is not { } edge)
        {
            return;
        }

        // Draw the centerline half a stroke inside the segment, including asymmetric stack ends.
        var inset = Math.Min(edge.StrokeThickness, Math.Min(width, height)) / 2;
        var right = width - inset;
        var bottom = height - inset;
        var maxRadius = Math.Min(right - inset, bottom - inset) / 2;
        var corners = Inset(border.CornerRadius, inset);
        var tl = Math.Min(corners.TopLeft, maxRadius);
        var tr = Math.Min(corners.TopRight, maxRadius);
        var br = Math.Min(corners.BottomRight, maxRadius);
        var bl = Math.Min(corners.BottomLeft, maxRadius);
        var figure = new PathFigure { StartPoint = new Point(inset + tl, inset), IsClosed = true, IsFilled = false };
        Corner(new Point(right - tr, inset), new Point(right, inset + tr), tr);
        Corner(new Point(right, bottom - br), new Point(right - br, bottom), br);
        Corner(new Point(inset + bl, bottom), new Point(inset, bottom - bl), bl);
        Corner(new Point(inset, inset + tl), figure.StartPoint, tl);
        edge.Data = new PathGeometry { Figures = { figure } };

        void Corner(Point start, Point end, double radius)
        {
            figure.Segments.Add(new LineSegment { Point = start });
            if (radius > 0)
            {
                figure.Segments.Add(
                    new ArcSegment { Point = end, Size = new Size(radius, radius), SweepDirection = SweepDirection.Clockwise, });
            }
        }
    }
}
