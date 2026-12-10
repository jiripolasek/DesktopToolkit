# WinUI Styles

Apply opt-in styles to built-in WinUI 3 controls.

## Requirements

- Windows 10 version 2004 (build 19041) or later
- A WinUI 3 app targeting .NET 8 or later
- Windows App SDK 1.8.260317003 or later

### .NET 10 trimmed publishing

If a trimmed .NET 10 publish reports `IL2081` in Windows SDK projection code,
add this property to your app's project before restore.

```xml
<PropertyGroup>
  <WindowsSdkPackageMinimumRevision>87</WindowsSdkPackageMinimumRevision>
</PropertyGroup>
```

This sets the minimum projection revision for your app's Windows target. If your SDK still selects an
older revision or your app already pins `WindowsSdkPackageVersion`, set that property to the matching
revision 87 or later, such as `10.0.19041.87` for Windows 19041. Use one projection setting per project.
Remove the workaround once your SDK selects a fixed projection by default.

## Installation

For a local preview, run `./eng/Build.ps1` from the toolkit checkout and add `artifacts/packages` to your NuGet sources.
Keep your regular sources enabled for dependencies.

Run this command from your WinUI app project directory.

```powershell
dotnet add package JPSoftworks.DesktopToolkit.Styles --version 0.1.0-preview.4
```

## Usage

### Pill search box

`PillSearchBoxStyle` gives an `AutoSuggestBox` a pill shape and places its magnifier before the text. It uses the control's built-in clear button and query and suggestion events.

Add the dictionary to your app's merged dictionaries after `XamlControlsResources`.

```xml
<ResourceDictionary Source="ms-appx:///JPSoftworks.DesktopToolkit.Styles/Themes/PillSearchBoxStyle.xaml" />
```

Apply the style to an `AutoSuggestBox` and set its query icon.

```xml
<AutoSuggestBox Style="{StaticResource PillSearchBoxStyle}"
                Header="Search settings"
                PlaceholderText="Find a setting"
                QueryIcon="Find" />
```

Open **Styles > Pill search box** in the Desktop Toolkit Gallery to try the style and view the XAML that adds it to an app.

### Store navigation view

`StoreNavigationViewStyle` gives a `NavigationView` the 72-pixel left rail used by Microsoft Store. Each item shows its icon above a short label. Selecting an item hides the label and centers the accent-colored icon beside the selection indicator.

Use a local build of the Styles package for this example. Merge the dictionary after `XamlControlsResources` in your app or in the resources of the page that uses the rail.

```xml
<ResourceDictionary Source="ms-appx:///JPSoftworks.DesktopToolkit.Styles/Themes/StoreNavigationViewStyle.xaml" />
```

Apply the style to a `NavigationView` with a flat list of destinations. Give each item an `Icon` and a short text `Content`. Use `FooterMenuItems` for destinations that belong at the bottom of the rail.

```xml
<NavigationView Style="{StaticResource StoreNavigationViewStyle}">
    <NavigationView.MenuItems>
        <NavigationViewItem Content="Home" Icon="Home" IsSelected="True" />
        <NavigationViewItem Content="Apps" Icon="AllApps" />
    </NavigationView.MenuItems>
    <NavigationView.FooterMenuItems>
        <NavigationViewItem Content="Library" Icon="Library" />
    </NavigationView.FooterMenuItems>
    <Frame x:Name="ContentFrame" />
</NavigationView>
```

Open **Styles > Store navigation view** in the Desktop Toolkit Gallery to try the rail.
