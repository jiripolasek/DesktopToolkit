// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>A numeric or timestamped point. A null Y value marks a gap.</summary>
public readonly record struct LineChartPoint
{
    // Keep presence flags together instead of padding three nullable values per sample.
    private readonly double _x;
    private readonly DateTimeOffset _timestamp;
    private readonly double _y;
    private readonly bool _hasX;
    private readonly bool _hasTimestamp;
    private readonly bool _hasY;

    /// <summary>Gets the optional point key, unique within this series.</summary>
    public string? Key { get; init; }

    /// <summary>Gets appearance overrides for the marker at this sample.</summary>
    public ChartAppearance? Appearance { get; init; }

    /// <summary>Gets the numeric coordinate, or null for a timestamped point.</summary>
    public double? X => this._hasX ? this._x : null;

    /// <summary>Gets the timestamp, or null for a numeric point.</summary>
    public DateTimeOffset? Timestamp => this._hasTimestamp ? this._timestamp : null;

    /// <summary>Gets the Y value, or null to break the series at this point.</summary>
    public double? Y => this._hasY ? this._y : null;

    /// <summary>Creates a point on a numeric X axis.</summary>
    public LineChartPoint(double x, double? y)
    {
        if (!double.IsFinite(x))
        {
            throw new ArgumentOutOfRangeException(nameof(x), "X must be finite.");
        }

        this._x = x;
        this._hasX = true;
        this._y = ValidateY(y).GetValueOrDefault();
        this._hasY = y.HasValue;
    }

    /// <summary>Creates a point on a time axis.</summary>
    public LineChartPoint(DateTimeOffset timestamp, double? y)
    {
        this._timestamp = timestamp;
        this._hasTimestamp = true;
        this._y = ValidateY(y).GetValueOrDefault();
        this._hasY = y.HasValue;
    }

    private static double? ValidateY(double? y)
    {
        if (y is double value && !double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(nameof(y), "Y must be finite or null.");
        }

        return y;
    }
}
