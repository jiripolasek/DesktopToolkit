// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>A snapshot of one or more scatter series.</summary>
public sealed class ScatterChartData
{
    /// <summary>Gets the series in drawing and legend order.</summary>
    public IReadOnlyList<ScatterChartSeries> Series { get; }

    /// <summary>Creates a snapshot in the supplied drawing and legend order.</summary>
    public ScatterChartData(ScatterChartSeries[] series)
    {
        ArgumentNullException.ThrowIfNull(series);
        var snapshot = (ScatterChartSeries[])series.Clone();
        if (Array.Exists(snapshot, item => item is null))
        {
            throw new ArgumentException("Series cannot be null.", nameof(series));
        }

        ChartDataPoint.ValidateKeys(snapshot, static item => item.Key, nameof(series));
        this.Series = Array.AsReadOnly(snapshot);
    }

    /// <summary>Returns a snapshot with more markers in one series.</summary>
    public ScatterChartData AppendPoints(int seriesIndex, params ScatterChartPoint[] points)
    {
        ArgumentNullException.ThrowIfNull(points);
        ArgumentOutOfRangeException.ThrowIfNegative(seriesIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(seriesIndex, this.Series.Count);
        var series = this.Series.ToArray();
        var markers = series[seriesIndex];
        series[seriesIndex] = new ScatterChartSeries(markers.Name, [.. markers.Points, .. points], markers.MarkerColor, copy: false)
        {
            Key = markers.Key,
            Marker = markers.Marker,
            Appearance = markers.Appearance,
            FillBrush = markers.FillBrush,
            StrokeBrush = markers.StrokeBrush,
            MissingPoints = markers.MissingPoints,
            PointFills = markers.PointFills is null
                ? null
                : [.. markers.PointFills, .. new Microsoft.UI.Xaml.Media.Brush?[points.Length]],
        };
        return new ScatterChartData(series);
    }
}
