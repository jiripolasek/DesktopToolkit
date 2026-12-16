// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Chooses the permanent border around a filled mark.</summary>
public enum ChartStrokeMode
{
    /// <summary>Suppress the border.</summary>
    None,

    /// <summary>Use the series color or gradient.</summary>
    SeriesColor,

    /// <summary>Use a contrasting theme color.</summary>
    Contrast,

    /// <summary>Use the chart background or the theme surface.</summary>
    Background,

    /// <summary>Use StrokeColor.</summary>
    Custom,
}

/// <summary>Optional appearance overrides. An unset property inherits its enclosing value.</summary>
public sealed record ChartAppearance
{
    /// <summary>Gets the shape of the data marker. Lines show markers only when configured.</summary>
    public ChartMarkerShape? MarkerShape { get; init; }

    /// <summary>Gets the marker diameter in effective pixels.</summary>
    public double? MarkerSize
    {
        get => this._markerSize;
        init => this._markerSize = value is null or (> 0 and <= 48) ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>Gets the position of value labels relative to each mark.</summary>
    public ChartLabelPosition? LabelPosition { get; init; }

    private readonly double? _markerSize;
    private double? _fillOpacity;
    private double? _strokeThickness;
    private int? _paletteIndex;

    /// <summary>Gets the palette for this series or branch and its descendants.</summary>
    public ChartColorSet? Palette { get; init; }

    /// <summary>Gets the palette slot. The default follows the series index.</summary>
    public int? PaletteIndex
    {
        get => this._paletteIndex;
        init => this._paletteIndex = value is < 0 ? throw new ArgumentOutOfRangeException(nameof(value)) : value;
    }

    /// <summary>Gets a solid fill override.</summary>
    public Color? FillColor { get; init; }

    /// <summary>Gets a fill opacity multiplier from zero to one.</summary>
    public double? FillOpacity
    {
        get => this._fillOpacity;
        init => this._fillOpacity = value is null or (>= 0 and <= 1) ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>Gets the edge treatment for filled marks.</summary>
    public ChartStrokeMode? StrokeMode { get; init; }

    /// <summary>Gets the solid border color. Setting a color implies Custom unless a mode is supplied.</summary>
    public Color? StrokeColor { get; init; }

    /// <summary>Gets the border width in effective pixels. Zero removes the border.</summary>
    public double? StrokeThickness
    {
        get => this._strokeThickness;
        init => this._strokeThickness = value is null or (>= 0 and <= float.MaxValue) ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>Gets whether to use the series brush for a hollow mark.</summary>
    public bool? IsOutlineOnly { get; init; }

    internal static ChartAppearance Empty { get; } = new();

    internal static ChartAppearance Resolve(ChartAppearance? parent, ChartAppearance? local)
    {
        if (parent is null || parent == Empty)
        {
            return local ?? Empty;
        }

        if (local is null || local == Empty)
        {
            return parent;
        }

        return new ChartAppearance
        {
            MarkerShape = local.MarkerShape ?? parent.MarkerShape,
            MarkerSize = local.MarkerSize ?? parent.MarkerSize,
            LabelPosition = local.LabelPosition ?? parent.LabelPosition,
            Palette = local.Palette ?? parent.Palette,
            PaletteIndex = local.PaletteIndex ?? parent.PaletteIndex,
            FillColor = local.FillColor ?? (local.Palette is null && local.PaletteIndex is null ? parent.FillColor : null),
            FillOpacity = local.FillOpacity ?? parent.FillOpacity,
            StrokeMode = local.StrokeMode ?? (local.StrokeColor is null ? parent.StrokeMode : ChartStrokeMode.Custom),
            StrokeColor = local.StrokeColor ?? parent.StrokeColor,
            StrokeThickness = local.StrokeThickness ?? parent.StrokeThickness,
            IsOutlineOnly = local.IsOutlineOnly ?? parent.IsOutlineOnly,
        };
    }

    internal Brush CreateBrush(ChartColorSet fallback, int index, ElementTheme theme, bool horizontal = false) =>
        this.FillColor is { } color ? new SolidColorBrush(color)
            : (this.Palette ?? fallback).CreateBrush(this.PaletteIndex ?? index, theme, horizontal);

    internal double HollowWidth(Control owner, bool highContrast)
    {
        if (highContrast || !(this.IsOutlineOnly ?? ChartPalette.GetIsOutlineOnly(owner)))
        {
            return 0;
        }

        var width = this.StrokeThickness ?? ChartPalette.GetOutlineThickness(owner);
        return width is > 0 and <= float.MaxValue ? width : 0;
    }

    internal (Brush? Fill, Brush? Stroke, double Width) Paint(Control owner, Brush fill, Brush? defaultStroke = null, double defaultWidth = 0)
    {
        var hollow = this.HollowWidth(owner, false);
        if (hollow > 0)
        {
            return (null, fill, hollow);
        }

        var stroke = this.StrokeMode switch
        {
            ChartStrokeMode.None => null,
            ChartStrokeMode.Contrast => new SolidColorBrush(owner.ActualTheme == ElementTheme.Dark ? Microsoft.UI.Colors.White : Microsoft.UI.Colors.Black),
            ChartStrokeMode.SeriesColor => fill,
            ChartStrokeMode.Background => owner.Background ?? new SolidColorBrush(HierarchyChartPalette.Surface(owner.ActualTheme)),
            ChartStrokeMode.Custom => this.StrokeColor is { } custom ? new SolidColorBrush(custom) : null,
            _ => this.StrokeColor is { } color ? new SolidColorBrush(color) : ChartPalette.GetOutlineBrush(owner) ?? defaultStroke,
        };
        var width = this.StrokeThickness ?? (defaultStroke is not null && stroke == defaultStroke ? defaultWidth : ChartPalette.GetOutlineThickness(owner));
        var visible = stroke is not null && width is > 0 and <= float.MaxValue;
        return (this.Fade(fill), visible ? stroke : null, visible ? width : 0);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(LinearGradientBrush))]
    internal Brush Fade(Brush brush)
    {
        if (this.FillOpacity is not double opacity || opacity == 1)
        {
            return brush;
        }

        // Do not change a caller's brush or a brush shared with the outline.
        if (brush is SolidColorBrush solid)
        {
            return new SolidColorBrush(solid.Color) { Opacity = opacity * solid.Opacity };
        }

        if (brush is LinearGradientBrush gradient)
        {
            var copy = new LinearGradientBrush
            {
                StartPoint = gradient.StartPoint, EndPoint = gradient.EndPoint,
                MappingMode = gradient.MappingMode, SpreadMethod = gradient.SpreadMethod,
                ColorInterpolationMode = gradient.ColorInterpolationMode,
                Transform = gradient.Transform, RelativeTransform = gradient.RelativeTransform,
                Opacity = opacity * gradient.Opacity,
            };
            foreach (var stop in gradient.GradientStops)
            {
                copy.GradientStops.Add(new GradientStop { Color = stop.Color, Offset = stop.Offset });
            }

            return copy;
        }

        return brush;
    }
}
