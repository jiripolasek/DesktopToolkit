// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Charts;

internal static class SankeyLinkBrush
{
    public static Brush Resolve(
        SankeyLinkFillMode mode,
        Brush[] fills,
        SankeyLayout layout,
        SankeyChartData.IndexedLink edge,
        SankeyRibbon ribbon)
    {
        var source = fills[edge.Source];
        var target = fills[edge.Target];
        if (mode == SankeyLinkFillMode.Target)
        {
            return target;
        }

        if (mode == SankeyLinkFillMode.Gradient
            && TrySample(source, layout.Nodes[edge.Source], 1, ribbon.SourceTop + ribbon.Thickness / 2, out var from)
            && TrySample(target, layout.Nodes[edge.Target], 0, ribbon.TargetTop + ribbon.Thickness / 2, out var to))
        {
            return ChartColorSet.CreateGradient(from, to, horizontal: true);
        }

        return source;
    }

    // Pin the stops to the node faces, leaving the bends at their respective endpoint colors.
    [WinRT.DynamicWindowsRuntimeCast(typeof(LinearGradientBrush))]
    public static void AlignFeedback(Brush brush, SankeyRibbon ribbon)
    {
        if (brush is LinearGradientBrush gradient && ribbon.SourceX > ribbon.TargetX)
        {
            var bounds = ribbon.Bounds;
            var source = (ribbon.SourceX - bounds.Left) / bounds.Width;
            var target = (ribbon.TargetX - bounds.Left) / bounds.Width;
            var reverse = gradient.StartPoint.X > gradient.EndPoint.X;
            gradient.StartPoint = new Point(reverse ? target : source, 0);
            gradient.EndPoint = new Point(reverse ? source : target, 0);
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(LinearGradientBrush))]
    private static bool TrySample(Brush brush, Rect node, double x, double center, out Color color)
    {
        color = default;
        if (brush is SolidColorBrush solid)
        {
            color = solid.Color;
        }
        else if (brush is LinearGradientBrush gradient && CanSample(gradient))
        {
            var start = gradient.StartPoint;
            var end = gradient.EndPoint;
            var dx = end.X - start.X;
            var dy = end.Y - start.Y;
            var y = Math.Clamp((center - node.Top) / node.Height, 0, 1);
            var offset = ((x - start.X) * dx + (y - start.Y) * dy) / (dx * dx + dy * dy);
            if (!double.IsFinite(offset))
            {
                return false;
            }

            offset = gradient.SpreadMethod switch
            {
                GradientSpreadMethod.Repeat => offset - Math.Floor(offset),
                GradientSpreadMethod.Reflect => Math.Abs(Math.IEEERemainder(offset, 2)),
                _ => Math.Clamp(offset, 0, 1),
            };
            color = SampleStops(gradient.GradientStops, offset);
        }
        else
        {
            return false;
        }

        color = ChartColorSet.Fade(color, brush.Opacity);
        return true;
    }

    private static bool CanSample(LinearGradientBrush gradient)
    {
        return gradient.MappingMode == BrushMappingMode.RelativeToBoundingBox
               && IsIdentity(gradient.Transform)
               && IsIdentity(gradient.RelativeTransform)
               && gradient.GradientStops.Count > 0;
    }

    // WinUI supplies identity matrix transforms even when neither transform is set.
    [WinRT.DynamicWindowsRuntimeCast(typeof(MatrixTransform))]
    private static bool IsIdentity(Transform? transform)
    {
        return transform is null or MatrixTransform { Matrix.IsIdentity: true };
    }

    private static Color SampleStops(GradientStopCollection stops, double offset)
    {
        // Native brushes can supply stops out of order.
        GradientStop? left = null;
        GradientStop? right = null;
        foreach (var stop in stops)
        {
            if (stop.Offset <= offset && (left is null || stop.Offset >= left.Offset))
            {
                left = stop;
            }
            else if (stop.Offset > offset && (right is null || stop.Offset < right.Offset))
            {
                right = stop;
            }
        }

        if (left is null)
        {
            return (right ?? stops[0]).Color;
        }

        return right is null
            ? left.Color
            : HeatmapColorScale.Interpolate(left.Color, right.Color, (offset - left.Offset) / (right.Offset - left.Offset));
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(LinearGradientBrush))]
    public static Brush? FadeMiddle(Brush brush, double opacity, double endpoint)
    {
        if (opacity == 1 && endpoint == 1)
        {
            return null;
        }

        if (brush is SolidColorBrush solid)
        {
            var edge = ChartColorSet.Fade(solid.Color, endpoint);
            var result = ChartColorSet.CreateGradient(edge, edge, horizontal: true);
            result.Opacity = solid.Opacity;
            result.GradientStops.Insert(1, new GradientStop { Offset = 0.5, Color = ChartColorSet.Fade(solid.Color, opacity) });
            return result;
        }

        // A horizontal alpha ramp can share the color stops only on the same axis.
        if (brush is not LinearGradientBrush gradient
            || !CanSample(gradient)
            || gradient.StartPoint.Y != gradient.EndPoint.Y
            || gradient.SpreadMethod != GradientSpreadMethod.Pad
            || (gradient.StartPoint.X, gradient.EndPoint.X) is not ((0, 1) or (1, 0)))
        {
            return null;
        }

        var stops = gradient.GradientStops;
        var faded = new LinearGradientBrush
        {
            StartPoint = gradient.StartPoint,
            EndPoint = gradient.EndPoint,
            ColorInterpolationMode = gradient.ColorInterpolationMode,
            Opacity = gradient.Opacity,
        };
        foreach (var stop in stops)
        {
            var factor = opacity + (endpoint - opacity) * Math.Min(1, Math.Abs(2 * stop.Offset - 1));
            faded.GradientStops.Add(new GradientStop { Offset = stop.Offset, Color = ChartColorSet.Fade(stop.Color, factor) });
        }

        // Include all three opacity anchors even when the caller supplied only interior color stops.
        EnsureStop(0, endpoint);
        EnsureStop(0.5, opacity);
        EnsureStop(1, endpoint);
        return faded;

        void EnsureStop(double offset, double factor)
        {
            var index = 0;
            foreach (var stop in faded.GradientStops)
            {
                if (stop.Offset == offset)
                {
                    return;
                }

                if (stop.Offset < offset)
                {
                    index++;
                }
            }

            var color = SampleStops(stops, offset);
            faded.GradientStops.Insert(index, new GradientStop { Offset = offset, Color = ChartColorSet.Fade(color, factor) });
        }
    }
}
