// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Examples;

public sealed partial class InlineTreemapChartExample : Page
{
    public static readonly DependencyProperty VideoSizeProperty = DependencyProperty.Register(
        nameof(VideoSize), typeof(double), typeof(InlineTreemapChartExample), new PropertyMetadata(68d));

    public double VideoSize
    {
        get => (double)this.GetValue(VideoSizeProperty);
        set => this.SetValue(VideoSizeProperty, value);
    }

    public InlineTreemapChartExample()
    {
        this.InitializeComponent();
    }
}
