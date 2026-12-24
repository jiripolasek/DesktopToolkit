// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Base for reference lines and bands declared in a <see cref="ChartAxis"/>.</summary>
public abstract partial class ChartAxisMark : DependencyObject, IInlineChartElement
{
    /// <summary>Identifies the <see cref="IsVisible"/> dependency property.</summary>
    public static readonly DependencyProperty IsVisibleProperty = DependencyProperty.Register(
        nameof(IsVisible), typeof(bool), typeof(ChartAxisMark), new PropertyMetadata(true, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="Label"/> dependency property.</summary>
    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
        nameof(Label), typeof(string), typeof(ChartAxisMark), new PropertyMetadata(null, IInlineChartElement.OnValueChanged));

    /// <summary>Gets or sets whether to show the mark and its label. Defaults to true.</summary>
    public bool IsVisible
    {
        get => (bool)this.GetValue(IsVisibleProperty);
        set => this.SetValue(IsVisibleProperty, value);
    }

    /// <summary>Gets or sets the optional text displayed on the mark.</summary>
    public string? Label
    {
        get => (string?)this.GetValue(LabelProperty);
        set => this.SetValue(LabelProperty, value);
    }

    private protected ChartAxisMark()
    {
    }

    Action<InlineChange>? IInlineChartElement.Changed { get; set; }
}
