// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.Foundation.Metadata;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>An ordered set of colors with corresponding light and dark variants.</summary>
[CreateFromString(MethodName = nameof(Parse))]
public sealed class ChartColorSet
{
    private readonly (ChartColorSet Start, ChartColorSet End)? _gradient;
    private readonly Lazy<ChartColorSet>? _passes;
    private readonly ChartColorSet? _original;

    internal ChartColorSet Repeating => this._original ?? this;

    /// <summary>Gets the colors for a light background.</summary>
    public IReadOnlyList<Color> LightColors { get; }

    /// <summary>Gets the matching colors for a dark background.</summary>
    public IReadOnlyList<Color> DarkColors { get; }

    /// <summary>Gets the number of base colors in each theme, excluding adaptive variations.</summary>
    public int Count => this.LightColors.Count;

    /// <summary>Gets whether each entry has two gradient stops.</summary>
    public bool HasGradients => this._gradient.HasValue;

    /// <summary>Copies a color set to use in both themes.</summary>
    public ChartColorSet(Color[] colors)
        : this(colors, colors)
    {
    }

    /// <summary>Copies paired theme variants. Both arrays must have the same nonzero length.</summary>
    public ChartColorSet(Color[] lightColors, Color[] darkColors)
    {
        ArgumentNullException.ThrowIfNull(lightColors);
        ArgumentNullException.ThrowIfNull(darkColors);
        if (lightColors.Length == 0 || darkColors.Length != lightColors.Length)
        {
            throw new ArgumentException("Supply the same nonzero number of colors for each theme.");
        }

        var light = Array.AsReadOnly((Color[])lightColors.Clone());
        this.LightColors = light;
        this.DarkColors = ReferenceEquals(lightColors, darkColors) ? light : Array.AsReadOnly((Color[])darkColors.Clone());
    }

    internal ChartColorSet(ChartColorSet start, ChartColorSet end)
    {
        ArgumentNullException.ThrowIfNull(start);
        ArgumentNullException.ThrowIfNull(end);
        if (start.Count != end.Count)
        {
            throw new ArgumentException("Supply the same number of start and end colors.");
        }

        this._gradient = (start, end);
        this.LightColors = end.LightColors;
        this.DarkColors = start.DarkColors;
    }

    internal ChartColorSet(ChartColorSet original)
    {
        this._original = original;
        this._gradient = original._gradient;
        this.LightColors = original.LightColors;
        this.DarkColors = original.DarkColors;
        this._passes = new(() => ChartColorGenerator.CreatePasses(original));
    }

    /// <summary>Looks up a built-in palette by its case-insensitive XAML name.</summary>
    /// <param name="text">The name of a preset on <see cref="ChartPalette"/>.</param>
    /// <returns>The shared light and dark colors from <see cref="ChartPalette"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    /// <exception cref="FormatException">The name does not match a built-in palette.</exception>
    public static ChartColorSet Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return ChartPalette.BuiltIns.TryGetValue(text, out var palette)
            ? palette
            : throw new FormatException(
                $"Unknown chart palette '{text}'. Use a built-in palette ({string.Join(", ", ChartPalette.BuiltIns.Keys)}).");
    }

    internal (Color Start, Color End)? GetGradient(int index, ElementTheme theme)
    {
        if (this._gradient is not { } gradient)
        {
            return null;
        }

        ArgumentOutOfRangeException.ThrowIfNegative(index);
        if (index >= this.Count && this._passes is not null)
        {
            return this._passes.Value.GetGradient(index, theme);
        }

        var slot = index % this.Count;
        return (gradient.Start.GetColor(slot, theme), gradient.End.GetColor(slot, theme));
    }

    /// <summary>Creates a solid or gradient brush on the UI thread, cycling through the entries.</summary>
    /// <remarks>Gradients run top to bottom unless horizontal is true. Pass the chart's ActualTheme.</remarks>
    public Brush CreateBrush(int index, ElementTheme theme = ElementTheme.Default, bool horizontal = false)
    {
        return this.GetGradient(index, theme) is { } gradient
            ? CreateGradient(gradient.Start, gradient.End, horizontal)
            : new SolidColorBrush(this.GetColor(index, theme));
    }

    internal (Color Start, Color End)? GetAreaGradient(int index, ElementTheme theme, bool stacked = false)
    {
        if (this.GetGradient(index, theme) is not { } gradient)
        {
            return null;
        }

        return (Fade(gradient.Start, stacked ? 0.70 : 0.38), Fade(gradient.End, stacked ? 0.40 : 0.06));
    }

    internal static Color Fade(Color color, double opacity)
    {
        return Color.FromArgb((byte)(color.A * opacity), color.R, color.G, color.B);
    }

    internal static LinearGradientBrush CreateGradient(Color start, Color end, bool horizontal)
    {
        return new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = horizontal ? new Point(1, 0) : new Point(0, 1),
            GradientStops = { new GradientStop { Offset = 0, Color = start }, new GradientStop { Offset = 1, Color = end }, },
        };
    }

    /// <summary>Gets the solid color at the specified index, cycling through the set as needed.</summary>
    /// <remarks>
    /// Pass the chart's ActualTheme. Default selects the light variant.
    /// Gradient palettes use the deeper endpoint in light mode and the brighter endpoint in dark mode.
    /// Built-in categorical palettes repeat after three passes. Use index % Count for an exact repeat.
    /// Ordered, generated and caller-supplied palettes always repeat after one pass.
    /// </remarks>
    public Color GetColor(int index, ElementTheme theme = ElementTheme.Default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        if (index >= this.Count && this._passes is not null)
        {
            return this._passes.Value.GetColor(index, theme);
        }

        return (theme == ElementTheme.Dark ? this.DarkColors : this.LightColors)[index % this.Count];
    }
}
