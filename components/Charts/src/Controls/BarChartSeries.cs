// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Defines a named series with one value per category. Null values leave a gap.</summary>
public sealed class BarChartSeries
{
    /// <summary>Gets the fill that takes precedence over the existing brush or color.</summary>
    public ChartBrush? Fill { get; init; }

    /// <summary>Gets the optional appearance overrides for this series.</summary>
    public ChartAppearance? Appearance { get; init; }

    /// <summary>Gets the label used in the legend and when inspecting a bar.</summary>
    public string Name { get; }

    /// <summary>Gets or sets an optional unique key that identifies this series across data snapshots.</summary>
    public string? Key { get; init; }

    /// <summary>Gets values in category order.</summary>
    public IReadOnlyList<double?> Values { get; }

    /// <summary>Gets the series brush, or null to use the default palette.</summary>
    public Brush? Brush { get; }

    internal Brush? Stroke { get; init; }

    internal (Brush? Fill, ChartAppearance? Appearance)[]? ItemStyles { get; init; }

    /// <summary>Creates a series and takes a snapshot of its values.</summary>
    public BarChartSeries(string name, double?[] values, Brush? brush = null)
        : this(name, values, brush, copy: true)
    {
    }

    internal BarChartSeries(string name, double?[] values, Brush? brush, bool copy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(values);

        var snapshot = copy ? (double?[])values.Clone() : values;
        if (Array.Exists(snapshot, value => value.HasValue && !double.IsFinite(value.Value)))
        {
            throw new ArgumentException("Series values must be finite or null.", nameof(values));
        }

        this.Name = name;
        this.Values = Array.AsReadOnly(snapshot);
        this.Brush = brush;
    }
}
