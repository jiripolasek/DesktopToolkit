// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Examples;

public sealed partial class InlineSunburstChartExample : Page
{
    public static readonly DependencyProperty BookCountProperty = DependencyProperty.Register(
        nameof(BookCount), typeof(double), typeof(InlineSunburstChartExample), new PropertyMetadata(68d));

    public double BookCount
    {
        get => (double)this.GetValue(BookCountProperty);
        set => this.SetValue(BookCountProperty, value);
    }

    public InlineSunburstChartExample()
    {
        this.InitializeComponent();
    }
}
