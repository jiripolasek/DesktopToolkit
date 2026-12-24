// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Markup;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Creates a UTC timestamp for a chart point, heatmap cell or inline mark.</summary>
/// <exception cref="FormatException">XAML loading requires an ISO 8601 date and time with Z or an explicit offset.</exception>
[MarkupExtensionReturnType(ReturnType = typeof(DateTimeOffset))]
public sealed partial class TimestampExtension : MarkupExtension
{
    /// <summary>Gets or sets the required date and time, such as 2026-01-12T09:00Z or 2026-01-12T10:00+01:00.</summary>
    public string Value { get; set; } = string.Empty;

    /// <inheritdoc/>
    protected override object ProvideValue()
    {
        return ChartValueParser.ParseTimestamp(this.Value);
    }
}
