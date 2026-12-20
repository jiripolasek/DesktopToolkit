// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Reusable overrides for a data point symbol. Unset values follow the enclosing appearance.</summary>
public sealed record ChartMarker
{
    internal static ChartMarker Visible { get; } = new();

    private readonly double? _size;
    private readonly ChartMarkerShape? _shape;

    /// <summary>Hides the marker while retaining its data point for inspection.</summary>
    public static ChartMarker None { get; } = new() { IsVisible = false };

    /// <summary>Gets whether to draw the symbol.</summary>
    public bool IsVisible { get; init; } = true;

    /// <summary>Gets the shape. The default is a circle.</summary>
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

    internal ChartMarker Resolve(ChartColorSet? palette, ElementTheme theme) => this with
    {
        Fill = this.Fill?.Resolve(palette, theme),
        OutlinePen = this.OutlinePen?.ResolveBrush(palette, theme),
    };
}
