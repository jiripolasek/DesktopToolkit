// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class BreadcrumbStandardMenuExample : Page
{
    private readonly BreadcrumbItem _workspace = new("Workspace") { HasChildren = true };

    private readonly BreadcrumbItem[] _folders =
    [
        new("Docs"),
        new("Samples"),
        new("Tests"),
    ];

    public BreadcrumbStandardMenuExample()
    {
        this.InitializeComponent();
        this.Trail.ItemsSource = new[] { this._workspace, this._folders[0] };
    }

    private void Trail_MenuOpening(object? sender, BreadcrumbMenuOpeningEventArgs args)
    {
        if (args.Source != BreadcrumbInvocationSource.Children)
        {
            return;
        }

        var current = this.Trail.ItemsSource?.LastOrDefault();
        var menu = new MenuFlyout();
        foreach (var folder in this._folders)
        {
            var entry = new RadioMenuFlyoutItem { Text = folder.Label, IsChecked = folder == current };
            entry.Click += (_, _) => args.TryInvokeItem(folder);
            menu.Items.Add(entry);
        }

        args.Flyout = menu;
    }

    private void Trail_ItemInvoked(object? sender, BreadcrumbItemInvokedEventArgs args)
    {
        this.Trail.ItemsSource = args.Item == this._workspace ? new[] { this._workspace } : new[] { this._workspace, args.Item };
    }
}
