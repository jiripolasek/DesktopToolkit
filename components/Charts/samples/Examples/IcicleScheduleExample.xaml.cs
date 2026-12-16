// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Charts;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Examples;

public sealed partial class IcicleScheduleExample : Page
{
    public HierarchyChartData Schedule { get; } = new(
        new HierarchyChartNode("day", "Conference",
            new("design", "Design",
                new("type", "Type", 75),
                new("color", "Color", 60)),
            new("code", "Code",
                new("xaml", "XAML", 60),
                new("tools", "Tools", 45)),
            new("data", "Data",
                new("charts", "Charts", 45),
                new("models", "Models", 30))));

    public IcicleScheduleExample()
    {
        this.InitializeComponent();
    }
}
