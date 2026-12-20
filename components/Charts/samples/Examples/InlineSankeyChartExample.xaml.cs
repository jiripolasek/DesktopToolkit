// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Examples;

public sealed partial class InlineSankeyChartExample : Page
{
    public static readonly DependencyProperty ResolvedRequestsProperty = DependencyProperty.Register(
        nameof(ResolvedRequests), typeof(double), typeof(InlineSankeyChartExample), new PropertyMetadata(68d));

    public double ResolvedRequests
    {
        get => (double)this.GetValue(ResolvedRequestsProperty);
        set => this.SetValue(ResolvedRequestsProperty, value);
    }

    public InlineSankeyChartExample()
    {
        this.InitializeComponent();
    }
}
