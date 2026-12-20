// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Charts;

// Share the rounded outline between path rendering and pointer hit testing.
internal sealed record SankeyFeedbackPath(Point[] Points, Rect Bounds, Point Anchor)
{
    public static SankeyFeedbackPath Create(SankeyRibbon ribbon, Rect area, SankeyFeedbackLayout.Turn turn)
    {
        var radius = turn.Radius;
        var thickness = ribbon.Thickness;
        var right = ribbon.SourceX + turn.Start - radius;
        var left = ribbon.TargetX - turn.End + radius;
        var above = turn.Order < 0;
        var direction = above ? 1 : -1;
        var lane = (above ? area.Top : -area.Bottom) - turn.Lane;
        var start = (above ? ribbon.SourceTop : -ribbon.SourceTop - thickness);
        var end = (above ? ribbon.TargetTop : -ribbon.TargetTop - thickness);
        var points = new List<Point>();

        // Construct the upper route, reflecting Y for a lower route.
        Add(ribbon.SourceX, start);
        Bend(right, start - radius, radius, 1, 0);
        Bend(right, lane + radius, radius, 0, -1);
        Bend(left, lane + radius, radius, -1, -2);
        Bend(left, end - radius, radius, -2, -3);
        Add(ribbon.TargetX, end);
        Add(ribbon.TargetX, end + thickness);
        Bend(left, end - radius, radius + thickness, -3, -2);
        Bend(left, lane + radius, radius + thickness, -2, -1);
        Bend(right, lane + radius, radius + thickness, -1, 0);
        Bend(right, start - radius, radius + thickness, 0, 1);
        Add(ribbon.SourceX, start + thickness);

        var bounds = new Rect(
            new Point(left - radius - thickness, direction * (lane - thickness)),
            new Point(right + radius + thickness, direction * (Math.Max(start, end) + thickness)));
        return new(points.ToArray(), bounds, new Point((left + right) / 2, direction * (lane - thickness / 2)));

        void Add(double x, double y)
        {
            points.Add(new Point(x, direction * y));
        }

        void Bend(double x, double y, double r, int from, int to)
        {
            var steps = (int)Math.Clamp(Math.Ceiling(2 * Math.Sqrt(r)), 4, 64);
            for (var i = 0; i <= steps; i++)
            {
                var angle = (from + (to - from) * (double)i / steps) * Math.PI / 2;
                Add(x + r * Math.Cos(angle), y + r * Math.Sin(angle));
            }
        }
    }

    public bool Contains(Point point)
    {
        var inside = false;
        var previous = this.Points[^1];
        foreach (var next in this.Points)
        {
            if ((previous.Y > point.Y) != (next.Y > point.Y)
                && point.X < previous.X + (point.Y - previous.Y) * (next.X - previous.X) / (next.Y - previous.Y))
            {
                inside = !inside;
            }

            previous = next;
        }

        return inside;
    }
}
