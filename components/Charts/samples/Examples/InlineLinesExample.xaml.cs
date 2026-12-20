// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Charts;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Examples;

public sealed partial class InlineLinesExample : Page
{
    private ChartAreaFillMode VisitorFill(bool fill) => fill ? ChartAreaFillMode.Zero : ChartAreaFillMode.None;

    public static readonly DependencyProperty LatestCountProperty = DependencyProperty.Register(
        nameof(LatestCount), typeof(double), typeof(InlineLinesExample), new PropertyMetadata(84d));

    public double LatestCount
    {
        get => (double)this.GetValue(LatestCountProperty);
        set => this.SetValue(LatestCountProperty, value);
    }

    public static readonly DependencyProperty FillVisitorsProperty = DependencyProperty.Register(
        nameof(FillVisitors), typeof(bool), typeof(InlineLinesExample), new PropertyMetadata(true));

    public bool FillVisitors
    {
        get => (bool)this.GetValue(FillVisitorsProperty);
        set => this.SetValue(FillVisitorsProperty, value);
    }

    public InlineLinesExample()
    {
        this.InitializeComponent();
    }
}
