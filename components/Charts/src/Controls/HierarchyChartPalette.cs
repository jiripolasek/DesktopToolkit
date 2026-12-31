// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Charts;

internal static class HierarchyChartPalette
{
    public static Color Surface(ElementTheme theme)
    {
        return theme == ElementTheme.Light ? Color.FromArgb(255, 250, 250, 250) : Color.FromArgb(255, 32, 32, 32);
    }

    public static Brush CreateFill(ChartColorSet palette, int branch, ElementTheme theme, Color surface, double tint, bool horizontal)
    {
        if (palette.GetGradient(branch, theme) is not { } gradient)
        {
            return new SolidColorBrush(Blend(surface, palette.GetColor(branch, theme), tint));
        }

        // Vary depth with a white tint so warm gradients stay bright on dark surfaces.
        var weight = Math.Min(1, 0.55 + tint);
        var start = TintForLabel(gradient.Start, theme == ElementTheme.Light ? 0.68 * weight : weight);
        var end = TintForLabel(gradient.End, weight);
        return ChartColorSet.CreateGradient(start, end, horizontal);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(LinearGradientBrush))]
    public static Brush? LabelBrush(Control owner, Brush? foreground, Brush? fill)
    {
        if (fill is null || owner.ReadLocalValue(Control.ForegroundProperty) != DependencyProperty.UnsetValue)
        {
            return foreground;
        }

        var surface = Surface(owner.ActualTheme);
        Color color;
        if (fill is SolidColorBrush solid)
        {
            color = solid.Color;
        }
        else if (fill is LinearGradientBrush gradient && gradient.GradientStops.Count > 0)
        {
            var stops = gradient.GradientStops;
            var index = 0;
            while (index < stops.Count && stops[index].Offset <= 0.5)
            {
                index++;
            }

            var left = stops[Math.Max(0, index - 1)];
            var right = stops[Math.Min(index, stops.Count - 1)];
            color = left.Offset == right.Offset
                ? left.Color
                : HeatmapColorScale.Interpolate(left.Color, right.Color, (0.5 - left.Offset) / (right.Offset - left.Offset));
        }
        else
        {
            return foreground;
        }

        var background = Blend(surface, color, fill.Opacity * color.A / 255);
        return new SolidColorBrush(
            ChartColorGenerator.Luminance(background) > 0.18 ? Microsoft.UI.Colors.Black : Microsoft.UI.Colors.White);
    }

    // Many branches can resolve to the same solid color. Share brushes for this render only.
    internal sealed class SolidFills
    {
        private readonly Dictionary<Color, SolidColorBrush> _brushes = [];
        private readonly ChartColorSet _palette;
        private readonly ChartPaletteMap? _map;
        private readonly ElementTheme _theme;
        private readonly Color _surface;

        private SolidFills(Control owner, ChartColorSet palette)
        {
            this._palette = palette;
            this._map = ChartPalette.GetMap(owner);
            this._theme = owner.ActualTheme;
            this._surface = Surface(this._theme);
        }

        public static SolidFills? Create(Control owner, ChartColorSet palette)
        {
            return !palette.HasGradients && ChartPalette.GetAppearance(owner) is null
                && ChartPalette.GetFillMode(owner) != ChartFillMode.OutlineOnly && ChartPalette.GetOutlineBrush(owner) is null
                ? new SolidFills(owner, palette)
                : null;
        }

        public SolidColorBrush Get(HierarchyChartData data, int branch, int? colorIndex, double tint)
        {
            var slot = colorIndex ?? this._map?.Resolve(ChartDataPoint.SeriesKeyAt(data, branch), branch) ?? branch;
            var color = Blend(this._surface, this._palette.GetColor(slot, this._theme), tint);
            if (!this._brushes.TryGetValue(color, out var brush))
            {
                brush = new SolidColorBrush(color);
                this._brushes.Add(color, brush);
            }

            return brush;
        }
    }

    private static Color TintForLabel(Color color, double weight)
    {
        var result = Blend(Microsoft.UI.Colors.White, color, weight);
        // Leave contrast for secondary labels rendered at reduced opacity.
        while (ChartColorGenerator.Luminance(result) < 0.26)
        {
            weight -= 0.05;
            result = Blend(Microsoft.UI.Colors.White, color, weight);
        }

        return result;
    }

    public static Color Blend(Color surface, Color accent, double weight)
    {
        return Color.FromArgb(
            255, BlendChannel(surface.R, accent.R, weight), BlendChannel(surface.G, accent.G, weight),
            BlendChannel(surface.B, accent.B, weight));
    }

    private static byte BlendChannel(byte surface, byte accent, double weight)
    {
        return (byte)Math.Round(surface + (accent - surface) * weight);
    }
}
