// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Charts;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Examples;

public sealed partial class ChartLabelsExample : Page
{
    public static readonly DependencyProperty LabelModeProperty = DependencyProperty.Register(
        nameof(LabelMode), typeof(ChartLabelMode), typeof(ChartLabelsExample), new PropertyMetadata(ChartLabelMode.LabelAndValue));

    public static readonly DependencyProperty LabelPositionProperty = DependencyProperty.Register(
        nameof(LabelPosition), typeof(ChartLabelPosition), typeof(ChartLabelsExample), new PropertyMetadata(ChartLabelPosition.Auto));

    public ChartLabelMode LabelMode
    {
        get => (ChartLabelMode)this.GetValue(LabelModeProperty);
        set => this.SetValue(LabelModeProperty, value);
    }

    public ChartLabelPosition LabelPosition
    {
        get => (ChartLabelPosition)this.GetValue(LabelPositionProperty);
        set => this.SetValue(LabelPositionProperty, value);
    }

    public static readonly DependencyProperty LatencyLimitProperty = DependencyProperty.Register(
        nameof(LatencyLimit), typeof(double), typeof(ChartLabelsExample), new PropertyMetadata(100d));

    public double LatencyLimit
    {
        get => (double)this.GetValue(LatencyLimitProperty);
        set => this.SetValue(LatencyLimitProperty, value);
    }

    public ChartValueFormatter FlagSlowRequest { get; } = static (point, text) =>
        point.Context.Value > 60 ? text + " !" : null;

    public ChartLabelsExample()
    {
        this.InitializeComponent();
    }
}
