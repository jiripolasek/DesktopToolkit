// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Diagnostics;
using JPSoftworks.DesktopToolkit.Charts;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.System;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Examples;

public sealed partial class ChartPerformanceExample : Page
{
    private static readonly int[] PointCounts = [10_000, 100_000, 500_000, 1_000_000];
    private static readonly int[] SectorCounts = [100, 1_000, 5_000, 10_000];

    private CancellationTokenSource? _pending;
    private ChartBase? _chart;
    private Pointer? _pan;
    private Point _lastPosition;
    private Rect _panBounds;
    private int _seed = 42;
    private long _start;
    private double _last;
    private double _longest;
    private int _updates;

    public ChartPerformanceExample()
    {
        this.InitializeComponent();
        this.ChartKind.SelectionChanged += (_, _) => this.ChooseDataset();
        this.Preference.SelectionChanged += (_, _) =>
        {
            this.Stop();
            if (this._chart is { } chart)
            {
                ChartRendering.SetPreference(chart, this.Mode);
                this.ResetMetrics();
            }
        };
    }

    private ChartRenderingPreference Mode => this.Preference.SelectedIndex switch
    {
        1 => ChartRenderingPreference.PreferPerformance,
        2 => ChartRenderingPreference.PreferMemory,
        _ => ChartRenderingPreference.Auto,
    };

    private void OnLoaded(object sender, RoutedEventArgs args) => this.ChooseDataset();

    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        this.EndPan();
        this.Stop();
        this._pending?.Cancel();
        this.DatasetSize.SelectionChanged -= this.OnDatasetChanged;
        this.Plot.Children.Clear();
        this._chart = null;
    }

    private void ChooseDataset()
    {
        var kind = this.ChartKind.SelectedIndex;
        var counts = kind == 2 ? SectorCounts : PointCounts;
        this.DatasetSize.SelectionChanged -= this.OnDatasetChanged;
        this.DatasetSize.ItemsSource = counts.Select(count => kind switch
        {
            1 => $"4 x {count / 4:N0} points",
            2 => $"{count:N0} sectors",
            _ => $"{count:N0} points",
        }).ToArray();
        this.DatasetSize.SelectedIndex = kind == 2 ? 3 : 1;
        this.DatasetSize.SelectionChanged += this.OnDatasetChanged;
        this.LoadData();
    }

    private void OnDatasetChanged(object sender, SelectionChangedEventArgs args) => this.LoadData();

    private void OnRefresh(object sender, RoutedEventArgs args)
    {
        this._seed++;
        this.LoadData();
    }

    private async void LoadData()
    {
        this.EndPan();
        this.Stop();
        this._pending?.Cancel();
        using var request = new CancellationTokenSource();
        this._pending = request;
        var kind = this.ChartKind.SelectedIndex;
        var count = (kind == 2 ? SectorCounts : PointCounts)[this.DatasetSize.SelectedIndex];
        var seed = this._seed;
        this.BusyRing.IsActive = true;
        this.Fit.IsEnabled = this.Run.IsEnabled = this.Refresh.IsEnabled = false;
        this.Status.Text = "Preparing data...";
        try
        {
            var start = Stopwatch.GetTimestamp();
            var data = await Task.Run(() => Generate(kind, count, seed, request.Token), request.Token);
            request.Token.ThrowIfCancellationRequested();
            this.BuildTime.Text = Milliseconds(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            start = Stopwatch.GetTimestamp();
            this.Apply(data);
            this.Plot.UpdateLayout();
            this.ApplyTime.Text = Milliseconds(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            this.Fit.Content = kind == 2 ? "Reset angle" : "Fit chart";
            this.ResetMetrics();
            this.Fit.IsEnabled = this.Run.IsEnabled = true;
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested)
        {
        }
        finally
        {
            if (this._pending == request)
            {
                this._pending = null;
                this.BusyRing.IsActive = false;
                this.Refresh.IsEnabled = true;
            }
        }
    }

    private static object Generate(int kind, int count, int seed, CancellationToken token)
    {
        var random = new Random(seed);
        if (kind == 2)
        {
            var leaves = new HierarchyChartNode[count];
            for (var i = 0; i < count; i++)
            {
                token.ThrowIfCancellationRequested();
                leaves[i] = new HierarchyChartNode($"file{i}", $"File {i + 1}", random.Next(1, 21));
            }

            return new HierarchyChartData(new HierarchyChartNode("root", "Files", leaves));
        }

        if (kind == 1)
        {
            var series = new LineChartSeries[4];
            for (var channel = 0; channel < series.Length; channel++)
            {
                var values = new LineChartPoint[count / series.Length];
                for (var i = 0; i < values.Length; i++)
                {
                    token.ThrowIfCancellationRequested();
                    var x = 1000d * i / (values.Length - 1);
                    var wave = 6 * Math.Sin(x / 23 + channel) + 2 * Math.Sin(x / 5 + channel * 7);
                    values[i] = new LineChartPoint(x, 11 + 25 * channel + wave + random.NextDouble() * 3);
                }

                series[channel] = new LineChartSeries($"Channel {channel + 1}", values);
            }

            return new LineChartData(series);
        }

        var points = new ScatterChartPoint[count];
        for (var i = 0; i < count; i++)
        {
            token.ThrowIfCancellationRequested();
            var x = random.NextDouble() * 1000;
            var lane = i % 3;
            var center = 50 + 7 * Math.Sin(x / 40 + lane * 2) + 2 * Math.Sin(x / 13 + lane);
            var noise = random.NextDouble() + random.NextDouble() + random.NextDouble() - 1.5;
            points[i] = new ScatterChartPoint(x, center + noise * (i % 5 == 0 ? 24 : 1.8));
        }

        return new ScatterChartData([new("Samples", points)]);
    }

    private void Apply(object data)
    {
        ChartBase chart;
        if (data is ScatterChartData scatter)
        {
            var plot = this._chart as ScatterChart ?? new ScatterChart
            {
                ShowLegend = false, MarkerSize = 3, DragMode = ScatterChartDragMode.Zoom, IsInspectionEnabled = false,
                XAxis = new ChartAxisOptions(0, 1000), YAxis = new ChartAxisOptions(0, 100),
                Viewport = new ScatterChartViewport(375, 625, 37.5, 62.5),
            };
            plot.Data = scatter;
            chart = plot;
            AutomationProperties.SetName(chart, "Signal samples");
        }
        else if (data is LineChartData lines)
        {
            var plot = this._chart as LineChart ?? new LineChart
            {
                IsInspectionEnabled = false,
                XAxis = new ChartAxisOptions(0, 1000), YAxis = new ChartAxisOptions(0, 100),
                Viewport = new LineChartViewport(375, 625),
            };
            plot.Data = lines;
            chart = plot;
            AutomationProperties.SetName(chart, "Four signal channels");
        }
        else
        {
            var tree = (HierarchyChartData)data;
            var plot = this._chart as SunburstChart ?? new SunburstChart();
            var count = tree.Root.Children.Count;
            if (plot.Data?.Root.Children.Count != count)
            {
                // Use a single hue for neighboring files so small slices stay distinguishable as groups.
                Color[] Bands(IReadOnlyList<Color> colors) =>
                    Enumerable.Range(0, count).Select(i => colors[i * 24 / count % colors.Count]).ToArray();
                var palette = ChartPalette.Vivid;
                ChartPalette.SetColors(plot, new ChartColorSet(Bands(palette.LightColors), Bands(palette.DarkColors)));
            }

            plot.Data = tree;
            chart = plot;
            AutomationProperties.SetName(chart, "File sizes");
        }

        if (chart != this._chart)
        {
            if (chart is CartesianChartBase cartesian)
            {
                cartesian.Style = (Style)this.Resources["PerformanceAxes"];
            }

            ChartRendering.SetPreference(chart, this.Mode);
            this.Plot.Children.Clear();
            this.Plot.Children.Add(chart);
            this._chart = chart;
            this.NavigationHint.Visibility = chart is SunburstChart ? Visibility.Collapsed : Visibility.Visible;
            this.NavigationHint.Text = chart is ScatterChart
                ? "Drag to pan, scroll to zoom, or Shift+drag to zoom to a rectangle."
                : "Drag to pan horizontally or scroll to zoom.";
        }
    }

    private bool TryGetPlot(Canvas canvas, Point position, out Rect bounds)
    {
        bounds = default;
        if (this._pending is not null || this._chart is not (ScatterChart or LineChart)
            || canvas.Name != "PART_Plot")
        {
            return false;
        }

        // Use the axis spans so tick labels and the legend do not shift the zoom anchor.
        var guides = canvas.Children.OfType<Line>().Where(line => line.Visibility == Visibility.Visible);
        var x = guides.FirstOrDefault(line => line.X2 > line.X1 && line.Y1 == line.Y2);
        var y = guides.FirstOrDefault(line => line.Y2 > line.Y1 && line.X1 == line.X2);
        if (x is null || y is null)
        {
            return false;
        }

        bounds = canvas.TransformToVisual(this.Plot).TransformBounds(new Rect(x.X1, y.Y1, x.X2 - x.X1, y.Y2 - y.Y1));
        return bounds.Contains(position);
    }

    private void OnWheel(object sender, PointerRoutedEventArgs args)
    {
        var point = args.GetCurrentPoint(this.Plot);
        if (this._pan is not null || point.Properties.IsHorizontalMouseWheel || args.OriginalSource is not Canvas canvas
            || !this.TryGetPlot(canvas, point.Position, out var bounds))
        {
            return;
        }

        this.Stop();
        var factor = Math.Pow(1.35, Math.Clamp(point.Properties.MouseWheelDelta / 120d, -16, 16));
        var x = Math.Clamp((point.Position.X - bounds.Left) / bounds.Width, 0, 1);
        if (this._chart is ScatterChart scatter)
        {
            args.Handled = scatter.ZoomBy(factor, x, Math.Clamp((bounds.Bottom - point.Position.Y) / bounds.Height, 0, 1));
        }
        else if (this._chart is LineChart line)
        {
            args.Handled = line.ZoomBy(factor, x);
        }
    }

    private void OnPanPressed(object sender, PointerRoutedEventArgs args)
    {
        var point = args.GetCurrentPoint(this.Plot);
        if (args.Pointer.PointerDeviceType != PointerDeviceType.Mouse || this._pan is not null
            || (!point.Properties.IsLeftButtonPressed && !point.Properties.IsMiddleButtonPressed)
            || args.OriginalSource is not Canvas canvas || !this.TryGetPlot(canvas, point.Position, out var bounds))
        {
            return;
        }

        this.Stop();
        if (this._chart is ScatterChart && point.Properties.IsLeftButtonPressed)
        {
            if ((args.KeyModifiers & VirtualKeyModifiers.Shift) != 0)
            {
                return;
            }

            // Leave Shift+drag to the scatter chart's rectangle zoom.
            canvas.ReleasePointerCapture(args.Pointer);
        }

        if (this.Plot.CapturePointer(args.Pointer))
        {
            this._pan = args.Pointer;
            this._lastPosition = point.Position;
            this._panBounds = bounds;
            args.Handled = true;
        }
    }

    private void OnPanMoved(object sender, PointerRoutedEventArgs args)
    {
        if (this._pan?.PointerId != args.Pointer.PointerId)
        {
            return;
        }

        var position = args.GetCurrentPoint(this.Plot).Position;
        var x = (this._lastPosition.X - position.X) / this._panBounds.Width;
        if (this._chart is ScatterChart scatter)
        {
            scatter.PanBy(x, (position.Y - this._lastPosition.Y) / this._panBounds.Height);
        }
        else if (this._chart is LineChart line)
        {
            line.PanBy(x);
        }

        this._lastPosition = position;
        args.Handled = true;
    }

    private void OnPanReleased(object sender, PointerRoutedEventArgs args)
    {
        // A fast drag can end before the last move is delivered.
        this.OnPanMoved(sender, args);
        this.OnPanEnded(sender, args);
    }

    private void OnPanEnded(object sender, PointerRoutedEventArgs args)
    {
        if (this._pan?.PointerId == args.Pointer.PointerId)
        {
            this.EndPan();
        }
    }

    private void EndPan()
    {
        if (this._pan is { } pointer)
        {
            this._pan = null;
            this.Plot.ReleasePointerCapture(pointer);
        }
    }

    private void OnFit(object sender, RoutedEventArgs args)
    {
        this.Stop();
        switch (this._chart)
        {
            case ScatterChart scatter: scatter.ResetViewport(); break;
            case LineChart line: line.ResetViewport(); break;
            case SunburstChart sun: sun.StartAngle = -90; break;
        }

        this.ResetMetrics();
    }

    private void ResetMetrics()
    {
        this.Rate.Text = this.Gap.Text = "-";
        this.Run.Content = this._chart is SunburstChart ? "Run rotation" : "Run pan at 4x";
        this.Status.Text = "Run an 8-second test to measure UI updates and the longest interval between them. "
            + "Apply + layout excludes drawing and display time.";
    }

    private void OnRun(object sender, RoutedEventArgs args)
    {
        if (this._start != 0)
        {
            this.Stop();
            return;
        }

        this.ResetMetrics();
        this._last = this._longest = 0;
        this._updates = 0;
        this.Run.Content = "Stop";
        this.Status.Text = "Testing for 8 seconds. UI updates count changes requested during rendering.";
        this._start = Stopwatch.GetTimestamp();
        CompositionTarget.Rendering += this.OnFrame;
    }

    private void OnFrame(object? sender, object args)
    {
        var elapsed = Stopwatch.GetElapsedTime(this._start).TotalSeconds;
        var progress = Math.Min(1, elapsed / 8);
        var left = 375 * (1 + Math.Sin(progress * Math.Tau));
        switch (this._chart)
        {
            case ScatterChart scatter:
                scatter.Viewport = new ScatterChartViewport(left, left + 250, 37.5, 62.5);
                break;
            case LineChart line:
                line.Viewport = new LineChartViewport(left, left + 250);
                break;
            case SunburstChart sun:
                sun.StartAngle = -90 + 360 * progress;
                break;
        }

        this._updates++;
        this._longest = Math.Max(this._longest, elapsed - this._last);
        if ((int)(4 * elapsed) != (int)(4 * this._last) || progress == 1)
        {
            this.Rate.Text = $"{this._updates / elapsed:N1}";
            this.Gap.Text = Milliseconds(this._longest * 1000);
        }

        this._last = elapsed;
        if (progress == 1)
        {
            this.Stop();
        }
    }

    private void Stop()
    {
        if (this._start != 0)
        {
            CompositionTarget.Rendering -= this.OnFrame;
            this._start = 0;
            this.Run.Content = this._chart is SunburstChart ? "Run rotation" : "Run pan at 4x";
            this.Status.Text = $"{this._updates:N0} UI updates requested in {this._last:N1} seconds. "
                + "The display can present fewer frames.";
        }
    }

    private static string Milliseconds(double value) => $"{value:N1} ms";

    private void OnSizeChanged(object sender, SizeChangedEventArgs args)
    {
        var narrow = args.NewSize.Width < 580;
        Grid.SetRow(this.Preference, narrow ? 1 : 0);
        Grid.SetColumn(this.Preference, narrow ? 0 : 2);
        Grid.SetColumnSpan(this.Preference, narrow ? 2 : 1);
        Grid.SetRow(this.Refresh, narrow ? 1 : 0);
        Grid.SetColumn(this.Refresh, narrow ? 0 : 3);
        Grid.SetColumnSpan(this.Refresh, narrow ? 2 : 1);
        Grid.SetRow(this.RatePanel, narrow ? 1 : 0);
        Grid.SetColumn(this.RatePanel, narrow ? 0 : 2);
        Grid.SetRow(this.GapPanel, narrow ? 1 : 0);
        Grid.SetColumn(this.GapPanel, narrow ? 1 : 3);
        var width = narrow ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        this.Filters.ColumnDefinitions[2].Width = width;
        this.Metrics.ColumnDefinitions[2].Width = this.Metrics.ColumnDefinitions[3].Width = width;
    }
}
