// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Charts;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Examples;

public sealed partial class TreemapBudgetExample : Page
{
    public HierarchyChartData Budget { get; } = new(
        new HierarchyChartNode("city", "City budget",
            new("transport", "Transport",
                new("rail", "Rail", 28),
                new("roads", "Roads", 14),
                new("bikes", "Bikes", 6)),
            new("schools", "Schools",
                new("classes", "Classes", 20),
                new("meals", "Meals", 12)),
            new("parks", "Parks",
                new("trails", "Trails", 11),
                new("trees", "Trees", 9))));

    public TreemapBudgetExample()
    {
        this.InitializeComponent();
    }
}
