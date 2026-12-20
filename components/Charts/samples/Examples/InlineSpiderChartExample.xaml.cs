// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Examples;

public sealed partial class InlineSpiderChartExample : Page
{
    public static readonly DependencyProperty ReliabilityProperty = DependencyProperty.Register(
        nameof(Reliability), typeof(double), typeof(InlineSpiderChartExample), new PropertyMetadata(68d));

    public double Reliability
    {
        get => (double)this.GetValue(ReliabilityProperty);
        set => this.SetValue(ReliabilityProperty, value);
    }

    public InlineSpiderChartExample()
    {
        this.InitializeComponent();
    }
}
