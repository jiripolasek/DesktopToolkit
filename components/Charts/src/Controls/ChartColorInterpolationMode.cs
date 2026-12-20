// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>How a heatmap chooses a color between adjacent stops.</summary>
public enum ChartColorInterpolationMode
{
    /// <summary>Blend the stop colors linearly.</summary>
    Linear = 0,

    /// <summary>Use the lower stop until the next threshold.</summary>
    Stepped = 1,

    /// <summary>Use the nearest stop. Ties use the higher stop.</summary>
    Nearest = 2,
}
