// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Returns optional measurement overrides. Null keeps inherited settings.</summary>
public delegate ChartAppearance? ChartAppearanceSelector(ChartContextValue value);

/// <summary>Shape used by line and scatter markers.</summary>
public enum ChartMarkerShape
{
    /// <summary>A round marker.</summary>
    Circle,
    /// <summary>A square marker.</summary>
    Square,
    /// <summary>A diamond marker.</summary>
    Diamond,
    /// <summary>An upward-pointing triangle.</summary>
    Triangle,
}

/// <summary>Positions a data label relative to the mark.</summary>
public enum ChartLabelPosition
{
    /// <summary>Hide labels.</summary>
    None,
    /// <summary>Place above the mark.</summary>
    Above,
    /// <summary>Place below the mark.</summary>
    Below,
    /// <summary>Place over the center.</summary>
    Center,
    /// <summary>Place before the mark.</summary>
    Left,
    /// <summary>Place after the mark.</summary>
    Right,
}

internal sealed class ChartMark(Canvas plot, Control owner)
{
    private readonly List<Rect> _labels = [];

    public void Reset() => this._labels.Clear();

    public static double HitRadius(double radius, ChartMarkerShape? shape, double dx, double dy)
    {
        if (shape == ChartMarkerShape.Square)
        {
            return Math.Max(Math.Abs(dx), Math.Abs(dy)) - radius;
        }

        if (shape == ChartMarkerShape.Diamond)
        {
            return (Math.Abs(dx) + Math.Abs(dy) - radius) / Math.Sqrt(2);
        }

        if (shape == ChartMarkerShape.Triangle)
        {
            return Math.Max(dy - radius, (2 * Math.Abs(dx) - dy - radius) / Math.Sqrt(5));
        }

        return Math.Sqrt(dx * dx + dy * dy) - radius;
    }

    public static Geometry Geometry(Point center, double radius, ChartMarkerShape? shape)
    {
        if (shape is null or ChartMarkerShape.Circle)
        {
            return new EllipseGeometry { Center = center, RadiusX = radius, RadiusY = radius };
        }

        var x = center.X;
        var y = center.Y;
        if (shape == ChartMarkerShape.Square)
        {
            return new RectangleGeometry { Rect = new Rect(x - radius, y - radius, 2 * radius, 2 * radius) };
        }

        var figure = new PathFigure { StartPoint = new Point(x, y - radius), IsClosed = true, IsFilled = true };
        var side = shape == ChartMarkerShape.Triangle ? y + radius : y;
        figure.Segments.Add(new LineSegment { Point = new Point(x + radius, side) });
        if (shape == ChartMarkerShape.Diamond)
        {
            figure.Segments.Add(new LineSegment { Point = new Point(x, y + radius) });
        }

        figure.Segments.Add(new LineSegment { Point = new Point(x - radius, side) });
        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        return geometry;
    }

    public void Label(ChartLabelPosition? position, Rect mark, Rect bounds, string value)
    {
        if (position is null or ChartLabelPosition.None)
        {
            return;
        }

        var label = new TextBlock
        {
            Text = value, FontSize = owner.FontSize, FontFamily = owner.FontFamily,
            Foreground = owner.Foreground, IsHitTestVisible = false,
        };
        label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var width = label.DesiredSize.Width;
        var height = label.DesiredSize.Height;
        var x = position switch
        {
            ChartLabelPosition.Left => mark.Left - width - 3,
            ChartLabelPosition.Right => mark.Right + 3,
            _ => mark.Left + (mark.Width - width) / 2,
        };
        var y = position switch
        {
            ChartLabelPosition.Above => mark.Top - height - 3,
            ChartLabelPosition.Below => mark.Bottom + 3,
            _ => mark.Top + (mark.Height - height) / 2,
        };
        if (x < bounds.Left || x + width > bounds.Right || y < bounds.Top || y + height > bounds.Bottom
            || this._labels.Any(rect => rect.Left < x + width && rect.Right > x && rect.Top < y + height && rect.Bottom > y))
        {
            return;
        }

        this._labels.Add(new Rect(x, y, width, height));
        Canvas.SetLeft(label, x);
        Canvas.SetTop(label, y);
        Canvas.SetZIndex(label, 3);
        plot.Children.Add(label);
    }
}
