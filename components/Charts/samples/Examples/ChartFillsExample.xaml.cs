// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Examples;

public sealed partial class ChartFillsExample : Page
{
    public static readonly DependencyProperty AreaOpacityProperty = DependencyProperty.Register(
        nameof(AreaOpacity), typeof(double), typeof(ChartFillsExample), new PropertyMetadata(65d));

    public double AreaOpacity
    {
        get => (double)this.GetValue(AreaOpacityProperty);
        set => this.SetValue(AreaOpacityProperty, value);
    }

    public ChartFillsExample()
    {
        this.InitializeComponent();
    }

    private double ToOpacity(double percent)
    {
        return percent / 100;
    }
}
