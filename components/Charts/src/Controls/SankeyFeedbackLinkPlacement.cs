// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Where Sankey links that close a cycle return to their targets.</summary>
public enum SankeyFeedbackLinkPlacement
{
    /// <summary>Balance the returning flow above and below the nodes.</summary>
    Auto = 0,

    /// <summary>Place all returning flows above the nodes.</summary>
    Above = 1,

    /// <summary>Place all returning flows below the nodes.</summary>
    Below = 2,
}
