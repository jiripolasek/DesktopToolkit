// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;
using Path = Microsoft.UI.Xaml.Shapes.Path;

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
    private readonly double? _markerSize;
    private double? _fillOpacity;
    private double? _strokeThickness;
    private int? _paletteIndex;

    /// <summary>Gets marker overrides. Use ChartMarker.None to hide the symbols.</summary>
    public ChartMarker? Marker { get; init; }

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

    /// <summary>Gets the palette for this series or branch and its descendants.</summary>
    public ChartColorSet? Palette { get; init; }

    /// <summary>Gets the palette slot. The default uses the mapped key or the series index.</summary>
    public int? PaletteIndex
    {
        get => this._paletteIndex;
        init => this._paletteIndex = value is < 0 ? throw new ArgumentOutOfRangeException(nameof(value)) : value;
    }

    /// <summary>Gets the fill brush. Takes precedence over FillColor.</summary>
    public ChartBrush? Fill { get; init; }

    /// <summary>Gets a solid fill override.</summary>
    public Color? FillColor { get; init; }

    /// <summary>Gets a fill opacity multiplier from zero to one.</summary>
    public double? FillOpacity
    {
        get => this._fillOpacity;
        init => this._fillOpacity = value is null or (>= 0 and <= 1) ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>Gets stroke overrides for mark outlines. Unset values follow the enclosing appearance.</summary>
    public ChartPen? OutlinePen { get; init; }

    /// <summary>Gets the edge treatment for filled marks.</summary>
    public ChartStrokeMode? StrokeMode { get; init; }

    /// <summary>Gets the solid border color. Setting a color implies Custom unless a mode is supplied.</summary>
    public Color? StrokeColor { get; init; }

    /// <summary>Gets the border width in effective pixels. Zero removes the border.</summary>
    public double? StrokeThickness
    {
        get => this._strokeThickness;
        init => this._strokeThickness
            = value is null or (>= 0 and <= float.MaxValue) ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>Gets the interior treatment. Null inherits the chart setting.</summary>
    public ChartFillMode? FillMode { get; init; }

    internal double? OutlineWidth => this.OutlinePen?.Thickness ?? this.StrokeThickness;

    internal Color? OutlineColor => this.OutlinePen?.Color ?? this.StrokeColor;

    internal ChartStrokeMode? OutlineMode =>
        this.OutlinePen?.Brush is null && this.OutlinePen?.Color is null ? this.StrokeMode : ChartStrokeMode.Custom;

    internal static ChartAppearance Empty { get; } = new();

    // Expand each layer separately so point overrides take priority over series markers.
    internal static ChartAppearance? ForMarkers(ChartAppearance? style, ChartMarker? marker = null)
    {
        var result = Expand(style, style?.Marker);
        return Expand(result, marker);

        static ChartAppearance? Expand(ChartAppearance? parent, ChartMarker? value)
        {
            return value is null
                ? parent
                : Resolve(
                    parent, new ChartAppearance
                    {
                        Marker = value,
                        MarkerShape = value.Shape,
                        MarkerSize = value.Size,
                        Fill = value.Fill,
                        OutlinePen = value.OutlinePen,
                    });
        }
    }

    // The marker was already expanded. Keep visibility without applying its properties a second time.
    internal ChartAppearance WithInlineMarker(ChartMarkerShape? shape, double size)
    {
        return this with
        {
            Marker = this.Marker is null ? null : this.Marker.IsVisible ? ChartMarker.Visible : ChartMarker.None,
            MarkerShape = shape is { } value && Enum.IsDefined(value) ? value : this.MarkerShape,
            MarkerSize = size is > 0 and <= 48 ? size : this.MarkerSize,
        };
    }

    internal ChartAppearance WithSeriesStroke(Brush? stroke)
    {
        return stroke is null
            ? this
            : this with
            {
                OutlinePen = this.OutlinePen is null ? null : this.OutlinePen with { Brush = null, Color = null },
                StrokeMode = null,
                StrokeColor = null,
            };
    }

    internal static ChartAppearance MarkerStyle(Control owner, ChartAppearance? series, ChartMarker? marker)
    {
        return ChartPalette.ApplyCycleMode(owner, Resolve(ForMarkers(ChartPalette.GetAppearance(owner)), ForMarkers(series, marker)));
    }

    internal ChartMarker? GetMarker(ChartColorSet? palette, ElementTheme theme, bool highContrast)
    {
        if (this.Marker is null && this.MarkerShape is null && this.MarkerSize is null)
        {
            return null;
        }

        return new ChartMarker
        {
            IsVisible = this.Marker?.IsVisible ?? true,
            Shape = this.MarkerShape,
            Size = this.MarkerSize,
            Fill = highContrast ? null : this.Fill,
            OutlinePen = highContrast ? null : this.OutlinePen,
        }.Resolve(this.Palette ?? palette, theme);
    }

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
            Marker = local.Marker ?? parent.Marker,
            MarkerShape = local.MarkerShape ?? parent.MarkerShape,
            MarkerSize = local.MarkerSize ?? parent.MarkerSize,
            LabelPosition = local.LabelPosition ?? parent.LabelPosition,
            Palette = local.Palette ?? parent.Palette,
            PaletteIndex = local.PaletteIndex ?? parent.PaletteIndex,
            Fill = local.Fill ?? (local.FillColor is null && local.Palette is null && local.PaletteIndex is null ? parent.Fill : null),
            FillColor
                = local.FillColor
                  ?? (local.Fill is null && local.Palette is null && local.PaletteIndex is null ? parent.FillColor : null),
            FillOpacity = local.FillOpacity ?? parent.FillOpacity,
            OutlinePen = ResolveOutline(parent.OutlinePen, local),
            StrokeMode = local.StrokeMode ?? (local.StrokeColor is null ? parent.StrokeMode : ChartStrokeMode.Custom),
            StrokeColor = local.StrokeColor ?? parent.StrokeColor,
            StrokeThickness = local.StrokeThickness ?? parent.StrokeThickness,
            FillMode = local.FillMode ?? parent.FillMode,
        };
    }

    private static ChartPen? ResolveOutline(ChartPen? parent, ChartAppearance local)
    {
        if (parent is null)
        {
            return local.OutlinePen;
        }

        var pen = local.OutlinePen;
        if (pen is null && local.StrokeMode is null && local.StrokeColor is null && local.StrokeThickness is null)
        {
            return parent;
        }

        return new ChartPen
        {
            Brush = pen?.Brush ?? (pen?.Color is null && local.StrokeMode is null && local.StrokeColor is null ? parent.Brush : null),
            Color = pen?.Color ?? (pen?.Brush is null && local.StrokeMode is null && local.StrokeColor is null ? parent.Color : null),
            Thickness = pen?.Thickness ?? (local.StrokeThickness is null ? parent.Thickness : null),
            DashStyle = pen?.DashStyle ?? parent.DashStyle,
            DashCap = pen?.DashCap ?? parent.DashCap,
            DashOffset = pen?.DashOffset ?? parent.DashOffset,
            LineJoin = pen?.LineJoin ?? parent.LineJoin,
        };
    }

    internal Brush CreateBrush(ChartColorSet fallback, int index, ElementTheme theme, bool horizontal = false)
    {
        return this.Fill?.CreateBrush(this.Palette ?? fallback, theme)
               ?? (this.FillColor is { } color
                   ? new SolidColorBrush(color)
                   : (this.Palette ?? fallback).CreateBrush(this.PaletteIndex ?? index, theme, horizontal));
    }

    internal Brush? GetAreaBrush(
        Control owner,
        int index,
        ChartBrush? fill,
        Brush? native,
        Color? color,
        ChartPen? pen,
        Color? lineColor,
        double strokeOpacity,
        bool stacked = false,
        Brush? nativeStroke = null)
    {
        var palette = this.Palette ?? ChartPalette.GetEffectiveColors(owner);
        var theme = owner.ActualTheme;
        if (fill is not null || native is not null)
        {
            return fill?.CreateBrush(palette, theme) ?? native;
        }

        if (color is not null || this.Fill is not null || this.FillColor is not null)
        {
            return color is { } solid ? new SolidColorBrush(solid) : this.CreateBrush(palette, index, theme);
        }

        if (nativeStroke is not null)
        {
            return nativeStroke;
        }

        if (pen?.Brush is { } stroke)
        {
            var area = stroke.CreateBrush(palette, theme);
            area.Opacity *= strokeOpacity;
            return area;
        }

        return pen?.Color is null
               && lineColor is null
               && palette.GetAreaGradient(this.PaletteIndex ?? index, theme, stacked) is { } gradient
            ? ChartColorSet.CreateGradient(gradient.Start, gradient.End, horizontal: false)
            : null;
    }

    internal double HollowWidth(Control owner, bool highContrast)
    {
        if (highContrast || (this.FillMode ?? ChartPalette.GetFillMode(owner)) != ChartFillMode.OutlineOnly)
        {
            return 0;
        }

        var width = this.OutlineWidth ?? ChartPalette.GetOutlineThickness(owner);
        return width is > 0 and <= float.MaxValue ? width : 0;
    }

    internal (Brush? Fill, Brush? Stroke, double Width) Paint(
        Control owner,
        Brush fill,
        Brush? defaultStroke = null,
        double defaultWidth = 0,
        Brush? seriesStroke = null)
    {
        var edgeBrush = this.OutlinePen?.Brush?.CreateBrush(this.Palette ?? ChartPalette.GetEffectiveColors(owner), owner.ActualTheme);
        var hollow = this.HollowWidth(owner, false);
        if (hollow > 0)
        {
            return (null, edgeBrush ?? (this.OutlinePen?.Color is { } edge ? new SolidColorBrush(edge) : seriesStroke ?? fill), hollow);
        }

        var stroke = edgeBrush
                     ?? this.OutlineMode switch
                     {
                         ChartStrokeMode.None => null,
                         ChartStrokeMode.Contrast => new SolidColorBrush(
                             owner.ActualTheme == ElementTheme.Dark ? Microsoft.UI.Colors.White : Microsoft.UI.Colors.Black),
                         ChartStrokeMode.SeriesColor => fill,
                         ChartStrokeMode.Background => owner.Background
                                                       ?? new SolidColorBrush(HierarchyChartPalette.Surface(owner.ActualTheme)),
                         ChartStrokeMode.Custom => this.OutlineColor is { } custom ? new SolidColorBrush(custom) : null,
                         _ => this.OutlineColor is { } color
                             ? new SolidColorBrush(color)
                             : seriesStroke
                               ?? ChartPalette.GetOutlineBrush(owner)
                               ?? defaultStroke ?? (this.OutlinePen is null ? null : owner.Foreground),
                     };
        var width = this.OutlineWidth
                    ?? (defaultStroke is not null && stroke == defaultStroke ? defaultWidth : ChartPalette.GetOutlineThickness(owner));
        var visible = stroke is not null && width is > 0 and <= float.MaxValue;
        return (this.Fade(fill), visible ? stroke : null, visible ? width : 0);
    }

    internal void PaintShape(Control owner, Shape shape, Brush fill, Brush? seriesStroke = null)
    {
        (shape.Fill, shape.Stroke, shape.StrokeThickness) = this.Paint(owner, fill, seriesStroke: seriesStroke);
        this.OutlinePen?.ApplyPattern(shape);
    }

    // Fade the visual so a caller-owned brush stays live. Only a separate edge needs a second path.
    internal Path? PaintPath(Control owner, Path path, Brush fill, Brush? seriesStroke = null)
    {
        if (this.FillOpacity is not < 1)
        {
            this.PaintShape(owner, path, fill, seriesStroke);
            return null;
        }

        (this with { FillOpacity = null }).PaintShape(owner, path, fill, seriesStroke);
        if (path.Fill is null)
        {
            return null;
        }

        if (path.Stroke is null)
        {
            path.Opacity = this.FillOpacity.Value;
            return null;
        }

        path.Fill = null;
        return new Path { Data = ChartGeometry.Copy(path.Data), Fill = fill, Opacity = this.FillOpacity.Value, IsHitTestVisible = false };
    }

    internal Brush Fade(Brush brush)
    {
        return Fade(brush, this.FillOpacity ?? 1);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(LinearGradientBrush))]
    private static Brush Fade(Brush brush, double opacity)
    {
        if (opacity == 1)
        {
            return brush;
        }

        if (opacity == 0)
        {
            return new SolidColorBrush(Microsoft.UI.Colors.Transparent);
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
                StartPoint = gradient.StartPoint,
                EndPoint = gradient.EndPoint,
                MappingMode = gradient.MappingMode,
                SpreadMethod = gradient.SpreadMethod,
                ColorInterpolationMode = gradient.ColorInterpolationMode,
                Transform = gradient.Transform,
                RelativeTransform = gradient.RelativeTransform,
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
