// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Geometry of separate funnel stages.</summary>
public enum FunnelStageShape
{
    /// <summary>Taper toward the next smaller stage.</summary>
    Tapered = 0,

    /// <summary>Keep both edges equally wide.</summary>
    Rectangle = 1,
}
