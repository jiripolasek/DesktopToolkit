// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Declares a single category value in an inline bar series.</summary>
public sealed partial class BarItem : DependencyObject, IInlineChartElement
{
    /// <summary>Identifies the <see cref="Label"/> dependency property.</summary>
    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
        nameof(Label), typeof(string), typeof(BarItem), new PropertyMetadata(string.Empty, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="Key"/> dependency property.</summary>
    public static readonly DependencyProperty KeyProperty = DependencyProperty.Register(
        nameof(Key), typeof(string), typeof(BarItem), new PropertyMetadata(null, IInlineChartElement.OnChanged));

    /// <summary>Identifies the <see cref="Value"/> dependency property.</summary>
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(BarItem), new PropertyMetadata(double.NaN, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="Fill"/> dependency property.</summary>
    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(Brush), typeof(BarItem), new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="Appearance"/> dependency property.</summary>
    public static readonly DependencyProperty AppearanceProperty = DependencyProperty.Register(
        nameof(Appearance), typeof(ChartAppearance), typeof(BarItem), new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Gets or sets the category label. Series share labels by position.</summary>
    public string Label
    {
        get => (string)this.GetValue(LabelProperty);
        set => this.SetValue(LabelProperty, value);
    }

    /// <summary>Gets or sets the category key. Provide a unique key at each position to preserve selection across updates.</summary>
    public string? Key
    {
        get => (string?)this.GetValue(KeyProperty);
        set => this.SetValue(KeyProperty, value);
    }

    /// <summary>Gets or sets the bar value. Omit the value or use NaN to leave a gap.</summary>
    public double Value
    {
        get => (double)this.GetValue(ValueProperty);
        set => this.SetValue(ValueProperty, value);
    }

    /// <summary>Gets or sets the fill for this bar. Null inherits the series fill.</summary>
    public Brush? Fill
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(FillProperty);
        set => this.SetValue(FillProperty, value);
    }

    /// <summary>Gets or sets the appearance of this individual bar.</summary>
    public ChartAppearance? Appearance
    {
        get => (ChartAppearance?)this.GetValue(AppearanceProperty);
        set => this.SetValue(AppearanceProperty, value);
    }

    Action<InlineChange>? IInlineChartElement.Changed { get; set; }
}
