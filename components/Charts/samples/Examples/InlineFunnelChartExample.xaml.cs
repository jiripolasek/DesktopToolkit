// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Examples;

public sealed partial class InlineFunnelChartExample : Page
{
    public static readonly DependencyProperty ActivationsProperty = DependencyProperty.Register(
        nameof(Activations), typeof(double), typeof(InlineFunnelChartExample), new PropertyMetadata(68d));

    public double Activations
    {
        get => (double)this.GetValue(ActivationsProperty);
        set => this.SetValue(ActivationsProperty, value);
    }

    public InlineFunnelChartExample()
    {
        this.InitializeComponent();
    }
}
