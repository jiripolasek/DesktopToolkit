## Quick start

Give a WinUI 3 app an inspector for a document. The model in this example has a three-dimensional position. The grid generates an editor for each coordinate and writes the edited vector back to the document.

In the Desktop Toolkit Gallery, choose **Property grid > Nested properties** to try editing a vector. The [Gallery example index](#gallery-examples) covers the other features, each with its own source code.

![The Nested properties example has an expanded Position row with X, Y, and Z editors and the model's coordinates below.](../../../assets/quick-starts/property-grid.png)

### Install the preview

Install the [Controls bundle](../controls/) or the standalone Property Grid package in the WinUI app. Both supply Property Editing and its C# source generator. If the document lives in a separate class library, reference [Property Editing](../property-editing/) in that library as well.

For the standalone preview, run this command from the WinUI app's project directory. The package supports .NET 8, 10, and 11 on Windows build 19041 or later.

```powershell wrap
dotnet add package {{packageId}} --prerelease
```

For a local build, run `./eng/Build.ps1 -ReleaseTag property-grid/v{{version}}` in the toolkit checkout to build the control and its dependencies. Use `controls/v{{version}}` for the bundle. Add the [local feed](../../getting-started/#build-packages-locally) and use `--version {{version}}` in place of `--prerelease`.

In `App.xaml`, add this dictionary to `ResourceDictionary.MergedDictionaries` just after `XamlControlsResources`.

```xml wrap
<ResourceDictionary Source="ms-appx:///JPSoftworks.DesktopToolkit.Controls.PropertyGrid/Themes/ThemeResources.xaml" />
```

### Edit a coordinate

Create a C# file for the document. The partial class and attribute let the generator emit the property accessors at compile time.

```csharp
using System.Numerics;
using JPSoftworks.DesktopToolkit.PropertyEditing;

[GeneratePropertySheet]
public partial class Marker
{
    public Vector3 Position { get; set; } = new(2, 3, 4);
}
```

Add the inspector to the layout of a page or window.

```xml
<controls:PropertyGrid
    xmlns:controls="using:JPSoftworks.DesktopToolkit.Controls"
    x:Name="Inspector" />
```

Keep the document on the page or window so other parts of the app can use the same object. Declare this field in its code-behind.

```csharp
private readonly Marker _marker = new();
```

After `InitializeComponent()`, assign the document.

```csharp
Inspector.SelectedObject = _marker;
```

Run the app, expand **Position**, change **X** to **12**, and press **Enter**. The model now holds `(12, 3, 4)`. To let users enter a whole value directly, [give the parent a text conversion](#editing-a-parent-as-text). To make either edit undoable, [connect the grid to the application's undo history](#connect-an-existing-undo-system).
