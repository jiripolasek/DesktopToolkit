// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>A snapshot of line series sharing a numeric or time X axis.</summary>
public sealed class LineChartData
{
    private readonly Lazy<LineChartStack?> _stack;

    /// <summary>Gets the series in drawing and legend order.</summary>
    public IReadOnlyList<LineChartSeries> Series { get; }

    /// <summary>Gets whether the X axis represents timestamps.</summary>
    public bool IsTimeBased { get; }

    /// <summary>Gets the earliest and latest X values. Null indicates fewer than two distinct X values.</summary>
    public LineChartViewport? Extent { get; }

    internal long TimeOriginTicks { get; }

    internal LineChartStack? Stack => this._stack.Value;

    /// <summary>Takes a snapshot of the series. Each series can have its own X coordinates.</summary>
    public LineChartData(LineChartSeries[] series)
    {
        ArgumentNullException.ThrowIfNull(series);

        var snapshot = (LineChartSeries[])series.Clone();
        (this.Extent, this.IsTimeBased, this.TimeOriginTicks) = Measure(snapshot);
        ChartDataPoint.ValidateKeys(snapshot, static item => item.Key, nameof(series));
        this.Series = Array.AsReadOnly(snapshot);
        this._stack = new Lazy<LineChartStack?>(() => this.Series.Count == 0 ? null : LineChartStack.Create(this));
    }

    /// <summary>Returns a snapshot with more samples in one trace. All other traces are shared.</summary>
    public LineChartData AppendPoints(int seriesIndex, params LineChartPoint[] points)
    {
        ArgumentNullException.ThrowIfNull(points);
        ArgumentOutOfRangeException.ThrowIfNegative(seriesIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(seriesIndex, this.Series.Count);
        var series = this.Series.ToArray();
        var trace = series[seriesIndex];
        series[seriesIndex] = new LineChartSeries(trace.Name, [.. trace.Points, .. points], trace.LineColor, trace.FillColor, copy: false)
        {
            Key = trace.Key,
            StrokeBrush = trace.StrokeBrush,
            AreaOpacity = trace.AreaOpacity,
            Pen = trace.Pen,
            Marker = trace.Marker,
            Appearance = trace.Appearance,
            StrokeThickness = trace.StrokeThickness,
            Fill = trace.Fill,
            FillBrush = trace.FillBrush,
            AreaFillMode = trace.AreaFillMode,
        };
        return new LineChartData(series);
    }

    internal static (LineChartViewport? Extent, bool IsTimeBased, long Origin) Measure(IEnumerable<LineChartSeries> series)
    {
        bool? timeBased = null;
        var origin = long.MaxValue;
        var last = long.MinValue;
        var minimum = double.PositiveInfinity;
        var maximum = double.NegativeInfinity;
        foreach (var item in series)
        {
            if (item is null)
            {
                throw new ArgumentException("Series cannot be null.", nameof(series));
            }

            if (item.Points.Count == 0)
            {
                continue;
            }

            var timestamp = item.Points[0].Timestamp;
            if (timeBased.HasValue && timeBased.Value != timestamp.HasValue)
            {
                throw new ArgumentException("All series must use the same X axis type.", nameof(series));
            }

            timeBased = timestamp.HasValue;
            if (timestamp is DateTimeOffset instant)
            {
                origin = Math.Min(origin, instant.UtcTicks);
                last = Math.Max(last, item.Points[^1].Timestamp!.Value.UtcTicks);
            }
            else
            {
                minimum = Math.Min(minimum, item.Points[0].X!.Value);
                maximum = Math.Max(maximum, item.Points[^1].X!.Value);
            }
        }

        if (timeBased == true)
        {
            var extent = origin < last
                ? new LineChartViewport(new DateTimeOffset(origin, TimeSpan.Zero), new DateTimeOffset(last, TimeSpan.Zero))
                : null;
            return (extent, true, origin);
        }

        return (minimum < maximum ? new LineChartViewport(minimum, maximum) : null, false, 0);
    }

    internal double GetX(LineChartPoint point)
    {
        return point.Timestamp is DateTimeOffset timestamp
            ? (timestamp.UtcTicks - this.TimeOriginTicks) / (double)TimeSpan.TicksPerSecond
            : point.X!.Value;
    }
}
