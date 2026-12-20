// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>How data labels remain legible on a mark.</summary>
public enum ChartLabelContrastMode
{
    /// <summary>Choose contrasting text or a backdrop for the rendering surface.</summary>
    Auto = 0,

    /// <summary>Use the chart foreground.</summary>
    Foreground = 1,

    /// <summary>Use light text.</summary>
    Light = 2,

    /// <summary>Use dark text.</summary>
    Dark = 3,
}
