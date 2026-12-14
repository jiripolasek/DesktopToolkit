// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class BreadcrumbNavigationExample : Page
{
    private readonly BreadcrumbItem[] _path = [new("Workspace"), new("Projects"), new("Desktop Toolkit"), new("Controls")];

    public BreadcrumbNavigationExample()
    {
        this.InitializeComponent();
        this.Trail.ItemsSource = this._path;
    }

    private void Trail_ItemInvoked(object? sender, BreadcrumbItemInvokedEventArgs args)
    {
        if (args.TrailIndex is int index)
        {
            this.Trail.ItemsSource = this._path[..(index + 1)];
            this.Restore.IsEnabled = index < this._path.Length - 1;
        }
    }

    private void Restore_Click(object sender, RoutedEventArgs args)
    {
        this.Trail.ItemsSource = this._path;
        this.Restore.IsEnabled = false;
    }
}
