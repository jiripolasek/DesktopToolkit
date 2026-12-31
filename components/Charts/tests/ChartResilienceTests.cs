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
            var presenter = chart.GetType().GetField("_presenter", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(chart)!;
            var tiles = presenter.GetType().GetField("_tiles", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var layout = tiles.GetValue(presenter);
            presenter.GetType().GetMethod("Render")!.Invoke(presenter, null);
            Assert(ReferenceEquals(layout, tiles.GetValue(presenter)), "Unchanged bounds and hierarchy reuse the tile layout");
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
            var before = plot.Children.OfType<Border>().ToArray();
            var oldName = AutomationProperties.GetName(before[1]);
            values[1] = 3;
            chart.Data = new(categories, [new("Series", values)]);
            Assert(before.SequenceEqual(plot.Children.OfType<Border>()) && AutomationProperties.GetName(before[1]) != oldName,
                "Bar value updates reuse named visuals and refresh the changed value");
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
            [new("a", "b0", 0), .. targets.Select(node => new SankeyChartLink("a", node.Key, 1))]);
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
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var presenter = typeof(SankeyChart).GetField("_presenter", flags)!.GetValue(chart)!;
            object? Read(string name) => presenter.GetType().GetField(name, flags)!.GetValue(presenter);
            var layout = Read("_layout");
            var points = Read("_linkPoints");
            var node = ((System.Collections.IList)Read("_nodePaths")!)[0];
            ChartRendering.SetPreference(chart, ChartRenderingPreference.PreferPerformance);
            Assert(layout is not null && ReferenceEquals(layout, Read("_layout")) && ReferenceEquals(points, Read("_linkPoints"))
                   && ReferenceEquals(node, ((System.Collections.IList)Read("_nodePaths")!)[0]),
                "Sankey reuses the layout, node visual and link points across redraws");
            ChartRendering.SetPreference(chart, ChartRenderingPreference.PreferMemory);
            Assert(Read("_layout") is null && ((Array)Read("_linkPoints")!).Length == 0, "Sankey releases optional layout state");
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
            Width = 400, Height = Math.Min(320, Math.Floor(1400 / (host.XamlRoot?.RasterizationScale ?? 1))),
            Data = new(new HierarchyChartNode("root", "Root",
                Enumerable.Range(0, 100).Select(i => new HierarchyChartNode($"node{i}", $"Tile {i}", 1)).ToArray())),
        };
        ChartSelection.SetMode(chart, ListViewSelectionMode.Single);
        ChartSelection.SetUnit(chart, ChartSelectionUnit.DataPoint);
        host.Children.Add(chart);
        try
        {
            await WaitForAsync(() => Descendants(chart).OfType<CanvasControl>().Any());
            var surface = Descendants(chart).OfType<CanvasControl>().Single();
            await WaitForDrawAsync(surface);
            await VerifyRetainedDrawAsync(chart, () => chart.Data = new(new HierarchyChartNode("root", "Root",
                Enumerable.Range(0, 100).Select(i => new HierarchyChartNode($"node{i}", $"Tile {i}", i + 1)).ToArray())));
            Assert(chart.TryGetTileBounds("node20", out var bounds) && bounds.Width > 0, "Win2D sunburst preserves sector bounds");

            static HierarchyChartData DenseRing(int offset) => new(new HierarchyChartNode("root", "Root",
                Enumerable.Range(0, 10_000).Select(i => new HierarchyChartNode($"node{i}", $"Tile {i}", 1 + (i + offset) % 4)).ToArray()));

            await VerifyRetainedDrawAsync(chart, () => chart.Data = DenseRing(0));
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var presenter = typeof(SunburstChart).GetField("_presenter", flags)!.GetValue(chart)!;
            var type = presenter.GetType();
            var layers = (System.Collections.IList)type.GetField("_layers", flags)!.GetValue(presenter)!;
            var layer = layers[0]!;
            var field = layer.GetType().GetField("_ring", flags)!;
            Microsoft.Graphics.Canvas.CanvasBitmap? Ring() => (Microsoft.Graphics.Canvas.CanvasBitmap?)field.GetValue(layer);
            var first = Ring() ?? throw new InvalidOperationException("Auto did not cache the dense sunburst.");
            var center = (int)first.SizeInPixels.Width / 2;
            Assert(first.GetPixelColors(center, center, 1, 1)[0].A == 0
                   && first.GetPixelColors(center + center / 2, center, 1, 1)[0].A > 0,
                "The cached sunburst paints the ring and leaves the center transparent");
            await WaitForDrawAsync(surface);
            Assert(ReferenceEquals(first, Ring()), "An unchanged dense sunburst reuses its ring bitmap");

            var find = type.GetMethod("FindTile", flags)!.CreateDelegate<Func<string, int>>(presenter);
            var hit = type.GetMethod("HitTest", flags)!.CreateDelegate<Func<Point, int>>(presenter);
            Point Anchor(int index)
            {
                var item = type.GetMethod("ReadTile", flags)!.Invoke(presenter, [index])!;
                return (Point)item.GetType().GetProperty("Anchor")!.GetValue(item)!;
            }

            var tile = find("node8751");
            var original = Anchor(tile);
            await VerifyRetainedDrawAsync(chart, () => chart.StartAngle = 0);
            Assert(ReferenceEquals(first, Ring()) && hit(original) != tile && hit(Anchor(tile)) == tile,
                "Rotation reuses the ring and moves the inspection target");
            await VerifyRetainedDrawAsync(chart, () => chart.StartAngle = -90);
            Assert(ReferenceEquals(first, Ring()) && hit(original) == tile, "Resetting the angle restores the original target");

            var next = DenseRing(1);
            await VerifyRetainedDrawAsync(chart, () => chart.Data = next);
            var second = Ring();
            Assert(second is not null && !ReferenceEquals(first, second), "Changing sector weights replaces the cached ring");
            var highlight = type.GetMethod("HighlightBranch", flags)!.CreateDelegate<Action<int>>(presenter);
            await VerifyRetainedDrawAsync(chart, () => highlight(8751));
            Assert(Ring() is not null && !ReferenceEquals(second, Ring()), "Highlighting a branch refreshes the ring");
            Assert(hit(Anchor(tile)) == tile && chart.TrySelectNode("node8751")
                   && ChartSelection.GetSelectedPoint(chart) is { Key: "node8751", Context.Value: 1 } point
                   && ReferenceEquals(point.Context.Item, next.FindNode("node8751")),
                "Dense sunburst inspection and selection preserve the original node");
            await VerifyRetainedDrawAsync(chart, () => ChartRendering.SetPreference(chart, ChartRenderingPreference.PreferMemory));
            Assert(Ring() is null, "PreferMemory releases the sunburst bitmap");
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
            var before = ((RectangleGeometry)hosts[0].Clip).Rect;
            await VerifyRetainedDrawAsync(chart, () =>
            {
                Assert(chart.PanBy(0.05), "Queue a numeric line pan before resizing");
                chart.Width = 320;
                chart.Height = 240;
                chart.UpdateLayout();
            });
            Assert(hosts.All(layer => layer.Clip is RectangleGeometry clip
                       && clip.Rect.Width < before.Width && clip.Rect.Height < before.Height
                       && clip.Rect.Right <= layer.Width && clip.Rect.Bottom <= layer.Height),
                "A resize during a queued pan fits the area and stroke to the new plot");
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

    private static async Task VerifyScatterEdgesAsync(ScatterChart chart)
    {
        ScatterChartPoint[] edges = [new(0, 0), new(100, 100), new(25, 50), new(75, 50), new(50, 25), new(50, 75)];
        chart.MarkerSize = 20;
        chart.Data = new([new("Win2D", [.. edges, .. Enumerable.Repeat(edges[0], 250)]), new("XAML", edges)]);
        await WaitForAsync(() => Descendants(chart).OfType<CanvasControl>().Any());
        var surface = Descendants(chart).OfType<CanvasControl>().Single();
        await WaitForDrawAsync(surface);
        var plot = Descendants(chart).OfType<Canvas>().Single(item => item.Name == "PART_Plot");
        var host = (Grid)surface.Parent;
        Rect Clip() => ((RectangleGeometry)host.Clip).Rect;
        Microsoft.UI.Xaml.Shapes.Path MarkerPath() => plot.Children.OfType<Microsoft.UI.Xaml.Shapes.Path>().Single();
        EllipseGeometry[] Markers() => ((GeometryGroup)MarkerPath().Data).Children.OfType<EllipseGeometry>().ToArray();

        var bounds = Clip();
        var markers = Markers();
        Assert(markers.Length == edges.Length && markers.All(mark =>
                mark.Center.X - mark.RadiusX >= bounds.Left - 0.01 && mark.Center.X + mark.RadiusX <= bounds.Right + 0.01
                && mark.Center.Y - mark.RadiusY >= bounds.Top - 0.01 && mark.Center.Y + mark.RadiusY <= bounds.Bottom + 0.01),
            "Automatic scatter bounds leave room for the full markers at both extremes");
        await VerifyRetainedDrawAsync(chart, () =>
        {
            chart.XAxis = new ChartAxisOptions(minimum: 0);
            chart.YAxis = new ChartAxisOptions { BoundsMode = ChartAxisBoundsMode.Exact };
        });
        bounds = Clip();
        markers = Markers();
        Assert(Near(markers[0].Center.X, bounds.Left) && markers[1].Center.X + markers[1].RadiusX <= bounds.Right + 0.01
               && Near(markers[0].Center.Y, bounds.Bottom) && Near(markers[1].Center.Y, bounds.Top),
            "Only the automatic end of a partially configured scatter axis is padded");

        // Each side cuts through a marker whose center is just outside the viewport.
        await VerifyRetainedDrawAsync(chart, () => chart.Viewport = new ScatterChartViewport(25.1, 74.9, 25.1, 74.9));
        bounds = Clip();
        markers = Markers();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var presenter = typeof(ScatterChart).GetField("_presenter", flags)!.GetValue(chart)!;
        var layer = ((System.Collections.IList)presenter.GetType().GetField("_layers", flags)!.GetValue(presenter)!)[0]!;
        var centers = (List<System.Numerics.Vector2>)layer.GetType().GetProperty("Centers", flags)!.GetValue(layer)!;
        Assert(MarkerPath().Clip is RectangleGeometry clip && clip.Rect == bounds && markers.Length == 4 && centers.Count == 4
               && markers[0].Center.X < bounds.Left && markers[1].Center.X > bounds.Right
               && markers[2].Center.Y > bounds.Bottom && markers[3].Center.Y < bounds.Top
               && markers.Zip(centers).All(pair => Near(pair.First.Center.X, pair.Second.X) && Near(pair.First.Center.Y, pair.Second.Y)),
            "XAML and Win2D clip the same four partial markers at the settled plot edges");
        Assert(presenter.GetType().GetField("_points", flags)!.GetValue(presenter) is System.Collections.IList { Count: 0 },
            "Partial markers outside the viewport are not inspection targets");
    }

    private static async Task VerifyScatterSelectorAsync(Grid host)
    {
        ScatterChartPoint[] points =
        [
            new(0, 0), new(100, 100) { Appearance = new ChartAppearance { MarkerSize = 10 } },
            new(49, 50), new(50, 50), .. Enumerable.Range(1, 32).Select(i => new ScatterChartPoint(i, i)),
        ];
        var chart = new ScatterChart { Width = 480, Height = 300, Data = new([new("Styled", points)]) };
        host.Children.Add(chart);
        try
        {
            await WaitForAsync(() => chart.IsLoaded && chart.ActualWidth > 0);
            chart.UpdateLayout();
            var plot = Descendants(chart).OfType<Canvas>().Single(item => item.Name == "PART_Plot");
            var large = new ChartAppearance
            {
                Marker = new ChartMarker { Size = 48, OutlinePen = new ChartPen { Thickness = 8, Color = Microsoft.UI.Colors.Blue } },
            };
            var calls = 0;
            chart.AppearanceSelector = value =>
            {
                calls++;
                return value.X is 0 or 49 or 100 ? large : null;
            };
            var (clip, markers) = ReadMarkers();
            Assert(calls == points.Length && markers.Length == points.Length && markers[0].RadiusX == 24 && markers[1].RadiusX == 5,
                "Scatter layout and drawing share one selector call per point and respect local overrides");
            Assert(markers[0].Center.X >= clip.Left + 28 && markers[0].Center.Y <= clip.Bottom - 28,
                "Automatic scatter bounds include the selected marker and its outline");

            chart.Viewport = new ScatterChartViewport(49, 51, 49, 51);
            calls = 0;
            Assert(chart.PanBy(0.06, 0), "Pan across a styled scatter marker");
            var (panClip, partial) = ReadMarkers();
            Assert(calls == 2 && partial.Length == 2 && partial[0].Center.X < panClip.Left
                   && partial[0].Center.X + 28 > panClip.Left,
                "Panning skips distant selector calls and keeps a partial outline");
            chart.ResetViewport();
            chart.AppearanceSelector = null;
            var (resetClip, reset) = ReadMarkers();
            Assert(reset[0].Center.X - resetClip.Left < markers[0].Center.X - clip.Left,
                "Changing the selector invalidates the previous marker padding");

            (Rect Clip, EllipseGeometry[] Markers) ReadMarkers()
            {
                var paths = plot.Children.OfType<Microsoft.UI.Xaml.Shapes.Path>().ToArray();
                return (((RectangleGeometry)paths[0].Clip).Rect,
                    paths.SelectMany(path => ((GeometryGroup)path.Data).Children.OfType<EllipseGeometry>()).ToArray());
            }
        }
        finally
        {
            host.Children.Remove(chart);
        }
    }

    private static async Task VerifyScatterFormatterAsync(Grid host)
    {
        var chart = new ScatterChart { Width = 900, Height = 300, XAxis = new ChartAxisOptions(0, 100, showLabels: false) };
        var outside = false;
        chart.YAxis = new ChartAxisOptions(0, 100)
        {
            TickFormatter = y =>
            {
                var view = chart.VisibleViewport;
                outside |= view is not null && (y < view.MinimumY || y > view.MaximumY);
                return view is not null && y > 90 ? "100 thousand" : "1k";
            },
        };
        var anchor = new ScatterChartSeries("Anchor", [new(25, 50)]);
        chart.Data = new([anchor]);
        ChartRendering.SetPreference(chart, ChartRenderingPreference.PreferPerformance);
        host.Children.Add(chart);
        try
        {
            await WaitForAsync(() => chart.IsLoaded && chart.ActualWidth > 0);
            chart.UpdateLayout();
            var plot = Descendants(chart).OfType<Canvas>().Single(item => item.Name == "PART_Plot");
            Microsoft.UI.Xaml.Shapes.Path Marker() => plot.Children.OfType<Microsoft.UI.Xaml.Shapes.Path>().Single();
            Rect Bounds() => ((RectangleGeometry)Marker().Clip).Rect;
            double AnchorX() => ((EllipseGeometry)((GeometryGroup)Marker().Data).Children[0]).Center.X;

            await CheckZoomAsync();
            chart.Data = new([anchor, new("Dense", Enumerable.Repeat(new ScatterChartPoint(50, 50), 512).ToArray())]);
            await WaitForAsync(() => Descendants(chart).OfType<CanvasControl>().Any(canvas => canvas.IsLoaded));
            var surface = Descendants(chart).OfType<CanvasControl>().Single();
            await CheckZoomAsync(surface);

            async Task CheckZoomAsync(CanvasControl? cached = null)
            {
                var fit = Bounds();
                var x = AnchorX();
                Assert(chart.ZoomBy(1.35, 0.25) && Bounds() == fit && Near(AnchorX(), x) && !outside,
                    "Short custom Y ticks keep the scatter zoom anchor fixed and only format visible ticks");
                if (cached is not null)
                {
                    await WaitForDrawAsync(cached);
                    Assert(cached.Margin.Right < 0 && ((Grid)cached.Parent).Clip is RectangleGeometry clip && clip.Rect == fit,
                        "The cached scatter surface matches the zoomed XAML plot with custom Y ticks");
                }

                Assert(chart.PanBy(0, 1) && Bounds() == fit, "A wider custom Y tick keeps the plot fixed during a pan");
                await WaitForAsync(() => Bounds().Left > fit.Left);
                var label = plot.Children.OfType<TextBlock>().Single(item => item.Text == "100 thousand");
                Assert(!outside && Near(Bounds().Right, fit.Right) && Near(Bounds().Left, label.Width + 8),
                    "The settled scatter plot makes room for the wider custom Y tick");
                chart.ResetViewport();
                Assert(Bounds() == fit, "Resetting the scatter viewport restores the short custom Y labels");
            }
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

        await VerifyScatterSelectorAsync(host);
        await VerifyScatterFormatterAsync(host);
        var points = Enumerable.Range(0, 512).Select(i => new ScatterChartPoint(i, i % 17)).ToArray();
        var chart = new ScatterChart { Width = 480, Height = 300 };
        host.Children.Add(chart);
        try
        {
            await VerifyScatterEdgesAsync(chart);
            await VerifyRetainedDrawAsync(chart, () =>
            {
                chart.ClearValue(ScatterChart.MarkerSizeProperty);
                chart.XAxis = chart.YAxis = null;
                chart.Data = new([new("Series", points)]);
                chart.Viewport = new ScatterChartViewport(100, 400, 0, 17);
            });
            await VerifyRetainedDrawAsync(chart, () => chart.Width = 520);
            chart.Data = new([new("A", points), new("Small", points[100..120]), new("B", points)]);
            await WaitForAsync(() => Descendants(chart).OfType<CanvasControl>().Count() == 2);
            await VerifyRetainedDrawAsync(chart, () =>
                chart.Data = new([new("A", points), new("Small", points[110..130]), new("B", points)]));
            var plot = Descendants(chart).OfType<Canvas>().Single(item => item.Name == "PART_Plot");
            var layers = Descendants(chart).OfType<CanvasControl>().Select(canvas => plot.Children.IndexOf((Grid)canvas.Parent)).ToArray();
            Assert(plot.Children.Skip(layers[0] + 1).Take(layers[1] - layers[0] - 1).OfType<Microsoft.UI.Xaml.Shapes.Path>().Any(),
                "XAML scatter marks remain between the corresponding Win2D layers");
            chart.Data = new([new("B", points)]);
            Assert(Descendants(chart).OfType<CanvasControl>().Count() == 1, "Removing a scatter series releases the unused surface");
            points[88] = points[88] with { Appearance = new ChartAppearance { MarkerSize = 12 } };
            chart.Data = new([new("Series", points)]);
            Assert(!Descendants(chart).OfType<CanvasControl>().Any(), "Mixed scatter styles use the XAML marker path");
            chart.Data = new([new("Series", points[100..])]);
            await WaitForAsync(() => Descendants(chart).OfType<CanvasControl>().Any());
            Assert(chart.VisibleViewport is not null, "Dense scatter redraw retains the viewport");
            var previous = Descendants(chart).OfType<CanvasControl>().Single();
            await WaitForDrawAsync(previous);
            var previousHost = (Grid)previous.Parent;
            host.Children.Remove(chart);
            await WaitForAsync(() => !chart.IsLoaded && previousHost.Children.Count == 0);
            host.Children.Add(chart);
            await WaitForAsync(() => Descendants(chart).OfType<CanvasControl>().Any(canvas => canvas.IsLoaded));
            var reloaded = Descendants(chart).OfType<CanvasControl>().Single();
            Assert(!ReferenceEquals(reloaded, previous), "Reloading scatter creates a fresh drawing surface");
            await WaitForDrawAsync(reloaded);
            await VerifyScatterPreferencesAsync(chart, reloaded);
        }
        finally
        {
            host.Children.Remove(chart);
        }
    }

    private static async Task VerifyScatterPreferencesAsync(ScatterChart chart, CanvasControl surface)
    {
        var drawing = typeof(ScatterChart).Assembly.GetType("JPSoftworks.DesktopToolkit.Charts.ScatterChartDrawing", true)!;
        var policy = drawing.GetMethod("AutoCacheMode", BindingFlags.Static | BindingFlags.NonPublic)!;
        string? Mode(long load, long high) => policy.Invoke(null, [load, high])!.ToString();
        Assert(Mode(0, 0) == "Auto" && Mode(899, 900) == "Auto", "Auto uses its usual cache below the GC threshold");
        Assert(Mode(900, 900) == "Compact" && Mode(944, 900) == "Compact", "High memory load reduces the Auto cache");
        Assert(Mode(945, 900) == "Direct", "Severe memory pressure disables the Auto cache");

        Assert(ChartRendering.GetPreference(chart) == ChartRenderingPreference.Auto && surface.Margin.Left == 0,
            "Auto does not reserve a buffer for small scatter series");
        await VerifyRetainedDrawAsync(chart, () => ChartRendering.SetPreference(chart, ChartRenderingPreference.PreferPerformance));
        var wide = -surface.Margin.Right;
        Assert(wide > 0 && surface.Margin.Left > surface.Margin.Right,
            "Performance mode reuses the space under the Y axis for overscan");

        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var presenter = typeof(ScatterChart).GetField("_presenter", flags)!.GetValue(chart)!;
        var type = presenter.GetType();
        object? Field(string name) => type.GetField(name, flags)!.GetValue(presenter);
        var layers = (System.Collections.IList)Field("_layers")!;
        var layer = layers[0]!;
        long Reserved() => (long)drawing.GetField("_reservedBytes", flags)!.GetValue(layer)!;
        (string Mode, long Bytes, bool Buffered, Thickness Margin) Cache()
        {
            var paint = drawing.GetField("_paint", flags)!.GetValue(layer)!;
            var mode = paint.GetType().GetProperty("Mode")!.GetValue(paint)!.ToString()!;
            return (mode, Reserved(), drawing.GetField("_cache", flags)!.GetValue(layer) is not null, surface.Margin);
        }

        bool VerifyAutoCache((string Mode, long Bytes, bool Buffered, Thickness Margin) cache)
        {
            if (cache.Bytes == 0)
            {
                Assert((cache.Mode is "Auto" or "Compact" or "Direct") && !cache.Buffered && cache.Margin == default,
                    "A direct draw or denied reservation leaves the dense chart unbuffered");
                return false;
            }

            Assert(cache.Buffered && cache.Bytes > 0 && (cache.Mode is "Auto" or "Compact")
                   && cache.Bytes <= (cache.Mode == "Compact" ? 8 : 32) * 1024 * 1024,
                "The scatter cache fits its memory policy");
            var margin = cache.Margin;
            Assert(margin.Right < 0 && -margin.Right < wide, "Auto uses a smaller border for dense navigation");
            Assert(margin.Top < margin.Bottom && margin.Bottom <= 0, "Auto reuses the space under the X axis for overscan");
            return true;
        }

        var visual = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(surface);
        async Task<System.Numerics.Matrix4x4> VerifyTranslationAsync(double x, double y, float? reversingFrom = null)
        {
            var host = (Grid)surface.Parent;
            var clip = ((RectangleGeometry)host.Clip).Rect;
            var before = Cache();
            var after = before;
            var transform = System.Numerics.Matrix4x4.Identity;
            Rect? movingClip = null;
            var drawn = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void Observe(CanvasControl sender, CanvasDrawEventArgs args) => Capture();
            void Capture()
            {
                // A later settle draw can reset both the preview and the memory policy.
                if (drawn.Task.IsCompleted)
                {
                    return;
                }

                after = Cache();
                transform = visual.TransformMatrix;
                movingClip = (host.Clip as RectangleGeometry)?.Rect;
                drawn.TrySetResult();
            }

            surface.Draw += Observe;
            try
            {
                Assert(chart.PanBy(x, y), "Pan the cached series");
                if (reversingFrom.HasValue && Cache().Mode == before.Mode)
                {
                    // A reversal within the displayed copy translates it without a draw.
                    Capture();
                }

                await drawn.Task.WaitAsync(TimeSpan.FromSeconds(3));
            }
            finally
            {
                surface.Draw -= Observe;
            }

            Assert(surface.IsLoaded && surface.Parent == host && movingClip == clip,
                "Panning keeps the original surface and settled marker clip");
            if (ChartRendering.GetPreference(chart) == ChartRenderingPreference.Auto
                && (!VerifyAutoCache(after) || before.Mode != after.Mode || before.Bytes == 0))
            {
                Assert(transform.IsIdentity, "A new cache or direct draw starts at the requested viewport");
                return transform;
            }

            var moved = reversingFrom is float edge ? transform.M41 > edge : transform.M41 != 0 && (transform.M42 == 0) == (y == 0);
            Assert(moved && transform == System.Numerics.Matrix4x4.CreateTranslation(transform.M41, transform.M42, 0),
                "An oversized pan surface moves without scaling markers");
            return transform;
        }

        await VerifyTranslationAsync(0.23, 0);
        var viewport = chart.VisibleViewport;
        await VerifyRetainedDrawAsync(chart, () => ChartRendering.SetPreference(chart, ChartRenderingPreference.PreferMemory));
        Assert(visual.TransformMatrix == System.Numerics.Matrix4x4.Identity && surface.Margin.Left == 0
               && chart.VisibleViewport == viewport, "Changing preference clears the preview without resetting navigation");

        chart.ClearValue(ChartRendering.PreferenceProperty);
        var series = new ScatterChartSeries("Dense", Enumerable.Range(0, 8192).Select(i => new ScatterChartPoint(i, i % 17)).ToArray());
        await VerifyRetainedDrawAsync(chart, () =>
        {
            chart.Viewport = null;
            chart.Data = new([series]);
        });
        Assert(surface.Margin.Left == 0, "Auto keeps a fit view lean");
        int HitTargetCount() => ((System.Collections.IList)Field("_points")!).Count;
        bool Deferred() => HitTargetCount() == 0 && Field("_projectPoints") is Action;
        Assert(Deferred(), "A dense fit view waits for inspection before building hit targets");
        await VerifyRetainedDrawAsync(chart, () => Assert(chart.ZoomBy(2), "Zoom the dense scatter chart"));
        var zoom = Cache();
        VerifyAutoCache(zoom);
        var delta = zoom.Mode == "Compact" ? 0.04 : 0.15;
        var first = await VerifyTranslationAsync(delta, delta);

        bool PreviewActive(System.Numerics.Matrix4x4 preview) =>
            !preview.IsIdentity && visual.TransformMatrix == preview && drawing.GetField("_transforming", flags)!.GetValue(layer) is true;

        if (zoom.Mode == "Compact" && PreviewActive(first) && drawing.GetField("_mask", flags)!.GetValue(layer) is not null)
        {
            var edge = await VerifyTranslationAsync(0.055, 0.01);
            if (PreviewActive(edge))
            {
                Assert(edge.M41 > 0, "The compact cache leaves room to reverse at the edge");
                await VerifyTranslationAsync(-0.046, 0, reversingFrom: edge.M41);
            }
        }

        await VerifyRetainedDrawAsync(chart, () => chart.Data = new([series]));
        Assert(surface.Margin == default && chart.VisibleViewport is null && Reserved() == 0,
            "Replacing data discards the Auto cache and releases its reservation");

        // A preset viewport starts without a cache, independent of the current memory load.
        await VerifyRetainedDrawAsync(chart, () =>
        {
            chart.Viewport = new ScatterChartViewport(3600, 4900, 6, 10);
            chart.Data = new([series]);
        });
        Assert(Cache() is { Mode: "Direct", Buffered: false, Bytes: 0 }, "A new snapshot starts in direct mode");
        await VerifyTranslationAsync(0.1, 0);
        await VerifyRetainedDrawAsync(chart, () => chart.Viewport = null);

        ChartRendering.SetPreference(chart, ChartRenderingPreference.PreferPerformance);
        await VerifyRetainedDrawAsync(chart, () => Assert(chart.ZoomBy(2), "Prepare a dense performance cache"));
        await VerifyTranslationAsync(0.23, 0.23);
        var labels = Descendants(chart).OfType<TextBlock>().ToArray();
        Assert(chart.PanBy(-0.02, -0.02) && chart.PanBy(-0.04, -0.04), "Move twice between display frames");
        Assert(labels.Length > 0 && labels.Intersect(Descendants(chart).OfType<TextBlock>()).Any(),
            "Consecutive pans retain the axis controls");
        await VerifyRetainedDrawAsync(chart, () => chart.Viewport = new ScatterChartViewport(3600, 4900, 6, 10));
        await WaitForAsync(() => visual.TransformMatrix == System.Numerics.Matrix4x4.Identity);
        var axisPlot = Descendants(chart).OfType<Canvas>().Single(item => item.Name == "PART_Plot");
        var settledLabels = VisibleLabels().Where(tick => tick.Alignment == TextAlignment.Center).ToArray();
        var maskField = drawing.GetField("_mask", flags)!;
        var mask = maskField.GetValue(layer);
        var tint = mask?.GetType().GetField("_tint", flags);
        var effect = tint?.GetValue(mask);
        await VerifyTranslationAsync(0.04, 0);
        if (mask is not null)
        {
            Assert(effect is not null && ReferenceEquals(effect, tint!.GetValue(maskField.GetValue(layer))),
                "The first copy of a performance cache reuses its mask effects");
        }

        Assert(TickValues(TextAlignment.Center) is [3750, 4000, 4250, 4500, 4750]
               && settledLabels.Length == 5 && settledLabels.All(tick =>
                   tick.Label.Text == tick.Text && Canvas.GetLeft(tick.Label) < tick.X && axisPlot.Children.Contains(tick.Label)),
            "The first pan moves the same regular X ticks without relabeling them");
        Assert(chart.PanBy(0.075, 0) && chart.PanBy(0.075, 0), "Pan toward the edge of the displayed copy");
        if (mask?.GetType().GetField("_stamp", flags)!.GetValue(mask) is not null)
        {
            Assert(drawing.GetField("_refill", flags)!.GetValue(layer) is not null,
                "Two steady steps predict a refill before the displayed copy reaches its edge");
        }

        var refill = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Assert(chart.DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => refill.TrySetResult()),
            "Wait for the optional offscreen refill");
        await refill.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert(chart.PanBy(-0.38, 0) && visual.TransformMatrix.M41 > 0 && visual.TransformMatrix.M11 == 1,
            "An immediate reversal can still translate the displayed copy after the mask advances");
        Assert(chart.PanBy(0.23, 0) && visual.TransformMatrix.M41 < 0, "A second reversal reuses the same copy");
        var beforeCopy = visual.TransformMatrix;
        Assert(chart.PanBy(0.18, 0) && visual.TransformMatrix.M41 < beforeCopy.M41
               && visual.TransformMatrix.M42 == 0 && visual.TransformMatrix.M11 == 1 && visual.TransformMatrix.M22 == 1,
            "The cached content keeps moving horizontally while a new copy is queued");
        await VerifyRetainedDrawAsync(chart, () => chart.Viewport = new ScatterChartViewport(3600, 4900, 6, 10));
        await WaitForAsync(() => visual.TransformMatrix == System.Numerics.Matrix4x4.Identity);
        await VerifyTranslationAsync(0.04, 0.04);
        var diagonal = await VerifyTranslationAsync(0.18, 0.12);
        Assert(diagonal.M41 > 0 && diagonal.M42 < 0, "One copy advances both axes near a diagonal cache edge");
        await VerifyRetainedDrawAsync(chart, () => chart.Viewport = new ScatterChartViewport(3600, 4900, 6, 10));
        await WaitForAsync(() => visual.TransformMatrix == System.Numerics.Matrix4x4.Identity);
        await VerifyRetainedDrawAsync(chart, () => Assert(chart.PanBy(1.25, 1.25), "Pan over both cache edges"));
        Assert(chart.VisibleViewport is { MinimumX: 5225, MinimumY: 11 },
            "A deep pan preserves the requested view across both edges");
        await VerifyRetainedDrawAsync(chart, () => Assert(chart.PanBy(-2.5, -2.5), "Reverse across both cache edges"));
        Assert(chart.VisibleViewport is { MinimumX: 1975, MinimumY: 1 },
            "Reversing a deep pan keeps the correct coordinates");
        await VerifyRetainedDrawAsync(chart, () => ChartRendering.SetPreference(chart, ChartRenderingPreference.PreferMemory));
        Assert(surface.Margin == default, "Switching off the performance cache restores all four margins");

        await VerifyRetainedDrawAsync(chart, () =>
        {
            chart.XAxis = new ChartAxisOptions { LabelOpacity = 0.5 };
            ChartRendering.SetPreference(chart, ChartRenderingPreference.PreferPerformance);
            chart.Viewport = new ScatterChartViewport(3430.125, 4742.625, 6, 10);
        });
        await WaitForAsync(() => visual.TransformMatrix == System.Numerics.Matrix4x4.Identity);
        await VerifyTranslationAsync(0.04, 0);
        var shifted = VisibleLabels();
        var shiftedGuides = VisibleGuides();
        Assert(TickValues(TextAlignment.Center) is [3500, 3750, 4000, 4250, 4500, 4750],
            "Fractional viewport endpoints do not become X tick labels");
        Assert(chart.PanBy(-0.04, 0), "Pan back until the 4750 tick leaves the viewport");
        var aligned = VisibleLabels();
        var alignedGuides = VisibleGuides();
        Assert(shifted.Any(tick => tick.Label.Visibility == Visibility.Collapsed)
               && shiftedGuides.Length == alignedGuides.Length + 1
               && shiftedGuides.Count(guide => guide.Line.Visibility == Visibility.Collapsed) == 1,
            "Removing an X tick hides the surplus label and grid line");
        Assert(shifted.Concat(aligned).All(tick => double.IsFinite(tick.Width) && tick.Width > 0
               && tick.Opacity == (tick.Alignment == TextAlignment.Center ? 0.5 : 1)),
            "Remeasured labels have a width and use the opacity of their current axis");
        Assert(shiftedGuides.Any(guide => guide.X1 == guide.X2 && guide.Line.Y1 == guide.Line.Y2)
               && alignedGuides.All(guide => (guide.X1 == guide.X2) != (guide.Y1 == guide.Y2)),
            "A grid line reused on the other axis updates both endpoints");
        Assert(chart.PanBy(0.04, 0) && shifted.SequenceEqual(VisibleLabels()) && shiftedGuides.SequenceEqual(VisibleGuides()),
            "Restoring the extra tick reuses the same labels and grid lines in place");
        Assert(chart.PanBy(-0.04, 0) && aligned.SequenceEqual(VisibleLabels()) && alignedGuides.SequenceEqual(VisibleGuides()),
            "Unused labels and grid lines stay hidden on repeated reversals");

        var plotHost = (Grid)surface.Parent;
        var settledClip = ((RectangleGeometry)plotHost.Clip).Rect;
        Assert(chart.PanBy(0, -0.03125) && TickValues(TextAlignment.Right) is [6, 7, 8, 9],
            "A vertical pan drops the widest Y tick without printing fractional endpoints");
        await WaitForAsync(() => visual.TransformMatrix == System.Numerics.Matrix4x4.Identity);
        Assert(plotHost.Clip is RectangleGeometry finalClip && finalClip.Rect == settledClip
               && TickValues(TextAlignment.Right) is [6, 7, 8, 9],
            "Shorter Y labels do not move the plot or its markers when a pan settles");

        await VerifyRetainedDrawAsync(chart, () =>
        {
            chart.YAxis = new ChartAxisOptions(-10000, 10000);
            chart.Viewport = new ScatterChartViewport(3600, 4900, 0, 4);
        });
        await WaitForAsync(() => visual.TransformMatrix == System.Numerics.Matrix4x4.Identity);
        var narrowClip = ((RectangleGeometry)plotHost.Clip).Rect;
        await VerifyRetainedDrawAsync(chart, () => Assert(chart.PanBy(0, -1000), "Pan from one digit to four negative digits"));
        await WaitForAsync(() => visual.TransformMatrix == System.Numerics.Matrix4x4.Identity);
        Assert(((RectangleGeometry)plotHost.Clip).Rect == narrowClip
               && TickValues(TextAlignment.Right) is [-4000, -3999, -3998, -3997, -3996]
               && VisibleLabels().Where(tick => tick.Alignment == TextAlignment.Right).All(tick => Fits(tick.Label)),
            "Wider Y labels fit after a long pan without moving the plot");

        await VerifyRetainedDrawAsync(chart, () =>
        {
            chart.YAxis = new ChartAxisOptions(-2_000_000, 2_000_000);
            chart.Viewport = new ScatterChartViewport(3600, 4900, 0, 2);
        });
        await WaitForAsync(() => visual.TransformMatrix == System.Numerics.Matrix4x4.Identity);
        var exponentClip = ((RectangleGeometry)plotHost.Clip).Rect;
        await VerifyRetainedDrawAsync(chart, () => Assert(chart.PanBy(0, -617280), "Pan to a six-digit mantissa"));
        await WaitForAsync(() => visual.TransformMatrix == System.Numerics.Matrix4x4.Identity);
        Assert(((RectangleGeometry)plotHost.Clip).Rect == exponentClip
               && TickValues(TextAlignment.Right).Contains(-1_234_560)
               && VisibleLabels().Where(tick => tick.Alignment == TextAlignment.Right).All(tick => Fits(tick.Label)),
            "Rounded scientific notation at the axis limits still leaves room for longer Y labels");

        static bool Fits(TextBlock label)
        {
            var natural = new TextBlock { Text = label.Text, FontFamily = label.FontFamily, FontSize = label.FontSize };
            natural.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return natural.DesiredSize.Width <= label.Width;
        }

        double[] TickValues(TextAlignment alignment) => VisibleLabels().Where(tick => tick.Alignment == alignment)
            .Select(tick => double.Parse(tick.Text, System.Globalization.CultureInfo.CurrentCulture)).Order().ToArray();

        (TextBlock Label, string Text, double X, double Y, double Width, TextAlignment Alignment, double Opacity)[] VisibleLabels() =>
            axisPlot.Children.OfType<TextBlock>().Where(label => label.Visibility == Visibility.Visible)
                .Select(label => (label, label.Text, Canvas.GetLeft(label), Canvas.GetTop(label), label.Width,
                    label.TextAlignment, label.Opacity)).ToArray();

        (Microsoft.UI.Xaml.Shapes.Line Line, double X1, double Y1, double X2, double Y2)[] VisibleGuides() =>
            axisPlot.Children.OfType<Microsoft.UI.Xaml.Shapes.Line>().Where(line => line.Visibility == Visibility.Visible)
                .Select(line => (line, line.X1, line.Y1, line.X2, line.Y2)).ToArray();

        await VerifyRetainedDrawAsync(chart, () =>
        {
            chart.YAxis = null;
            chart.XAxis = new ChartAxisOptions(0, 5000);
            chart.Viewport = new ScatterChartViewport(3500, 4750, 6, 10);
        });
        Assert(surface.Margin.Right < 0, "An in-range viewport can use the scatter cache");
        await VerifyRetainedDrawAsync(chart, () => chart.Viewport = new ScatterChartViewport(4200, 5450, 6, 10));
        Assert(surface.Margin == default && chart.VisibleViewport is { MaximumX: 5450 },
            "A pan across the axis limit draws the entire requested window directly");
        await VerifyRetainedDrawAsync(chart, () => chart.Viewport = new ScatterChartViewport(5500, 6750, 6, 10));
        Assert(surface.Margin == default && chart.VisibleViewport is { MinimumX: 5500 },
            "An explicit viewport beyond the axis does not use a clipped marker cache");
        await VerifyRetainedDrawAsync(chart, () => chart.XAxis = null);
        Assert(surface.Margin.Right < 0, "Restoring the axis extent re-enables marker caching");

        // Jump more than 100,000 viewport spans from an empty region to the point (7000, 13).
        await VerifyJumpAsync(1000.5, 13, 1d / 64, 2);
        await VerifyJumpAsync(7000, 3, 2, 1d / 32768);

        async Task VerifyJumpAsync(double x, double y, double halfWidth, double halfHeight)
        {
            var cache = drawing.GetField("_cache", flags)!;
            ScatterChartViewport Around(double cx, double cy) =>
                new(cx - halfWidth, cx + halfWidth, cy - halfHeight, cy + halfHeight);
            bool HasMarkers() => cache.GetValue(layer) is Microsoft.Graphics.Canvas.CanvasRenderTarget target
                && target.GetPixelBytes().AsSpan().ContainsAnyExcept((byte)0);

            await VerifyRetainedDrawAsync(chart, () => chart.Viewport = Around(x, y));
            Assert(cache.GetValue(layer) is not null && !HasMarkers(), "The scatter jump starts with an empty cache");
            bool? firstDraw = null;
            void Observe(CanvasControl sender, CanvasDrawEventArgs args) => firstDraw ??= HasMarkers();
            surface.Draw += Observe;
            try
            {
                await VerifyRetainedDrawAsync(chart, () => chart.Viewport = Around(7000, 13));
                Assert(firstDraw == true, "The first draw after a distant scatter jump includes the destination marker");
            }
            finally
            {
                surface.Draw -= Observe;
            }
        }

        var cluster = Enumerable.Range(0, 32768)
            .Select(i => new ScatterChartPoint(28 + i % 64 / 8d, 28 + i / 64 % 64 / 8d)).ToArray();
        cluster[0] = new(0, 0);
        cluster[1] = new(64, 64);
        await VerifyRetainedDrawAsync(chart, () =>
        {
            ChartRendering.SetPreference(chart, ChartRenderingPreference.PreferMemory);
            chart.Data = new([new("Circles", cluster)]);
            chart.MarkerSize = 6 / chart.XamlRoot.RasterizationScale;
            chart.Viewport = new ScatterChartViewport(31.875, 32.125, 31.875, 32.125);
        });
        // The viewport contains a 3 by 3 grid. The last copy wins at its center.
        Assert(TickValues(TextAlignment.Center) is [31.9, 31.95, 32, 32.05, 32.1],
            "A narrow scatter viewport keeps regular decimal ticks");
        var copies = cluster.Length / (64 * 64);
        var centers = (List<System.Numerics.Vector2>)drawing.GetProperty("Centers", flags)!.GetValue(layer)!;
        Assert(Deferred() && centers.Count == 9 * copies, "PreferMemory projects visible markers without building hit targets");
        var layout = Field("_layout")!;
        var bounds = (Rect)layout.GetType().GetProperty("Bounds")!.GetValue(layout)!;
        var hit = type.GetMethod("HitTest", flags)!.CreateDelegate<Func<Point, int>>(presenter);
        var context = type.GetMethod("ReadContext", flags)!.CreateDelegate<Func<int, ChartDataPoint[]>>(presenter);
        var center = hit(new Point(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2));
        Assert(center == 5 * copies - 1 && context(center).Single().Index == Array.FindLastIndex(cluster, p => p is { X: 32, Y: 32 })
               && HitTargetCount() == centers.Count && Field("_projectPoints") is null,
            "First inspection filters and sorts the current view once and resolves the topmost source point");
        await VerifyRetainedDrawAsync(chart, () => chart.Viewport = new ScatterChartViewport(24, 40, 24, 40));
        Assert(Deferred(), "Changing the viewport discards projected hit targets until the next inspection");
        chart.ClearValue(ChartRendering.PreferenceProperty);
        Assert(Reserved() == 0, "A static zoomed series does not reserve a pan cache");
        var preparation = drawing.GetField("_preparation", flags)!;
        var timer = drawing.GetField("_prepareTimer", flags)!;
        chart.DragMode = ScatterChartDragMode.Zoom;
        await WaitForAsync(() => timer.GetValue(layer) is Microsoft.UI.Dispatching.DispatcherQueueTimer { IsRunning: false });
        var prepared = preparation.GetValue(layer) as Task;
        if (prepared is not null)
        {
            await prepared;
            Assert(Reserved() == 0 && maskField.GetValue(layer) is null && surface.Margin == default,
                "Preparing the first pan leaves the direct surface and GPU budget unchanged");
            ChartRendering.SetPreference(chart, ChartRenderingPreference.PreferMemory);
            Assert(preparation.GetValue(layer) is null, "Switching to PreferMemory discards prepared pixels");
            chart.ClearValue(ChartRendering.PreferenceProperty);
            await WaitForAsync(() => timer.GetValue(layer) is Microsoft.UI.Dispatching.DispatcherQueueTimer { IsRunning: false });
            if (preparation.GetValue(layer) is Task replacement)
            {
                await replacement;
            }
        }

        await VerifyRetainedDrawAsync(chart, () => Assert(chart.PanBy(0.06, 0), "Start panning the zoomed series"));
        Assert(preparation.GetValue(layer) is null, "The first pan releases its CPU preview");
        if (maskField.GetValue(layer) is not null)
        {
            var target = (Microsoft.Graphics.Canvas.CanvasRenderTarget)drawing.GetField("_cache", flags)!.GetValue(layer)!;
            var pixels = target.GetPixelBytes();
            Assert(pixels.Contains((byte)255) && pixels.Contains((byte)0),
                "The first pan paints opaque circles and keeps the background transparent");
        }

        var squares = new ScatterChartSeries("Overlapping", cluster)
        {
            Marker = new ChartMarker { Shape = ChartMarkerShape.Square, Size = 16 / chart.XamlRoot.RasterizationScale },
        };
        await VerifyRetainedDrawAsync(chart, () =>
        {
            ChartRendering.SetPreference(chart, ChartRenderingPreference.PreferPerformance);
            chart.Data = new([squares]);
            chart.Viewport = new ScatterChartViewport(10, 52, 10, 52);
        });
        await VerifyTranslationAsync(0.12, 0.12);
        await WaitForAsync(() => visual.TransformMatrix == System.Numerics.Matrix4x4.Identity);
        await VerifyRetainedDrawAsync(chart, () => chart.Viewport = new ScatterChartViewport(24, 40, 24, 40));
        await WaitForAsync(() => visual.TransformMatrix == System.Numerics.Matrix4x4.Identity);
        await VerifyRetainedDrawAsync(chart, () => Assert(chart.PanBy(0.5, 0.5), "Cross a strip of unsorted markers"));
        await VerifyRetainedDrawAsync(chart, () => Assert(chart.PanBy(-0.5, -0.5), "Refill the reverse strip"));
        await WaitForAsync(() => visual.TransformMatrix == System.Numerics.Matrix4x4.Identity);
        Assert(chart.VisibleViewport is { MinimumX: 24, MaximumX: 40, MinimumY: 24, MaximumY: 40 },
            "Reversing over unsorted strips restores both axes");
        Assert(Deferred(), "Settling a dense pan keeps inspection points deferred");
        var inspector = Field("_inspector")!;
        var pointer = centers[centers.Count / 2];
        inspector.GetType().GetMethod("InspectPointer", flags)!.Invoke(inspector, [new Point(pointer.X, pointer.Y), false]);
        Assert(HitTargetCount() > 0 && chart.PanBy(0.0625, 0) && Deferred() && chart.PanBy(-0.0625, 0) && Deferred(),
            "A stationary pointer does not rebuild dense hit targets on each pan");
        await WaitForAsync(() => HitTargetCount() > 0 && visual.TransformMatrix == System.Numerics.Matrix4x4.Identity);
        Assert(HitTargetCount() == centers.Count, "Settling refreshes the stationary pointer");
        inspector.GetType().GetMethod("Clear")!.Invoke(inspector, null);
        ChartSelection.SetMode(chart, ListViewSelectionMode.Single);
        ChartSelection.SetUnit(chart, ChartSelectionUnit.DataPoint);
        Assert(ChartSelection.TrySelectPoint(chart, 0, 6176)
               && ChartSelection.GetSelectedPoint(chart) is { Index: 6176, Context.X: 32, Context.Value: 32 },
            "Settling dense square markers preserves selection of an overlapping source point");
    }

    private static async Task VerifyLiveHistoryAsync(Grid host)
    {
        var graph = new LiveAreaGraph
        {
            Width = 480, Height = 300, HistoryDuration = TimeSpan.FromSeconds(4), TransitionDuration = TimeSpan.Zero,
        };
        graph.AddSeries("CPU", Microsoft.UI.Colors.Orange, Microsoft.UI.Colors.Orange);
        var start = DateTimeOffset.UtcNow.AddSeconds(-20);
        for (var i = 0; i < 2000; i++)
        {
            graph.AppendSample(start.AddMilliseconds(i * 10), i % 100);
        }

        var history = LiveSamples(graph);
        Assert(history.Count == 602 && HasCpuSample(graph, 99), "Wrapped history retains the left neighbor and newest sample");
        var first = history[0];
        Assert((DateTimeOffset)first.GetType().GetProperty("Timestamp")!.GetValue(first)! == start.AddMilliseconds(13980),
            "Circular history keeps chronological indices after wrapping");
        host.Children.Add(graph);
        try
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var gate = typeof(LiveAreaGraph).GetField("_strokeStyleLock", flags)!.GetValue(graph)!;
            var window = typeof(LiveAreaGraph).GetField("_window", flags)!;
            bool IsCached()
            {
                lock (gate)
                {
                    return window.GetValue(graph) is not null;
                }
            }

            await WaitForAsync(IsCached);
            ChartRendering.SetPreference(graph, ChartRenderingPreference.PreferMemory);
            await WaitForAsync(() => !IsCached());
            Assert(HasCpuSample(graph, 99), "Releasing live geometry preserves the sample history");
            graph.Clear();
            Assert(history.Count == 0, "Clearing a wrapped history removes all samples");
        }
        finally
        {
            host.Children.Remove(graph);
        }
    }

    private static async Task VerifyGridCacheAsync(Grid host)
    {
        if (new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast)
        {
            return;
        }

        var cells = new double?[80, 80];
        cells[0, 0] = 50;
        cells[1, 0] = 0;
        cells[2, 0] = 100;
        var chart = new HeatmapChart
        {
            Data = new HeatmapChartData(cells), Width = 480, Height = 480, CellCornerRadius = 0, CellSpacing = 2,
        };
        host.Children.Add(chart);
        try
        {
            await WaitForAsync(() => Descendants(chart).OfType<CanvasControl>().Any());
            var surface = Descendants(chart).OfType<CanvasControl>().Single();
            await WaitForDrawAsync(surface);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var presenter = typeof(HeatmapChart).GetField("_presenter", flags)!.GetValue(chart)!;
            var field = presenter.GetType().GetField("_grid", flags)!;
            await VerifyRetainedDrawAsync(chart, () => chart.Data = chart.Data!.WithCell(0, 0, new HeatmapChartCell(75)));
            var target = (Microsoft.Graphics.Canvas.CanvasRenderTarget)field.GetValue(presenter)!;
            var pixel = (int)(target.Dpi / 96);
            Assert(target.GetPixelColors(pixel, pixel, 1, 1)[0].A > 0, "Dense heatmap caches the filled cell");
            await VerifyRetainedDrawAsync(chart, () => chart.Data = chart.Data!.WithCell(0, 0, null));
            Assert(ReferenceEquals(field.GetValue(presenter), target) && target.GetPixelColors(pixel, pixel, 1, 1)[0].A == 0,
                "Clearing one heatmap cell removes the old pixels on the same target");

            var plot = Descendants(chart).OfType<Canvas>().Single(item => item.Name == "PART_Plot");
            plot.UseLayoutRounding = false;
            var displayDpi = surface.Dpi;
            foreach (var scale in new[] { 1.25, 1.5, 1.75 })
            {
                // At each scale the float DIP size converts back to just over 554 pixels.
                plot.Width = plot.Height = 554 / scale;
                surface.DpiScale = (float)(96 * scale / displayDpi);
                chart.UpdateLayout();
                await WaitForDrawAsync(surface);
                await VerifyRetainedDrawAsync(chart, () => chart.Data = chart.Data!.WithCell(0, 0, new HeatmapChartCell(75)));
                target = (Microsoft.Graphics.Canvas.CanvasRenderTarget)field.GetValue(presenter)!;
                Assert(Math.Abs(target.Dpi - 96 * scale) < 0.01 && target.SizeInPixels is { Width: 554, Height: 554 },
                    $"Heatmap creates a 554 x 554 grid at {scale:P0}");
                Assert(target.GetPixelColors(1, 1, 1, 1)[0].A > 0, $"Heatmap fills the changed cell at {scale:P0}");
                await VerifyRetainedDrawAsync(chart, () => chart.Data = chart.Data!.WithCell(0, 0, null));
                Assert(ReferenceEquals(field.GetValue(presenter), target), $"Heatmap reuses the grid at {scale:P0}");
                Assert(target.GetPixelColors(1, 1, 1, 1)[0].A == 0, $"Heatmap clears the changed cell at {scale:P0}");
            }

            await VerifyRetainedDrawAsync(chart, () => ChartRendering.SetPreference(chart, ChartRenderingPreference.PreferPerformance));
            Assert(ReferenceEquals(field.GetValue(presenter), target), "PreferPerformance reuses the unchanged heatmap grid");
            await VerifyRetainedDrawAsync(chart, () => ChartRendering.SetPreference(chart, ChartRenderingPreference.PreferMemory));
            Assert(field.GetValue(presenter) is null, "PreferMemory releases the heatmap image");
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
        await VerifyGridCacheAsync(host);
        await VerifyLiveHistoryAsync(host);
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
