// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Numerics;
using JPSoftworks.DesktopToolkit.Charts;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Pages;

internal static class PaletteDiagnostics
{
    internal enum Vision
    {
        Original,
        Deuteranopia,
        Protanopia,
        Tritanopia,
        Grayscale,
    }

    internal readonly record struct Sample(Color Start, Color End, Color Line, double Contrast)
    {
        public Brush Brush(Vision vision)
        {
            var start = Simulate(this.Start, vision);
            var end = Simulate(this.End, vision);
            return start == end
                ? new SolidColorBrush(start)
                : new LinearGradientBrush
                {
                    EndPoint = new(0, 1),
                    GradientStops = { new GradientStop { Color = start }, new GradientStop { Color = end, Offset = 1 } },
                };
        }
    }

    internal static Color Surface(ElementTheme theme)
    {
        byte channel = theme == ElementTheme.Dark ? (byte)32 : (byte)250;
        return Color.FromArgb(255, channel, channel, channel);
    }

    internal static Sample Read(ChartColorSet palette, int index, ElementTheme theme)
    {
        var line = palette.GetColor(index, theme);
        var start = line;
        var end = line;
        if (palette.HasGradients && palette.CreateBrush(index, theme) is LinearGradientBrush gradient)
        {
            start = gradient.GradientStops[0].Color;
            end = gradient.GradientStops[1].Color;
        }

        var surface = Surface(theme);
        var background = Luminance(Linear(surface)) + 0.05;
        return new(start, end, line, Math.Min(Contrast(start), Contrast(end)));

        double Contrast(Color color)
        {
            if (color.A < 255)
            {
                var opacity = color.A / 255d;
                byte Blend(byte channel) => (byte)Math.Round(channel * opacity + surface.R * (1 - opacity));
                color = Color.FromArgb(255, Blend(color.R), Blend(color.G), Blend(color.B));
            }

            var luminance = Luminance(Linear(color)) + 0.05;
            return Math.Max(luminance / background, background / luminance);
        }
    }

    internal static ChartColorSet Preview(ChartColorSet colors, Vision vision)
    {
        if (vision == Vision.Original)
        {
            return colors;
        }

        if (!colors.HasGradients)
        {
            return new(colors.LightColors.Select(c => Simulate(c, vision)).ToArray(), colors.DarkColors.Select(c => Simulate(c, vision)).ToArray());
        }

        var light = ReadStops(ElementTheme.Light);
        var dark = ReadStops(ElementTheme.Dark);
        return ChartPalette.CreateGradient(new(light.Start, dark.Start), new(light.End, dark.End));

        (Color[] Start, Color[] End) ReadStops(ElementTheme theme)
        {
            var stops = Enumerable.Range(0, colors.Count).Select(i => Read(colors, i, theme)).ToArray();
            return (stops.Select(s => Simulate(s.Start, vision)).ToArray(), stops.Select(s => Simulate(s.End, vision)).ToArray());
        }
    }

    internal static (int First, int Second) Closest(Sample[] samples, Vision vision)
    {
        var lines = samples.Select(item => Oklab(Simulate(item.Line, vision))).ToArray();
        var pair = (0, 1);
        var distance = float.PositiveInfinity;
        for (var i = 0; i < samples.Length; i++)
        {
            for (var j = i + 1; j < samples.Length; j++)
            {
                var current = Vector3.DistanceSquared(lines[i], lines[j]);
                if (samples[i].Line != samples[j].Line && current < distance)
                {
                    pair = (i, j);
                    distance = current;
                }
            }
        }

        return pair;
    }

    // Machado et al., 2009, severity 1.0, applied in linear RGB.
    internal static Color Simulate(Color color, Vision vision)
    {
        if (vision == Vision.Original)
        {
            return color;
        }

        var linear = Linear(color);
        var (r, g, b) = (linear.X, linear.Y, linear.Z);
        var rgb = vision switch
        {
            Vision.Deuteranopia => new Vector3(
                0.367322f * r + 0.860646f * g - 0.227968f * b,
                0.280085f * r + 0.672501f * g + 0.047413f * b,
                -0.011820f * r + 0.042940f * g + 0.968881f * b),
            Vision.Protanopia => new Vector3(
                0.152286f * r + 1.052583f * g - 0.204868f * b,
                0.114503f * r + 0.786281f * g + 0.099216f * b,
                -0.003882f * r - 0.048116f * g + 1.051998f * b),
            Vision.Tritanopia => new Vector3(
                1.255528f * r - 0.076749f * g - 0.178779f * b,
                -0.078411f * r + 0.930809f * g + 0.147602f * b,
                0.004733f * r + 0.691367f * g + 0.303900f * b),
            _ => new Vector3(Luminance(linear)),
        };
        return Color.FromArgb(color.A, Encode(rgb.X), Encode(rgb.Y), Encode(rgb.Z));

        static byte Encode(float x)
        {
            var value = x <= 0.0031308f ? 12.92f * x : 1.055f * MathF.Pow(x, 1 / 2.4f) - 0.055f;
            return (byte)MathF.Round(Math.Clamp(value, 0, 1) * 255);
        }
    }

    private static Vector3 Linear(Color color)
    {
        return new(Decode(color.R), Decode(color.G), Decode(color.B));

        static float Decode(byte channel)
        {
            var x = channel / 255f;
            return x <= 0.04045f ? x / 12.92f : MathF.Pow((x + 0.055f) / 1.055f, 2.4f);
        }
    }

    private static float Luminance(Vector3 rgb)
    {
        return Vector3.Dot(rgb, new(0.2126f, 0.7152f, 0.0722f));
    }

    private static Vector3 Oklab(Color color)
    {
        var rgb = Linear(color);
        var l = MathF.Cbrt(Vector3.Dot(rgb, new(0.41222147f, 0.53633254f, 0.05144599f)));
        var m = MathF.Cbrt(Vector3.Dot(rgb, new(0.21190350f, 0.68069955f, 0.10739696f)));
        var s = MathF.Cbrt(Vector3.Dot(rgb, new(0.08830246f, 0.28171884f, 0.62997870f)));
        return new(
            0.21045426f * l + 0.79361779f * m - 0.00407205f * s,
            1.97799850f * l - 2.42859221f * m + 0.45059371f * s,
            0.02590404f * l + 0.78277177f * m - 0.80867577f * s);
    }
}
