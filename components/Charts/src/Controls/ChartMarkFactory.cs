// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Charts;

internal static class ChartMarkFactory
{
    internal static ChartReferenceLine Line(double value, DateTimeOffset? timestamp, string? label, ChartPen? pen)
    {
        ValidateCoordinate(value, timestamp);
        return timestamp is { } time
            ? new ChartReferenceLine(time, label) { Pen = pen }
            : new ChartReferenceLine(value, label) { Pen = pen };
    }

    internal static ChartReferenceBand Band(
        double start,
        double end,
        DateTimeOffset? startTimestamp,
        DateTimeOffset? endTimestamp,
        double? crossMinimum,
        double? crossMaximum,
        string? label,
        ChartBrush? fill = null,
        Brush? fillBrush = null)
    {
        (double, double)? cross = (crossMinimum, crossMaximum) switch
        {
            (null, null) => null,
            ({ } minimum, { } maximum) => (minimum, maximum),
            _ => throw new ArgumentException("Supply both CrossMinimum and CrossMaximum."),
        };
        ValidateCoordinate(start, startTimestamp);
        ValidateCoordinate(end, endTimestamp);
        return (startTimestamp, endTimestamp) switch
        {
            (null, null) => new ChartReferenceBand(start, end, label) { Fill = fill, FillBrush = fillBrush, CrossRange = cross },
            ({ } first, { } last) => new ChartReferenceBand(first, last, label) { Fill = fill, FillBrush = fillBrush, CrossRange = cross },
            _ => throw new ArgumentException("Supply both StartTimestamp and EndTimestamp."),
        };
    }

    internal static ChartMilestone Milestone(
        double x,
        DateTimeOffset? timestamp,
        string label,
        double? y,
        ChartMarker? marker,
        ChartBrush? fill = null,
        Brush? brush = null)
    {
        ValidateCoordinate(x, timestamp);
        return timestamp is { } time
            ? new ChartMilestone(time, label, y) { Marker = marker, Fill = fill, Brush = brush }
            : new ChartMilestone(x, label, y) { Marker = marker, Fill = fill, Brush = brush };
    }

    private static void ValidateCoordinate(double coordinate, DateTimeOffset? timestamp)
    {
        if (timestamp.HasValue && !double.IsNaN(coordinate))
        {
            throw new ArgumentException("Supply either a numeric coordinate or a timestamp.");
        }
    }
}
