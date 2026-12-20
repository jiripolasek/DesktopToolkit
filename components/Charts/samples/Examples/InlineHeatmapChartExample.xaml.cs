// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Examples;

public sealed partial class InlineHeatmapChartExample : Page
{
    public static readonly DependencyProperty NoonLoadProperty = DependencyProperty.Register(
        nameof(NoonLoad), typeof(double), typeof(InlineHeatmapChartExample), new PropertyMetadata(68d));

    public double NoonLoad
    {
        get => (double)this.GetValue(NoonLoadProperty);
        set => this.SetValue(NoonLoadProperty, value);
    }

    public InlineHeatmapChartExample()
    {
        this.InitializeComponent();
    }
}
