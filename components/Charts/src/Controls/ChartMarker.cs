// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Windows.Foundation.Metadata;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Reusable overrides for a data point symbol. Unset values follow the enclosing appearance.</summary>
[CreateFromString(MethodName = nameof(Parse))]
public sealed record ChartMarker
{
    private readonly double? _size;
    private readonly ChartMarkerShape? _shape;

    internal static ChartMarker Visible { get; } = new();

    /// <summary>Hides the marker while retaining its data point for inspection.</summary>
    public static ChartMarker None { get; } = new() { IsVisible = false };

    /// <summary>Gets whether to draw the symbol.</summary>
    public bool IsVisible { get; init; } = true;

    /// <summary>Gets the shape. Null inherits the shape or uses the target default.</summary>
    public ChartMarkerShape? Shape
    {
        get => this._shape;
        init => this._shape = value is null || Enum.IsDefined(value.Value) ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>Gets the diameter or side length in effective pixels, greater than zero and at most 48.</summary>
    public double? Size
    {
        get => this._size;
        init => this._size = value is null or (> 0 and <= 48) ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>Gets the marker fill, independent of the series area and line.</summary>
    public ChartBrush? Fill { get; init; }

    /// <summary>Gets the border around the marker.</summary>
    public ChartPen? OutlinePen { get; init; }

    /// <summary>Parses a marker shape or None to hide the symbol. Names are case-insensitive.</summary>
    /// <param name="text">Circle, Square, Diamond, Triangle or None.</param>
    /// <returns>A marker with the requested shape or <see cref="None"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    /// <exception cref="FormatException">The name is unknown.</exception>
    public static ChartMarker Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Equals(nameof(None), StringComparison.OrdinalIgnoreCase))
        {
            return None;
        }

        return ChartValueParser.EnumName<ChartMarkerShape>(text) is { } shape
            ? new ChartMarker { Shape = shape }
            : throw new FormatException($"Unknown chart marker '{text}'. Use Circle, Square, Diamond, Triangle or None.");
    }

    internal ChartMarker Resolve(ChartColorSet? palette, ElementTheme theme)
    {
        return this with { Fill = this.Fill?.Resolve(palette, theme), OutlinePen = this.OutlinePen?.ResolveBrush(palette, theme), };
    }
}
