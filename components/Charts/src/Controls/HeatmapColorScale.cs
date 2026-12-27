// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Associates a numeric value with a heatmap color.</summary>
public readonly record struct HeatmapColorStop(double Value, Color Color);

/// <summary>Maps finite measurements to continuous colors or discrete color bands.</summary>
public sealed class HeatmapColorScale
{
    private readonly HeatmapColorStop[] _stops;
    private readonly (HeatmapColorScale Light, HeatmapColorScale Dark)? _variants;

    /// <summary>Gets ascending stops. A themed scale exposes its light stops until resolved with <see cref="ForTheme"/>.</summary>
    public IReadOnlyList<HeatmapColorStop> Stops { get; }

    /// <summary>Gets the interpolation between color stops.</summary>
    public ChartColorInterpolationMode Interpolation { get; }

    /// <summary>Copies stops in ascending order. In stepped mode each stop starts a band.</summary>
    public HeatmapColorScale(HeatmapColorStop[] stops, ChartColorInterpolationMode interpolation = ChartColorInterpolationMode.Linear)
    {
        ArgumentNullException.ThrowIfNull(stops);
        if (stops.Length == 0)
        {
            throw new ArgumentException("Supply at least one color stop.", nameof(stops));
        }

        this._stops = (HeatmapColorStop[])stops.Clone();
        for (var index = 0; index < this._stops.Length; index++)
        {
            if (!double.IsFinite(this._stops[index].Value) || (index > 0 && this._stops[index].Value <= this._stops[index - 1].Value))
            {
                throw new ArgumentException("Stop values must be finite and strictly increasing.", nameof(stops));
            }
        }

        this.Stops = Array.AsReadOnly(this._stops);
        this.Interpolation = Enum.IsDefined(interpolation) ? interpolation : throw new ArgumentOutOfRangeException(nameof(interpolation));
    }

    private HeatmapColorScale(HeatmapColorScale light, HeatmapColorScale dark)
    {
        this._variants = (light, dark);
        this._stops = light._stops;
        this.Stops = light.Stops;
        this.Interpolation = light.Interpolation;
    }

    /// <summary>Returns a fixed snapshot for the requested theme. Default uses light. Fixed scales return themselves.</summary>
    public HeatmapColorScale ForTheme(ElementTheme theme)
    {
        return this._variants is { } variants ? theme == ElementTheme.Dark ? variants.Dark : variants.Light : this;
    }

    /// <summary>Pairs ascending values with both theme variants. Each chart resolves the scale using its actual theme.</summary>
    /// <remarks>Supply one finite value per color. In stepped mode each value starts a band.</remarks>
    public static HeatmapColorScale FromThemedPalette(
        ChartColorSet colors,
        double[] values,
        ChartColorInterpolationMode interpolation = ChartColorInterpolationMode.Linear)
    {
        return new(
            FromPalette(colors, values, ElementTheme.Light, interpolation),
            FromPalette(colors, values, ElementTheme.Dark, interpolation));
    }

    /// <summary>Spreads at least two ordered colors evenly over a finite increasing range in both themes.</summary>
    public static HeatmapColorScale Sequential(
        ChartColorSet colors,
        double minimum,
        double maximum,
        ChartColorInterpolationMode interpolation = ChartColorInterpolationMode.Linear)
    {
        ArgumentNullException.ThrowIfNull(colors);
        if (colors.Count < 2)
        {
            throw new ArgumentException("Supply at least two colors.", nameof(colors));
        }

        var values = new double[colors.Count];
        for (var index = 0; index < values.Length; index++)
        {
            values[index] = ChartScale.Interpolate(minimum, maximum, (double)index / (values.Length - 1));
        }

        return FromThemedPalette(colors, values, interpolation);
    }

    /// <summary>Places the middle color at the midpoint and spaces the other colors evenly on each side in both themes.</summary>
    /// <remarks>Use an odd number of colors (at least three) and finite, strictly increasing bounds and midpoint.</remarks>
    public static HeatmapColorScale Diverging(
        ChartColorSet colors,
        double minimum,
        double midpoint,
        double maximum,
        ChartColorInterpolationMode interpolation = ChartColorInterpolationMode.Linear)
    {
        ArgumentNullException.ThrowIfNull(colors);
        if (colors.Count < 3 || colors.Count % 2 == 0)
        {
            throw new ArgumentException("Supply an odd number of at least three colors.", nameof(colors));
        }

        var values = new double[colors.Count];
        var middle = colors.Count / 2;
        for (var index = 0; index < middle; index++)
        {
            var fraction = (double)index / middle;
            values[index] = ChartScale.Interpolate(minimum, midpoint, fraction);
            values[middle + index] = ChartScale.Interpolate(midpoint, maximum, fraction);
        }

        values[^1] = maximum;
        return FromThemedPalette(colors, values, interpolation);
    }

    /// <summary>Pairs an ordered color set with the same number of ascending stop values.</summary>
    /// <remarks>Pass the chart's ActualTheme and recreate the scale when its theme changes.</remarks>
    public static HeatmapColorScale FromPalette(
        ChartColorSet colors,
        double[] values,
        ElementTheme theme = ElementTheme.Default,
        ChartColorInterpolationMode interpolation = ChartColorInterpolationMode.Linear)
    {
        ArgumentNullException.ThrowIfNull(colors);
        ArgumentNullException.ThrowIfNull(values);
        if (values.Length != colors.Count)
        {
            throw new ArgumentException("Supply one stop value per palette color.", nameof(values));
        }

        var stops = new HeatmapColorStop[values.Length];
        for (var index = 0; index < stops.Length; index++)
        {
            stops[index] = new HeatmapColorStop(values[index], colors.GetColor(index, theme));
        }

        return new HeatmapColorScale(stops, interpolation);
    }

    /// <summary>Gets the color for a measurement, clamped to the available stops. Unresolved themed scales use light colors.</summary>
    public Color GetColor(double value)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(nameof(value));
        }

        if (value <= this._stops[0].Value)
        {
            return this._stops[0].Color;
        }

        var low = 0;
        var high = this._stops.Length - 1;
        while (high - low > 1)
        {
            var mid = low + (high - low) / 2;
            if (this._stops[mid].Value <= value)
            {
                low = mid;
            }
            else
            {
                high = mid;
            }
        }

        var left = this._stops[low];
        var right = this._stops[high];
        if (value >= right.Value)
        {
            return right.Color;
        }

        var amount = ChartScale.Normalize(value, left.Value, right.Value);
        return this.Interpolation switch
        {
            ChartColorInterpolationMode.Stepped => left.Color,
            ChartColorInterpolationMode.Nearest => amount < 0.5 ? left.Color : right.Color,
            _ => Interpolate(left.Color, right.Color, amount),
        };
    }

    internal static Color Interpolate(Color low, Color high, double fraction)
    {
        return Color.FromArgb(
            Mix(low.A, high.A, fraction), Mix(low.R, high.R, fraction), Mix(low.G, high.G, fraction), Mix(low.B, high.B, fraction));
    }

    private static byte Mix(byte low, byte high, double fraction)
    {
        return (byte)Math.Round(low + (high - low) * fraction);
    }
}
