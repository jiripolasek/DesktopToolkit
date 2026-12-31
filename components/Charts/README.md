# Charts

Build WinUI dashboards with charts, live graphs, meters, and gauges.

See the [package guide](src/README.md) for requirements, installation, and usage.

## Examples

Open **Charts** in the Desktop Toolkit Gallery. The standalone app in [dev/](dev/) uses the same [sample pages](samples/).
Run it from the repository root.

```powershell
dotnet run --project components/Charts/dev -c Release -p:Platform=x64
```

Open **Chart performance** to [compare rendering preferences](src/README.md#compare-modes-in-the-gallery)
on the same dataset. Start with **Scatter** and **100,000 points**. Run the
4x pan twice to compare the first pan with a repeat. The sample reports UI
update requests. For timing and allocation measurements across chart types,
use the [rendering benchmark host](tests/BENCHMARKS.md).

In **Chart palettes**, choose **Compare series** and set the count to 18.
Turn on **Repeat exactly** to compare the original six colors with adaptive cycling.

![Sunset and Papaya over three passes with markers, dashes and contrast results](docs/palette-cycling.png)

Choose **Numeric scales** and move the midpoint to see how one diverging scale
maps the same values in light and dark themes. The blank cell represents missing data.

![Two heatmaps share the Balance scale with a midpoint of zero](docs/palette-scales.png)

## Development

- [src/](src/) contains the chart controls, templates, and API documentation.
- [tests/](tests/) contains smoke checks and a standalone package consumer.
- [Test-Package.ps1](scripts/Test-Package.ps1) runs the chart smoke suite against the packed library and exercises
  a .NET 8 consumer. Its default `Aot` mode also publishes and runs .NET 10 and .NET 11 Native AOT consumers.

The Charts project checks declarations against `src/PublicAPI.Shipped.txt`
and `src/PublicAPI.Unshipped.txt`. For an upgrade check, place previous Charts
and Core packages in the same folder and fetch the corresponding release tag.
Run from the repository root with the new Charts and Core packages together.

```powershell
./components/Charts/scripts/Test-Package.ps1 -ColdRestore `
    -PackagePath artifacts/packages/JPSoftworks.DesktopToolkit.Controls.Charts.0.1.0-preview.6.nupkg `
    -PreviousPackagePath previous/JPSoftworks.DesktopToolkit.Controls.Charts.0.1.0-preview.5.nupkg
```

This checks the tagged .NET 8 consumer with its original dependencies,
then runs the same compiled app against the new runtime assets. It also
rebuilds the old source against the new package.

See the [toolkit development guide](../../eng/README.md) for build prerequisites and shared commands. Use `-TestPackage` to run the package checks.
