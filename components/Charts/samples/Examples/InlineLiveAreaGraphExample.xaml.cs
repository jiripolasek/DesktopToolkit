// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Examples;

public sealed partial class InlineLiveAreaGraphExample : Page
{
    public static readonly DependencyProperty CpuSampleProperty = DependencyProperty.Register(
        nameof(CpuSample), typeof(double), typeof(InlineLiveAreaGraphExample), new PropertyMetadata(68d, OnSampleChanged));

    public double CpuSample
    {
        get => (double)this.GetValue(CpuSampleProperty);
        set => this.SetValue(CpuSampleProperty, value);
    }

    public InlineLiveAreaGraphExample()
    {
        this.InitializeComponent();
        this.Loaded += (_, _) => this.DispatcherQueue.TryEnqueue(this.SeedHistory);
    }

    private static void OnSampleChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var page = (InlineLiveAreaGraphExample)sender;
        if (page.IsLoaded && page.InlineChart.Series.Count > 0)
        {
            page.InlineChart.AppendSample((double)args.NewValue);
        }
    }

    private void SeedHistory()
    {
        if (!this.IsLoaded || this.InlineChart.Series.Count == 0)
        {
            return;
        }

        this.InlineChart.Clear();
        var now = DateTimeOffset.UtcNow;
        double[] samples = [32, 54, 27, 38, 42, 57, 48, 62, 52, this.CpuSample];
        for (var i = 0; i < samples.Length; i++)
        {
            this.InlineChart.AppendSample(now.AddSeconds((i - samples.Length + 1) * 2), samples[i]);
        }
    }
}
