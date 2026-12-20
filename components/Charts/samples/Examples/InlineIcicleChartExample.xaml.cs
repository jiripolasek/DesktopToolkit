// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Examples;

public sealed partial class InlineIcicleChartExample : Page
{
    public static readonly DependencyProperty TestingHoursProperty = DependencyProperty.Register(
        nameof(TestingHours), typeof(double), typeof(InlineIcicleChartExample), new PropertyMetadata(68d));

    public double TestingHours
    {
        get => (double)this.GetValue(TestingHoursProperty);
        set => this.SetValue(TestingHoursProperty, value);
    }

    public InlineIcicleChartExample()
    {
        this.InitializeComponent();
    }
}
