// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Controls;

public static class ChartSampleLayout
{
    public static Thickness PagePadding(double width)
    {
        return width < 720 ? new(16, 16, 16, 40) : new(32, 20, 32, 40);
    }
}
