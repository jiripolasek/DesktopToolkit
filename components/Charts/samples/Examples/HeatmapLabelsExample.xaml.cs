// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Charts;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Examples;

public sealed partial class HeatmapLabelsExample : Page
{
    public static readonly DependencyProperty LabelModeProperty = DependencyProperty.Register(
        nameof(LabelMode), typeof(ChartLabelMode), typeof(HeatmapLabelsExample),
        new PropertyMetadata(ChartLabelMode.LabelAndValue));

    public ChartLabelMode LabelMode
    {
        get => (ChartLabelMode)this.GetValue(LabelModeProperty);
        set => this.SetValue(LabelModeProperty, value);
    }

    public HeatmapLabelsExample()
    {
        this.InitializeComponent();
    }
}
