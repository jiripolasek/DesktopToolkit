// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Declares an event on a line or scatter chart. Supply a label and either X or Timestamp.</summary>
public sealed partial class MilestoneItem : DependencyObject, IInlineChartElement
{
    /// <summary>Identifies the <see cref="IsVisible"/> dependency property.</summary>
    public static readonly DependencyProperty IsVisibleProperty = DependencyProperty.Register(
        nameof(IsVisible), typeof(bool), typeof(MilestoneItem), new PropertyMetadata(true, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="X"/> dependency property.</summary>
    public static readonly DependencyProperty XProperty = DependencyProperty.Register(
        nameof(X), typeof(double), typeof(MilestoneItem), new PropertyMetadata(double.NaN, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="Timestamp"/> dependency property.</summary>
    public static readonly DependencyProperty TimestampProperty = DependencyProperty.Register(
        nameof(Timestamp), typeof(DateTimeOffset?), typeof(MilestoneItem), new PropertyMetadata(null, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="Y"/> dependency property.</summary>
    public static readonly DependencyProperty YProperty = DependencyProperty.Register(
        nameof(Y), typeof(double?), typeof(MilestoneItem), new PropertyMetadata(null, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="Label"/> dependency property.</summary>
    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
        nameof(Label), typeof(string), typeof(MilestoneItem), new PropertyMetadata(string.Empty, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="Marker"/> dependency property.</summary>
    public static readonly DependencyProperty MarkerProperty = DependencyProperty.Register(
        nameof(Marker), typeof(ChartMarker), typeof(MilestoneItem), new PropertyMetadata(null, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="Fill"/> dependency property.</summary>
    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(Brush), typeof(MilestoneItem), new PropertyMetadata(null, IInlineChartElement.OnValueChanged));

    /// <summary>Gets or sets whether to show the milestone and its label. Defaults to true.</summary>
    public bool IsVisible
    {
        get => (bool)this.GetValue(IsVisibleProperty);
        set => this.SetValue(IsVisibleProperty, value);
    }

    /// <summary>Gets or sets the finite numeric X coordinate. Omit for a time axis.</summary>
    public double X
    {
        get => (double)this.GetValue(XProperty);
        set => this.SetValue(XProperty, value);
    }

    /// <summary>Gets or sets the time coordinate. Omit when using X.</summary>
    public DateTimeOffset? Timestamp
    {
        get => (DateTimeOffset?)this.GetValue(TimestampProperty);
        set => this.SetValue(TimestampProperty, value);
    }

    /// <summary>Gets or sets the finite Y coordinate. Null places the event at the top of the plot.</summary>
    public double? Y
    {
        get => (double?)this.GetValue(YProperty);
        set => this.SetValue(YProperty, value);
    }

    /// <summary>Gets or sets the required nonblank event label.</summary>
    public string Label
    {
        get => (string)this.GetValue(LabelProperty);
        set => this.SetValue(LabelProperty, value);
    }

    /// <summary>Gets or sets the marker style. Null uses the default milestone symbol.</summary>
    public ChartMarker? Marker
    {
        get => (ChartMarker?)this.GetValue(MarkerProperty);
        set => this.SetValue(MarkerProperty, value);
    }

    /// <summary>Gets or sets the default outline brush. Null uses the chart foreground.</summary>
    /// <remarks>Without Y, this also paints the symbol and stem. With Y, set <see cref="ChartMarker.Fill"/> on Marker to fill the point.</remarks>
    public Brush? Fill
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(FillProperty);
        set => this.SetValue(FillProperty, value);
    }

    Action<InlineChange>? IInlineChartElement.Changed { get; set; }

    internal ChartMilestone CreateSnapshot()
    {
        return ChartMarkFactory.Milestone(this.X, this.Timestamp, this.Label, this.Y, this.Marker, brush: this.Fill);
    }
}
