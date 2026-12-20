// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Charts;
using JPSoftworks.DesktopToolkit.Controls.Demo.Controls;
using JPSoftworks.DesktopToolkit.Controls.Demo.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Pages;

public sealed partial class BarChartPage : Page
{
    public BarChartData Visitors { get; } = new(
        ["Mon", "Tue", "Wed", "Thu", "Fri"], [
            new BarChartSeries("Desktop", [56, 76, 62, 94, 72]),
            new BarChartSeries("Mobile", [37, 57, 84, 64, 86]),
            new BarChartSeries("Tablet", [24, 38, 42, 33, 54]),
        ]);

    public BarChartData CpuData { get; } = new(
        ["CPU 0", "CPU 1", "CPU 2", "CPU 3", "CPU 4", "CPU 5"], [
            new BarChartSeries("User", [24, 71, 40, 58, 66, 32]),
            new BarChartSeries("Kernel", [32, 22, 14, 17, 12, 9]),
        ]);

    private ChartAxisOptions CpuAxis { get; } = new()
    {
        BoundsMode = ChartAxisBoundsMode.Exact, ReferenceLines = (ChartReferenceLine[])[new(85, "85% threshold")]
    };

    private ChartAxisOptions PercentCpuAxis { get; } = new() { ReferenceLines = (ChartReferenceLine[])[new(0.85, "85% share")] };

    public BarChartPage()
    {
        this.InitializeComponent();
        this.InlineExample.UseEmbeddedSource(typeof(Examples.InlineBarsExample));
        this.StorageExample.UseEmbeddedSource(typeof(Examples.StorageBarsExample));
        this.SunsetChart.Palette = ChartPalette.Sunset;
        this.PapayaChart.Palette = ChartPalette.Papaya;
        this.CpuChart.ContextMenuProvider = ChartDetailsMenuProvider.Instance;
        this.CompactCpuChart.ContextMenuProvider = ChartDetailsMenuProvider.Instance;
        this.PercentStackChart.ContextMenuProvider = ChartDetailsMenuProvider.Instance;
        this.PercentStackChart.Palette = ChartPalette.Sunset;
        this.SignedStackChart.Data = new BarChartData(
            ["January", "February", "March"], [
                new BarChartSeries("Retail", [40, 32, 56]),
                new BarChartSeries("Subscriptions", [20, 24, 18]),
                new BarChartSeries("Refunds", [-12, -8, -14]),
                new BarChartSeries("Credits", [-4, -6, -7]),
            ]);
        this.OutlinedSegment.SelectionChanged += (_, _) => this.UpdateOutlinedSegment();
        this.UpdateOutlinedSegment();
        this.PercentStackChart.Data = new BarChartData(
            ["January", "February", "March"], [
                new BarChartSeries("Web", [30, 50, 10]),
                new BarChartSeries("Desktop", [10, 30, 50]),
                new BarChartSeries("Mobile", [10, 20, 20]),
            ]);

        this.PaletteExample.Xaml = """
                                   <Grid ColumnDefinitions="*,*" ColumnSpacing="20" RowDefinitions="Auto,Auto" SizeChanged="OnPaletteLayoutChanged">
                                       <StackPanel x:Name="SunsetPanel" Spacing="8">
                                           <TextBlock Style="{ThemeResource BodyStrongTextBlockStyle}" Text="Sunset" />
                                           <charts:BarChart x:Name="SunsetChart" Height="220" Data="{x:Bind Visitors}"
                                               Maximum="100" AutomationProperties.Name="Daily visitors by device with Sunset" />
                                       </StackPanel>
                                       <StackPanel x:Name="PapayaPanel" Grid.Column="1" Spacing="8">
                                           <TextBlock Style="{ThemeResource BodyStrongTextBlockStyle}" Text="Papaya" />
                                           <charts:BarChart x:Name="PapayaChart" Height="220" Data="{x:Bind Visitors}"
                                               Maximum="100" AutomationProperties.Name="Daily visitors by device with Papaya" />
                                       </StackPanel>
                                   </Grid>
                                   """;
        this.PaletteExample.CSharp = """
                                     public BarChartData Visitors { get; } = new(
                                         ["Mon", "Tue", "Wed", "Thu", "Fri"], [
                                             new BarChartSeries("Desktop", [56, 76, 62, 94, 72]),
                                             new BarChartSeries("Mobile", [37, 57, 84, 64, 86]),
                                             new BarChartSeries("Tablet", [24, 38, 42, 33, 54]),
                                         ]);

                                     public BarChartPage()
                                     {
                                         InitializeComponent();
                                         SunsetChart.Palette = ChartPalette.Sunset;
                                         PapayaChart.Palette = ChartPalette.Papaya;
                                     }

                                     private void OnPaletteLayoutChanged(object sender, SizeChangedEventArgs args)
                                     {
                                         var stacked = args.NewSize.Width < 680;
                                         Grid.SetColumnSpan(SunsetPanel, stacked ? 2 : 1);
                                         Grid.SetColumnSpan(PapayaPanel, stacked ? 2 : 1);
                                         Grid.SetColumn(PapayaPanel, stacked ? 0 : 1);
                                         Grid.SetRow(PapayaPanel, stacked ? 1 : 0);
                                         ((Grid)sender).RowSpacing = stacked ? 16 : 0;
                                     }
                                     """;
        this.CpuExample.Xaml = """
                               <StackPanel Spacing="12">
                                   <charts:BarChart Height="245" Data="{x:Bind CpuData}" Maximum="100"
                                       ValueAxis="{x:Bind CpuAxisWithoutLabels}" ValueFormat="0'%'" />
                                   <charts:BarChart Height="245" Data="{x:Bind CpuData}" Maximum="100" Orientation="Horizontal"
                                       CategoryAxis="{x:Bind CategoryAxisWithoutLabels}" ValueAxis="{x:Bind CpuAxis}"
                                       ValueFormat="0'%'" />
                               </StackPanel>
                               """;
        var cpuDataSource = """
                            public BarChartData CpuData { get; } = new(
                                ["CPU 0", "CPU 1", "CPU 2", "CPU 3", "CPU 4", "CPU 5"],
                                [
                                    new BarChartSeries("User", [24, 71, 40, 58, 66, 32]),
                                    new BarChartSeries("Kernel", [32, 22, 14, 17, 12, 9]),
                                ]);
                            """;
        this.CpuExample.CSharp = """
                                 private static readonly ChartReferenceLine[] CpuThreshold = [new(85, "85% threshold")];

                                 private ChartAxisOptions CpuAxis { get; } = new() { BoundsMode = ChartAxisBoundsMode.Exact, ReferenceLines = CpuThreshold };
                                 private ChartAxisOptions CpuAxisWithoutLabels { get; } = new(showLabels: false) { BoundsMode = ChartAxisBoundsMode.Exact, ReferenceLines = CpuThreshold };
                                 private ChartAxisOptions CategoryAxisWithoutLabels { get; } = new(showLabels: false);
                                 """
                                 + "\n\n"
                                 + cpuDataSource;
        this.CompactCpuExample.Xaml = """
                                      <charts:BarChart Height="128" Data="{x:Bind CpuData}" Maximum="100"
                                          AxisPresentation="Hidden"
                                          LegendLayout="Vertical" LegendItemSpacing="4" ValueFormat="0'%'"
                                          AutomationProperties.Name="Compact CPU comparison by logical processor" />
                                      """;
        this.CompactCpuExample.CSharp = cpuDataSource;
        this.SignedStackExample.Xaml = """
                                       <charts:BarChart x:Name="RevenueChart" Height="245" Mode="Stacked" SegmentCornerRadius="4"
                                           ValueFormat="0'k'" AutomationProperties.Name="Monthly revenue and deductions in thousands" />
                                       """;
        this.SignedStackExample.CSharp = """
                                         RevenueChart.Data = new BarChartData(
                                             ["January", "February", "March"],
                                             [
                                                 new BarChartSeries("Retail", [40, 32, 56]),
                                                 new BarChartSeries("Subscriptions", [20, 24, 18]),
                                                 new BarChartSeries("Refunds", [-12, -8, -14]),
                                                 new BarChartSeries("Credits", [-4, -6, -7]),
                                             ]);
                                         """;
        this.PercentStackExample.Xaml = """
                                        <charts:BarChart x:Name="SignUpChart" Height="245" Mode="Stacked100" Orientation="Horizontal"
                                            SegmentGap="0" SegmentCornerRadius="4" SegmentRounding="OuterCorners"
                                            ValueFormat="0" AutomationProperties.Name="Share of sign-ups by platform and month" />
                                        """;
    }

    private void UpdateOutlinedSegment()
    {
        var index = this.OutlinedSegment.SelectedIndex - 1;
        var outline = new ChartAppearance { FillMode = ChartFillMode.OutlineOnly, StrokeThickness = 2 };
        this.PercentStackChart.AppearanceSelector = index < 0 ? null : value => value.SeriesIndex == index ? outline : null;
        this.PercentStackExample.CSharp = """
                                          SignUpChart.Palette = ChartPalette.Sunset;
                                          SignUpChart.Data = new BarChartData(
                                              ["January", "February", "March"],
                                              [
                                                  new BarChartSeries("Web", [30, 50, 10]),
                                                  new BarChartSeries("Desktop", [10, 30, 50]),
                                                  new BarChartSeries("Mobile", [10, 20, 20]),
                                              ]);
                                          """
                                          + (index < 0
                                              ? string.Empty
                                              : "\n"
                                                + $$"""
                                                    var outline = new ChartAppearance { FillMode = ChartFillMode.OutlineOnly, StrokeThickness = 2 };
                                                    SignUpChart.AppearanceSelector = value => value.SeriesIndex == {{index}} ? outline : null;
                                                    """);
    }

    private void OnPaletteLayoutChanged(object sender, SizeChangedEventArgs args)
    {
        var stacked = args.NewSize.Width < 680;
        Grid.SetColumnSpan(this.SunsetPanel, stacked ? 2 : 1);
        Grid.SetColumnSpan(this.PapayaPanel, stacked ? 2 : 1);
        Grid.SetColumn(this.PapayaPanel, stacked ? 0 : 1);
        Grid.SetRow(this.PapayaPanel, stacked ? 1 : 0);
        ((Grid)sender).RowSpacing = stacked ? 16 : 0;
    }

    private ChartAxisOptions? GetCpuCategoryAxis(bool horizontal, bool horizontalLabelsOnly)
    {
        return horizontal && horizontalLabelsOnly ? new(showLabels: false) : null;
    }

    private ChartAxisOptions GetCpuAxis(int index, bool horizontal, bool horizontalLabelsOnly)
    {
        var axis = this.GetMode(index) == BarChartMode.Stacked100 ? this.PercentCpuAxis : this.CpuAxis;
        return horizontalLabelsOnly && !horizontal
            ? new(showLabels: false) { BoundsMode = axis.BoundsMode, ReferenceLines = axis.ReferenceLines }
            : axis;
    }

    private BarChartMode GetMode(int index)
    {
        return index switch
        {
            1 => BarChartMode.Stacked,
            2 => BarChartMode.Stacked100,
            _ => BarChartMode.Grouped,
        };
    }

    private void OnInspectionModeChanged(object sender, SelectionChangedEventArgs args)
    {
        if (this.CpuChart is not null && sender is ComboBox { SelectedIndex: >= 0 } picker)
        {
            this.CpuChart.InspectionMode = (BarChartInspectionMode)picker.SelectedIndex;
        }
    }

    private void OnSignedOrientationChanged(object sender, RoutedEventArgs args)
    {
        if (this.SignedStackChart is not null)
        {
            this.SignedStackChart.Orientation = this.GetOrientation(((ToggleSwitch)sender).IsOn);
        }
    }

    private void OnPercentOrientationChanged(object sender, RoutedEventArgs args)
    {
        if (this.PercentStackChart is not null)
        {
            this.PercentStackChart.Orientation = this.GetOrientation(((ToggleSwitch)sender).IsOn);
        }
    }

    private Orientation GetOrientation(bool horizontal)
    {
        return horizontal ? Orientation.Horizontal : Orientation.Vertical;
    }

    private BarChartSegmentRounding GetSegmentRounding(int index)
    {
        return index == 1 ? BarChartSegmentRounding.AllCorners : BarChartSegmentRounding.OuterCorners;
    }
}
