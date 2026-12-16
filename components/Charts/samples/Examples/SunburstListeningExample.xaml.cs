// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Charts;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Examples;

public sealed partial class SunburstListeningExample : Page
{
    public HierarchyChartData Listening { get; } = new(
        new HierarchyChartNode("week", "This week",
            new("indie", "Indie",
                new("ember", "Ember", 150),
                new("atlas", "Atlas", 110),
                new("iris", "Iris", 80)),
            new("jazz", "Jazz",
                new("alto", "Alto", 140),
                new("blue", "Blue", 100)),
            new("pop", "Pop",
                new("nova", "Nova", 90),
                new("echo", "Echo", 70))));

    public SunburstListeningExample()
    {
        this.InitializeComponent();
    }
}
