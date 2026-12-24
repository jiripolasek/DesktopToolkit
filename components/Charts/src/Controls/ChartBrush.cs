// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Brushes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.Foundation.Metadata;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>A color at a position along a chart gradient.</summary>
public readonly struct ChartGradientStop
{
    /// <summary>Gets the position from zero to one.</summary>
    public double Offset { get; }

    /// <summary>Gets the color at this position.</summary>
    public Color Color { get; }

    /// <summary>Creates a stop at a finite position from zero to one.</summary>
    public ChartGradientStop(double offset, Color color)
    {
        this.Offset = offset is >= 0 and <= 1 ? offset : throw new ArgumentOutOfRangeException(nameof(offset));
        this.Color = color;
    }
}

/// <summary>Reusable fill or stroke paint, independent of the UI thread and drawing device.</summary>
[CreateFromString(MethodName = nameof(Parse))]
public sealed record ChartBrush
{
    private readonly double _opacity = 1;

    private readonly Point _startPoint;
    private readonly Point _endPoint = new(0, 1);

    /// <summary>Gets the solid color, or null for a gradient or palette reference.</summary>
    public Color? Color { get; private init; }

    /// <summary>Gets the ordered stops for an explicit linear gradient.</summary>
    public IReadOnlyList<ChartGradientStop> GradientStops { get; private init; } = Array.Empty<ChartGradientStop>();

    /// <summary>Gets the palette entry, or null for explicit colors.</summary>
    public int? PaletteIndex { get; private init; }

    /// <summary>Gets the explicit palette. Null uses the target's effective palette.</summary>
    public ChartColorSet? Palette { get; private init; }

    /// <summary>Gets the relative gradient origin. Defaults to the top left.</summary>
    public Point StartPoint
    {
        get => this._startPoint;
        init => this._startPoint = ValidatePoint(value);
    }

    /// <summary>Gets the relative gradient destination. Defaults to the bottom left.</summary>
    public Point EndPoint
    {
        get => this._endPoint;
        init => this._endPoint = ValidatePoint(value);
    }

    /// <summary>Gets the opacity multiplier from zero to one, applied to all colors.</summary>
    public double Opacity
    {
        get => this._opacity;
        init => this._opacity = value is >= 0 and <= 1 ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    internal Color RepresentativeColor => ChartColorSet.Fade(this.Color ?? this.GradientStops[0].Color, this.Opacity);

    internal bool IsVisible => this.Opacity > 0 && (this.Color is { A: > 0 } || this.GradientStops.Any(static stop => stop.Color.A > 0));

    private ChartBrush()
    {
    }

    private static Point ValidatePoint(Point value)
    {
        return double.IsFinite(value.X) && double.IsFinite(value.Y) ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>Parses a WinUI XAML color on the UI thread.</summary>
    /// <param name="text">A color name or color value such as Teal, #299AB3 or #80299AB3.</param>
    /// <returns>A solid chart brush that preserves the color's alpha channel.</returns>
    /// <remarks>Use <see cref="Solid"/> with an existing color on any thread.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    /// <exception cref="FormatException">WinUI cannot convert the text to a color.</exception>
    /// <exception cref="System.Runtime.InteropServices.COMException">The call is made outside the WinUI thread.</exception>
    public static ChartBrush Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        try
        {
            return Solid((Color)XamlBindingHelper.ConvertValue(typeof(Color), text));
        }
        catch (ArgumentException error)
        {
            throw new FormatException($"Invalid XAML color '{text}'.", error);
        }
    }

    /// <summary>Creates a solid brush.</summary>
    public static ChartBrush Solid(Color color)
    {
        return new() { Color = color };
    }

    /// <summary>Creates a gradient between two colors.</summary>
    public static ChartBrush LinearGradient(Color start, Color end)
    {
        return LinearGradient([new(0, start), new(1, end)]);
    }

    /// <summary>Copies two or more stops in nondecreasing order. Equal offsets form a hard edge.</summary>
    public static ChartBrush LinearGradient(ChartGradientStop[] stops)
    {
        ArgumentNullException.ThrowIfNull(stops);
        if (stops.Length < 2)
        {
            throw new ArgumentException("Supply at least two gradient stops.", nameof(stops));
        }

        var copy = (ChartGradientStop[])stops.Clone();
        for (var i = 1; i < copy.Length; i++)
        {
            if (copy[i].Offset < copy[i - 1].Offset)
            {
                throw new ArgumentException("Supply stops in ascending order.", nameof(stops));
            }
        }

        return new ChartBrush { GradientStops = Array.AsReadOnly(copy) };
    }

    /// <summary>References a theme-aware palette entry. Indices cycle through the palette.</summary>
    public static ChartBrush FromPalette(int index, ChartColorSet? palette = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        return new ChartBrush { PaletteIndex = index, Palette = palette };
    }

    internal ChartBrush Resolve(ChartColorSet? palette, ElementTheme theme)
    {
        if (this.PaletteIndex is not int index)
        {
            return this;
        }

        var colors = this.Palette ?? palette ?? ChartPalette.Default;
        var brush = colors.GetGradient(index, theme) is { } gradient
            ? LinearGradient(gradient.Start, gradient.End)
            : Solid(colors.GetColor(index, theme));
        return brush with { StartPoint = this.StartPoint, EndPoint = this.EndPoint, Opacity = this.Opacity };
    }

    /// <summary>Creates a new WinUI brush on the UI thread using the target's palette and theme.</summary>
    public Brush CreateBrush(ChartColorSet? palette = null, ElementTheme theme = ElementTheme.Default)
    {
        var brush = this.Resolve(palette, theme);
        if (brush.Color is { } color)
        {
            return new SolidColorBrush(color) { Opacity = brush.Opacity };
        }

        var gradient = new LinearGradientBrush { StartPoint = brush.StartPoint, EndPoint = brush.EndPoint, Opacity = brush.Opacity, };
        foreach (var stop in brush.GradientStops)
        {
            gradient.GradientStops.Add(new GradientStop { Offset = stop.Offset, Color = stop.Color });
        }

        return gradient;
    }

    // Only resolved brushes cross into the drawing callbacks.
    internal ICanvasBrush CreateCanvasBrush(ICanvasResourceCreator device, Rect bounds, double opacity = 1)
    {
        if (this.Color is { } color)
        {
            return new CanvasSolidColorBrush(device, color) { Opacity = (float)(this.Opacity * opacity) };
        }

        var stops = new CanvasGradientStop[this.GradientStops.Count];
        for (var i = 0; i < stops.Length; i++)
        {
            var stop = this.GradientStops[i];
            stops[i] = new CanvasGradientStop { Position = (float)stop.Offset, Color = stop.Color };
        }

        Vector2 Map(Point point)
        {
            return new((float)(bounds.X + point.X * bounds.Width), (float)(bounds.Y + point.Y * bounds.Height));
        }

        return new CanvasLinearGradientBrush(device, stops)
        {
            StartPoint = Map(this.StartPoint), EndPoint = Map(this.EndPoint), Opacity = (float)(this.Opacity * opacity),
        };
    }
}
