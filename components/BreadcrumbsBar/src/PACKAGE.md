# JPSoftworks Desktop Toolkit - Breadcrumbs Bar

Use BreadcrumbsBar to navigate a location hierarchy in WinUI 3. Supply a trail in root-to-current order.
The control provides ancestor overflow and searchable menus for roots and children.
Handle `MenuOpening` to supply a WinUI `MenuFlyout` or a custom flyout for any of these menus.

Declare `xmlns:controls="using:JPSoftworks.DesktopToolkit.Controls"` on the page.
The default template loads automatically.

```xml
<controls:BreadcrumbsBar x:Name="Trail" AutomationProperties.Name="Project location" />
```

Import `JPSoftworks.DesktopToolkit.Controls` and add this code after `InitializeComponent()` in the page constructor.

```csharp
var path = new BreadcrumbItem[] { new("Workspace"), new("Projects"), new("Design") };
Trail.ItemsSource = path;
Trail.ItemInvoked += (_, args) =>
{
    if (args.TrailIndex is int index && args.Parent is null)
    {
        Trail.ItemsSource = path[..(index + 1)];
    }
};
```

Select **Projects** to shorten the trail. In your app, update `ItemsSource` after navigation succeeds.
The bar works on its own or inside the separate Omnibox control.

[Documentation](https://desktoptoolkit.jiripolasek.com/components/breadcrumbs-bar/)

Licensed under the [Apache License 2.0](https://www.apache.org/licenses/LICENSE-2.0).
