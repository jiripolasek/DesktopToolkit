// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Behaviors shared by charts in an interaction group.</summary>
[Flags]
public enum ChartInteractionLinks
{
    /// <summary>Keep interactions local.</summary>
    None = 0,

    /// <summary>Copy committed selection by key.</summary>
    Selection = 1,

    /// <summary>Highlight the corresponding series.</summary>
    Highlight = 2,

    /// <summary>Inspect the corresponding measurement.</summary>
    Inspection = 4,

    /// <summary>Share all three interactions.</summary>
    All = Selection | Highlight | Inspection,
}
