# JPSoftworks Desktop Toolkit - Omnibox

Use Omnibox for search, scoped commands, or editable locations in WinUI 3.
Handle free text directly or provide suggestions asynchronously.

Declare `xmlns:controls="using:JPSoftworks.DesktopToolkit.Controls"` on the page.
The default template loads automatically.

```xml
<StackPanel Spacing="8">
    <controls:Omnibox x:Name="SearchBox" AutomationProperties.Name="Search projects"
                      PlaceholderText="Search projects" />
    <TextBlock x:Name="SearchResult" AutomationProperties.LiveSetting="Polite" TextWrapping="Wrap" />
</StackPanel>
```

Add this code after `InitializeComponent()` in the page constructor.

```csharp
SearchBox.QuerySubmitted += (_, args) => SearchResult.Text = args.Text;
```

Type a project name and press Enter to display the submitted text.
Set `SuggestionProvider` to return matching `OmniboxSuggestion` items as the user types.
For an editable address bar, install the separate BreadcrumbsBar package and put a trail in `Omnibox.DisplayContent`.

[Documentation](https://desktoptoolkit.jiripolasek.com/components/omnibox/)

Licensed under the [Apache License 2.0](https://www.apache.org/licenses/LICENSE-2.0).
