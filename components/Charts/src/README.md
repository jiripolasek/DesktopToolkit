# Charts

Visualize data in WinUI 3 with bar, line, scatter, spider, heatmap, Sankey, funnel, live area, doughnut, treemap, icicle,
and sunburst charts, usage meters, and radial gauges.

## Requirements

- Windows 10 version 2004 (build 19041) or later
- A WinUI 3 app targeting .NET 8 or later
- `Microsoft.WindowsAppSDK.WinUI` 1.8.260224000 or later, included in Windows App SDK 1.8.260317003

The library targets Windows SDK 10.0.19041.0 and depends on Win2D 1.4.0. Build the app for x64, x86, or ARM64.
The library is AnyCPU.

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

Run this command from your WinUI app project directory to install the latest published preview.

```powershell
dotnet add package JPSoftworks.DesktopToolkit.Controls.Charts --prerelease
```

The examples in this guide target **preview.6 or later** unless marked unreleased.
If you are upgrading from preview.5, [rebuild your consumers and update renamed properties](#migrating-from-preview5).
From preview.6, [check the colors of charts with multiple series](#color-palettes).

**Unreleased.** The new renderer works with existing chart declarations.
The [rendering preferences](#rendering-preferences) and
[Chart performance sample](#compare-modes-in-the-gallery) require a source
build. The published preview.7 package does not include `ChartRendering.Preference`.

For unreleased examples, build Charts and its dependencies from the toolkit checkout.

```powershell
$charts = ./eng/Get-Components.ps1 | Where-Object slug -eq 'charts'
./eng/Build.ps1 -ReleaseTag $charts.tag
```

Configure a [local source and isolated cache](../../PropertyGrid/src/README.md#try-a-local-build), then switch to your app project directory in the same PowerShell session.

```powershell
dotnet add package JPSoftworks.DesktopToolkit.Controls.Charts --version $charts.version
```

## Usage

Keep the standard `XamlControlsResources` in your application's resources.
The package supplies `Themes/Generic.xaml`; no manual dictionary merge is needed.
It also includes XML documentation beside the assembly for IntelliSense.

```xml
<Page
    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
    xmlns:charts="using:JPSoftworks.DesktopToolkit.Charts">
    <charts:LiveAreaGraph x:Name="Graph" Height="260" TooltipValueSuffix="%" />
</Page>
```

```csharp
using JPSoftworks.DesktopToolkit.Charts;
using Windows.UI;

Graph.HistoryDuration = TimeSpan.FromSeconds(60);
Graph.AddSeries("CPU", Color.FromArgb(255, 0, 120, 212),
    Color.FromArgb(48, 0, 120, 212));
Graph.AppendSample(42);
```

## Controls

| Control | Contract |
| --- | --- |
| [`BarChart`](#barchart) | Declare bars in XAML or bind a snapshot. Show grouped, stacked, or 100% stacked bars in either orientation. |
| [`LineChart`](#linechart) | Declare lines in XAML or bind a snapshot on a numeric or UTC time axis. Supports gaps, optional fill, stacked area, and inspection. |
| [`LineChartOverview`](#linechartoverview) | A compact navigator for panning and resizing a line chart viewport. |
| [`ScatterChart`](#scatterchart) | Declare points in XAML or bind a snapshot to compare numeric X and Y measurements. |
| [`SpiderChart`](#spiderchart) | Compare profiles across labeled dimensions with independent ranges. |
| [`HeatmapChart`](#heatmapchart) | Color a matrix of measurements or a calendar of daily activity. |
| [`SankeyChart`](#sankeychart) | Follow weighted flows, including returns and self-loops. |
| [`FunnelChart`](#funnelchart) | Compare counts and conversion through ordered stages. |
| [`TreemapChart`](#treemapchart) | Compare weighted branches as nested rectangles. |
| [`IcicleChart`](#iciclechart) | Compare weighted branches in aligned rows or columns by depth. |
| [`SunburstChart`](#sunburstchart) | Compare weighted branches by angle across concentric rings. |
| [`LiveAreaGraph`](#liveareagraph) | Append timestamped values for one or more series. Supports live scrolling, a compact sparkline presentation, and pointer or keyboard inspection. |
| [`VerticalUsageBar`](#verticalusagebar) | A `RangeBase` meter with vertical or horizontal orientation and bindable stacked contributions. |
| [`RadialGauge`](#radialgauge) | A read-only `RangeBase` gauge with a configurable arc, formatted value label, and optional threshold bands. |
| [`DoughnutGraph`](#doughnutgraph) | Bind slices or stream their values. Displays a doughnut or a filled pie with an optional responsive legend. |

See [Styling and theming](#styling-and-theming) for the style reference for each control.

Bind `Data="{x:Bind ViewModel.ChartData, Mode=OneWay}"` and raise
`INotifyPropertyChanged` when publishing a new snapshot. Snapshot constructors
copy their data arrays. Update the view model binding on the UI thread.
For large or frequently replaced series, build a snapshot off the UI thread
and bind it once per refresh. When panning or zooming, keep the same snapshot
and change the viewport so the chart can reuse work across updates.

### Declare a chart in XAML

Declaring chart data in XAML requires **preview.6 or later**.

Use the default content collection for a small chart. Bind a value or a style
with `x:Bind` and `Mode=OneWay` to update it after loading. The elements are
dependency objects. Give a regular `Binding` an explicit source because these
objects are outside the visual tree.

Inline collections reject null entries. Use a missing value for a gap.
Give each series a distinct key, and keep line and scatter point keys unique
within each series. Bar category keys and heatmap column keys identify a
whole column. Set them in one row or repeat the same key across rows.
If bindings temporarily supply conflicting keys, the affected chart clears
its plot and selection until the keys are valid again. Select the item again
after the chart recovers.

| Control | Default content | Data and styling |
| --- | --- | --- |
| `BarChart` | `Series` of `BarSeries` | Add `BarItem` children. Use `Fill`, `Stroke` and `LabelPosition`. |
| `LineChart` | `Series` of `LineSeries` | Add `LinePoint` children. Set `Stroke`, `Fill`, `Pen` and `Marker`. |
| `ScatterChart` | `Series` of `ScatterSeries` | Add `ScatterPoint` children with both coordinates. Override individual markers and fills. |
| `SpiderChart` | `Series` of `SpiderSeries` | Use at least three `SpiderPoint` children. The first series defines axis labels, bounds and formats. Give each profile the same number of points. Set `LineColor`, `Fill`, `Pen` or `Marker` on each series. |
| `HeatmapChart` | `Rows` of `HeatmapRow` | Set `ColumnLabel`, `Value`, `Timestamp` or `Color` on each `HeatmapCell`. An omitted value leaves a gap. |
| `FunnelChart` | `Stages` of `FunnelStage` | Set `Label`, `Value` and `Fill`. For cohorts, populate `FunnelChart.Series` with `FunnelSeries` containing equal-length lists of stages. Cohorts take precedence. |
| `SankeyChart` | `Nodes` of `SankeyNode` | Each node needs a unique `Key`. Nest outgoing `SankeyLink` elements with `TargetKey`, `Value` and optional `Fill`. Use `Direction` to override automatic routing for a link. |
| `TreemapChart`, `IcicleChart`, `SunburstChart` | `Nodes` of `HierarchyNode` | Set `RootLabel` to name the implicit root. Leaves supply `Value`. Branches sum their children. Use `Color` or `Appearance` for styling. |
| `DoughnutGraph` | `Slices` of `DoughnutSlice` | Set `Title`, `Value`, `Color` and `Offset`. The same slices support pie mode. |
| `VerticalUsageBar` | `Segments` of `UsageSegment` | Set `Title`, `Value` and `Fill` for stacked contributions. Bind the control's `Value` for a single reading. |
| `RadialGauge` | `Thresholds` of `GaugeBand` | Bind `Value` on the gauge. Give each band nonoverlapping `Minimum` and `Maximum` bounds, a `Color` and a `Label`. |
| `LiveAreaGraph` | `Traces` of `LiveSeries` | Set `Title`, `Color`, `FillColor`, `Pen` or `Marker`. Call `AppendSample` with one value per trace in declaration order. |

```xml
<StackPanel>
    <charts:TreemapChart Height="220" RootLabel="Storage"
                         AutomationProperties.Name="Storage by folder">
        <charts:HierarchyNode Key="media" Label="Media" Color="#138779">
            <charts:HierarchyNode Key="photos" Label="Photos" Value="24" />
            <charts:HierarchyNode Key="video" Label="Video"
                                  Value="{x:Bind VideoSize.Value, Mode=OneWay}" />
        </charts:HierarchyNode>
        <charts:HierarchyNode Key="apps" Label="Apps" Value="36" />
    </charts:TreemapChart>
    <Slider x:Name="VideoSize" Header="Video size (GB)" Value="48" />
</StackPanel>
```

Update inline properties and collections on the UI thread. Changes to inline data are
batched on the dispatcher except for live graph traces. Use stable keys for selection
or drill-down across data replacements. A non-null `Data`, `BandsSource` or
`SeriesSource` overrides the corresponding inline collection. Clearing the
source restores the latest inline definitions. The public source property
stays null during inline use.

**Unreleased.** Inline `Fill` and `Stroke` brushes follow the chart's theme
when you use `{ThemeResource}`. Try `Stroke="{ThemeResource AccentFillColorDefaultBrush}"`
on a `LineSeries` or `Fill="{ThemeResource SystemFillColorCautionBrush}"` on
a single `ScatterPoint`. Give charts with different themes their own inline
elements so each can resolve its brushes independently.

Use unique titles for named series. Supply nonnegative finite contributions
for flows, slices, segments and hierarchy leaves. If bindings temporarily
produce an invalid snapshot, such as a link with no target or overlapping
thresholds, the chart clears that snapshot and retries on the next change.

Configure `LiveAreaGraph.Traces` on the UI thread before starting a producer.
Once the traces are configured, a worker can call `AppendSample` before
`Loaded`, including from a task started in `OnNavigatedTo`. Coordinate column
changes with the producer. Changing the inline column structure clears
history so a sample cannot move to another trace.
Keep using `AddSeries` and `SetValues` for programmatically configured meters
and doughnuts. With inline content, bind each segment or slice instead.

### Chart markup extensions

**Unreleased.** Build Charts from this checkout to use these extensions and
attribute values. Existing preview.6 XAML and C# continue to work.

Use the `charts` namespace from [Usage](#usage) to set a fixed style in one
attribute. This chart marks the launch and draws a dashed target at 60
visitors. The diamond markers use the second color in the chart's palette.

```xml
<charts:LineChart Height="240" AutomationProperties.Name="Hourly visitors"
                  Palette="Vivid"
                  Milestones="{charts:Milestone X=1, Label='Launch', Fill=Teal}"
                  YAxisDefinition="{charts:Axis Minimum=0, Maximum=100,
                      References={charts:ReferenceLine Value=60, Label='Target',
                          Pen={charts:Pen Color=#C48335, DashStyle=Dashed}}}"
                  GridLinePen="{charts:Pen DashStyle=Dotted}">
    <charts:LineSeries Title="Visitors"
                       Pen="{charts:Pen Color=Teal, Thickness=3}"
                       Marker="{charts:Marker Shape=Diamond, Size=8, Fill={charts:Brush PaletteIndex=1}}">
        <charts:LinePoint Y="28" />
        <charts:LinePoint Y="47" />
        <charts:LinePoint Y="84" />
    </charts:LineSeries>
</charts:LineChart>
```

| Attribute | Result |
| --- | --- |
| `Pen="{charts:Pen DashStyle=Dotted}"` | A [ChartPen](#line-styles-with-chartpen) that inherits its color and width. |
| `DashStyle="6 2 1 2"` | A custom dash pattern in stroke widths. Use `DashStyle="Dotted"` for a preset. |
| `Marker="{charts:Marker Shape=Circle, Fill=#299AB3}"` | A circular marker with a solid fill. |
| `Marker="Diamond"` | A [ChartMarker](#marker-styles-with-chartmarker) with the specified shape. Use `Marker="None"` to hide the symbol and keep the point available for inspection. |
| `Timestamp="{charts:Timestamp Value='2026-01-12T09:00Z'}"` | A UTC `DateTimeOffset` on a `LinePoint` or `HeatmapCell`. |
| `Appearance="{charts:Appearance Fill=Teal, FillOpacity=0.5}"` | [Appearance overrides](#styling-individual-marks) for a chart, series or individual mark. |
| `Appearance="{charts:Appearance Fill={charts:Brush StartColor=Teal, EndColor=Transparent}}"` | A [ChartBrush](#area-fills-with-chartbrush) with a top-to-bottom gradient. Set `AreaFillMode` on a line chart to show the area. |
| `Palette="Sunset"` | A built-in [palette](#color-palettes) with light and dark colors. |
| `Palette="{charts:Palette Accent=#0078D4, Count=6, Kind=Ramp}"` | Six shades of blue for ordered values, generated separately for light and dark themes. |
| `YAxisDefinition="{charts:Axis Minimum=0}"` | A [ChartAxis](#bindable-axes) with an automatic upper bound. Use the corresponding axis definition property on each chart. |
| `References="{charts:ReferenceLine Value=80, Label='Budget'}"` | One numeric [reference line](#reference-lines) on a `ChartAxis`. Set `Pen` to style it. |
| `References="{charts:ReferenceBand Start=80, End=160, Label='Over budget', Fill=#D48135}"` | One shaded interval on a `ChartAxis`. |
| `Milestones="{charts:Milestone X=16, Y=84, Label='Cold start'}"` | One [milestone](#milestone-markers) on a line or scatter chart. Omit `Y` for a marker at the top. With `Y`, the point is hollow unless you set `Marker.Fill`. |
| `Viewport="10,90"` | The initial [visible X range](#zoom-and-pan) of a line chart. Use two numbers or two timestamps. |
| `Viewport="10,90,20,80"` | The initial [scatter chart](#scatter-chart) ranges, from 10 to 90 on X and 20 to 80 on Y. |
| `ValueRange="200,400"` | Both bounds of a `LiveAreaGraph` in one update, even when the new minimum exceeds the initial maximum of 100. |
| `DataLabel="LabelAndValue"` | A new label with automatic placement. The same shorthand works for Sankey `NodeLabel` and `LinkLabel`. |
| `DataLabel="{charts:Label Mode=LabelAndValue, Position=Center}"` | A [ChartLabel](#data-labels-with-chartlabel) showing the name and value at the center of the mark. |

Use finite numbers for numeric coordinates. On a line chart with a time
axis, use `Timestamp` in place of `Value` on a reference line or `X` on a
milestone. For example, `References="{charts:ReferenceLine Timestamp='2026-01-12T11:30Z', Label='Campaign launch'}"`
marks the time between two hourly readings in the Gallery's visitor chart.
Give every milestone a nonblank `Label`.

For data points, heatmap cells and inline marks, bind a `DateTimeOffset`
directly or use `{charts:Timestamp}` for literals. Both readings below are
at 09:00 UTC.

```xml
<charts:LinePoint Timestamp="{charts:Timestamp Value='2026-01-12T09:00Z'}" Y="28" />
<charts:HeatmapCell Timestamp="{charts:Timestamp Value='2026-01-12T10:00+01:00'}" Value="28" />
```

Use `StartTimestamp` and `EndTimestamp` together for a time band. This
example shades the range from 30 to 70 requests between 10:00 and 12:00 UTC.
The milestone appears at 14:00 UTC.

```xml
<charts:LineChart Data="{x:Bind RequestData}"
                  XAxisDefinition="{charts:Axis References={charts:ReferenceBand
                      StartTimestamp='2026-01-12T10:00Z', EndTimestamp='2026-01-12T12:00Z',
                      CrossMinimum=30, CrossMaximum=70, Label='API gap', Fill=#D48135}}"
                  Milestones="{charts:Milestone Timestamp='2026-01-12T15:00+01:00', Label='Media gap'}" />
```

Write timestamps as `yyyy-MM-ddTHH:mm` followed by `Z` or an explicit offset
such as `-05:00`. You can include seconds and up to seven fractional digits.
Time bounds must increase in UTC. Numeric bands and live ranges also require
two increasing bounds. Supply both `CrossMinimum` and `CrossMaximum` to limit
a band on the perpendicular numeric axis, or omit both for a full band.
For several marks or values that change, use [inline marks](#inline-marks).

Any `ChartBrush` property accepts a WinUI color such as `Teal`, `#299AB3`
or `#80299AB3`. In C#, `ChartBrush.Parse` uses WinUI on the UI thread.
Use `ChartBrush.Solid(color)` on any thread.

Use `{charts:Brush}` for extra settings. Choose one source per expression
from `Color`, a pair of `StartColor` and `EndColor`, [gradient stops](#area-fills-with-chartbrush),
or a nonnegative `PaletteIndex`. For example,
`GridLinePen="{charts:Pen Brush={charts:Brush Color=Gray, Opacity=0.5}}"`
sets a translucent grid. `Fill={charts:Brush PaletteIndex=1, Palette=Sunset}`
uses the second Sunset gradient regardless of the chart's palette.
The `Fill` and `Stroke` properties on `LineSeries` take native WinUI brushes.

Marker shapes, label modes, dash presets and built-in palette names are
case-insensitive. For example, `Marker="diamond"` and `Marker="Diamond"`
select the same shape.

Use `DashStyle="Dashed"` directly on a `LineSeries` or
`Pen="{charts:Pen DashStyle=Dashed}"` for a pen. The presets are
`Solid`, `Dashed`, `Dotted`, `DashDot` and `DashDotDot`.
For a custom pattern, separate dash and gap lengths with spaces or commas.
Quote the list inside a pen, as in `Pen="{charts:Pen DashStyle='4 2'}"`.
Lengths must be nonnegative and finite with at least one positive value.
Odd-length patterns repeat twice. Use a decimal point in patterns and ranges.
Separate the two bounds of a live range with a comma.

In `{charts:Axis}`, omit either bound or use `NaN` for automatic scaling.
When both bounds are fixed, `Minimum` must be less than `Maximum`.
`LabelOpacity` must be between 0 and 1 inclusive. A bindable `ChartAxis`
element still uses automatic bounds while bindings are out of order and
clamps finite opacity values.

Choose `Circle`, `Square`, `Diamond`, `Triangle` or `None` for markers and
`Value`, `Label`, `LabelAndValue` or `None` for labels. In `{charts:Label}`, use a positive
`FontSize` up to 4096 or omit it to inherit the chart font size.

Use any [built-in palette name](#color-palettes) in XAML. WinUI reports a
`XamlParseException` when compiled XAML contains conflicting sources, unknown
names or invalid values such as a zero pen thickness. If the message only
says the extension could not provide a value, check the extension's XML
documentation for the validation rules. For an unknown palette or dash
preset, pass the text to `ChartColorSet.Parse` or `ChartDashStyle.Parse`
in C#. The `FormatException` lists the valid names.

WinUI evaluates the extensions when it loads the XAML. For live changes,
bind the resulting property or keep a `ChartAxis` or `ChartLabel` element
with bindings on individual settings. Local series settings still take
precedence. Try changing the stroke width in **Line chart > Line styles
with ChartPen** in the Gallery.

### Inline marks

**Unreleased.** Put `ReferenceLineItem` and `ReferenceBandItem` elements
inside a `ChartAxis` to combine a target line and a shaded range. These
elements populate `ChartAxis.ReferenceItems`. Use a line or scatter chart's
`XAxisDefinition` or `YAxisDefinition`, or a bar chart's `ValueAxisDefinition`.

Line and scatter charts also accept several `MilestoneItem` elements in
`MilestoneItems`. The chart's default content still holds the series.

`ReferenceBandItem.Fill` and `MilestoneItem.Fill` accept WinUI brushes.
In XAML, use a color or a `LinearGradientBrush`. To follow the chart's theme,
use `Fill="{ThemeResource AccentFillColorDefaultBrush}"`. Give charts with
different themes separate marks and axes so each can resolve its own brush.

For a palette index, use the [single-mark extensions](#chart-markup-extensions)
with `Fill={charts:Brush PaletteIndex=1}` or set `Fill` on a C# snapshot.

This example highlights the readings at 09:00 and 11:00 and shades
latencies above 80 ms.

```xml
<charts:LineChart Height="260" AutomationProperties.Name="Hourly latency in milliseconds">
    <charts:LineChart.YAxisDefinition>
        <charts:ChartAxis Minimum="0" Maximum="120">
            <charts:ReferenceBandItem Start="80" End="120" Fill="#D48135" />
            <charts:ReferenceLineItem Value="80" Label="Budget"
                Pen="{charts:Pen Color=#D48135, DashStyle=Dashed}" />
        </charts:ChartAxis>
    </charts:LineChart.YAxisDefinition>
    <charts:LineChart.MilestoneItems>
        <charts:MilestoneItem X="9" Y="102" Label="Deploy" />
        <charts:MilestoneItem X="11" Y="48" Label="Recovery" />
    </charts:LineChart.MilestoneItems>
    <charts:LineSeries Title="Latency">
        <charts:LinePoint X="8" Y="42" />
        <charts:LinePoint X="9" Y="102" />
        <charts:LinePoint X="10" Y="91" />
        <charts:LinePoint X="11" Y="48" />
    </charts:LineSeries>
</charts:LineChart>
```

Bind `IsVisible` on a line, band or milestone to hide the whole mark,
including its label. It defaults to true. For example, given a toggle
named `ShowEvents` and a `DateTimeOffset` property named `DeployTime`, use the following items in a time chart.

```xml
<charts:LineChart.MilestoneItems>
    <charts:MilestoneItem Label="Deploy" Timestamp="{x:Bind DeployTime, Mode=OneWay}"
        IsVisible="{x:Bind ShowEvents.IsOn, Mode=OneWay}" />
    <charts:MilestoneItem Label="Review" Timestamp="{charts:Timestamp Value='2026-01-12T12:00Z'}" />
</charts:LineChart.MilestoneItems>
```

Like `LinePoint.Timestamp`, the inline `Timestamp`, `StartTimestamp` and
`EndTimestamp` properties accept nullable `DateTimeOffset` values. The
[single-mark extensions](#chart-markup-extensions) accept ISO 8601 strings
directly. Edit the collections on the UI thread. Incomplete or conflicting
bindings hide only the affected mark until corrected. An invalid
`{charts:Timestamp}` literal fails when XAML loads.

Inline marks work with both inline series and bound `Data`. A non-null
`ChartAxis.References` snapshot overrides `ReferenceItems`. A non-null
`Milestones` snapshot overrides `MilestoneItems`. Clear either
snapshot to show the latest inline values again. Editing references or
milestones preserves selected ranges and ongoing selection and zoom drags.

In the Gallery, move the visitor slider in **Line chart > Declare lines in XAML**
to see the latest milestone follow its point. In **Scatter chart > Declare
points in XAML**, move the retry point across the 80 ms budget line.

### Shared chart properties

Set appearance and interaction directly on the chart. The same dependency
properties work with inline data, bound snapshots, styles, `{Binding}` and
`{x:Bind}`.

```xml
<charts:SpiderChart
    x:Name="BuildsChart"
    Height="354"
    AutomationProperties.Name="Scout and Guardian abilities on a ten-point scale"
    Data="{x:Bind Builds}"
    Palette="{x:Bind charts:ChartPalette.Sunset}"
    SelectionMode="Single"
    SelectionEffect="Emphasize"
    LegendHoverEffect="Emphasize"
    RingCount="5"
    FillMode="Filled"
    ShowLegend="True" />
```

```csharp
BuildsChart.SelectionChanged += (_, _) =>
    Details.DataContext = BuildsChart.SelectedItem;
BuildsChart.SelectedIndex = 0;
```

Use the narrowest base type that covers the controls in a shared helper.

| Base class | Controls and capabilities |
| --- | --- |
| `ChartBase` | Charts derived from `Control` share palettes, selection, inspection, motion and context menus. |
| `ChartRangeBase` | `VerticalUsageBar` and `RadialGauge` expose the same chart settings while retaining WinUI `RangeBase` values and events. |
| `LegendChartBase` | Cartesian, spider, funnel and doughnut charts share legend placement, layout, templates and hover behavior. |
| `CartesianChartBase` | Bar, line and scatter charts share axis styling, point selection and series visibility. |
| `HierarchyChartBase` | Treemap, icicle and sunburst charts share node selection and drill-down navigation. |

For a line chart, see [Selecting measurements](#selecting-measurements)
for the distinction between item selection and the selected X range.
Use the attached `ChartInteractionGroup.Group` property to link multiple views.

### Color palettes

**Unreleased.** The expanded palettes, adaptive cycling, `ChartPaletteMap` and
theme-aware numeric scales require a build newer than preview.6.

Set `Palette` on any chart. It accepts a preset name such as `Palette="Signal"`
or a one-way binding and picks the light or dark colors automatically.

| Purpose | Presets | Base colors |
| --- | --- | --- |
| Categorical solids | `Default`, `Vivid`, `Soft`, `Earth`, `Signal` | 6 |
| Larger category sets | `Prism` | 8 |
| Categorical gradients | `Sunset`, `Papaya`, `Aurora` | 6 |
| [Ordered numeric scales](#numeric-color-scales) | `Tide`, `Balance`, `ActivityGreen` | 7, 5, 5 |

```xml
<charts:BarChart Data="{x:Bind UsageData}" Palette="{x:Bind UsageColors}" />
```

```csharp
public ChartColorSet UsageColors { get; } = ChartPalette.Vivid;
```

Built-in categorical palettes use `PaletteCycleMode="Adaptive"` by default.
They run through the base colors, then two passes with different lightness.
For a six-color palette, series 7 and 13 are variations of series 1.
Series 19 starts over. Set `PaletteCycleMode="Repeat"` to reuse the original
colors starting at series 7. Ordered, generated and custom sets always repeat
exactly. `ChartColorSet.Count` counts only base colors. For exact repeats
outside a chart, use `colors.GetColor(index % colors.Count, theme)` or pass
the same index to `CreateBrush`.

**Upgrading from preview.6** preserves the first five colors of `Default`
and the first three gradients of `Sunset` and `Papaya`. Review charts with
more series. To keep the old period, set `ChartAppearance.PaletteIndex` to
the source index modulo 5 or 3 for each series.

Open **Charts > Chart palettes** in the Gallery. **All presets** shows every
swatch. **Compare series** previews 2 to 24 series with color vision simulations,
markers and dashes. Inspect a series to see its colors and contrast. The minimum
checks the original colors at both gradient endpoints against the displayed
surface. Check labels, outlines and adjacent colors in your app too.
In **Chart examples**, choose a palette above either column,
or click its swatches to generate gradients from an accent color. **Jump to
chart** moves to a specific pair. **Palette code** copies the two color
assignments for your own charts. **Reset comparison** restores Sunset and Papaya.
Under **Appearance**, try marker shapes, borders or labels. **Mix fills and
outlines** reverses the middle series in bars, scatter plots, pies and doughnuts.
Use **Preview** to try hover and selection settings.

Open **Charts > Chart interactions** to select a device and weekday in two
charts. Each selected point shows request volume and response time together.
Switch to **Series** to compare emphasis with dimming, or disable **Link both
charts** to inspect each view independently.

```csharp
SignUpChart.Palette = ChartPalette.Sunset;
```

Gradients follow the direction of bars, meters, icicle levels, funnels and
Sankey flows. Treemap, icicle and sunburst branches vary by depth and use
dark labels on bright fills. The root keeps its neutral background. Pie and
doughnut slices, scatter marker groups and gauge bands also use gradient
brushes. Line, live and spider areas fade vertically with solid edges.
Heatmaps use a low-to-high intensity ramp from the first palette color.
By default, each cell has one color so equal values look the same everywhere.

Optional colors and brushes on individual series take priority, including
`LineChartSeries.FillBrush` and `SpiderChartSeries.FillBrush`. An explicit
`HeatmapChart.ColorScale` also takes priority. Doughnut, live, stacked usage
and gauge band descriptors require colors or brushes. Setting a palette
overrides those required colors for display. Set `Palette` to `null` to restore them without replacing data or history.

To generate a palette in XAML, supply an `Accent` color and a positive
`Count` (default 6). Choose a `Kind` based on what the color represents.

| Kind | XAML | Gallery example | C# factory |
| --- | --- | --- | --- |
| `Categorical` (default) | `Palette="{charts:Palette Accent=#604ACE, Count=4}"` | Line chart markers | `ChartPalette.CreateFromAccent` |
| `Ramp` | `Palette="{charts:Palette Accent=#138779, Count=3, Kind=Ramp}"` | Funnel stages | `ChartPalette.CreateRamp` |
| `Gradient` | `Palette="{charts:Palette Accent=#0078D4, Count=2, Kind=Gradient}"` | Storage bars | `ChartPalette.CreateGradientFromAccent` |

For custom colors, create a `ChartColorSet` in C# with matching light and
dark color arrays. The Gallery's Sankey feedback example exposes it as
`Sorbet` and sets `Palette="{x:Bind Sorbet}"`.

Use `CreateFromAccent` for categorical solids or `CreateGradientFromAccent`
for gradients. Both generate light and dark variants. To choose every stop,
pass two equally sized sets to `CreateGradient`. Each set accepts separate
arrays for light and dark themes. `CreateBrush` cycles through the entries.
`GetColor` returns the ending stop in light mode and the starting stop in dark mode.

```csharp
var colors = ChartPalette.CreateGradientFromAccent(accentColor, count: 6);
RevenueChart.Palette = colors;
Preview.Background = colors.CreateBrush(0, RevenueChart.ActualTheme);

var custom = ChartPalette.CreateGradient(
    new ChartColorSet([lightStart], [darkStart]),
    new ChartColorSet([lightEnd], [darkEnd]));
TrendChart.Palette = custom;
```

Set `FillMode="OutlineOnly"` to draw hollow marks. Bars, slices and tiles
move their series brush, including any gradient, to the edge. Line, live
area and spider charts keep the trace and omit the area fill. Set
`OutlineThickness` to change the width from one effective pixel.
High contrast uses the chart's system colors and filled marks.

```xml
<charts:BarChart Data="{x:Bind UsageData}"
    FillMode="OutlineOnly"
    OutlineThickness="2" />
```

For filled marks, set `OutlineBrush` to a solid brush to separate
adjacent marks. Clear the brush to restore the chart's own borders.

#### Keep colors stable by key

Give each series a `Key` and share an immutable `ChartPaletteMap` across charts
and data updates. In this example, mobile always uses the second color,
even when the chart is sorted or desktop drops out. Try **Series keys** in
the Gallery to switch between snapshots.

```csharp
var slots = new ChartPaletteMap(["desktop", "mobile", "tablet", "tv"]);
Requests.Palette = Latency.Palette = ChartPalette.Signal;
Requests.PaletteMap = Latency.PaletteMap = slots;
Requests.Data = new BarChartData(["Fri"], [
    new("Mobile", [86]) { Key = "mobile" },
    new("Desktop", [72]) { Key = "desktop" },
]);
```

The map copies unique, nonblank keys in palette order. Matching is ordinal
and case-sensitive. Unknown or absent keys use the source index and can
share a slot with a mapped key. Append new keys when building a replacement
map to preserve earlier assignments. Explicit brushes, colors and palette
indices keep their existing precedence. To look up a slot for a custom
legend, call `slots.TryGetIndex(key, out var index)`.

#### Numeric color scales

Use **Numeric scales** in the Gallery to compare the same heatmap in both
themes. Share a scale between charts to keep colors comparable as values
change. Each chart resolves the scale against its own `ActualTheme`.

```csharp
Latency.ColorScale = HeatmapColorScale.Sequential(ChartPalette.Tide, 0, 120);
Change.ColorScale = HeatmapColorScale.Diverging(ChartPalette.Balance, -8, 0, 24);
Calendar.ColorScale = HeatmapColorScale.FromThemedPalette(
    ChartPalette.ActivityGreen, [0, 1, 3, 5, 8], ChartColorInterpolationMode.Stepped);
```

`Sequential` spaces colors evenly between two bounds. `Diverging` puts the
middle color at the chosen midpoint and spaces each side independently.
Use an odd number of at least three colors. `FromThemedPalette` takes one
ascending value per color. Each stepped band starts at its threshold, so
values from 3 up to but excluding 5 use the third activity color. All three
factories also support `Linear` (default) and `Nearest` interpolation. Values
outside the range use the nearest endpoint.

For a custom ramp, pass `ChartPalette.CreateRamp(accentColor, count: 5)`.
Read `scale.ForTheme(theme).GetColor(value)` to match a chart outside the
control. Direct reads of a themed scale use light colors. The original
`FromPalette` and the stop constructor still return fixed colors.

### Area fills with ChartBrush

In preview.6 or later, open **Line chart > Area fills with ChartBrush** in
the Gallery. Move the opacity slider to compare the same data with a solid
fill, a two-color gradient, custom stops, and a theme-aware palette entry.

**Unreleased.** To share gradient stops between an area fill and a pen,
define a WinUI `GradientStopCollection` in the page resources.

```xml
<GradientStopCollection x:Key="LoadStops">
    <GradientStop Offset="0" Color="Teal" />
    <GradientStop Offset="0.35" Color="MediumSeaGreen" />
    <GradientStop Offset="0.7" Color="Goldenrod" />
    <GradientStop Offset="1" Color="OrangeRed" />
</GradientStopCollection>
```

Use `{charts:Brush GradientStops={StaticResource LoadStops}, EndPoint='1,0'}`
in both places. You can also put the stops directly inside
`<charts:BrushExtension>`. Supply at least two stops in order from 0 to 1.
Repeat an offset for a hard edge. Each chart brush copies the colors and
offsets when XAML loads. Later changes to the collection do not affect it.

In C#, use one immutable brush for the stroke and a translucent copy for the
area. You can construct the brush before dispatching data to the UI thread.

```csharp
var gradient = ChartBrush.LinearGradient(
[
    new(0, Microsoft.UI.Colors.Teal),
    new(0.35, Microsoft.UI.Colors.MediumSeaGreen),
    new(1, Microsoft.UI.Colors.OrangeRed),
]) with { EndPoint = new(1, 0) };

var forecast = new LineChartSeries("Forecast", [new(0, 14), new(1, 41), new(2, 32)])
{
    AreaFillMode = ChartAreaFillMode.Zero,
    Pen = new ChartPen { Brush = gradient, Thickness = 3, DashStyle = ChartDashStyle.Dashed },
    Fill = gradient with { Opacity = 0.25 },
};
```

| Brush | Result |
| --- | --- |
| `ChartBrush.Solid(Microsoft.UI.Colors.SteelBlue)` | A fixed color, including its alpha channel |
| `ChartBrush.LinearGradient(start, end)` | A top-to-bottom gradient. Set `EndPoint = new(1, 0)` for left to right |
| `ChartBrush.LinearGradient(stops)` | A copy of at least two ordered `ChartGradientStop` values. Offsets range from 0 to 1. Repeat an offset for a hard edge |
| `ChartBrush.FromPalette(1)` | The second entry of the target's effective palette, updated with its theme. Indices wrap |
| `ChartBrush.FromPalette(1, ChartPalette.Sunset)` | A theme-aware entry from a specific palette |

Set `StartPoint` and `EndPoint` in coordinates relative to the painted bounds.
The defaults are (0, 0) and (0, 1). For a diagonal, use
`gradient with { StartPoint = new(0, 1), EndPoint = new(1, 0) }`.
These coordinates also apply to gradients resolved from palettes.

Set `Fill` on line, spider, live, bar and funnel series, funnel stages, Sankey
nodes and links, milestones and reference bands. On a reference band, a
`ChartBrush` in `Fill` takes precedence over a native WinUI `FillBrush`.
Use `ChartAppearance.Fill` for chart-wide defaults
and individual marks such as doughnut slices, heatmap cells, scatter points,
hierarchy nodes, usage segments and gauge bands. Set `OutlinePen.Brush` for
a separate border. This sets a theme-aware fill on every bar.

```csharp
bars.Appearance = new ChartAppearance
{
    Fill = ChartBrush.FromPalette(0, ChartPalette.Sunset),
    FillOpacity = 0.6,
    OutlinePen = new ChartPen { Brush = ChartBrush.Solid(Microsoft.UI.Colors.Maroon) },
};
```

A pen brush takes priority over `ChartPen.Color`. For line and spider areas,
the order is series `Fill`, native `FillBrush`, series `FillColor`, then the
resolved appearance and automatic colors. A brush's `Opacity` multiplies
color alpha. `ChartAppearance.FillOpacity` multiplies it again for the
interior only. Both multipliers accept finite values from 0 to 1.
Contrast themes can substitute system colors. WinUI brush properties remain
available for existing callers. Use `CreateBrush` on the UI thread to obtain
a fresh WinUI brush when a control needs one.

### Line styles with ChartPen

In preview.6 or later, open **Line chart > Line styles with ChartPen** in the Gallery.
Move the thickness slider to compare the patterns. Select a legend entry to hide or restore a line.

```csharp
var pen = new ChartPen { Thickness = 2.5, DashStyle = ChartDashStyle.Dashed };
var forecast = new LineChartSeries("Forecast", [new(0, 40), new(1, 55), new(2, 60)])
{
    Pen = pen,
};
var budget = new ChartReferenceLine(65, "Budget")
{
    Pen = pen with { DashStyle = ChartDashStyle.Dotted, Thickness = 1.5 },
};
var cpu = new LiveGraphSeries("CPU", Microsoft.UI.Colors.SteelBlue, Microsoft.UI.Colors.Transparent)
{
    Pen = pen with { DashStyle = ChartDashStyle.Custom(6, 2, 1, 2) },
};
```

Reuse an immutable pen on `LineChartSeries.Pen`, `SpiderChartSeries.Pen`,
`ChartReferenceLine.Pen`, or `LiveGraphSeries.Pen`. Pass a configured live series
to `LiveAreaGraph.AddSeries(cpu)` before appending samples, or include it in
`SeriesSource`. Use `ChartAppearance.OutlinePen` for mark borders, such as scatter
markers and bar outlines. The series pen and fill are independent.

Choose `Solid`, `Dashed`, `Dotted`, `DashDot`, or `DashDotDot`. The presets with
dots use round caps. `Custom` copies alternating dash and gap lengths. An odd
sequence repeats twice to complete the pattern. Lengths and `DashOffset` are
multiples of `Thickness`, which is measured in effective pixels. The width must
be positive. Custom lengths must be finite and nonnegative with at least one
positive value. The numbers must fit in a single-precision float. Invalid
patterns and widths throw an `ArgumentException` or a derived exception.
Set `DashCap` to change dash ends and `LineJoin` to change corners.

A specified pen value overrides the corresponding color, brush, width or pattern. Replace
`IsStrokeDashed = true` on a line series with
`Pen = new ChartPen { DashStyle = ChartDashStyle.Dashed }`.
An unset pattern keeps the original default, including the longer dashes on
reference lines. Use `Solid` to cancel dashing. Supplying an edge pen makes a
hidden live edge visible. Clear the pen on a new snapshot to restore the
original settings. In contrast themes line and spider charts alternate solid
and dashed series and use system colors. The legend follows these overrides.

### Marker styles with ChartMarker

In preview.6 or later, open **Line chart > Marker styles with ChartMarker**
in the Gallery. Resize the four shapes and toggle series from the legend.
The same immutable marker works on line, stacked area, scatter, spider and
live graph series.

```csharp
var marker = new ChartMarker
{
    Shape = ChartMarkerShape.Diamond,
    Size = 12,
    Fill = ChartBrush.FromPalette(1),
    OutlinePen = new ChartPen { Color = Microsoft.UI.Colors.White, Thickness = 1.5 },
};

var series = new LineChartSeries("Requests",
[
    new(0, 12),
    new(1, 21) { Appearance = new ChartAppearance { Marker = ChartMarker.None } },
    new(2, 17) { Appearance = new ChartAppearance { Marker = marker with { Size = 16 } } },
])
{
    Pen = new ChartPen { Brush = ChartBrush.FromPalette(1) },
    Marker = marker,
};
```

Choose `Circle`, `Square`, `Diamond` or `Triangle`. Size is the diameter or
side length in effective pixels, greater than zero and at most 48. A marker
has its own fill and outline. Setting a marker on a line shows symbols even
when the area is hidden. `ChartMarker.None` hides the symbol and keeps the
measurement available for inspection. An isolated line value still draws a
small dot because it has no connecting segment.

Set `ChartAppearance.Marker` for chart-wide defaults or conditional
overrides. A series `Marker` overrides its appearance. On line and scatter
charts, a selector can refine the style and the point appearance takes
precedence. Unset fields inherit. Assigning a visible marker, even one
that only sets the size, turns the symbol back on after `ChartMarker.None`.
Existing `MarkerShape`, `MarkerSize` and
`MarkerColor` settings still work. The legend uses a compact version of the
series symbol. Custom templates can read `ChartLegendItem.Marker` and apply
`ChartLegendItem.FillOpacity` to the interior independently of `Stroke`.

For live graphs, set `MarkerPlacement` to `First`, `Last` or `Endpoints` to mark the start of the visible window, the current rendered value or both. Inspection uses the same symbol.

### Pens for guides and selection

```csharp
var grid = new ChartPen { Thickness = 1.5, DashStyle = ChartDashStyle.Dotted };
chart.GridLinePen = grid;
chart.AxisLinePen = new ChartPen { Thickness = 2 };
chart.CrosshairPen = grid with { DashStyle = ChartDashStyle.Dashed };
chart.SelectionOutlinePen = new ChartPen { Thickness = 2, Brush = ChartBrush.FromPalette(0) };
chart.SelectionEffect |= ChartSelectionEffect.Outline;
```

| Property | Applies to |
| --- | --- |
| `GridLinePen` | Cartesian grid lines, spider rings, usage bars and live grids. In live dot mode thickness is the dot diameter |
| `AxisLinePen` | Cartesian axes, bar baselines and spider spokes |
| `CrosshairPen` | Line and live inspection guides and the highlighted spider spoke |
| `SelectionOutlinePen` | Selection borders and halos. For strokes with a halo, thickness is the extra width on each side |

Visibility still follows the chart's grid, axis, inspection and selection
settings. A pen can change the width or dashes and keep the existing brush.
Set the pen to `null` to restore the previous appearance. Contrast themes
can use system colors and patterns.

### Styling individual marks

Use `Palette` for the whole chart. Add a `ChartAppearance`
when you need a different fill, border or marker. A series or branch
inherits unset properties from the chart. Hierarchy children inherit from
their parent. On bars, lines, scatter plots and heatmaps, a conditional
selector can override the inherited style. Explicit point and cell settings
have the final say. Contrast themes use system colors.

```csharp
Requests.Palette = ChartPalette.Papaya;
Requests.Appearance = new ChartAppearance
{
    FillOpacity = 0.8,
    StrokeMode = ChartStrokeMode.Contrast,
    StrokeThickness = 1,
};
Requests.AppearanceSelector = value => value.Value > 100
    ? new ChartAppearance { MarkerShape = ChartMarkerShape.Diamond, MarkerSize = 12 }
    : null;
```

The selector receives the same `ChartContextValue` fields as inspection.
It runs while drawing. Keep it fast and return a cached appearance for
large datasets. Set `Palette` and `PaletteIndex` for a different gradient
or `FillColor` for a solid color. `FillOpacity` affects the interior.
On shape-based marks, choose a permanent `StrokeMode` of `None`,
`SeriesColor`, `Background`, `Contrast`, or `Custom` with `StrokeColor`.
Set `FillMode="OutlineOnly"` on a series to mix filled and hollow marks. For example,
leave the used slices filled and outline the available space in a pie or
doughnut. Set the property to `false` to keep one slice filled in an
otherwise hollow chart.

```csharp
var available = new DoughnutGraphSeries("Available", Colors.Teal)
{
    Appearance = new ChartAppearance { FillMode = ChartFillMode.OutlineOnly, StrokeThickness = 2 },
};
```

| Chart | Where to customize |
| --- | --- |
| Bar | Series and conditional bar fill, stroke and labels |
| Line and stacked area | Series area and trace, point markers and labels |
| Scatter | Series and individual marker shape, size, fill, stroke and labels |
| Heatmap | Value scale, row and column keys, individual cell color and opacity |
| Treemap, icicle, sunburst | Branch and descendant palette, fill and borders |
| Pie and doughnut | Slice color, palette, opacity and hollow outlines |
| Usage, live graph, gauge | Segment, trace or band color, palette and opacity |
| Spider and funnel | Spider series and funnel cohorts, individual stage brushes |
| Sankey | Node and link brushes |

Use [ChartMarker](#marker-styles-with-chartmarker) to style point symbols.

### Bindable axes

Use a `ChartAxis` when a setting needs to change independently. For example,
bind the upper limit to a slider or view-model property on the page.

```xml
<charts:LineChart Data="{x:Bind Readings}">
    <charts:LineChart.YAxisDefinition>
        <charts:ChartAxis
            Minimum="0"
            Maximum="{x:Bind Limit, Mode=OneWay}"
            BoundsMode="Exact"
            LabelFormat="0'%'"
            GridLineVisibility="Visible" />
    </charts:LineChart.YAxisDefinition>
</charts:LineChart>
```

| Chart | Bindable properties | Snapshot properties |
| --- | --- | --- |
| Line, scatter | `XAxisDefinition`, `YAxisDefinition` | `XAxis`, `YAxis` |
| Bar | `ValueAxisDefinition`, `CategoryAxisDefinition` | `ValueAxis`, `CategoryAxis` |
| Heatmap | `RowAxisDefinition`, `ColumnAxisDefinition` | `RowAxis`, `ColumnAxis` |
| Spider | `AxisDefinition` | `AxisOptions` |

A definition supplies the entire axis while it is assigned. Clear it to
restore the original snapshot, including its binding. One definition can be
shared by multiple charts on the same UI thread. Add [inline marks](#inline-marks)
to the definition or set `References` to a new
`ChartAxisReferences` snapshot to update lines and bands together. Numeric
limits apply to numeric axes.
Category, heatmap and spider axes keep their existing label and grid behavior.
A non-finite limit uses automatic bounds. Two equal or reversed limits use
automatic bounds until both bindings describe a valid range.

`GridLineVisibility` on a bar, line or scatter chart or a standard usage bar takes
`Auto` (the default), `Visible` or `Collapsed`. The default shows the grid in the
standard presentation. An explicit setting on a `ChartAxis` overrides the chart
for that axis. Use `Auto` on the axis to inherit the chart setting. Hidden axes,
labels-only presentation and compact usage bars suppress grid lines. Use
`LabelVisibility` and `AxisLineVisibility` to hide labels or the baseline.
`TickFormatter` receives numeric ticks. For line charts with dates,
`TimeTickFormatter` receives absolute UTC timestamps.

### Custom text and source points

Each `ChartValueFormatter` gets a `ChartDataPoint` and the localized text the
chart would otherwise display. Return null to keep that text. Keep callbacks
short and free of side effects. They run on the UI thread during chart updates.
The live graph formats submitted target values on the UI thread and passes
the resulting captions to its drawing thread.

```csharp
static string? FlagSlowRequest(ChartDataPoint point, string text) =>
    point.Context.Value > 60 ? text + " !" : null;

Latency.DataLabel = new ChartLabel
{
    Mode = ChartLabelMode.LabelAndValue,
    ValueFormat = "0' ms'",
    Formatter = FlagSlowRequest,
};
Latency.InspectionFormatter = FlagSlowRequest;
Latency.LegendValueMode = ChartLegendValueMode.Value;
Latency.LegendValueFormatter = FlagSlowRequest;
Latency.AutomationFormatter = (point, text) =>
    point.Context.Value > 60 ? text + ", over 60 milliseconds" : null;
```

- `ChartLabel.Formatter` customizes the caption after the label mode and
  number format have been applied. Hidden labels stay hidden.
- `InspectionFormatter` customizes inspector rows and the context menu
  description. Grouped readings retain their shared heading and swatches.
- `LegendValueFormatter` formats values when the legend displays them.
  A heatmap passes a `HeatmapScaleValue`. A funnel flow passes the final
  value of each cohort.
- `AutomationFormatter` customizes keyboard inspection announcements,
  point selection announcements, bar and flow names, and gauge status.
  An explicit automation status on the gauge takes precedence.

`ChartInspectionContent.Points` and `ChartContextMenuRequest.Points` expose
the same measurements as `Values` in the same order. Use `Kind` to identify
the measurement. For example, read `RowIndex` and `ColumnIndex` on heatmap
cells or `SourceKey` and `TargetKey` on Sankey links. `Index` refers to
the source data even when a line is sorted for display. A point can describe
a reading on a chart that only supports series selection. Use `point.Context`
to access the original value, item, category and timestamp.

### Data labels with ChartLabel

Open **Scatter chart > Data labels with ChartLabel** in the Gallery. Use the
sidebar to change the content and position without rebuilding the series.

Set `DataLabel` on any chart. For example, put the category and formatted
value inside each bar.

```xml
<charts:BarChart Height="240" Maximum="100">
    <charts:BarChart.DataLabel>
        <charts:ChartLabel Mode="LabelAndValue" Position="Center"
            ValueFormat="N0" FontSize="13" ContrastMode="Auto" />
    </charts:BarChart.DataLabel>
    <charts:BarSeries Title="Orders">
        <charts:BarItem Label="Mon" Value="48" />
        <charts:BarItem Label="Tue" Value="72" />
        <charts:BarItem Label="Wed" Value="59" />
    </charts:BarSeries>
</charts:BarChart>
```

Bind these dependency properties individually or share a `ChartLabel`
resource across charts. Changes refresh every chart using it.
In the unreleased Gallery samples, the Funnel and Sankey charts bind
`IsVisible` to a switch so hiding a label preserves its mode and position.

```xml
<charts:ChartLabel Mode="LabelAndValue" IsVisible="{x:Bind LabelsSwitch.IsOn, Mode=OneWay}" />
```

| Setting | Default | Behavior |
| --- | --- | --- |
| `IsVisible` (unreleased) | `True` | Set to `False` to hide labels. A mode or position of `None` always hides them. |
| `Mode` | `Value` | `None` hides data labels. `Label` shows the name when present. `LabelAndValue` shows both, falling back to the value for unnamed items. |
| `Position` | `Auto` | Choose `Above`, `Below`, `Center`, `Left` or `Right`. The existing `None` position also hides labels. |
| `ValueFormat` | `null` | Use the chart's format or supply a .NET numeric format for the data labels alone. |
| `FontSize` | `NaN` | Inherit the chart font size or set a size in effective pixels. |
| `ContrastMode` | `Auto` | Choose contrasting text or a backdrop for the rendering surface. Use `Foreground` for chart text, or `Light` or `Dark` for a fixed text color. High contrast takes precedence. |

| Chart | Label and value | Placement |
| --- | --- | --- |
| `BarChart` | Category and bar or segment value | Auto prefers the center and tries outside if needed. |
| `LineChart` | X coordinate or UTC timestamp and Y value | Next to each plotted point. Gaps have no label. |
| `ScatterChart` | Point label or X coordinate and Y value | Next to the marker. |
| `SpiderChart` | Axis name and series value | At each vertex, independently of spoke captions. |
| `HeatmapChart` | Cell label and value | Inside the cell. Empty cells stay blank. |
| `TreemapChart`, `IcicleChart` | Node name and value | Auto keeps the name and secondary value separate in tiles and treemap headers. |
| `SunburstChart` | Node name and value | Auto follows the ring and centers the root. Other positions use the sector midpoint. |
| `FunnelChart` | Stage name and total | Auto puts names and values beside bands or below columns in Flow. Other positions align inside each stage. |
| `SankeyChart` | Node name and total, or link endpoints and flow | Beside or inside nodes and at ribbon midpoints. Nodes get priority. |
| `DoughnutGraph` | Slice name and original value | At the middle of a slice in pie or doughnut mode. |
| `LiveAreaGraph` | Series name and latest visible value | At the end of each trace. Auto prefers the left. |
| `VerticalUsageBar` | Segment name and value, or `ValueText` and the single value | Inside each visible segment. |
| `RadialGauge` | Active band name and gauge value | Around the center. Custom `CenterContent` or its template still takes precedence. |

Inside a cell, tile or stage, directions align text to the corresponding edge.
Labels may be omitted when they would overlap or do not fit. Inspection,
automation, legends and axis labels remain independent.

Leaving `DataLabel` unset or clearing it restores the chart defaults.
Funnel, treemap and icicle charts show names and values where they fit.
Sankey charts show node names only. Heatmaps show colors only.
On Cartesian charts, an explicit `ChartAppearance.LabelPosition` overrides
placement for that series or point. Use `ChartLabelMode.None` to hide the
data labels. Axis captions are controlled by `ChartAxisOptions.ShowLabels`.

### Series highlighting and selection

Set `HoverEffect` for the plot and `LegendHoverEffect` for the legend.
Each accepts `None` (the default), `DimOthers`, `Emphasize` or `EmphasizeAndDimOthers`.
Both previews leave the selected index unchanged. Moving away restores
the selection. These options work independently of inspection tooltips.

Set `SelectionMode="Single"` to let users click or tap a mark or a
legend entry to select it. Select the same series again or press Escape
to clear it. Up and Down cycle through visible series. On a heatmap,
arrows move between cells and Space selects the focused row or cell.
Selection is off by default. In hierarchy charts, enabling selection gives a
tap on a branch priority over invoking that node.

Add `ChartSelectionEffect.Outline` to keep a visible edge on the selected
series while previewing another one. This option is off by default. It
outlines every selected bar or draws a wider stroke behind the selected
line. The outline is white in dark mode and black in light mode. Set
`SelectionOutlineBrush` to override it with a solid brush or
`SelectionOutlinePen` for gradients, widths and patterns. High contrast
uses system text color. Turning the outline off keeps the selection and its details intact.

Bind `SelectedIndex` two ways or handle `SelectionChanged`
to update a series details panel. The index is zero-based and follows the
last selected series. A value of -1 means there is no whole series selected.
An individual point or category may still be selected. Setting the index
from code also works when user selection is disabled.

```xml
<charts:BarChart x:Name="Sales" Data="{x:Bind SalesData}"
    HoverEffect="Emphasize"
    LegendHoverEffect="DimOthers"
    SelectionMode="Single"
    SelectionEffect="DimOthers, Outline" />
```

```csharp
Sales.SelectionChanged += (_, _) =>
{
    var index = Sales.SelectedIndex;
    Details.DataContext = Sales.Data is { } data && index >= 0 && index < data.Series.Count
        ? data.Series[index] : null;
};
```

The index follows the data's series order, including doughnut slices and
meter segments. Hierarchy charts group descendants by the root's children.
Heatmaps use rows. In series selection, Sankey links belong to their source node. Funnels use
stages or, in flow mode, cohorts. A gauge uses index 0 for its indicator
and indices starting at 1 for the sorted bands.

### Selecting measurements

For a single point with no dimming, set the input mode, unit and effect.

```xml
<charts:ScatterChart x:Name="Requests" Data="{x:Bind RequestData}"
    SelectionMode="Single"
    SelectionUnit="DataPoint"
    SelectionEffect="Emphasize" />
```

| Unit | Supported charts | Programmatic selection |
| --- | --- | --- |
| Series (default except for Sankey) | All series, segments, branches, rows and indicators described above | `SelectedIndex` |
| DataPoint | Line, scatter, bar and heatmap | `TrySelectPoint(series, index)` or `TrySelectPointsByIndex` |
| DataPoint | Treemap, icicle and sunburst | `TrySelectNode(key)` |
| DataPoint (Sankey default) | Sankey | `TrySelectNode(key)`, `TrySelectLink(key)` or `TrySelectLink(sourceKey, targetKey)` |
| Category | Bar and heatmap | `TrySelectCategory(index)` |

When a shared style requests an unsupported unit, pointer, keyboard and default
legend interactions use `Series`. The configured `SelectionUnit` stays intact.
Explicit `TrySelect` methods still reject unsupported targets.

`SelectionMode` follows `ListViewSelectionMode`. None disables user
input and still allows programmatic selection. Single enables one item. Multiple toggles each
item. Extended replaces on an ordinary click, toggles with Ctrl and extends
a source-order range with Shift within a series or row. For a batch passed
to a batch selection method or received from a linked chart, None and Single retain
only the last distinct item. Set Multiple or Extended on every chart that
should keep all items in the batch. Use arrows to
inspect a measurement and Enter or Space to commit it. The tooltip can
be disabled. Escape clears item selection after active viewport gestures.

`SelectionEffect` defaults to `DimOthers`. Combine `ChartSelectionEffect` flags
with commas in XAML or the bitwise OR operator in C#. `Emphasize` thickens a selected trace and
`Outline` keeps its edge visible during a preview. Use `None` for a details panel
without a selection mark. Individual point and category selections use a marker
for any nonzero effect. Sankey links also support dimming and emphasis.

```csharp
chart.SelectionEffect = ChartSelectionEffect.DimOthers | ChartSelectionEffect.Outline;
chart.SelectionEffect &= ~ChartSelectionEffect.Outline;
```

```csharp
Requests.SelectionChanged += (_, change) =>
{
    Details.DataContext = Requests.SelectedPoint?.Context.Item;
    SelectedCount.Text = Requests.SelectedItems.Count.ToString();
};
```

The event describes a batch through `AddedItems` and `RemovedItems`.
`Reason` distinguishes `UserInteraction`, `Programmatic`, `Linked`, `DataRefresh`,
`SeriesVisibilityChanged` and `SelectionModeChanged`. A refresh can update
selected values with both lists empty. Read the current items for the new values.
`SelectedItem` returns the last item. Observe
`SelectedItemProperty` for a single details panel. Hover never commits.
Use `ClearSelection()` to clear items on any chart. A line chart reports its X range through `SelectedRange` and `RangeSelectionChanged`. Use `ClearRangeSelection()` to clear only the range.

Use unique nonempty keys and ordinal case-sensitive comparisons. A point
in a line or scatter plot needs a series key and a point key to survive
snapshot replacement. Bars use a series key and `CategoryKeys`. A heatmap
cell or hierarchy node uses its own key. Supply `RowKeys` or `ColumnKeys`
for row and column selection. Missing measurements are gaps. Unkeyed
individual points clear on replacement. Unkeyed whole series follow their
ordinal. Reordering keys updates source indices and the detail context
without reporting a false removal and addition.

### Restoring a saved selection

Use keys from the application model when a selection must survive sorting,
refreshes or a change of view. The configured `SelectionUnit` still controls
the next click after a programmatic or linked selection. Read
`SelectedItem.Unit` to determine what the user or app selected.

```csharp
Sales.SelectionMode = ListViewSelectionMode.Multiple;
Sales.TrySelectSeriesByKey("desktop", "mobile");
Sales.TrySelectCategory("wed");
Sales.TrySelectPoint("mobile", "wed");
Sales.TrySelectPointsByKey(("mobile", "wed"), ("desktop", "fri"));
Activity.TrySelectCell("2026-03-16");
```

Each call replaces the previous selection. A failed lookup, hidden series
or gap leaves the previous selection intact. Batches drop duplicate
positions, keep their first occurrence and apply the chart's mode once.
Use `TrySelectSeriesByIndex` or `TrySelectPointsByIndex` for positions and
`TrySelectSeriesByKey` or `TrySelectPointsByKey` for stable keys. An empty
batch clears the selection. Changing `SelectedIndex` to -1 clears a series
selection. Points and categories already report -1. Use
`ClearSelection()` to clear any selection unit and preserve the selected X range.

The static `ChartSelection` helpers accept `Control` so common code can handle different
chart types. Check `ChartSelection.IsSupported(chart)` when the target
comes from a generic control collection. The `Try` methods return false
for unsupported targets. `GetModel` requires a chart and throws
`ArgumentException` for unrelated controls.

Use `ChartDataPoint.Kind` to distinguish `LinePoint`, `ScatterPoint`, `Bar`,
`HeatmapCell`, `HierarchyNode`, `SankeyNode` and `SankeyLink`. A link exposes
`SourceKey` and `TargetKey` separately from its own `Key`.
`ChartDataPoint.SeriesIndex` and `Index` refer to the current source
snapshot. For a heatmap use `RowIndex` and `ColumnIndex`. For a bar
use `CategoryIndex`. A hierarchy node has a key and no positional
indices. Branch selection indices count from the current drill-down root.

### Migrating from preview.5

Rebuild consumers against the new base classes. Update XAML, styles, bindings,
dependency property identifiers and calls to the attached accessors together.
Use one spelling per setting on a chart.

When updating `LiveAreaGraph.SeriesSource`, keep series keys stable as well as
names and order. Changing a key now resets the sample history even when the
display name stays the same.

| preview.5 | Replacement |
| --- | --- |
| `ShowGrid` on bar, line, scatter and usage bars | `GridLineVisibility` of type `ChartGridLineVisibility`. Map true to `Visible` and false to `Collapsed`. Omit it for `Auto`. |
| `ChartLegend.HighlightOnHover` | `LegendHoverEffect` or `ChartLegend.HoverEffect`. Map true to `DimOthers` and false to `None`. Use `ChartLegend.GetHoverEffect` and `SetHoverEffect` in code. |
| `VerticalUsageBar.LegendPlacement` of type `UsageBarLegendPlacement` | Use `ChartLegendPlacement`. For horizontal tracks change `Start` to `Top` and `End` to `Bottom`. For vertical tracks keep `Start` and `End`. `Auto` follows the old default as the track rotates. |
| `VerticalUsageBar.LegendOrientation` | `LegendLayout` of type `ChartLegendLayout`. Use `Horizontal` to preserve wrapping rows at the side, or `Vertical` for a column. |

For builds made between previews, move `LegendPlacementOverride` to `LegendPlacement`.
Replace `AreAnimationsEnabled` or `ChartMotion.IsEnabled` with `AnimationMode` or
`ChartMotion.Mode`. True maps to `System`, false to `Never`. Replace `HighlightOnHover`
and `HighlightOnLegendHover` with `HoverEffect` and `LegendHoverEffect`. Keep the
previous `ChartHighlightEffect` on each enabled surface and use `None` on the others.
Use `ChartSelectionEffect` for `SelectionEffect`. Replace `ShowSelectionOutline`
or `ChartSelection.ShowOutline` with the `Outline` flag. Use `|=` to add it without
losing the other selection effects.

Existing `ChartAxisOptions` objects and bindings still work, including snapshots
constructed off the UI thread. To migrate a single axis, assign a `ChartAxis`
to its matching definition property and move `TickLabelFormat` to `LabelFormat`.
Map `ShowLabels` and `ShowAxisLine` to `LabelVisibility` and `AxisLineVisibility`.
Map a null `ShowGridLines` to `GridLineVisibility="Auto"`. Formatter callbacks
are optional. Existing inspector templates and menu providers can keep using
`Values` or switch to `Points` when they need source identities.

Custom gauge templates should leave `PART_StatusLabel.Visibility` visible
or bind it to the desired state. Remove a permanent `Visibility="Collapsed"`
copied from an older template if the band text should appear. The gauge hides
empty status text and suppresses the separate status while `DataLabel` is set,
then restores the template's current visibility.

| Previous usage | Instance usage |
| --- | --- |
| `charts:ChartPalette.Colors` | `Palette` |
| `charts:ChartPalette.CycleMode` | `PaletteCycleMode` |
| `charts:ChartPalette.Map` | `PaletteMap` |
| `charts:ChartSelection.Mode`, `charts:ChartSelection.Unit` | `SelectionMode`, `SelectionUnit` |
| `charts:ChartSelection.HoverEffect`, `charts:ChartLegend.HoverEffect` | `HoverEffect`, `LegendHoverEffect` |
| `charts:ChartInspection.IsEnabled`, `charts:ChartMotion.Mode` | `IsInspectionEnabled`, `AnimationMode` |
| `ChartSelection.GetModel(chart).SelectionChanged` | `chart.SelectionChanged` |
| `ChartSelection.Clear(chart)` | `chart.ClearSelection()` |

Update property identifiers, styles, bindings, event handlers and C# calls together. These preview changes require a rebuild. The four label replacements preserve the previous layout with `Position="Auto"`.

| Preview.5 property | Replacement | When true | When false |
| --- | --- | --- | --- |
| `FunnelChart.ShowLabels` | `DataLabel.Mode` | `LabelAndValue` | `None` |
| `SankeyChart.ShowLabels` | `NodeLabel.Mode` | `Label` | `None` |
| `TreemapChart.ShowValueLabels` | `DataLabel.Mode` | `LabelAndValue` | `Label` |
| `IcicleChart.ShowValueLabels` | `DataLabel.Mode` | `LabelAndValue` | `Label` |

For example, replace `ShowValueLabels="False"` with a name-only label.
The same configuration works on an icicle chart.

```xml
<charts:TreemapChart Height="260" Data="{x:Bind FolderData}">
    <charts:TreemapChart.DataLabel>
        <charts:ChartLabel Mode="Label" />
    </charts:TreemapChart.DataLabel>
</charts:TreemapChart>
```

If you tested the development build with `HeatmapChart.CellLabelMode`,
move the same mode to `DataLabel` and use `ChartLabelMode` in C#.
See [data labels](#data-labels-with-chartlabel) for the shared settings.

The preview adds managed metadata to `LineChartPoint`. Replace stack
allocation, unmanaged constraints and raw memory copies with managed
arrays or spans over those arrays, then rebuild. In an x64 .NET 10
Release measurement a point grew from 56 to 72 bytes. The exact size
depends on the runtime. Record equality also includes new metadata.
Use stable keys for identity across snapshots.

In preview.5 the default style set `RadialGauge.IndicatorBrush` to the
accent brush. The property now reads as null by default. The default
template applies the accent to the arc through `ChartGaugeIndicatorStyle`
in `PART_Plot.Resources`. A copied preview.5 template without that style
falls back to `Foreground` when no brush, palette or active band supplies a
color. Copy the new style into the plot resources to keep the accent and
allow palette colors. If code or a binding needs a non-null property,
set `IndicatorBrush="{ThemeResource AccentFillColorDefaultBrush}"` on
the gauge or in a gauge style. An explicit brush takes priority over
the palette.

The following preview settings have also changed. Update range event handlers
even if a method group still compiles against the new item event.

| Previous API | Replacement |
| --- | --- |
| `LineChart.InspectionTransitionDuration` | Use `InspectionGuideTransitionDuration` for the moving guide (120 ms). Rename `InspectionTransitionDurationProperty` to `InspectionGuideTransitionDurationProperty` in code. The card has its own `InspectorCardTransitionDuration` (90 ms). |
| `LineChart.SelectionChanged`, `ClearSelection()`, `ZoomToSelection()` for X ranges | `RangeSelectionChanged`, `ClearRangeSelection()`, `ZoomToRangeSelection()` |
| `IsSelectionEnabled`, `IsSelectionSynchronized` | `IsRangeSelectionEnabled`, `IsRangeSelectionSynchronized` |
| `IsViewportInteractionEnabled`, `IsZoomEnabled` | `ViewportInteractions` with `Pan`, `Zoom` and/or `RangeSelection` |
| `IsStrokeDashed` | On `LineChartSeries` and `ChartReferenceLine`, set `Pen` to a `ChartPen` with `DashStyle` set to `ChartDashStyle.Dashed` or `Solid`. Reference lines default to dashed. In a legend template, read `ChartLegendItem.Pen` and allow for a null pen or dash style. |
| `ShowAreaFill` | `AreaFillMode` with `Zero` for lines, `Minimum` for live graphs or `None` to disable. For spider polygons use `FillMode`. |
| `KeepCellsSquare` | `CellAspectRatio` with 1 for square cells, any positive width-to-height ratio or NaN to stretch |
| `HeatmapColorScale.IsStepped`, `isStepped` | Read `Interpolation`. In the constructor and `HeatmapColorScale.FromPalette`, replace the boolean with `interpolation` of type `ChartColorInterpolationMode`. Map true to `Stepped` and false to `Linear` (default). Use `Nearest` to pick the closest stop. |
| `IsTapered` | `StageShape` with `Tapered` or `Rectangle` |
| `IsSparkline`, `IsCompact` | `Presentation` with `Sparkline` or `Compact`, respectively. Both default to `Standard`. |
| `ShowLatestValueMarker`, `IsTooltipEnabled` | `MarkerPlacement="Last"`, `IsInspectionEnabled` |
| `UseActiveBandColor`, `IsValueLabelCentered` | `IndicatorColorMode="ActiveBand"`, `CenterContentPosition="Center"`. Explicit `DataLabel.Position` takes priority for standard labels. |
| `ShowLegendValues` | `LegendValueMode` with `Value` or `Hidden` |

If you used an earlier development build, update these settings too.

| Development API | Replacement |
| --- | --- |
| `ChartBrush.IsHorizontal` | Set `EndPoint = new(1, 0)` for a left-to-right gradient. The default runs from top to bottom. |
| `IsOutlineOnly` | Use `FillMode="OutlineOnly"` for hollow marks or `Filled` for solid interiors. |
| `ChartLabel.AutoContrast` | Use `ContrastMode="Auto"` or `Foreground`. |
| `ToggleOnLegendTap` | Use `LegendTapAction="ToggleVisibility"` to hide or show series. |
| `ChartInteractionGroup.LinkSelection`, `LinkHighlight`, `LinkInspection` | Combine the corresponding `ChartInteractionLinks` flags in `Links`. |
| `ItemSelectionChanged`, `ClearItemSelection()` | Use `SelectionChanged`, `ClearSelection()` on every chart. |
| Sankey placement `Outside`, `Inside` | Use `OutsidePlot`, `BetweenNodes` respectively. Use `InNode` for text inside a node. |
| `SankeyChart.CycleMode`, `SankeyCycleMode` | Remove the XAML setting or the third argument to `SankeyChartData`. The chart detects cycles automatically. |

### Linking, filtering and updating data

```csharp
var group = new ChartInteractionGroup { Links = ChartInteractionLinks.All };
ChartInteractionGroup.SetGroup(Sales, group);
ChartInteractionGroup.SetGroup(Trend, group);
Trend.LegendTapAction = ChartLegendTapAction.ToggleVisibility;
```

Use `LegendTapAction` on Cartesian charts to follow series selection (`Auto`),
disable taps (`None`), select a series (`Select`), toggle visibility
(`ToggleVisibility`) or show just one series (`Isolate`). Tap the isolated
series again to show all current series.

Selection and highlight linking default to on. Inspection is opt-in. Assign
the same keys to corresponding series and measurements. A cell or node
can link to a unique point key. Ambiguous point keys are skipped.
The source chart can show a tooltip without any keys. When a measurement
has no key, a redraw updates the tooltip from the mark under the pointer.
If a different series moves under the pointer, a single-series tooltip
waits for the highlighted series to return or for the pointer to move.
When a linked chart receives new data, it matches the hovered series and
measurement by their original keys and shows the updated value. A missing
or hidden measurement clears the linked readout. A keyed
selection with no match clears the linked selection. Set the group to null
to detach a chart. The group holds weak references to its members.
Only `UserInteraction` and `Programmatic` changes propagate. A receiving
chart reports `Linked`. Data refreshes, visibility changes and mode changes
can prune items in a single view. For a shared details panel, keep the
initiating chart as the owner until a new explicit selection. Update the
panel when that chart refreshes and clear it when its selection is lost.

On bar, line and scatter charts, use
`chart.SetSeriesVisible(index, false)` to hide a series
in one view. The legend keeps its source slot. Hidden marks leave inspection,
selection, automatic bounds, stack totals and percentage denominators.
Fixed bounds remain fixed. A legend visibility toggle takes priority over
selection on that legend. Tab into the legend, move between entries with
the arrow keys and press Space to toggle an entry. A hidden series keeps
its position and shows a struck-through label in the default template.
`SeriesVisibilityChanged` supplies a snapshot of the hidden source indices.
It also fires when replacing `Data` changes these indices or when
`ShowAllSeries()` clears remembered keys absent from the current data.

```csharp
HiddenCount.Text = Trend.HiddenSeriesIndices.Count.ToString();
Trend.SeriesVisibilityChanged += (_, args) =>
    HiddenCount.Text = args.HiddenIndices.Count.ToString();
Trend.ShowAllSeries();
```

### Updating snapshots

Assign `chart.Data = chart.Data.AppendPoints(seriesIndex, points)` for a
line or scatter plot. Bar snapshots have `WithValue`, heatmaps have
`WithCell`, and hierarchies have `WithChildren`. These helpers return a
new snapshot and leave existing data intact.

| Update | Work per call |
| --- | --- |
| Line or scatter `AppendPoints` | Copies the changed trace and validates the new snapshot. Other traces are shared. |
| Bar `WithValue` | Copies values in the changed series. Other series are shared. |
| Heatmap `WithCell` | Copies and scans the entire grid. |

Append a batch at a time. Adding one point per call to a growing trace
has quadratic total copying cost. For example, on x64 .NET 10 Release,
adding 100 points to a single 10,000-point unkeyed line allocated about
0.73 MB in one batch and 72 MB across 100 individual calls. This measurement
covers snapshot creation only. Build a single new matrix for many cell
changes. For a continuous feed, use the streaming APIs below.
`AnimationMode` defaults to `System` and follows the Windows animation setting.
`Never` finishes an active transition immediately. `Always` opts into motion even
when Windows animations are off. Prefer `System` to respect reduced motion.
A zero transition duration still applies the change immediately in every mode.

### Rendering preferences

**Unreleased.** Set the `ChartRendering.Preference` attached property on
an individual chart to balance interaction speed and memory use.
The chart chooses how to draw each series. All three modes keep the original
samples available for inspection.

| Preference | When to try it | What changes |
| --- | --- | --- |
| `Auto` (default) | Start here for a dashboard or a changing dataset. | The chart decides when to prepare a cache. Scatter plots share a memory budget and can reduce or skip caching under pressure. |
| `PreferPerformance` | Users repeatedly pan or zoom the same large dataset. | The chart can prepare data earlier or retain more of it. Scatter plots can cache more offscreen markers and use memory outside the shared `Auto` budget. |
| `PreferMemory` | Several large charts stay open or new snapshots frequently replace the data. | The chart skips optional caches. Panning can require more drawing work. |

You can change the preference at runtime. Line and scatter charts respond
immediately. Other charts read the preference on their next update. Charts
without optional caches keep their usual behavior.

#### Compare modes in the Gallery

1. In a source build, open **Charts > Chart performance**. Choose **Scatter**,
   **100,000 points** and **Auto**.
2. Select **Run pan at 4x**. The chart pans for eight seconds. Run it again
   to compare the first pan with a repeat over the same points.
3. Change **Rendering preference** and repeat both runs. Keep the window
   size and display scale fixed. **Refresh data** generates different points,
   so save it until you finish comparing modes.

Check **Longest gap** even if **UI updates/s** looks high. One long pause
can be hard to spot in an average. The sample counts changes requested
during WinUI rendering callbacks and times the longest wait for a callback,
including the first one. The display can present fewer frames.

**Build data** times background data generation. **Apply + layout** times
assigning the data and updating layout, before the result appears on screen.
Changing only the preference leaves both timings from the last data load.

To explore the plot yourself, drag to pan, scroll to zoom or hold Shift and
drag to zoom to a rectangle. **Fit chart** restores the full view. The
[sample](../samples/Examples/ChartPerformanceExample.xaml.cs) handles mouse
panning and wheel zoom with `PanBy` and `ZoomBy`.

Try **1,000,000 points** for a larger scatter plot. Choose **Line (4 series)**
to pan horizontally across four traces, or choose **Sunburst** and select
**Run rotation** to rotate up to 10,000 sectors.

#### What each chart can reuse

| Chart | Work the renderer can reuse |
| --- | --- |
| Line and filled area | Per-series minima and maxima for dense, aligned traces. |
| Live area | The settled path between samples. New values and active transitions refresh the geometry. |
| Heatmap | An image of a dense grid. Consecutive `WithCell` updates can repaint one cell at a time. |
| Sankey | Layout and inspection points for an unchanged snapshot. |
| Bar | Category label measurements for dense plots. |
| Doughnut and pie | A bounded set of slice paths. |
| Sunburst | Slice paths or a cached image for a dense ring of solid sectors. |
| Scatter | Markers around the current viewport for [panning at a fixed zoom](#pan-a-large-scatter-plot). |

The first `WithCell` update can populate the heatmap cache. To reuse it,
keep the layout and color scale fixed, leave space between cells and use
plain fills without cell labels. A change to the automatic color range or
a skipped snapshot can require a full redraw. Even a single-cell repaint
still involves [copying the matrix](#updating-snapshots) to create the snapshot.

Treemaps and icicles reuse the current built-in layout when its inputs
stay the same. Custom treemap layouts run on each redraw.

For a dense single-ring sunburst, `Auto` and `PreferPerformance` can
combine the contributions of several sectors to a single pixel. The
cached bitmap uses at most 8 MiB. Edges may look slightly different from
the vector paths used by `PreferMemory`. Both paths use the original
sectors for hit testing and selection. Changing only `StartAngle` can
rotate the cached image when there are no ring labels, selection outlines
or active inspection marks to reposition.

### Bar chart

#### Declare bars in XAML

In preview.6 or later, put `BarSeries` directly inside `BarChart` and
`BarItem` inside each series. Values can be literals or bindings. This example
updates the last bar as you move the slider.

```xml
<StackPanel Spacing="12">
    <charts:BarChart Height="210" ShowLegend="False" AutomationProperties.Name="Daily orders">
        <charts:BarSeries Title="Orders" Fill="#137C91" LabelPosition="Above">
            <charts:BarItem Label="Mon" Value="36" />
            <charts:BarItem Label="Tue" Value="58" />
            <charts:BarItem Label="Wed" Value="{x:Bind Orders.Value, Mode=OneWay}" />
        </charts:BarSeries>
    </charts:BarChart>
    <Slider x:Name="Orders" Header="Wednesday orders" Maximum="100" Value="46" />
</StackPanel>
```

- Series share categories by position. The first nonempty `Label` at each
  position wins. Without a label the chart shows the category number.
  Leave `Value` unset or use `NaN` for a gap. Shorter series end with gaps.
- To keep selection stable when reordering, give each series a unique `Key`
  and supply a unique item `Key` for every category in one series.
- Set `Fill` to a WinUI brush on the series or a single item. A series also
  accepts `Stroke`, `StrokeThickness`, `FillOpacity`, `FillMode` and
  `LabelPosition`. Bind `Appearance` on either object to a `ChartAppearance`
  for options such as a dashed outline.
- Change `BarChart.Series`, `BarSeries.Items` and their properties on the UI
  thread. The chart batches changes on the dispatcher. Use one-way
  `x:Bind` for values or styles that change after the page loads.

#### Supply a snapshot

For data produced in C# or by a view model, assign or bind `Data` to a
`BarChartData` snapshot. A non-null `Data` takes precedence over inline
series. Setting it back to `null` displays the latest inline values.

```xml
<charts:BarChart x:Name="Comparison" Height="240" Orientation="Horizontal"
                 ValueFormat="0.#' GB'" AutomationProperties.Name="Storage change by category" />
```

```csharp
Comparison.Data = new BarChartData(
    ["Apps", "Downloads", "Media"],
    [
        new BarChartSeries("Last week", [6, -7, 3]),
        new BarChartSeries("This week", [3, -4, null]),
    ]);
```

Each series in the snapshot supplies a value or `null` for every category.

#### Bar layout

Use `Mode` to choose the layout for either data source.

| Mode | Behavior |
| --- | --- |
| `Grouped` (default) | Each category has a slot per series. Null values leave gaps, and negative bars extend from zero in the opposite direction. |
| `Stacked` | Each category has one stack. Positive and negative values accumulate independently from zero in series order. The automatic axis includes each signed total. Zero and null values take no space. |
| `Stacked100` | Each category has its own 0-100% stack. Only positive values contribute to the total. Categories with no positive values are empty. Inspect a segment to see its original value and its share. |

For grouped and regular stacked charts, set a nonpositive `Minimum` or a
nonnegative `Maximum` to fix either end of the automatic axis. A 100% stack
always uses a 0-100% axis. `ValueFormat` formats raw values, including the
original value shown when inspecting a percentage segment.
Use an optional series brush to override its default color.
Hover over bars or use the arrow keys, Home, and End while the chart has focus.
Set `BarSpacing` to a finite, non-negative number of DIPs to pack bars across
the plot with spacing between them and no outer gaps. The default is `NaN`
for automatic sizing and spacing.

In `Stacked` and `Stacked100`, `SegmentGap` adds space between segments and
`SegmentCornerRadius` sets the maximum radius. Both default to 0 DIPs.
`SegmentRounding="OuterCorners"` is the default. It rounds the stack ends
and leaves the joins square, including zero where positive and negative
segments meet. Set `SegmentRounding="AllCorners"` to round segments individually.
Bar ends that touch the visible zero baseline stay square in every mode.
The gap and radius shrink as needed to keep narrow segments visible.
Use the gallery's **Round corners** picker on **Sign-ups by platform** to
compare the two styles.

### Line chart

#### Declare lines in XAML

Put a `LineSeries` inside the chart and a `LinePoint` inside the series for
each measurement. This example binds the final point to a slider. The
target line needs only its two endpoints.

```xml
<StackPanel Spacing="12">
    <charts:LineChart Height="240" AutomationProperties.Name="Hourly visitors">
        <charts:LineSeries Title="Visitors" Stroke="Teal" StrokeThickness="3"
                           MarkerShape="Circle" MarkerSize="8">
            <charts:LinePoint X="9" Y="28" />
            <charts:LinePoint X="10" Y="47" />
            <charts:LinePoint X="11" Y="{x:Bind LatestCount.Value, Mode=OneWay}" />
        </charts:LineSeries>
        <charts:LineSeries Title="Target" DashStyle="{x:Bind charts:ChartDashStyle.Dashed}">
            <charts:LinePoint X="9" Y="60" />
            <charts:LinePoint X="11" Y="60" />
        </charts:LineSeries>
    </charts:LineChart>
    <Slider x:Name="LatestCount" Header="Latest count" Maximum="100" Value="84" />
</StackPanel>
```

- Omit `X` for evenly spaced points starting at zero. Omit `Y` or use
  `NaN` to break the line and fill. Points are plotted in ascending X
  order. Equal coordinates keep their declaration order. Selection indices
  refer to the original `Points` collection, even when the plot sorts it.
- For a time axis, bind every point's `Timestamp` to a `DateTimeOffset`.
  It takes precedence over `X`. The chart stays empty while numeric and
  timestamped points are mixed or a numeric X is infinite.
- Set `Stroke` and `Fill` to WinUI brushes. A fill enables the area unless
  you explicitly set `AreaFillMode="None"`. Use `FillOpacity` to adjust the
  area independently. Bind `Pen`, `DashStyle`, `Marker` or `Appearance` to
  reuse chart styles. Local stroke and marker settings override the
  corresponding pen and marker properties. A point's `Appearance` can
  customize its marker.
- Update `LineChart.Series`, `LineSeries.Points` and their properties on
  the UI thread. Changes are batched on the dispatcher. Use stable
  `Key` values on series and points to retain selection as points move.

#### Bind a line chart snapshot

For data prepared in C# or by a view model, bind `Data` to a
`LineChartData` snapshot. A non-null `Data` takes precedence over
inline series. Setting it back to `null` restores the latest inline points.

```xml
<charts:LineChart Height="250" Data="{x:Bind Latency, Mode=OneWay}"
                  XValueFormat="0' r/s'" ValueFormat="0' ms'"
                  AutomationProperties.Name="Latency by request rate" />
```

```csharp
public LineChartData Latency { get; } = new(
[
    new LineChartSeries("Before tuning", [new(0, 32), new(30, null), new(60, 72), new(100, 110)]),
    new LineChartSeries("After tuning", [new(0, 21), new(25, 29), new(70, 54), new(100, 76)]),
]);
```

Each series supplies its own ascending X coordinates. Pass `DateTimeOffset`
values instead of numbers for a time axis. All series in a snapshot share the
same X axis type, and timestamps are plotted and formatted in UTC. Set
`XValueFormat` to a numeric or date format that matches your data.

A null Y value splits the line and the area beneath it. A lone point is shown
as a dot. `AreaFillMode` defaults to `None` on a line chart. Choose `Minimum`,
`Maximum`, `Zero` or `Baseline` to fill each run to the corresponding axis
edge, zero or `AreaFillBaseline`. Values are clamped to the visible range.
Individual series can override the mode. An inline `LineSeries` with a `Fill`
uses the chart's baseline when enabled and falls back to `Zero` when the chart
has no area fill. Set `AreaFillMode="None"` on the series to suppress its fill.
In stacked area mode each band fills to the preceding series.

With a gradient palette such as `ChartPalette.Sunset`, automatic area fills
fade from top to bottom. Stacked bands keep more color at the bottom.
Use [ChartBrush](#area-fills-with-chartbrush) for a reusable fill, or set
`LineChartSeries.FillBrush` for a WinUI gradient. Both take precedence
over `FillColor`. An explicit `LineColor` with neither fill override keeps
its translucent solid fill. Contrast themes use system colors.

```csharp
var series = new LineChartSeries("Visitors", [new(0, 38), new(1, 51), new(2, 47)])
{
    AreaFillMode = ChartAreaFillMode.Zero,
    FillBrush = new LinearGradientBrush
    {
        StartPoint = new Windows.Foundation.Point(0, 0),
        EndPoint = new Windows.Foundation.Point(0, 1),
        GradientStops =
        {
            new GradientStop { Offset = 0, Color = Windows.UI.Color.FromArgb(120, 242, 91, 103) },
            new GradientStop { Offset = 1, Color = Windows.UI.Color.FromArgb(12, 222, 116, 35) },
        },
    },
};
```

`Interpolation` defaults to `Linear`. Set it to `Monotone` to smooth runs of
three or more samples on either axis. The curve passes through every sample
and stays within the range of adjacent Y values. Repeated X values use a
straight vertical segment. The fill follows the same curves and gaps.

Assign a new `Data` snapshot on the UI thread or notify a one-way binding when
the source changes. Hover near a point or use arrow keys, Home, and End while
the chart is focused to inspect supplied values.

#### Zoom and pan

Set `Viewport="10,90"` to start at X values 10 through 90. For a time
axis, give both timestamps an explicit offset or `Z`.

```xml
<charts:LineChart Data="{x:Bind Timeline}"
                  Viewport="2026-01-12T09:00Z,2026-01-12T11:00+01:00" />
```

The example shows one hour, from 09:00 to 10:00 UTC. Separate the bounds
with a comma and use a decimal point for numeric values. Both bounds must
be of the same kind and increase in numeric or UTC order. `LineChartViewport.Parse`
uses the same rules in C#.

Set `ViewportInteractions="Pan,RangeSelection"` to enable panning and range selection on the plot. Drag with the left mouse button to select a range.
Drag inside the selection to move it, or drag either fence to resize it.
Escape cancels the current drag. Escape or a click away from the selection
clears it. Set `IsRangeSelectionEnabled="False"` to clear the range and turn
off selection for this chart.

Plot gestures default to `None`. Include `Zoom` or use `All` for Ctrl+wheel, two-finger pinch, and
Ctrl+Up/Ctrl+Down. Clicking inside a selection or pressing Enter then zooms
to the selected range. Pair gesture zoom with a visible viewport readout
and a way to fit the full range.

Use middle-drag, Shift+wheel, or horizontal scrolling to pan a narrowed
viewport. With the chart focused, Ctrl+Left and Ctrl+Right pan and Ctrl+Home
fits the chart. The ordinary arrow keys still inspect values.

```xml
<charts:LineChart Data="{x:Bind Timeline}" Viewport="{x:Bind RequestedWindow, Mode=OneWay}"
                  ViewportInteractions="All" />
```

Construct a `LineChartViewport` with numeric bounds or two
`DateTimeOffset` values. A compatible viewport takes priority over the
usual X-axis bounds. A new data snapshot reapplies the requested viewport.
Bind to the read-only `VisibleViewport` and `SelectedRange` properties with
one-way binding. `VisibleViewport` is null while the chart uses automatic or
configured axis bounds. `SelectedRange` is null until a range is selected.
`ViewportChanged` and `RangeSelectionChanged` also support event handlers.
Use `ZoomBy`, `PanBy`, and `ResetViewport` for external navigation. These
methods work independently of the chart's gesture settings.
`LineChartData.Extent` reports the full sample range. Use `ZoomToRangeSelection`
or `ClearRangeSelection` from a toolbar. Selection works on numeric and time
axes. Navigating the viewport or replacing the data clears the range.
Hiding or showing a series keeps the range if it still fits within the
visible data and viewport.

For dense, straight-line series with distinct X values, the chart can
draw just the first, last, lowest and highest samples in each screen
pixel column. Multiple series with the same X coordinates share the
stroke and fill surfaces. Inspection and selection still use the original
samples. This also works with solid area fills and time axes. Different
X coordinates, gaps, point markers, per-point styles and visible data
labels use the regular path.

**Unreleased.** `ChartRendering.Preference` controls the optional index of
minima and maxima for large series. `Auto` builds it in the background when you pan
or zoom. `PreferPerformance` can prepare it on the first draw.
`PreferMemory` skips the index and reads the visible samples directly.

```xml
<charts:LineChart x:Name="Timeline" Data="{x:Bind TimelineData}"
                  ViewportInteractions="Pan,RangeSelection" />
<TextBlock Text="{x:Bind Timeline.VisibleViewport.Minimum, Mode=OneWay}" />
<TextBlock Text="{x:Bind Timeline.SelectedRange.Maximum, Mode=OneWay}" />
```

#### Timeline overview

Pair a `LineChartOverview` with a line chart to show its full numeric or
time range. The overview can navigate its target independently of the target's
gesture settings. Drag either handle to resize the visible
window. Drag inside the window to pan or click elsewhere to center it. Ctrl+wheel and a
two-finger pinch zoom on the overview. With the overview focused, use
Left/Right to pan, Page Up/Page Down to move by most of the visible window,
and Home/End to reach either end. Ctrl+Up/Ctrl+Down zoom and Ctrl+Home fits.

```xml
<charts:LineChart x:Name="TimelineChart" Data="{x:Bind Timeline}"
                  ViewportInteractions="Pan,RangeSelection" />
<charts:LineChartOverview Target="{x:Bind TimelineChart}"
                          AutomationProperties.Name="Timeline overview" />
```

#### Linked timelines

Assign the same `LineChartViewportGroup` to each chart's `ViewportGroup`.
Panning, zooming, or fitting any member updates the shared X window. The
group fits the combined sample range, and each chart keeps its own series
and Y axis. Use the same X-axis type for all members. If the group contains
both types, only charts matching the first available extent are linked.
Set `IsRangeSelectionSynchronized` on the group to share range previews, edits,
and committed selections across compatible members. The option defaults to
false. Set `IsRangeSelectionEnabled="False"` on a member to exclude it from
selection synchronization while keeping its viewport linked. When series
visibility changes, the group checks the shared range against the combined
extent of its visible series and the shared viewport. Use `ClearRangeSelection()`
on any member that shares the range to clear it.

```xml
<Page.Resources>
    <charts:LineChartViewportGroup x:Key="TimelineWindow" IsRangeSelectionSynchronized="True" />
</Page.Resources>

<!-- Inside a panel -->
<charts:LineChart x:Name="HeapChart" Data="{x:Bind HeapTimeline}"
                  ViewportGroup="{StaticResource TimelineWindow}" ViewportInteractions="Pan,RangeSelection" />
<charts:LineChart Data="{x:Bind BufferTimeline}"
                  ViewportGroup="{StaticResource TimelineWindow}" ViewportInteractions="Pan,RangeSelection" />
<charts:LineChartOverview Target="{x:Bind HeapChart}" />
```

An overview attached to a member previews that member's series across the
shared extent and navigates the whole group. The gallery's Memory Analysis page
uses one overview for its heap and buffer timelines.

#### Stacked area

```xml
<charts:LineChart Height="250" Mode="StackedArea" Data="{x:Bind Requests}"
                  AutomationProperties.Name="Requests by service" />
```

Use identical ordered X coordinates in every series, including timestamps
that represent the same instants. Supply a null Y at a missing measurement.
The gap also breaks bands higher in series order because their baselines are
unknown there. Lower bands can continue. A chart with mismatched X coordinates
displays a message until it receives aligned data.

Positive and negative values accumulate separately from zero. The axis includes
the cumulative totals, and inspection shows each series' original contribution.
Stacked area fills the bands by default. `Interpolation="Monotone"` eases each
interval consistently across bands so shared boundaries stay aligned.

### Compact sparkline

```xml
<charts:LiveAreaGraph x:Name="Trend" Height="56"
                      Presentation="Sparkline" AreaFillMode="None" MarkerPlacement="Last"
                      Background="Transparent" BorderThickness="0"
                      AutomationProperties.Name="CPU usage history" />
```

Use the same `AddSeries` and `AppendSample` calls as for a full live graph.
`Presentation="Sparkline"` hides the grid and lets the template fit a shorter tile. `AreaFillMode` defaults to `Minimum` on a live graph. Set it to `None` for a line alone. `MarkerPlacement="Last"` marks the current rendered value during a transition. Both settings support binding.

Set `Interpolation="Smooth"` for frequent updates. The curve starts each new
transition at the currently plotted value and carries its slope where the trend
continues without overshooting. The transition may stretch to match the observed
cadence, up to twice `TransitionDuration`. This can add a short visual lag.
`Eased` remains the default. A duration of zero gives immediate steps in both modes.

### Scatter chart

#### Declare scatter points in XAML

Add a `ScatterSeries` for each group of observations. Bind a coordinate to
move one point, or bind a series property to restyle the group.

```xml
<StackPanel>
    <charts:ScatterChart Height="260" XValueFormat="0' KB'" YValueFormat="0' ms'"
                         AutomationProperties.Name="Request size versus latency">
        <charts:ScatterSeries Title="Requests" Key="requests"
                              Fill="#138779" MarkerSize="10">
            <charts:ScatterPoint X="4" Y="12" />
            <charts:ScatterPoint X="16" Y="22" />
            <charts:ScatterPoint X="16" Y="{x:Bind Latency.Value, Mode=OneWay}"
                                 Label="Retry" Key="retry"
                                 MarkerShape="Triangle" Fill="#D48135" />
        </charts:ScatterSeries>
    </charts:ScatterChart>
    <Slider x:Name="Latency" Header="Retry latency (ms)" Maximum="120" Value="48" />
</StackPanel>
```

- Supply both `X` and `Y`. The chart skips points with missing or nonfinite
  coordinates until both values are finite. Repeated coordinates are valid.
  Selection indices include skipped slots and follow declaration order.
- Set `MarkerShape`, `MarkerSize` and a WinUI `Fill` on a series or a point.
  Bind `Marker` or `Appearance` for reusable styles. Local marker settings
  override the corresponding style fields. Point settings override the series.
  Set `Stroke`, `StrokeThickness`, `FillOpacity`, `FillMode` and
  `LabelPosition` on the series to style the group.
- Update `ScatterChart.Series`, `ScatterSeries.Points` and their properties on
  the UI thread. The chart batches changes on the dispatcher. Use one-way
  `x:Bind` for changing values. Give each series a unique `Key` and each
  point a key unique within its series to retain selection across reordering.
- For inline bars, lines and scatter plots, clear an optional style property
  with `ClearValue` to restore inheritance. Set `FillMode="Filled"` to
  override hollow styling, or `FillOpacity="0"` to hide the interior.

#### Supply a scatter snapshot

A non-null `Data` takes precedence over inline series. Set it back to
`null` to resume displaying the latest inline points.

```xml
<charts:ScatterChart x:Name="Requests" Height="280"
                     XValueFormat="0' KB'" YValueFormat="0' ms'"
                     AutomationProperties.Name="Request size versus latency" />
```

```csharp
Requests.Data = new ScatterChartData(
[
    new ScatterChartSeries("Cached", [new(4, 12), new(16, 22), new(16, 31)]),
    new ScatterChartSeries("Uncached", [new(4, 48), new(16, 80, "Cold start"), new(64, 126)]),
]);
```

Supply finite numeric coordinates in any order. Points can share either
coordinate. Hover picks the nearest point within reach. Keyboard navigation
visits each point in X then Y order, including overlapping points.

**Preview.7 or later.** Set `Viewport="0,140,0,180"` to show X values from 0 to 140
and Y values from 0 to 180. The order matches the `ScatterChartViewport`
constructor (`MinimumX, MaximumX, MinimumY, MaximumY`). Use a decimal point
and two finite, increasing bounds per axis. `ScatterChartViewport.Parse`
accepts the same text in C#. In **Scatter chart > Declare points in XAML**,
move the retry slider to see the point move while the axes stay fixed.

Bind `Viewport` to a `ScatterChartViewport` to update both ranges together.
Set `DragMode="Zoom"` to zoom a scatter plot by drawing a rectangle.
Observe `VisibleViewport` or `ViewportChanged` for navigation.
A null visible viewport fits the configured axes and data. Zoom, pan and
`ResetViewport()` preserve the request and its binding. A new snapshot
reapplies the requested bounds.

**Unreleased.** Numeric scatter and line viewports use evenly spaced ticks as you pan.
The exact viewport edges appear as labels only when they fall on a tick.

Scatter markers are clipped to the plot rectangle. A marker can remain
partly visible as its center leaves the viewport. Only centers inside the
viewport participate in inspection and rectangle selection. Automatic axis
ends allow room for marker sizes and outlines, including those returned
by `AppearanceSelector`. Explicit limits, `BoundsMode="Exact"` and requested
viewports receive no extra padding.

During a pan, the chart skips selector calls for distant points. If your
selector depends on external state that changes the marker size or outline,
assign a new selector to recalculate the padding.

```csharp
Requests.ViewportChanged += (_, _) => ResetButton.IsEnabled = Requests.VisibleViewport is not null;
Requests.ZoomBy(2, anchorX: 0.5, anchorY: 0.5);
Requests.PanBy(0.25, 0);
```

Zoom anchors run from zero to one, measured from the left and bottom. Pan
fractions use the visible width and height. Positive values move toward
larger coordinates. Navigation returns false when the view cannot change.

#### Pan a large scatter plot

**Unreleased.** This example opens a 100,000-point scatter plot at 4x zoom.
It shows the middle quarter of each axis. Set the [rendering preference](#rendering-preferences)
on the chart and give it a single snapshot.

```xml
<charts:ScatterChart x:Name="Signal" Height="340" MarkerSize="3"
                     Viewport="375,625,37.5,62.5"
                     charts:ChartRendering.Preference="PreferPerformance"
                     AutomationProperties.Name="Signal samples" />
```

In an async event handler on the UI thread, build the snapshot in the
background and assign it when ready.

```csharp
Signal.XAxis = new ChartAxisOptions(0, 1000);
Signal.YAxis = new ChartAxisOptions(0, 100);
Signal.Data = await Task.Run(() =>
{
    var random = new Random(42);
    var points = new ScatterChartPoint[100_000];
    for (var i = 0; i < points.Length; i++)
    {
        var x = random.NextDouble() * 1000;
        var y = 50 + 7 * Math.Sin(x / 40) + 4 * (random.NextDouble() - 0.5);
        points[i] = new ScatterChartPoint(x, y);
    }

    return new ScatterChartData([new ScatterChartSeries("Samples", points)]);
});
```

Call `Signal.PanBy(0.25, 0)` to move right by a quarter of the visible width.
Switch back to the default with
`ChartRendering.SetPreference(Signal, ChartRenderingPreference.Auto)`.
Changing the preference preserves the viewport and selection.

For dense series, use uniform, opaque circles or squares without outlines
to allow marker caching. Per-point styles, an appearance selector or visible
data labels can require a different drawing path. With `Auto`, caching can
start when you navigate an existing snapshot. `PreferPerformance` can prepare
the cache for a preset viewport. `PreferMemory` draws each new view directly.

A cached pan translates markers at their current size and keeps the plot
margins fixed during the gesture. A custom Y-axis `TickFormatter` receives
only visible ticks. If a pan reveals wider labels, the left margin can
grow when the pan settles.
Zoom previews can temporarily scale markers until the final redraw.

#### Select points and configure axes

Use `DragMode="Select"` with `SelectionUnit="DataPoint"` and Multiple or
Extended mode to select marker centers in a rectangle as one batch. Other
units leave the drag to the host. Escape cancels the gesture. The default
drag mode is None.

Both Cartesian charts accept bindable `XAxis` and `YAxis` options. For example,
`new ChartAxisOptions(0, 100, "0'%'")` fixes the numeric range and formats
the tick labels. Use `ShowGridLines` to override the chart's grid setting for
one axis or `ShowLabels` to hide its labels. Numeric bounds apply to the numeric
axes. On a time-based line chart, the X options apply to UTC tick formatting
and visibility. The inspector uses the chart's existing value formats.

Reuse `ChartAxisOptions` to share settings. Automatic bounds are computed
separately for each view. Specify the same minimum and maximum on each
chart for matching scales. Numeric `BoundsMode` supports Automatic,
IncludeZero and Exact. On a bar chart each unset value-axis bound inherits
the corresponding chart limit, including in Exact mode. Stacked100 uses
percentages. `TickFormatter` overrides the numeric label format. For time
axes use `TimeTickFormatter`, which receives an absolute UTC `DateTimeOffset`.

```csharp
TemperatureChart.XAxis = new ChartAxisOptions
{
    TimeTickFormatter = time => time.ToString("HH:mm", CultureInfo.CurrentCulture),
};
```

Add a `ChartReferenceBand` to `ReferenceBands` to shade a numeric or UTC
interval. Set its `CrossRange` for a rectangular region when the other axis
is numeric. In [XAML](#chart-markup-extensions), set `CrossMinimum` and `CrossMaximum`.
Regions are clipped to visible bounds and do not participate in hit testing.
The region applies 14% opacity on top of the fill brush opacity. High
contrast draws a system outline instead.

```csharp
Requests.YAxis = new ChartAxisOptions(0, 200)
{
    TickFormatter = value => $"{value:0} ms",
    ReferenceBands = new[] { new ChartReferenceBand(125, 175, "Slow") { CrossRange = (4, 56) } },
};
```

### Reference lines

Set `ChartAxisOptions.ReferenceLines` on a line or scatter chart's `XAxis`
or `YAxis`, or on a bar chart's `ValueAxis`. The line is perpendicular to
its axis, so the bar chart line rotates with the bars. A 100% stacked bar
uses values from 0 to 1 (for example, 0.85 for 85%).

```csharp
private ChartAxisOptions LatencyAxis { get; } = new()
{
    ReferenceLines = (ChartReferenceLine[])[new(80, "80 ms budget")],
};
```

```xml
<charts:LineChart Data="{x:Bind Latencies}" YAxis="{x:Bind LatencyAxis}" />
```

Use the `DateTimeOffset` overload for a time-based line chart's X axis.
Labels are optional. Use [`Pen`](#line-styles-with-chartpen) to style individual
lines. Use `Stroke` for a custom brush when `Pen.Color` is unset. Reference lines stay visible when axes are
hidden. They use the current scale and viewport, so values outside the
plot range are omitted. Set explicit axis bounds when you need to keep
an otherwise out-of-range limit in view. To update reference lines from
a binding, replace the axis options snapshot.

### Milestone markers

Declare [inline milestones](#inline-marks) or bind `LineChart.Milestones` or `ScatterChart.Milestones` to a
`ChartMilestones` snapshot. A milestone with only X appears as a diamond at
the top of the plot. Supply Y to outline a specific point, including one
between samples. Use numeric X values on numeric charts and
`DateTimeOffset` on time-based line charts.

```csharp
private ChartMilestones Events { get; } = new(
    new ChartMilestone(new DateTimeOffset(2026, 1, 12, 9, 15, 0, TimeSpan.Zero), "Firmware rollout"));
```

```xml
<charts:LineChart Data="{x:Bind SensorData}" Milestones="{x:Bind Events}" />
```

Milestones follow the visible axes and zoom window without changing their
ranges. The chart can omit overlapping captions while keeping their
symbols. Set `Marker` to `None` for a caption alone. Replace a bound
snapshot to update its events.

On both `MilestoneItem` and `{charts:Milestone}`, `Fill` sets the default
outline color or brush. Without `Y`, it also paints the timeline symbol
and its stem. With `Y`, the point stays hollow unless you set `Marker.Fill`.
The marker's `OutlinePen` can override the outline and stem.

```xml
<charts:LineChart.MilestoneItems>
    <charts:MilestoneItem X="9" Y="102" Label="Deploy" Fill="Teal" />
    <charts:MilestoneItem X="11" Y="48" Label="Recovery" Marker="{charts:Marker Fill=Teal}" />
</charts:LineChart.MilestoneItems>
```

### Compact dashboard charts

Set `AxisPresentation` on a bar, line, scatter, spider, or
heatmap chart. `Standard` uses the chart and individual axis settings.
`Subtle` keeps configured labels and hides axis and grid lines. `Hidden`
also removes the labels and gives their space to the plot. These settings
preserve the axis ranges, tick formats, and inspector values.

Use `ChartAxisOptions` for individual axes. `ShowLabels`, `LabelOpacity`,
`ShowAxisLine`, and `ShowGridLines` control the axis appearance. The default
styles use Fluent secondary text and divider brushes. Override them with
`AxisLabelBrush` or `AxisLineBrush`.

```csharp
private BarChartData MemorySplit { get; } = new(["Installed memory"],
    [new("In use", [23.6]), new("Modified", [0.7]), new("Standby", [5.1]), new("Free", [2.6])]);
```

```xml
<charts:BarChart Orientation="Horizontal" Mode="Stacked100" InspectionMode="Category"
                 Height="48" MinHeight="0" Padding="0" BorderThickness="0" Background="Transparent"
                 SegmentGap="3" SegmentCornerRadius="4"
                 AxisPresentation="Hidden"
                 Data="{x:Bind MemorySplit}" ValueFormat="0.#' GB'"
                 AutomationProperties.Name="Installed memory split" />
```

Bar charts use `CategoryAxis` for category labels and `ValueAxis` for
numeric ticks, the zero line, and the grid. The memory split uses the
[stacked bar styling options](#bar-chart) for its rounded ends and gaps.

Line and scatter charts expose
the options through `XAxis` and `YAxis`. Spider charts use `AxisOptions`
for spokes, rings, and labels. Heatmaps use `RowAxis` and `ColumnAxis` for
label visibility and opacity. See **Dashboard widgets** in the gallery.
For an edge-to-edge line or scatter plot, use `Presentation="Hidden"` and set
`Padding` and `BorderThickness` to zero. Use **Appearance and inspection**
on the chart pages to try the shared settings and the options each control
supports.

### Spider chart

```xml
<charts:SpiderChart Height="320" Data="{x:Bind ComparisonData}" />
```

```csharp
public SpiderChartData ComparisonData { get; } = new(
    [new("Battery", 0, 20) { ValueFormat = "0' hours'" },
     new("Display", 0, 10), new("Portability", 0, 10)],
    [new("Travel", [17, 6, 9]), new("Workstation", [10, 9, 5])]);
```

Each series supplies one value per spoke in axis order. A null value leaves
the adjoining edges open and disables the fill for that series. The chart
maps each value to its own axis range. The inspector reports the raw measurement.

### Sankey chart

```xml
<charts:SankeyChart Height="280" Data="{x:Bind Flows}" ValueFormat="N0"
                    NodeLabelPlacement="BetweenNodes" LinkFillMode="Gradient"
    LinkOpacityMode="FadeMiddle" LinkOpacity="0.25" LinkEndpointOpacity="0.65"
    SelectionMode="Single" SelectionEffect="EmphasizeAndDimOthers">
    <charts:SankeyChart.NodeLabel>
        <charts:ChartLabel Mode="Label" />
    </charts:SankeyChart.NodeLabel>
    <charts:SankeyChart.LinkLabel>
        <charts:ChartLabel Mode="Value" />
    </charts:SankeyChart.LinkLabel>
</charts:SankeyChart>
```

```csharp
public SankeyChartData Flows { get; } = new(
    [new("incoming", "Incoming"), new("review", "Review"), new("closed", "Closed")],
    [new("incoming", "review", 70), new("incoming", "closed", 30), new("review", "closed", 55)]);
```

Node keys are unique and compared using ordinal, case-sensitive equality. Use finite, non-negative values. Zero links and nodes without active
links are omitted. Each node must have finite inbound and outbound totals.
The chart keeps terminal nodes in the final column and centers smaller flows at
nodes where incoming and outgoing totals differ. Input order controls the
vertical order inside each column. Use `NodeWidth` and `NodeSpacing` to
adjust the layout.

Set `SelectionMode="Single"` to enable selection. Sankey defaults to
`SelectionUnit="DataPoint"` even before the chart loads. A click or keyboard
action selects one ribbon or node.
Set `SelectionUnit="Series"` to keep the earlier behavior where selecting a
ribbon selects its source node and highlights all its outgoing routes.

In the Gallery, open **Options** and choose **Select** to switch between
**Source node (Series)** and **Node or link (DataPoint)**. Try the same ribbon
in **Website acquisition paths** to compare all routes from its source with
the share for that route alone.

Read `SelectedPoint.Context.Item` as a `SankeyChartLink` or `SankeyChartNode`.
For a link, `SelectedPoint.Index` refers to the original input list, including
zero-weight entries. `TrySelectLink("incoming", "review")` returns false for
missing or ambiguous routes. Assign a unique `Key` to each link to distinguish
parallel flows and preserve selection across snapshots. Use `TrySelectLink(key)`
or `TrySelectNode(key)` to select by key. Both selection units skip nodes
without positive flow. Keyboard inspection follows a ribbon when another
link drops to zero and clears when the focused ribbon disappears.

To share inspection between two Sankey charts, include
`ChartInteractionLinks.Inspection` in the group's `Links`. Give corresponding
nodes the same key. Ribbons match by link key and source node key, even
when the two charts list them in different orders.

`LinkFillMode` uses the `Source` node brush by default. Choose `Target` for the
destination brush or `Gradient` to blend the two node colors. The chart samples
each end at the midpoint of the ribbon's contact with the node. It uses the
resolved node brush, including palette, theme, gradient stops and brush opacity.
Solid colors and untransformed, relative linear gradients support sampling.
If either end cannot be sampled, the ribbon keeps the source brush. An explicit
`SankeyChartLink.Fill`, `SankeyChartLink.Brush` or inline `SankeyLink.Fill`
overrides the fill mode.

`LinkOpacity` ranges from 0 to 1 and defaults to 0.46. The default
`LinkOpacityMode="Uniform"` multiplies the whole ribbon's opacity.
`FadeMiddle` uses `LinkEndpointOpacity` at both ends (default 1) and
`LinkOpacity` at the center. Lower the endpoint opacity to distinguish the
node from the ribbon. Solid colors and horizontal gradients spanning the ribbon support
the fade. Other brushes keep their original appearance with uniform opacity.
High contrast uses system colors and uniform opacity.

`NodeLabel` and `LinkLabel` each override the entire `DataLabel` setting
for that part of the diagram. Leave an override unset to inherit
`DataLabel`, or set its mode to `None` to hide just that part. With all
three unset, only node names appear. Automatic placement keeps node names
beside their columns and places link labels near ribbon midpoints.

Set `NodeLabelPlacement="BetweenNodes"` to use the full plot width. The first column's
labels sit to its right, the last column's labels sit to its left, and middle
columns face toward the center. A subtle background keeps text readable over
the flows. Set `ContrastMode="Foreground"` on the node label to remove it.
The default `OutsidePlot` reserves space beyond the outer columns.

Choose `InNode` to keep labels inside the rectangles. Increase `NodeWidth` to
fit names. The chart centers each caption by default. An explicit
`ChartLabel.Position` aligns the caption within the node. Captions that cannot
fit with padding are omitted. Inspection still shows the full name.

#### Return flows and self-loops

The chart automatically routes links that close a cycle around the node
columns. This includes links from a node to itself. A link with a value of
zero takes no space and cannot close a cycle.

In this example, `Direction="Return"` keeps edits flowing back to Draft
even if Review appears first in the data. The chart detects the self-loop
for another review automatically. Set `FeedbackLinkPlacement="Below"` to
show both returns below the nodes.

```xml
<charts:SankeyChart Height="320" FeedbackLinkPlacement="Below" LinkFillMode="Gradient"
                    SelectionMode="Single">
    <charts:SankeyNode Key="draft" Label="Draft">
        <charts:SankeyLink TargetKey="review" Value="100" />
    </charts:SankeyNode>
    <charts:SankeyNode Key="review" Label="Review">
        <charts:SankeyLink TargetKey="live" Value="80" />
        <charts:SankeyLink Key="edits" TargetKey="draft" Direction="Return" Value="20" />
        <charts:SankeyLink Key="recheck" TargetKey="review" Value="8" />
    </charts:SankeyNode>
    <charts:SankeyNode Key="live" Label="Live" />
</charts:SankeyChart>
```

To bind the same flows, replace the inline nodes with `Data="{x:Bind Reviews}"`.

```csharp
public SankeyChartData Reviews { get; } = new(
    [new("draft", "Draft"), new("review", "Review"), new("live", "Live")],
    [
        new("draft", "review", 100), new("review", "live", 80),
        new("review", "draft", 20) { Key = "edits", Direction = SankeyLinkDirection.Return },
        new("review", "review", 8) { Key = "recheck" },
    ]);
```

| `SankeyLinkDirection` | Column order and routing |
| --- | --- |
| `Auto` (default) | Follow input order to detect cycles, respecting any explicit directions. With all links on Auto, list the intended start of a cycle first. |
| `Forward` | Place the source before the target and draw a direct ribbon. |
| `Return` | Place the target before the source and route the ribbon around the columns. Also valid for a self-loop. |

Direction controls layout only. The original source, target, link index
and flow totals stay the same. In this example, Review has 108 incoming
and 108 outgoing units. The eight rechecks count once in each direction.

A positive self-loop marked `Forward` or conflicting column orders such as
two opposite links both marked `Forward` cause `SankeyChartData` to throw
`ArgumentException`. Inline charts stay empty until the bindings describe
a valid graph. Zero-value links impose no column order.

`FeedbackLinkPlacement` applies to both data sources. The default, `Auto`, assigns
each return to the side carrying less flow, starting above. Choose `Above` or
`Below` to keep all returns on one side. The chart reserves space for the
bends and uses the same thickness scale for every link. Select a returning
ribbon with `TrySelectLink("edits")` or inspect it like any other flow.

Earlier previews rejected cycles in `SankeyChartData`. If your app requires
an acyclic graph, validate the links before creating the snapshot.

### Funnel chart

```xml
<charts:FunnelChart Height="240" Data="{x:Bind Conversion}" ValueFormat="N0" />
```

```csharp
public FunnelChartData Conversion { get; } = new(
    new("Started", 1200), new("Activated", 550), new("Subscribed", 160));
```

Stage widths are proportional to the largest value. Every stage retains its
input position, including zero values and increases. A tapered band narrows
along a smooth curve toward the next smaller stage. Set `StageShape="Rectangle"` for
rectangular bands. Use `StageAlignment` to align the bands to the left,
center, or right. `StageSpacing` and `StageCornerRadius` customize the
individual bands. A stage brush takes precedence over `Palette`.
With automatic placement, `DataLabel` reserves a left column for stage names
and a right column for values. Hiding either column gives space back to the
bands. The Flow presentation places the same captions below the ribbons.

Use `Presentation="Flow"` for left-to-right ribbons. With cohort data, each
ribbon changes thickness with its own values. The inspector shows stage totals
and cohort counts. The legend supports the shared legend settings,
and its optional values show each cohort's count at the final stage.

```xml
<charts:FunnelChart Height="280" Presentation="Flow" Data="{x:Bind Cohorts}" />
```

```csharp
public FunnelChartData Cohorts { get; } = FunnelChartData.FromSeries(
    ["Logged", "Assigned", "Closed"],
    new("Web", [840, 545, 414]),
    new("Email", [450, 310, 212]));
```

Both diagrams support the shared inspector and context-menu provider. In a
funnel, the inspector includes conversion from the first and previous stages
when those baselines are positive.

### Heatmap

```xml
<charts:HeatmapChart Height="220" Data="{x:Bind LatencyData}" ValueFormat="0' ms'">
    <charts:HeatmapChart.DataLabel>
        <charts:ChartLabel Mode="Value" />
    </charts:HeatmapChart.DataLabel>
</charts:HeatmapChart>
```

```csharp
public HeatmapChartData LatencyData { get; } = new(
    new double?[,] { { 42, 65, null }, { 30, 0, 54 } },
    ["Americas", "Europe"], ["Morning", "Afternoon", "Evening"]);
```

Null cells leave blank space. Zero is a measured value and receives a color.
The default color scale follows the data. Set `ColorScale` to a
`HeatmapColorScale` with ascending stops to share a scale across heatmaps.
Use stepped stops for discrete activity bands.

Set `DataLabel` to a [ChartLabel](#data-labels-with-chartlabel) in XAML,
in a style or through a binding. The same setting works with inline rows
and a bound `HeatmapChartData` snapshot.

| `ChartLabelMode` | Text inside each cell |
| --- | --- |
| `None` or no `DataLabel` | Color only |
| `Value` | Number formatted with `ValueFormat` |
| `Label` | Explicit `HeatmapCell.Label` or `HeatmapChartCell.Label`, if provided |
| `LabelAndValue` | Label above the number, or just the number if the label is empty |

```xml
<charts:HeatmapChart Height="160" AxisPresentation="Hidden" ValueFormat="0'%'">
    <charts:HeatmapChart.DataLabel>
        <charts:ChartLabel Mode="LabelAndValue" />
    </charts:HeatmapChart.DataLabel>
    <charts:HeatmapRow Label="Rack A">
        <charts:HeatmapCell Label="A01" Value="14" />
        <charts:HeatmapCell Label="A02" Value="92" />
    </charts:HeatmapRow>
</charts:HeatmapChart>
```

The chart chooses a contrasting text color and skips text that would
overflow the cell. Inspection still exposes the full value and label.
Axis labels and the color key are independent of cell text.

For a contribution calendar with Sunday as the first day, make a matrix of
seven rows by the number of displayed weeks. Populate it by date and bind the
result with `CellAspectRatio="1"`. Leave dates outside the range null.

```csharp
var firstSunday = start.AddDays(-(int)start.DayOfWeek);
var weeks = (end - firstSunday).Days / 7 + 1;
var cells = new HeatmapChartCell?[7, weeks];
var months = new string?[weeks];
for (var day = start; day <= end; day = day.AddDays(1))
{
    var week = (day - firstSunday).Days / 7;
    cells[(int)day.DayOfWeek, week] = new HeatmapChartCell(CountForDay(day),
        Timestamp: new DateTimeOffset(day.Ticks, TimeSpan.Zero));
    if (day == start || day.Day == 1)
    {
        months[week] = day.ToString("MMM");
    }
}
var calendar = new HeatmapChartData(cells, [null, "Mon", null, "Wed", null, "Fri", null], months);
```

### Treemap

```xml
<charts:TreemapChart x:Name="Folders" Height="360" ValueFormat="0.#' GB'"
                     AutomationProperties.Name="Workspace folder sizes in gigabytes" />
```

```csharp
Folders.Data = new HierarchyChartData(new HierarchyChartNode("workspace", "Workspace",
    new HierarchyChartNode("projects", "Projects", 54),
    HierarchyChartNode.CreateDeferredBranch("packages", "Packages", 40)));

// Bind the updated snapshot on the UI thread when the child summaries arrive.
Folders.Data = Folders.Data!.WithChildren("packages",
    new HierarchyChartNode("nuget", "NuGet", 24),
    new HierarchyChartNode("npm", "npm", 16));
```

Use unique keys throughout the hierarchy. Labels can repeat. Ordinary branches
sum their children. A deferred branch uses a caller-supplied total before child
nodes are available. `WithChildren` returns a new snapshot and recalculates
ancestor totals, so an estimate can be refined when details arrive. The caller
owns retrieval and can populate branches incrementally from a cached index or an
async scan.

`MaxDepth` defaults to three levels, starting with the root's children. The
chart frames each expanded branch, with the parent total in the header when it
fits and its children inset below. Hover a
tile or use the keyboard to read its path, value, and share of its parent. A
deferred tile shows that child details are pending.

`TileSpacing` sets the gap between tiles and `BranchPadding` sets the side
and bottom insets inside expanded branches. Both are measured in DIPs and
default to 2 and 8. Set `TileCornerRadius` to 0 for square corners, or use
a positive radius. Automatic rounding uses 4 DIPs for leaves and 6 DIPs for
expanded branches. Use `DataLabel` with `Mode="Label"` to show just the
names. In the automatic layout, `ValueLabelOpacity` sets the opacity of
secondary values from 0 to 1. Contrast themes use full opacity and the
inspector always reports values.

Set `TreemapChart.Layout` to choose how siblings divide the available space.

- `TreemapLayouts.Squarified` sorts by value and favors compact rectangles. This is the default.
- `TreemapLayouts.SliceAndDice` preserves input order, alternating columns and rows at each level.
- `TreemapLayouts.Binary` splits roughly weight-balanced groups along the longer side of each rectangle.

A custom `ITreemapLayout` receives the input nodes, available bounds, and
one-based depth at each visible level. Return bounds in plot coordinates,
identified by the nodes' input indices. Placement order determines keyboard
inspection order. Treemap supplies spacing, branch expansion, and inspection.
The strategy runs on the UI thread when the chart lays out its tiles.

```csharp
using JPSoftworks.DesktopToolkit.Charts;
using Windows.Foundation;

// Assign new ReverseSlices() to TreemapChart.Layout.
sealed class ReverseSlices : ITreemapLayout
{
    public IReadOnlyList<TreemapPlacement> Arrange(
        IReadOnlyList<HierarchyChartNode> nodes, Rect bounds, int depth)
    {
        var reversed = nodes.Reverse().ToArray();
        return TreemapLayouts.SliceAndDice.Arrange(reversed, bounds, depth)
            .Select(tile => new TreemapPlacement(nodes.Count - 1 - tile.NodeIndex, tile.Bounds))
            .ToArray();
    }
}
```

### Icicle

```xml
<charts:IcicleChart Data="{x:Bind FolderData}" Height="360"
                     Orientation="Horizontal" ValueFormat="0.#' GB'"
                     AutomationProperties.Name="Workspace folder sizes by hierarchy level" />
```

Bind the same `HierarchyChartData` snapshot as a Treemap. Icicle draws the
root and up to `MaxDepth` levels below it. Levels run from top to bottom by
default, or from left to right with `Orientation="Horizontal"`. Each child
occupies its share of its parent's span. Deferred branches use their known
totals and reveal another level when the caller supplies children with
`WithChildren`. Hover a tile or focus the chart and use the arrow keys to
read its path, value, and share of its parent.

### Sunburst

```xml
<charts:SunburstChart Data="{x:Bind FolderData}" Height="400"
                      MaxDepth="3" StartAngle="-90" ValueFormat="0.#' GB'"
                      AutomationProperties.Name="Workspace folder sizes in concentric rings" />
```

The root occupies the center. Each ring represents another level, and each
segment occupies its share of its parent's angle. `MaxDepth` limits the rings
outside the root. `StartAngle` is measured in degrees clockwise from the right
and defaults to -90, so the first branch begins at the top. Deferred branches
occupy their known share until children arrive. Inspect any segment for its path,
value, and share of its parent, including segments too small for labels.

Treemap, Icicle, and Sunburst raise `NodeInvoked` when a tile or segment is tapped or activated
with Enter during keyboard inspection. A handler can set `Handled` to consume
the input and dismiss the inspector. Use `TryGetTileBounds` for the animation
anchor and assign a new `HierarchyChartData` rooted at the chosen branch.
The gallery demonstrates zooming in and returning to an ancestor through a
breadcrumb trail.

For built-in navigation, set `IsDrillDownEnabled="True"`.
An unhandled branch invocation enters that branch. Backspace moves up.
Use `TryNavigateTo(key)`, `CurrentRootKey`, `CanNavigateBack`
and `TryNavigateBack()` to provide a breadcrumb
or Back button. The original data remains available. A removed branch
returns the view to the root. Load deferred children in the host before
navigating into them. Selection takes priority over invocation on tap.

### Radial gauge

```xml
<charts:RadialGauge x:Name="Battery" Height="176" Maximum="100"
                    Value="68" ValueFormat="0'%'"
                    AutomationProperties.Name="Battery charge" />
```

```csharp
Battery.SetBands(
    new RadialGaugeBand(0, 20, Color.FromArgb(255, 212, 68, 78), "Low"),
    new RadialGaugeBand(20, 40, Color.FromArgb(255, 190, 125, 36), "Reserve"),
    new RadialGaugeBand(40, 100, Color.FromArgb(255, 43, 151, 110), "Normal"));
```

Use `Minimum`, `Maximum`, and `Value` to set or bind the range. The default
range is 0 to 1. `ValueFormat` formats the visible and accessible value label
without changing the numeric value exposed by UI Automation.

Call `SetBands` on the UI thread with finite, non-overlapping intervals in
the gauge's units. Bands are clipped to the visible range. Each starts at
its lower bound and ends before its upper bound, with the gauge maximum
included in a band that ends there. The active band's optional label is
visible alongside the value and available through UI Automation. Call
`SetBands()` to clear the bands.

The body of the gauge exposes the value for inspection and context
menus. Selection requires a hit on the progress arc, needle or a band.

When `IndicatorColorMode="ActiveBand"` and a band matches, its brush takes
priority. Otherwise an `IndicatorBrush` supplied locally, by a binding or
by a style takes priority over `Palette`. The default template
now supplies the accent brush on the arc, so an unset `IndicatorBrush`
reads as null. High contrast skips the palette and band colors.

The original four-argument band constructor is unchanged. For keyed
selection or a per-band appearance, pass `RadialGaugeBandOptions`.
Its properties are set during construction so the band stays immutable.

```csharp
var reserve = new RadialGaugeBand(20, 40, Color.FromArgb(255, 190, 125, 36),
    "Reserve", new RadialGaugeBandOptions { Key = "reserve" });
Battery.SetBands(reserve);
Battery.TrySelectSeriesByKey("reserve");
```

The default `BandPlacement="Inner"` draws a separate threshold arc.
`BandPlacement="Track"` colors the main arc and shows a needle. Use
`IndicatorMode` to choose Auto, Needle, Progress, or Both. With thresholds
on the track, an explicit progress arc runs just inside the track.

Set `IndicatorColorMode="ActiveBand"` to color the value arc from the current band.
Uncovered values and contrast themes use the normal indicator brush.
Set `StartAngle` in degrees clockwise from the right and `SweepAngle` to a
value greater than zero and up to 360 degrees. Both default to 180, which
draws the upper semicircle from left to right. `StartAngle="135"` with
`SweepAngle="270"` gives a wider arc with a gap at the bottom. Set
`IsDirectionReversed="True"` to swap the minimum and maximum endpoints along
the same arc. The fill, needle, and bands follow the reversed value direction.
`IsMirrored="True"` reflects the configured arc horizontally and can be used
with either value direction.
Set `CenterContentPosition="Center"` to anchor the value and status labels
at the center of the circle, including when the arc is rotated or mirrored.

### Usage meter and doughnut

Set `DoughnutGraph.SelectedOffset` in effective pixels to move selected pie
or doughnut slices outward. `DoughnutGraphSeries.Offset` permanently moves a
slice. The larger value wins. The renderer reserves space before selection,
limits the offset to one fifth of the smaller dimension, and moves the hit
region and tooltip anchor with the slice.

Doughnuts and radial gauges accept `CenterContent` and `CenterContentTemplate`
for noninteractive content. Clear both to restore the default labels. Pie mode
keeps the center clear of labels.

Bind `DoughnutGraph.Data` to a `DoughnutGraphData` snapshot and
`VerticalUsageBar.Data` to a `VerticalUsageBarData` snapshot. Each combines
series definitions and values in one update. Clearing the usage snapshot
reveals the meter's current `Value`. Use the streaming methods below for
producer-thread updates, and clear `Data` before switching to them.

```xml
<charts:VerticalUsageBar Orientation="Horizontal" Presentation="Compact"
    Maximum="256" Value="164" SegmentGap="2"
    ShowLegend="True" ValueFormat="0' GB'" Data="{x:Bind StorageData}"
    AutomationProperties.Name="Workspace drive capacity" />
```

`Presentation="Compact"` uses a solid 8-DIP track. Use `TrackThickness` to change its
thickness, and `SegmentGap` to separate contributions. The default template
shows unused capacity with a neutral tint. Set `Background` to customize the
unused segment in compact mode and the track fill in standard mode. Gaps use
equal whole-pixel widths and shrink together when a segment needs more room.
Compact gaps stay transparent. Use `LegendLayout`
for wrapping rows or a column, and `LegendPlacement` to choose a side.
`LegendValueMode` toggles the values, while `ValueFormat` formats both the
legend and inspection values. `ValueText` remains a separate headline.

Bind gauge thresholds through `RadialGauge.BandsSource` and replace the array
when thresholds change. Bind both live graph bounds together through
`LiveAreaGraph.ValueRange`. `HistoryDuration`, `TransitionDuration`, `GridMode`,
`GridSpacing`, and `IsPaused` also accept bindings.

Bind `LiveAreaGraph.SeriesSource` to a `LiveGraphSeriesCollection` to define
the sample columns from a view model. Replace the snapshot on the UI thread.
Keep names, keys and order unchanged to restyle existing history. Changing
any of them clears history. Coordinate changes with the producer so its next
sample uses the new column order. Clearing `SeriesSource` restores inline
`Traces` if present or lets you configure columns with `AddSeries`.
`AppendSample` works on a producer thread with all three setups.

```xml
<charts:LiveAreaGraph x:Name="Graph"
                      SeriesSource="{x:Bind ViewModel.LiveSeries, Mode=OneWay}" />
```

```xml
<charts:VerticalUsageBar Width="64" Height="180" Value="42" ValueText="42%" />
<charts:DoughnutGraph x:Name="Storage" Width="220" Height="270" ShowLegend="True"
                      CenterValue="42%" CenterLabel="used" />
<charts:DoughnutGraph x:Name="StoragePie" Height="250" Mode="Pie" ShowLegend="True" />
```

```csharp
Storage.AddSeries("Used", Color.FromArgb(255, 0, 120, 212));
Storage.AddSeries("Available", Color.FromArgb(255, 96, 117, 138));
Storage.SetValues(42, 58);
```

Use the same series and values for either shape. `Mode` defaults to
`Doughnut`, which uses `RingThickness`, `CenterValue`, and `CenterLabel`.
`Pie` draws contiguous sectors to the center. `GapAngle` applies to the
doughnut. `TransitionDuration` applies to both shapes.

`ShowLegend` enables the slice names and shares from the latest values.
The legend sits below the plot at narrow widths and beside it in wider
layouts. Scroll through longer legends to see every slice. `ValueFormat`
sets the numeric format for the input amount in the inspector.

Create controls and configure their properties and series on the UI thread.
`AppendSample` and both `SetValues` methods accept calls from producer threads;
`SetValues` coalesces pending updates. The library does not sample data for you.
Stop your own producers when the hosting page unloads.

Configure every series before sending values. Values must be finite and match
the configured series count. Meter and doughnut contributions must be non-negative.
Live graph timestamps must be chronological. Appending while paused is rejected.
`LiveAreaGraph.Clear()` removes history and preserves series; `DoughnutGraph.Clear()`
transitions slices to zero. Set `TransitionDuration` to zero for immediate updates.

Stacked meter `SetValues` deliberately does not change `Value` or `ValueText`.
Set them separately to expose the appropriate headline value to UI Automation.
Contributions use the meter's range units and add up to the used capacity.
Unused capacity stays outside the series stack. In this example, apps and
media share a 256 GB drive.

```csharp
StorageMeter.Orientation = Microsoft.UI.Xaml.Controls.Orientation.Horizontal;
StorageMeter.Maximum = 256;
StorageMeter.AddSeries("Apps", new Microsoft.UI.Xaml.Media.SolidColorBrush(Color.FromArgb(255, 0, 120, 212)));
StorageMeter.AddSeries("Media", new Microsoft.UI.Xaml.Media.SolidColorBrush(Color.FromArgb(255, 156, 93, 216)));
StorageMeter.SetValues(64, 96);
StorageMeter.Value = 160;
StorageMeter.ValueText = "160 GB";
```

## Legends

Set `ShowLegend` on a chart with a built-in legend. Series entries pack by
content width and wrap to fit. Use `LegendLayout` for a column or wrapping
rows, `LegendAlignment` for positioning, and `LegendItemSpacing` for
the space between entries in the main direction. The defaults are `Auto`
layout, `Left` alignment, and 12 DIPs of spacing.
Long legends for bar, line, scatter, spider, and doughnut charts can scroll
within the chart.

Use `LegendPlacement` to position a built-in legend at `Top`, `Bottom`,
`Start`, or `End` relative to the plot. `Start` and `End` follow the chart's
flow direction and default to a column. `Auto` keeps each chart's default,
including responsive doughnut placement. On `VerticalUsageBar`, `Auto` places
the legend below a horizontal track or at the end of a vertical track. It keeps
wrapping rows for both orientations. An explicit `Start` or `End` defaults to a
column. Set `LegendLayout` to `Horizontal` or `Vertical` to override the arrangement
without moving the legend.

```xml
<charts:LineChart Data="{x:Bind History}" ShowLegend="True"
    LegendPlacement="End"
    LegendItemSpacing="12"
    LegendValueMode="Value"
    LegendHoverEffect="Emphasize" />
```

Set `LegendHoverEffect="Emphasize"` to emphasize the matching series or slice while
pointing at a legend entry. The default is `None`. `LegendValueMode="Hidden"`
shows names alone. `Value` shows the last non-missing observation per line or bar
series, the last X/Y pair for scatter, or the current amount for slices and
usage segments. Doughnuts and pies show percentage shares by default.
Usage bars show values by default. Spider legends show series names. Heatmap legends
are color keys and support `LegendAlignment`.

Set `LegendItemTemplate` to change the contents of each entry. The
template receives a `ChartLegendItem` with `Name`, `ValueText`, `Fill`, `Stroke`,
and `Pen`. The pen exposes the resolved line
style for line, spider, and live series. It is null for non-line swatches.
Use one-way bindings for entries whose values change. Heatmap color
keys expose the formatted scale value in `Name`.

Place a `ChartLegendView` anywhere in the page layout and point its `Chart`
property at a chart that supplies a legend. For charts with a built-in legend,
set `ShowLegend="False"` to hide the built-in copy. `LiveAreaGraph` supplies
solid, patterned, and fill-only swatches. Set `LegendValueMode="Value"` on
the graph to show the latest samples using `TooltipValueFormat` and `TooltipValueSuffix`.
The detached view uses the chart's swatches, formatted values, item template,
and supported hover highlighting. With `LegendLayout="Auto"`, the
detached view uses a column. Give the view a constrained height when it should scroll.

```xml
<Grid ColumnDefinitions="*,Auto" ColumnSpacing="12">
    <charts:LineChart x:Name="Timeline" Data="{x:Bind History}" ShowLegend="False"
        LegendValueMode="Value" LegendHoverEffect="Emphasize" />
    <charts:ChartLegendView Grid.Column="1" Chart="{x:Bind Timeline}"
        VerticalAlignment="Center" MaxHeight="220" />
</Grid>
```

```xml
<DataTemplate x:Key="LegendEntry" x:DataType="charts:ChartLegendItem">
    <StackPanel Orientation="Horizontal" Spacing="6">
        <Border Width="8" Height="8" CornerRadius="4"
                Background="{x:Bind Fill, Mode=OneWay}" />
        <TextBlock Text="{x:Bind Name, Mode=OneWay}" />
        <TextBlock Text="{x:Bind ValueText, Mode=OneWay}" />
    </StackPanel>
</DataTemplate>
```

Apply the resource with `LegendItemTemplate="{StaticResource LegendEntry}"`.

In **Chart legends**, change the placement and layout, then try hiding or
selecting a series by tapping its legend item. **Show all** restores the series.

## Data inspection

Hover the plot to inspect values. To inspect with the keyboard, tab to the
chart, use Left/Right to move through its values, Home/End to jump, and Escape
to dismiss the readout. The bar chart, line chart, pie, doughnut, usage meter,
and radial gauge also support tapping the plot. In a right-to-left layout,
the horizontal arrows follow the displayed direction.

Set `AutomationProperties.Name` or `AutomationProperties.LabeledBy` to describe
what the chart measures. The default name identifies the chart type. The gauge
and usage bar also report the value and bounds through the read-only UI
Automation range pattern.

- Bar charts display the category, series, and original value. A 100% stacked
  segment also shows its share. Set `InspectionMode` to `Category` to compare
  series in a category, or `Series` to compare categories in one series.
- Line charts snap to the nearest X with data and list the available series at
  that X. Missing values stay absent, and stacked area displays raw contributions.
  The inspection guide eases between samples over 120 milliseconds. Set
  `InspectionGuideTransitionDuration` to tune that movement, or set it to zero for
  instant movement. The guide also follows `AnimationMode`.
- Spider charts list the measurements for all series on the selected spoke.
- Heatmaps show the selected cell's label or date and its value. Use Left/Right
  to move between columns and Up/Down to move between rows.
- Live graphs show series values and the sample age at the inspection position.
  Tap to pin the readout and tap the same position again to dismiss it.
  Series selection takes precedence when enabled. Keyboard inspection announces
  the values to assistive technology. Background refreshes stay quiet.
- Pie and doughnut slices display their input value and their share of the total.
- Usage meters show the headline value or the selected contribution.
- Radial gauges show the current value, status, and range, or the limits of a
  selected threshold band.

Set `IsInspectionEnabled="False"` to disable inspection on any of
the controls, including `LiveAreaGraph`.
Use `InspectionHoverDelay` to adjust the initial pointer dwell on any
chart. The default is 200 milliseconds for popups and immediate for the
live graph's default style. Keyboard and touch inspection open immediately.
Use `InspectorCardTransitionDuration` to change the card's 90-millisecond
slide or set it to zero for instant movement. Windows animation preferences
also apply. On a line chart, `InspectionGuideTransitionDuration` controls the guide.

```xml
<charts:LineChart Data="{x:Bind Data}" ShowLegend="True"
    AxisPresentation="Subtle"
    InspectionHoverDelay="0:0:0"
    InspectorCardTransitionDuration="0:0:0.09" />
```

Give each chart an `AutomationProperties.Name` that identifies its data.
Set `InspectionTemplate` to supply the readout. The template
receives `ChartInspectionContent` with formatted `Text`, formatted `Rows`
and their swatches, and structured `Values` containing the data and its items
where available. Use one-way binding to follow the current target.

```xml
<DataTemplate x:Key="Readout" x:DataType="charts:ChartInspectionContent">
    <TextBlock Text="{x:Bind Text, Mode=OneWay}" TextWrapping="Wrap" />
</DataTemplate>
```

Apply the resource with `InspectionTemplate="{StaticResource Readout}"`.
The live graph creates the custom readout when inspection opens.

When replacing the chart's chrome, provide a `PART_Inspector` popup with a
`ContentControl` child. An optional `PART_InspectorReadout` (`ContentPresenter`)
in that child's template receives the formatted rows or the custom readout.
Its location within the template can vary.

To retain keyboard inspection when replacing `BarChart.Data`, supply stable
`categoryKeys` in the data constructor and set `Key` on each series. Category
inspection needs category keys, and series inspection needs series keys.

### Context menus for chart data

Assign an `IChartContextMenuProvider` to `ContextMenuProvider`.
Right-click or press and hold a chart item to request a flyout. For keyboard
input, focus the chart, select an item with the arrow keys, and press Shift+F10
or the context menu key. For a shared menu for the whole chart, use WinUI's
`ContextFlyout`, which takes precedence when set.

```csharp
using JPSoftworks.DesktopToolkit.Charts;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

// In the page constructor after InitializeComponent:
// Folders.ContextMenuProvider = new FolderMenuProvider(OpenFolder);
sealed class FolderMenuProvider(Action<HierarchyChartNode> openFolder) : IChartContextMenuProvider
{
    public FlyoutBase? CreateFlyout(ChartContextMenuRequest request)
    {
        if (request.Points is not [{ Kind: ChartDataPointKind.HierarchyNode, Context.Item: HierarchyChartNode node }] || node.Children.Count == 0)
        {
            return null;
        }

        var menu = new MenuFlyout();
        var open = new MenuFlyoutItem { Text = "Open folder" };
        open.Click += (_, _) => openFolder(node);
        menu.Items.Add(open);
        return menu;
    }
}
```

The request carries the chart, an anchor position in chart coordinates, the
formatted inspection text, and the targeted data. Hierarchy charts include the
node. Bar charts use the active `InspectionMode`, including grouped bars, and
line charts include the available samples at the selected X. Scatter charts,
live graphs, pie and doughnut charts, usage meters, and radial gauges supply
their corresponding inspection data. Return null when the target has no
applicable commands.

Doughnut charts and usage meters follow `AnimationMode`. When
animations are disabled, updates apply immediately.

The default templates follow the application theme. Override standard control
brushes, border, corner radius, or the control template as appropriate. Some
chart options are CLR properties rather than dependency properties; configure
those in code when dynamic binding is required.

## Styling and theming

Use the guide for the control you want to style. The gallery's **Styling**
link shows the same guidance and a copyable XAML example next to each live
preview. For the timeline overview, open **Memory analysis**.

### Shared styling

- Set appearance through an app-level or page-level keyed `Style`. Put it in a `ResourceDictionary` with `xmlns:charts="using:JPSoftworks.DesktopToolkit.Charts"`, then assign it with `Style="{StaticResource YourStyleKey}"`. Use local properties or bindings for per-instance differences.
- Where the template binds them, `Background`, `BorderBrush`, `BorderThickness`, `CornerRadius`, `Padding`, and `Foreground` style the surface and text. `CornerRadius` rounds the frame. Chart-specific radius settings affect the plotted marks.
- Use theme resources for surfaces and text. Set `Palette` on any chart. See [Color palettes](#color-palettes) for override rules. Check light, dark, and contrast themes with your actual data.
- `AxisPresentation` controls axis chrome on supported charts. `Hidden` gives the plot more space and keeps reference lines available. `ChartAxisOptions` provides per-axis settings. Use `GridLineBrush` for Cartesian grid strokes and `AxisLineBrush` for baselines. Grid strokes use the chart's `BorderBrush` when no grid brush is supplied.
- Use `LegendLayout`, `LegendAlignment`, `LegendItemSpacing`, `LegendValueMode`, and `LegendHoverEffect` on supported series legends. Use `IsInspectionEnabled`, `InspectionHoverDelay`, and `InspectorCardTransitionDuration` to configure the inspector. Keep an `AutomationProperties.Name` that describes the data.
- To replace the chrome, start with the current control template in `Themes/Generic.xaml`. Keep the listed part names, types, and visual states for the features you use. Preserve `TemplateBinding` values and keyboard focus visuals, and give the plot a positive size. For most charts, a transparent `PART_Plot` background receives input. `PART_Inspector` is a `Popup` whose child is a `ContentControl`.
- For interactive legends, copy `ChartLegendToggleStyle` and the implicit `ToggleButton` style in the legend host's resources. The host is `PART_Legend` on charts and `PART_ScrollViewer` on `ChartLegendView`. These styles keep checked entries transparent on hover, press and disable.
- For a custom radial gauge template, retain `ChartGaugeIndicatorStyle` in the `PART_Plot` resources to keep the theme accent. Without that style, the arc falls back to the gauge foreground when no indicator brush or palette is set.
- Use regular setters before retemplating. The control renders its plot into the template host. Keep the inspector's `PART_InspectorReadout` if deriving from the supplied inspector template and retaining its swatches.

### BarChart

- **Appearance** Set `Orientation` and `Mode` for rows, columns, and grouped or stacked bars. A finite `BarSpacing` fills the category span with the requested gap. `SegmentGap`, `SegmentCornerRadius`, and `SegmentRounding` style stacks. `OuterCorners` keeps joined edges square and `AllCorners` rounds every segment.
- **Colors and labels** Use `BarChartSeries.Brush` to pin a series color or `Palette` for theme-aware defaults. `CategoryAxis` controls category labels and `ValueAxis` controls numeric labels, grid lines, and reference lines. `ShowLegend` and `LegendPlacement` control the series key.
- **Template parts** Keep `PART_Plot` (`Canvas`), `PART_Legend` (`Panel`) for the series key, `PART_Details` (`TextBlock`) for the inline readout, and `PART_Inspector` for the popup.
- **Gallery** In **Sign-ups by platform**, choose **Outline a segment** to mix hollow and filled bars. Try a different orientation, gap or corner radius.

```xml
<Style x:Key="CompactStack" TargetType="charts:BarChart">
    <Setter Property="Orientation" Value="Horizontal" />
    <Setter Property="Mode" Value="Stacked100" />
    <Setter Property="SegmentGap" Value="3" />
    <Setter Property="SegmentCornerRadius" Value="4" />
    <Setter Property="SegmentRounding" Value="AllCorners" />
    <Setter Property="AxisPresentation" Value="Hidden" />
</Style>
```

### LineChart

- **Appearance** Use `AreaFillMode`, `Interpolation`, and `Mode` to choose a line, smooth trend, or stacked area. Set `LineChartSeries.LineColor`, `Fill`, `FillColor`, `FillBrush`, `Pen`, and its `AreaFillMode` override for individual series.
- **Colors and labels** Use `XAxis` and `YAxis` for independent labels and grid lines. Add targets through `ChartAxisOptions.ReferenceLines` and events through `Milestones`. `ShowLegend` and `LegendPlacement` control the series key. `InspectionGuideTransitionDuration` controls the inspection guide.
- **Template parts** Keep `PART_Plot` (`Canvas`), `PART_Legend` (`Panel`), `PART_Details` (`TextBlock`), and `PART_Inspector`.
- **Gallery** In the gallery, compare **Latency by request rate** with **Compact latency trend** and try the fill and interpolation options on **Sensor temperatures by time (UTC)**.

```xml
<Style x:Key="CompactTrend" TargetType="charts:LineChart">
    <Setter Property="MinHeight" Value="0" />
    <Setter Property="Padding" Value="0" />
    <Setter Property="BorderThickness" Value="0" />
    <Setter Property="Background" Value="Transparent" />
    <Setter Property="AreaFillMode" Value="Zero" />
    <Setter Property="Interpolation" Value="Monotone" />
    <Setter Property="ShowLegend" Value="False" />
    <Setter Property="AxisPresentation" Value="Hidden" />
</Style>
```

### LineChartOverview

- **Appearance** Set `Height`, `Padding`, `Background`, `BorderBrush`, `BorderThickness`, and `CornerRadius` to fit the overview into a dashboard. `Foreground` colors the viewport outline.
- **Colors and labels** Bind `Target` to the main `LineChart`. The overview takes trace data and series colors from that chart. Assign the series colors or `Palette` on the target.
- **Template parts** Keep `PART_Track` (`Canvas`) and give it a hit-testable background, such as `Transparent`, so panning and resize handles can receive input.
- **Gallery** In the gallery, open **Memory analysis** and use the overview above the linked charts. The viewport outline and handles remain visible while zooming.

```xml
<Style x:Key="TimelineNavigator" TargetType="charts:LineChartOverview">
    <Setter Property="Height" Value="52" />
    <Setter Property="Padding" Value="8,4" />
    <Setter Property="CornerRadius" Value="6" />
    <Setter Property="Foreground" Value="{ThemeResource AccentTextFillColorPrimaryBrush}" />
</Style>
```

### ScatterChart

- **Appearance** Set `Marker` on `ScatterSeries` or `ScatterPoint` in XAML. For snapshots use `ScatterChartSeries.Marker` for the symbol or `MarkerSize` for the default diameter. Use `ScatterChartSeries.MarkerColor` for an explicit color or `Palette` for defaults.
- **Colors and labels** Use `XAxis` and `YAxis` for the separate dimensions. Reference lines can mark limits on either axis and `Milestones` can highlight individual points. `ShowLegend` and `LegendPlacement` control the series key.
- **Template parts** Keep `PART_Plot` (`Canvas`), `PART_Legend` (`Panel`), `PART_Details` (`TextBlock`), and `PART_Inspector`.
- **Gallery** In **Request size versus latency**, drag a rectangle to select points or switch to zoom. Adjust **Marker size** and compare with **Scatter with subtle axes**.

```xml
<Style x:Key="CompactScatter" TargetType="charts:ScatterChart">
    <Setter Property="MarkerSize" Value="6" />
    <Setter Property="GridLineVisibility" Value="Collapsed" />
    <Setter Property="AxisPresentation" Value="Subtle" />
    <Setter Property="LegendItemSpacing" Value="8" />
</Style>
```

### SpiderChart

- **Appearance** Set `RingCount` for the rings and `FillMode` for filled profiles. `SpiderChartSeries.LineColor` and `FillColor` override the palette and derived fill.
- **Colors and labels** Use `AxisLabelBrush` and `AxisLineBrush` for labels and radial guides. `AxisOptions` controls label visibility and opacity as well as the radial guides. This legend displays series names.
- **Template parts** Keep `PART_Plot` (`Canvas`), `PART_Legend` (`Panel`), `PART_Details` (`TextBlock`), and `PART_Inspector`.
- **Gallery** In the gallery, toggle the area fill and use **Options** to compare the axes and palettes.

```xml
<Style x:Key="ProfileRadar" TargetType="charts:SpiderChart">
    <Setter Property="RingCount" Value="4" />
    <Setter Property="FillMode" Value="OutlineOnly" />
    <Setter Property="AxisPresentation" Value="Subtle" />
    <Setter Property="LegendAlignment" Value="Center" />
</Style>
```

### HeatmapChart

- **Appearance** Use [numeric color scales](#numeric-color-scales) to map continuous or stepped values to both theme variants.
- **Colors and labels** `CellAspectRatio`, `CellSpacing`, and `CellCornerRadius` shape the grid. Set `DataLabel` to show labels or formatted values inside cells. Use `RowAxis` and `ColumnAxis` for axis label visibility and opacity. `ShowLegend` toggles the color key and `LegendAlignment` positions it.
- **Template parts** Keep `PART_Plot` (`Canvas`) for the drawing surface, `PART_Legend` (`Panel`) for the color key, `PART_Details` (`TextBlock`), and `PART_Inspector`.
- **Gallery** Select a cell in **Temperature by month and hour** to read its value. Switch between server names, values and both in **Heatmap cell labels**, or customize **Request latency by region**.

```xml
<Style x:Key="ActivityTiles" TargetType="charts:HeatmapChart">
    <Setter Property="CellAspectRatio" Value="1" />
    <Setter Property="CellSpacing" Value="3" />
    <Setter Property="CellCornerRadius" Value="2" />
    <Setter Property="LegendAlignment" Value="Right" />
</Style>
```

### SankeyChart

- **Appearance** Set `NodeWidth` and `NodeSpacing` to size the columns. Use `NodeLabelPlacement="BetweenNodes"` to reclaim the margins. `NodeLabel` and `LinkLabel` each inherit `DataLabel` when unset.
- **Colors and labels** Choose `Source`, `Target` or `Gradient` with `LinkFillMode`. Per-link fills take priority. `LinkOpacity` applies to the whole ribbon or just the center with `LinkOpacityMode="FadeMiddle"`.
- **Template parts** Keep `PART_Plot` (`Canvas`) and `PART_Inspector`.
- **Gallery** Use the sidebar to compare link fills, opacity, node spacing, widths and labels.

```xml
<Style x:Key="CompactFlows" TargetType="charts:SankeyChart">
    <Setter Property="NodeWidth" Value="12" />
    <Setter Property="NodeLabelPlacement" Value="BetweenNodes" />
    <Setter Property="LinkFillMode" Value="Gradient" />
    <Setter Property="LinkOpacityMode" Value="FadeMiddle" />
    <Setter Property="LinkOpacity" Value="0.35" />
    <Setter Property="NodeSpacing" Value="8" />
    <Setter Property="NodeLabel">
        <Setter.Value>
            <charts:ChartLabel Mode="Label" />
        </Setter.Value>
    </Setter>
    <Setter Property="Padding" Value="8" />
</Style>
```

### FunnelChart

- **Appearance** `Presentation=Stages` uses `StageAlignment`, `StageShape`, `StageSpacing`, and `StageCornerRadius` to shape each band. Use `Presentation=Flow` for connected cohort ribbons and `ShowLegend` for their key.
- **Colors and labels** Set `DataLabel` and `ValueFormat` for stage labels. Use `Palette` for defaults or assign `FunnelChartStage.Brush` and `FunnelChartSeries.Brush` for explicit colors.
- **Template parts** Keep `PART_Plot` (`Canvas`), `PART_Legend` (`Panel`) for the Flow legend, and `PART_Inspector`.
- **Gallery** In the gallery, adjust **Trial to paid subscription** in its sidebar and compare it with **Support requests by channel**.

```xml
<Style x:Key="RoundedFunnel" TargetType="charts:FunnelChart">
    <Setter Property="StageAlignment" Value="Left" />
    <Setter Property="StageShape" Value="Tapered" />
    <Setter Property="StageSpacing" Value="6" />
    <Setter Property="StageCornerRadius" Value="6" />
</Style>
```

### TreemapChart

- **Appearance** `TileSpacing` separates neighbors, `BranchPadding` insets nested tiles, and `TileCornerRadius` rounds tiles. Use `MaxDepth` and `Layout` to control the level of detail and packing algorithm.
- **Colors and labels** Set `DataLabel` for tile content and `ValueLabelOpacity` for secondary values. `ValueFormat` formats them, `Foreground` sets label color, and `Palette` supplies branch hues.
- **Template parts** Keep `PART_Plot` (`Canvas`) and `PART_Inspector`.
- **Gallery** In the gallery, use the layout, depth, tile spacing, and label options on the folder-size sample.

```xml
<Style x:Key="NestedTiles" TargetType="charts:TreemapChart">
    <Setter Property="MaxDepth" Value="3" />
    <Setter Property="TileSpacing" Value="2" />
    <Setter Property="BranchPadding" Value="4" />
    <Setter Property="TileCornerRadius" Value="4" />
    <Setter Property="DataLabel">
        <Setter.Value>
            <charts:ChartLabel Mode="LabelAndValue" />
        </Setter.Value>
    </Setter>
    <Setter Property="ValueLabelOpacity" Value="0.65" />
</Style>
```

### IcicleChart

- **Appearance** `Orientation` selects the depth direction and `MaxDepth` sets the number of visible levels. Use `Padding` to inset the whole chart.
- **Colors and labels** `Palette` supplies branch hues. `Foreground` colors labels. `DataLabel` controls the text inside tiles and `ValueFormat` formats them.
- **Template parts** Keep `PART_Plot` (`Canvas`) and `PART_Inspector`.
- **Gallery** In **Workspace folder sizes**, switch **Level direction** and **Visible levels**. Use **Options** to compare the palettes.

```xml
<Style x:Key="HorizontalHierarchy" TargetType="charts:IcicleChart">
    <Setter Property="Orientation" Value="Horizontal" />
    <Setter Property="MaxDepth" Value="3" />
    <Setter Property="Padding" Value="8" />
</Style>
```

### SunburstChart

- **Appearance** `StartAngle` rotates the ring layout and `MaxDepth` limits the visible hierarchy. Labels follow the arc where they fit.
- **Colors and labels** Use `Palette` for branch hues, `Foreground` for text, and `ValueFormat` for center and inspected values.
- **Template parts** Keep `PART_Plot` (`Canvas`) and `PART_Inspector`.
- **Gallery** In the gallery, rotate the folder-size Sunburst and try showing fewer levels before choosing colors under **Options**.

```xml
<Style x:Key="RotatedHierarchy" TargetType="charts:SunburstChart">
    <Setter Property="StartAngle" Value="0" />
    <Setter Property="MaxDepth" Value="3" />
    <Setter Property="Padding" Value="8" />
</Style>
```

### LiveAreaGraph

- **Appearance** Use `Presentation="Sparkline"` for a minimal plot. Set `AreaFillMode`, `MarkerPlacement`, and `Interpolation` independently. The standard plot exposes `GridMode` and `GridSpacing`.
- **Colors and labels** Supply stroke and fill colors and `Pen` with `LiveGraphSeries`. Set `Background`, `BorderBrush`, `BorderThickness`, and `CornerRadius` for the frame. `TooltipValueFormat` and `TooltipValueSuffix` format the inspector.
- **Template parts** Keep `PART_CanvasHost` (`Grid`) for the Win2D surface. Retain `PART_Tooltip` (`Border`), `PART_TooltipTime` (`TextBlock`), and `PART_TooltipValues` (`StackPanel`) for the live inspection card. The `PresentationStates` group switches between `Standard` and `Sparkline`.
- **Gallery** In the gallery, compare **Solid, dashed, and fill-only series** with the **CPU dashboard tile** sparkline.

```xml
<Style x:Key="TileSparkline" TargetType="charts:LiveAreaGraph">
    <Setter Property="Height" Value="72" />
    <Setter Property="Presentation" Value="Sparkline" />
    <Setter Property="AreaFillMode" Value="Minimum" />
    <Setter Property="MarkerPlacement" Value="Last" />
    <Setter Property="Background" Value="Transparent" />
    <Setter Property="BorderThickness" Value="0" />
</Style>
```

### VerticalUsageBar

- **Appearance** Use `Presentation="Compact"` for solid segments and `TrackThickness` for the cross-axis size. Set `SegmentGap` for separation and `CornerRadius` for the track ends. In the standard presentation, `FillOpacity`, `EdgeLineThickness`, `GridLineVisibility`, and `GridBrush` control the fill and guides.
- **Colors and labels** `IndicatorBrush` colors a single-value meter. Assign `VerticalUsageBarSeries.IndicatorBrush` for individual segments. Use `ShowLegend`, `LegendPlacement`, `LegendLayout`, `LegendValueMode`, and the shared legend settings for the key.
- **Template parts** Keep `PART_Track` (`FrameworkElement`) and `PART_IndicatorHost` (`Canvas`) for the meter. Wrap the track in `PART_TrackFrame` (`Border`) to retain `TrackThickness` and compact end rounding. To show unused compact capacity, place `PART_InactiveSegment` (`FrameworkElement`) in a canvas inside the track and give it a background brush. The default `PART_MeterRoot` (`Grid`) receives orientation-specific minimum sizes. Retain `PART_Grid` (`Canvas`), `PART_ValueText` (`TextBlock`), `PART_SegmentHighlight` (`Border`), `PART_Legend` (`ContentControl`), and `PART_Inspector` to preserve those features. Keep `Vertical` and `Horizontal` in `OrientationStates` and `Standard` and `Compact` in `PresentationStates`.
- **Gallery** Adjust the storage meter's track thickness from 4 to 30 DIPs.

```xml
<Style x:Key="UsageSegments" TargetType="charts:VerticalUsageBar">
    <Setter Property="Orientation" Value="Horizontal" />
    <Setter Property="Presentation" Value="Compact" />
    <Setter Property="TrackThickness" Value="22" />
    <Setter Property="SegmentGap" Value="2" />
    <Setter Property="CornerRadius" Value="6" />
    <Setter Property="ShowLegend" Value="True" />
</Style>
```

### RadialGauge

- **Appearance** `StartAngle` and `SweepAngle` define the arc. Set `ArcThickness` to a positive size in DIPs to override automatic thickness. `IsDirectionReversed` reverses the value progression and `IsMirrored` mirrors the arc horizontally. `CenterContentPosition="Center"` anchors the value and status to the circle center.
- **Colors and labels** Set `TrackBrush` and `IndicatorBrush`, or supply `RadialGaugeBand` colors through `BandsSource`. `IndicatorColorMode="ActiveBand"` applies the matching threshold color to the indicator. Format the value with `ValueFormat`.
- **Template parts** Keep `PART_Plot` (`Canvas`), `PART_Labels` (`FrameworkElement`), `PART_ValueLabel` (`TextBlock`), `PART_StatusLabel` (`TextBlock`), and `PART_Inspector`. Keep a `TranslateTransform` on `PART_Labels` for centering. `ArcStates` contains `SemicircleArc`, `CustomArc`, and `CenteredArc`.
- **Gallery** In **Battery charge**, change the arc and toggle the center label, threshold bands, and matching threshold color.

```xml
<Style x:Key="StatusGauge" TargetType="charts:RadialGauge">
    <Setter Property="StartAngle" Value="135" />
    <Setter Property="SweepAngle" Value="270" />
    <Setter Property="CenterContentPosition" Value="Center" />
    <Setter Property="IndicatorColorMode" Value="ActiveBand" />
    <Setter Property="ValueFormat" Value="0'%'" />
</Style>
```

### DoughnutGraph

- **Appearance** `RingThickness` and `GapAngle` apply to a doughnut. Set `Mode=Pie` for a solid pie with adjoining slices. Use `CenterLabel` and `CenterValue` for the ring's center text.
- **Colors and labels** Pass slice colors through `DoughnutGraphSeries`. Use `ShowLegend`, `LegendPlacement`, `LegendValueMode`, and `LegendHoverEffect` to configure the legend. `TransitionDuration` sets how quickly changing slice values settle.
- **Template parts** Keep `PART_CanvasHost` (`Grid`), `PART_Legend` (`ScrollViewer`), and `PART_Inspector`. `ShapeStates` switches between `Doughnut` and `Pie`. Keep `LegendBelow`, `LegendAbove`, `LegendStart`, and `LegendBeside` in `LegendStates` to support placement.
- **Gallery** In **Storage composition as a doughnut**, select a slice to move it outward. Turn on **Outline available space** to distinguish unused capacity in both charts. Adjust the offset on the pie.

```xml
<Style x:Key="RingSummary" TargetType="charts:DoughnutGraph">
    <Setter Property="RingThickness" Value="18" />
    <Setter Property="GapAngle" Value="2" />
    <Setter Property="ShowLegend" Value="True" />
    <Setter Property="LegendItemSpacing" Value="8" />
    <Setter Property="LegendHoverEffect" Value="Emphasize" />
</Style>
```
