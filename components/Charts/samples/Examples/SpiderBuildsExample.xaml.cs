// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Charts;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Examples;

public sealed partial class SpiderBuildsExample : Page
{
    public SpiderChartData Builds { get; } = new(
        [
            new("Speed", 0, 10), new("Stealth", 0, 10), new("Focus", 0, 10),
            new("Power", 0, 10), new("Armor", 0, 10), new("Stamina", 0, 10),
        ],
        [
            new("Scout", [9, 10, 7, 4, 3, 7]),
            new("Guardian", [4, 2, 6, 9, 10, 8])
            {
                Appearance = new ChartAppearance { PaletteIndex = 2 },
            },
        ]);

    public SpiderBuildsExample()
    {
        this.InitializeComponent();
    }
}
