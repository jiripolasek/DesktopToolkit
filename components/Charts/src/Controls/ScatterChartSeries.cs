// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>A named set of points with an optional marker color.</summary>
public sealed class ScatterChartSeries
{
    private readonly ScatterChartPoint[] _snapshot;

    /// <summary>Gets marker overrides. Use ChartMarker.None to hide the symbols.</summary>
    public ChartMarker? Marker { get; init; }

    /// <summary>Gets the optional appearance overrides for this series.</summary>
    public ChartAppearance? Appearance { get; init; }

    /// <summary>Gets the optional series key, unique within the chart.</summary>
    public string? Key { get; init; }

    /// <summary>Gets the series name.</summary>
    public string Name { get; }

    /// <summary>Gets the point snapshot.</summary>
    public IReadOnlyList<ScatterChartPoint> Points { get; }

    /// <summary>Gets the marker color, or null to use the chart palette.</summary>
    public Color? MarkerColor { get; }

    internal ReadOnlySpan<ScatterChartPoint> PointSpan => this._snapshot;

    internal Brush? FillBrush { get; init; }

    internal Brush? StrokeBrush { get; init; }

    internal Brush?[]? PointFills { get; init; }

    internal HashSet<int>? MissingPoints { get; init; }

    /// <summary>Creates a snapshot of the supplied points. Points may repeat and can appear in any order.</summary>
    public ScatterChartSeries(string name, ScatterChartPoint[] points, Color? markerColor = null)
        : this(name, points, markerColor, copy: true)
    {
    }

    internal ScatterChartSeries(string name, ScatterChartPoint[] points, Color? markerColor, bool copy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(points);
        var snapshot = copy ? (ScatterChartPoint[])points.Clone() : points;
        ChartDataPoint.ValidateKeys(snapshot, static point => point.Key, nameof(points));

        this.Name = name;
        this._snapshot = snapshot;
        this.Points = Array.AsReadOnly(snapshot);
        this.MarkerColor = markerColor;
    }

    internal bool IsMissing(int index)
    {
        return this.MissingPoints?.Contains(index) == true;
    }
}
