// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;
using JPSoftworks.DesktopToolkit.Charts;
using JPSoftworks.DesktopToolkit.Controls.Demo.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;
using VisionMode = JPSoftworks.DesktopToolkit.Controls.Demo.Pages.PaletteDiagnostics.Vision;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Pages;

public sealed partial class ChartPalettesPage
{
    private enum View
    {
        Charts,
        Presets,
        Compare,
        Scales,
        Keys,
    }

    private static readonly int[] Heights = [85, 58, 74, 96, 43, 76, 51, 89, 67, 84, 54, 71, 94, 50, 82, 69, 55, 92, 68, 88, 49, 71, 57, 90];

    private bool _updatingExplorer;
    private bool _narrowPreview;
    private View CurrentView => (View)this.PaletteView.SelectedIndex;
    private ElementTheme PreviewTheme => this.SampleLayout.PreviewArea.ActualTheme;
    private VisionMode Simulation => (VisionMode)this.Vision.SelectedIndex;
    private ChartPaletteCycleMode CycleMode => this.RepeatColors.IsChecked == true ? ChartPaletteCycleMode.Repeat : ChartPaletteCycleMode.Adaptive;

    private void InitializeExplorer()
    {
        this.PaletteView.ItemsSource = ChartSampleOptions.Names(
            "PaletteCharts", "PalettePresets", "PaletteCompare", "PaletteNumeric", "PaletteKeys");
        this.Vision.ItemsSource = ChartSampleOptions.Names(
            "PaletteOriginal", "PaletteDeuteranopia", "PaletteProtanopia", "PaletteTritanopia", "PaletteGray");
        this.ScalePreset.ItemsSource = ChartSampleOptions.Names("PaletteTide", "PaletteBalance", "PaletteActivity");
        this.Interpolation.ItemsSource = ChartSampleOptions.Names("PaletteLinear", "PaletteStepped", "PaletteNearest");
        this.Snapshot.ItemsSource = ChartSampleOptions.Names("PaletteOrder", "PaletteSorted", "PaletteReplace", "PaletteReturn");
        this.PaletteView.SelectedIndex = this.Interpolation.SelectedIndex = this.Vision.SelectedIndex = 0;
        this.Snapshot.SelectedIndex = this.ScalePreset.SelectedIndex = 1;
        this.PaletteView.SelectionChanged += (_, _) => this.SelectView();
        this.ScalePreset.SelectionChanged += (_, _) =>
        {
            this.Interpolation.SelectedIndex = this.ScalePreset.SelectedIndex == 2 ? (int)ChartColorInterpolationMode.Stepped : 0;
            this.UpdateExplorer();
        };
        foreach (var picker in new[] { this.Interpolation, this.Vision, this.Snapshot, this.InspectSeries })
        {
            picker.SelectionChanged += (_, _) => this.UpdateExplorer();
        }

        this.SeriesCount.ValueChanged += (_, _) => this.UpdateExplorer();
        this.Midpoint.ValueChanged += (_, _) => this.UpdateExplorer();
        this.RepeatColors.RegisterPropertyChangedCallback(ToggleButton.IsCheckedProperty, (_, _) =>
        {
            foreach (var (chart, _) in this._first.Concat(this._second))
            {
                ChartPalette.SetCycleMode(chart, this.CycleMode);
            }

            this.UpdateExplorer();
        });
        this.ShowSymbols.RegisterPropertyChangedCallback(ToggleButton.IsCheckedProperty, (_, _) => this.UpdateExplorer());
        this.ByKey.RegisterPropertyChangedCallback(ToggleButton.IsCheckedProperty, (_, _) => this.UpdateExplorer());
        this.Explorer.SizeChanged += (_, args) =>
        {
            var narrow = args.NewSize.Width < 540;
            if (narrow != this._narrowPreview)
            {
                this._narrowPreview = narrow;
                this.UpdateExplorer();
            }
        };
        this.SelectView();
    }

    private void SelectView()
    {
        var view = this.CurrentView;
        this.ChartActions.Visibility = this.ChartDetails.Visibility = this.Examples.Visibility = Show(view == View.Charts);
        this.Explorer.Visibility = Show(view != View.Charts);
        this.PalettePickers.Visibility = Show(view is View.Charts or View.Compare or View.Keys);
        this.SecondPicker.Visibility = Show(view != View.Keys);
        this.RepeatColors.Visibility = Show(view is View.Charts or View.Compare or View.Keys);
        this.CompareOptions.Visibility = Show(view == View.Compare);
        this.ScaleOptions.Visibility = Show(view == View.Scales);
        this.KeyOptions.Visibility = Show(view == View.Keys);
        this.ExplorerCode.Visibility = Show(view != View.Presets);
        if (view == View.Charts)
        {
            this.PaletteResults.Children.Clear();
            this.SampleLayout.PageHeader.SetExampleList(
                this.SampleLayout.Scroll, this._first.Select(item => item.Title).ToArray(), index => this.Examples.Children[index]);
        }
        else
        {
            this.SampleLayout.PageHeader.ClearExamples();
        }

        this.SampleLayout.Scroll.ChangeView(null, 0, null, true);
        this.UpdateExplorer();
    }

    private void UpdateExplorer()
    {
        if (this._syncing || this._updatingExplorer || this.PaletteView.SelectedIndex <= 0)
        {
            return;
        }

        this._updatingExplorer = true;
        try
        {
            if (this.CurrentView != View.Keys || this._requests.Parent is null)
            {
                this.PaletteResults.Children.Clear();
            }

            switch (this.CurrentView)
            {
                case View.Presets:
                    this.ShowPresets();
                    break;
                case View.Compare:
                    this.ComparePalettes();
                    break;
                case View.Scales:
                    this.ShowScales();
                    break;
                case View.Keys:
                    this.ShowKeys();
                    break;
            }
        }
        finally
        {
            this._updatingExplorer = false;
        }
    }

    private static Visibility Show(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

    private static TextBlock Caption(string text, bool heading = false)
    {
        return new TextBlock
        {
            Text = text,
            TextWrapping = TextWrapping.Wrap,
            Style = (Style)Application.Current.Resources[heading ? "BodyStrongTextBlockStyle" : "CaptionTextBlockStyle"],
        };
    }

    private static string Hex(Color color)
    {
        return color.A == 255 ? $"#{color.R:X2}{color.G:X2}{color.B:X2}" : $"#{color.A:X2}{color.R:X2}{color.G:X2}{color.B:X2}";
    }

    private static string Describe(PaletteDiagnostics.Sample sample)
    {
        return sample.Start == sample.End ? Hex(sample.Start) : $"{Hex(sample.Start)} - {Hex(sample.End)}";
    }

    private void ShowPresets()
    {
        foreach (var (name, colors) in ChartSampleOptions.Palettes)
        {
            if (name is nameof(ChartPalette.CreateFromAccent) or nameof(ChartPalette.CreateGradientFromAccent))
            {
                continue;
            }

            var palette = colors ?? ChartPalette.Default;
            var grid = new Grid { ColumnSpacing = 4 };
            for (var index = 0; index < palette.Count; index++)
            {
                var sample = PaletteDiagnostics.Read(palette, index, this.PreviewTheme);
                var tile = new Border { Height = 28, Background = sample.Brush(this.Simulation), CornerRadius = new(3) };
                ToolTipService.SetToolTip(tile, Describe(sample));
                grid.ColumnDefinitions.Add(new());
                Grid.SetColumn(tile, index);
                grid.Children.Add(tile);
            }

            var title = $"{name} ({palette.Count})";
            var row = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Content = new StackPanel { Spacing = 6, Children = { Caption(title, true), grid } },
            };
            AutomationProperties.SetName(row, title);
            row.Click += (_, _) =>
            {
                var scale = name switch
                {
                    nameof(ChartPalette.Tide) => 0,
                    nameof(ChartPalette.Balance) => 1,
                    nameof(ChartPalette.ActivityGreen) => 2,
                    _ => -1,
                };
                if (scale >= 0)
                {
                    this.ScalePreset.SelectedIndex = scale;
                    this.PaletteView.SelectedIndex = (int)View.Scales;
                    this.ScalePreset.Focus(FocusState.Programmatic);
                }
                else
                {
                    this.FirstPalette.SelectedIndex = Array.FindIndex(ChartSampleOptions.Palettes, item => item.Name == name);
                    this.PaletteView.SelectedIndex = (int)View.Compare;
                    this.FirstPalette.Focus(FocusState.Programmatic);
                }
            };
            this.PaletteResults.Children.Add(row);
        }

        this.PaletteStatus.Text = ChartStrings.Get("PalettePresetsHint");
    }

    private void ComparePalettes()
    {
        var count = (int)this.SeriesCount.Value;
        this.SeriesCount.Header = ChartStrings.Format("PaletteSeriesCount", count.ToString(CultureInfo.CurrentCulture));
        if (this.InspectSeries.Items.Count != count + 1)
        {
            var selected = Math.Clamp(this.InspectSeries.SelectedIndex, 0, count);
            this.InspectSeries.ItemsSource = new[] { ChartStrings.Get("PaletteAll") }
                .Concat(Enumerable.Range(1, count).Select(i => $"S{i}")).ToArray();
            this.InspectSeries.SelectedIndex = selected;
        }

        var first = this.DrawSamples((string)this.FirstPalette.SelectedItem, ChartPalette.GetColors(this._first[0].Chart)!);
        var second = this.DrawSamples((string)this.SecondPalette.SelectedItem, ChartPalette.GetColors(this._second[0].Chart)!);
        this.PaletteStatus.Text = $"{first}\n{second}\n" + ChartStrings.Format("PaletteMethod", Hex(PaletteDiagnostics.Surface(this.PreviewTheme)));
        this.ExplorerCode.Text = this.GetPaletteCode();
    }

    private string DrawSamples(string name, ChartColorSet colors)
    {
        var count = (int)this.SeriesCount.Value;
        var samples = Enumerable.Range(0, count).Select(i =>
            PaletteDiagnostics.Read(colors, this.CycleMode == ChartPaletteCycleMode.Repeat ? i % colors.Count : i, this.PreviewTheme)).ToArray();
        var rows = new StackPanel { Spacing = 8, Background = new SolidColorBrush(PaletteDiagnostics.Surface(this.PreviewTheme)), Padding = new(8) };
        var perRow = this._narrowPreview ? Math.Min(count, Math.Max(1, 12 / colors.Count) * colors.Count) : count;
        var slot = this.InspectSeries.SelectedIndex - 1;
        for (var start = 0; start < count; start += perRow)
        {
            var grid = new Grid { ColumnSpacing = 3 };
            for (var column = 0; column < perRow; column++)
            {
                grid.ColumnDefinitions.Add(new());
                var i = start + column;
                if (i >= count)
                {
                    continue;
                }

                var sample = samples[i];
                var text = Caption((i + 1).ToString(CultureInfo.CurrentCulture));
                text.TextAlignment = TextAlignment.Center;
                var panel = new StackPanel
                {
                    Spacing = 5, VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new(column > 0 && i % colors.Count == 0 ? 4 : 0, 0, 0, 0),
                    BorderThickness = new(0, 0, 0, 2),
                    BorderBrush = i == slot ? text.Foreground : null,
                };
                panel.Children.Add(new Border { Height = Heights[i], Background = sample.Brush(this.Simulation), CornerRadius = new(3, 3, 0, 0) });
                panel.Children.Add(this.LineSample(i, sample.Line));
                panel.Children.Add(text);
                var description = $"S{i + 1} / {Describe(sample)} / {Ratio(sample.Contrast)}";
                ToolTipService.SetToolTip(panel, description);
                AutomationProperties.SetName(panel, description);
                Grid.SetColumn(panel, column);
                grid.Children.Add(panel);
            }

            rows.Children.Add(grid);
        }

        var unique = samples.Select(item => (item.Start, item.End)).Distinct().Count();
        var minContrast = samples.Min(item => item.Contrast);
        var minimum = Array.FindIndex(samples, sample => sample.Contrast == minContrast);
        var weak = samples.Count(item => item.Contrast < 3);
        var (a, b) = PaletteDiagnostics.Closest(samples, this.Simulation);
        var stats = ChartStrings.Format("PaletteUnique", $"{unique}/{count}") + "   "
                    + ChartStrings.Format("PaletteMinimum", $"{Ratio(minContrast)} (S{minimum + 1})") + "   "
                    + ChartStrings.Format("PaletteClosest", $"S{a + 1}, S{b + 1}");
        if (weak > 0)
        {
            stats += "   " + ChartStrings.Format("PaletteWeak", weak.ToString(CultureInfo.CurrentCulture));
        }

        this.PaletteResults.Children.Add(Caption(name, true));
        this.PaletteResults.Children.Add(rows);
        if (slot >= 0)
        {
            var item = samples[slot];
            var detail = $"S{slot + 1} / {Describe(item)} / {Ratio(item.Contrast)}";
            this.PaletteResults.Children.Add(Caption(detail, true));
        }

        return $"{name} / {stats}";

        static string Ratio(double contrast) => contrast is >= 2.995 and < 3 ? "<3:1" : $"{contrast:F2}:1";
    }

    private Grid LineSample(int index, Color color)
    {
        var brush = new SolidColorBrush(PaletteDiagnostics.Simulate(color, this.Simulation));
        var line = new Line { X2 = 10, Stretch = Stretch.Fill, Stroke = brush, StrokeThickness = 2, VerticalAlignment = VerticalAlignment.Center };
        var sample = new Grid { Height = 12, Children = { line } };
        if (this.ShowSymbols.IsChecked == true)
        {
            line.StrokeDashArray = (index / 4) switch
            {
                1 => [3, 2],
                2 => [1, 1],
                3 => [3, 2, 1, 2],
                4 => [2, 1],
                5 => [4, 1, 1, 1, 1, 1],
                _ => null,
            };
            sample.Children.Add(new TextBlock
            {
                Text = (index % 4) switch { 0 => "\u25CF", 1 => "\u25A0", 2 => "\u25C6", _ => "\u25B2" },
                Foreground = brush, FontSize = 10, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            });
        }

        return sample;
    }

    private void ShowScales()
    {
        var mode = (ChartColorInterpolationMode)this.Interpolation.SelectedIndex;
        var midpoint = (int)this.Midpoint.Value;
        this.Midpoint.Visibility = Show(this.ScalePreset.SelectedIndex == 1);
        this.Midpoint.Header = ChartStrings.Format("PaletteMidpoint", midpoint.ToString(CultureInfo.CurrentCulture));
        var (scale, values, factory) = this.ScalePreset.SelectedIndex switch
        {
            0 => (
                HeatmapColorScale.Sequential(PaletteDiagnostics.Preview(ChartPalette.Tide, this.Simulation), 0, 120, mode),
                new double?[,]
                {
                    { 0, 10, 20, 30, 40, 50, 60 }, { 15, 28, 47, 63, 82, 91, 100 }, { 34, 52, null, 89, 101, 110, 120 },
                    { 23, 18, 36, 64, 80, 92, 107 }, { 12, 0, 30, 41, 73, 80, 90 },
                },
                "Sequential(ChartPalette.Tide, 0, 120"),
            1 => (
                HeatmapColorScale.Diverging(PaletteDiagnostics.Preview(ChartPalette.Balance, this.Simulation), -8, midpoint, 24, mode),
                new double?[,]
                {
                    { -8, -6, -3, 0, 2, 7, 12 }, { -7, -1, 0, 4, 8, 11, 16 }, { -5, -3, null, 1, 7, 15, 24 },
                    { -4, 0, 4, 8, 12, 18, 22 }, { -2, 3, 6, 9, 16, 20, 14 },
                },
                FormattableString.Invariant($"Diverging(ChartPalette.Balance, -8, {midpoint}, 24")),
            _ => (
                HeatmapColorScale.FromThemedPalette(
                    PaletteDiagnostics.Preview(ChartPalette.ActivityGreen, this.Simulation), [0, 1, 3, 5, 8], mode),
                new double?[,]
                {
                    { 0, 1, 2, 3, 4, 5, 8 }, { 2, 1, 3, 5, 6, 4, 0 }, { 0, 2, null, 4, 7, 8, 12 },
                    { 1, 3, 2, 0, 1, 5, 6 }, { 8, 6, 3, 1, 0, 2, 7 },
                },
                "FromThemedPalette(ChartPalette.ActivityGreen, [0, 1, 3, 5, 8]"),
        };
        var data = new HeatmapChartData(values);
        var pair = new Grid { ColumnSpacing = 12, RowSpacing = 12 };
        for (var index = 0; index < 2; index++)
        {
            var theme = index == 0 ? ElementTheme.Light : ElementTheme.Dark;
            var title = ChartStrings.Get(index == 0 ? "PaletteLight" : "PaletteDark");
            var heatmap = new HeatmapChart { Height = 208, Data = data, ColorScale = scale, ShowLegend = true, DataLabel = new ChartLabel() };
            AutomationProperties.SetName(heatmap, $"{this.ScalePreset.SelectedItem} / {title}");
            var panel = new StackPanel
            {
                Padding = new(10), Spacing = 6, RequestedTheme = theme,
                Background = new SolidColorBrush(PaletteDiagnostics.Surface(theme)),
                Children = { Caption(title, true), heatmap },
            };
            if (this._narrowPreview)
            {
                pair.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                Grid.SetRow(panel, index);
            }
            else
            {
                pair.ColumnDefinitions.Add(new());
                Grid.SetColumn(panel, index);
            }

            pair.Children.Add(panel);
        }

        this.PaletteResults.Children.Add(pair);
        this.PaletteStatus.Text = ChartStrings.Format("PaletteStops", string.Join(", ", scale.Stops.Select(stop => stop.Value)));
        this.ExplorerCode.Text = $"heatmap.ColorScale = HeatmapColorScale.{factory},\n    ChartColorInterpolationMode.{mode});";
    }

    private static readonly string[] DeviceKeys = ["desktop", "mobile", "tablet", "tv"];
    private static readonly ChartPaletteMap DeviceMap = new(DeviceKeys);
    private static readonly int[][] Snapshots = [[0, 1, 2], [2, 1, 0], [2, 3, 0], [1, 2, 3, 0]];
    private readonly BarChart _requests = new() { Height = 180, Maximum = 100, ShowLegend = true };
    private readonly LineChart _latency = new() { Height = 210, ShowLegend = true };

    private void ShowKeys()
    {
        string[] names = ["Desktop", "Mobile", "Tablet", "TV"];
        double[][] times = [[38, 51, 47, 66, 72], [24, 32, 40, 38, 52], [15, 22, 19, 29, 34], [48, 31, 53, 40, 46]];
        var order = Snapshots[this.Snapshot.SelectedIndex];
        var map = this.ByKey.IsChecked == true ? DeviceMap : null;
        this._requests.Palette = this._latency.Palette = PaletteDiagnostics.Preview(ChartPalette.GetColors(this._first[0].Chart)!, this.Simulation);
        this._requests.PaletteCycleMode = this._latency.PaletteCycleMode = this.CycleMode;
        this._requests.PaletteMap = this._latency.PaletteMap = map;
        this._requests.Data ??= new BarChartData(["Fri"], [
            new("Desktop", [72]) { Key = "desktop" }, new("Mobile", [86]) { Key = "mobile" }, new("Tablet", [54]) { Key = "tablet" },
        ]);
        this._latency.Data = new LineChartData(order.Select(i =>
            new LineChartSeries(names[i], times[i].Select((value, j) => new LineChartPoint(j + 1, value)).ToArray())
            {
                Key = DeviceKeys[i],
            }).ToArray());

        if (this._requests.Parent is null)
        {
            this.PaletteResults.Children.Add(Caption(ChartStrings.Get("PaletteRequests"), true));
            this.PaletteResults.Children.Add(this._requests);
            this.PaletteResults.Children.Add(Caption(ChartStrings.Get("PaletteLatency"), true));
            this.PaletteResults.Children.Add(this._latency);
        }

        var shared = order.Where(i => i < 3).ToArray();
        var matches = shared.Count(i => map is not null || Array.IndexOf(order, i) == i);
        this.PaletteStatus.Text = ChartStrings.Format("PaletteMatches", $"{matches}/{shared.Length}")
                                  + "\n" + string.Join("    ", order.Select((i, j) => $"{names[i]} #{(map is null ? j : i)}"));
        var expression = this.GetPaletteExpression(this.FirstPalette, 0);
        this.ExplorerCode.Text = $"requests.Palette = latency.Palette = {expression};"
                                 + (map is null ? "" : "\nvar slots = new ChartPaletteMap([\"desktop\", \"mobile\", \"tablet\", \"tv\"]);"
                                     + "\nrequests.PaletteMap = latency.PaletteMap = slots;")
                                 + (this.CycleMode == ChartPaletteCycleMode.Repeat
                                     ? "\nrequests.PaletteCycleMode = latency.PaletteCycleMode = ChartPaletteCycleMode.Repeat;" : "");
    }
}
