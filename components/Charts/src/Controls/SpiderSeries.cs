// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Declares a profile in a SpiderChart.</summary>
[ContentProperty(Name = nameof(Points))]
public sealed partial class SpiderSeries : DependencyObject, IInlineChartElement
{
    /// <summary>Identifies the <see cref="Title"/> dependency property.</summary>
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(SpiderSeries), new PropertyMetadata(null, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="Key"/> dependency property.</summary>
    public static readonly DependencyProperty KeyProperty = DependencyProperty.Register(
        nameof(Key), typeof(string), typeof(SpiderSeries), new PropertyMetadata(null, IInlineChartElement.OnChanged));

    /// <summary>Identifies the <see cref="LineColor"/> dependency property.</summary>
    public static readonly DependencyProperty LineColorProperty = DependencyProperty.Register(
        nameof(LineColor), typeof(Color?), typeof(SpiderSeries), new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="Fill"/> dependency property.</summary>
    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(Brush), typeof(SpiderSeries), new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="Pen"/> dependency property.</summary>
    public static readonly DependencyProperty PenProperty = DependencyProperty.Register(
        nameof(Pen), typeof(ChartPen), typeof(SpiderSeries), new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="Marker"/> dependency property.</summary>
    public static readonly DependencyProperty MarkerProperty = DependencyProperty.Register(
        nameof(Marker), typeof(ChartMarker), typeof(SpiderSeries), new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="Appearance"/> dependency property.</summary>
    public static readonly DependencyProperty AppearanceProperty = DependencyProperty.Register(
        nameof(Appearance), typeof(ChartAppearance), typeof(SpiderSeries),
        new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Gets the points in declaration order. This is the default XAML content.</summary>
    public ObservableCollection<SpiderPoint> Points { get; } = new InlineChartCollection<SpiderPoint>();

    /// <summary>Gets or sets the series name for the legend and inspection.</summary>
    public string? Title
    {
        get => (string?)this.GetValue(TitleProperty);
        set => this.SetValue(TitleProperty, value);
    }

    /// <summary>Gets or sets the line color.</summary>
    public Color? LineColor
    {
        get => (Color?)this.GetValue(LineColorProperty);
        set => this.SetValue(LineColorProperty, value);
    }

    /// <summary>Gets or sets the WinUI fill brush.</summary>
    public Brush? Fill
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(FillProperty);
        set => this.SetValue(FillProperty, value);
    }

    /// <summary>Gets or sets the line pen.</summary>
    public ChartPen? Pen
    {
        get => (ChartPen?)this.GetValue(PenProperty);
        set => this.SetValue(PenProperty, value);
    }

    /// <summary>Gets or sets the marker style.</summary>
    public ChartMarker? Marker
    {
        get => (ChartMarker?)this.GetValue(MarkerProperty);
        set => this.SetValue(MarkerProperty, value);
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
        source.Observe(this.Points);
    }

    Action<InlineChange>? IInlineChartElement.Changed { get; set; }
}
