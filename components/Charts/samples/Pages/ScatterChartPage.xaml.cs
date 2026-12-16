// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Charts;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Pages;

public sealed partial class ScatterChartPage : Page
{
    public ScatterChartData RequestData { get; } = new(
    [
        new ScatterChartSeries(
            "Cached", [
                new(16, 24), new(4, 12), new(8, 21), new(16, 18), new(32, 29), new(48, 37),
                new(64, 32), new(64, 44), new(96, 52), new(112, 48), new(128, 61)
            ]),
        new ScatterChartSeries(
            "Uncached", [
                new(4, 48), new(8, 54), new(16, 62), new(16, 84, "Cold start"), new(32, 73),
                new(48, 81), new(64, 94), new(64, 83), new(96, 112), new(112, 104), new(128, 121)
            ]),
    ]);

    private ChartMilestones RequestMilestones { get; } = new(new ChartMilestone(16, "Cold start", y: 84));

    private ChartAxisOptions SizeAxis { get; } = new() { ReferenceLines = (ChartReferenceLine[])[new(64, "64 KB target")] };

    private ChartAxisOptions LatencyAxis { get; } = new() { ReferenceLines = (ChartReferenceLine[])[new(80, "80 ms budget")] };

    private ChartAxisOptions SubtleAxis { get; } = new() { LabelOpacity = 0.78 };

    public ScatterChartPage()
    {
        this.InitializeComponent();
        this.DragBox.SelectionChanged += this.OnDragChanged;
        this.Requests.RegisterPropertyChangedCallback(ChartSelection.ModeProperty, this.OnSelectionOptionChanged);
        this.Requests.RegisterPropertyChangedCallback(ChartSelection.UnitProperty, this.OnSelectionOptionChanged);
        ChartSelection.GetModel(this.Requests).SelectionChanged += (_, _) =>
        {
            var items = ChartSelection.GetSelectedItems(this.Requests);
            var values = items.Where(item => item.Point is not null).Select(item => item.Point!.Context.Value).ToArray();
            this.PointCount.Text = values.Length > 0
                ? $"{values.Length} selected, {values.Min():0}-{values.Max():0} ms\n{values.Count(value => value > 80)} over 80 ms"
                : items.Count == 0 ? "No selection" : $"{items.Count} selected";
        };
        this.RequestExample.Xaml = """
                                   <StackPanel Spacing="12">
                                       <charts:ScatterChart x:Name="Requests" Height="280" Data="{x:Bind RequestData}" Milestones="{x:Bind RequestMilestones}"
                                           charts:ChartSelection.Mode="Extended" charts:ChartSelection.Unit="DataPoint"
                                           charts:ChartSelection.ShowOutline="True" DragMode="Select" MarkerSize="8"
                                           XAxis="{x:Bind SizeAxis}" YAxis="{x:Bind LatencyAxis}"
                                           XValueFormat="0' KB'" YValueFormat="0' ms'" />
                                       <TextBlock x:Name="PointCount" Text="No selection" AutomationProperties.LiveSetting="Polite" />
                                       <Button Content="Reset zoom and selection" Click="OnReset" />
                                   </StackPanel>
                                   """;
        var requestDataSource = """
                                public ScatterChartData RequestData { get; } = new(
                                [
                                    new ScatterChartSeries("Cached", [
                                        new(16, 24), new(4, 12), new(8, 21), new(16, 18), new(32, 29), new(48, 37),
                                        new(64, 32), new(64, 44), new(96, 52), new(112, 48), new(128, 61)]),
                                    new ScatterChartSeries("Uncached", [
                                        new(4, 48), new(8, 54), new(16, 62), new(16, 84, "Cold start"), new(32, 73),
                                        new(48, 81), new(64, 94), new(64, 83), new(96, 112), new(112, 104), new(128, 121)]),
                                ]);
                                """;
        this.RequestExample.CSharp = """
                                     public ScatterChartPage()
                                     {
                                         InitializeComponent();
                                         ChartSelection.GetModel(Requests).SelectionChanged += (_, _) =>
                                         {
                                             var items = ChartSelection.GetSelectedItems(Requests);
                                             var values = items.Where(item => item.Point is not null).Select(item => item.Point!.Context.Value).ToArray();
                                             PointCount.Text = values.Length > 0
                                                 ? $"{values.Length} selected, {values.Min():0}-{values.Max():0} ms\n{values.Count(value => value > 80)} over 80 ms"
                                                 : items.Count == 0 ? "No selection" : $"{items.Count} selected";
                                         };
                                     }

                                     private void OnReset(object sender, RoutedEventArgs args)
                                     {
                                         Requests.ResetViewport();
                                         ChartSelection.Clear(Requests);
                                     }

                                     private ChartMilestones RequestMilestones { get; } = new(new ChartMilestone(16, "Cold start", y: 84));

                                     private ChartAxisOptions SizeAxis { get; } = new() { ReferenceLines = (ChartReferenceLine[])[new(64, "64 KB target")] };
                                     private ChartAxisOptions LatencyAxis { get; } = new() { ReferenceLines = (ChartReferenceLine[])[new(80, "80 ms budget")] };


                                     """
                                     + requestDataSource;
        this.SubtleExample.Xaml = """
                                  <charts:ScatterChart Height="176" Data="{x:Bind RequestData}"
                                      charts:ChartAxisAppearance.Presentation="Subtle" ShowGrid="False" MarkerSize="6"
                                      XAxis="{x:Bind SubtleAxis}" YAxis="{x:Bind SubtleAxis}"
                                      XValueFormat="0' KB'" YValueFormat="0' ms'"
                                      AutomationProperties.Name="Compact scatter plot of request size versus latency" />
                                  """;
        this.SubtleExample.CSharp = requestDataSource
                                    + """

                                      private ChartAxisOptions SubtleAxis { get; } = new() { LabelOpacity = 0.78 };
                                      """;
    }

    private void OnMarkerChanged(object sender, RoutedEventArgs args)
    {
        var outline = new ChartAppearance { IsOutlineOnly = true, StrokeThickness = 2 };
        ChartPalette.SetAppearanceSelector(this.Requests, this.OutlineCached.IsChecked == true
            ? point => point.SeriesIndex == 0 ? outline : null
            : null);
    }

    private void OnDragChanged(object sender, SelectionChangedEventArgs args)
    {
        var drag = (ScatterChartDragMode)this.DragBox.SelectedIndex;
        if (drag == ScatterChartDragMode.Select)
        {
            ChartSelection.SetMode(this.Requests, ListViewSelectionMode.Extended);
            ChartSelection.SetUnit(this.Requests, ChartSelectionUnit.DataPoint);
            ChartSelection.SetShowOutline(this.Requests, true);
        }

        this.Requests.DragMode = drag;
    }

    private void OnSelectionOptionChanged(DependencyObject sender, DependencyProperty property)
    {
        if (this.Requests.DragMode == ScatterChartDragMode.Select
            && (ChartSelection.GetUnit(this.Requests) != ChartSelectionUnit.DataPoint
                || ChartSelection.GetMode(this.Requests) is not (ListViewSelectionMode.Multiple or ListViewSelectionMode.Extended)))
        {
            this.DragBox.SelectedIndex = 0;
        }
    }

    private void OnReset(object sender, RoutedEventArgs args)
    {
        this.Requests.ResetViewport();
        ChartSelection.Clear(this.Requests);
    }
}
