// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Color source for the gauge indicator.</summary>
public enum GaugeIndicatorColorMode
{
    /// <summary>Use the configured indicator brush.</summary>
    Fixed = 0,

    /// <summary>Use the active threshold band when available.</summary>
    ActiveBand = 1,
}
