// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Examples;

public sealed partial class InlineRadialGaugeExample : Page
{
    public static readonly DependencyProperty UtilizationProperty = DependencyProperty.Register(
        nameof(Utilization), typeof(double), typeof(InlineRadialGaugeExample), new PropertyMetadata(68d));

    public double Utilization
    {
        get => (double)this.GetValue(UtilizationProperty);
        set => this.SetValue(UtilizationProperty, value);
    }

    public InlineRadialGaugeExample()
    {
        this.InitializeComponent();
    }
}
