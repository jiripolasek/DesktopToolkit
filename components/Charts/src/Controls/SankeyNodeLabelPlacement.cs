// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Controls the space reserved for automatically positioned Sankey node labels.</summary>
public enum SankeyNodeLabelPlacement
{
    /// <summary>Reserve space outside the first and last columns.</summary>
    OutsidePlot = 0,

    /// <summary>Use the full plot width and place labels between columns.</summary>
    BetweenNodes = 1,

    /// <summary>Center text inside the node and omit labels that cannot fit.</summary>
    InNode = 2,
}
