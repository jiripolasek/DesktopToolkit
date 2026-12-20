// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Charts;
using JPSoftworks.DesktopToolkit.Controls.Demo.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Pages;

public sealed partial class ChartInteractionsPage : Page
{
    private readonly ChartInteractionGroup _group = new() { Links = ChartInteractionLinks.All };
    private CartesianChartBase? _source;
    private bool _updating;

    public ChartInteractionsPage()
    {
        this.InitializeComponent();
        var visitors = new BarChartData(
            ["Mon", "Tue", "Wed", "Thu", "Fri"], [
                new("Desktop", [56, 76, 62, 94, 72]) { Key = "desktop" }, new("Mobile", [37, 57, 84, 64, 86]) { Key = "mobile" },
                new("Tablet", [24, 38, 42, 33, 54]) { Key = "tablet" }
            ], ["mon", "tue", "wed", "thu", "fri"]);

        var trends = new LineChartData(
        [
            Trend("Desktop", "desktop", [38, 51, 47, 66, 72]),
            Trend("Mobile", "mobile", [24, 32, 40, 38, 52]),
            Trend("Tablet", "tablet", [15, 22, 19, 29, 34])
        ]);

        LineChartSeries Trend(string name, string key, double[] values)
        {
            return new(
                name, values.Select((value, i) => new LineChartPoint(i + 1, value) { Key = visitors.CategoryKeys![i] }).ToArray())
            {
                Key = key
            };
        }

        this.Requests.Data = visitors;
        this.Latency.Data = trends;
        this.Latency.XAxis = new ChartAxisOptions(1, 5)
        {
            TickFormatter = value => value == (int)value && value is >= 1 and <= 5 ? visitors.Categories[(int)value - 1] : string.Empty,
        };
        this.SelectUnit.ItemsSource = ChartSampleOptions.Names("OptionSeries", "OptionPoint");
        this.SelectionModeBox.ItemsSource = ChartSampleOptions.SelectionModes;
        this.HoverEffect.ItemsSource = this.SelectionEffect.ItemsSource = ChartSampleOptions.Effects;
        this.Reset();
        foreach (var picker in new[] { this.SelectUnit, this.SelectionModeBox, this.HoverEffect, this.SelectionEffect })
        {
            picker.SelectionChanged += this.OnOptionsChanged;
        }

        this.OutlineSelection.Checked += this.OnOptionsChanged;
        this.OutlineSelection.Unchecked += this.OnOptionsChanged;
        this.LinkViews.Checked += this.OnOptionsChanged;
        this.LinkViews.Unchecked += this.OnOptionsChanged;
        foreach (CartesianChartBase chart in new CartesianChartBase[] { this.Requests, this.Latency })
        {
            chart.Palette = ChartPalette.Sunset;
            chart.SelectionChanged += (_, change) =>
            {
                if (this._source == chart
                    || change.Reason is ChartSelectionChangeReason.UserInteraction or ChartSelectionChangeReason.Programmatic)
                {
                    this.ShowSelection(chart);
                }
            };
        }
    }

    private void OnViewsSizeChanged(object sender, SizeChangedEventArgs args)
    {
        var stack = args.NewSize.Width < 680;
        Grid.SetRow(this.Duration, stack ? 1 : 0);
        Grid.SetColumn(this.Duration, stack ? 0 : 1);
        Grid.SetColumnSpan(this.Volume, stack ? 2 : 1);
        Grid.SetColumnSpan(this.Duration, stack ? 2 : 1);
        this.Views.RowSpacing = stack ? 12 : 0;
    }

    private void OnReset(object sender, RoutedEventArgs args)
    {
        this.Reset();
    }

    private void Reset()
    {
        this._updating = true;
        this.Clear();
        this.SelectUnit.SelectedIndex = 1;
        this.SelectionModeBox.SelectedIndex = 0;
        this.HoverEffect.SelectedIndex = (int)ChartHighlightEffect.Emphasize;
        this.SelectionEffect.SelectedIndex = (int)ChartSelectionEffect.None;
        this.OutlineSelection.IsChecked = this.LinkViews.IsChecked = true;
        this._updating = false;
        this.ApplyOptions();
    }

    private void OnOptionsChanged(object sender, RoutedEventArgs args)
    {
        if (!this._updating)
        {
            this.ApplyOptions();
        }
    }

    private void ApplyOptions()
    {
        var unit = this.SelectUnit.SelectedIndex == 1 ? ChartSelectionUnit.DataPoint : ChartSelectionUnit.Series;
        var mode = this.SelectionModeBox.SelectedIndex switch
        {
            1 => ListViewSelectionMode.Multiple,
            2 => ListViewSelectionMode.Extended,
            _ => ListViewSelectionMode.Single,
        };
        var hover = unit == ChartSelectionUnit.Series ? (ChartHighlightEffect)this.HoverEffect.SelectedIndex : ChartHighlightEffect.None;
        this.SelectionEffect.IsEnabled = this.HoverEffect.IsEnabled = unit == ChartSelectionUnit.Series;
        var effect = this.SelectionEffect.IsEnabled ? (ChartSelectionEffect)this.SelectionEffect.SelectedIndex : ChartSelectionEffect.None;
        var linked = this.LinkViews.IsChecked == true;
        var outline = this.OutlineSelection.IsChecked == true;
        var selectionCode = outline && effect == ChartSelectionEffect.None
            ? nameof(ChartSelectionEffect.Outline)
            : effect + (outline ? " | ChartSelectionEffect.Outline" : "");
        if (this.Requests.SelectionUnit != unit
            || this.Requests.SelectionMode != mode
            || (linked && ChartInteractionGroup.GetGroup(this.Requests) is null))
        {
            this.Clear();
        }

        foreach (CartesianChartBase chart in new CartesianChartBase[] { this.Requests, this.Latency })
        {
            ChartInteractionGroup.SetGroup(chart, linked ? this._group : null);
            if (!linked && this._source != chart)
            {
                chart.ClearSelection();
            }

            chart.SelectionUnit = unit;
            chart.SelectionMode = mode;
            chart.LegendHoverEffect = hover;
            chart.HoverEffect = hover;
            chart.SelectionEffect = outline ? effect | ChartSelectionEffect.Outline : effect;
        }

        this.LinkedExample.Xaml = """
                                  <StackPanel Spacing="12">
                                      <charts:BarChart x:Name="Requests" Height="218" Maximum="100" />
                                      <TextBlock x:Name="Details" TextWrapping="Wrap" />
                                      <charts:LineChart x:Name="Latency" Height="218" IsRangeSelectionEnabled="False"
                                                        Interpolation="Monotone" ValueFormat="0' ms'" />
                                  </StackPanel>
                                  """;
        this.LinkedExample.CSharp = $$"""
                                      var visitors = new BarChartData(["Mon", "Tue", "Wed", "Thu", "Fri"],
                                          [new("Desktop", [56, 76, 62, 94, 72]) { Key = "desktop" }, new("Mobile", [37, 57, 84, 64, 86]) { Key = "mobile" },
                                           new("Tablet", [24, 38, 42, 33, 54]) { Key = "tablet" }], ["mon", "tue", "wed", "thu", "fri"]);

                                      var trends = new LineChartData([
                                          Trend("Desktop", "desktop", [38, 51, 47, 66, 72]),
                                          Trend("Mobile", "mobile", [24, 32, 40, 38, 52]),
                                          Trend("Tablet", "tablet", [15, 22, 19, 29, 34])]);
                                      LineChartSeries Trend(string name, string key, double[] values) =>
                                          new(name, values.Select((value, i) => new LineChartPoint(i + 1, value) { Key = visitors.CategoryKeys![i] }).ToArray()) { Key = key };
                                      Requests.Data = visitors;
                                      Latency.Data = trends;
                                      Latency.XAxis = new ChartAxisOptions(1, 5)
                                      {
                                          TickFormatter = x => x == (int)x && x is >= 1 and <= 5 ? visitors.Categories[(int)x - 1] : string.Empty,
                                      };
                                      var group = new ChartInteractionGroup { Links = ChartInteractionLinks.All };
                                      foreach (CartesianChartBase chart in new CartesianChartBase[] { Requests, Latency })
                                      {
                                          chart.Palette = ChartPalette.Sunset;
                                          chart.SelectionMode = ListViewSelectionMode.{{mode}};
                                          chart.SelectionUnit = ChartSelectionUnit.{{unit}};
                                          chart.LegendHoverEffect = ChartHighlightEffect.{{hover}};
                                          chart.HoverEffect = ChartHighlightEffect.{{hover}};
                                          chart.SelectionEffect = ChartSelectionEffect.{{selectionCode}};
                                          ChartInteractionGroup.SetGroup(chart, {{(linked ? "group" : "null")}});
                                          chart.SelectionChanged += (_, change) =>
                                          {
                                              if (change.Reason is ChartSelectionChangeReason.UserInteraction or ChartSelectionChangeReason.Programmatic)
                                              {
                                                  var selected = chart.SelectedItem;
                                                  Details.Text = selected?.SeriesIndex is int i
                                                      ? selected.Point?.Index is int day
                                                          ? $"{visitors.Series[i].Name}, {visitors.Categories[day]}: {visitors.Series[i].Values[day]}k requests, {trends.Series[i].Points[day].Y} ms"
                                                          : $"{visitors.Series[i].Name}: {visitors.Series[i].Values.Sum()}k requests, peak {trends.Series[i].Points.Max(p => p.Y)} ms"
                                                      : string.Empty;
                                              }
                                          };
                                      }

                                      // Restore a saved selection without changing how the next click works.
                                      {{(unit == ChartSelectionUnit.Series ? "Requests.TrySelectSeriesByKey(\"mobile\");" : "Requests.TrySelectPoint(\"mobile\", \"wed\");")}}
                                      """;
    }

    private void OnRestore(object sender, RoutedEventArgs args)
    {
        if (this.Requests.SelectionUnit == ChartSelectionUnit.Series)
        {
            this.Requests.TrySelectSeriesByKey("mobile");
        }
        else
        {
            this.Requests.TrySelectPoint("mobile", "wed");
        }
    }

    private void OnClear(object sender, RoutedEventArgs args)
    {
        this.Clear();
    }

    private void Clear()
    {
        this.Requests.ClearSelection();
        this.Latency.ClearSelection();
        this._source = null;
        this.ClearSelection.IsEnabled = false;
        this.SelectionDetails.Text = ChartStrings.Get("OptionCompare");
    }

    private void ShowSelection(CartesianChartBase chart)
    {
        if (chart.SelectedItem is not { SeriesIndex: int series } item)
        {
            if (chart == this._source)
            {
                this._source = null;
                this.ClearSelection.IsEnabled = false;
                this.SelectionDetails.Text = ChartStrings.Get("OptionCompare");
            }

            return;
        }

        if (this.LinkViews.IsChecked != true && this._source is { } previous && chart != previous)
        {
            previous.ClearSelection();
        }

        this._source = chart;
        this.ClearSelection.IsEnabled = true;
        var requests = this.Requests.Data!.Series[series];
        var latency = this.Latency.Data!.Series[series];
        var count = chart.SelectedItems.Count;
        var prefix = count > 1 ? ChartStrings.Format("OptionCount", count.ToString()) + "  /  " : string.Empty;
        if (item.Point is { Index: int day })
        {
            var volume = ChartStrings.Format("OptionRequestCount", requests.Values[day]?.ToString() ?? string.Empty);
            this.SelectionDetails.Text
                = $"{prefix}{requests.Name}  /  {this.Requests.Data.Categories[day]}  /  {volume}  /  {latency.Points[day].Y} ms";
        }
        else
        {
            var volume = ChartStrings.Format("OptionRequestCount", requests.Values.Sum()?.ToString() ?? string.Empty);
            var peak = ChartStrings.Format("OptionPeak", $"{latency.Points.Max(p => p.Y)} ms");
            this.SelectionDetails.Text = $"{prefix}{requests.Name}  /  {volume}  /  {peak}";
        }
    }
}
