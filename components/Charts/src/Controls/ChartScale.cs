// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Charts;

internal sealed class ChartScale
{
    private readonly double _minimum;
    private readonly double _maximum;
    private readonly double[] _ticks;

    public static ChartScale Percent { get; } = new(0, 1, (double[])[0, 0.25, 0.5, 0.75, 1]);

    public IReadOnlyList<double> Ticks => this._ticks;

    internal ReadOnlySpan<double> TickSpan => this._ticks;

    public double Minimum => this._minimum;

    public double Maximum => this._maximum;

    private ChartScale(double minimum, double maximum, double[] ticks)
    {
        this._minimum = minimum;
        this._maximum = maximum;
        this._ticks = ticks;
    }

    public bool Contains(double value)
    {
        return value >= this._minimum && value <= this._maximum;
    }

    internal static bool SameSpan(ChartScale a, ChartScale b)
    {
        var length = a.Maximum - a.Minimum;
        return double.IsFinite(length) && Math.Abs((b.Maximum - b.Minimum) - length) <= length * 1e-9;
    }

    public double Project(double value)
    {
        var span = this._maximum - this._minimum;
        var scaled = double.IsFinite(span)
            ? (value - this._minimum) / span
            : (value / 2 - this._minimum / 2) / (this._maximum / 2 - this._minimum / 2);
        if (double.IsInfinity(scaled) && double.IsFinite(span))
        {
            scaled = (value / 2 - this._minimum / 2) / (span / 2);
        }

        return Math.Clamp(scaled, -100_000, 100_000);
    }

    public double Interpolate(double fraction)
    {
        return Interpolate(this.Minimum, this.Maximum, fraction);
    }

    internal static double Interpolate(double minimum, double maximum, double fraction)
    {
        return double.IsFinite(maximum - minimum)
            ? fraction <= 0.5 ? minimum + (maximum - minimum) * fraction : maximum - (maximum - minimum) * (1 - fraction)
            : minimum * (1 - fraction) + maximum * fraction;
    }

    public double Normalize(double value)
    {
        return Normalize(value, this._minimum, this._maximum);
    }

    internal static double FillFraction(ChartAreaFillMode mode, double baseline, double minimum, double maximum)
    {
        return mode switch
        {
            ChartAreaFillMode.Minimum => 0,
            ChartAreaFillMode.Maximum => 1,
            _ => Normalize(mode == ChartAreaFillMode.Baseline && double.IsFinite(baseline) ? baseline : 0, minimum, maximum),
        };
    }

    public static double Normalize(double value, double minimum, double maximum)
    {
        if (minimum == maximum)
        {
            return 0.5;
        }

        var clamped = Math.Clamp(value, minimum, maximum);
        var span = maximum - minimum;
        return double.IsFinite(span) ? (clamped - minimum) / span : (clamped / 2 - minimum / 2) / (maximum / 2 - minimum / 2);
    }

    public static ChartScale ForBars(
        double dataMinimum,
        double dataMaximum,
        double minimum,
        double maximum,
        int intervals,
        ChartAxisBoundsMode boundsMode)
    {
        var autoMinimum = !double.IsFinite(minimum) || minimum > 0;
        var autoMaximum = !double.IsFinite(maximum) || maximum < 0;
        minimum = autoMinimum ? dataMinimum : minimum;
        maximum = autoMaximum ? dataMaximum : maximum;
        if (minimum == maximum)
        {
            maximum = 1;
        }

        var round = boundsMode != ChartAxisBoundsMode.Exact;
        return Create(minimum, maximum, intervals, autoMinimum && round, autoMaximum && round);
    }

    public static ChartScale ForLine(double minimum, double maximum, int intervals, bool roundBounds = true)
    {
        if (minimum < maximum)
        {
            return Create(minimum, maximum, intervals, roundBounds, roundBounds);
        }

        var padding = Math.Max(1, Math.Abs(minimum) * 0.05);
        return new ChartScale(
            Math.Max(-double.MaxValue, minimum - padding), Math.Min(double.MaxValue, maximum + padding), (double[])[minimum]);
    }

    internal static ChartScale ForViewport(double minimum, double maximum, int intervals)
    {
        return minimum < maximum
            ? Create(minimum, maximum, Math.Max(4, intervals), false, false, viewport: true)
            : ForLine(minimum, maximum, intervals);
    }

    public static ChartScale ForAxis(double minimum, double maximum, int intervals, ChartAxisOptions? options)
    {
        if (options?.BoundsMode == ChartAxisBoundsMode.IncludeZero)
        {
            minimum = Math.Min(0, minimum);
            maximum = Math.Max(0, maximum);
        }

        if (options?.Minimum is null && options?.Maximum is null)
        {
            return ForLine(minimum, maximum, intervals, options?.BoundsMode != ChartAxisBoundsMode.Exact);
        }

        var lower = options.Minimum ?? minimum;
        var upper = options.Maximum ?? maximum;
        if (lower >= upper)
        {
            if (options.Minimum.HasValue)
            {
                upper = Math.Min(double.MaxValue, lower + Math.Max(1, Math.Abs(lower) * 0.05));
            }
            else
            {
                lower = Math.Max(-double.MaxValue, upper - Math.Max(1, Math.Abs(upper) * 0.05));
            }
        }

        return Create(
            lower, upper, intervals, options.Minimum is null && options.BoundsMode != ChartAxisBoundsMode.Exact,
            options.Maximum is null && options.BoundsMode != ChartAxisBoundsMode.Exact);
    }

    internal static ChartScale ForScatter(double minimum, double maximum, int intervals, ChartAxisOptions? options,
        double radius, double length)
    {
        var scale = ForAxis(minimum, maximum, intervals, options);
        var padMinimum = options?.Minimum is null && scale.Normalize(minimum) * length < radius;
        var padMaximum = options?.Maximum is null && (1 - scale.Normalize(maximum)) * length < radius;
        if (options?.BoundsMode == ChartAxisBoundsMode.Exact || length <= 0 || (!padMinimum && !padMaximum))
        {
            return scale;
        }

        // Retain the rounded ticks and expand only automatic ends that lack marker clearance.
        var fraction = radius / Math.Max(radius, length - 2 * radius);
        var span = scale.Maximum - scale.Minimum;
        var margin = double.IsFinite(span) ? span * fraction : scale.Maximum * fraction - scale.Minimum * fraction;
        var lower = options?.Minimum is null
            ? Math.Min(scale.Minimum, Math.Min(minimum - margin, Math.BitDecrement(minimum)))
            : scale.Minimum;
        var upper = options?.Maximum is null
            ? Math.Max(scale.Maximum, Math.Max(maximum + margin, Math.BitIncrement(maximum)))
            : scale.Maximum;
        return new ChartScale(Math.Max(-double.MaxValue, lower), Math.Min(double.MaxValue, upper), scale._ticks);
    }

    public static ChartScale ForTime(double duration, int intervals)
    {
        return ForTime(0, duration, intervals);
    }

    public static ChartScale ForTime(double minimum, double maximum, int intervals)
    {
        if (maximum <= minimum)
        {
            return ForLine(minimum, minimum, intervals);
        }

        ReadOnlySpan<double> steps =
        [
            0.0000001, 0.000001, 0.00001, 0.0001, 0.001, 0.01, 0.1,
            1, 2, 5, 10, 15, 30, 60, 120, 300, 600, 900, 1800, 3600, 7200,
            14400, 21600, 43200, 86400, 172800, 604800, 1209600, 2419200,
        ];
        var target = (maximum - minimum) / intervals;
        foreach (var step in steps)
        {
            if (step >= target)
            {
                return CreateTicks(minimum, maximum, step, intervals);
            }
        }

        return ForLine(minimum, maximum, intervals, roundBounds: false);
    }

    private static ChartScale Create(double minimum, double maximum, int intervals, bool roundMinimum, bool roundMaximum,
        bool viewport = false)
    {
        var span = maximum - minimum;
        var roughStep = double.IsFinite(span) ? span / intervals : (maximum / intervals) - (minimum / intervals);
        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(roughStep)));
        var scaledStep = roughStep / magnitude;
        if (viewport)
        {
            // Subtracting translated bounds can move an unchanged span just over a step threshold.
            scaledStep *= 1 - 1e-9;
        }

        var step = magnitude
                   * (scaledStep switch
                   {
                       <= 1 => 1,
                       <= 2 => 2,
                       <= 2.5 => 2.5,
                       <= 5 => 5,
                       _ => 10,
                   });
        if (!double.IsFinite(step) || step <= 0)
        {
            return new ChartScale(minimum, maximum, Endpoints(minimum, maximum));
        }

        var roundedMinimum = Math.Floor(minimum / step) * step;
        var roundedMaximum = Math.Ceiling(maximum / step) * step;
        if (roundMinimum && double.IsFinite(roundedMinimum))
        {
            minimum = Math.Min(minimum, roundedMinimum);
        }

        if (roundMaximum && double.IsFinite(roundedMaximum))
        {
            maximum = Math.Max(maximum, roundedMaximum);
        }

        return CreateTicks(minimum, maximum, step, intervals, viewport);
    }

    private static ChartScale CreateTicks(double minimum, double maximum, double step, int intervals, bool viewport = false)
    {
        // The loop can emit intervals + 3 ticks in addition to the two endpoints.
        var capacity = checked(Math.Max(0, intervals) + 5);
        Span<double> ticks = capacity <= 64 ? stackalloc double[capacity] : new double[capacity];
        // A viewport moves across a fixed tick grid. Its edges need not be ticks.
        var count = 0;
        if (!viewport)
        {
            ticks[count++] = minimum;
        }

        var first = Math.Ceiling(minimum / step);
        for (var index = 0; index <= intervals + 2; index++)
        {
            var tick = (first + index) * step;
            if (tick > maximum)
            {
                break;
            }

            if (tick >= minimum && (count == 0 || tick > ticks[count - 1]))
            {
                ticks[count++] = tick;
            }
        }

        if (!viewport && ticks[count - 1] < maximum)
        {
            ticks[count++] = maximum;
        }

        return new ChartScale(minimum, maximum, count < 2 ? Endpoints(minimum, maximum) : ticks[..count].ToArray());
    }

    private static double[] Endpoints(double minimum, double maximum)
    {
        return minimum < 0 && maximum > 0 ? [minimum, 0, maximum] : [minimum, maximum];
    }
}
