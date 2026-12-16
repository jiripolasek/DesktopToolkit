// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Charts;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Examples;

public sealed partial class FirstChartExample : Page
{
    public BarChartData Orders { get; } = new(
        ["Mon", "Tue", "Wed", "Thu", "Fri"],
        [new("Web", [36, 58, 46, 64, 82]), new("App", [22, 38, 42, 34, 56])]);

    public FirstChartExample()
    {
        this.InitializeComponent();
    }
}
