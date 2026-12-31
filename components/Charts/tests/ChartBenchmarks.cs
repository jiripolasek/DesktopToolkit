// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Diagnostics;
using System.IO;
using System.Text.Json;
using JPSoftworks.DesktopToolkit.Charts;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Diagnostics;

internal static class ChartBenchmarks
{
    internal static async Task RunAsync(Window window, string report, bool full)
    {
        try
        {
            var root = new Grid { RequestedTheme = ElementTheme.Light };
            window.Content = root;
            var results = new List<object>();
            await FramesAsync();
            foreach (var size in full ? new[] { 1000, 10000, 100000 } : new[] { 1000, 10000 })
            {
                var scatter = new ScatterChart();
                await MeasureAsync("Scatter", size, scatter, value => scatter.Data = value, i => new ScatterChartData(
                    [new("Samples", Points(size, j => new ScatterChartPoint(j, Math.Sin(j * 7.3 + i))))]));
                await MeasureAsync("Scatter viewport", size, scatter,
                    value => scatter.Viewport = value, i => new ScatterChartViewport(i, size * 0.8 + i, -1, 1));
                await LinesAsync(size, 1);
            }

            if (full)
            {
                await LinesAsync(1000000, 1);
                await LinesAsync(100000, 4);
                await LinesAsync(10000, 10);

                var heat = new HeatmapChart();
                var cells = new double?[100, 160];
                for (var y = 0; y < 100; y++)
                {
                    for (var x = 0; x < 160; x++)
                    {
                        cells[y, x] = (x + y) % 100;
                    }
                }

                var map = new HeatmapChartData(cells);
                await MeasureAsync("Heatmap cell", cells.Length, heat, value => heat.Data = value,
                    i => map = map.WithCell(30, 50 + i, new HeatmapChartCell(i)));

                var ring = new DoughnutGraph { TransitionDuration = TimeSpan.Zero, ShowLegend = false };
                for (var i = 0; i < 128; i++)
                {
                    ring.AddSeries($"S{i}", i % 2 == 0 ? Microsoft.UI.Colors.SteelBlue : Microsoft.UI.Colors.Orange);
                }

                await MeasureAsync("Doughnut", 128, ring, ring.SetValues, i => Points(128, j => 1d + (j + i) % 8));

                var history = new LiveAreaGraph { TransitionDuration = TimeSpan.Zero, HistoryDuration = TimeSpan.FromSeconds(60) };
                history.AddSeries("Samples", Microsoft.UI.Colors.SteelBlue, Microsoft.UI.Colors.LightBlue);
                var time = DateTimeOffset.UtcNow.AddSeconds(-68);
                for (var i = 0; i < 12800; i++)
                {
                    history.AppendSample(time, i % 100);
                    time = time.AddMilliseconds(5);
                }

                await MeasureAsync("Live append x100", 12000, history, offset =>
                {
                    for (var i = 0; i < 100; i++)
                    {
                        history.AppendSample(time, (offset + i) % 100);
                        time = time.AddMilliseconds(5);
                    }
                }, i => i);
            }

            foreach (var size in full ? new[] { 100, 1000, 10000 } : new[] { 100, 1000 })
            {
                var tree = new TreemapChart();
                var icicle = new IcicleChart();
                var sun = new SunburstChart();
                HierarchyChartData Data(int i) => new(new HierarchyChartNode("root", "Root",
                    Points(size, j => new HierarchyChartNode($"k{j}", $"Tile {j}", 1 + (j + i) % 4))));
                await MeasureAsync("Treemap", size, tree, value => tree.Data = value, Data);
                await MeasureAsync("Icicle", size, icicle, value => icicle.Data = value, Data);
                await MeasureAsync("Sunburst", size, sun, value => sun.Data = value, Data);
            }

            foreach (var size in new[] { 32, 128 })
            {
                var sankey = new SankeyChart();
                var bars = new BarChart();
                await MeasureAsync("Sankey", size, sankey, value => sankey.Data = value, i => new SankeyChartData(
                    [new("a", "Source"), .. Points(size, j => new SankeyChartNode($"b{j}", $"Target {j}"))],
                    Points(size, j => new SankeyChartLink("a", $"b{j}", 1 + (i + j) % 3))));
                await MeasureAsync("Bar", size, bars, value => bars.Data = value, i => new BarChartData(
                    Points(size, j => $"C{j}"), [new("Bars", Points<double?>(size, j => 1 + (i + j) % 10))]));
            }

            if (full)
            {
                var dashboard = new Canvas();
                var charts = Points(50, index =>
                {
                    var chart = new LineChart { Width = 160, Height = 84, ShowLegend = false };
                    Canvas.SetLeft(chart, index % 5 * chart.Width);
                    Canvas.SetTop(chart, index / 5 * chart.Height);
                    dashboard.Children.Add(chart);
                    return chart;
                });
                await MeasureAsync("Dashboard", charts.Length, dashboard, value =>
                {
                    foreach (var chart in charts)
                    {
                        chart.Data = value;
                    }
                }, i => new LineChartData([new("Trend", Points(64, j => new LineChartPoint(j, Math.Sin(j + i))))]));
            }

            Environment.Exit(0);

            async Task LinesAsync(int size, int count)
            {
                var line = new LineChart();
                await MeasureAsync($"Line x{count}", size, line, value => line.Data = value, i => new LineChartData(
                    Points(count, s => new LineChartSeries($"Series {s}",
                        Points(size, j => new LineChartPoint(j, Math.Sin(j * 0.04 + s + i)))))));
                await MeasureAsync($"Line viewport x{count}", size, line,
                    value => line.Viewport = value, i => new LineChartViewport(i, size * 0.8 + i));
            }

            async Task MeasureAsync<T>(string name, int size, FrameworkElement chart, Action<T> update, Func<int, T> prepare)
            {
                chart.Width = 800;
                chart.Height = chart is Canvas ? 840 : 420;
                root.Children.Add(chart);
                await FramesAsync();
                var samples = new List<object>();
                for (var i = 0; i < 7; i++)
                {
                    var input = prepare(i);
                    var bytes = GC.GetAllocatedBytesForCurrentThread();
                    var start = Stopwatch.GetTimestamp();
                    update(input);
                    chart.UpdateLayout();
                    var elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                    var allocated = GC.GetAllocatedBytesForCurrentThread() - bytes;
                    await FramesAsync();
                    var totalBytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
                    var frame = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                    if (i != 1)
                    {
                        samples.Add(new { Initial = i == 0, UpdateMs = elapsed, UiBytes = allocated, TwoFramesMs = frame, TwoFramesUiBytes = totalBytes });
                    }
                }

                using var process = Process.GetCurrentProcess();
                results.Add(new
                {
                    Name = name, Size = size, Elements = Count(chart), Scale = chart.XamlRoot.RasterizationScale,
                    PrivateBytes = process.PrivateMemorySize64, Samples = samples,
                });
                File.WriteAllText(report, JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));
                root.Children.Clear();
                await FramesAsync();
            }
        }
        catch (Exception error)
        {
            File.WriteAllText(report, error.ToString());
            Environment.Exit(1);
        }
    }

    private static T[] Points<T>(int size, Func<int, T> create) => Enumerable.Range(0, size).Select(create).ToArray();

    private static int Count(DependencyObject root)
    {
        var count = 1;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            count += Count(VisualTreeHelper.GetChild(root, i));
        }

        return count;
    }

    private static async Task FramesAsync()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var frames = 0;
        CompositionTarget.Rendering += OnRendering;
        try
        {
            await completion.Task.WaitAsync(TimeSpan.FromSeconds(30));
        }
        finally
        {
            CompositionTarget.Rendering -= OnRendering;
        }

        void OnRendering(object? sender, object args)
        {
            if (++frames == 2)
            {
                completion.TrySetResult();
            }
        }
    }
}
