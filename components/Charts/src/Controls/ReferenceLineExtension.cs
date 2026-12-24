// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Markup;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Creates a <see cref="ChartAxisReferences"/> snapshot with one numeric or time reference line.</summary>
/// <exception cref="ArgumentException">XAML loading fails if both Value and Timestamp are set.</exception>
/// <exception cref="ArgumentOutOfRangeException">XAML loading requires a finite Value when Timestamp is omitted.</exception>
/// <exception cref="FormatException">Timestamp is not an ISO 8601 date and time with an explicit offset.</exception>
[MarkupExtensionReturnType(ReturnType = typeof(ChartAxisReferences))]
public sealed partial class ReferenceLineExtension : MarkupExtension
{
    /// <summary>Gets or sets the finite coordinate on a numeric axis. Omit for a time axis.</summary>
    public double Value { get; set; } = double.NaN;

    /// <summary>Gets or sets the time coordinate, such as 2026-12-21T09:00Z or 2026-12-21T10:00+01:00.</summary>
    public string? Timestamp { get; set; }

    /// <summary>Gets or sets the optional text beside the line.</summary>
    public string? Label { get; set; }

    /// <summary>Gets or sets the pen for the line. Null uses the default reference line style.</summary>
    public ChartPen? Pen { get; set; }

    /// <inheritdoc/>
    protected override object ProvideValue()
    {
        var line = ChartMarkFactory.Line(this.Value, ChartValueParser.OptionalTimestamp(this.Timestamp), this.Label, this.Pen);
        return new ChartAxisReferences(lines: (ChartReferenceLine[])[line]);
    }
}
