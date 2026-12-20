// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Declares a series of bars directly in a BarChart.</summary>
[ContentProperty(Name = nameof(Items))]
public sealed partial class BarSeries : DependencyObject, IInlineChartElement
{
    /// <summary>Identifies the <see cref="Title"/> dependency property.</summary>
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(BarSeries), new PropertyMetadata(string.Empty, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="Key"/> dependency property.</summary>
    public static readonly DependencyProperty KeyProperty = DependencyProperty.Register(
        nameof(Key), typeof(string), typeof(BarSeries), new PropertyMetadata(null, IInlineChartElement.OnChanged));

    /// <summary>Identifies the <see cref="Fill"/> dependency property.</summary>
    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(Brush), typeof(BarSeries), new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="Stroke"/> dependency property.</summary>
    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(BarSeries), new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="StrokeThickness"/> dependency property.</summary>
    public static readonly DependencyProperty StrokeThicknessProperty = DependencyProperty.Register(
        nameof(StrokeThickness), typeof(double), typeof(BarSeries),
        new PropertyMetadata(double.NaN, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="FillOpacity"/> dependency property.</summary>
    public static readonly DependencyProperty FillOpacityProperty = DependencyProperty.Register(
        nameof(FillOpacity), typeof(double), typeof(BarSeries), new PropertyMetadata(double.NaN, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="LabelPosition"/> dependency property.</summary>
    public static readonly DependencyProperty LabelPositionProperty = DependencyProperty.Register(
        nameof(LabelPosition), typeof(ChartLabelPosition?), typeof(BarSeries),
        new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="FillMode"/> dependency property.</summary>
    public static readonly DependencyProperty FillModeProperty = DependencyProperty.Register(
        nameof(FillMode), typeof(ChartFillMode?), typeof(BarSeries), new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="Appearance"/> dependency property.</summary>
    public static readonly DependencyProperty AppearanceProperty = DependencyProperty.Register(
        nameof(Appearance), typeof(ChartAppearance), typeof(BarSeries),
        new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Gets the category values in display order. This is the default XAML content.</summary>
    public ObservableCollection<BarItem> Items { get; } = new InlineChartCollection<BarItem>();

    /// <summary>Gets or sets the legend and inspection title. An empty title uses the series number.</summary>
    public string Title
    {
        get => (string)this.GetValue(TitleProperty);
        set => this.SetValue(TitleProperty, value);
    }

    /// <summary>Gets or sets the series fill. Null uses the appearance or chart palette.</summary>
    public Brush? Fill
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(FillProperty);
        set => this.SetValue(FillProperty, value);
    }

    /// <summary>Gets or sets the default border brush for these bars.</summary>
    public Brush? Stroke
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(StrokeProperty);
        set => this.SetValue(StrokeProperty, value);
    }

    /// <summary>Gets or sets the border width. NaN inherits the appearance and zero removes the border.</summary>
    public double StrokeThickness
    {
        get => (double)this.GetValue(StrokeThicknessProperty);
        set => this.SetValue(StrokeThicknessProperty, value);
    }

    /// <summary>Gets or sets the interior opacity multiplier from zero to one. NaN inherits the appearance.</summary>
    public double FillOpacity
    {
        get => (double)this.GetValue(FillOpacityProperty);
        set => this.SetValue(FillOpacityProperty, value);
    }

    /// <summary>Gets or sets the placement of value labels.</summary>
    public ChartLabelPosition? LabelPosition
    {
        get => (ChartLabelPosition?)this.GetValue(LabelPositionProperty);
        set => this.SetValue(LabelPositionProperty, value);
    }

    /// <summary>Gets or sets the interior treatment for marks. Null inherits the chart setting.</summary>
    public ChartFillMode? FillMode
    {
        get => (ChartFillMode?)this.GetValue(FillModeProperty);
        set => this.SetValue(FillModeProperty, value);
    }

    /// <summary>Gets or sets the base appearance, including the outline pen and label formatting.</summary>
    public ChartAppearance? Appearance
    {
        get => (ChartAppearance?)this.GetValue(AppearanceProperty);
        set => this.SetValue(AppearanceProperty, value);
    }

    /// <summary>Gets or sets the optional stable series key, unique within this chart.</summary>
    public string? Key
    {
        get => (string?)this.GetValue(KeyProperty);
        set => this.SetValue(KeyProperty, value);
    }

    void IInlineChartElement.ObserveChildren(InlineChartSource source)
    {
        source.Observe(this.Items);
    }

    Action<InlineChange>? IInlineChartElement.Changed { get; set; }

    internal ChartAppearance GetAppearance()
    {
        var style = this.Appearance ?? ChartAppearance.Empty;
        var hasWidth = this.StrokeThickness is >= 0 and <= float.MaxValue;
        return style with
        {
            OutlinePen = hasWidth && style.OutlinePen is { } pen ? pen with { Thickness = null } : style.OutlinePen,
            StrokeThickness = hasWidth ? this.StrokeThickness : style.StrokeThickness,
            FillOpacity = this.FillOpacity is >= 0 and <= 1 ? this.FillOpacity : style.FillOpacity,
            FillMode = this.FillMode ?? style.FillMode,
            LabelPosition = this.LabelPosition ?? style.LabelPosition,
        };
    }
}
