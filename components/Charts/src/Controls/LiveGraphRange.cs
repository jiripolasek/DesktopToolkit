// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Windows.Foundation.Metadata;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Defines both vertical bounds of a live graph.</summary>
[CreateFromString(MethodName = nameof(Parse))]
public sealed class LiveGraphRange
{
    /// <summary>Gets the value at the bottom of the plot.</summary>
    public double Minimum { get; }

    /// <summary>Gets the value at the top of the plot.</summary>
    public double Maximum { get; }

    /// <summary>Creates a range with finite, increasing bounds.</summary>
    public LiveGraphRange(double minimum, double maximum)
    {
        if (!IsValid(minimum, maximum))
        {
            throw new ArgumentException("Graph bounds must be finite and increasing.");
        }

        this.Minimum = minimum;
        this.Maximum = maximum;
    }

    /// <summary>Parses both graph bounds from one XAML attribute.</summary>
    /// <param name="text">Two comma-separated invariant numbers in minimum,maximum order, such as 200,400.</param>
    /// <returns>A range with finite, increasing bounds.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    /// <exception cref="FormatException">The text does not specify exactly two finite, increasing bounds.</exception>
    public static LiveGraphRange Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Split(',') is not [var lower, var upper] || ChartValueParser.NumericBounds(lower, upper) is not { } bounds)
        {
            throw new FormatException("Supply two finite, increasing graph bounds separated by a comma.");
        }

        return new LiveGraphRange(bounds.Minimum, bounds.Maximum);
    }

    private static bool IsValid(double minimum, double maximum)
    {
        return double.IsFinite(minimum) && double.IsFinite(maximum) && minimum < maximum;
    }
}
