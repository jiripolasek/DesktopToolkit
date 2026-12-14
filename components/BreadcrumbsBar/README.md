# Breadcrumbs Bar

Use `BreadcrumbsBar` to navigate a location hierarchy with optional root and child menus. It works independently and brings in Searchable Flyouts for its menus.

The [Gallery examples](samples/Examples) cover navigation, overflow, searchable and standard menus, a custom workspace picker, asynchronous loading, styling, and [breadcrumb layouts](samples/Examples/BreadcrumbsExample.xaml). See the [editable address bar](../Omnibox/samples/Examples/AddressBarExample.xaml) for integration with Omnibox.

![The Gallery shows a full project trail and a narrower trail with hidden ancestors behind an ellipsis.](art/trail-and-overflow.png)

The [component guide](src/README.md) covers installation, usage, styling, accessibility, and localization.

The [control tests](tests) run against the component project. The [package check](scripts/Test-Package.ps1) publishes the same tests as an isolated Native AOT consumer and checks the restored dependencies. Pass `-PublishOnly` to run the executable separately in Windows Sandbox.
