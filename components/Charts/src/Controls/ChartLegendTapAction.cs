// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Action for a Cartesian legend entry.</summary>
public enum ChartLegendTapAction
{
    /// <summary>Follow the chart's series selection mode.</summary>
    Auto = 0,

    /// <summary>Disable legend taps.</summary>
    None = 1,

    /// <summary>Select the series when selection is enabled.</summary>
    Select = 2,

    /// <summary>Hide or show the tapped series.</summary>
    ToggleVisibility = 3,

    /// <summary>Show only the tapped series. Tap it again to restore all series.</summary>
    Isolate = 4,
}
