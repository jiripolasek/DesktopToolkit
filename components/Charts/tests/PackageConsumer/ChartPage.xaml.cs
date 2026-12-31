// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;
using JPSoftworks.DesktopToolkit.Charts;
using JPSoftworks.DesktopToolkit.Localization;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;
using ChartPath = Microsoft.UI.Xaml.Shapes.Path;

namespace ChartsPackageConsumer;

public sealed partial class ChartPage : Page
{
    private static readonly Color SeriesColor = Color.FromArgb(255, 48, 128, 224);

    public ChartPaletteMap MemoryMap { get; } = new(["used", "free"]);

    public HeatmapColorScale ActivityScale { get; } = HeatmapColorScale.FromThemedPalette(
        ChartPalette.ActivityGreen, [0, 1, 3, 5, 8], ChartColorInterpolationMode.Stepped);

    public ChartColorSet FlowPalette { get; } = new(
        lightColors: [Microsoft.UI.Colors.Teal, Color.FromArgb(255, 255, 128, 0)],
        darkColors: [Color.FromArgb(255, 128, 160, 192), Microsoft.UI.Colors.White]);

    public LiveGraphSeriesCollection TimelineSeries { get; } = new(
        new LiveGraphSeries("Used", SeriesColor, Color.FromArgb(80, 48, 128, 224))
        {
            Fill = ChartBrush.LinearGradient(
                [new(0, SeriesColor), new(0.7, Microsoft.UI.Colors.SkyBlue), new(1, Microsoft.UI.Colors.Transparent)]),
            Marker = new ChartMarker
            {
                Shape = ChartMarkerShape.Triangle,
                Size = 12,
                Fill = ChartBrush.FromPalette(0),
                OutlinePen = new ChartPen { Color = SeriesColor, Thickness = 2 },
            },
            Pen = new ChartPen { Brush = ChartBrush.FromPalette(0), DashStyle = ChartDashStyle.Custom(5, 2, 1, 2), Thickness = 3 },
        });

    private ChartValueFormatter FormatOrders { get; } = static (point, text) =>
        point is { Kind: ChartDataPointKind.Bar, Key: "mon", SeriesKey: "orders" } ? text + "*" : null;

    private DateTimeOffset StartTime { get; } = new(2026, 1, 2, 9, 0, 0, TimeSpan.Zero);

    private DateTimeOffset EndTime => StartTime.AddHours(1);

    private DateTimeOffset StartMarkTime => StartTime.AddMinutes(10);

    public ChartPage()
    {
        InitializeComponent();
        RequestedTheme = Application.Current.RequestedTheme == ApplicationTheme.Light ? ElementTheme.Dark : ElementTheme.Light;
        Bindings.Update();
        Doughnut.AddSeries("Used", SeriesColor);
        Doughnut.SetValues(42);
        Timeline.MarkerPlacement = ChartMarkerPlacement.Last;
        Timeline.GridLinePen = new ChartPen { DashStyle = ChartDashStyle.Dotted, Thickness = 2 };
        ChartAxisAppearance.SetGridLinePen(Line, Timeline.GridLinePen);
        ChartInspection.SetCrosshairPen(Line, new ChartPen { DashStyle = ChartDashStyle.Dashed });
        Timeline.AppendSample(242);
        Bars.Data = new BarChartData(["Memory"], [new("Used", [42]) { Key = "used" }, new("Free", [18]) { Key = "free" }]);
        Line.Data = new LineChartData(
        [
            new LineChartSeries("Memory", [new LineChartPoint(0, 42), new LineChartPoint(10, 50)])
            {
                Pen = new ChartPen { DashStyle = ChartDashStyle.Dotted },
                Marker = new ChartMarker { Shape = ChartMarkerShape.Square, Size = 9 },
            }
        ]);
        BrushHost.RequestedTheme = RequestedTheme;
    }

    private int _profileChanges;

    private void OnProfileSelectionChanged(object? sender, ChartSelectionChangedEventArgs args)
    {
        if (ReferenceEquals(sender, InlineSpider) && args.AddedItems.Count == 1)
        {
            _profileChanges++;
        }
    }

    internal Task AppendBeforeLoadAsync()
    {
        var graph = InlineHistory;
        return Task.Run(() => graph.AppendSample(12));
    }

    private void VerifyMarkupExtensions()
    {
        VerifyTimeMarksAndPalettes();
        var series = InlineLine.Series[0];
        if (InlineLine.Palette != ChartPalette.Vivid
            || InlineLine.YAxisDefinition is not
                { Minimum: 0, Maximum: 100, LabelOpacity: 0.75, GridLineVisibility: ChartGridLineVisibility.Visible }
            || InlineHeat.DataLabel is not { Mode: ChartLabelMode.LabelAndValue, Position: ChartLabelPosition.Auto })
        {
            throw new InvalidOperationException("The palette, axis or data label did not load from markup.");
        }

        if (InlineLine.YAxisDefinition.References is not { Lines: [var line], Bands.Count: 0 }
            || line is not { Value: 80, Label: "80 ms budget" }
            || line.Pen?.DashStyle != ChartDashStyle.Dashed
            || InlineScatter.YAxisDefinition?.References is not { Bands: [var band], Lines.Count: 0 }
            || band is not { Start.Value: 13, End.Value: 17, Label: "Expected" }
            || band.CrossRange != (1d, 2d)
            || band.Fill?.Color != Windows.UI.Color.FromArgb(0x80, 0xD4, 0x81, 0x35))
        {
            throw new InvalidOperationException("The axis extensions lost a reference mark or its nested style.");
        }

        if (InlineScatter.Milestones?.Items is not
                [{ X: 2, Y: 12, Label: "First order", Marker: { Shape: ChartMarkerShape.Square, Size: 9 } } milestone]
            || milestone.Fill?.GradientStops is not [_, var middle, _]
            || Math.Abs(middle.Offset - 0.35) >= 0.000001
            || middle.Color != Microsoft.UI.Colors.MediumSeaGreen
            || milestone.Marker.Fill?.Color != Windows.UI.Color.FromArgb(0xFF, 0x29, 0x9A, 0xB3)
            || Timeline is not { Minimum: 200, Maximum: 400, ValueRange: { Minimum: 200, Maximum: 400 } })
        {
            throw new InvalidOperationException("The milestone or live range did not load from markup.");
        }

        if (InlineLine.GridLinePen != new ChartPen { DashStyle = ChartDashStyle.Dotted }
            || InlineLine.CrosshairPen is not { DashCap: PenLineCap.Square, DashOffset: 0.5, DashStyle.Dashes: [6, 2, 1, 2] }
            || InlineScatter.GridLinePen?.Brush != ChartBrush.Solid(Microsoft.UI.Colors.Gray) with { Opacity = 0.5 }
            || InlineScatter.GridLinePen?.DashStyle?.Dashes is not [4, 2]
            || series.Pen != new ChartPen { Color = Microsoft.UI.Colors.Teal, Thickness = 2, DashStyle = ChartDashStyle.Dashed }
            || series.DashStyle?.Dashes is not [5, 2.5])
        {
            throw new InvalidOperationException("The pen extensions lost a stroke setting or overwrote an inherited value.");
        }

        if (series.Marker is not { Shape: ChartMarkerShape.Diamond, Size: 8, IsVisible: true, Fill.PaletteIndex: 1 } marker
            || marker.OutlinePen?.Color != Microsoft.UI.Colors.White
            || marker.Fill.Palette != ChartPalette.Sunset
            || marker.Fill.CreateBrush(InlineLine.Palette, ElementTheme.Dark) is not LinearGradientBrush { GradientStops.Count: 2 } fill
            || fill.GradientStops[0].Color != ChartPalette.Sunset.DarkColors[1]
            || series.Appearance is not { FillOpacity: 0.5, Fill.GradientStops: [var start, var end] }
            || start.Color != Microsoft.UI.Colors.Teal
            || end.Color != Microsoft.UI.Colors.Transparent)
        {
            throw new InvalidOperationException("The nested marker, palette brush or area gradient did not load from markup.");
        }
    }

    private void VerifyTimeMarksAndPalettes()
    {
        if (Bars.Palette != ChartPalette.Signal || ChartPalette.GetCycleMode(Bars) != ChartPaletteCycleMode.Repeat
            || ChartPalette.GetMap(Bars) != MemoryMap || !MemoryMap.TryGetIndex("free", out var slot) || slot != 1
            || InlineHeat.ColorScale != ActivityScale || ActivityScale.ForTheme(ElementTheme.Dark).GetColor(8) != ChartPalette.ActivityGreen.DarkColors[4]
            || ChartPalette.Signal.GetColor(6) == ChartPalette.Signal.GetColor(0)
            || HeatmapColorScale.Diverging(ChartPalette.Balance, -8, 0, 24).GetColor(0) != ChartPalette.Balance.LightColors[2]
            || HeatmapColorScale.Sequential(ChartPalette.Tide, 0, 120).GetColor(60) != ChartPalette.Tide.LightColors[3])
        {
            throw new InvalidOperationException("The packaged palette, series keys or themed numeric scales did not resolve.");
        }

        if (Line.Viewport != new LineChartViewport(2, 8)
            || Line.VisibleViewport != Line.Viewport
            || InlineLine.Viewport != new LineChartViewport(StartTime, EndTime)
            || InlineLine.VisibleViewport != InlineLine.Viewport
            || InlineScatter.Viewport != new ScatterChartViewport(0.5, 2.5, 10, 20)
            || InlineScatter.VisibleViewport != InlineScatter.Viewport)
        {
            throw new InvalidOperationException("The line and scatter viewports did not apply after loading chart data.");
        }

        if (ChartRendering.GetPreference(InlineScatter) != ChartRenderingPreference.PreferMemory
            || ChartRendering.GetPreference(Line) != ChartRenderingPreference.Auto)
        {
            throw new InvalidOperationException("The attached rendering preference must apply only to its chart.");
        }

        Line.Viewport = null;
        InlineScatter.Viewport = null;
        if (InlineLine.Series[0].Points[0].Timestamp != StartTime
            || InlineLine.Series[0].Points[0].Timestamp?.Offset != TimeSpan.Zero
            || InlineHeat.Rows[0].Cells[0].Timestamp != StartTime)
        {
            throw new InvalidOperationException("The timestamp extension did not supply UTC coordinates to the line and heatmap.");
        }

        if (!ReferenceEquals(InlineFlow.Palette, FlowPalette))
        {
            throw new InvalidOperationException("The Sankey chart did not receive its bound custom palette.");
        }

        var checkpoint = (ChartAxis)Resources["CheckpointAxis"];
        var instant = StartTime.AddMinutes(30);
        if (checkpoint.References?.Lines is not [{ Label: "Checkpoint", Value: null } line]
            || line.Timestamp != instant
            || line.Pen?.DashStyle != ChartDashStyle.Dashed
            || InlineLine.Milestones?.Items is not [{ X: null, Label: "Deploy", Y: 15 } mark]
            || mark.Timestamp != instant
            || mark.Fill?.Color != Microsoft.UI.Colors.Teal
            || InlineLine.XAxisDefinition?.References?.Bands is not [var window]
            || window.Start.Timestamp != StartTime.AddMinutes(15)
            || window.End.Timestamp != StartTime.AddMinutes(45)
            || window.CrossRange != (10d, 20d)
            || window.Fill?.PaletteIndex != 1)
        {
            throw new InvalidOperationException("The time marks lost their UTC coordinates, cross bounds or styling.");
        }

        var accent = Color.FromArgb(255, 0, 120, 212);
        if (InlineScatter.Palette is not { Count: 6, HasGradients: false } categorical
            || !categorical.LightColors.SequenceEqual(ChartPalette.CreateFromAccent(accent, 6).LightColors)
            || InlineFunnel.Palette is not { Count: 3, HasGradients: false } ramp
            || !ramp.DarkColors.SequenceEqual(ChartPalette.CreateRamp(Microsoft.UI.Colors.Teal, 3).DarkColors)
            || InlineTree.Palette is not { Count: 2, HasGradients: true } gradient
            || !gradient.LightColors.SequenceEqual(ChartPalette.CreateGradientFromAccent(accent, 2).LightColors))
        {
            throw new InvalidOperationException("Generated XAML palettes differ from the chart factories.");
        }
    }

    private async Task VerifyInlineMarksAsync()
    {
        if (InlineBars.ValueAxisDefinition?.ReferenceItems is not
                [ReferenceLineItem { Label: "Goal", Value: 12 } line, ReferenceBandItem { Start: 12, End: 18 } band]
            || line.Pen?.DashStyle != ChartDashStyle.Dotted
            || InlineLine.MilestoneItems is not [{ Label: "Start" }, { Label: "End", Y: 18, Marker.Shape: ChartMarkerShape.Square }]
            || InlineScatter.MilestoneItems is not [{ X: 1 }, { X: 2, Y: 12 }]
            || InlineLine.MilestoneItems[1].Fill is not SolidColorBrush literal
            || literal.Color != Microsoft.UI.Colors.Teal)
        {
            throw new InvalidOperationException("The inline marks lost their order, bound values or nested styles.");
        }

        if (band.Fill is not LinearGradientBrush
            {
                EndPoint: { X: 1, Y: 0 }, Opacity: 0.75,
                GradientStops: [{ Offset: 0 } first, { Offset: 0.5 } left, { Offset: 0.5 } right, { Offset: 1 } last]
            }
            || first.Color != Microsoft.UI.Colors.Teal
            || left.Color != Color.FromArgb(0x80, 0x29, 0x9A, 0xB3)
            || right.Color != Microsoft.UI.Colors.Goldenrod
            || last.Color != Microsoft.UI.Colors.OrangeRed
            || InlineScatter.MilestoneItems[0].Fill is not LinearGradientBrush { GradientStops.Count: 2 } gradient
            || !ReferenceEquals(gradient, Resources["MilestoneGradient"]))
        {
            throw new InvalidOperationException("The inline or shared gradient lost its stops, direction or opacity.");
        }

        var axis = InlineLine.XAxisDefinition!;
        if (axis.ReferenceItems is not [ReferenceLineItem midpoint, ReferenceBandItem window]
            || midpoint.Timestamp != StartTime.AddMinutes(30)
            || window.StartTimestamp != StartTime
            || window.EndTimestamp != EndTime
            || InlineLine.MilestoneItems[0].Timestamp != StartMarkTime
            || InlineLine.MilestoneItems[1].Timestamp != EndTime.AddMinutes(-10))
        {
            throw new InvalidOperationException("Inline marks lost their bound or literal timestamps.");
        }

        static bool HasLabel(DependencyObject chart, string label) =>
            FindDescendant<TextBlock>(chart, item => item.Text == label) is not null;

        await WaitForAsync(() => HasLabel(InlineBars, "Goal") && HasLabel(InlineLine, "Deploy") && HasLabel(InlineScatter, "First order"));
        axis.References = null;
        InlineLine.Milestones = null;
        InlineScatter.Milestones = null;
        await WaitForAsync(() => HasLabel(InlineLine, "Midpoint") && HasLabel(InlineLine, "Window") && HasLabel(InlineLine, "Start"));
        await VerifyMarkThemeAsync(window, RequestedTheme);
        var appTheme = RequestedTheme == ElementTheme.Dark ? ElementTheme.Light : ElementTheme.Dark;
        RequestedTheme = ElementTheme.Default;
        await VerifyMarkThemeAsync(window, appTheme);
        ShowMarks.IsOn = false;
        await WaitForAsync(() =>
            !HasLabel(InlineBars, "Goal")
            && !HasLabel(InlineLine, "Window")
            && !HasLabel(InlineLine, "Start")
            && HasLabel(InlineLine, "Midpoint")
            && HasLabel(InlineLine, "End"));
        ShowMarks.IsOn = true;
        await WaitForAsync(() => HasLabel(InlineBars, "Goal") && HasLabel(InlineLine, "Window"));
        await WaitForAsync(() =>
            HasLabel(InlineLine, "Start")
            && HasLabel(InlineLine, "End")
            && HasLabel(InlineScatter, "Low")
            && HasLabel(InlineScatter, "High"));
    }

    private async Task VerifyMarkThemeAsync(ReferenceBandItem band, ElementTheme theme)
    {
        await WaitForAsync(() => MarkBrushReference.ActualTheme == theme
                                 && MarkBrushReference.Background is SolidColorBrush accent
                                 && band.Fill == accent
                                 && InlineLine.MilestoneItems[0].Fill == accent
                                 && InlineScatter.MilestoneItems[1].Fill == accent);
        if (!new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast)
        {
            var brush = MarkBrushReference.Background;
            await WaitForAsync(() => FindDescendant<Rectangle>(InlineLine, shape => shape.Fill == brush) is not null);
            await WaitForAsync(() => FindDescendant<Polygon>(InlineLine, shape => shape.Stroke == brush) is not null);
            await WaitForAsync(() => FindDescendant<Polygon>(InlineScatter, shape => shape.Stroke == brush) is not null);
        }
    }

    private async Task VerifyDataLabelsAsync()
    {
        await WaitForAsync(() => InlineBars.ValueAxisDefinition is { Maximum: 18, GridLineVisibility: ChartGridLineVisibility.Collapsed }
                                 && FindDescendant<TextBlock>(InlineBars, item => item.Text == "Mon\n012*") is not null);
        await WaitForAsync(() => FindDescendant<TextBlock>(InlineBars, item => item.Text == "Tue\n018" && item.FontSize == 18) is not null);
        await WaitForAsync(() => InlineHeat.DataLabel?.Mode == ChartLabelMode.LabelAndValue
                                 && InlineFlow.NodeLabel?.Mode == ChartLabelMode.Label
                                 && InlineFlow.LinkLabel?.Mode == ChartLabelMode.Value
                                 && FindDescendant<TextBlock>(InlineFlow, item => item.Text == "18 flow") is not null);
        await WaitForAsync(() => InlineFlow.NodeLabelPlacement == SankeyNodeLabelPlacement.BetweenNodes
                                 && InlineFlow.LinkFillMode == SankeyLinkFillMode.Gradient
                                 && InlineFlow.LinkOpacityMode == SankeyLinkOpacityMode.FadeMiddle
                                 && Math.Abs(InlineFlow.LinkOpacity - 0.4) < 0.0001
                                 && FindDescendant<Microsoft.UI.Xaml.Shapes.Path>(
                                     InlineFlow,
                                     path => path.Fill is LinearGradientBrush { GradientStops.Count: 3 } brush
                                             && brush.GradientStops[0].Color.A == 153
                                             && brush.GradientStops[0].Color.G == Microsoft.UI.Colors.Teal.G
                                             && brush.GradientStops[1].Color.A == 102
                                             && brush.GradientStops[2].Color.A == 153
                                             && brush.GradientStops[2].Color.G == Microsoft.UI.Colors.Orange.G) is not null);
        if (InlineBars.DataLabel?.ContrastMode != ChartLabelContrastMode.Light
            || InlineHeat.CellAspectRatio != 1.5
            || InlineHistory.MarkerPlacement != ChartMarkerPlacement.Endpoints
            || InlineLine.AreaFillMode != ChartAreaFillMode.Baseline
            || InlineLine.ViewportInteractions != ChartViewportInteractions.All
            || !InlineFlow.TrySelectLink("start", "end")
            || InlineFlow.SelectedPoint is not
                { Kind: ChartDataPointKind.SankeyLink, Key: "delivery", SourceKey: "start", TargetKey: "end" })
        {
            throw new InvalidOperationException("The declarative chart modes or link identity did not round-trip.");
        }

        if (InlineFlow.SelectionUnit != ChartSelectionUnit.DataPoint
            || ChartSelection.GetUnit(InlineFlow) != ChartSelectionUnit.DataPoint
            || InlineFlow.Nodes[0].Links[0].Direction != SankeyLinkDirection.Forward
            || InlineFlow.Nodes[1].Links[0].Direction != SankeyLinkDirection.Return
            || InlineFlow.FeedbackLinkPlacement != SankeyFeedbackLinkPlacement.Below
            || !InlineFlow.TrySelectLink("retry")
            || InlineFlow.SelectedPoint?.Index != 1
            || FindDescendant<Microsoft.UI.Xaml.Shapes.Path>(
                InlineFlow, path => path.Fill is LinearGradientBrush brush && brush.StartPoint.X > brush.EndPoint.X) is null)
        {
            throw new InvalidOperationException("The inline feedback link did not render or select.");
        }

        InlineFlow.ClearSelection();
        InlineFlow.NodeWidth = 100;
        InlineFlow.NodeLabelPlacement = SankeyNodeLabelPlacement.InNode;
        await WaitForAsync(() => FindDescendant<TextBlock>(InlineFlow, item => item.Text == "Start") is not null);
        ShowFlowLabels.IsOn = false;
        await WaitForAsync(() => InlineFlow.NodeLabel is { IsVisible: false, Mode: ChartLabelMode.Label }
                                 && InlineFlow.LinkLabel is { IsVisible: false, Mode: ChartLabelMode.Value }
                                 && FindDescendant<TextBlock>(InlineFlow, item => item.Text is "Start" or "18 flow") is null);
        ShowFlowLabels.IsOn = true;
        await WaitForAsync(() => FindDescendant<TextBlock>(InlineFlow, item => item.Text == "Start") is not null
                                 && FindDescendant<TextBlock>(InlineFlow, item => item.Text == "18 flow") is not null);
        InlineFlow.ClearValue(SankeyChart.NodeLabelProperty);
        InlineFlow.ClearValue(SankeyChart.LinkLabelProperty);
        var labels = new ChartLabel { ValueFormat = "0' units'", FontSize = 10 };
        ChartBase[] charts =
        [
            InlineLine, InlineScatter, InlineHeat, InlineSpider, InlineFlow, InlineFunnel,
            InlineTree, InlineIcicle, InlineSunburst, InlinePie, InlineHistory, Doughnut, Timeline
        ];
        foreach (var chart in charts)
        {
            chart.DataLabel = labels;
        }

        InlineMeter.DataLabel = labels;
        InlineGauge.DataLabel = labels;

        bool HasLabel(Control owner) =>
            FindDescendant<TextBlock>(owner, item => item.Text.EndsWith(" units", StringComparison.Ordinal)) is not null;

        await WaitForAsync(() =>
            HasLabel(InlineGauge)
            && HasLabel(InlineLine)
            && HasLabel(InlineScatter)
            && HasLabel(InlineFunnel)
            && HasLabel(InlineSpider)
            && HasLabel(InlineFlow));
        labels.Mode = ChartLabelMode.None;
        await WaitForAsync(() => !HasLabel(InlineGauge) && !HasLabel(InlineLine) && !HasLabel(InlineScatter));
        labels.Mode = ChartLabelMode.Value;
        await WaitForAsync(() => HasLabel(InlineMeter));
        await WaitForAsync(() => HasLabel(InlineGauge) && HasLabel(InlineTree) && HasLabel(InlineIcicle) && HasLabel(InlineSunburst));
        if (!new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast)
        {
            labels.ContrastMode = ChartLabelContrastMode.Light;
            foreach (var owner in new Control[] { InlineGauge, InlineTree, InlineIcicle })
            {
                var label = FindDescendant<TextBlock>(owner, item => item.Text.EndsWith(" units", StringComparison.Ordinal));
                if (label?.Foreground is not SolidColorBrush brush || brush.Color != Microsoft.UI.Colors.White)
                {
                    throw new InvalidOperationException($"The {owner.Name} label did not use the requested light text.");
                }
            }

            labels.ContrastMode = ChartLabelContrastMode.Auto;
        }
    }

    internal async Task VerifyAsync()
    {
        await WaitForAsync(() =>
            IsLoaded
            && Doughnut.Template is not null
            && Timeline.Template is not null
            && Bars.Template is not null
            && Bars.ActualWidth > 0
            && Line.Template is not null);
        await WaitForAsync(() =>
            InlineBars.IsLoaded
            && FindDescendant<Border>(
                InlineBars,
                mark => mark.Background is SolidColorBrush fill
                        && fill.Color == Microsoft.UI.Colors.Teal
                        && mark.BorderBrush is SolidColorBrush stroke
                        && stroke.Color == Microsoft.UI.Colors.Orange
                        && mark.BorderThickness.Left == 2) is not null);
        VerifyMarkupExtensions();
        await VerifyInlineMarksAsync();
        await VerifyDataLabelsAsync();
        if (!ChartSelection.TrySelectPoint(InlineBars, "orders", "tue") || ChartSelection.GetSelectedPoint(InlineBars)?.Context.Value != 18)
        {
            throw new InvalidOperationException("The inline series did not load its initial bound value.");
        }

        await WaitForAsync(() => FindDescendant<Microsoft.UI.Xaml.Shapes.Path>(
            InlineLine,
            path => path.Stroke is SolidColorBrush brush
                    && brush.Color == Microsoft.UI.Colors.Teal
                    && path.StrokeThickness == 3
                    && path.StrokeDashCap == PenLineCap.Flat
                    && path.StrokeDashArray is [5, 2.5]) is not null);
        if (!ChartSelection.TrySelectPoint(InlineLine, "orders", "latest")
            || ChartSelection.GetSelectedPoint(InlineLine)?.Context is not { Value: 18 } sample
            || sample.Timestamp != EndTime)
        {
            throw new InvalidOperationException("The inline line did not load its bound time and value.");
        }

        await WaitForAsync(() => FindDescendant<Microsoft.UI.Xaml.Shapes.Path>(
            InlineScatter,
            path => path.Data is GeometryGroup
                    && path.Stroke is SolidColorBrush brush
                    && brush.Color == Microsoft.UI.Colors.Orange
                    && path.StrokeThickness == 2) is not null);
        var viewportChanges = 0;
        InlineScatter.ViewportChanged += (_, _) => viewportChanges++;
        if (!InlineScatter.ZoomBy(2)
            || InlineScatter.VisibleViewport is null
            || InlineScatter.Viewport is not null
            || !InlineScatter.PanBy(0.1, 0))
        {
            throw new InvalidOperationException("The scatter chart could not navigate both axes.");
        }

        InlineScatter.ResetViewport();
        if (viewportChanges != 3 || InlineScatter.VisibleViewport is not null)
        {
            throw new InvalidOperationException("The scatter viewport did not reset.");
        }

        if (!InlineScatter.TrySelectPoint("orders", "latest")
            || ChartSelection.GetSelectedPoint(InlineScatter)?.Context is not { X: 1, Value: 18 })
        {
            throw new InvalidOperationException("The inline scatter chart did not load its bound coordinates.");
        }

        await WaitForAsync(() =>
            InlineHistory.Series.Count == 1
            && InlineGauge.Bands.Count == 1
            && InlineMeter.Series.Count == 1
            && InlinePie.Series.Count == 1);
        InlineHistory.AppendSample(Orders.Value);
        if (InlineHeat.DataLabel?.Mode != ChartLabelMode.Value
            || InlineSpider.SelectionMode != ListViewSelectionMode.Single
            || InlineSpider.LegendHoverEffect != ChartHighlightEffect.Emphasize
            || InlineSpider.SelectionEffect != (ChartSelectionEffect.Emphasize | ChartSelectionEffect.Outline)
            || ChartPalette.GetColors(InlineSpider) != ChartPalette.Sunset
            || InlineTree.RootLabel != "Week"
            || !ChartHierarchy.GetIsDrillDownEnabled(InlineTree)
            || InlineMeter.OutlineThickness != 18
            || InlineGauge.OutlineThickness != 18
            || InlineMeter.SelectionMode != ListViewSelectionMode.Single
            || ChartLegend.GetPlacement(InlineMeter) != ChartLegendPlacement.Start
            || InlineMeter.LegendLayout != ChartLegendLayout.Vertical
            || InlineBars.LegendTapAction != ChartLegendTapAction.ToggleVisibility
            || InlineBars.AxisPresentation != ChartAxisPresentation.Hidden
            || Bars.SelectionMode != ListViewSelectionMode.Single
            || Bars.HoverEffect != ChartHighlightEffect.DimOthers
            || Bars.GridLineVisibility != ChartGridLineVisibility.Visible)
        {
            throw new InvalidOperationException("The chart base properties, style or legacy settings did not load.");
        }

        var themeBrush = InlineBars.AxisLabelBrush;
        InlineBars.AxisLabelBrush = null;
        InlineBars.ClearValue(CartesianChartBase.AxisLabelBrushProperty);
        if (themeBrush is null || InlineBars.AxisLabelBrush != themeBrush || ChartAxisAppearance.GetLabelBrush(InlineBars) != themeBrush)
        {
            throw new InvalidOperationException("Clearing an axis brush failed to restore the default theme resource.");
        }

        var labelBrush = new SolidColorBrush(Microsoft.UI.Colors.Orange);
        InlineBars.Style = new Style(typeof(BarChart)) { Setters = { new Setter(CartesianChartBase.AxisLabelBrushProperty, labelBrush) }, };
        if (InlineBars.AxisLabelBrush != labelBrush || ChartAxisAppearance.GetLabelBrush(InlineBars) != labelBrush)
        {
            throw new InvalidOperationException("Changing the style after load did not update the axis brush.");
        }

        var attachedBrush = new SolidColorBrush(Microsoft.UI.Colors.SteelBlue);
        InlineLine.Style = new Style(typeof(LineChart))
        {
            Setters = { new Setter(ChartAxisAppearance.LabelBrushProperty, attachedBrush) },
        };
        if (InlineLine.AxisLabelBrush != attachedBrush || ChartAxisAppearance.GetLabelBrush(InlineLine) != attachedBrush)
        {
            throw new InvalidOperationException("The legacy axis brush style was masked by a local default.");
        }

        ChartAxisAppearance.SetLabelBrush(InlineScatter, null);
        InlineScatter.ClearValue(ChartAxisAppearance.LabelBrushProperty);
        if (InlineScatter.AxisLabelBrush is null || ChartAxisAppearance.GetLabelBrush(InlineScatter) != InlineScatter.AxisLabelBrush)
        {
            throw new InvalidOperationException("Clearing an attached override did not restore the theme brush.");
        }

        if (!InlineSpider.TrySelectSeriesByKey("quality")
            || _profileChanges != 1
            || !ChartSelection.TrySelectSeriesByKey(InlineFlow, "end")
            || !ChartSelection.TrySelectSeriesByKey(InlineFunnel, "paid")
            || !InlineHeat.TrySelectCell("orders")
            || !InlineTree.TrySelectNode("tue")
            || !ChartSelection.TrySelectNode(InlineIcicle, "orders")
            || !ChartSelection.TrySelectNode(InlineSunburst, "orders"))
        {
            throw new InvalidOperationException("Inline chart data was unavailable for selection.");
        }

        if (!InlineFlow.TrySelectLink("delivery"))
        {
            throw new InvalidOperationException("The inline link key did not resolve.");
        }

        Orders.Value = 32;
        await WaitForAsync(() => InlineBars.ValueAxisDefinition?.ReferenceItems[1] is ReferenceBandItem { End: 32 }
                                 && InlineLine.MilestoneItems[1].Y == 32);
        await WaitForAsync(() => InlineFlow.SelectedPoint?.Context.Item is SankeyChartLink { Key: "delivery", Value: 32 });
        await WaitForAsync(() => InlineBars.DataLabel?.FontSize == 32 && InlineBars.ValueAxisDefinition?.Maximum == 32);
        await WaitForAsync(() => ChartSelection.GetSelectedPoint(InlineHeat)?.Context.Value == 32
                                 && ChartSelection.GetSelectedPoint(InlineTree)?.Context.Value == 32
                                 && InlineGauge.Value == 32);
        await WaitForAsync(() =>
            InlineScatter.SelectedPoint?.Context.Value == 32 && InlineGauge.OutlineThickness == 32 && InlineMeter.OutlineThickness == 32);
        await WaitForAsync(() => ChartSelection.GetSelectedPoint(InlineLine)?.Context.Value == 32);
        await WaitForAsync(() => ChartSelection.GetSelectedPoint(InlineBars)?.Context.Value == 32);
        Line.Viewport = new LineChartViewport(2, 8);
        await WaitForAsync(() => ViewportReadout.Content is LineChartViewport { Minimum: 2, Maximum: 8 });
        Line.ResetViewport();
        await WaitForAsync(() => ViewportReadout.Content is null);
        await WaitForAsync(() => FindDescendant<ContentPresenter>(
            Bars,
            element => element.Content is ChartLegendItem { Name: "Used" }
                       && FindDescendant<TextBlock>(element, label => label.Text == "Used") is not null) is not null);
        await VerifyLegendAfterMoveAsync();
        if (ChartSelection.GetHoverEffect(Bars) != ChartHighlightEffect.DimOthers
            || ChartSelection.GetMode(Bars) != ListViewSelectionMode.Single)
        {
            throw new InvalidOperationException("The series interaction properties were not applied.");
        }

        Bars.SelectedIndex = 1;
        await WaitForAsync(() => FindDescendant<Border>(Bars, mark => mark.Opacity is > 0.34 and < 0.36) is not null);
        var selectionBrush = new SolidColorBrush(SeriesColor);
        ChartSelection.SetOutlineBrush(Bars, selectionBrush);
        Bars.SelectionEffect |= ChartSelectionEffect.Outline;
        await WaitForAsync(() => FindDescendant<Border>(Bars, mark => mark.BorderBrush == selectionBrush) is not null);
        Bars.SelectionOutlinePen = new ChartPen { Thickness = 3, DashStyle = ChartDashStyle.Dotted };
        await WaitForAsync(() => FindDescendant<Microsoft.UI.Xaml.Shapes.Path>(
                Bars, mark => mark.Stroke == selectionBrush && mark.StrokeThickness == 3 && mark.StrokeDashCap == PenLineCap.Round) is not
            null);
        ChartSelection.SetOutlinePen(Bars, null);
        ChartSelection.SetSelectionEffect(Bars, Bars.SelectionEffect & ~ChartSelectionEffect.Outline);
        if (ChartSelection.GetSelectedIndex(Bars) != 1
            || FindDescendant<Border>(Bars, mark => mark.BorderBrush == selectionBrush) is not null)
        {
            throw new InvalidOperationException("The selection and its outline must be independent.");
        }

        ChartSelection.SetSelectedIndex(Bars, -1);
        await VerifyInlineBrushesAsync();
        await VerifyGradientPalettesAsync();
        await VerifyInteractionContractsAsync();
        var generated = ChartPalette.CreateGradientFromAccent(SeriesColor, 3);
        ChartPalette.SetColors(Doughnut, generated);
        ChartPalette.SetColors(Timeline, generated);
        ChartPalette.SetFillMode(Doughnut, ChartFillMode.OutlineOnly);
        var outline = new SolidColorBrush(SeriesColor);
        ChartPalette.SetOutlineBrush(Doughnut, outline);
        ChartPalette.SetOutlineBrush(Timeline, outline);
        ChartPalette.SetOutlineThickness(Timeline, 1.5);
        Timeline.AppendSample(255);
        foreach (var chart in new Control[] { Line, Doughnut, Timeline })
        {
            ChartSelection.SetOutlinePen(chart, new ChartPen { Thickness = 2, DashStyle = ChartDashStyle.Dotted, DashOffset = 0.5 });
            ChartSelection.SetSelectionEffect(chart, ChartSelection.GetSelectionEffect(chart) | ChartSelectionEffect.Outline);
            ChartSelection.SetSelectedIndex(chart, 0);
        }

        await WaitForAsync(() => FindDescendant<Microsoft.UI.Xaml.Shapes.Path>(
            Line,
            path => path.StrokeDashOffset == 0.5
                    && path.StrokeThickness == 2
                    && path.StrokeDashCap == PenLineCap.Round
                    && path.Data is PathGeometry { Figures.Count: > 0 }) is not null);
        var points = InlineLine.Series[0].Points;
        points[0].Key = "latest";
        await WaitForAsync(() => InlineLine.SelectedPoint is null);
        if (ChartSelection.TrySelectPoint(InlineLine, "orders", "latest"))
        {
            throw new InvalidOperationException("An ambiguous key selected a line point.");
        }

        points[0].Key = "first";
        await WaitForAsync(() => ChartSelection.TrySelectPoint(InlineLine, "orders", "latest"));
        InlinePie.Mode = DoughnutGraphMode.Pie;
        VerifyLocalizedAutomationNames();
        VerifyLocalizedDateTicks();
        var doughnut = FindDescendant<CanvasControl>(Doughnut)
                       ?? throw new InvalidOperationException("The doughnut canvas was not created.");
        var timeline = FindDescendant<CanvasAnimatedControl>(Timeline)
                       ?? throw new InvalidOperationException("The live graph canvas was not created.");

        var doughnutDrew = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var timelineDrew = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnDoughnutDraw(CanvasControl sender, CanvasDrawEventArgs args) => doughnutDrew.TrySetResult();
        void OnTimelineDraw(ICanvasAnimatedControl sender, CanvasAnimatedDrawEventArgs args) => timelineDrew.TrySetResult();

        doughnut.Draw += OnDoughnutDraw;
        timeline.Draw += OnTimelineDraw;
        try
        {
            doughnut.Invalidate();
            await Task.WhenAll(doughnutDrew.Task, timelineDrew.Task).WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally
        {
            doughnut.Draw -= OnDoughnutDraw;
            timeline.Draw -= OnTimelineDraw;
        }
    }

    internal static async Task VerifyRenderingAsync(Window window)
    {
        if (new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast)
        {
            return;
        }

        var indices = Enumerable.Range(0, 96).ToArray();
        var tree = new HierarchyChartData(new HierarchyChartNode("root", "Root",
            indices.Select(i => new HierarchyChartNode($"node{i}", $"Tile {i}", 1)).ToArray()));
        await CheckShapesAsync(new TreemapChart { Data = tree });
        await CheckShapesAsync(new IcicleChart { Data = tree });
        await CheckShapesAsync(new BarChart
        {
            Data = new(indices.Select(i => $"C{i}").ToArray(), [new("Values", indices.Select(i => (double?)(i + 1)).ToArray())]),
        });
        await CheckShapesAsync(new SankeyChart
        {
            Data = new([new("a", "Source"), .. indices.Select(i => new SankeyChartNode($"b{i}", $"Target {i}"))],
                indices.Select(i => new SankeyChartLink("a", $"b{i}", 1)).ToArray()),
        });

        var sunburst = new SunburstChart { Data = tree, Width = 400, Height = 320 };
        await CheckDrawAsync(sunburst, () => sunburst.Data = new(new HierarchyChartNode("root", "Root",
            Enumerable.Range(0, 10_000).Select(i => new HierarchyChartNode($"node{i}", $"Tile {i}", 1 + i % 4)).ToArray())));
        if (!sunburst.TrySelectNode("node8751")
            || ChartSelection.GetSelectedPoint(sunburst) is not { Key: "node8751", Context.Value: 4 })
        {
            throw new InvalidOperationException("The dense sunburst lost the original node during selection.");
        }

        var scatter = new ScatterChart
        {
            Data = new([new("Samples", Enumerable.Range(0, 512).Select(i => new ScatterChartPoint(i, i % 17)).ToArray())]),
        };
        await CheckDrawAsync(scatter, () => scatter.Viewport = new ScatterChartViewport(100, 400, 0, 17));
        var surface = FindDescendant<CanvasControl>(scatter)!;
        if (surface.Margin.Left != 0 || ChartRendering.GetPreference(scatter) != ChartRenderingPreference.Auto)
        {
            throw new InvalidOperationException("Auto should draw a small series directly.");
        }

        await CheckDrawAsync(scatter, () => ChartRendering.SetPreference(scatter, ChartRenderingPreference.PreferPerformance));
        if (surface.Margin.Left >= 0 || !scatter.PanBy(0.05, 0))
        {
            throw new InvalidOperationException("Performance mode did not prepare a pan buffer.");
        }

        var viewport = scatter.VisibleViewport;
        await CheckDrawAsync(scatter, () => ChartRendering.SetPreference(scatter, ChartRenderingPreference.PreferMemory));
        if (surface.Margin.Left != 0 || scatter.VisibleViewport != viewport || surface != FindDescendant<CanvasControl>(scatter))
        {
            throw new InvalidOperationException("Changing preference must drop the buffer and retain the view and surface.");
        }

        scatter.ClearValue(ChartRendering.PreferenceProperty);
        if (ChartRendering.GetPreference(scatter) != ChartRenderingPreference.Auto)
        {
            throw new InvalidOperationException("Clearing the preference did not restore Auto.");
        }

        var cells = new double?[80, 80];
        cells[0, 0] = 0;
        cells[0, 1] = 100;
        var heatmap = new HeatmapChart { Data = new HeatmapChartData(cells) };
        await CheckDrawAsync(heatmap, () => heatmap.Data = heatmap.Data!.WithCell(2, 3, new HeatmapChartCell(75)));
        await CheckDrawAsync(heatmap, () => heatmap.Data = heatmap.Data!.WithCell(2, 3, null));

        var doughnut = new DoughnutGraph { TransitionDuration = TimeSpan.Zero };
        doughnut.AddSeries("Read", Microsoft.UI.Colors.SteelBlue);
        doughnut.AddSeries("Write", Microsoft.UI.Colors.Orange);
        doughnut.SetValues(1, 2);
        await CheckDrawAsync(doughnut, () => ChartRendering.SetPreference(doughnut, ChartRenderingPreference.PreferMemory));

        var line = new LineChart
        {
            AreaFillMode = ChartAreaFillMode.Zero,
            Data = new(Enumerable.Range(0, 4).Select(s => new LineChartSeries($"Trend {s}",
                Enumerable.Range(0, 32_768).Select(i => new LineChartPoint(i, Math.Sin(i + s))).ToArray())).ToArray()),
        };
        await CheckDrawAsync(line, () => line.Viewport = new LineChartViewport(100, 16_484));
        await CheckDrawAsync(line, () => ChartRendering.SetPreference(line, ChartRenderingPreference.PreferPerformance));
        await CheckDrawAsync(line, () => ChartRendering.SetPreference(line, ChartRenderingPreference.PreferMemory));

        async Task CheckShapesAsync(Control chart)
        {
            window.Content = chart;
            await WaitForAsync(() => FindDescendant<Grid>(chart, HasShapes) is not null);
        }

        async Task CheckDrawAsync(Control chart, Action update)
        {
            window.Content = chart;
            await WaitForAsync(() => FindDescendant<CanvasControl>(chart) is not null);
            var canvas = FindDescendant<CanvasControl>(chart)!;
            var drawn = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnDraw(CanvasControl sender, CanvasDrawEventArgs args) => drawn.TrySetResult();
            canvas.Draw += OnDraw;
            try
            {
                canvas.Invalidate();
                await drawn.Task.WaitAsync(TimeSpan.FromSeconds(10));
                drawn = new(TaskCreationOptions.RunContinuationsAsynchronously);
                update();
                await drawn.Task.WaitAsync(TimeSpan.FromSeconds(10));
                if (!ReferenceEquals(canvas, FindDescendant<CanvasControl>(chart)))
                {
                    throw new InvalidOperationException("Updating the chart replaced its drawing surface.");
                }
            }
            finally
            {
                canvas.Draw -= OnDraw;
            }
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Microsoft.UI.Composition.ShapeVisual))]
    private static bool HasShapes(Grid grid) =>
        Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementChildVisual(grid)
            is Microsoft.UI.Composition.ShapeVisual { Shapes.Count: > 0 };

    private async Task VerifyInteractionContractsAsync()
    {
        await WaitForAsync(() => FindDescendant<TextBlock>(Doughnut, label => label.Text == "Capacity") is not null);
        if (ChartMotion.GetMode(Line) != ChartAnimationMode.Never
            || ChartSelection.GetMode(Line) != ListViewSelectionMode.Extended
            || ChartSelection.GetUnit(Line) != ChartSelectionUnit.DataPoint)
        {
            throw new InvalidOperationException("The XAML interaction and reduced motion options did not apply.");
        }

        var old = Line.Data;
        var trace = new LineChartSeries(
            "Samples",
            [new LineChartPoint(0, 42) { Key = "begin" }, new LineChartPoint(1, null), new LineChartPoint(2, 50) { Key = "end" }])
        {
            Key = "series", Appearance = new ChartAppearance { MarkerShape = ChartMarkerShape.Diamond, MarkerSize = 10 },
        };
        Line.Data = new LineChartData([trace]);
        var model = ChartSelection.GetModel(Line);
        var count = 0;
        void Changed(object? sender, ChartSelectionChangedEventArgs args) => count += args.AddedItems.Count == 2 ? 1 : 100;
        model.SelectionChanged += Changed;
        if (!ChartSelection.TrySelectPointsByIndex(Line, [(0, 0), (0, 2), (0, 2)])
            || count != 1
            || ChartSelection.GetSelectedPoint(Line) is not { Key: "end", Index: 2, Context.Value: 50 }
            || ChartSelection.TrySelectPointsByIndex(Line, [(0, 1)])
            || model.SelectedItems.Count != 2
            || ChartSelection.GetSelectedIndex(Line) != -1)
        {
            throw new InvalidOperationException("Keyed point selection must skip gaps and commit atomically.");
        }

        model.SelectionChanged -= Changed;
        if (!ChartSelection.TrySelectPoint(Line, "series", "end")
            || !ChartSelection.TrySelectPointsByKey(Line, ("series", "begin"), ("series", "end"))
            || !ChartSelection.TrySelectSeriesByKey(Line, "series")
            || ChartSelection.GetUnit(Line) != ChartSelectionUnit.DataPoint)
        {
            throw new InvalidOperationException("Restoring by key changed the configured input unit.");
        }

        var gauge = new RadialGauge { BandsSource = [new(0, 100, SeriesColor, null, new() { Key = "normal", Appearance = new() })] };
        if (!ChartSelection.TrySelectSeriesByKey(gauge, "normal") || ChartSelection.GetSelectedIndex(gauge) != 1)
        {
            throw new InvalidOperationException("Gauge band metadata did not survive the XAML build.");
        }

        ChartSelection.Clear(Line);
        Line.Data = old;
        ChartPalette.SetAppearanceSelector(
            Bars,
            point => point.Value > 30
                ? new ChartAppearance { FillColor = SeriesColor, FillOpacity = 0.6, StrokeMode = ChartStrokeMode.Contrast }
                : null);
        await WaitForAsync(() => FindDescendant<Border>(
            Bars,
            mark => mark.Child is Grid { Background: SolidColorBrush brush } fill
                    && brush.Color == SeriesColor
                    && brush.Opacity == 1
                    && Math.Abs(fill.Opacity - 0.6) < 0.01
                    && mark.BorderBrush is { Opacity: 1 }
                    && mark.Opacity == 1) is not null);
        ChartPalette.SetAppearanceSelector(Bars, null);
        if (!Bars.SetSeriesVisible(1, false) || ChartSeriesVisibility.IsVisible(Bars, 1) || !Bars.SetSeriesVisible(1, true))
        {
            throw new InvalidOperationException("Series visibility did not round-trip.");
        }
    }

    private async Task VerifyInlineBrushesAsync()
    {
        var initial = BrushHost.RequestedTheme;
        var other = initial == ElementTheme.Dark ? ElementTheme.Light : ElementTheme.Dark;
        await CheckThemeAsync(initial);
        BrushHost.RequestedTheme = other;
        await CheckThemeAsync(other);

        var points = ThemedScatter.Series[0].Points;
        var point = points[1];
        points.RemoveAt(1);
        for (var index = 1; index < 2048; index++)
        {
            points.Add(new ScatterPoint { X = index % 64, Y = index / 64 });
        }

        ThemedLine.Data = Line.Data;
        await WaitForAsync(() => FindDescendant<ChartPath>(
            ThemedScatter, path => path.Data is GeometryGroup group && group.Children.Count == points.Count) is not null);
        BrushHost.RequestedTheme = initial;
        await WaitForAsync(() => BrushReference.ActualTheme == initial);
        points.Insert(1, point);
        ThemedLine.Data = null;
        await CheckThemeAsync(initial);

        async Task CheckThemeAsync(ElementTheme theme)
        {
            await WaitForAsync(() => BrushReference.ActualTheme == theme);
            var accent = BrushReference.Background;
            var text = BrushReference.BorderBrush;
            await WaitForAsync(() => ThemedLine.Series[0].Stroke == accent && ThemedLine.Series[1].Fill == text);
            await WaitForAsync(() => ThemedLine.MilestoneItems[0].Fill == text);
            var bars = ThemedBars.Series[0];
            await WaitForAsync(() => bars.Fill == accent && bars.Stroke == text && bars.Items[1].Fill == text);
            var scatter = ThemedScatter.Series[0];
            await WaitForAsync(() => scatter.Fill == accent && scatter.Stroke == text && scatter.Points[1].Fill == text);
            var funnel = ThemedFunnel.Series[0];
            await WaitForAsync(() => funnel.Fill == accent && funnel.Stages[0].Fill == text);
            await WaitForAsync(() => ThemedFunnel.Stages[0].Fill == accent);
            var start = ThemedFlow.Nodes[0];
            await WaitForAsync(() => start.Fill == accent && start.Links[0].Fill == text);
            await WaitForAsync(() => ThemedSpider.Series[0].Fill == accent && ThemedMeter.Segments[0].Fill == accent);
            if (new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast)
            {
                return;
            }

            static bool HasFill(DependencyObject chart, Brush brush) =>
                FindDescendant<ChartPath>(chart, path => path.Fill == brush) is not null;

            await WaitForAsync(() => FindDescendant<ChartPath>(ThemedLine, path => path.Stroke == accent) is not null);
            await WaitForAsync(() => HasFill(ThemedLine, text));
            await WaitForAsync(() =>
                FindDescendant<Border>(ThemedBars, bar => bar.Background == accent && bar.BorderBrush == text) is not null);
            await WaitForAsync(() => FindDescendant<Border>(ThemedBars, bar => bar.Background == text) is not null);
            await WaitForAsync(() =>
                FindDescendant<ChartPath>(ThemedScatter, path => path.Fill == accent && path.Stroke == text) is not null);
            await WaitForAsync(() => HasFill(ThemedScatter, text));
            await WaitForAsync(() => HasFill(ThemedSpider, accent));
            await WaitForAsync(() => HasFill(ThemedFunnel, text));
            ThemedFunnel.Presentation = FunnelChartPresentation.Flow;
            await WaitForAsync(() => HasFill(ThemedFunnel, accent));
            ThemedFunnel.Presentation = FunnelChartPresentation.Stages;
            await WaitForAsync(() => HasFill(ThemedFlow, accent) && HasFill(ThemedFlow, text));
            await WaitForAsync(() => FindDescendant<Border>(ThemedMeter, segment => segment.Background == accent) is not null);
        }
    }

    private async Task VerifyGradientPalettesAsync()
    {
        var originalTheme = Bars.RequestedTheme;
        var originalPalette = ChartPalette.GetColors(Bars);
        var originalLinePalette = ChartPalette.GetColors(Line);
        var originalAppearance = ChartPalette.GetAppearance(Bars);
        var originalAreaFill = Line.AreaFillMode;
        try
        {
            Line.AreaFillMode = ChartAreaFillMode.Zero;
            ChartPalette.SetOutlineBrush(Bars, new SolidColorBrush(SeriesColor));
            ChartPalette.SetOutlineThickness(Bars, 2);
            ChartPalette.SetColors(Line, ChartPalette.Papaya);
            await WaitForAsync(() => FindDescendant<Microsoft.UI.Xaml.Shapes.Path>(
                Line,
                path => path.Fill is LinearGradientBrush fill
                        && fill.GradientStops.Count == 2
                        && fill.GradientStops[0].Color.A > fill.GradientStops[1].Color.A) is not null);
            ChartPalette.SetColors(Bars, ChartPalette.Sunset);
            await CheckAsync(ElementTheme.Light, 0xE66E21, 0xC04A13);
            await CheckAsync(ElementTheme.Dark, 0xFFB66B, 0xF37A32);
            ChartPalette.SetColors(Bars, ChartPalette.Papaya);
            await CheckAsync(ElementTheme.Dark, 0xFF9892, 0xF7537A);
            await CheckAsync(ElementTheme.Light, 0xF25B67, 0xCE305D);
            var paint = ChartBrush.LinearGradient(SeriesColor, Microsoft.UI.Colors.Orange) with { EndPoint = new(1, 0) };
            ChartPalette.SetAppearance(
                Bars,
                new ChartAppearance { Fill = paint with { Opacity = 0.5 }, OutlinePen = new ChartPen { Brush = paint, Thickness = 3 }, });
            await WaitForAsync(() => FindDescendant<Border>(
                Bars,
                bar => bar.Background is LinearGradientBrush { Opacity: 0.5 }
                       && bar.BorderBrush is LinearGradientBrush { Opacity: 1 }
                       && bar.BorderThickness.Left == 3) is not null);
            ChartPalette.SetAppearance(Bars, originalAppearance);
            ChartPalette.SetFillMode(Bars, ChartFillMode.OutlineOnly);
            await WaitForAsync(() => FindDescendant<Border>(
                    Bars, bar => bar.Background is null && bar.BorderBrush is LinearGradientBrush && bar.BorderThickness.Left == 2) is not
                null);
        }
        finally
        {
            ChartPalette.SetAppearance(Bars, originalAppearance);
            ChartPalette.SetColors(Line, originalLinePalette);
            Line.AreaFillMode = originalAreaFill;
            ChartPalette.SetColors(Bars, originalPalette);
            ChartPalette.SetFillMode(Bars, ChartFillMode.Filled);
            ChartPalette.SetOutlineBrush(Bars, null);
            ChartPalette.SetOutlineThickness(Bars, 1);
            Bars.RequestedTheme = originalTheme;
        }

        Task CheckAsync(ElementTheme theme, uint start, uint end)
        {
            Bars.RequestedTheme = theme;
            return WaitForAsync(() =>
                Bars.ActualTheme == theme
                && FindDescendant<Border>(
                    Bars,
                    bar => bar.Background is LinearGradientBrush brush
                           && bar.BorderBrush is SolidColorBrush outline
                           && outline.Color == SeriesColor
                           && bar.BorderThickness.Left == 2
                           && brush.GradientStops.Count == 2
                           && brush.GradientStops[0].Color == Rgb(start)
                           && brush.GradientStops[1].Color == Rgb(end)) is not null);
        }

        static Color Rgb(uint rgb) => Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
    }

    private async Task VerifyLegendAfterMoveAsync()
    {
        var panel = (StackPanel)Content;
        var index = panel.Children.IndexOf(DetachedLegend);
        var unloaded = false;
        DetachedLegend.Unloaded += (_, _) => unloaded = true;
        panel.Children.RemoveAt(index);
        panel.Children.Insert(index, DetachedLegend);
        panel.UpdateLayout();
        await WaitForAsync(() => unloaded && DetachedLegend.IsLoaded);
        if (FindDescendant<ScrollViewer>(DetachedLegend, view => view.Name == "PART_ScrollViewer")?.Content is null)
        {
            throw new InvalidOperationException("Moving the legend disconnected it from the chart.");
        }
    }

    private void VerifyLocalizedAutomationNames()
    {
        var scroll = FindDescendant<ScrollViewer>(DetachedLegend, view => view.Name == "PART_ScrollViewer")
                     ?? throw new InvalidOperationException("The detached legend did not load.");
        var slices = FindDescendant<ScrollViewer>(Doughnut, view => view.Name == "PART_Legend")
                     ?? throw new InvalidOperationException("The slice legend did not load.");
        var bar = FindDescendant<Border>(
                      Bars, item => AutomationProperties.GetName(item).StartsWith("Memory, Used:", StringComparison.Ordinal))
                  ?? throw new InvalidOperationException("The rendered bar did not have its initial description.");
        var originalLoader = ToolkitLocalization.StringResourceLoader;
        var loader = new ChartStringLoader();
        try
        {
            ToolkitLocalization.StringResourceLoader = loader;
            CheckNames("First");
            loader.Language = "Second";
            ToolkitLocalization.InvalidateStringResources();
            CheckNames("Second");

            AutomationProperties.SetName(scroll, "My legend");
            ToolkitLocalization.InvalidateStringResources();
            if (AutomationProperties.GetName(scroll) != "My legend")
            {
                throw new InvalidOperationException("A resource refresh replaced the explicit legend name.");
            }
        }
        finally
        {
            ToolkitLocalization.StringResourceLoader = originalLoader;
        }

        void CheckNames(string language)
        {
            if (FrameworkElementAutomationPeer.CreatePeerForElement(Doughnut)?.GetName() != language + " doughnut"
                || FrameworkElementAutomationPeer.CreatePeerForElement(InlinePie)?.GetName() != language + " pie"
                || FrameworkElementAutomationPeer.CreatePeerForElement(InlineMeter)?.GetName() != language + " usage"
                || FrameworkElementAutomationPeer.CreatePeerForElement(Timeline)?.GetName() != language + " live")
            {
                throw new InvalidOperationException("Chart automation peers did not follow the language change.");
            }

            if (AutomationProperties.GetName(scroll) != language + " legend"
                || AutomationProperties.GetName(slices) != language + " slices"
                || !AutomationProperties.GetName(bar).StartsWith(language + " Used / Memory / 42", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Existing legend and bar automation names did not follow the language change.");
            }
        }
    }

    private void VerifyLocalizedDateTicks()
    {
        var previousCulture = CultureInfo.CurrentCulture;
        var previousLoader = ToolkitLocalization.StringResourceLoader;
        var previousData = Line.Data;
        var start = new DateTimeOffset(2100, 1, 1, 12, 0, 0, TimeSpan.Zero);
        try
        {
            var culture = new CultureInfo("ar-SA", useUserOverride: false);
            culture.DateTimeFormat.Calendar = new UmAlQuraCalendar();
            culture.DateTimeFormat.TimeSeparator = "~";
            CultureInfo.CurrentCulture = culture;
            Line.Data = new LineChartData([new("Series", [new(start, 1), new(start.AddHours(1), 2)])]);
            var loader = new ChartStringLoader();
            ToolkitLocalization.StringResourceLoader = loader;
            CheckTick("First 2100-01-01");
            loader.Language = "Second";
            ToolkitLocalization.InvalidateStringResources();
            CheckTick("Second 2100-01-01");

            const string timeOnly = "'day' HH:mm tt";
            Line.XValueFormat = timeOnly;
            CheckTick(start.ToString(timeOnly, culture));
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
            Line.XValueFormat = null;
            Line.Data = previousData;
            ToolkitLocalization.StringResourceLoader = previousLoader;
        }

        void CheckTick(string expected)
        {
            if (FindDescendant<TextBlock>(Line, label => label.Text == expected) is null)
            {
                throw new InvalidOperationException("Missing visible time-axis label: " + expected);
            }
        }
    }

    private sealed class ChartStringLoader : IStringResourceLoader
    {
        public string Language { get; set; } = "First";

        public string? GetString(string catalogName, string key) => key switch
        {
            "ChartLegendName" => Language + " legend",
            "DoughnutGraphName" => Language + " doughnut",
            "PieChartName" => Language + " pie",
            "LiveAreaGraphName" => Language + " live",
            "UsageBarName" => Language + " usage",
            "SliceLegendName" => Language + " slices",
            "MinuteTickFormat" => "'" + Language + "' yyyy-MM-dd",
            "BarDescriptionFormat" => Language + " {1} / {0} / {2}",
            _ => null,
        };
    }

    private static async Task WaitForAsync(
        Func<bool> condition,
        [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(condition))] string? expression = null)
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(50);
        }

        throw new InvalidOperationException($"Timed out waiting for {expression}.");
    }

    private static T? FindDescendant<T>(DependencyObject element, Func<T, bool>? matches = null)
        where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(element); index++)
        {
            var child = VisualTreeHelper.GetChild(element, index);
            if (child is T result && (matches is null || matches(result)))
            {
                return result;
            }

            if (FindDescendant(child, matches) is { } descendant)
            {
                return descendant;
            }
        }

        return null;
    }
}
