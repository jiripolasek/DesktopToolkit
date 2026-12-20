// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;

namespace JPSoftworks.DesktopToolkit.Charts;

public sealed partial class BarChart
{
    /// <summary>Selects a category by source index.</summary>
    public bool TrySelectCategory(int index)
    {
        return ChartSelection.TrySelectCategory(this, index);
    }

    /// <summary>Selects a category by key.</summary>
    public bool TrySelectCategory(string key)
    {
        return ChartSelection.TrySelectCategory(this, key);
    }
}
