// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Charts;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Examples;

public sealed partial class InlineBarsExample : Page
{
    public static readonly DependencyProperty FridayOrdersProperty = DependencyProperty.Register(
        nameof(FridayOrders), typeof(double), typeof(InlineBarsExample), new PropertyMetadata(84d));

    public static readonly DependencyProperty OutlineStoreProperty = DependencyProperty.Register(
        nameof(OutlineStore), typeof(bool), typeof(InlineBarsExample), new PropertyMetadata(true));

    public double FridayOrders
    {
        get => (double)this.GetValue(FridayOrdersProperty);
        set => this.SetValue(FridayOrdersProperty, value);
    }

    public bool OutlineStore
    {
        get => (bool)this.GetValue(OutlineStoreProperty);
        set => this.SetValue(OutlineStoreProperty, value);
    }

    public InlineBarsExample()
    {
        this.InitializeComponent();
    }

    private ChartFillMode StoreMode(bool outline)
    {
        return outline ? ChartFillMode.OutlineOnly : ChartFillMode.Filled;
    }
}
