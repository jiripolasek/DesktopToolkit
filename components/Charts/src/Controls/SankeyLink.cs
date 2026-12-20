// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Declares a flow from the enclosing node to another node.</summary>
public sealed partial class SankeyLink : DependencyObject, IInlineChartElement
{
    /// <summary>Identifies the <see cref="Key"/> dependency property.</summary>
    public static readonly DependencyProperty KeyProperty = DependencyProperty.Register(
        nameof(Key), typeof(string), typeof(SankeyLink), new PropertyMetadata(null, IInlineChartElement.OnChanged));

    /// <summary>Identifies the <see cref="Direction"/> dependency property.</summary>
    public static readonly DependencyProperty DirectionProperty = DependencyProperty.Register(
        nameof(Direction), typeof(SankeyLinkDirection), typeof(SankeyLink),
        new PropertyMetadata(SankeyLinkDirection.Auto, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="TargetKey"/> dependency property.</summary>
    public static readonly DependencyProperty TargetKeyProperty = DependencyProperty.Register(
        nameof(TargetKey), typeof(string), typeof(SankeyLink), new PropertyMetadata(null, IInlineChartElement.OnChanged));

    /// <summary>Identifies the <see cref="Value"/> dependency property.</summary>
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(SankeyLink), new PropertyMetadata(0d, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="Fill"/> dependency property.</summary>
    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(Brush), typeof(SankeyLink), new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Gets or sets the layout direction. Defaults to Auto.</summary>
    public SankeyLinkDirection Direction
    {
        get => (SankeyLinkDirection)this.GetValue(DirectionProperty);
        set => this.SetValue(DirectionProperty, value);
    }

    /// <summary>Gets or sets the key of the receiving node.</summary>
    public string? TargetKey
    {
        get => (string?)this.GetValue(TargetKeyProperty);
        set => this.SetValue(TargetKeyProperty, value);
    }

    /// <summary>Gets or sets the nonnegative contribution.</summary>
    public double Value
    {
        get => (double)this.GetValue(ValueProperty);
        set => this.SetValue(ValueProperty, value);
    }

    /// <summary>Gets or sets the WinUI fill brush.</summary>
    public Brush? Fill
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(FillProperty);
        set => this.SetValue(FillProperty, value);
    }

    /// <summary>Gets or sets the optional stable link key, unique across the chart.</summary>
    public string? Key
    {
        get => (string?)this.GetValue(KeyProperty);
        set => this.SetValue(KeyProperty, value);
    }

    object? IInlineChartElement.Identity => (this.Key, this.TargetKey);

    Action<InlineChange>? IInlineChartElement.Changed { get; set; }
}
