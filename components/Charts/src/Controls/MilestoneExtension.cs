// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Markup;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Creates a <see cref="ChartMilestones"/> snapshot with one event on a numeric or time X axis.</summary>
/// <exception cref="ArgumentException">XAML loading fails for a blank label or when both X and Timestamp are set.</exception>
/// <exception cref="ArgumentOutOfRangeException">XAML loading fails for a missing X coordinate or a nonfinite numeric value.</exception>
/// <exception cref="FormatException">Timestamp is not an ISO 8601 date and time with an explicit offset.</exception>
[MarkupExtensionReturnType(ReturnType = typeof(ChartMilestones))]
public sealed partial class MilestoneExtension : MarkupExtension
{
    /// <summary>Gets or sets the finite numeric X coordinate. Omit for a time axis.</summary>
    public double X { get; set; } = double.NaN;

    /// <summary>Gets or sets the time coordinate, such as 2026-12-21T09:00Z or 2026-12-21T10:00+01:00.</summary>
    public string? Timestamp { get; set; }

    /// <summary>Gets or sets the finite Y coordinate. Null places the event at the top of the plot.</summary>
    public double? Y { get; set; }

    /// <summary>Gets or sets the required nonblank event label.</summary>
    public string Label { get; set; } = string.Empty;

    /// <summary>Gets or sets the marker style. Null uses the default milestone symbol.</summary>
    public ChartMarker? Marker { get; set; }

    /// <summary>Gets or sets the default outline brush. Null uses the chart foreground.</summary>
    /// <remarks>Without Y, this also paints the symbol and stem. With Y, set <see cref="ChartMarker.Fill"/> on Marker to fill the point.</remarks>
    public ChartBrush? Fill { get; set; }

    /// <inheritdoc/>
    protected override object ProvideValue()
    {
        var milestone = ChartMarkFactory.Milestone(
            this.X, ChartValueParser.OptionalTimestamp(this.Timestamp), this.Label, this.Y, this.Marker, this.Fill);
        return new ChartMilestones(milestone);
    }
}
