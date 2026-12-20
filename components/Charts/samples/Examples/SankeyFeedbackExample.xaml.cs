// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Charts;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Examples;

public sealed partial class SankeyFeedbackExample : Page
{
    public static readonly DependencyProperty ReturnedProperty = DependencyProperty.Register(
        nameof(Returned), typeof(double), typeof(SankeyFeedbackExample), new PropertyMetadata(20d));

    public static readonly DependencyProperty PlacementProperty = DependencyProperty.Register(
        nameof(Placement), typeof(SankeyFeedbackLinkPlacement), typeof(SankeyFeedbackExample),
        new PropertyMetadata(SankeyFeedbackLinkPlacement.Auto));

    public ChartColorSet Sorbet { get; } = new(
        lightColors: [Color.FromArgb(255, 224, 45, 114), Color.FromArgb(255, 117, 69, 225), Color.FromArgb(255, 9, 184, 150)],
        darkColors: [Color.FromArgb(255, 255, 119, 164), Color.FromArgb(255, 165, 135, 255), Color.FromArgb(255, 62, 220, 183)]);

    public double Returned
    {
        get => (double)this.GetValue(ReturnedProperty);
        set => this.SetValue(ReturnedProperty, value);
    }

    public SankeyFeedbackLinkPlacement Placement
    {
        get => (SankeyFeedbackLinkPlacement)this.GetValue(PlacementProperty);
        set => this.SetValue(PlacementProperty, value);
    }

    public SankeyFeedbackExample()
    {
        this.InitializeComponent();
    }

    private double Published(double returned)
    {
        return 100 - returned;
    }
}
