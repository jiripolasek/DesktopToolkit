// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Declares a node and its outgoing links in a SankeyChart.</summary>
[ContentProperty(Name = nameof(Links))]
public sealed partial class SankeyNode : DependencyObject, IInlineChartElement
{
    /// <summary>Identifies the <see cref="Label"/> dependency property.</summary>
    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
        nameof(Label), typeof(string), typeof(SankeyNode), new PropertyMetadata(null, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="Key"/> dependency property.</summary>
    public static readonly DependencyProperty KeyProperty = DependencyProperty.Register(
        nameof(Key), typeof(string), typeof(SankeyNode), new PropertyMetadata(null, IInlineChartElement.OnChanged));

    /// <summary>Identifies the <see cref="Fill"/> dependency property.</summary>
    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(Brush), typeof(SankeyNode), new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Gets the links in declaration order. This is the default XAML content.</summary>
    public ObservableCollection<SankeyLink> Links { get; } = new InlineChartCollection<SankeyLink>();

    /// <summary>Gets or sets the display label.</summary>
    public string? Label
    {
        get => (string?)this.GetValue(LabelProperty);
        set => this.SetValue(LabelProperty, value);
    }

    /// <summary>Gets or sets the WinUI fill brush.</summary>
    public Brush? Fill
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(FillProperty);
        set => this.SetValue(FillProperty, value);
    }

    /// <summary>Gets or sets the stable key.</summary>
    public string? Key
    {
        get => (string?)this.GetValue(KeyProperty);
        set => this.SetValue(KeyProperty, value);
    }

    void IInlineChartElement.ObserveChildren(InlineChartSource source)
    {
        source.Observe(this.Links);
    }

    Action<InlineChange>? IInlineChartElement.Changed { get; set; }
}
