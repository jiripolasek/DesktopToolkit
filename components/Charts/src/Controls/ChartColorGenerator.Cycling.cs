// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Charts;

internal static partial class ChartColorGenerator
{
    internal static ChartColorSet CreatePasses(ChartColorSet source)
    {
        var light = Expand(ElementTheme.Light);
        var dark = Expand(ElementTheme.Dark);
        var start = new ChartColorSet(light.Start, dark.Start);
        return source.HasGradients ? new ChartColorSet(start, new ChartColorSet(light.End, dark.End)) : start;

        (Color[] Start, Color[] End) Expand(ElementTheme theme)
        {
            var count = source.Count;
            var starts = new Color[count * 3];
            var ends = source.HasGradients ? new Color[count * 3] : starts;
            for (var index = 0; index < count; index++)
            {
                var solid = source.GetColor(index, theme);
                var (start, end) = source.GetGradient(index, theme) ?? (solid, solid);
                starts[index] = start;
                ends[index] = end;
                var (second, third) = Variations(start, end, theme == ElementTheme.Dark);
                (starts[index + count], ends[index + count]) = second;
                (starts[index + 2 * count], ends[index + 2 * count]) = third;
            }

            return (starts, ends);
        }
    }

    private static ((Color, Color) Second, (Color, Color) Third) Variations(Color start, Color end, bool dark)
    {
        const double Step = 0.13;
        var direction = dark ? Step : -Step;
        var first = ToOklch(start);
        var last = ToOklch(end);
        var gap = (first.Lightness - last.Lightness) * 0.55;
        var second = Shift(direction);
        var third = Shift(-direction);

        // Split the longer interval if the surface leaves too little room for the third pass.
        var distance = Distance(third);
        if (distance < Step * 0.48)
        {
            var far = Shift(direction * 2);
            var half = Distance(far) / 2;
            if (half > distance && half > 0.04)
            {
                return (Shift(dark ? half : -half), far);
            }
        }

        return (second, third);

        double Distance((Color Start, Color End) pair)
        {
            return Math.Abs(ToOklch(dark ? pair.Start : pair.End).Lightness - (dark ? first : last).Lightness);
        }

        (Color, Color) Shift(double offset)
        {
            var a = ContrastLimited(first, offset, dark);
            if (start == end)
            {
                var solid = FromOklch(a, first.Chroma, first.Hue);
                return (solid, solid);
            }

            var b = ContrastLimited(last, offset, dark);
            if (a - b < gap)
            {
                if (offset > 0)
                {
                    b = a - gap;
                }
                else
                {
                    a = b + gap;
                }
            }

            return (FromOklch(a, first.Chroma, first.Hue), FromOklch(b, last.Chroma, last.Hue));
        }
    }

    private static double ContrastLimited((double Lightness, double Hue, double Chroma) color, double offset, bool dark)
    {
        var surface = dark ? (byte)32 : (byte)250;
        var background = ToLinear(surface) + 0.05;
        var target = Math.Clamp(color.Lightness + offset, 0.2, 0.95);
        if (HasContrast(target))
        {
            return target;
        }

        var safe = color.Lightness;
        for (var iteration = 0; iteration < 12; iteration++)
        {
            var mid = (safe + target) / 2;
            if (HasContrast(mid))
            {
                safe = mid;
            }
            else
            {
                target = mid;
            }
        }

        return safe;

        bool HasContrast(double level)
        {
            var foreground = Luminance(FromOklch(level, color.Chroma, color.Hue)) + 0.05;
            return dark ? foreground >= 3 * background : background >= 3 * foreground;
        }
    }
}
