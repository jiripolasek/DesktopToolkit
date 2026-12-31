// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Pages;

public sealed partial class ChartPerformancePage : Page
{
    public ChartPerformancePage()
    {
        this.InitializeComponent();
        this.PerformanceCard.UseEmbeddedSource(typeof(Examples.ChartPerformanceExample));
    }
}
