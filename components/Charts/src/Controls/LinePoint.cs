// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Declares a numeric or timestamped measurement in a LineSeries.</summary>
public sealed partial class LinePoint : DependencyObject, IInlineChartElement
{
    /// <summary>Identifies the <see cref="Key"/> dependency property.</summary>
    public static readonly DependencyProperty KeyProperty = DependencyProperty.Register(
        nameof(Key), typeof(string), typeof(LinePoint), new PropertyMetadata(null, IInlineChartElement.OnChanged));

    /// <summary>Identifies the <see cref="X"/> dependency property.</summary>
    public static readonly DependencyProperty XProperty = DependencyProperty.Register(
        nameof(X), typeof(double), typeof(LinePoint), new PropertyMetadata(double.NaN, IInlineChartElement.OnChanged));

    /// <summary>Identifies the <see cref="Timestamp"/> dependency property.</summary>
    public static readonly DependencyProperty TimestampProperty = DependencyProperty.Register(
        nameof(Timestamp), typeof(DateTimeOffset?), typeof(LinePoint), new PropertyMetadata(null, IInlineChartElement.OnChanged));

    /// <summary>Identifies the <see cref="Y"/> dependency property.</summary>
    public static readonly DependencyProperty YProperty = DependencyProperty.Register(
        nameof(Y), typeof(double), typeof(LinePoint), new PropertyMetadata(double.NaN, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="Appearance"/> dependency property.</summary>
    public static readonly DependencyProperty AppearanceProperty = DependencyProperty.Register(
        nameof(Appearance), typeof(ChartAppearance), typeof(LinePoint),
        new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Gets or sets the numeric coordinate. NaN uses the zero-based position in Points.</summary>
    public double X
    {
        get => (double)this.GetValue(XProperty);
        set => this.SetValue(XProperty, value);
    }

    /// <summary>Gets or sets the time coordinate. A timestamp takes precedence over X.</summary>
    public DateTimeOffset? Timestamp
    {
        get => (DateTimeOffset?)this.GetValue(TimestampProperty);
        set => this.SetValue(TimestampProperty, value);
    }

    /// <summary>Gets or sets the measurement. Omit the value or use NaN to leave a gap.</summary>
    public double Y
    {
        get => (double)this.GetValue(YProperty);
        set => this.SetValue(YProperty, value);
    }

    /// <summary>Gets or sets appearance overrides for this point's marker.</summary>
    public ChartAppearance? Appearance
    {
        get => (ChartAppearance?)this.GetValue(AppearanceProperty);
        set => this.SetValue(AppearanceProperty, value);
    }

    /// <summary>Gets or sets the optional stable point key, unique within this series.</summary>
    public string? Key
    {
        get => (string?)this.GetValue(KeyProperty);
        set => this.SetValue(KeyProperty, value);
    }

    object IInlineChartElement.Identity => (this.Key, this.X, this.Timestamp);

    Action<InlineChange>? IInlineChartElement.Changed { get; set; }
}
