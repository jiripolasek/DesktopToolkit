// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Examples;

public sealed partial class InlineScatterExample : Page
{
    public static readonly DependencyProperty RetryLatencyProperty = DependencyProperty.Register(
        nameof(RetryLatency), typeof(double), typeof(InlineScatterExample), new PropertyMetadata(108d));

    public static readonly DependencyProperty CachedSizeProperty = DependencyProperty.Register(
        nameof(CachedSize), typeof(double), typeof(InlineScatterExample), new PropertyMetadata(10d));

    public double RetryLatency
    {
        get => (double)this.GetValue(RetryLatencyProperty);
        set => this.SetValue(RetryLatencyProperty, value);
    }

    public double CachedSize
    {
        get => (double)this.GetValue(CachedSizeProperty);
        set => this.SetValue(CachedSizeProperty, value);
    }

    public InlineScatterExample()
    {
        this.InitializeComponent();
    }
}
