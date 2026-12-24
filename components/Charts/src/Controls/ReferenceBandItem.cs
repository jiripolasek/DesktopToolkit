// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Declares a shaded numeric or time interval in a <see cref="ChartAxis"/>.</summary>
public sealed partial class ReferenceBandItem : ChartAxisMark
{
    /// <summary>Identifies the <see cref="Start"/> dependency property.</summary>
    public static readonly DependencyProperty StartProperty = DependencyProperty.Register(
        nameof(Start), typeof(double), typeof(ReferenceBandItem), new PropertyMetadata(double.NaN, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="End"/> dependency property.</summary>
    public static readonly DependencyProperty EndProperty = DependencyProperty.Register(
        nameof(End), typeof(double), typeof(ReferenceBandItem), new PropertyMetadata(double.NaN, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="StartTimestamp"/> dependency property.</summary>
    public static readonly DependencyProperty StartTimestampProperty = DependencyProperty.Register(
        nameof(StartTimestamp), typeof(DateTimeOffset?), typeof(ReferenceBandItem),
        new PropertyMetadata(null, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="EndTimestamp"/> dependency property.</summary>
    public static readonly DependencyProperty EndTimestampProperty = DependencyProperty.Register(
        nameof(EndTimestamp), typeof(DateTimeOffset?), typeof(ReferenceBandItem),
        new PropertyMetadata(null, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="CrossMinimum"/> dependency property.</summary>
    public static readonly DependencyProperty CrossMinimumProperty = DependencyProperty.Register(
        nameof(CrossMinimum), typeof(double?), typeof(ReferenceBandItem), new PropertyMetadata(null, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="CrossMaximum"/> dependency property.</summary>
    public static readonly DependencyProperty CrossMaximumProperty = DependencyProperty.Register(
        nameof(CrossMaximum), typeof(double?), typeof(ReferenceBandItem), new PropertyMetadata(null, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="Fill"/> dependency property.</summary>
    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(Brush), typeof(ReferenceBandItem), new PropertyMetadata(null, IInlineChartElement.OnValueChanged));

    /// <summary>Gets or sets the finite start of a numeric interval.</summary>
    public double Start
    {
        get => (double)this.GetValue(StartProperty);
        set => this.SetValue(StartProperty, value);
    }

    /// <summary>Gets or sets the finite end of a numeric interval, greater than Start.</summary>
    public double End
    {
        get => (double)this.GetValue(EndProperty);
        set => this.SetValue(EndProperty, value);
    }

    /// <summary>Gets or sets the start of a time interval. Omit when using Start.</summary>
    public DateTimeOffset? StartTimestamp
    {
        get => (DateTimeOffset?)this.GetValue(StartTimestampProperty);
        set => this.SetValue(StartTimestampProperty, value);
    }

    /// <summary>Gets or sets the end of a time interval, later than StartTimestamp in UTC. Omit when using End.</summary>
    public DateTimeOffset? EndTimestamp
    {
        get => (DateTimeOffset?)this.GetValue(EndTimestampProperty);
        set => this.SetValue(EndTimestampProperty, value);
    }

    /// <summary>Gets or sets the lower bound on the perpendicular numeric axis. Omit both cross bounds for a full band.</summary>
    public double? CrossMinimum
    {
        get => (double?)this.GetValue(CrossMinimumProperty);
        set => this.SetValue(CrossMinimumProperty, value);
    }

    /// <summary>Gets or sets the upper bound on the perpendicular numeric axis, greater than CrossMinimum.</summary>
    public double? CrossMaximum
    {
        get => (double?)this.GetValue(CrossMaximumProperty);
        set => this.SetValue(CrossMaximumProperty, value);
    }

    /// <summary>Gets or sets the band fill. Null uses the chart foreground.</summary>
    public Brush? Fill
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(FillProperty);
        set => this.SetValue(FillProperty, value);
    }

    internal ChartReferenceBand CreateSnapshot()
    {
        return ChartMarkFactory.Band(
            this.Start, this.End, this.StartTimestamp, this.EndTimestamp, this.CrossMinimum, this.CrossMaximum, this.Label,
            fillBrush: this.Fill);
    }
}
