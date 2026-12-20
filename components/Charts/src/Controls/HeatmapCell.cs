// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Declares a measurement in a HeatmapRow.</summary>
public sealed partial class HeatmapCell : DependencyObject, IInlineChartElement
{
    /// <summary>Identifies the <see cref="Value"/> dependency property.</summary>
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(HeatmapCell), new PropertyMetadata(double.NaN, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="Label"/> dependency property.</summary>
    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
        nameof(Label), typeof(string), typeof(HeatmapCell), new PropertyMetadata(null, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="Key"/> dependency property.</summary>
    public static readonly DependencyProperty KeyProperty = DependencyProperty.Register(
        nameof(Key), typeof(string), typeof(HeatmapCell), new PropertyMetadata(null, IInlineChartElement.OnChanged));

    /// <summary>Identifies the <see cref="ColumnLabel"/> dependency property.</summary>
    public static readonly DependencyProperty ColumnLabelProperty = DependencyProperty.Register(
        nameof(ColumnLabel), typeof(string), typeof(HeatmapCell), new PropertyMetadata(null, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="ColumnKey"/> dependency property.</summary>
    public static readonly DependencyProperty ColumnKeyProperty = DependencyProperty.Register(
        nameof(ColumnKey), typeof(string), typeof(HeatmapCell), new PropertyMetadata(null, IInlineChartElement.OnChanged));

    /// <summary>Identifies the <see cref="Timestamp"/> dependency property.</summary>
    public static readonly DependencyProperty TimestampProperty = DependencyProperty.Register(
        nameof(Timestamp), typeof(DateTimeOffset?), typeof(HeatmapCell), new PropertyMetadata(null, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="Color"/> dependency property.</summary>
    public static readonly DependencyProperty ColorProperty = DependencyProperty.Register(
        nameof(Color), typeof(Color?), typeof(HeatmapCell), new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="Appearance"/> dependency property.</summary>
    public static readonly DependencyProperty AppearanceProperty = DependencyProperty.Register(
        nameof(Appearance), typeof(ChartAppearance), typeof(HeatmapCell),
        new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Gets or sets the measurement. A nonfinite value leaves a gap.</summary>
    public double Value
    {
        get => (double)this.GetValue(ValueProperty);
        set => this.SetValue(ValueProperty, value);
    }

    /// <summary>Gets or sets the label for inspection and in-cell text.</summary>
    public string? Label
    {
        get => (string?)this.GetValue(LabelProperty);
        set => this.SetValue(LabelProperty, value);
    }

    /// <summary>Gets or sets the heading shared by cells in this column.</summary>
    public string? ColumnLabel
    {
        get => (string?)this.GetValue(ColumnLabelProperty);
        set => this.SetValue(ColumnLabelProperty, value);
    }

    /// <summary>Gets or sets the stable key shared by cells in this column.</summary>
    public string? ColumnKey
    {
        get => (string?)this.GetValue(ColumnKeyProperty);
        set => this.SetValue(ColumnKeyProperty, value);
    }

    /// <summary>Gets or sets the optional measurement timestamp.</summary>
    public DateTimeOffset? Timestamp
    {
        get => (DateTimeOffset?)this.GetValue(TimestampProperty);
        set => this.SetValue(TimestampProperty, value);
    }

    /// <summary>Gets or sets the optional color override.</summary>
    public Color? Color
    {
        get => (Color?)this.GetValue(ColorProperty);
        set => this.SetValue(ColorProperty, value);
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

    object IInlineChartElement.Identity => (this.Key, this.ColumnKey);

    Action<InlineChange>? IInlineChartElement.Changed { get; set; }
}
