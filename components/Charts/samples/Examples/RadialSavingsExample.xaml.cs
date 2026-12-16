// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Charts;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Examples;

public sealed partial class RadialSavingsExample : Page
{
    public RadialGaugeBand[] Goals { get; } =
    [
        new(0, 500, default, "Getting started"),
        new(500, 1000, default, "At least halfway"),
        new(1000, 1200, default, "Goal reached"),
    ];

    public RadialSavingsExample()
    {
        this.InitializeComponent();
    }
}
