// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Declares a cohort for the flow presentation of a FunnelChart.</summary>
[ContentProperty(Name = nameof(Stages))]
public sealed partial class FunnelSeries : DependencyObject, IInlineChartElement
{
    /// <summary>Identifies the <see cref="Title"/> dependency property.</summary>
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(FunnelSeries), new PropertyMetadata(null, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="Key"/> dependency property.</summary>
    public static readonly DependencyProperty KeyProperty = DependencyProperty.Register(
        nameof(Key), typeof(string), typeof(FunnelSeries), new PropertyMetadata(null, IInlineChartElement.OnChanged));

    /// <summary>Identifies the <see cref="Fill"/> dependency property.</summary>
    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(Brush), typeof(FunnelSeries), new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="Appearance"/> dependency property.</summary>
    public static readonly DependencyProperty AppearanceProperty = DependencyProperty.Register(
        nameof(Appearance), typeof(ChartAppearance), typeof(FunnelSeries),
        new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Gets the stages in declaration order. This is the default XAML content.</summary>
    public ObservableCollection<FunnelStage> Stages { get; } = new InlineChartCollection<FunnelStage>();

    /// <summary>Gets or sets the series name for the legend and inspection.</summary>
    public string? Title
    {
        get => (string?)this.GetValue(TitleProperty);
        set => this.SetValue(TitleProperty, value);
    }

    /// <summary>Gets or sets the WinUI fill brush.</summary>
    public Brush? Fill
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(FillProperty);
        set => this.SetValue(FillProperty, value);
    }

    /// <summary>Gets or sets the appearance overrides.</summary>
    public ChartAppearance? Appearance
    {
        get => (ChartAppearance?)this.GetValue(AppearanceProperty);
        set => this.SetValue(AppearanceProperty, value);
    }

    /// <summary>Gets or sets the stable key.</summary>
    public string? Key
    {
        get => (string?)this.GetValue(KeyProperty);
        set => this.SetValue(KeyProperty, value);
    }

    void IInlineChartElement.ObserveChildren(InlineChartSource source)
    {
        source.Observe(this.Stages);
    }

    Action<InlineChange>? IInlineChartElement.Changed { get; set; }
}
