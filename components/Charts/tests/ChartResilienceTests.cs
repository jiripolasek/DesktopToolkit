// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Reflection;
using JPSoftworks.DesktopToolkit.Charts;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.System;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Diagnostics;

internal static partial class PackageSmokeTests
{
    private static async Task VerifyTileLayerAsync(Grid host, HierarchyChartBase chart, Action<HierarchyChartData?> assign)
    {
        if (new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast)
        {
            return;
        }

        chart.Width = 600;
        chart.Height = 320;
        assign(new HierarchyChartData(new HierarchyChartNode("root", "Root",
            Enumerable.Range(0, 100).Select(i => new HierarchyChartNode($"node{i}", $"Tile {i}", i + 1)).ToArray())));
        host.Children.Add(chart);
        try
        {
            await WaitForAsync(() => chart.IsLoaded && chart.ActualWidth > 0);
            chart.UpdateLayout();
            var plot = Descendants(chart).OfType<Canvas>().Single(item => item.Name == "PART_Plot");
            var shapes = plot.Children.OfType<Grid>()
                .Select(child => Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementChildVisual(child))
                .OfType<Microsoft.UI.Composition.ShapeVisual>().ToArray();
            Assert(shapes.Sum(layer => layer.Shapes.Count) > 50, "Dense tiles share Composition hosts");
            assign(null);
            Assert(!plot.Children.OfType<Grid>().Any(), "Clearing hierarchy data removes the Composition host");
        }
        finally
        {
            host.Children.Remove(chart);
        }
    }

    private static async Task VerifyDenseBarsAsync(Grid host)
    {
        if (new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast)
        {
            return;
        }

        var categories = Enumerable.Range(0, 80).Select(i => $"Category {i}").ToArray();
        var values = categories.Select((_, i) => (double?)(i % 2 == 0 ? -1 : 2)).ToArray();
        var chart = new BarChart { Width = 600, Height = 400, Data = new(categories, [new("Series", values)]) };
        host.Children.Add(chart);
        try
        {
            await WaitForAsync(() => chart.IsLoaded && chart.ActualWidth > 0);
            chart.UpdateLayout();
            var plot = Descendants(chart).OfType<Canvas>().Single(item => item.Name == "PART_Plot");
            var layers = plot.Children.OfType<Grid>()
                .Select(child => Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementChildVisual(child))
                .OfType<Microsoft.UI.Composition.ShapeVisual>();
            Assert(layers.Sum(layer => layer.Shapes.Count) == values.Length, "Signed bars render on both sides of the baseline");
            Assert(plot.Children.OfType<Border>().Count(bar => AutomationProperties.GetName(bar).Length > 0) == values.Length,
                "Composition bars keep their automation names");
            var brush = new SolidColorBrush(Microsoft.UI.Colors.Orange);
            chart.Data = new(categories, [new("Series", values, brush)]);
            Assert(plot.Children.OfType<Border>().Count(bar => bar.Background == brush) == values.Length,
                "Native bar brushes retain the original brush object");
        }
        finally
        {
            host.Children.Remove(chart);
        }
    }

    private static async Task VerifyDenseSankeyAsync(Grid host)
    {
        if (new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast)
        {
            return;
        }

        var chart = new SankeyChart { Width = 600, Height = 400 };
        var targets = Enumerable.Range(0, 64).Select(i => new SankeyChartNode($"b{i}", $"Target {i}")).ToArray();
        chart.Data = new SankeyChartData([new("a", "Source"), .. targets],
            targets.Select(node => new SankeyChartLink("a", node.Key, 1)).ToArray());
        host.Children.Add(chart);
        try
        {
            await WaitForAsync(() => chart.IsLoaded && chart.ActualWidth > 0);
            chart.UpdateLayout();
            var plot = Descendants(chart).OfType<Canvas>().Single(item => item.Name == "PART_Plot");
            var layer = plot.Children.OfType<Grid>()
                .Select(child => Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementChildVisual(child))
                .OfType<Microsoft.UI.Composition.ShapeVisual>().Single();
            Assert(layer.Shapes.Count == targets.Length, "Sankey draws a Composition path for every solid ribbon");
            chart.LinkFillMode = SankeyLinkFillMode.Gradient;
            Assert(plot.Children.OfType<Microsoft.UI.Xaml.Shapes.Path>().Count(path => path.Fill is LinearGradientBrush) >= 64,
                "Sankey restores XAML gradients when the fill mode changes");
        }
        finally
        {
            host.Children.Remove(chart);
        }
    }

    private static async Task VerifyRetainedDrawAsync(Control chart, Action update)
    {
        var surfaces = Descendants(chart).OfType<CanvasControl>().ToArray();
        var pending = surfaces.ToHashSet();
        var unloaded = false;
        void OnDraw(CanvasControl sender, CanvasDrawEventArgs args) => pending.Remove(sender);
        void OnUnloaded(object sender, RoutedEventArgs args) => unloaded = true;
        foreach (var surface in surfaces)
        {
            surface.Unloaded += OnUnloaded;
            surface.Draw += OnDraw;
        }

        try
        {
            update();
            await WaitForAsync(() => pending.Count == 0 || unloaded);
            Assert(surfaces.Length > 0 && !unloaded && Descendants(chart).OfType<CanvasControl>().SequenceEqual(surfaces),
                $"{chart.GetType().Name} redraws its original surfaces without unloading");
        }
        finally
        {
            foreach (var surface in surfaces)
            {
                surface.Draw -= OnDraw;
                surface.Unloaded -= OnUnloaded;
            }
        }
    }

    private static async Task VerifyDenseSunburstAsync(Grid host)
    {
        if (new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast)
        {
            return;
        }

        var chart = new SunburstChart
        {
            Width = 480, Height = 300,
            Data = new(new HierarchyChartNode("root", "Root",
                Enumerable.Range(0, 100).Select(i => new HierarchyChartNode($"node{i}", $"Tile {i}", 1)).ToArray())),
        };
        host.Children.Add(chart);
        try
        {
            await WaitForAsync(() => Descendants(chart).OfType<CanvasControl>().Any());
            await WaitForDrawAsync(Descendants(chart).OfType<CanvasControl>().Single());
            Assert(chart.TryGetTileBounds("node20", out var bounds) && bounds.Width > 0, "Win2D sunburst preserves sector bounds");
            chart.Data = null;
            Assert(!Descendants(chart).OfType<CanvasControl>().Any(), "Clearing sunburst removes the drawing surface");
        }
        finally
        {
            host.Children.Remove(chart);
        }
    }

    private static async Task VerifyDenseLineAsync(Grid host)
    {
        if (new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast)
        {
            return;
        }

        var points = Enumerable.Range(0, 5000).Select(i => new LineChartPoint(i, i == 2500 ? null : i % 31)).ToArray();
        var chart = new LineChart
        {
            Width = 480, Height = 300, AreaFillMode = ChartAreaFillMode.Zero,
            Data = new([new("Series", points, Microsoft.UI.Colors.Blue, Microsoft.UI.Colors.LightBlue)]),
        };
        host.Children.Add(chart);
        try
        {
            await WaitForAsync(() => Descendants(chart).OfType<CanvasControl>().Count() == 2);
            foreach (var layer in Descendants(chart).OfType<CanvasControl>().ToArray())
            {
                await WaitForDrawAsync(layer);
            }

            await VerifyRetainedDrawAsync(chart, () => chart.Data = new([new("Updated", points)]));
            await VerifyRetainedDrawAsync(chart, () => chart.Viewport = new LineChartViewport(100, 4500));
            var hosts = Descendants(chart).OfType<CanvasControl>().Select(canvas => (Grid)canvas.Parent).ToArray();
            Assert(hosts.All(layer => layer.Clip is not null), "Viewport clips the retained area and stroke");
            await VerifyRetainedDrawAsync(chart, () => chart.Viewport = null);
            Assert(hosts.All(layer => layer.Clip is null), "Resetting the viewport clears the retained clips");
            chart.AreaFillMode = ChartAreaFillMode.None;
            await WaitForAsync(() => Descendants(chart).OfType<CanvasControl>().Count() == 1);
            Assert(Canvas.GetZIndex((Grid)Descendants(chart).OfType<CanvasControl>().Single().Parent) == 2,
                "Removing area fill keeps the remaining surface at stroke depth");
            chart.Viewport = new LineChartViewport(100, 200);
            await WaitForAsync(() => !Descendants(chart).OfType<CanvasControl>().Any());
            Assert(chart.Data.Series[0].Points.Count == points.Length, "Line zoom retains the full source snapshot");
        }
        finally
        {
            host.Children.Remove(chart);
        }
    }

    private static async Task VerifyOrderedLineAsync(Grid host)
    {
        if (new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast)
        {
            return;
        }

        const int length = 65_536;
        var points = Enumerable.Range(0, length).Select(i => new LineChartPoint(i, i % 53 - 26)).ToArray();
        var chart = new LineChart
        {
            Width = 480, Height = 300, AreaFillMode = ChartAreaFillMode.Zero,
            Data = new([new("Samples", points)]),
        };
        host.Children.Add(chart);
        try
        {
            await WaitForAsync(() => Descendants(chart).OfType<CanvasControl>().Count() == 2);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var presenter = typeof(LineChart).GetField("_presenter", flags)!.GetValue(chart)!;
            var type = presenter.GetType();
            object? Field(string name) => type.GetField(name, flags)!.GetValue(presenter);
            object? Blocks() => Field("_extrema") is object[] { Length: > 0 } caches
                ? caches[0].GetType().GetField("_blocks", flags)!.GetValue(caches[0])
                : null;

            System.Numerics.Vector2[] Vertices()
            {
                var drawing = ((System.Collections.IList)Field("_drawings")!)[0]!;
                return ((List<System.Numerics.Vector2[]>)drawing.GetType().GetField("_runs", flags)!.GetValue(drawing)!).Single();
            }

            var context = type.GetMethod("ReadContext", flags)!.CreateDelegate<Func<int, ChartDataPoint[]>>(presenter);
            var hit = type.GetMethod("HitTest", flags)!.CreateDelegate<Func<Point, int>>(presenter);
            var seriesAt = type.GetMethod("SeriesAt", flags)!.CreateDelegate<Func<Point, int>>(presenter);
            Assert(Field("_ordered") is not null && Field("_extrema") is null, "Auto draws a static ordered line without a cache");
            var direct = Vertices();
            var initial = chart.Data;
            var group = Enumerable.Range(0, 10).Select(i =>
                new LineChartSeries($"Series {i}", points[..8192])).ToArray();
            await VerifyRetainedDrawAsync(chart, () => chart.Data = new LineChartData(group));
            Assert(Field("_ordered") is Array { Length: 10 } && context(53).Length == 10 && context(53)[9].Index == 53
                   && context(53)[9].SeriesIndex == 9 && Descendants(chart).OfType<CanvasControl>().Count() == 2,
                "Aligned traces share fill and stroke surfaces and preserve column membership");
            ChartSelection.SetUnit(chart, ChartSelectionUnit.DataPoint);
            Assert(context(539).Single() is { SeriesIndex: 9, Index: 53 }, "Individual mode resolves each ordered point");
            ChartSelection.SetUnit(chart, ChartSelectionUnit.Series);
            var offset = new LineChartSeries("Offset", points[1..8193]);
            chart.Data = new([group[0], offset]);
            Assert(Field("_ordered") is null && context(0).Length == 1 && context(1).Length == 2,
                "Traces with different coordinates use independent source columns");
            chart.Data = initial;
            await WaitForAsync(() => Descendants(chart).OfType<CanvasControl>().Count() == 2);
            var data = chart.Data;
            // A trailing gap keeps the same plot but forces the full projection path.
            var gapped = new LineChartData([new("Samples", [.. points, new LineChartPoint(length - 1, null)])]);
            await VerifyRetainedDrawAsync(chart, () => chart.Data = gapped);
            Assert(Field("_ordered") is null && Vertices().SequenceEqual(direct), "Ordered and full projection emit the same vertices");
            await VerifyRetainedDrawAsync(chart, () => chart.Data = data);
            Assert(Field("_ordered") is not null && ((List<int>)Field("_columns")!).Capacity == 0,
                "Returning to ordered samples releases the full projection buffers");
            await VerifyRetainedDrawAsync(chart, () => chart.Viewport = new LineChartViewport(8192, 57344));
            var original = Vertices();
            await WaitForAsync(() => Blocks() is not null);
            var built = Blocks();
            await VerifyRetainedDrawAsync(chart, () => Assert(chart.PanBy(0.125), "Pan the ordered area"));
            Assert(ReferenceEquals(built, Blocks()) && context(0).Single().Index == 14336, "Pan reuses extrema and updates source indices");
            await VerifyRetainedDrawAsync(chart, () => Assert(chart.PanBy(-0.125), "Restore the ordered area"));
            Assert(Vertices().SequenceEqual(original), "Cached and direct line reduction preserve the same vertices");
            var bounds = (Rect)Field("_plotBounds")!;
            var center = new Point(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);
            var column = hit(center);
            Assert(column >= 0 && context(column).Single().Index == 32768, "Dense area inspection resolves the original point");
            var vertex = original[original.Length / 2];
            Assert(seriesAt(new Point(vertex.X, vertex.Y)) == 0, "Area hit testing uses the local source segments");
            Assert(((System.Collections.IList)Field("_points")!).Count == 0 && ((System.Collections.IList)Field("_segments")!).Count == 0,
                "Inspecting a dense trace leaves full projection buffers empty");
            await VerifyRetainedDrawAsync(chart, () => ChartRendering.SetPreference(chart, ChartRenderingPreference.PreferMemory));
            Assert(Field("_extrema") is null && Vertices().SequenceEqual(original), "PreferMemory releases the index without changing the trace");
            await VerifyRetainedDrawAsync(chart, () => ChartRendering.SetPreference(chart, ChartRenderingPreference.PreferPerformance));
            await WaitForAsync(() => Blocks() is not null);
            await VerifyRetainedDrawAsync(chart, () => chart.Viewport = null);
            var epoch = DateTimeOffset.UnixEpoch;
            var timed = points.Select((p, i) => new LineChartPoint(epoch.AddSeconds(i), p.Y)).ToArray();
            await VerifyRetainedDrawAsync(chart, () => chart.Data = new([new("Time", timed)]));
            await VerifyRetainedDrawAsync(chart, () => chart.Viewport = new LineChartViewport(epoch.AddSeconds(1024), epoch.AddSeconds(9200)));
            Assert(Field("_ordered") is not null && context(1).Single().Index == 1025 && !ReferenceEquals(Blocks(), built),
                "Time series rebuild their index and preserve timestamp order");
            ChartSelection.SetUnit(chart, ChartSelectionUnit.DataPoint);
            ChartSelection.SetMode(chart, ListViewSelectionMode.Single);
            Assert(ChartSelection.TrySelectPoint(chart, 0, 2048) && ChartSelection.GetSelectedPoint(chart)?.Index == 2048,
                "Ordered area selection keeps the original sample index");
            chart.Data = null;
            Assert(Field("_ordered") is null && Field("_extrema") is null, "Clearing data releases the ordered trace and extrema");
        }
        finally
        {
            host.Children.Remove(chart);
        }
    }

    private static async Task VerifyDenseScatterAsync(Grid host)
    {
        if (new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast)
        {
            return;
        }

        var points = Enumerable.Range(0, 512).Select(i => new ScatterChartPoint(i, i % 17)).ToArray();
        var chart = new ScatterChart { Width = 480, Height = 300, Data = new([new("Series", points)]) };
        host.Children.Add(chart);
        try
        {
            await WaitForAsync(() => Descendants(chart).OfType<CanvasControl>().Any());
            await WaitForDrawAsync(Descendants(chart).OfType<CanvasControl>().Single());
            chart.Viewport = new ScatterChartViewport(100, 400, 0, 17);
            await WaitForDrawAsync(Descendants(chart).OfType<CanvasControl>().Single());
            points[88] = points[88] with { Appearance = new ChartAppearance { MarkerSize = 12 } };
            chart.Data = new([new("Series", points)]);
            Assert(!Descendants(chart).OfType<CanvasControl>().Any(), "Mixed scatter styles use the XAML marker path");
            chart.Data = new([new("Series", points[100..])]);
            await WaitForAsync(() => Descendants(chart).OfType<CanvasControl>().Any());
            Assert(chart.VisibleViewport is not null, "Dense scatter redraw retains the viewport");
        }
        finally
        {
            host.Children.Remove(chart);
        }
    }

    private static async Task VerifyChartResilienceAsync(Grid host)
    {
        VerifySnapshotRejections();
        await VerifyDenseScatterAsync(host);
        await VerifyDenseLineAsync(host);
        await VerifyOrderedLineAsync(host);
        await VerifyDenseSunburstAsync(host);
        await VerifyDenseSankeyAsync(host);
        await VerifyDenseBarsAsync(host);
        var treemap = new TreemapChart();
        await VerifyTileLayerAsync(host, treemap, value => treemap.Data = value);
        var icicle = new IcicleChart();
        await VerifyTileLayerAsync(host, icicle, value => icicle.Data = value);
        var emptyTemplate = (ControlTemplate)Microsoft.UI.Xaml.Markup.XamlReader.Load(
            """<ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="Control"><Grid /></ControlTemplate>""");
        Control[] controls =
        [
            new BarChart(), new LineChart(), new ScatterChart(), new HeatmapChart(), new SpiderChart(),
            new FunnelChart(), new SankeyChart(), new TreemapChart(), new IcicleChart(), new SunburstChart(),
            new RadialGauge { Maximum = 100 }, new VerticalUsageBar { Maximum = 100 }, new DoughnutGraph(), new LiveAreaGraph()
        ];

        foreach (var chart in controls)
        {
            var name = chart.GetType().Name;
            chart.Width = 380;
            chart.Height = 216;
            ChartSelection.SetMode(chart, ListViewSelectionMode.Single);
            ChartMotion.SetMode(chart, ChartAnimationMode.Never);
            host.Children.Add(chart);
            try
            {
                await WaitForAsync(() => chart.IsLoaded && chart.ActualWidth > 0);
                var peer = FrameworkElementAutomationPeer.CreatePeerForElement(chart)!;
                var type = chart is RadialGauge or VerticalUsageBar ? AutomationControlType.ProgressBar : AutomationControlType.Group;
                Assert(
                    peer.GetAutomationControlType() == type && !string.IsNullOrWhiteSpace(peer.GetName()),
                    $"{name} has a localized fallback name and the expected automation role");
                var label = new TextBlock { Text = $"External {name}" };
                AutomationProperties.SetLabeledBy(chart, label);
                Assert(peer.GetName() == label.Text, $"{name} honors an external accessible label");
                AutomationProperties.SetLabeledBy(chart, null);
                AutomationProperties.SetName(chart, $"Custom {name}");
                Assert(peer.GetName() == $"Custom {name}", $"{name} honors the consumer automation name");

                ReplaceChartData(chart, null);
                ReplaceChartData(chart, []);
                ReplaceChartData(chart, [0, 0]);
                chart.UpdateLayout();
                if (chart is SankeyChart flow)
                {
                    Assert(!flow.TrySelectNode("s") && !flow.TrySelectSeriesByKey("s"), "Sankey omits nodes with no active flow");
                    ReplaceChartData(chart, [1, 0]);
                }

                Assert(ChartSelection.TrySelectSeriesByKey(chart, "s"), $"{name} can select a source series by key");
                ReplaceChartData(chart, [1, 1]);
                Assert(
                    ChartSelection.GetSelectedItem(chart)?.SeriesKey == "s",
                    $"{name} retains keyed selection when constant values replace zero data");
                chart.FlowDirection = FlowDirection.RightToLeft;
                ReplaceChartData(chart, [double.MaxValue, double.Epsilon]);
                chart.UpdateLayout();
                Assert(
                    Descendants(chart).OfType<FrameworkElement>()
                        .All(e => double.IsFinite(e.ActualHeight) && double.IsFinite(e.ActualWidth)),
                    $"{name} has finite layout at extreme magnitudes in RTL");

                var original = chart.Template;
                chart.Template = emptyTemplate;
                chart.ApplyTemplate();
                ReplaceChartData(chart, []);
                chart.Template = original;
                chart.ApplyTemplate();
                chart.UpdateLayout();
                Assert(ChartSelection.GetSelectedItems(chart).Count == 0, $"{name} drops removed identities even without template parts");
                ReplaceChartData(chart, [12, 9]);
                chart.UpdateLayout();
                Assert(
                    ChartSelection.TrySelectSeriesByKey(chart, "s") && peer.GetName() == $"Custom {name}",
                    $"{name} recovers selection and accessibility after template replacement");
                if (chart is LiveAreaGraph live)
                {
                    await VerifyLiveInspectionInputAsync(live);
                    await VerifyLiveCanvasReplacementAsync(live, emptyTemplate);
                }

                if (chart is RadialGauge or VerticalUsageBar)
                {
                    var provider = (IRangeValueProvider)peer.GetPattern(PatternInterface.RangeValue)!;
                    Assert(
                        provider.IsReadOnly && provider.Value == 12 && provider.Minimum == 0 && provider.Maximum == 100,
                        $"{name} reports the actual read-only range separately from its name");
                    Throws<InvalidOperationException>(() => provider.SetValue(88), $"{name} rejects automation writes");
                }

                ReplaceChartData(chart, null);
                chart.UpdateLayout();
                Assert(ChartSelection.GetSelectedItems(chart).Count == 0, $"{name} clears selection on reset");
            }
            finally
            {
                host.Children.Remove(chart);
            }
        }

        VerifyNavigationKeys();
        VerifyLiveResumeBoundary();
        await VerifyInlineRecoveryAsync(host);
        await VerifyPlotStorageAsync(host);
    }

    private static async Task VerifyLiveCanvasReplacementAsync(LiveAreaGraph graph, ControlTemplate emptyTemplate)
    {
        graph.IsPaused = true;
        var original = graph.Template;
        for (var pass = 0; pass < 3; pass++)
        {
            var previous = Descendants(graph).OfType<CanvasAnimatedControl>().Single();
            await WaitForAsync(() => previous.IsLoaded && previous.ActualWidth > 0);
            var unloaded = false;
            void OnUnloaded(object sender, RoutedEventArgs args) => unloaded = true;

            // Replace the template before Win2D can process the pending redraw.
            previous.Unloaded += OnUnloaded;
            previous.Invalidate();
            graph.Template = emptyTemplate;
            graph.ApplyTemplate();
            graph.Template = original;
            graph.ApplyTemplate();
            graph.UpdateLayout();

            var replacement = Descendants(graph).OfType<CanvasAnimatedControl>().Single();
            var draws = 0;
            void OnDraw(ICanvasAnimatedControl sender, CanvasAnimatedDrawEventArgs args) => Interlocked.Increment(ref draws);

            replacement.Draw += OnDraw;
            try
            {
                replacement.Invalidate();
                await WaitForAsync(() => unloaded && Volatile.Read(ref draws) > 0);
                Assert(
                    !ReferenceEquals(previous, replacement) && replacement.Paused,
                    "Replacing a paused live graph unloads the old canvas and draws on the new one");
            }
            finally
            {
                previous.Unloaded -= OnUnloaded;
                replacement.Draw -= OnDraw;
            }
        }
    }

    private static async Task VerifyInlineRecoveryAsync(Grid host)
    {
        var first = new LinePoint { X = 2, Y = 4, Key = "first" };
        var other = new LinePoint { X = 2, Y = 8, Key = "other" };
        var series = new LineSeries { Title = "Orders", Key = "s", Points = { first, new LinePoint { X = 1, Y = 0 }, other }, };
        var line = new LineChart { Series = { series } };
        Throws<ArgumentNullException>(() => line.Series.Add(null!), "Inline series reject null insertions immediately");
        Throws<ArgumentNullException>(() => series.Points[0] = null!, "Inline points reject null replacements immediately");
        Assert(line.Series.Count == 1 && series.Points[0] == first, "Invalid mutations leave both collections intact");
        var scatter = new ScatterChart
        {
            Series =
            {
                new ScatterSeries
                {
                    Title = "Orders",
                    Key = "s",
                    Points =
                    {
                        new ScatterPoint { X = 1, Y = 2, Key = "first" }, new ScatterPoint { X = 1, Y = 0, Key = "other" },
                    }
                }
            },
        };
        var bars = new BarChart
        {
            Series =
            {
                new BarSeries { Key = "s", Title = "Orders", Items = { new BarItem { Value = 4, Key = "first" } } },
                new BarSeries { Key = "t", Title = "Returns", Items = { new BarItem { Value = 2, Key = "first" } } },
            },
        };
        var heat = new HeatmapChart
        {
            Rows =
            {
                new HeatmapRow { Cells = { new HeatmapCell { Value = 12, ColumnKey = "first", Key = "cell" } } },
                new HeatmapRow { Cells = { new HeatmapCell { Value = 4, ColumnKey = "first" } } },
            },
        };
        await CheckAsync(line, () => ChartSelection.TrySelectPoint(line, "s", "other"), key => other.Key = key, "first", "other");
        await CheckAsync(
            scatter, () => ChartSelection.TrySelectPoint(scatter, "s", "first"), key => scatter.Series[0].Points[1].Key = key, "first",
            "other");
        await CheckAsync(
            bars, () => ChartSelection.TrySelectPoint(bars, "s", "first"), key => bars.Series[1].Items[0].Key = key, "other", "first");
        await CheckAsync(heat, () => heat.TrySelectCell("cell"), key => heat.Rows[1].Cells[0].ColumnKey = key, "other", "first");

        async Task CheckAsync(Control chart, Func<bool> select, Action<string> change, string invalid, string valid)
        {
            chart.Height = 200;
            host.Children.Add(chart);
            try
            {
                await WaitForAsync(() => chart.IsLoaded && chart.ActualWidth > 0 && select());
                if (chart is LineChart current)
                {
                    Assert(
                        current.SelectedPoint is { Index: 2, Context.Value: 8 }
                        && GetLinePlot(current).Children.OfType<Microsoft.UI.Xaml.Shapes.Path>().Any(path =>
                            Canvas.GetZIndex(path) == 6 && path.Data is GeometryGroup { Children.Count: 1 }),
                        "Single line selection locates the declared index after sorting repeated X coordinates");
                }

                change(invalid);
                await WaitForAsync(() => ChartSelection.GetSelectedPoint(chart) is null);
                Assert(!select(), $"{chart.GetType().Name} does not guess which conflicting key to select");
                change(valid);
                await WaitForAsync(select);
                Assert(
                    ChartSelection.GetSelectedPoint(chart) is not null, $"{chart.GetType().Name} accepts corrected keys without reloading");
            }
            finally
            {
                host.Children.Remove(chart);
            }
        }
    }

    private static async Task VerifyPlotStorageAsync(Grid host)
    {
        var chart = new LineChart { Height = 200 };
        // Repeated coordinates exercise the full projection buffers.
        var data = Enumerable.Range(0, 10000).Select(index => new LineChartPoint(index / 2, index)).ToArray();
        chart.Data = new LineChartData([new LineChartSeries("Orders", data)]);
        host.Children.Add(chart);
        try
        {
            await WaitForAsync(() => chart.IsLoaded && chart.ActualWidth > 0);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var presenter = typeof(LineChart).GetField("_presenter", flags)!.GetValue(chart)!;

            int Capacity(string name)
            {
                var list = presenter.GetType().GetField(name, flags)!.GetValue(presenter)!;
                return (int)list.GetType().GetProperty("Capacity")!.GetValue(list)!;
            }

            await WaitForAsync(() => Capacity("_points") >= data.Length);
            chart.Data = null;
            await WaitForAsync(() => Capacity("_points") == 0);
            Assert(Capacity("_columns") == 0 && Capacity("_segments") == 0, "Reset releases large plot buffers");
        }
        finally
        {
            host.Children.Remove(chart);
        }
    }

    private static void ReplaceChartData(Control chart, double[]? values)
    {
        var empty = values is not { Length: > 0 };
        var first = empty ? 0 : values![0];
        var last = empty ? 0 : values![^1];
        var color = Color.FromArgb(255, 0, 120, 212);
        var brush = new SolidColorBrush(color);
        switch (chart)
        {
            case BarChart bars:
                bars.Data = values is null ? null :
                    empty ? new([], []) : new(["A", "B", "C"], [new("Orders", [-first, null, last]) { Key = "s" }]);
                break;
            case ScatterChart scatter:
                scatter.Data = values is null ? null :
                    empty ? new([]) : new([new("Orders", [new(-first, last), new(-first, -first)]) { Key = "s" }]);
                break;
            case LineChart line:
                line.Data = values is null ? null :
                    empty ? new([]) : new([new("Orders", [new(-first, -first), new(0, null), new(last, last)]) { Key = "s" }]);
                break;
            case HeatmapChart heat:
                heat.Data = values is null ? null :
                    empty ? new(new double?[0, 0]) :
                    new(new HeatmapChartCell?[,] { { new(-first), null, new(last) } }, null, null, ["s"], null);
                break;
            case SpiderChart spider:
                spider.Data = values is null
                    ? null
                    : new([new("A"), new("B"), new("C")], empty ? [] : [new("Orders", [-first, null, last]) { Key = "s" }]);
                break;
            case FunnelChart funnel:
                funnel.Data = values is null ? null : empty ? new() : new(new FunnelChartStage("A", first) { Key = "s" }, new("B", last));
                break;
            case SankeyChart flow:
                flow.Data = values is null ? null : empty ? new([], []) : new([new("s", "Start"), new("t", "End")], [new("s", "t", first)]);
                break;
            case HierarchyChartBase:
                var data = values is null
                    ? null
                    : new HierarchyChartData(
                        empty
                            ? new("root", "Root", 0)
                            : new("root", "Root", new HierarchyChartNode("s", "Orders", first), new("b", "Other", last)));
                if (chart is TreemapChart tree) tree.Data = data;
                if (chart is IcicleChart ice) ice.Data = data;
                if (chart is SunburstChart sun) sun.Data = data;
                break;
            case RadialGauge gauge:
                gauge.Value = Math.Min(100, first);
                gauge.BandsSource = values is null ? null :
                    empty ? [] : [new(0, 100, color, "Orders", new RadialGaugeBandOptions { Key = "s" })];
                break;
            case VerticalUsageBar meter:
                meter.Value = Math.Min(100, first);
                meter.Data = values is null ? null :
                    empty ? new([], []) : new([new("Orders", brush) { Key = "s" }, new("Other", brush)], values);
                break;
            case DoughnutGraph pie:
                pie.Data = values is null ? null :
                    empty ? new([], []) : new([new("Orders", color) { Key = "s" }, new("Other", color)], values);
                break;
            case LiveAreaGraph live:
                live.SeriesSource = values is null ? null : empty ? new() : new(new LiveGraphSeries("Orders", color, color) { Key = "s" });
                if (!empty)
                {
                    live.Clear();
                    live.AppendSample(DateTimeOffset.UtcNow.AddSeconds(-1), -first);
                    live.AppendSample(last);
                }

                break;
        }
    }

    private static void VerifyNavigationKeys()
    {
        var key = typeof(ChartInspection).GetMethod("NavigationKey", BindingFlags.Static | BindingFlags.NonPublic)!;
        var chart = new LineChart();
        VirtualKey Translate(VirtualKey value) => (VirtualKey)key.Invoke(null, [chart, value])!;
        Assert(Translate(VirtualKey.Left) == VirtualKey.Left, "LTR navigation follows the horizontal axis");
        chart.FlowDirection = FlowDirection.RightToLeft;
        Assert(
            Translate(VirtualKey.Right) == VirtualKey.Left
            && Translate(VirtualKey.Left) == VirtualKey.Right
            && Translate(VirtualKey.Home) == VirtualKey.Home
            && Translate(VirtualKey.Up) == VirtualKey.Up, "RTL mirrors visual movement and preserves logical endpoints and vertical keys");
    }

    private static void VerifyLiveResumeBoundary()
    {
        var graph = new LiveAreaGraph { HistoryDuration = TimeSpan.MaxValue };
        var color = Color.FromArgb(255, 0, 120, 212);
        graph.AddSeries("Series", color, color);
        var end = DateTimeOffset.MaxValue;
        var local = new DateTimeOffset(end.Ticks, TimeSpan.FromHours(1));
        graph.AppendSample(local, 10);
        graph.AppendSample(end.AddTicks(-1), 20);
        graph.IsPaused = true;
        typeof(LiveAreaGraph).GetField("_pausedAt", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(
            graph, DateTimeOffset.UnixEpoch);
        graph.IsPaused = false;
        var samples = LiveSamples(graph);
        static DateTimeOffset Time(object sample) => (DateTimeOffset)sample.GetType().GetProperty("Timestamp")!.GetValue(sample)!;
        Assert(
            !graph.IsPaused && Time(samples[0]!) == local.ToUniversalTime().AddTicks(1) && Time(samples[1]!) == end,
            "Resume preserves spacing at the UTC and local timestamp limits");
    }

    private static async Task VerifyLiveInspectionInputAsync(LiveAreaGraph graph)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var show = typeof(LiveAreaGraph).GetMethod("ShowInspectionCore", flags)!;
        var touch = typeof(LiveAreaGraph).GetMethod("InspectTouch", flags)!;
        var visible = typeof(LiveAreaGraph).GetField("_isInspectionVisible", flags)!;
        var count = 0;
        graph.AutomationFormatter = (point, text) =>
        {
            if (point.Kind == ChartDataPointKind.LiveSample && point.SeriesKey == "s") count++;
            return text;
        };
        show.Invoke(graph, [graph.ActualWidth, 40d, true]);
        typeof(LiveAreaGraph).GetMethod("UpdateInspectionTooltip", flags)!.Invoke(graph, [false]);
        Assert(count == 1, "Live keyboard inspection announces once and ignores background refreshes");
        touch.Invoke(graph, [new Point(150, 40)]);
        Assert((bool)visible.GetValue(graph)!, "A live touch tap pins inspection at the requested position");
        touch.Invoke(graph, [new Point(150, 40)]);
        Assert(!(bool)visible.GetValue(graph)!, "A second tap dismisses live inspection");
        touch.Invoke(graph, [new Point(150, 40)]);
        graph.Clear();
        Assert(!(bool)visible.GetValue(graph)! && LiveSamples(graph).Count == 0, "Clearing live data dismisses a pinned inspection");
        graph.AppendSample(1);
        var color = Color.FromArgb(255, 0, 120, 212);
        graph.SeriesSource = new(new LiveGraphSeries("Orders", color, color) { Key = "s" });
        Assert(LiveSamples(graph).Count == 1, "Restyling the same live identity preserves history");
        graph.SeriesSource = new(new LiveGraphSeries("Orders", color, color) { Key = "replacement" });
        Assert(
            LiveSamples(graph).Count == 0 && ChartSelection.GetSelectedItem(graph) is null,
            "A new series key cannot inherit history or selection from an identically named live series");
        graph.AppendSample(3);
        touch.Invoke(graph, [new Point(150, 40)]);
        var timer = (DispatcherTimer)typeof(LiveAreaGraph).GetField("_inspectionTimer", flags)!.GetValue(graph)!;
        Assert(timer.IsEnabled, "Live inspection refreshes while pinned");
        await Task.Run(graph.Clear);
        await WaitForAsync(() => !timer.IsEnabled);
        Assert(
            !(bool)visible.GetValue(graph)! && LiveSamples(graph).Count == 0,
            "Clearing live data from a producer stops the inspection timer on the UI thread");
    }

    private static void VerifySnapshotRejections()
    {
        var zero = new LineChartPoint(0, 0);
        var epoch = new LineChartPoint(DateTimeOffset.MinValue, null);
        Assert(
            zero is { X: 0, Y: 0, Timestamp: null }
            && epoch is { X: null, Timestamp: not null, Y: null }
            && zero != default
            && epoch != default
            && zero != new LineChartPoint(0, null)
            && zero == (zero with { Key = "id" }) with { Key = null },
            "Compact line points distinguish missing values, numeric zero and the earliest timestamp");
        Assert(
            IntPtr.Size != 8 || System.Runtime.CompilerServices.Unsafe.SizeOf<LineChartPoint>() <= 56,
            "Line points stay within the 56-byte x64 snapshot budget");
        Throws<ArgumentException>(() => new LineChartSeries("A", [default]), "A default line point has no X coordinate");
        var color = Color.FromArgb(255, 0, 120, 212);
        var brush = new SolidColorBrush(color);
        Throws<ArgumentException>(() => new BarChartData(["A", "B"], [], ["x", "x"]), "Reject duplicate bar categories");
        Throws<ArgumentException>(
            () => new LineChartSeries("A", [new(0, 1) { Key = "x" }, new(1, 2) { Key = "x" }]), "Reject duplicate line point keys");
        Throws<ArgumentException>(
            () => new ScatterChartSeries("A", [new(0, 1) { Key = "x" }, new(1, 2) { Key = "x" }]), "Reject duplicate scatter point keys");
        Throws<ArgumentException>(
            () => new HeatmapChartData(new HeatmapChartCell?[,] { { new(1) { Key = "x" }, new(2) { Key = "x" } } }),
            "Reject duplicate heatmap cell keys");
        Throws<ArgumentException>(
            () => new SpiderChartData(
                [new("A"), new("B"), new("C")], [new("One", [0, 1, 2]) { Key = "x" }, new("Two", [1, 2, 3]) { Key = "x" }]),
            "Reject duplicate spider keys");
        Throws<ArgumentException>(
            () => new FunnelChartData(new FunnelChartStage("A", 0) { Key = "x" }, new("B", 2) { Key = "x" }),
            "Reject duplicate funnel stage keys");
        Throws<ArgumentException>(() => new SankeyChartData([new("x", "A"), new("x", "B")], []), "Reject duplicate Sankey nodes");
        Throws<ArgumentException>(
            () => new HierarchyChartData(new("x", "A", new HierarchyChartNode("x", "B", 1))),
            "All hierarchy charts reject duplicate ancestor keys");
        Throws<ArgumentException>(
            () => new DoughnutGraphData([new("A", color) { Key = "x" }, new("B", color) { Key = "x" }], [1, 2]),
            "Reject duplicate slice keys");
        Throws<ArgumentException>(
            () => new VerticalUsageBarData([new("A", brush) { Key = "x" }, new("B", brush) { Key = "x" }], [1, 2]),
            "Reject duplicate meter keys");
        Throws<ArgumentException>(
            () => new LiveGraphSeriesCollection(
                new LiveGraphSeries("A", color, color) { Key = "x" }, new LiveGraphSeries("B", color, color) { Key = "x" }),
            "Reject duplicate live keys");

        var gauge = new RadialGauge();
        var key = new RadialGaugeBandOptions { Key = "same" };
        var band = new RadialGaugeBand(0, 0.5, color, "Low", key);
        gauge.SetBands(band);
        Throws<ArgumentException>(
            () => gauge.SetBands(band, new RadialGaugeBand(0.5, 1, color, "High", key)),
            "Gauge rejects duplicate keys even on disjoint bands");
        Assert(gauge.Bands.Count == 1 && gauge.Bands[0] == band, "Invalid gauge keys preserve the last valid band");
        Throws<ArgumentException>(() => new FunnelChartData(new FunnelChartStage("A", -1)), "Funnel rejects negative counts");
        Throws<ArgumentException>(() => new HierarchyChartNode("a", "A", -1), "Hierarchy rejects negative weights");
        Throws<ArgumentException>(() => new LineChartData([null!]), "Line chart rejects null series");
        Throws<ArgumentException>(() => new ScatterChartData([null!]), "Scatter chart rejects null series");

        foreach (var value in new[] { double.NaN, double.NegativeInfinity, double.PositiveInfinity })
        {
            Throws<ArgumentException>(() => new ScatterChartPoint(1, value), $"Scatter rejects Y = {value}");
            Throws<ArgumentException>(() => new ScatterChartPoint(value, 1), $"Scatter rejects X = {value}");
            Throws<ArgumentException>(() => new SpiderChartSeries("A", [value]), $"Spider rejects {value}");
            Throws<ArgumentException>(() => new FunnelChartData(new FunnelChartStage("A", value)), $"Funnel rejects {value}");
            Throws<ArgumentException>(
                () => new SankeyChartData([new("a", "A"), new("b", "B")], [new("a", "b", value)]), $"Sankey rejects {value}");
            Throws<ArgumentException>(() => new HierarchyChartNode("a", "A", value), $"Hierarchy rejects {value}");
            Throws<ArgumentException>(() => new RadialGaugeBand(0, value, color), $"Gauge rejects {value}");
            Throws<ArgumentException>(() => new VerticalUsageBarData([new("A", brush)], [value]), $"Usage meter rejects {value}");
        }
    }
}
