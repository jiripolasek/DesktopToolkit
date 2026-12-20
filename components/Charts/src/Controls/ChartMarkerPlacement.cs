// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Which visible endpoints receive markers on a live graph.</summary>
public enum ChartMarkerPlacement
{
    /// <summary>Suppress endpoint markers.</summary>
    None = 0,

    /// <summary>Mark the current value.</summary>
    Last = 1,

    /// <summary>Mark the start of the visible window.</summary>
    First = 2,

    /// <summary>Mark both ends of the visible window.</summary>
    Endpoints = 3,
}
