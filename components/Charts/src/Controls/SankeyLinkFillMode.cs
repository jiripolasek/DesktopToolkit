// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Determines the fill of Sankey links without an explicit brush.</summary>
public enum SankeyLinkFillMode
{
    /// <summary>Uses the source node brush.</summary>
    Source = 0,

    /// <summary>Uses the target node brush.</summary>
    Target = 1,

    /// <summary>Blends the colors at the two attachment midpoints. Falls back to the source brush if either color is unavailable.</summary>
    Gradient = 2,
}
