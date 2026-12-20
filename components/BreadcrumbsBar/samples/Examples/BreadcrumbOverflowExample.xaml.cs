// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class BreadcrumbOverflowExample : Page
{
    public BreadcrumbOverflowExample()
    {
        this.InitializeComponent();
        this.Trail.ItemsSource = new BreadcrumbItem[]
        {
            new("Home"), new("Projects"), new("Toolkit"), new("Components"), new("Navigation"), new("Samples"), new("Assets"),
            new("Icons"),
        };
    }

    private void Trail_ItemInvoked(object? sender, BreadcrumbItemInvokedEventArgs args)
    {
        this.Result.Text = args.Source == BreadcrumbInvocationSource.Overflow
            ? $"Selected {args.Item.Label} from the hidden ancestors."
            : $"Selected {args.Item.Label} from the visible trail.";
    }
}
