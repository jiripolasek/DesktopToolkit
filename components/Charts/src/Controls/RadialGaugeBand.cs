// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Optional metadata supplied when creating a threshold band.</summary>
public sealed class RadialGaugeBandOptions
{
    /// <summary>Gets the stable threshold identity.</summary>
    public string? Key { get; init; }

    /// <summary>Gets the appearance overrides for this band.</summary>
    public ChartAppearance? Appearance { get; init; }
}

/// <summary>Defines a colored threshold interval in gauge value units.</summary>
public sealed class RadialGaugeBand
{
    /// <summary>Gets the optional appearance overrides for this band.</summary>
    public ChartAppearance? Appearance { get; }

    /// <summary>Gets the stable threshold identity.</summary>
    public string? Key { get; }

    /// <summary>Gets the inclusive lower bound.</summary>
    public double Minimum { get; }

    /// <summary>Gets the upper bound, included when it equals the gauge maximum.</summary>
    public double Maximum { get; }

    /// <summary>Gets the band color.</summary>
    public Color Color { get; }

    /// <summary>Gets the optional status text shown when the value is within the band.</summary>
    public string? Label { get; }

    /// <summary>Creates a band with an optional label, identity and appearance.</summary>
    public RadialGaugeBand(double minimum, double maximum, Color color, string? label, RadialGaugeBandOptions options)
        : this(minimum, maximum, color, label)
    {
        ArgumentNullException.ThrowIfNull(options);
        this.Key = options.Key;
        this.Appearance = options.Appearance;
    }

    /// <summary>Creates a band with finite, increasing bounds and an optional status label.</summary>
    public RadialGaugeBand(double minimum, double maximum, Color color, string? label = null)
    {
        if (!double.IsFinite(minimum))
        {
            throw new ArgumentOutOfRangeException(nameof(minimum));
        }

        if (!double.IsFinite(maximum) || maximum <= minimum)
        {
            throw new ArgumentOutOfRangeException(nameof(maximum), "The upper bound must be greater than the lower bound.");
        }

        this.Minimum = minimum;
        this.Maximum = maximum;
        this.Color = color;
        this.Label = label;
    }
}
