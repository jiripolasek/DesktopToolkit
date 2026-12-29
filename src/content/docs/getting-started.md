---
title: Getting started
description: Check the supported WinUI and .NET versions, install Desktop Toolkit Controls, and publish with Native AOT.
---

## Supported versions

The WinUI 3 packages target **.NET 8, .NET 10, and .NET 11**. Your app can run on Windows 10 version 2004 (build 19041) or later, including Windows 11.

### Windows App SDK

| What you use | Windows App SDK |
| --- | --- |
| [Controls](../components/controls/#requirements), [Charts](../components/charts/#requirements), and other WinUI controls | 1.8.260317003 or later |
| [Toast Windows](../components/toasts/#requirements), alone or alongside other packages | 2.6.5 or later |

If you reference `Microsoft.WindowsAppSDK.WinUI` directly, use version `1.8.260224000` or later for the controls, or `2.6.5` or later with Toast Windows. The [Gallery](#try-the-gallery) uses Windows App SDK `2.6.5` and .NET 11.

## Install Desktop Toolkit Controls

Run this command from your WinUI 3 app's project directory.

```powershell
dotnet add package JPSoftworks.DesktopToolkit.Controls --prerelease
```

The [Controls package](../components/controls/) includes [ColumnListView](../components/column-list-view/), Date and Time Controls, InfoLabel, KeyVisual, [Property Grid](../components/property-grid/), Searchable Flyouts, and Styles. It also includes Dialogs, Breadcrumbs Bar, and Omnibox from **preview.6** onward.

Add [Charts](../components/charts/), [Markdown](../components/markdown/), [In-App Notifications](../components/notifications/) or [Toast Windows](../components/toasts/) separately. Keep direct Toolkit references at the same version. The [package index](../packages/) lists all the individual packages.

The [new dialog API](../components/dialogs/#migrating-from-preview6), [chart markup extensions](../components/charts/#chart-markup-extensions) and [Math for Markdown](../components/markdown-math/#installation) require **preview.7** or later.

## Native AOT and trimming

The controls support Native AOT and trimming. To compile your app to native code, add these settings to the app project. The WinRT source generator uses unsafe code for its bindings.

```xml
<PropertyGroup>
  <PublishAot>true</PublishAot>
  <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
</PropertyGroup>
```

In data templates, use `x:DataType` and `x:Bind` so the compiler can resolve model properties. See the [dialog binding guidance](../components/dialogs/#native-aot) if you use runtime binding paths.

Publish a Release build for your target architecture. For example, run this from an unpackaged x64 app project with the Windows SDK and MSVC C++ tools installed.

```powershell
dotnet publish -c Release -r win-x64
```

Run the published app with its XAML and resource files in place. See the [notification packaging example](../components/notifications/#native-aot-publishing) if you distribute a self-contained app.

For [Markdown](../components/markdown/#installation) with Native AOT, use .NET 10 or 11. The optional [Mermaid extension](../components/markdown-mermaid/#installation) requires preview.6 or later. Its Jint dependency can emit [Native AOT warnings](../components/markdown-mermaid/#rendering-and-limits). Builds that treat warnings as errors can fail.

### Troubleshoot .NET 10 trimmed publishing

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

## Try a control in your app

Use a shared XAML namespace for CalendarDateRangePicker, InfoLabel, KeyVisual, and Searchable Flyouts.

```xml
xmlns:controls="using:JPSoftworks.DesktopToolkit.Controls"
```

- [Show keyboard shortcuts with KeyVisual](../components/key-visual/#quick-start)
- [Filter a native menu with Searchable Flyouts](../components/searchable-flyouts/#quick-start)

To inspect an object with the bundle, follow [Edit a coordinate with Property Grid](../components/property-grid/#quick-start). Use the same `controls` prefix for `<controls:PropertyGrid>` and import `JPSoftworks.DesktopToolkit.PropertyEditing` on the model to generate the descriptors for `SelectedObject`. Browse the [control catalog](../catalog/) for more examples.

To translate built-in prompts, labels, and accessibility text in your app, follow the [localization guide](../localization/).

## Try the Gallery

On [GitHub Releases](https://github.com/jiripolasek/DesktopToolkit/releases), find **Gallery downloads** and choose the **Portable ZIP** for your Windows PC (x64 or ARM64). Extract the entire ZIP and run `JPSoftworks.DesktopToolkit.Gallery.exe`.

Expand **Controls**, **Styles**, **Charts** or **Scenarios** in the navigation tree, or search for a sample by name.

![Gallery Home shows control cards beside the navigation tree, with Styles and Scenarios expanded.](../../assets/gallery/Home.png)

### Run the Gallery from source

Install the .NET 11 SDK, the Windows SDK and the C++ development tools on Windows. The control tests also need the .NET 8 and .NET 10 runtimes.

Open `JPSoftworks.DesktopToolkit.slnx` in Visual Studio. Choose the platform that matches your machine, set **JPSoftworks.DesktopToolkit.Gallery** as the startup project, and press F5.

## Build packages locally

To try changes from a checkout, run this command in PowerShell using the [Gallery build prerequisites](#run-the-gallery-from-source).

```powershell
./eng/Build.ps1
```

Add the checkout's `artifacts/packages` directory to your NuGet sources. In Visual Studio, go to **Tools > NuGet Package Manager > Package Manager Settings > Package Sources**. Use [source mapping and a separate package cache](../components/property-grid/#try-a-local-build) to restore the local Toolkit packages even when their version matches a published preview. Keep your regular sources enabled for other dependencies.
