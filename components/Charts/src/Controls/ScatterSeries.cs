// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Declares a group of scatter points directly in a ScatterChart.</summary>
[ContentProperty(Name = nameof(Points))]
public sealed partial class ScatterSeries : DependencyObject, IInlineChartElement
{
    /// <summary>Identifies the <see cref="Title"/> dependency property.</summary>
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(ScatterSeries), new PropertyMetadata(string.Empty, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="Key"/> dependency property.</summary>
    public static readonly DependencyProperty KeyProperty = DependencyProperty.Register(
        nameof(Key), typeof(string), typeof(ScatterSeries), new PropertyMetadata(null, IInlineChartElement.OnChanged));

    /// <summary>Identifies the <see cref="Stroke"/> dependency property.</summary>
    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(ScatterSeries), new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="StrokeThickness"/> dependency property.</summary>
    public static readonly DependencyProperty StrokeThicknessProperty = DependencyProperty.Register(
        nameof(StrokeThickness), typeof(double), typeof(ScatterSeries),
        new PropertyMetadata(double.NaN, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="FillOpacity"/> dependency property.</summary>
    public static readonly DependencyProperty FillOpacityProperty = DependencyProperty.Register(
        nameof(FillOpacity), typeof(double), typeof(ScatterSeries),
        new PropertyMetadata(double.NaN, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="FillMode"/> dependency property.</summary>
    public static readonly DependencyProperty FillModeProperty = DependencyProperty.Register(
        nameof(FillMode), typeof(ChartFillMode?), typeof(ScatterSeries),
        new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="LabelPosition"/> dependency property.</summary>
    public static readonly DependencyProperty LabelPositionProperty = DependencyProperty.Register(
        nameof(LabelPosition), typeof(ChartLabelPosition?), typeof(ScatterSeries),
        new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="Fill"/> dependency property.</summary>
    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(Brush), typeof(ScatterSeries), new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="MarkerShape"/> dependency property.</summary>
    public static readonly DependencyProperty MarkerShapeProperty = DependencyProperty.Register(
        nameof(MarkerShape), typeof(ChartMarkerShape?), typeof(ScatterSeries),
        new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="MarkerSize"/> dependency property.</summary>
    public static readonly DependencyProperty MarkerSizeProperty = DependencyProperty.Register(
        nameof(MarkerSize), typeof(double), typeof(ScatterSeries),
        new PropertyMetadata(double.NaN, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="Marker"/> dependency property.</summary>
    public static readonly DependencyProperty MarkerProperty = DependencyProperty.Register(
        nameof(Marker), typeof(ChartMarker), typeof(ScatterSeries), new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="Appearance"/> dependency property.</summary>
    public static readonly DependencyProperty AppearanceProperty = DependencyProperty.Register(
        nameof(Appearance), typeof(ChartAppearance), typeof(ScatterSeries),
        new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Gets the points in source order. This is the default XAML content.</summary>
    public ObservableCollection<ScatterPoint> Points { get; } = new InlineChartCollection<ScatterPoint>();

    /// <summary>Gets or sets the legend and inspection title. An empty title uses the series number.</summary>
    public string Title
    {
        get => (string)this.GetValue(TitleProperty);
        set => this.SetValue(TitleProperty, value);
    }

    /// <summary>Gets or sets the WinUI brush for marker outlines.</summary>
    public Brush? Stroke
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(StrokeProperty);
        set => this.SetValue(StrokeProperty, value);
    }

    /// <summary>Gets or sets the marker outline width. NaN inherits the appearance and zero removes the outline.</summary>
    public double StrokeThickness
    {
        get => (double)this.GetValue(StrokeThicknessProperty);
        set => this.SetValue(StrokeThicknessProperty, value);
    }

    /// <summary>Gets or sets the marker fill opacity multiplier from zero to one. NaN inherits the appearance.</summary>
    public double FillOpacity
    {
        get => (double)this.GetValue(FillOpacityProperty);
        set => this.SetValue(FillOpacityProperty, value);
    }

    /// <summary>Gets or sets the interior treatment for marks. Null inherits the chart setting.</summary>
    public ChartFillMode? FillMode
    {
        get => (ChartFillMode?)this.GetValue(FillModeProperty);
        set => this.SetValue(FillModeProperty, value);
    }

    /// <summary>Gets or sets the value label placement. Null inherits the appearance.</summary>
    public ChartLabelPosition? LabelPosition
    {
        get => (ChartLabelPosition?)this.GetValue(LabelPositionProperty);
        set => this.SetValue(LabelPositionProperty, value);
    }

    /// <summary>Gets or sets the WinUI marker fill. Null inherits the marker brush or palette.</summary>
    public Brush? Fill
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(FillProperty);
        set => this.SetValue(FillProperty, value);
    }

    /// <summary>Gets or sets the marker shape. Null inherits the marker or chart setting.</summary>
    public ChartMarkerShape? MarkerShape
    {
        get => (ChartMarkerShape?)this.GetValue(MarkerShapeProperty);
        set => this.SetValue(MarkerShapeProperty, value);
    }

    /// <summary>Gets or sets the marker size in effective pixels, greater than zero and at most 48. NaN inherits the size.</summary>
    public double MarkerSize
    {
        get => (double)this.GetValue(MarkerSizeProperty);
        set => this.SetValue(MarkerSizeProperty, value);
    }

    /// <summary>Gets or sets the base marker. Use ChartMarker.None to hide the symbol.</summary>
    public ChartMarker? Marker
    {
        get => (ChartMarker?)this.GetValue(MarkerProperty);
        set => this.SetValue(MarkerProperty, value);
    }

    /// <summary>Gets or sets the base appearance for the marker and value label.</summary>
    public ChartAppearance? Appearance
    {
        get => (ChartAppearance?)this.GetValue(AppearanceProperty);
        set => this.SetValue(AppearanceProperty, value);
    }

    /// <summary>Gets or sets the optional stable series key, unique within this chart.</summary>
    public string? Key
    {
        get => (string?)this.GetValue(KeyProperty);
        set => this.SetValue(KeyProperty, value);
    }

    void IInlineChartElement.ObserveChildren(InlineChartSource source)
    {
        source.Observe(this.Points);
    }

    Action<InlineChange>? IInlineChartElement.Changed { get; set; }

    internal ChartAppearance GetAppearance()
    {
        var style = ChartAppearance.ForMarkers(this.Appearance, this.Marker) ?? ChartAppearance.Empty;
        return style.WithInlineMarker(this.MarkerShape, this.MarkerSize) with
        {
            StrokeThickness = this.StrokeThickness is >= 0 and <= float.MaxValue ? this.StrokeThickness : style.StrokeThickness,
            OutlinePen = this.StrokeThickness is >= 0 and <= float.MaxValue && style.OutlinePen is { } pen
                ? pen with { Thickness = null }
                : style.OutlinePen,
            FillOpacity = this.FillOpacity is >= 0 and <= 1 ? this.FillOpacity : style.FillOpacity,
            FillMode = this.FillMode ?? style.FillMode,
            LabelPosition = this.LabelPosition ?? style.LabelPosition,
        };
    }
}
