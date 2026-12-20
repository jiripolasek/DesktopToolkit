// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Determines how opacity varies along a Sankey link.</summary>
public enum SankeyLinkOpacityMode
{
    /// <summary>Applies LinkOpacity to the entire ribbon.</summary>
    Uniform = 0,

    /// <summary>Applies LinkEndpointOpacity at both ends and applies LinkOpacity at the center.</summary>
    FadeMiddle = 1,
}
