# JPSoftworks Desktop Toolkit - Charts

Build WinUI 3 dashboards that show comparisons, trends, and live activity with interactive charts, gauges, and usage meters.

This package is part of the [JPSoftworks Desktop Toolkit](https://desktoptoolkit.jiripolasek.com/).

## Package Contents

The chart and indicator controls share a XAML namespace.

- `JPSoftworks.DesktopToolkit.Charts`
    - `BarChart`, `LineChart`, `ScatterChart`, `SpiderChart`, and `HeatmapChart` for comparisons and trends.
    - `BarSeries` and `BarItem` for declaring bars and binding individual values in XAML.
    - `LineSeries` and `LinePoint` for declaring numeric or time-based lines and binding individual points in XAML.
    - `ScatterSeries` and `ScatterPoint` for declaring X/Y coordinates and binding marker styles in XAML.
    - `SpiderSeries`, `SpiderPoint`, `HeatmapRow` and `HeatmapCell` for profiles and grids.
    - `FunnelStage`, `FunnelSeries`, `SankeyNode`, `SankeyLink` and `HierarchyNode` for flows and trees.
    - `LiveSeries`, `DoughnutSlice`, `UsageSegment` and `GaugeBand` for live graphs, proportions and indicators.
    - `SankeyChart`, `FunnelChart`, `TreemapChart`, `IcicleChart`, and `SunburstChart` for flows and hierarchies.
    - `LiveAreaGraph` and `DoughnutGraph` for changing values and proportions.
    - `VerticalUsageBar` and `RadialGauge` for meters and gauges.
    - `ChartLegendView` and `LineChartOverview` for legends and navigation.
    - `ChartBrush`, `ChartPen`, `ChartDashStyle`, and `ChartMarker` for fills, strokes, patterns, and point symbols.
    - `ChartAxis` for bound axis settings and `ChartLabel` for formatted captions.

Set `Palette`, `SelectionMode` and `SelectionEffect` directly in XAML or a style.
Combine `ChartSelectionEffect` flags to add an outline. Choose `HoverEffect` and `LegendHoverEffect` independently.
Use `LegendPlacement` and `LegendLayout` on series legends, including usage bars. Replace `ShowGrid` with `GridLineVisibility`. Leave `AnimationMode` at `System` to follow Windows.
Use `SelectedItem` and `SelectionChanged` for chart items, including individual Sankey links.
Read `Points` in inspectors and context menus for typed identities. Use `ChartValueFormatter` to customize captions, readouts, legend values and accessible text.
For a line chart's X range, use `SelectedRange` and `RangeSelectionChanged`.
Use [markup extensions](https://desktoptoolkit.jiripolasek.com/components/charts/#chart-markup-extensions) to set chart values and styles in XAML. Share a `ChartPaletteMap` to give the same series a consistent color across charts.

## Large datasets

Keep the same data snapshot while panning or zooming. Rendering preferences
require a build newer than the published preview.7 package. Start with the
default `Auto`. Try `charts:ChartRendering.Preference="PreferPerformance"`
on a chart you navigate frequently, or `PreferMemory` to reduce optional caching.
See [Rendering preferences](https://desktoptoolkit.jiripolasek.com/components/charts/#rendering-preferences)
for a 100,000-point scatter example and a repeatable Gallery comparison.

## Upgrading

When you upgrade from preview.7, existing charts default to `Auto` without
changes to your XAML. Scatter markers now clip at the plot edge. Automatic
bounds leave room for marker outlines. Explicit limits and requested
viewports receive no extra padding.

From preview.6, check charts with many series. `Default`, `Sunset` and `Papaya` now have six base colors. Built-in categorical palettes vary lightness on later passes. Use `PaletteCycleMode="Repeat"` to repeat the new base colors or [set the palette index explicitly](https://desktoptoolkit.jiripolasek.com/components/charts/#color-palettes) to keep the old cycle.

From preview.5, rebuild consumers after [migrating the selection and appearance settings](https://desktoptoolkit.jiripolasek.com/components/charts/#migrating-from-preview5).

## Documentation

See the full guide for requirements, installation, and usage examples. [Charts guide](https://desktoptoolkit.jiripolasek.com/components/charts/)

## .NET 10 trimmed publishing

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

## Licence

Licensed under the [Apache License 2.0](https://www.apache.org/licenses/LICENSE-2.0).

Third-party notices are included in the package's `licenses` directory.
