// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>A repeating stroke pattern measured in multiples of the pen thickness.</summary>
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

    /// <summary>Gets the alternating dash and gap lengths. An empty list means solid.</summary>
    public IReadOnlyList<double> Dashes { get; }

    /// <summary>Gets the default cap for each dash.</summary>
    public PenLineCap DashCap { get; }

    private ChartDashStyle(double[] dashes, PenLineCap dashCap = PenLineCap.Flat)
    {
        this.Dashes = Array.AsReadOnly(dashes);
        this.DashCap = dashCap;
    }

    /// <summary>Copies alternating dash and gap lengths. Odd-length patterns repeat twice.</summary>
    /// <exception cref="ArgumentException">The pattern is empty, all zero, or contains a negative or unrepresentable length.</exception>
    public static ChartDashStyle Custom(params double[] dashes)
    {
        ArgumentNullException.ThrowIfNull(dashes);
        if (dashes.Length == 0
            || !dashes.Any(static length => (float)length > 0)
            || dashes.Any(static length => length < 0 || !float.IsFinite((float)length)))
        {
            throw new ArgumentException("Supply nonnegative finite lengths with at least one positive value.", nameof(dashes));
        }

        return new ChartDashStyle(dashes.Length % 2 == 0 ? [.. dashes] : [.. dashes, .. dashes]);
    }
}
