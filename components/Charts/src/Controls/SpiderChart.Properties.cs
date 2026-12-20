// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Charts;

public sealed partial class SpiderChart
{
    /// <summary>Identifies the <see cref="AxisPresentation"/> dependency property.</summary>
    public static readonly DependencyProperty AxisPresentationProperty = DependencyProperty.Register(
        nameof(AxisPresentation), typeof(ChartAxisPresentation), typeof(SpiderChart),
        ChartProperty.Metadata(ChartAxisPresentation.Standard, static _ => ChartAxisAppearance.PresentationProperty));

    /// <summary>Identifies the <see cref="AxisLabelBrush"/> dependency property.</summary>
    public static readonly DependencyProperty AxisLabelBrushProperty = DependencyProperty.Register(
        nameof(AxisLabelBrush), typeof(Brush), typeof(SpiderChart),
        ChartProperty.Metadata(null, static _ => ChartAxisAppearance.LabelBrushProperty));

    /// <summary>Identifies the <see cref="AxisLineBrush"/> dependency property.</summary>
    public static readonly DependencyProperty AxisLineBrushProperty = DependencyProperty.Register(
        nameof(AxisLineBrush), typeof(Brush), typeof(SpiderChart),
        ChartProperty.Metadata(null, static _ => ChartAxisAppearance.LineBrushProperty));

    /// <summary>Identifies the <see cref="AxisLinePen"/> dependency property.</summary>
    public static readonly DependencyProperty AxisLinePenProperty = DependencyProperty.Register(
        nameof(AxisLinePen), typeof(ChartPen), typeof(SpiderChart),
        ChartProperty.Metadata(null, static _ => ChartAxisAppearance.LinePenProperty));

    /// <summary>Identifies the <see cref="GridLinePen"/> dependency property.</summary>
    public static readonly DependencyProperty GridLinePenProperty = DependencyProperty.Register(
        nameof(GridLinePen), typeof(ChartPen), typeof(SpiderChart),
        ChartProperty.Metadata(null, static _ => ChartAxisAppearance.GridLinePenProperty));

    /// <summary>Identifies the <see cref="CrosshairPen"/> dependency property.</summary>
    public static readonly DependencyProperty CrosshairPenProperty = DependencyProperty.Register(
        nameof(CrosshairPen), typeof(ChartPen), typeof(SpiderChart),
        ChartProperty.Metadata(null, static _ => ChartInspection.CrosshairPenProperty));

    /// <summary>Gets or sets how the axes are displayed.</summary>
    public ChartAxisPresentation AxisPresentation
    {
        get => (ChartAxisPresentation)this.GetValue(AxisPresentationProperty);
        set => this.SetValue(AxisPresentationProperty, value);
    }

    /// <summary>Gets or sets the axis label brush.</summary>
    public Brush? AxisLabelBrush
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(AxisLabelBrushProperty);
        set => this.SetValue(AxisLabelBrushProperty, value);
    }

    /// <summary>Gets or sets the default axis line brush.</summary>
    public Brush? AxisLineBrush
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(AxisLineBrushProperty);
        set => this.SetValue(AxisLineBrushProperty, value);
    }

    /// <summary>Gets or sets the pen for axis lines.</summary>
    public ChartPen? AxisLinePen
    {
        get => (ChartPen?)this.GetValue(AxisLinePenProperty);
        set => this.SetValue(AxisLinePenProperty, value);
    }

    /// <summary>Gets or sets the pen used for grid lines.</summary>
    public ChartPen? GridLinePen
    {
        get => (ChartPen?)this.GetValue(GridLinePenProperty);
        set => this.SetValue(GridLinePenProperty, value);
    }

    /// <summary>Gets or sets the pen used for inspection guides.</summary>
    public ChartPen? CrosshairPen
    {
        get => (ChartPen?)this.GetValue(CrosshairPenProperty);
        set => this.SetValue(CrosshairPenProperty, value);
    }
}
