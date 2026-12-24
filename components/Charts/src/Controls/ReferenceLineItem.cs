// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Declares a numeric or time reference line in a <see cref="ChartAxis"/>.</summary>
public sealed partial class ReferenceLineItem : ChartAxisMark
{
    /// <summary>Identifies the <see cref="Value"/> dependency property.</summary>
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(ReferenceLineItem), new PropertyMetadata(double.NaN, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="Timestamp"/> dependency property.</summary>
    public static readonly DependencyProperty TimestampProperty = DependencyProperty.Register(
        nameof(Timestamp), typeof(DateTimeOffset?), typeof(ReferenceLineItem),
        new PropertyMetadata(null, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="Pen"/> dependency property.</summary>
    public static readonly DependencyProperty PenProperty = DependencyProperty.Register(
        nameof(Pen), typeof(ChartPen), typeof(ReferenceLineItem), new PropertyMetadata(null, IInlineChartElement.OnValueChanged));

    /// <summary>Gets or sets the finite coordinate on a numeric axis. Omit for a time axis.</summary>
    public double Value
    {
        get => (double)this.GetValue(ValueProperty);
        set => this.SetValue(ValueProperty, value);
    }

    /// <summary>Gets or sets the time coordinate. Omit when using Value.</summary>
    public DateTimeOffset? Timestamp
    {
        get => (DateTimeOffset?)this.GetValue(TimestampProperty);
        set => this.SetValue(TimestampProperty, value);
    }

    /// <summary>Gets or sets the line pen. Null uses the default reference line style.</summary>
    public ChartPen? Pen
    {
        get => (ChartPen?)this.GetValue(PenProperty);
        set => this.SetValue(PenProperty, value);
    }

    internal ChartReferenceLine CreateSnapshot()
    {
        return ChartMarkFactory.Line(this.Value, this.Timestamp, this.Label, this.Pen);
    }
}
