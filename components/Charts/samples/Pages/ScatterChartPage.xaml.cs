// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Charts;
using JPSoftworks.DesktopToolkit.Controls.Demo.Controls;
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
        this.InlineExample.UseEmbeddedSource(typeof(Examples.InlineScatterExample));
        this.LabelsExample.UseEmbeddedSource(typeof(Examples.ChartLabelsExample));
        this.LabelModeBox.ItemsSource = ChartSampleOptions.Names("OptionNone", "OptionValues", "OptionLabels", "OptionLabelsAndValues");
        this.LabelModeBox.SelectedIndex = (int)this.LabelsPreview.LabelMode;
        this.LabelModeBox.SelectionChanged += (_, _) =>
        {
            if (this.LabelModeBox.SelectedIndex >= 0)
            {
                this.LabelsPreview.LabelMode = (ChartLabelMode)this.LabelModeBox.SelectedIndex;
            }
        };
        ChartLabelPosition[] positions =
        [
            ChartLabelPosition.Auto, ChartLabelPosition.Above, ChartLabelPosition.Below,
            ChartLabelPosition.Center, ChartLabelPosition.Left, ChartLabelPosition.Right
        ];
        this.LabelPositionBox.ItemsSource = ChartSampleOptions.Names(
            "OptionAuto", "OptionAbove", "OptionBelow", "OptionCenter", "OptionLeft", "OptionRight");
        this.LabelPositionBox.SelectedIndex = Array.IndexOf(positions, this.LabelsPreview.LabelPosition);
        this.LabelPositionBox.SelectionChanged += (_, _) =>
        {
            if (this.LabelPositionBox.SelectedIndex >= 0)
            {
                this.LabelsPreview.LabelPosition = positions[this.LabelPositionBox.SelectedIndex];
            }
        };
        this.Requests.ViewportChanged += (_, _) =>
        {
            this.ZoomOutButton.IsEnabled = this.PanLeftButton.IsEnabled
                = this.PanRightButton.IsEnabled = this.Requests.VisibleViewport is not null;
        };
        this.DragBox.SelectionChanged += this.OnDragChanged;
        this.Requests.RegisterPropertyChangedCallback(ChartBase.SelectionModeProperty, this.OnSelectionOptionChanged);
        this.Requests.RegisterPropertyChangedCallback(ChartBase.SelectionUnitProperty, this.OnSelectionOptionChanged);
        this.Requests.SelectionChanged += (_, _) =>
        {
            var items = this.Requests.SelectedItems;
            var values = items.Where(item => item.Point is not null).Select(item => item.Point!.Context.Value).ToArray();
            this.PointCount.Text = values.Length > 0
                ?
                $"{values.Length} selected, {values.Min():0}-{values.Max():0} ms\n{values.Count(value => value > 80)} over 80 ms"
                : items.Count == 0
                    ? "No selection"
                    : $"{items.Count} selected";
        };
        this.RequestExample.Xaml = """
                                   <StackPanel Spacing="12">
                                       <charts:ScatterChart x:Name="Requests" Height="280" Data="{x:Bind RequestData}" Milestones="{x:Bind RequestMilestones}"
                                           SelectionMode="Extended" SelectionUnit="DataPoint"
                                           SelectionEffect="Outline" DragMode="Select" MarkerSize="8"
                                           XAxis="{x:Bind SizeAxis}" YAxis="{x:Bind LatencyAxis}"
                                           XValueFormat="0' KB'" YValueFormat="0' ms'" />
                                       <TextBlock x:Name="PointCount" Text="No selection" AutomationProperties.LiveSetting="Polite" />
                                       <StackPanel Orientation="Horizontal" Spacing="4">
                                           <Button x:Name="ZoomInButton" Click="OnZoomIn"
                                               AutomationProperties.Name="Zoom in" ToolTipService.ToolTip="Zoom in">
                                               <SymbolIcon Symbol="ZoomIn" />
                                           </Button>
                                           <Button x:Name="ZoomOutButton" Click="OnZoomOut" IsEnabled="False"
                                               AutomationProperties.Name="Zoom out" ToolTipService.ToolTip="Zoom out">
                                               <SymbolIcon Symbol="ZoomOut" />
                                           </Button>
                                           <Button x:Name="PanLeftButton" Click="OnPanLeft" IsEnabled="False"
                                               AutomationProperties.Name="Pan left" ToolTipService.ToolTip="Pan left">
                                               <SymbolIcon Symbol="Back" />
                                           </Button>
                                           <Button x:Name="PanRightButton" Click="OnPanRight" IsEnabled="False"
                                               AutomationProperties.Name="Pan right" ToolTipService.ToolTip="Pan right">
                                               <SymbolIcon Symbol="Forward" />
                                           </Button>
                                       </StackPanel>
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
                                         Requests.ViewportChanged += (_, _) =>
                                         {
                                             ZoomOutButton.IsEnabled = PanLeftButton.IsEnabled = PanRightButton.IsEnabled = Requests.VisibleViewport is not null;
                                         };
                                         Requests.SelectionChanged += (_, _) =>
                                         {
                                             var items = Requests.SelectedItems;
                                             var values = items.Where(item => item.Point is not null).Select(item => item.Point!.Context.Value).ToArray();
                                             PointCount.Text = values.Length > 0
                                                 ? $"{values.Length} selected, {values.Min():0}-{values.Max():0} ms\n{values.Count(value => value > 80)} over 80 ms"
                                                 : items.Count == 0 ? "No selection" : $"{items.Count} selected";
                                         };
                                     }

                                     private void OnZoomIn(object sender, RoutedEventArgs args) => Requests.ZoomBy(2);

                                     private void OnZoomOut(object sender, RoutedEventArgs args) => Requests.ZoomBy(0.5);

                                     private void OnPanLeft(object sender, RoutedEventArgs args) => Requests.PanBy(-0.25, 0);

                                     private void OnPanRight(object sender, RoutedEventArgs args) => Requests.PanBy(0.25, 0);

                                     private void OnReset(object sender, RoutedEventArgs args)
                                     {
                                         Requests.ResetViewport();
                                         Requests.ClearSelection();
                                     }

                                     private ChartMilestones RequestMilestones { get; } = new(new ChartMilestone(16, "Cold start", y: 84));

                                     private ChartAxisOptions SizeAxis { get; } = new() { ReferenceLines = (ChartReferenceLine[])[new(64, "64 KB target")] };
                                     private ChartAxisOptions LatencyAxis { get; } = new() { ReferenceLines = (ChartReferenceLine[])[new(80, "80 ms budget")] };


                                     """
                                     + requestDataSource;
        this.SubtleExample.Xaml = """
                                  <charts:ScatterChart Height="176" Data="{x:Bind RequestData}"
                                      AxisPresentation="Subtle" GridLineVisibility="Collapsed" MarkerSize="6"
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
        var outline = new ChartAppearance { FillMode = ChartFillMode.OutlineOnly, StrokeThickness = 2 };
        this.Requests.AppearanceSelector = this.OutlineCached.IsChecked == true ? point => point.SeriesIndex == 0 ? outline : null : null;
    }

    private void OnDragChanged(object sender, SelectionChangedEventArgs args)
    {
        var drag = (ScatterChartDragMode)this.DragBox.SelectedIndex;
        if (drag == ScatterChartDragMode.Select)
        {
            this.Requests.SelectionMode = ListViewSelectionMode.Extended;
            this.Requests.SelectionUnit = ChartSelectionUnit.DataPoint;
            this.Requests.SelectionEffect = ChartSelectionEffect.Outline;
        }

        this.Requests.DragMode = drag;
    }

    private void OnSelectionOptionChanged(DependencyObject sender, DependencyProperty property)
    {
        if (this.Requests.DragMode == ScatterChartDragMode.Select
            && (this.Requests.SelectionUnit != ChartSelectionUnit.DataPoint
                || this.Requests.SelectionMode is not (ListViewSelectionMode.Multiple or ListViewSelectionMode.Extended)))
        {
            this.DragBox.SelectedIndex = 0;
        }
    }

    private void OnZoomIn(object sender, RoutedEventArgs args)
    {
        this.Requests.ZoomBy(2);
    }

    private void OnZoomOut(object sender, RoutedEventArgs args)
    {
        this.Requests.ZoomBy(0.5);
    }

    private void OnPanLeft(object sender, RoutedEventArgs args)
    {
        this.Requests.PanBy(-0.25, 0);
    }

    private void OnPanRight(object sender, RoutedEventArgs args)
    {
        this.Requests.PanBy(0.25, 0);
    }

    private void OnReset(object sender, RoutedEventArgs args)
    {
        this.Requests.ResetViewport();
        this.Requests.ClearSelection();
    }
}
