// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Charts;
using JPSoftworks.DesktopToolkit.Controls.Demo.Services;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Pages;

public sealed partial class SpiderChartPage : Page
{
    public SpiderChartData ComparisonData { get; } = new(
    [
        new("Battery", 0, 20) { ValueFormat = "0' hours'" },
        new("Display", 0, 10),
        new("Graphics", 0, 10),
        new("Performance", 0, 10),
        new("Ports", 0, 8),
        new("Portability", 0, 10),
    ], [new("Travel", [17, 6, 4, 5, 3, 9]), new("Workstation", [10, 9, 9, 9, 7, 5])]);

    public SpiderChartPage()
    {
        this.InitializeComponent();
        this.InlineExample.UseEmbeddedSource(typeof(Examples.InlineSpiderChartExample));
        this.BuildsExample.UseEmbeddedSource(typeof(Examples.SpiderBuildsExample));
        this.ActivityExample.UseEmbeddedSource(typeof(Examples.SpiderActivityExample));
        this.Spoke.ItemsSource = this.ComparisonData.Axes.Select(axis => axis.Name).ToArray();
        this.Spoke.SelectionChanged += (_, _) =>
        {
            var index = this.Spoke.SelectedIndex;
            if (index >= 0)
            {
                var axis = this.ComparisonData.Axes[index];
                var values = this.ComparisonData.Series.Select(series =>
                    $"{series.Name}: {series.Values[index]?.ToString(axis.ValueFormat)}");
                this.SpokeDetails.Text = string.Join("\n", values) + $"\nMaximum: {axis.Maximum.ToString(axis.ValueFormat)}";
            }
        };
        this.Spoke.SelectedIndex = 0;
        this.ComparisonChart.ContextMenuProvider = ChartDetailsMenuProvider.Instance;
        this.ComparisonExample.Xaml = """
                                      <charts:SpiderChart Height="340" Data="{x:Bind ComparisonData}" />
                                      """;
        this.ComparisonExample.CSharp = """
                                        public SpiderChartData ComparisonData { get; } = new(
                                            [new("Battery", 0, 20) { ValueFormat = "0' hours'" }, new("Display", 0, 10), new("Graphics", 0, 10),
                                             new("Performance", 0, 10), new("Ports", 0, 8), new("Portability", 0, 10)],
                                            [new("Travel", [17, 6, 4, 5, 3, 9]), new("Workstation", [10, 9, 9, 9, 7, 5])]);
                                        """;
    }

    private ChartFillMode PolygonFill(bool fill)
    {
        return fill ? ChartFillMode.Filled : ChartFillMode.OutlineOnly;
    }

    private int GetRingCount(double value)
    {
        return (int)value;
    }
}
