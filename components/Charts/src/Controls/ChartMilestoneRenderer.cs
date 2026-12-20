// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace JPSoftworks.DesktopToolkit.Charts;

internal static class ChartMilestoneRenderer
{
    private const double Radius = 5;
    private const double Gap = 4;

    public static void Draw(
        Canvas plot,
        Control owner,
        CartesianPlotLayout layout,
        ChartMilestones? milestones,
        bool highContrast,
        long? timeOriginTicks = null)
    {
        if (milestones is not { Items.Count: > 0 })
        {
            return;
        }

        var bounds = layout.Bounds;
        var localBounds = new Rect(0, 0, bounds.Width, bounds.Height);
        Canvas? layer = null;
        List<Rect>? captions = null;
        foreach (var milestone in milestones.Items)
        {
            if (milestone.GetX(timeOriginTicks) is not { } x || !layout.X.Contains(x) || milestone.Y is { } y && !layout.Y.Contains(y))
            {
                continue;
            }

            layer ??= new Canvas
            {
                Name = "MilestoneLayer",
                Width = bounds.Width,
                Height = bounds.Height,
                Clip = new RectangleGeometry { Rect = localBounds },
                IsHitTestVisible = false,
            };
            var marker = milestone.Marker;
            var radius = marker?.IsVisible == false ? 0 : marker?.Size / 2 ?? Radius;
            var point = new Point(layout.MapX(x) - bounds.Left, milestone.Y is { } value ? layout.MapY(value) - bounds.Top : radius + Gap);
            var brush = highContrast
                ? owner.Foreground
                : milestone.Fill?.CreateBrush(ChartPalette.GetEffectiveColors(owner), owner.ActualTheme)
                  ?? milestone.Brush ?? owner.Foreground;
            if (radius > 0)
            {
                AddMarker(layer, owner, point, brush, milestone, radius, highContrast);
            }

            AddLabel(layer, owner, localBounds, point, milestone.Label, milestone.Y is null, radius, captions ??= []);
        }

        if (layer is not null)
        {
            Canvas.SetLeft(layer, bounds.Left);
            Canvas.SetTop(layer, bounds.Top);
            plot.Children.Add(layer);
        }
    }

    private static void AddMarker(
        Canvas layer,
        Control owner,
        Point point,
        Brush brush,
        ChartMilestone milestone,
        double radius,
        bool highContrast)
    {
        var isTimeline = milestone.Y is null;
        var pen = highContrast ? null : milestone.Marker?.OutlinePen;
        if (isTimeline)
        {
            var stem = new Line
            {
                X1 = point.X,
                X2 = point.X,
                Y1 = point.Y + radius,
                Y2 = point.Y + radius + 7,
                Stroke = brush,
                Opacity = 0.7,
            };
            pen?.Apply(stem, owner, brush, 1);
            layer.Children.Add(stem);
        }

        Shape marker = milestone.Marker is { } style
            ? new Path { Data = ChartMark.Geometry(new Point(radius, radius), radius, style.Shape ?? ChartMarkerShape.Diamond) }
            : new Polygon { Points = [new(Radius, 0), new(2 * Radius, Radius), new(Radius, 2 * Radius), new(0, Radius)] };
        marker.Fill = !highContrast && milestone.Marker?.Fill is { } fill
            ?
            fill.CreateBrush(ChartPalette.GetEffectiveColors(owner), owner.ActualTheme)
            : isTimeline
                ? brush
                : null;
        (pen ?? ChartPen.Default).Apply(marker, owner, brush, 1.5);
        Canvas.SetLeft(marker, point.X - radius);
        Canvas.SetTop(marker, point.Y - radius);
        AutomationProperties.SetName(marker, milestone.Label);
        layer.Children.Add(marker);
    }

    private static void AddLabel(
        Canvas layer,
        Control owner,
        Rect bounds,
        Point point,
        string text,
        bool isTimeline,
        double radius,
        List<Rect> captions)
    {
        var widthLimit = bounds.Width - 2 * Gap;
        if (widthLimit <= 0)
        {
            return;
        }

        var label = new TextBlock
        {
            Text = text,
            Foreground = owner.Foreground,
            FontFamily = owner.FontFamily,
            FontSize = 12,
            MaxLines = 1,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        label.Measure(new Size(widthLimit, double.PositiveInfinity));
        var width = Math.Min(widthLimit, Math.Ceiling(label.DesiredSize.Width) + 1);
        var height = label.DesiredSize.Height;
        if (height > bounds.Height)
        {
            return;
        }

        var right = point.X + radius + Gap;
        var left = point.X - radius - Gap - width;
        var x = Math.Clamp(right + width <= bounds.Right - Gap ? right : left, Gap, bounds.Right - Gap - width);
        var top = isTimeline ? point.Y - height / 2 : point.Y - radius - Gap - height;
        var y = Math.Clamp(top >= 0 ? top : isTimeline ? 0 : point.Y + radius + Gap, 0, bounds.Bottom - height);
        var area = new Rect(x, y, width, height);
        if (captions.Any(other =>
                area.Left < other.Right + Gap
                && area.Right + Gap > other.Left
                && area.Top < other.Bottom + Gap
                && area.Bottom + Gap > other.Top))
        {
            return;
        }

        captions.Add(area);
        label.Width = width;
        Canvas.SetLeft(label, x);
        Canvas.SetTop(label, y);
        layer.Children.Add(label);
    }
}
