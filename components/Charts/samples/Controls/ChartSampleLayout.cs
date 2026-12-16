// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Controls;

public static class ChartSampleLayout
{
    public static Thickness PagePadding(double width) => width < 720 ? new(16, 16, 16, 40) : new(32, 20, 32, 40);

    public static Thickness HeaderPadding(double width) => PagePadding(width) with { Bottom = 0 };

    public static Thickness BodyPadding(double width) => PagePadding(width) with { Top = 12 };
}
