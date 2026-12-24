// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Provides predefined and generated color sets for charts.</summary>
public static class ChartPalette
{
    /// <summary>Identifies the optional rule for measurement appearance.</summary>
    public static readonly DependencyProperty AppearanceSelectorProperty = DependencyProperty.RegisterAttached(
        "AppearanceSelector", typeof(ChartAppearanceSelector), typeof(ChartPalette), ChartProperty.Metadata(
            null, static target => target switch
            {
                CartesianChartBase => CartesianChartBase.AppearanceSelectorProperty,
                HeatmapChart => HeatmapChart.AppearanceSelectorProperty,
                _ => null,
            }));

    /// <summary>Identifies the Appearance attached property.</summary>
    public static readonly DependencyProperty AppearanceProperty = DependencyProperty.RegisterAttached(
        "Appearance", typeof(ChartAppearance), typeof(ChartPalette), ChartProperty.Metadata(
            null, static target => target switch
            {
                ChartBase => ChartBase.AppearanceProperty,
                ChartRangeBase => ChartRangeBase.AppearanceProperty,
                _ => null,
            }));

    /// <summary>Identifies the Colors attached property.</summary>
    public static readonly DependencyProperty ColorsProperty = DependencyProperty.RegisterAttached(
        "Colors", typeof(ChartColorSet), typeof(ChartPalette), ChartProperty.Metadata(
            null, static target => target switch
            {
                ChartBase => ChartBase.PaletteProperty,
                ChartRangeBase => ChartRangeBase.PaletteProperty,
                _ => null,
            }));

    /// <summary>Identifies the FillMode attached property.</summary>
    public static readonly DependencyProperty FillModeProperty = DependencyProperty.RegisterAttached(
        "FillMode", typeof(ChartFillMode), typeof(ChartPalette), ChartProperty.Metadata(
            ChartFillMode.Filled, static target => target switch
            {
                ChartBase => ChartBase.FillModeProperty,
                ChartRangeBase => ChartRangeBase.FillModeProperty,
                _ => null,
            }));

    /// <summary>Identifies the OutlineBrush attached property.</summary>
    public static readonly DependencyProperty OutlineBrushProperty = DependencyProperty.RegisterAttached(
        "OutlineBrush", typeof(SolidColorBrush), typeof(ChartPalette), ChartProperty.Metadata(
            null, static target => target switch
            {
                ChartBase => ChartBase.OutlineBrushProperty,
                ChartRangeBase => ChartRangeBase.OutlineBrushProperty,
                _ => null,
            }));

    /// <summary>Identifies the OutlineThickness attached property.</summary>
    public static readonly DependencyProperty OutlineThicknessProperty = DependencyProperty.RegisterAttached(
        "OutlineThickness", typeof(double), typeof(ChartPalette), ChartProperty.Metadata(
            1d, static target => target switch
            {
                ChartBase => ChartBase.OutlineThicknessProperty,
                ChartRangeBase => ChartRangeBase.OutlineThicknessProperty,
                _ => null,
            }));

    /// <summary>Gets the standard chart colors.</summary>
    public static ChartColorSet Default { get; } = Create(
        [0x0066B4, 0x8141B0, 0x00776F, 0xA94C17, 0xAD3168], [0x63AEF4, 0xC694F2, 0x52CBB8, 0xF6AC6C, 0xF184B1]);

    /// <summary>Gets saturated colors for distinguishing categories and series.</summary>
    public static ChartColorSet Vivid { get; } = Create(
        [0x005CC5, 0xC34813, 0x08795B, 0x8A3EC4, 0xBE3269, 0x866500], [0x67B0FF, 0xFFA363, 0x4FDBA5, 0xCF9DFF, 0xFF8BB7, 0xF0CA54]);

    /// <summary>Gets muted colors for compact dashboards.</summary>
    public static ChartColorSet Soft { get; } = Create(
        [0x4C6D94, 0x956079, 0x3D7F75, 0x966841, 0x726492, 0x637747], [0x9DB9D8, 0xCE9FB5, 0x8CBFB6, 0xCFB097, 0xB7A9D4, 0xACBC8D]);

    /// <summary>Gets colors inspired by forest, clay, water, and stone.</summary>
    public static ChartColorSet Earth { get; } = Create(
        [0x32664A, 0xAC553D, 0x2F6E91, 0x8E691D, 0x755568, 0x4D6683], [0x82BD9B, 0xF2A58D, 0x80BDE4, 0xDABC6C, 0xC99EB5, 0xA2B2C9]);

    /// <summary>Gets orange, rose, and violet gradients.</summary>
    public static ChartColorSet Sunset { get; } = new(
        start: Create([0xE66E21, 0xDF5881, 0x9D73D7], [0xFFB66B, 0xFF96AD, 0xCBA3F7]),
        end: Create([0xC04A13, 0xB32561, 0x7042AB], [0xF37A32, 0xDF5083, 0x9967D1]));

    /// <summary>Gets coral, tangerine, and teal gradients.</summary>
    public static ChartColorSet Papaya { get; } = new(
        start: Create([0xF25B67, 0xDE7423, 0x23A094], [0xFF9892, 0xFFCA73, 0x74DECA]),
        end: Create([0xCE305D, 0xC35B12, 0x05777A], [0xF7537A, 0xF89039, 0x22AAAD]));

    /// <summary>Gets five ordered activity colors, starting with a neutral color for zero.</summary>
    public static ChartColorSet ActivityGreen { get; } = new(
        [Color.FromArgb(50, 120, 128, 136), Rgb(0xADE7C2), Rgb(0x6ECC98), Rgb(0x2B9C66), Rgb(0x176D47)],
        [Color.FromArgb(50, 120, 128, 136), Rgb(0x246B4E), Rgb(0x21955F), Rgb(0x3FBD78), Rgb(0x70DF99)]);

    internal static IReadOnlyDictionary<string, ChartColorSet> BuiltIns { get; }
        = new Dictionary<string, ChartColorSet>(StringComparer.OrdinalIgnoreCase)
        {
            [nameof(Default)] = Default,
            [nameof(Vivid)] = Vivid,
            [nameof(Soft)] = Soft,
            [nameof(Earth)] = Earth,
            [nameof(Sunset)] = Sunset,
            [nameof(Papaya)] = Papaya,
            [nameof(ActivityGreen)] = ActivityGreen,
        };

    /// <summary>Gets the conditional appearance rule.</summary>
    public static ChartAppearanceSelector? GetAppearanceSelector(DependencyObject chart)
    {
        return (ChartAppearanceSelector?)chart.GetValue(AppearanceSelectorProperty);
    }

    /// <summary>Sets a rule evaluated between series defaults and explicit mark settings.</summary>
    public static void SetAppearanceSelector(DependencyObject chart, ChartAppearanceSelector? selector)
    {
        chart.SetValue(AppearanceSelectorProperty, selector);
    }

    /// <summary>Gets the default appearance for marks that support per-item overrides.</summary>
    public static ChartAppearance? GetAppearance(DependencyObject chart)
    {
        return (ChartAppearance?)chart.GetValue(AppearanceProperty);
    }

    /// <summary>Sets the default appearance. Null restores the chart's palette settings.</summary>
    public static void SetAppearance(DependencyObject chart, ChartAppearance? value)
    {
        chart.SetValue(AppearanceProperty, value);
    }

    internal static ChartAppearance Resolve(DependencyObject chart, ChartAppearance? local)
    {
        return ChartAppearance.Resolve(GetAppearance(chart), local);
    }

    /// <summary>Gets the chart palette, or null to use the control defaults.</summary>
    public static ChartColorSet? GetColors(DependencyObject chart)
    {
        return (ChartColorSet?)chart.GetValue(ColorsProperty);
    }

    /// <summary>Sets the palette for automatic chart colors. Pass null to restore the control defaults.</summary>
    public static void SetColors(DependencyObject chart, ChartColorSet? colors)
    {
        chart.SetValue(ColorsProperty, colors);
    }

    /// <summary>Gets the interior treatment for marks.</summary>
    public static ChartFillMode GetFillMode(DependencyObject chart)
    {
        return (ChartFillMode)chart.GetValue(FillModeProperty);
    }

    /// <summary>Sets the interior treatment. Defaults to Filled.</summary>
    public static void SetFillMode(DependencyObject chart, ChartFillMode value)
    {
        chart.SetValue(FillModeProperty, value);
    }

    /// <summary>Gets the optional outline for filled chart marks.</summary>
    [WinRT.DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
    public static SolidColorBrush? GetOutlineBrush(DependencyObject chart)
    {
        return (SolidColorBrush?)chart.GetValue(OutlineBrushProperty);
    }

    /// <summary>Sets the mark outline. Pass null to restore the control defaults.</summary>
    public static void SetOutlineBrush(DependencyObject chart, SolidColorBrush? brush)
    {
        chart.SetValue(OutlineBrushProperty, brush);
    }

    /// <summary>Gets the requested mark outline width in effective pixels. The default is 1.</summary>
    public static double GetOutlineThickness(DependencyObject chart)
    {
        return (double)chart.GetValue(OutlineThicknessProperty);
    }

    /// <summary>Sets the width of the optional mark outline. Nonpositive or nonfinite values disable it.</summary>
    public static void SetOutlineThickness(DependencyObject chart, double thickness)
    {
        chart.SetValue(OutlineThicknessProperty, thickness);
    }

    /// <summary>Generates opaque categorical colors using the accent hue as a starting point.</summary>
    /// <remarks>The accent's lightness is adapted to each theme. Neutral accents start at the standard blue hue.</remarks>
    public static ChartColorSet CreateFromAccent(Color accent, int count)
    {
        return ChartColorGenerator.CreateCategorical(accent, count);
    }

    /// <summary>Pairs the theme colors of two equally sized sets as gradient starts and ends.</summary>
    public static ChartColorSet CreateGradient(ChartColorSet start, ChartColorSet end)
    {
        return new(start, end);
    }

    /// <summary>Generates categorical gradients from an accent hue, with separate stops for light and dark themes.</summary>
    public static ChartColorSet CreateGradientFromAccent(Color accent, int count)
    {
        return new(
            ChartColorGenerator.CreateCategorical(accent, count, 0.65, 0.86),
            ChartColorGenerator.CreateCategorical(accent, count, 0.50, 0.70));
    }

    /// <summary>Generates an ordered lightness ramp in the accent hue, from low to high intensity.</summary>
    public static ChartColorSet CreateRamp(Color accent, int count)
    {
        return ChartColorGenerator.CreateRamp(accent, count);
    }

    internal static void RegisterCallbacks(
        DependencyObject chart,
        DependencyPropertyChangedCallback redraw,
        DependencyPropertyChangedCallback? redrawLabels = null)
    {
        chart.RegisterPropertyChangedCallback(ChartLabel.RevisionProperty, redrawLabels ?? redraw);
        chart.RegisterPropertyChangedCallback(
            chart is ChartBase ? ChartBase.InspectionFormatterProperty : ChartRangeBase.InspectionFormatterProperty, redraw);
        chart.RegisterPropertyChangedCallback(
            chart is ChartBase ? ChartBase.AutomationFormatterProperty : ChartRangeBase.AutomationFormatterProperty,
            redrawLabels ?? redraw);
        chart.RegisterPropertyChangedCallback(ColorsProperty, redraw);
        chart.RegisterPropertyChangedCallback(AppearanceProperty, redraw);
        chart.RegisterPropertyChangedCallback(AppearanceSelectorProperty, redraw);
        chart.RegisterPropertyChangedCallback(ChartSelection.UnitProperty, redraw);
        chart.RegisterPropertyChangedCallback(FillModeProperty, redraw);
        chart.RegisterPropertyChangedCallback(OutlineBrushProperty, redraw);
        chart.RegisterPropertyChangedCallback(OutlineThicknessProperty, redraw);
        chart.RegisterPropertyChangedCallback(ChartSelection.RevisionProperty, redraw);
        chart.RegisterPropertyChangedCallback(ChartSelection.SelectionEffectProperty, redraw);
        chart.RegisterPropertyChangedCallback(ChartSelection.OutlineBrushProperty, redraw);
        chart.RegisterPropertyChangedCallback(ChartSelection.OutlinePenProperty, redraw);
        chart.RegisterPropertyChangedCallback(ChartInspection.CrosshairPenProperty, redraw);
        if (chart is not LineChart)
        {
            var pending = false;
            chart.RegisterPropertyChangedCallback(
                ChartSelection.EmphasizedIndexProperty, (sender, property) =>
                {
                    if (!pending)
                    {
                        pending = sender.DispatcherQueue.TryEnqueue(() =>
                        {
                            pending = false;
                            redraw(sender, property);
                        });
                    }
                });
        }
    }

    internal static double GetHollowWidth(DependencyObject chart, bool highContrast)
    {
        var style = GetAppearance(chart);
        var width = !highContrast && (style?.FillMode ?? GetFillMode(chart)) == ChartFillMode.OutlineOnly
            ? style?.OutlineWidth ?? GetOutlineThickness(chart)
            : 0;
        return width is > 0 and <= float.MaxValue ? width : 0;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Control))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
    internal static (Brush? Brush, double Width) GetOutline(DependencyObject chart, bool highContrast)
    {
        if (highContrast || GetHollowWidth(chart, false) > 0)
        {
            return default;
        }

        var style = GetAppearance(chart);
        Brush? brush = GetOutlineBrush(chart);
        if (chart is Control owner && style is not null)
        {
            brush = style.OutlinePen?.Brush?.CreateBrush(GetEffectiveColors(owner), owner.ActualTheme)
                    ?? style.OutlineMode switch
                    {
                        ChartStrokeMode.None => null,
                        ChartStrokeMode.Contrast => new SolidColorBrush(
                            owner.ActualTheme == ElementTheme.Dark ? Microsoft.UI.Colors.White : Microsoft.UI.Colors.Black),
                        ChartStrokeMode.Background => owner.Background as SolidColorBrush
                                                      ?? new SolidColorBrush(HierarchyChartPalette.Surface(owner.ActualTheme)),
                        _ => style.OutlineColor is { } color
                            ? new SolidColorBrush(color)
                            : brush ?? (style.OutlinePen is null ? null : owner.Foreground as SolidColorBrush),
                    };
        }

        var width = style?.OutlineWidth ?? GetOutlineThickness(chart);
        return brush is not null && width is > 0 and <= float.MaxValue ? (brush, width) : default;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
    internal static (Color Color, float Width, float HollowWidth) GetCanvasOutline(DependencyObject chart, bool highContrast)
    {
        var (brush, width) = GetOutline(chart, highContrast);
        return brush is null
            ? (default, 0, (float)GetHollowWidth(chart, highContrast))
            : (brush is SolidColorBrush solid ? ChartColorSet.Fade(solid.Color, solid.Opacity) : default, (float)width, 0);
    }

    internal static void ApplyOutline(Control chart, Shape shape, bool highContrast)
    {
        var pen = highContrast ? null : GetAppearance(chart)?.OutlinePen;
        pen?.ApplyPattern(shape);
        var hollow = GetHollowWidth(chart, highContrast);
        if (hollow > 0)
        {
            shape.Stroke = pen?.Brush is { } paint ? paint.CreateBrush(GetEffectiveColors(chart), chart.ActualTheme) :
                pen?.Color is { } color ? new SolidColorBrush(color) : shape.Fill;
            shape.StrokeThickness = hollow;
            shape.Fill = null;
            return;
        }

        (shape.Stroke, shape.StrokeThickness) = GetOutline(chart, highContrast);
    }

    internal static ChartColorSet GetEffectiveColors(DependencyObject chart)
    {
        return GetAppearance(chart)?.Palette ?? GetColors(chart) ?? Default;
    }

    private static ChartColorSet Create(uint[] light, uint[] dark)
    {
        return new(Array.ConvertAll(light, Rgb), Array.ConvertAll(dark, Rgb));
    }

    private static Color Rgb(uint rgb)
    {
        return Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
    }
}
