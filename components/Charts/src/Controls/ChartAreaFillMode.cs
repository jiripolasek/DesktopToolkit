// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Boundary used to close an area under a series.</summary>
public enum ChartAreaFillMode
{
    /// <summary>Draw only the line.</summary>
    None = 0,

    /// <summary>Fill to zero clamped to the visible range.</summary>
    Zero = 1,

    /// <summary>Fill to the lower axis limit.</summary>
    Minimum = 2,

    /// <summary>Fill to the upper axis limit.</summary>
    Maximum = 3,

    /// <summary>Fill to the chart's AreaFillBaseline clamped to the visible range.</summary>
    Baseline = 4,
}
