// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Declares a pair of numeric measurements in a ScatterSeries.</summary>
public sealed partial class ScatterPoint : DependencyObject, IInlineChartElement
{
    /// <summary>Identifies the <see cref="Key"/> dependency property.</summary>
    public static readonly DependencyProperty KeyProperty = DependencyProperty.Register(
        nameof(Key), typeof(string), typeof(ScatterPoint), new PropertyMetadata(null, IInlineChartElement.OnChanged));

    /// <summary>Identifies the <see cref="Label"/> dependency property.</summary>
    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
        nameof(Label), typeof(string), typeof(ScatterPoint), new PropertyMetadata(null, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="X"/> dependency property.</summary>
    public static readonly DependencyProperty XProperty = DependencyProperty.Register(
        nameof(X), typeof(double), typeof(ScatterPoint), new PropertyMetadata(double.NaN, IInlineChartElement.OnCoordinatesChanged));

    /// <summary>Identifies the <see cref="Y"/> dependency property.</summary>
    public static readonly DependencyProperty YProperty = DependencyProperty.Register(
        nameof(Y), typeof(double), typeof(ScatterPoint), new PropertyMetadata(double.NaN, IInlineChartElement.OnCoordinatesChanged));

    /// <summary>Identifies the <see cref="Fill"/> dependency property.</summary>
    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(Brush), typeof(ScatterPoint), new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="MarkerShape"/> dependency property.</summary>
    public static readonly DependencyProperty MarkerShapeProperty = DependencyProperty.Register(
        nameof(MarkerShape), typeof(ChartMarkerShape?), typeof(ScatterPoint),
        new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="MarkerSize"/> dependency property.</summary>
    public static readonly DependencyProperty MarkerSizeProperty = DependencyProperty.Register(
        nameof(MarkerSize), typeof(double), typeof(ScatterPoint),
        new PropertyMetadata(double.NaN, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="Marker"/> dependency property.</summary>
    public static readonly DependencyProperty MarkerProperty = DependencyProperty.Register(
        nameof(Marker), typeof(ChartMarker), typeof(ScatterPoint), new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="Appearance"/> dependency property.</summary>
    public static readonly DependencyProperty AppearanceProperty = DependencyProperty.Register(
        nameof(Appearance), typeof(ChartAppearance), typeof(ScatterPoint),
        new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Gets or sets the optional label shown when inspecting the point.</summary>
    public string? Label
    {
        get => (string?)this.GetValue(LabelProperty);
        set => this.SetValue(LabelProperty, value);
    }

    /// <summary>Gets or sets the numeric X coordinate. The point needs two finite coordinates to appear.</summary>
    public double X
    {
        get => (double)this.GetValue(XProperty);
        set => this.SetValue(XProperty, value);
    }

    /// <summary>Gets or sets the numeric Y coordinate. The point needs two finite coordinates to appear.</summary>
    public double Y
    {
        get => (double)this.GetValue(YProperty);
        set => this.SetValue(YProperty, value);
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

    /// <summary>Gets or sets the optional stable point key, unique within this series.</summary>
    public string? Key
    {
        get => (string?)this.GetValue(KeyProperty);
        set => this.SetValue(KeyProperty, value);
    }

    Action<InlineChange>? IInlineChartElement.Changed { get; set; }

    internal ChartAppearance? GetAppearance()
    {
        if (this.Marker is null && this.MarkerShape is null && double.IsNaN(this.MarkerSize))
        {
            return this.Appearance;
        }

        var style = ChartAppearance.ForMarkers(this.Appearance, this.Marker) ?? ChartAppearance.Empty;
        return style.WithInlineMarker(this.MarkerShape, this.MarkerSize);
    }
}
