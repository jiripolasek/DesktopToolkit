// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>
/// Describes one stacked contribution in a <see cref="VerticalUsageBar"/>.
/// </summary>
public sealed record VerticalUsageBarSeries(string Name, Brush IndicatorBrush)
{
    /// <summary>Gets the stable segment identity.</summary>
    public string? Key { get; init; }

    /// <summary>Gets appearance overrides for this segment.</summary>
    public ChartAppearance? Appearance { get; init; }
}
