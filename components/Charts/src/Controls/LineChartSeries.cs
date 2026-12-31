// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Defines a named series, with points ordered by X coordinate.</summary>
public sealed class LineChartSeries
{
    private readonly LineChartPoint[] _snapshot;
    private double _strokeThickness = 2;

    /// <summary>Gets marker overrides. Use ChartMarker.None to hide the symbols.</summary>
    public ChartMarker? Marker { get; init; }

    /// <summary>Gets the optional appearance overrides for this series.</summary>
    public ChartAppearance? Appearance { get; init; }

    /// <summary>Gets the optional series key, unique within the chart.</summary>
    public string? Key { get; init; }

    /// <summary>Gets the label used in the legend and inspection.</summary>
    public string Name { get; }

    /// <summary>Gets the ordered points, including gaps.</summary>
    public IReadOnlyList<LineChartPoint> Points { get; }

    internal double MinimumY { get; } = double.PositiveInfinity;

    internal double MaximumY { get; } = double.NegativeInfinity;

    internal bool HasGaps { get; }

    internal bool HasRepeatedX { get; }

    internal ReadOnlySpan<LineChartPoint> PointSpan => this._snapshot;

    internal bool HasPointAppearance { get; }

    internal LineChartPoint[]? SourcePoints { get; init; }

    internal int[]? SourceIndices { get; init; }

    internal IReadOnlyList<LineChartPoint> SelectionPoints => this.SourcePoints ?? this.Points;

    /// <summary>Gets the line pen. Specified values override LineColor and StrokeThickness.</summary>
    public ChartPen? Pen { get; init; }

    /// <summary>Gets the line color, or null to use the default palette.</summary>
    public Color? LineColor { get; }

    /// <summary>Gets the solid area color, or null to derive the fill from the line or palette.</summary>
    public Color? FillColor { get; }

    /// <summary>Gets the fill that takes precedence over the existing brush or color.</summary>
    public ChartBrush? Fill { get; init; }

    /// <summary>Gets or sets the area brush, which takes precedence over FillColor and the palette.</summary>
    /// <remarks>Create the brush on the UI thread. Contrast themes use system colors.</remarks>
    public Brush? FillBrush { get; init; }

    /// <summary>Gets the stroke thickness in effective pixels. Defaults to 2.</summary>
    public double StrokeThickness
    {
        get => this._strokeThickness;
        init => this._strokeThickness = double.IsFinite(value) && value > 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>Gets the fill override for ordinary lines. Null follows the chart setting.</summary>
    public ChartAreaFillMode? AreaFillMode { get; init; }

    internal Brush? StrokeBrush { get; init; }

    internal double? AreaOpacity { get; init; }

    /// <summary>Takes a snapshot of the supplied points. Equal X values are allowed.</summary>
    public LineChartSeries(string name, LineChartPoint[] points, Color? lineColor = null, Color? fillColor = null)
        : this(name, points, lineColor, fillColor, copy: true)
    {
    }

    internal LineChartSeries(string name, LineChartPoint[] points, Color? lineColor, Color? fillColor, bool copy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(points);
        var snapshot = copy ? (LineChartPoint[])points.Clone() : points;
        ChartDataPoint.ValidateKeys(snapshot, static point => point.Key, nameof(points));
        for (var index = 0; index < snapshot.Length; index++)
        {
            var point = snapshot[index];
            if (point.X is null && point.Timestamp is null)
            {
                throw new ArgumentException("Every point must have an X coordinate.", nameof(points));
            }

            this.HasPointAppearance |= point.Appearance is not null;
            if (point.Y is double value)
            {
                this.MinimumY = Math.Min(this.MinimumY, value);
                this.MaximumY = Math.Max(this.MaximumY, value);
            }
            else
            {
                this.HasGaps = true;
            }

            if (index == 0)
            {
                continue;
            }

            var previous = snapshot[index - 1];
            if (point.Timestamp.HasValue != previous.Timestamp.HasValue)
            {
                throw new ArgumentException("A series must use one X axis type.", nameof(points));
            }

            this.HasRepeatedX |= point.X == previous.X && point.Timestamp == previous.Timestamp;
            if (point.Timestamp < previous.Timestamp || point.X < previous.X)
            {
                throw new ArgumentException("Points must be ordered by ascending X coordinate.", nameof(points));
            }
        }

        this.Name = name;
        this._snapshot = snapshot;
        this.Points = Array.AsReadOnly(snapshot);
        this.LineColor = lineColor;
        this.FillColor = fillColor;
    }

    internal int SourceIndex(int index)
    {
        return this.SourceIndices?[index] ?? index;
    }
}
