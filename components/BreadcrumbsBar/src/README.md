# Breadcrumbs Bar

Use `BreadcrumbsBar` to navigate a location hierarchy with optional root and child menus. It works independently and brings in Searchable Flyouts for its menus.

## Installation

The package targets WinUI 3 applications on .NET 8, .NET 10, and .NET 11, with Windows 10 version 2004 or later. Use Windows App SDK 1.8.260317003 or later. The Controls bundle also includes this package.

BreadcrumbsBar requires preview.6 or later. If your feed offers the package, run this command in your app project directory.

```powershell
dotnet add package JPSoftworks.DesktopToolkit.Controls.BreadcrumbsBar --prerelease
```

If the package is unavailable, build it from the toolkit checkout. Use the same build of Core and Searchable Flyouts.

```powershell
$component = ./eng/Get-Components.ps1 | Where-Object slug -eq 'breadcrumbs-bar'
./eng/Build.ps1 -ReleaseTag $component.tag
```

Configure the [local package source](../../../eng/README.md#build-and-run), then switch to your app project directory in the same PowerShell session.

```powershell
dotnet add package JPSoftworks.DesktopToolkit.Controls.BreadcrumbsBar --version $component.version
```

Declare `xmlns:controls="using:JPSoftworks.DesktopToolkit.Controls"` on the page. The default templates load automatically.

## Usage

Place the bar and a button to restore the full trail in an empty WinUI page.

```xml
<StackPanel Spacing="12">
    <controls:BreadcrumbsBar x:Name="Trail" AutomationProperties.Name="Project location" />
    <Button x:Name="Restore" Content="Restore full path" IsEnabled="False" />
</StackPanel>
```

Import `JPSoftworks.DesktopToolkit.Controls` in the page's code-behind. Add this code after `InitializeComponent()` in the page constructor.

```csharp
var path = new BreadcrumbItem[]
{
    new("Workspace"), new("Projects"), new("Desktop Toolkit"), new("Controls"),
};

Trail.ItemsSource = path;
Trail.ItemInvoked += (_, args) =>
{
    if (args.TrailIndex is int index && args.Parent is null)
    {
        Trail.ItemsSource = path[..(index + 1)];
        Restore.IsEnabled = index < path.Length - 1;
    }
};

Restore.Click += (_, _) =>
{
    Trail.ItemsSource = path;
    Restore.IsEnabled = false;
};
```

Select **Projects** to shorten the trail to **Workspace > Projects**, then **Restore full path** to return to **Controls**.

Your app owns navigation. Assign `ItemsSource` in root-to-current order after navigation succeeds. A `BreadcrumbItem` holds the display label, an optional description and icon, and the domain object in `Value`. Observable collections refresh automatically while the control is loaded. Call `Refresh()` after updating a non-observable collection in place.

Set `ChildrenProvider` to supply a segment's children on demand. Select a label to navigate to that location. Select the chevron beside it to open the child menu. The chevron points along the trail when closed and down while the menu is open. A null parent requests root locations when `IsRootMenuVisible` is enabled. Set `HasChildren` to false for leaves. When space runs out, ancestors move into the ellipsis menu. `ItemInvoked` supplies the item, where it was invoked, and the relevant trail index and parent when available.

For a visible segment or an overflow item, `TrailIndex` identifies the selected location. For a child choice, it identifies the parent. Use `Item.Value` to navigate to a root or child choice and build the updated trail from your app's hierarchy.

Left and Right move between enabled, visible buttons. Home and End focus the first and last of these in trail order. Down opens the focused segment's menu if enabled. Modified keys remain available to the host app. When a focused segment moves into overflow, focus follows it to the ellipsis and returns to the same button when it fits again, unless the user has moved on. The default root, child, and overflow buttons expose the UI Automation ExpandCollapse pattern. Their menus support filtering. Set `AreMenusWindowed` to allow menus to open outside the app window. Give the control a finite width, for example in a star-sized `Grid` column, to enable overflow.

## Child requests

Without a provider or a `MenuOpening` handler the bar displays the trail and its overflow. Child requests start on the dispatcher. Keep synchronous work short and forward the cancellation token. The control cancels requests for closed menus and discards stale results. Handle `ChildrenLoadFailed` to report errors from active requests.

Set `BreadcrumbsBar.Strings.LocationsUnavailableFormat` to include the provider's error message in the menu's failure status. The `{0}` placeholder receives the message.

## Choosing a flyout

The default `SearchableItemsFlyout` handles filtering, loading, empty results, errors, and localized announcements. It works well for folders and other lists whose size varies. For a few fixed choices, use a WinUI `MenuFlyout`. Use a `Flyout` when a menu needs a richer layout.

Handle `MenuOpening` and assign a closed `FlyoutBase` to `args.Flyout` before the handler returns. The bar anchors it to the invoking button and tracks dismissal, chevrons, and UI Automation expansion. The app supplies content, labels, placement and commands. `AreMenusWindowed` and the bar's filter strings apply to the built-in menus only.

| `args.Source` | Context |
| --- | --- |
| `Root` | Set `IsRootMenuVisible` to show the root button. |
| `Children` | `Parent` is the segment and `TrailIndex` is its zero-based index. |
| `Overflow` | `OverflowItems` contains the hidden ancestors in trail order. |

Subscribing to `MenuOpening` alone leaves a plain trail unchanged. Use `BreadcrumbItem.HasChildren` to control each child button.

| `HasChildren` | When the child button appears |
| --- | --- |
| `null` (default) | A `ChildrenProvider` is set. |
| `true` | A provider or a `MenuOpening` handler is set. |
| `false` | Never. The location is a leaf. |

Set `args.Cancel = true` to skip this opening, including any provider request. Otherwise, leaving `args.Flyout` null uses the default searchable menu. It loads roots and children from `ChildrenProvider`, or shows the empty state if no provider is set. Supplying a flyout skips that request.

To add a custom root picker and a standard overflow menu to the example above, import `Microsoft.UI.Xaml.Controls` and append this code to the constructor.

```csharp
Trail.IsRootMenuVisible = true;
Trail.ItemInvoked += (_, args) =>
{
    if (args.Source == BreadcrumbInvocationSource.Root)
    {
        Trail.ItemsSource = new[] { args.Item };
        Restore.IsEnabled = true;
    }
};

Trail.MenuOpening += (_, args) =>
{
    if (args.Source == BreadcrumbInvocationSource.Root)
    {
        var button = new Button { Content = "Go to Workspace" };
        button.Click += (_, _) => args.TryInvokeItem(path[0]);
        args.Flyout = new Flyout { Content = button };
    }
    else if (args.Source == BreadcrumbInvocationSource.Overflow)
    {
        var menu = new MenuFlyout();
        foreach (var ancestor in args.OverflowItems)
        {
            var entry = new MenuFlyoutItem { Text = ancestor.Label };
            entry.Click += (_, _) => args.TryInvokeItem(ancestor);
            menu.Items.Add(entry);
        }

        args.Flyout = menu;
    }
};
```

Call `TryInvokeItem` from a selection handler to dismiss the supplied flyout and raise `ItemInvoked` with the usual source, parent, and index. It returns false for a closed or superseded menu, or if the supplied flyout cancels `Closing`. A canceled close allows a retry while the original menu remains valid. Rebuilding the trail, invalidating the menu through overflow, or disabling the bar retires the selection even when the flyout stays visible. For overflow, pass the original item from `OverflowItems`. To reuse a flyout, use the current opening's arguments and detach old selection handlers.

Explore [basic navigation](../samples/Examples/BreadcrumbNavigationExample.xaml.cs), [overflow](../samples/Examples/BreadcrumbOverflowExample.xaml), [asynchronous loading](../samples/Examples/BreadcrumbAsyncExample.xaml.cs), and [styling](../samples/Examples/BreadcrumbStylingExample.xaml) in the Gallery. There are also separate examples for the [default searchable menu](../samples/Examples/BreadcrumbSearchableMenuExample.xaml.cs), a [standard MenuFlyout](../samples/Examples/BreadcrumbStandardMenuExample.xaml.cs), and a [custom root picker](../samples/Examples/BreadcrumbCustomFlyoutExample.xaml.cs).

## Editable address bar

To edit the current location, install [Omnibox](../../Omnibox/src/README.md#editable-address-bar) and put the bar directly in `Omnibox.DisplayContent`. The two packages share the same XAML namespace. See the [combined sample](../../Omnibox/samples/Examples/AddressBarExample.xaml).

## Styling

The default template uses WinUI theme resources and standard button focus visuals. Set background, border, corner radius, or padding on the control or through a style.

| Hook | Target |
| --- | --- |
| `BreadcrumbsBar.ItemButtonStyle` | Buttons that invoke trail locations |
| `BreadcrumbsBar.MenuButtonStyle` | Root, child, and overflow menu buttons |
| `BreadcrumbsBar.ItemTemplate` | The `BreadcrumbItem` displayed inside a trail button |

`MenuButtonStyle` styles the buttons that open the menus. Use [`MenuOpening`](#choosing-a-flyout) to change the flyout itself.

For example, define this resource in the page and assign it to `BreadcrumbsBar.ItemButtonStyle`.

```xml
<Style x:Key="PathItemButtonStyle"
       TargetType="Button"
       BasedOn="{StaticResource SubtleButtonStyle}">
    <Setter Property="MaxWidth" Value="160" />
    <Setter Property="Padding" Value="8,4" />
</Style>
```

The trail measures the styled buttons, including an auto-sized overflow button, when deciding what fits.

### Custom control templates

- For `BreadcrumbsBar`, supply a horizontal `StackPanel` named `PART_Trail` and a `PART_Viewport` whose actual width is the space available for the trail and overflow button. Use `controls:BreadcrumbMenuButton` for `PART_OverflowButton` inside that viewport and for `PART_RootButton` to expose the roots menu. This button keeps the UI Automation ExpandCollapse pattern and accepts styles targeting `Button`. A plain `Button` supports invocation only.

Give the control an accessible name. Keep the interactive parts focusable when replacing templates.

## Native AOT

The package ships compiled XAML and resources. Generated binding metadata supports these properties in custom templates.

| Model | Properties available to `{Binding}` |
| --- | --- |
| `BreadcrumbItem` | `Label`, `Description`, `IconSource`, `HasChildren`, `Value` |

Use typed `x:Bind` for other properties. If a runtime binding traverses an app model supplied in `Value`, the app must supply its binding metadata. The [package check](../scripts/Test-Package.ps1) exercises the templates and item bindings in a native executable.

## Localization

Default menus announce the filter when it receives focus and the button name when focus returns to it. Supply localized labels for your breadcrumb items.

Copy the keys you want to translate to `Strings/<locale>/JPSoftworks.DesktopToolkit.BreadcrumbsBar.resw` in your app. The library falls back to its bundled English strings. Existing instances refresh when `ToolkitLocalization.InvalidateStringResources()` runs or the shared loader changes. [English resource template](Strings/en-US/JPSoftworks.DesktopToolkit.BreadcrumbsBar.resw) | [Toolkit localization guide](../../../README.md#localize-the-controls)

Set `BreadcrumbsBar.Strings` for wording specific to one instance. Clear the property to restore toolkit resources. Keep `{0}` in `ChildrenOf` for the parent label and in `MatchingLocations` for the result count.
