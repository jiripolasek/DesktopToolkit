// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Markup;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Creates a <see cref="ChartAxisReferences"/> snapshot with one shaded numeric or time interval.</summary>
/// <exception cref="ArgumentException">XAML loading fails for mixed coordinate types or incomplete time or cross-axis bounds.</exception>
/// <exception cref="ArgumentOutOfRangeException">Each interval must increase. Numeric bounds must be finite.</exception>
/// <exception cref="FormatException">A timestamp is not an ISO 8601 date and time with an explicit offset.</exception>
[MarkupExtensionReturnType(ReturnType = typeof(ChartAxisReferences))]
public sealed partial class ReferenceBandExtension : MarkupExtension
{
    /// <summary>Gets or sets the finite start of a numeric interval.</summary>
    public double Start { get; set; } = double.NaN;

    /// <summary>Gets or sets the finite end of a numeric interval, greater than <see cref="Start"/>.</summary>
    public double End { get; set; } = double.NaN;

    /// <summary>Gets or sets the ISO 8601 start of a time interval, including Z or an offset such as +01:00.</summary>
    public string? StartTimestamp { get; set; }

    /// <summary>Gets or sets the ISO 8601 end of a time interval, later than <see cref="StartTimestamp"/> in UTC.</summary>
    public string? EndTimestamp { get; set; }

    /// <summary>Gets or sets the lower bound on the perpendicular numeric axis. Omit both cross bounds for a full band.</summary>
    public double? CrossMinimum { get; set; }

    /// <summary>Gets or sets the upper bound on the perpendicular numeric axis, greater than <see cref="CrossMinimum"/>.</summary>
    public double? CrossMaximum { get; set; }

    /// <summary>Gets or sets the optional text inside the band.</summary>
    public string? Label { get; set; }

    /// <summary>Gets or sets the band fill. Null uses the chart foreground.</summary>
    public ChartBrush? Fill { get; set; }

    /// <inheritdoc/>
    protected override object ProvideValue()
    {
        var band = ChartMarkFactory.Band(
            this.Start, this.End, ChartValueParser.OptionalTimestamp(this.StartTimestamp),
            ChartValueParser.OptionalTimestamp(this.EndTimestamp), this.CrossMinimum, this.CrossMaximum, this.Label, this.Fill);
        return new ChartAxisReferences(bands: (ChartReferenceBand[])[band]);
    }
}
