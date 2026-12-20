// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Declares a slice in a DoughnutGraph.</summary>
public sealed partial class DoughnutSlice : DependencyObject, IInlineChartElement
{
    /// <summary>Identifies the <see cref="Title"/> dependency property.</summary>
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(DoughnutSlice), new PropertyMetadata(null, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="Key"/> dependency property.</summary>
    public static readonly DependencyProperty KeyProperty = DependencyProperty.Register(
        nameof(Key), typeof(string), typeof(DoughnutSlice), new PropertyMetadata(null, IInlineChartElement.OnChanged));

    /// <summary>Identifies the <see cref="Value"/> dependency property.</summary>
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(DoughnutSlice), new PropertyMetadata(0d, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="Color"/> dependency property.</summary>
    public static readonly DependencyProperty ColorProperty = DependencyProperty.Register(
        nameof(Color), typeof(Color?), typeof(DoughnutSlice), new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="Offset"/> dependency property.</summary>
    public static readonly DependencyProperty OffsetProperty = DependencyProperty.Register(
        nameof(Offset), typeof(double), typeof(DoughnutSlice), new PropertyMetadata(0d, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="Appearance"/> dependency property.</summary>
    public static readonly DependencyProperty AppearanceProperty = DependencyProperty.Register(
        nameof(Appearance), typeof(ChartAppearance), typeof(DoughnutSlice),
        new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Gets or sets the series name for the legend and inspection.</summary>
    public string? Title
    {
        get => (string?)this.GetValue(TitleProperty);
        set => this.SetValue(TitleProperty, value);
    }

    /// <summary>Gets or sets the nonnegative contribution.</summary>
    public double Value
    {
        get => (double)this.GetValue(ValueProperty);
        set => this.SetValue(ValueProperty, value);
    }

    /// <summary>Gets or sets the optional color override.</summary>
    public Color? Color
    {
        get => (Color?)this.GetValue(ColorProperty);
        set => this.SetValue(ColorProperty, value);
    }

    /// <summary>Gets or sets the outward displacement in effective pixels.</summary>
    public double Offset
    {
        get => (double)this.GetValue(OffsetProperty);
        set => this.SetValue(OffsetProperty, value);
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

    Action<InlineChange>? IInlineChartElement.Changed { get; set; }
}
