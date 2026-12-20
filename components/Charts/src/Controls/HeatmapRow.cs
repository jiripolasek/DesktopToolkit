// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Markup;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Declares a row of cells in a HeatmapChart.</summary>
[ContentProperty(Name = nameof(Cells))]
public sealed partial class HeatmapRow : DependencyObject, IInlineChartElement
{
    /// <summary>Identifies the <see cref="Label"/> dependency property.</summary>
    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
        nameof(Label), typeof(string), typeof(HeatmapRow), new PropertyMetadata(null, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="Key"/> dependency property.</summary>
    public static readonly DependencyProperty KeyProperty = DependencyProperty.Register(
        nameof(Key), typeof(string), typeof(HeatmapRow), new PropertyMetadata(null, IInlineChartElement.OnChanged));

    /// <summary>Gets the cells in declaration order. This is the default XAML content.</summary>
    public ObservableCollection<HeatmapCell> Cells { get; } = new InlineChartCollection<HeatmapCell>();

    /// <summary>Gets or sets the display label.</summary>
    public string? Label
    {
        get => (string?)this.GetValue(LabelProperty);
        set => this.SetValue(LabelProperty, value);
    }

    /// <summary>Gets or sets the stable key.</summary>
    public string? Key
    {
        get => (string?)this.GetValue(KeyProperty);
        set => this.SetValue(KeyProperty, value);
    }

    void IInlineChartElement.ObserveChildren(InlineChartSource source)
    {
        source.Observe(this.Cells);
    }

    Action<InlineChange>? IInlineChartElement.Changed { get; set; }
}
