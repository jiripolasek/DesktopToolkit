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

/// <summary>Shape used by data point markers.</summary>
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

    /// <summary>Choose a placement that fits the plot.</summary>
    Auto,
}

internal sealed class ChartMark(Canvas plot, Control owner)
{
    private readonly ChartLabelLayout _labels = new();

    private Windows.UI.ViewManagement.AccessibilitySettings? _accessibility;

    public void Reset()
    {
        this._labels.Reset();
    }

    public void Reserve(Rect area)
    {
        this._labels.Reserve(area);
    }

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

    public TextBlock? Label(
        ChartLabel? options,
        Rect mark,
        Rect bounds,
        string? text,
        ChartLabelPosition? position = null,
        ChartLabelPosition preferred = ChartLabelPosition.Center,
        Brush? fill = null,
        bool inside = false,
        Brush? foreground = null)
    {
        position ??= options?.Position;
        if (position is null or ChartLabelPosition.None || options is { Visible: false } || string.IsNullOrEmpty(text))
        {
            return null;
        }

        var label = new TextBlock
        {
            Text = text,
            FontSize = options?.Size(owner) ?? owner.FontSize,
            FontFamily = owner.FontFamily,
            TextAlignment = TextAlignment.Center,
            IsHitTestVisible = false,
        };
        label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        if (this._labels.Place(mark, bounds, label.DesiredSize, position.Value, preferred, inside, adjustEdges: options is not null) is not
            { } area)
        {
            return null;
        }

        var brush = foreground ?? owner.Foreground;
        label.Foreground
            = options is { ContrastMode: ChartLabelContrastMode.Auto }
              && area.Left >= mark.Left
              && area.Right <= mark.Right
              && area.Top >= mark.Top
              && area.Bottom <= mark.Bottom
                ? HierarchyChartPalette.LabelBrush(owner, brush, fill)
                : brush;
        if (options?.TextColor is { } color && !(this._accessibility ??= new()).HighContrast)
        {
            label.Foreground = new SolidColorBrush(color);
        }

        Canvas.SetLeft(label, area.Left);
        Canvas.SetTop(label, area.Top);
        Canvas.SetZIndex(label, 3);
        plot.Children.Add(label);
        return label;
    }
}
