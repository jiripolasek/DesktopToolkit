// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>
/// Describes one slice in a <see cref="DoughnutGraph"/>.
/// </summary>
public sealed record DoughnutGraphSeries(string Name, Color Color)
{
    private double _offset;

    /// <summary>Gets the permanent outward displacement in effective pixels.</summary>
    public double Offset
    {
        get => this._offset;
        init => this._offset = double.IsFinite(value) && value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>Gets the slice palette, color, fill opacity and hollow outline overrides.</summary>
    public ChartAppearance? Appearance { get; init; }

    /// <summary>Gets the stable series identity across snapshots.</summary>
    public string? Key { get; init; }
}
