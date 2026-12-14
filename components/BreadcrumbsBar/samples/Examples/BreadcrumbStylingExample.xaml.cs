// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class BreadcrumbStylingExample : Page
{
    private readonly BreadcrumbItem _reference = new("API reference")
    {
        IconSource = new FontIconSource { Glyph = "\uE8A5", FontSize = 16 },
    };

    private readonly BreadcrumbItem[] _versions =
    [
        new("Version 3") { HasChildren = false },
        new("Version 2") { HasChildren = false },
        new("Version 1") { HasChildren = false },
    ];

    public BreadcrumbStylingExample()
    {
        this.InitializeComponent();
        this.Trail.ItemsSource = new[] { this._reference, this._versions[0] };
        this.Trail.ChildrenProvider = (_, _) => Task.FromResult<IReadOnlyList<BreadcrumbItem>>(this._versions);
    }

    private void Trail_ItemInvoked(object? sender, BreadcrumbItemInvokedEventArgs args)
    {
        this.Trail.ItemsSource = args.Item == this._reference ? new[] { this._reference } : new[] { this._reference, args.Item };
    }
}
