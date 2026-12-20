// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class BreadcrumbSearchableMenuExample : Page
{
    private readonly BreadcrumbItem _docs = new("Docs");

    private readonly BreadcrumbItem[] _topics = new[]
    {
        "Navigation", "Accessibility", "Animations", "Brushes", "Collections", "Commands", "Controls", "Data binding", "Dialogs",
        "Fonts", "Icons", "Images", "Input", "Layout", "Localization", "Media", "Menus", "Notifications", "Printing", "Scrolling",
        "Styles", "Text", "Themes", "Windows",
    }.Select(name => new BreadcrumbItem(name) { HasChildren = false }).ToArray();

    public BreadcrumbSearchableMenuExample()
    {
        this.InitializeComponent();
        this.Trail.ItemsSource = new[] { this._docs, this._topics[0] };
        this.Trail.ChildrenProvider = (_, _) => Task.FromResult<IReadOnlyList<BreadcrumbItem>>(this._topics);
    }

    private void Trail_ItemInvoked(object? sender, BreadcrumbItemInvokedEventArgs args)
    {
        this.Trail.ItemsSource = args.Item == this._docs ? new[] { this._docs } : new[] { this._docs, args.Item };
    }
}
