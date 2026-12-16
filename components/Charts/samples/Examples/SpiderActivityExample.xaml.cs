// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Charts;
using Microsoft.UI.Xaml.Controls;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Examples;

public sealed partial class SpiderActivityExample : Page
{
    public ChartAxisOptions Spokes { get; } = new(showGridLines: false, showLabels: false);
    public SpiderChartData Activity { get; }
    public string[] Labels { get; }

    public SpiderActivityExample()
    {
        string[] names = ["Code review", "Issues", "Pull requests", "Commits"];
        int[] counts = [52, 24, 44, 80];
        var total = Math.Max(1, counts.Sum());
        var maximum = Math.Max(1, counts.Max() * 1.1);

        this.Labels = names.Select((name, i) => $"{name}\n{(double)counts[i] / total:0%}").ToArray();
        this.Activity = new SpiderChartData(
            names.Select(name => new SpiderChartAxis(name, 0, maximum)).ToArray(),
            [
                new("Contributions", Array.ConvertAll(counts, count => (double?)count),
                    lineColor: Color.FromArgb(255, 45, 164, 78),
                    fillColor: Color.FromArgb(82, 45, 164, 78)),
            ]);

        this.InitializeComponent();
    }
}
