// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Declares a sample column in a LiveAreaGraph.</summary>
public sealed partial class LiveSeries : DependencyObject, IInlineChartElement
{
    /// <summary>Identifies the <see cref="Title"/> dependency property.</summary>
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(LiveSeries), new PropertyMetadata(null, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="Key"/> dependency property.</summary>
    public static readonly DependencyProperty KeyProperty = DependencyProperty.Register(
        nameof(Key), typeof(string), typeof(LiveSeries), new PropertyMetadata(null, IInlineChartElement.OnChanged));

    /// <summary>Identifies the <see cref="Color"/> dependency property.</summary>
    public static readonly DependencyProperty ColorProperty = DependencyProperty.Register(
        nameof(Color), typeof(Color?), typeof(LiveSeries), new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="FillColor"/> dependency property.</summary>
    public static readonly DependencyProperty FillColorProperty = DependencyProperty.Register(
        nameof(FillColor), typeof(Color?), typeof(LiveSeries), new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="Pen"/> dependency property.</summary>
    public static readonly DependencyProperty PenProperty = DependencyProperty.Register(
        nameof(Pen), typeof(ChartPen), typeof(LiveSeries), new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="Marker"/> dependency property.</summary>
    public static readonly DependencyProperty MarkerProperty = DependencyProperty.Register(
        nameof(Marker), typeof(ChartMarker), typeof(LiveSeries), new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="Appearance"/> dependency property.</summary>
    public static readonly DependencyProperty AppearanceProperty = DependencyProperty.Register(
        nameof(Appearance), typeof(ChartAppearance), typeof(LiveSeries),
        new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Gets or sets the series name for the legend and inspection.</summary>
    public string? Title
    {
        get => (string?)this.GetValue(TitleProperty);
        set => this.SetValue(TitleProperty, value);
    }

    /// <summary>Gets or sets the edge color.</summary>
    public Color? Color
    {
        get => (Color?)this.GetValue(ColorProperty);
        set => this.SetValue(ColorProperty, value);
    }

    /// <summary>Gets or sets the area color.</summary>
    public Color? FillColor
    {
        get => (Color?)this.GetValue(FillColorProperty);
        set => this.SetValue(FillColorProperty, value);
    }

    /// <summary>Gets or sets the line pen.</summary>
    public ChartPen? Pen
    {
        get => (ChartPen?)this.GetValue(PenProperty);
        set => this.SetValue(PenProperty, value);
    }

    /// <summary>Gets or sets the marker style.</summary>
    public ChartMarker? Marker
    {
        get => (ChartMarker?)this.GetValue(MarkerProperty);
        set => this.SetValue(MarkerProperty, value);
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
