// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Declares a trace directly in a LineChart.</summary>
[ContentProperty(Name = nameof(Points))]
public sealed partial class LineSeries : DependencyObject, IInlineChartElement
{
    /// <summary>Identifies the <see cref="Title"/> dependency property.</summary>
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(LineSeries), new PropertyMetadata(string.Empty, IInlineChartElement.OnValueChanged));

    /// <summary>Identifies the <see cref="Key"/> dependency property.</summary>
    public static readonly DependencyProperty KeyProperty = DependencyProperty.Register(
        nameof(Key), typeof(string), typeof(LineSeries), new PropertyMetadata(null, IInlineChartElement.OnChanged));

    /// <summary>Identifies the <see cref="Stroke"/> dependency property.</summary>
    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(LineSeries), new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="StrokeThickness"/> dependency property.</summary>
    public static readonly DependencyProperty StrokeThicknessProperty = DependencyProperty.Register(
        nameof(StrokeThickness), typeof(double), typeof(LineSeries),
        new PropertyMetadata(double.NaN, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="DashStyle"/> dependency property.</summary>
    public static readonly DependencyProperty DashStyleProperty = DependencyProperty.Register(
        nameof(DashStyle), typeof(ChartDashStyle), typeof(LineSeries), new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="Pen"/> dependency property.</summary>
    public static readonly DependencyProperty PenProperty = DependencyProperty.Register(
        nameof(Pen), typeof(ChartPen), typeof(LineSeries), new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="Fill"/> dependency property.</summary>
    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(Brush), typeof(LineSeries), new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="FillOpacity"/> dependency property.</summary>
    public static readonly DependencyProperty FillOpacityProperty = DependencyProperty.Register(
        nameof(FillOpacity), typeof(double), typeof(LineSeries), new PropertyMetadata(double.NaN, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="AreaFillMode"/> dependency property.</summary>
    public static readonly DependencyProperty AreaFillModeProperty = DependencyProperty.Register(
        nameof(AreaFillMode), typeof(ChartAreaFillMode?), typeof(LineSeries),
        new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="MarkerShape"/> dependency property.</summary>
    public static readonly DependencyProperty MarkerShapeProperty = DependencyProperty.Register(
        nameof(MarkerShape), typeof(ChartMarkerShape?), typeof(LineSeries),
        new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="MarkerSize"/> dependency property.</summary>
    public static readonly DependencyProperty MarkerSizeProperty = DependencyProperty.Register(
        nameof(MarkerSize), typeof(double), typeof(LineSeries), new PropertyMetadata(double.NaN, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="Marker"/> dependency property.</summary>
    public static readonly DependencyProperty MarkerProperty = DependencyProperty.Register(
        nameof(Marker), typeof(ChartMarker), typeof(LineSeries), new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Identifies the <see cref="Appearance"/> dependency property.</summary>
    public static readonly DependencyProperty AppearanceProperty = DependencyProperty.Register(
        nameof(Appearance), typeof(ChartAppearance), typeof(LineSeries),
        new PropertyMetadata(null, IInlineChartElement.OnAppearanceChanged));

    /// <summary>Gets the measurements for the line. This is the default XAML content.</summary>
    public ObservableCollection<LinePoint> Points { get; } = new InlineChartCollection<LinePoint>();

    /// <summary>Gets or sets the legend and inspection title. An empty title uses the series number.</summary>
    public string Title
    {
        get => (string)this.GetValue(TitleProperty);
        set => this.SetValue(TitleProperty, value);
    }

    /// <summary>Gets or sets the WinUI stroke brush. Null uses the pen or chart palette.</summary>
    public Brush? Stroke
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(StrokeProperty);
        set => this.SetValue(StrokeProperty, value);
    }

    /// <summary>Gets or sets the positive line width in effective pixels. Inherits Pen.Thickness when unset.</summary>
    public double StrokeThickness
    {
        get => (double)this.GetValue(StrokeThicknessProperty);
        set => this.SetValue(StrokeThicknessProperty, value);
    }

    /// <summary>Gets or sets the stroke pattern. Null inherits the pen pattern.</summary>
    public ChartDashStyle? DashStyle
    {
        get => (ChartDashStyle?)this.GetValue(DashStyleProperty);
        set => this.SetValue(DashStyleProperty, value);
    }

    /// <summary>Gets or sets the base line pen. Local stroke properties override its corresponding settings.</summary>
    public ChartPen? Pen
    {
        get => (ChartPen?)this.GetValue(PenProperty);
        set => this.SetValue(PenProperty, value);
    }

    /// <summary>Gets or sets the area brush. Supplying a brush enables the area unless AreaFillMode is None.</summary>
    public Brush? Fill
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(FillProperty);
        set => this.SetValue(FillProperty, value);
    }

    /// <summary>Gets or sets the area opacity multiplier from zero to one. NaN inherits the appearance.</summary>
    public double FillOpacity
    {
        get => (double)this.GetValue(FillOpacityProperty);
        set => this.SetValue(FillOpacityProperty, value);
    }

    /// <summary>Gets or sets the fill boundary. An explicit fill enables area shading unless set to None.</summary>
    public ChartAreaFillMode? AreaFillMode
    {
        get => (ChartAreaFillMode?)this.GetValue(AreaFillModeProperty);
        set => this.SetValue(AreaFillModeProperty, value);
    }

    /// <summary>Gets or sets the shape to draw at each point. Setting a shape enables markers.</summary>
    public ChartMarkerShape? MarkerShape
    {
        get => (ChartMarkerShape?)this.GetValue(MarkerShapeProperty);
        set => this.SetValue(MarkerShapeProperty, value);
    }

    /// <summary>Gets or sets the marker size in effective pixels, greater than zero and at most 48.</summary>
    public double MarkerSize
    {
        get => (double)this.GetValue(MarkerSizeProperty);
        set => this.SetValue(MarkerSizeProperty, value);
    }

    /// <summary>Gets or sets the base point marker. Use ChartMarker.None to hide markers.</summary>
    public ChartMarker? Marker
    {
        get => (ChartMarker?)this.GetValue(MarkerProperty);
        set => this.SetValue(MarkerProperty, value);
    }

    /// <summary>Gets or sets the appearance for the area and point markers.</summary>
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

    [WinRT.DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
    internal LineChartSeries CreateSnapshot(string title, string? key, LineChartPoint[] points, int[]? order)
    {
        var pen = this.Pen;
        if (this.Stroke is not null && pen is not null)
        {
            pen = pen with { Brush = null, Color = null };
        }

        if ((float)this.StrokeThickness > 0 && this.StrokeThickness <= float.MaxValue)
        {
            pen = (pen ?? ChartPen.Default) with { Thickness = this.StrokeThickness };
        }

        if (this.DashStyle is { } pattern)
        {
            pen = (pen ?? ChartPen.Default) with { DashStyle = pattern };
        }

        var marker = this.Marker;
        if (this.MarkerShape is { } shape && Enum.IsDefined(shape))
        {
            marker = (marker ?? new ChartMarker()) with { Shape = shape };
        }

        if (this.MarkerSize is > 0 and <= 48)
        {
            marker = (marker ?? new ChartMarker()) with { Size = this.MarkerSize };
        }

        var ordered = order is null ? points : Array.ConvertAll(order, i => points[i]);
        return new LineChartSeries(title, ordered, (this.Stroke as SolidColorBrush)?.Color, null, copy: false)
        {
            Key = key,
            SourcePoints = order is null ? null : points,
            SourceIndices = order,
            Pen = pen,
            StrokeBrush = this.Stroke,
            FillBrush = this.Fill,
            AreaFillMode = this.AreaFillMode,
            Marker = marker,
            Appearance = this.Appearance,
            AreaOpacity = this.FillOpacity is >= 0 and <= 1 ? this.FillOpacity : null,
        };
    }
}
