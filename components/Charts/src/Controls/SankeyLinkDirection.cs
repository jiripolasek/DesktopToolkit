// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Controls the layout of a Sankey link without changing its source or target.</summary>
public enum SankeyLinkDirection
{
    /// <summary>Detect return links and self-loops automatically.</summary>
    Auto = 0,

    /// <summary>Place the source before the target. A self-loop cannot be forward.</summary>
    Forward = 1,

    /// <summary>Route the link back to an earlier column or to the same node.</summary>
    Return = 2,
}
