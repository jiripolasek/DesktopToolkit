// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation.Metadata;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>A repeating stroke pattern measured in multiples of the pen thickness.</summary>
[CreateFromString(MethodName = nameof(Parse))]
public sealed class ChartDashStyle
{
    internal static readonly ChartDashStyle Crosshair = new([3, 3]);
    internal static readonly ChartDashStyle ReferenceLine = new([4, 3]);
    internal static readonly ChartDashStyle LiveEdge = new([3, 1]);

    /// <summary>A continuous stroke.</summary>
    public static ChartDashStyle Solid { get; } = new([]);

    /// <summary>Three thicknesses of ink followed by a gap of two.</summary>
    public static ChartDashStyle Dashed { get; } = new([3, 2]);

    /// <summary>Round dots spaced two thicknesses apart.</summary>
    public static ChartDashStyle Dotted { get; } = new([0, 2], PenLineCap.Round);

    /// <summary>Alternating dashes and round dots.</summary>
    public static ChartDashStyle DashDot { get; } = new([2, 2, 0, 2], PenLineCap.Round);

    /// <summary>Each dash is followed by two round dots.</summary>
    public static ChartDashStyle DashDotDot { get; } = new([2, 2, 0, 2, 0, 2], PenLineCap.Round);

    private static Dictionary<string, ChartDashStyle> Presets { get; } = new(StringComparer.OrdinalIgnoreCase)
    {
        [nameof(Solid)] = Solid,
        [nameof(Dashed)] = Dashed,
        [nameof(Dotted)] = Dotted,
        [nameof(DashDot)] = DashDot,
        [nameof(DashDotDot)] = DashDotDot,
    };

    /// <summary>Gets the alternating dash and gap lengths. An empty list means solid.</summary>
    public IReadOnlyList<double> Dashes { get; }

    /// <summary>Gets the default cap for each dash.</summary>
    public PenLineCap DashCap { get; }

    private ChartDashStyle(double[] dashes, PenLineCap dashCap = PenLineCap.Flat)
    {
        this.Dashes = Array.AsReadOnly(dashes);
        this.DashCap = dashCap;
    }

    /// <summary>Parses a case-insensitive preset name or a list of dash and gap lengths in stroke widths.</summary>
    /// <param name="text">Solid, Dashed, Dotted, DashDot, DashDotDot or invariant numbers separated by whitespace or commas.</param>
    /// <returns>The shared preset or a custom pattern. Odd-length patterns repeat twice.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    /// <exception cref="FormatException">The name is unknown or the lengths do not form a valid <see cref="Custom"/> pattern.</exception>
    public static ChartDashStyle Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Presets.TryGetValue(text, out var preset) ? preset : ParsePattern(text);
    }

    private static ChartDashStyle ParsePattern(string text)
    {
        var lengths = new List<double>();
        foreach (var group in text.Split(',', StringSplitOptions.TrimEntries))
        {
            if (group.Length == 0)
            {
                throw new FormatException("A dash length is missing.");
            }

            foreach (var token in group.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out var length))
                {
                    throw new FormatException(
                        $"Unknown chart dash style '{text}'. Use a preset ({string.Join(", ", Presets.Keys)}) or a list of dash lengths.");
                }

                lengths.Add(length);
            }
        }

        return CreatePattern(lengths) ?? throw new FormatException("Invalid dash pattern.");
    }

    /// <summary>Copies alternating dash and gap lengths. Odd-length patterns repeat twice.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="dashes"/> is null.</exception>
    /// <exception cref="ArgumentException">The pattern is empty, all zero, or contains a negative or unrepresentable length.</exception>
    public static ChartDashStyle Custom(params double[] dashes)
    {
        ArgumentNullException.ThrowIfNull(dashes);
        return CreatePattern(dashes)
               ?? throw new ArgumentException("Supply nonnegative finite lengths with at least one positive value.", nameof(dashes));
    }

    private static ChartDashStyle? CreatePattern(IReadOnlyList<double> dashes)
    {
        if (dashes.Count == 0
            || !dashes.Any(static length => (float)length > 0)
            || dashes.Any(static length => length < 0 || !float.IsFinite((float)length)))
        {
            return null;
        }

        return new ChartDashStyle(dashes.Count % 2 == 0 ? [.. dashes] : [.. dashes, .. dashes]);
    }
}
