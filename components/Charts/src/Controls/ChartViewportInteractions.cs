// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Pointer and keyboard gestures enabled on a line chart.</summary>
[Flags]
public enum ChartViewportInteractions
{
    /// <summary>No viewport gestures.</summary>
    None = 0,

    /// <summary>Pan with the mouse or keyboard.</summary>
    Pan = 1,

    /// <summary>Zoom using the wheel, pinch or keyboard.</summary>
    Zoom = 2,

    /// <summary>Drag and edit ranges when range selection is enabled.</summary>
    RangeSelection = 4,

    /// <summary>Enable panning, zooming and range gestures.</summary>
    All = Pan | Zoom | RangeSelection,
}
