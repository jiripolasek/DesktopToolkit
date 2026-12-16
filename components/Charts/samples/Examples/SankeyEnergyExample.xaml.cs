// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Charts;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Examples;

public sealed partial class SankeyEnergyExample : Page
{
    public SankeyChartData Energy { get; } = new(
        [
            new("wind", "Wind"), new("solar", "Solar"), new("hydro", "Hydro"),
            new("homes", "Homes"), new("offices", "Offices"), new("transit", "Transit"),
        ],
        [
            new("wind", "homes", 310), new("wind", "offices", 120),
            new("solar", "homes", 140), new("solar", "offices", 190),
            new("hydro", "offices", 60), new("hydro", "transit", 180),
        ]);

    public SankeyEnergyExample()
    {
        this.InitializeComponent();
    }
}
