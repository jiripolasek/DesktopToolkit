// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Brushes;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.UI.Xaml;
using Windows.Foundation;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Charts;

internal sealed partial class DoughnutSliceRenderer : IDisposable
{
    private const float StartAtTop = -MathF.PI / 2;
    private const float FullTurn = 2 * MathF.PI;
    private const float MinimumSweep = 0.0001f;
    private CanvasStrokeStyle? _strokeStyle;
    private readonly ChartGeometryCache<Slice> _paths = new();

    private readonly record struct Slice(Vector2 Center, float Radius, float Start, float Sweep, bool Pie);

    internal ChartRenderingPreference Preference { get; set; }

    private (float Offset, float HollowWidth)[] _slices = [];
    private float _margin;
    private float _hollowInset;

    public int HighlightedSeries { get; set; } = -1;

    public double SelectedOffset { get; set; }

    public int SelectedIndex { get; set; } = -1;

    public bool HighContrast { get; set; }

    public ChartPen? SelectionPen { get; set; }

    public ChartAppearance? Appearance { get; set; }
    public ChartPaletteMap? PaletteMap { get; set; }
    public bool RepeatPalette { get; set; }

    public bool IsOutlineOnly { get; set; }

    public double OutlineThickness { get; set; } = 1;

    public (HashSet<int> Outlined, HashSet<int> Selected, Color Color) Selection { get; set; } = ([], [], default);

    public void Dispose()
    {
        this._paths.Dispose();
        this._strokeStyle?.Dispose();
    }

    public void Draw(
        ICanvasResourceCreator resourceCreator,
        CanvasDrawingSession drawingSession,
        Vector2 size,
        DoughnutGraphMode mode,
        DoughnutGraphSeries[] series,
        double[] values,
        double ringThickness,
        double gapAngle,
        Color trackColor,
        ChartColorSet? palette = null,
        ElementTheme theme = ElementTheme.Default,
        (Color Color, float Width, float HollowWidth) outline = default)
    {
        this._paths.Begin(resourceCreator.Device, this.Preference);
        var pie = mode == DoughnutGraphMode.Pie;
        var limit = Math.Min(size.X, size.Y) / 5;
        var selectedOffset = double.IsFinite(this.SelectedOffset) ? (float)Math.Clamp(this.SelectedOffset, 0, limit) : 0;
        this._margin = selectedOffset;
        if (this._slices.Length != series.Length)
        {
            this._slices = new (float, float)[series.Length];
        }

        var displaced = false;
        var maxHollowWidth = 0f;
        var hasFilled = false;
        var nonEmptyCount = 0;
        for (var index = 0; index < series.Length; index++)
        {
            var offset = (float)Math.Min(series[index].Offset, limit);
            this._margin = Math.Max(this._margin, offset);
            if (index == this.SelectedIndex || this.Selection.Selected.Contains(index))
            {
                offset = Math.Max(offset, selectedOffset);
            }

            var width = this.GetHollowWidth(series[index].Appearance, outline.HollowWidth);
            this._slices[index] = (offset, width);
            if (index < values.Length && values[index] > 0)
            {
                nonEmptyCount++;
                displaced |= offset > 0 && values[index] < 1;
                maxHollowWidth = Math.Max(maxHollowWidth, width);
                hasFilled |= width == 0;
            }
        }

        this._hollowInset = 0;
        var (radius, strokeWidth) = this.GetDimensions(size, pie, ringThickness);
        if (radius <= 0 || (!pie && strokeWidth <= 0))
        {
            return;
        }

        var center = size / 2;
        if (maxHollowWidth > 0 || (nonEmptyCount == 0 && outline.HollowWidth > 0))
        {
            this._hollowInset = Math.Min(radius / 2, maxHollowWidth / 2);
            radius -= this._hollowInset;
        }
        else if (pie && !displaced)
        {
            drawingSession.FillCircle(center, radius, trackColor);
        }
        else if (!displaced)
        {
            drawingSession.DrawCircle(center, radius, trackColor, strokeWidth);
        }

        if (values.Length != series.Length || nonEmptyCount == 0)
        {
            this._paths.Dispose();
            return;
        }

        var selectionPen = this.HighContrast ? null : this.SelectionPen;
        using var selectionPattern = selectionPen?.CreateCanvasStyle();

        void DrawSelection(CanvasGeometry geometry, float innerWidth = 0)
        {
            if (selectionPen is null)
            {
                drawingSession.DrawGeometry(geometry, this.Selection.Color, innerWidth > 0 ? innerWidth + 3 : 2);
                return;
            }

            var bounds = new Rect(0, 0, size.X, size.Y);
            using var brush = selectionPen.CreateCanvasBrush(resourceCreator, bounds, this.Selection.Color);
            if (innerWidth > 0)
            {
                ChartStrokeOutline.Draw(drawingSession, geometry, innerWidth, brush, selectionPen, selectionPattern);
            }
            else
            {
                drawingSession.DrawGeometry(geometry, brush, (float)(selectionPen.Thickness ?? 2), selectionPattern);
            }
        }

        if (nonEmptyCount == 1)
        {
            var index = Array.FindIndex(values, value => value > 0);
            var sweep = GetSweep(values[index]);
            if (sweep >= FullTurn - MinimumSweep)
            {
                using var circle = CanvasGeometry.CreateCircle(resourceCreator, center, radius);
                Paint(circle, index);
            }
            else
            {
                DrawSlice(radius, StartAtTop, sweep, index);
            }

            return;
        }

        if (pie && maxHollowWidth == 0 && !displaced)
        {
            // Clip to a smooth circle and assign each interior pixel to one sector.
            DrawPie();
            var start = StartAtTop;
            for (var index = 0; index < values.Length; index++)
            {
                var sweep = GetSweep(values[index]);
                if (this.Selection.Outlined.Contains(index) && sweep > MinimumSweep)
                {
                    using var sector = CreateSlice(Math.Max(radius - 1, radius / 2), start, sweep);
                    DrawSelection(sector.Geometry);
                }

                start += sweep;
            }
        }
        else
        {
            var gap = pie ? 0 : (float)(gapAngle * Math.PI / 180d);
            if (hasFilled)
            {
                DrawSlices(radius, gap);
            }

            // Keep shared edges visible over neighboring fills.
            if (maxHollowWidth > 0)
            {
                DrawSlices(radius, gap, hollow: true);
            }
        }

        void DrawPie()
        {
            using var clip = CanvasGeometry.CreateCircle(resourceCreator, center, radius);
            using var layer = drawingSession.CreateLayer(1, clip);
            var originalAntialiasing = drawingSession.Antialiasing;
            var originalBlend = drawingSession.Blend;
            drawingSession.Antialiasing = CanvasAntialiasing.Aliased;
            drawingSession.Blend = CanvasBlend.Copy;
            try
            {
                DrawSlices(radius + drawingSession.ConvertPixelsToDips(2), 0);
            }
            finally
            {
                drawingSession.Blend = originalBlend;
                drawingSession.Antialiasing = originalAntialiasing;
            }
        }

        void DrawSlices(float sliceRadius, float gapRadians, bool hollow = false)
        {
            var currentAngle = StartAtTop;
            for (var index = 0; index < values.Length; index++)
            {
                var sweep = GetSweep(values[index]);
                var (start, visibleSweep) = TrimGap(currentAngle, sweep, gapRadians);
                if (visibleSweep > MinimumSweep && (this._slices[index].HollowWidth > 0) == hollow)
                {
                    DrawSlice(sliceRadius, start, visibleSweep, index);
                }

                currentAngle += sweep;
            }
        }

        void Paint(CanvasGeometry geometry, int index)
        {
            var opacity = this.Selection.Selected.Contains(index) ? 1 : ChartLegendHighlight.OpacityFor(index, this.HighlightedSeries);
            var extent = new Vector2(0, radius + strokeWidth / 2);
            var style = this.HighContrast ? ChartAppearance.Empty : ChartAppearance.Resolve(this.Appearance, series[index].Appearance);
            var colors = (this.RepeatPalette ? style.Palette?.Repeating : style.Palette) ?? palette;
            var slot = style.PaletteIndex ?? this.PaletteMap?.Resolve(series[index].Key, index) ?? index;
            var bounds = new Rect(center.X - extent.Y, center.Y - extent.Y, extent.Y * 2, extent.Y * 2);
            if (style.Fill is null && style.OutlinePen is null && outline.Width == 0 && this._slices[index].HollowWidth == 0
                && !this.Selection.Outlined.Contains(index) && (style.FillColor is not null || colors?.GetGradient(slot, theme) is null))
            {
                var solid = style.FillColor ?? colors?.GetColor(slot, theme) ?? series[index].Color;
                solid = ChartColorSet.Fade(solid, opacity * (style.FillOpacity ?? 1));
                if (pie)
                {
                    drawingSession.FillGeometry(geometry, solid);
                }
                else
                {
                    this._strokeStyle ??= new CanvasStrokeStyle { StartCap = CanvasCapStyle.Flat, EndCap = CanvasCapStyle.Flat };
                    drawingSession.DrawGeometry(geometry, solid, strokeWidth, this._strokeStyle);
                }

                return;
            }

            using ICanvasBrush brush = style.Fill is { } fill
                ? fill.Resolve(colors, theme).CreateCanvasBrush(resourceCreator, bounds)
                :
                style.FillColor is null && colors?.GetGradient(slot, theme) is { } gradient
                    ?
                    new CanvasLinearGradientBrush(resourceCreator, gradient.Start, gradient.End)
                    {
                        StartPoint = center - extent, EndPoint = center + extent,
                    }
                    : new CanvasSolidColorBrush(resourceCreator, style.FillColor ?? colors?.GetColor(slot, theme) ?? series[index].Color);
            var pen = style.OutlinePen;
            using var pattern = pen?.CreateCanvasStyle();
            using var edgeBrush = pen?.Brush?.Resolve(colors, theme).CreateCanvasBrush(resourceCreator, bounds, opacity);
            var hollowWidth = this._slices[index].HollowWidth;
            if (hollowWidth > 0)
            {
                brush.Opacity *= (float)opacity;
                using var ring = pie ? null : geometry.Stroke(strokeWidth);
                if (this.Selection.Outlined.Contains(index))
                {
                    DrawSelection(ring ?? geometry, hollowWidth);
                }

                if (edgeBrush is not null)
                {
                    drawingSession.DrawGeometry(ring ?? geometry, edgeBrush, hollowWidth, pattern);
                }
                else if (pen?.Color is { } edge)
                {
                    drawingSession.DrawGeometry(ring ?? geometry, ChartColorSet.Fade(edge, opacity), hollowWidth, pattern);
                }
                else
                {
                    drawingSession.DrawGeometry(ring ?? geometry, brush, hollowWidth, pattern);
                }

                return;
            }

            brush.Opacity *= (float)(opacity * (style.FillOpacity ?? 1));
            if (pie)
            {
                drawingSession.FillGeometry(geometry, brush);
            }
            else
            {
                this._strokeStyle ??= new CanvasStrokeStyle { StartCap = CanvasCapStyle.Flat, EndCap = CanvasCapStyle.Flat };
                drawingSession.DrawGeometry(geometry, brush, strokeWidth, this._strokeStyle);
            }

            var selected = this.Selection.Outlined.Contains(index) && (!pie || displaced || nonEmptyCount == 1 || maxHollowWidth > 0);
            if (outline.Width > 0 || selected || pen is not null)
            {
                using var ring = pie ? null : geometry.Stroke(strokeWidth, this._strokeStyle);
                var color = pen?.Color ?? (outline.Width > 0 ? outline.Color : series[index].Color);
                var width = (float)(pen?.Thickness ?? (outline.Width > 0 ? outline.Width : this.OutlineThickness));
                if (selected)
                {
                    DrawSelection(ring ?? geometry);
                    return;
                }

                if (edgeBrush is not null)
                {
                    drawingSession.DrawGeometry(ring ?? geometry, edgeBrush, width, pattern);
                    return;
                }

                drawingSession.DrawGeometry(ring ?? geometry, ChartColorSet.Fade(color, opacity), width, pattern);
            }
        }

        void DrawSlice(float sliceRadius, float startAngle, float sweepAngle, int index)
        {
            using var geometry = CreateSlice(sliceRadius, startAngle, sweepAngle);
            if (this._slices[index].Offset == 0)
            {
                Paint(geometry.Geometry, index);
                return;
            }

            var original = drawingSession.Transform;
            try
            {
                var middle = startAngle + sweepAngle / 2;
                var shift = Direction(middle) * this._slices[index].Offset;
                drawingSession.Transform = Matrix3x2.CreateTranslation(shift) * original;
                Paint(geometry.Geometry, index);
            }
            finally
            {
                drawingSession.Transform = original;
            }
        }

        ChartGeometryCache<Slice>.Lease CreateSlice(float sliceRadius, float startAngle, float sweepAngle)
        {
            return this._paths.Get(new Slice(center, sliceRadius, startAngle, sweepAngle, pie), static (device, slice) =>
            {
                using var pathBuilder = new CanvasPathBuilder(device);
                var startPoint = slice.Center + Direction(slice.Start) * slice.Radius;
                pathBuilder.BeginFigure(slice.Pie ? slice.Center : startPoint);
                if (slice.Pie)
                {
                    pathBuilder.AddLine(startPoint);
                }

                pathBuilder.AddArc(slice.Center, slice.Radius, slice.Radius, slice.Start, slice.Sweep);
                pathBuilder.EndFigure(slice.Pie ? CanvasFigureLoop.Closed : CanvasFigureLoop.Open);
                return CanvasGeometry.CreatePath(pathBuilder);
            });
        }
    }

    private float GetHollowWidth(ChartAppearance? local, float chartWidth)
    {
        var hollow = (local?.FillMode ?? this.Appearance?.FillMode) is { } mode
            ? mode == ChartFillMode.OutlineOnly
            : this.IsOutlineOnly || chartWidth > 0;
        if (this.HighContrast || !hollow)
        {
            return 0;
        }

        var width = local?.OutlineWidth ?? this.Appearance?.OutlineWidth ?? (chartWidth > 0 ? chartWidth : this.OutlineThickness);
        return width is > 0 and <= float.MaxValue ? (float)width : 0;
    }

    private static Vector2 Direction(float angle)
    {
        return new(MathF.Cos(angle), MathF.Sin(angle));
    }

    public int HitTest(Vector2 point, Vector2 size, DoughnutGraphMode mode, double[] values, double ringThickness, double gapAngle)
    {
        var pie = mode == DoughnutGraphMode.Pie;
        var (radius, strokeWidth) = this.GetDimensions(size, pie, ringThickness);
        if (radius <= 0 || (!pie && strokeWidth <= 0) || values.Length != this._slices.Length)
        {
            return -1;
        }

        var singleSlice = values.Count(value => value > 0) == 1;
        var gap = pie || singleSlice ? 0 : (float)(gapAngle * Math.PI / 180d);
        var currentAngle = StartAtTop;
        for (var index = 0; index < values.Length; index++)
        {
            var sweep = GetSweep(values[index]);
            var (start, visibleSweep) = TrimGap(currentAngle, sweep, gap);
            var offset = singleSlice && sweep >= FullTurn - MinimumSweep ? 0 : this._slices[index].Offset;
            var relative = point - size / 2 - Direction(currentAngle + sweep / 2) * offset;
            var distance = relative.Length();
            var angle = MathF.Atan2(relative.Y, relative.X);
            if (angle < StartAtTop)
            {
                angle += FullTurn;
            }

            var halfWidth = (strokeWidth + this._slices[index].HollowWidth) / 2;
            if (distance <= radius + halfWidth
                && (pie || distance >= radius - halfWidth)
                && (singleSlice ? sweep > 0 : visibleSweep > MinimumSweep)
                && (singleSlice && sweep >= FullTurn - MinimumSweep || (angle >= start && angle < start + visibleSweep)))
            {
                return index;
            }

            currentAngle += sweep;
        }

        return -1;
    }

    public Vector2? GetAnchor(int index, Vector2 size, DoughnutGraphMode mode, double[] values, double ringThickness, bool forLabel = false)
    {
        if ((uint)index >= (uint)values.Length || values.Length != this._slices.Length)
        {
            return null;
        }

        var pie = mode == DoughnutGraphMode.Pie;
        var (radius, strokeWidth) = this.GetDimensions(size, pie, ringThickness);
        var sweep = GetSweep(values[index]);
        if (radius <= 0 || (!pie && strokeWidth <= 0) || sweep <= 0)
        {
            return null;
        }

        var middle = StartAtTop + sweep / 2;
        for (var preceding = 0; preceding < index; preceding++)
        {
            middle += GetSweep(values[preceding]);
        }

        var offset = sweep >= FullTurn - MinimumSweep ? 0 : this._slices[index].Offset;
        if (forLabel && pie)
        {
            radius *= sweep >= FullTurn - MinimumSweep ? 0 : 0.62f;
        }

        return size / 2 + Direction(middle) * (radius + offset);
    }

    private (float Radius, float StrokeWidth) GetDimensions(Vector2 size, bool pie, double ringThickness)
    {
        var diameter = Math.Min(size.X, size.Y) - 2 * this._margin;
        var strokeWidth = pie ? 0 : Math.Max(0, Math.Min((float)ringThickness, diameter / 2 - 2));
        return ((diameter - strokeWidth - 4) / 2 - this._hollowInset, strokeWidth);
    }

    private static float GetSweep(double value)
    {
        return (float)(value * Math.PI * 2);
    }

    private static (float Start, float Sweep) TrimGap(float start, float sweep, float gap)
    {
        var effectiveGap = Math.Min(gap, sweep / 2);
        return (start + effectiveGap / 2, sweep - effectiveGap);
    }
}
