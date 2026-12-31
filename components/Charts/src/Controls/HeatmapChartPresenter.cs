// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.System;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace JPSoftworks.DesktopToolkit.Charts;

internal sealed partial class HeatmapChartPresenter
{
    private readonly HeatmapChart _owner;
    private readonly Canvas _plot;
    private readonly ChartLegendHost? _legend;
    private readonly ChartInspectorPresenter _inspector;
    private readonly AccessibilitySettings _accessibility = new();
    private readonly UISettings _settings = new();
    private readonly Rectangle _selection = new() { IsHitTestVisible = false, StrokeThickness = 2 };
    private CanvasControl? _surface;
    private HeatmapLayout _layout;
    private int _selected = -1;

    private int _highlightedRow = -1;

    public HeatmapChartPresenter(HeatmapChart owner, Canvas plot, Panel? legend, Popup? popup, TextBlock? details)
    {
        this._owner = owner;
        this._plot = plot;
        this._legend = legend is null ? null : new ChartLegendHost(owner, legend);
        this._inspector = new ChartInspectorPresenter(
            owner, plot, popup, () => owner.EffectiveData?.Count ?? 0, this.HitTest, this.ReadCell, this.Highlight, details,
            readContext: this.ReadContext, move: this.Move,
            series: new(
                owner, () => owner.EffectiveData?.RowCount ?? 0, this.HighlightRow, (hit, _) => hit / owner.EffectiveData!.ColumnCount,
                (hit, _) => ChartDataPoint.At(owner, hit / owner.EffectiveData!.ColumnCount, hit % owner.EffectiveData.ColumnCount)),
            linkedIndex: point => point.SeriesIndex * owner.EffectiveData?.ColumnCount + point.Index ?? -1);
        this._plot.SizeChanged += this.OnSizeChanged;
        this._owner.Loaded += this.OnLoaded;
        this._owner.Unloaded += this.OnUnloaded;
        if (owner.IsLoaded)
        {
            this.CreateSurface();
        }
    }

    public void Detach()
    {
        this._plot.SizeChanged -= this.OnSizeChanged;
        this._owner.Loaded -= this.OnLoaded;
        this._owner.Unloaded -= this.OnUnloaded;
        this._inspector.Detach();
        this.RemoveSurface();
        this._plot.Children.Clear();
    }

    public void ClearInspection()
    {
        this._inspector.Clear();
    }

    private void HighlightRow(int row)
    {
        this._highlightedRow = row;
        this._surface?.Invalidate();
    }

    public void UpdateAppearance()
    {
        this.RefreshLegend();
        this.Redraw();
    }

    public void Render()
    {
        for (var index = this._plot.Children.Count - 1; index >= 0; index--)
        {
            if (this._plot.Children[index] != this._surface)
            {
                this._plot.Children.RemoveAt(index);
            }
        }

        var width = this._plot.ActualWidth;
        var height = this._plot.ActualHeight;
        if (this._surface is not null)
        {
            this._surface.Width = width;
            this._surface.Height = height;
        }

        this._plot.Clip = new RectangleGeometry { Rect = new Rect(0, 0, width, height) };
        this._layout = default;
        if (this._owner.EffectiveData is { Count: > 0 } data && width > 0 && height > 0)
        {
            var showLabels = ChartAxisAppearance.GetPresentation(this._owner) != ChartAxisPresentation.Hidden;
            var rows = showLabels ? this.MeasureLabels(data.RowLabels, this._owner.EffectiveRowAxis) : [];
            var columns = showLabels ? this.MeasureLabels(data.ColumnLabels, this._owner.EffectiveColumnAxis) : [];
            var left = rows.Count == 0 ? 0 : Math.Min(width * 0.25, rows.Max(item => item.Label.DesiredSize.Width) + 7);
            var top = columns.Count == 0 ? 0 : Math.Min(height * 0.3, columns.Max(item => item.Label.DesiredSize.Height) + 4);
            this._layout = HeatmapLayout.Create(data, width, height, left, top, this._owner.CellSpacing, this._owner.CellAspectRatio);
            if (this._layout.IsValid)
            {
                this.DrawLabels(rows, columns, top, width);
            }
        }

        if (!this._layout.IsValid)
        {
            this.ReleaseGrid();
        }

        this._plot.Children.Add(this._selection);
        this.Highlight(this._selected);
        this.Redraw();
    }

    private void Redraw()
    {
        this._surface?.Invalidate();
        this._inspector.Refresh();
    }

    private List<(int Index, TextBlock Label)> MeasureLabels(IReadOnlyList<string?> labels, ChartAxisOptions? axis)
    {
        if (axis?.ShowLabels == false)
        {
            return [];
        }

        var measured = new List<(int, TextBlock)>();
        for (var index = 0; index < labels.Count; index++)
        {
            if (string.IsNullOrWhiteSpace(labels[index]))
            {
                continue;
            }

            var label = new TextBlock
            {
                Text = labels[index]!,
                Foreground = ChartAxisAppearance.GetLabelBrush(this._owner) ?? this._owner.Foreground,
                FontFamily = this._owner.FontFamily,
                FontSize = this._owner.FontSize,
                TextTrimming = TextTrimming.CharacterEllipsis,
                IsHitTestVisible = false,
                Opacity = axis?.LabelOpacity ?? 1,
            };
            label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            measured.Add((index, label));
        }

        return measured;
    }

    private void DrawLabels(List<(int Index, TextBlock Label)> rows, List<(int Index, TextBlock Label)> columns, double top, double width)
    {
        var next = 0d;
        foreach (var (index, label) in rows)
        {
            var bounds = this._layout.Cell(index, 0);
            var y = bounds.Top + (bounds.Height - label.DesiredSize.Height) / 2;
            if (y >= next && y + label.DesiredSize.Height <= this._plot.ActualHeight)
            {
                var available = Math.Min(this._plot.ActualWidth * 0.25, this._layout.Left - 5);
                var labelWidth = Math.Min(label.DesiredSize.Width, Math.Max(0, available));
                if (labelWidth > 0)
                {
                    this.AddLabel(label, this._layout.Left - 5 - labelWidth, y, labelWidth);
                }

                next = y + label.DesiredSize.Height + 2;
            }
        }

        next = 0;
        foreach (var (index, label) in columns)
        {
            var x = this._layout.Cell(0, index).Left;
            var labelWidth = Math.Min(label.DesiredSize.Width, width - x);
            if (x >= next && labelWidth >= 10)
            {
                this.AddLabel(label, x, this._layout.Top - top, labelWidth);
                next = x + labelWidth + 4;
            }
        }
    }

    private void AddLabel(TextBlock label, double x, double y, double width)
    {
        label.Width = width;
        Canvas.SetLeft(label, x);
        Canvas.SetTop(label, y);
        this._plot.Children.Add(label);
    }

    internal void InvalidateCells()
    {
        this._surface?.Invalidate();
    }

    private void OnDraw(CanvasControl sender, CanvasDrawEventArgs args)
    {
        this.DrawCells(args.DrawingSession);
    }

    private void DrawCells(CanvasDrawingSession session)
    {
        if (!this._layout.IsValid || this._owner.EffectiveData is not { } data)
        {
            return;
        }

        var (highContrast, scale, low, high) = this.GetColors();
        var radius = this.GetCornerRadius();
        var outline = ChartPalette.GetCanvasOutline(this._owner, highContrast);
        var selected = ChartSelection.ContrastBrush(this._owner, highContrast);
        var selectionPen = ChartSelection.CanvasPen(this._owner, highContrast);
        using var selectionPattern = selectionPen?.CreateCanvasStyle();
        var appearance = highContrast ? null : ChartPalette.GetAppearance(this._owner);
        var useScaleOnly = appearance is null && ChartPalette.GetAppearanceSelector(this._owner) is null;
        var cached = useScaleOnly && !highContrast && !data.HasCellAppearance && this._highlightedRow < 0
                     && outline.Width == 0 && outline.HollowWidth == 0 && this._owner.DataLabel is not { Visible: true }
                     && this.TryDrawGrid(session, data, scale, low, high, radius);
        if (!cached)
        {
            this.ReleaseGrid();
        }
        var chartPen = appearance?.OutlinePen;
        using var chartPattern = chartPen?.CreateCanvasStyle();
        using var labels = this._owner.DataLabel is { Visible: true } options
            ? HeatmapCellLabels.Create(this._owner, options, this._layout, this._settings.TextScaleFactor, highContrast, low, high)
            : null;
        for (var row = 0; row < data.RowCount; row++)
        {
            var opacity = ChartSelection.Opacity(this._owner, row, this._highlightedRow);
            for (var column = 0; !cached && column < data.ColumnCount; column++)
            {
                if (data[row, column] is not { } cell)
                {
                    continue;
                }

                ChartPen? pen = null;
                ChartBrush? fill = null;
                var color = highContrast || (useScaleOnly && cell.Appearance is null)
                    ? ScaleColor(data, cell, scale, low, high)
                    : this.GetCellColor(data, cell, scale, low, high, row, column, out pen, out fill);
                using var localPattern = pen == chartPen ? null : pen?.CreateCanvasStyle();
                var pattern = localPattern ?? chartPattern;
                var bounds = this._layout.Cell(row, column);
                using var edge = pen?.Brush?.CreateCanvasBrush(session, bounds, opacity);
                using var brush = fill?.CreateCanvasBrush(session, bounds, opacity);
                if (outline.HollowWidth > 0)
                {
                    var width = Math.Min((float)(pen?.Thickness ?? outline.HollowWidth), (float)Math.Min(bounds.Width, bounds.Height) / 3);
                    var inset = new Rect(bounds.X + width / 2, bounds.Y + width / 2, bounds.Width - width, bounds.Height - width);
                    var stroke = edge ?? (pen?.Color is null ? brush : null);
                    if (stroke is not null)
                    {
                        session.DrawRoundedRectangle(inset, radius, radius, stroke, width, pattern);
                    }
                    else
                    {
                        session.DrawRoundedRectangle(
                            inset, radius, radius, ChartColorSet.Fade(pen?.Color ?? color, opacity), width, pattern);
                    }

                    labels?.Draw(session, cell, row, column, bounds, width, null, null, opacity);
                    continue;
                }

                if (brush is not null)
                {
                    session.FillRoundedRectangle(bounds, radius, radius, brush);
                }
                else
                {
                    session.FillRoundedRectangle(bounds, radius, radius, ChartColorSet.Fade(color, opacity));
                }

                if (outline.Width > 0 || pen is not null)
                {
                    var borderWidth = (float)(pen?.Thickness ?? (outline.Width > 0 ? outline.Width : 1));
                    var borderColor = pen?.Color ?? (outline.Width > 0 ? outline.Color : high);
                    if (edge is not null)
                    {
                        session.DrawRoundedRectangle(bounds, radius, radius, edge, borderWidth, pattern);
                    }
                    else
                    {
                        session.DrawRoundedRectangle(bounds, radius, radius, borderColor, borderWidth, pattern);
                    }
                }
                else if (highContrast && bounds.Width >= 3 && bounds.Height >= 3)
                {
                    session.DrawRoundedRectangle(bounds, radius, radius, high, 0.75f);
                }

                labels?.Draw(session, cell, row, column, bounds, pen?.Thickness ?? outline.Width, color, fill, opacity);
            }

            if (ChartSelection.IsOutlined(this._owner, row) || ChartSelection.IsEmphasized(this._owner, row))
            {
                var first = this._layout.Cell(row, 0);
                var last = this._layout.Cell(row, data.ColumnCount - 1);
                var left = Math.Min(first.Left, last.Left);
                var width = Math.Max(first.Right, last.Right) - left;
                DrawSelection(new Rect(left, first.Top, width, first.Height));
            }
        }

        foreach (var column in ChartSelection.GetSelectedItems(this._owner)
                     .Where(item => item.CategoryIndex.HasValue && ChartSelection.Visible(this._owner)))
        {
            var first = this._layout.Cell(0, column.CategoryIndex!.Value);
            var last = this._layout.Cell(data.RowCount - 1, column.CategoryIndex.Value);
            DrawSelection(new Rect(first.Left, first.Top, first.Width, last.Bottom - first.Top));
        }

        foreach (var point in ChartSelection.VisiblePoints(this._owner))
        {
            var selectedRow = point.SeriesIndex!.Value;
            var selectedColumn = point.Index!.Value;
            DrawSelection(this._layout.Cell(selectedRow, selectedColumn));
        }

        void DrawSelection(Rect bounds)
        {
            var color = ChartColorSet.Fade(selected.Color, selected.Opacity);
            if (selectionPen is null)
            {
                session.DrawRoundedRectangle(bounds, radius, radius, color, 2);
                return;
            }

            using var brush = selectionPen.CreateCanvasBrush(session, bounds, color);
            session.DrawRoundedRectangle(bounds, radius, radius, brush, (float)(selectionPen.Thickness ?? 2), selectionPattern);
        }
    }

    private static Color ScaleColor(HeatmapChartData data, HeatmapChartCell cell, HeatmapColorScale? scale, Color low, Color high)
    {
        return scale?.GetColor(cell.Value)
               ?? HeatmapColorScale.Interpolate(low, high, ChartScale.Normalize(cell.Value, data.Minimum, data.Maximum));
    }

    private Color GetCellColor(
        HeatmapChartData data,
        HeatmapChartCell cell,
        HeatmapColorScale? scale,
        Color low,
        Color high,
        int row,
        int column,
        out ChartPen? pen,
        out ChartBrush? fill)
    {
        pen = null;
        fill = null;
        var color = ScaleColor(data, cell, scale, low, high);
        if (this._accessibility.HighContrast)
        {
            return color;
        }

        var rule = ChartPalette.GetAppearanceSelector(this._owner)?.Invoke(
            new ChartContextValue(GetLabel(data, row, column, cell), cell.Value, cell, row, column, X: column, Timestamp: cell.Timestamp));
        var appearance = ChartAppearance.Resolve(ChartPalette.Resolve(this._owner, rule), cell.Appearance);
        var colors = appearance.Palette ?? ChartPalette.GetEffectiveColors(this._owner);
        pen = appearance.OutlinePen?.ResolveBrush(colors, this._owner.ActualTheme);
        fill = appearance.Fill?.Resolve(colors, this._owner.ActualTheme);
        if (fill is not null)
        {
            if (appearance.FillOpacity is { } opacity && ChartPalette.GetHollowWidth(this._owner, false) == 0)
            {
                fill = fill with { Opacity = fill.Opacity * opacity };
            }

            return fill.RepresentativeColor;
        }

        if (cell.Appearance?.Palette is not null
            || rule?.Palette is not null
            || cell.Appearance?.PaletteIndex is not null
            || rule?.PaletteIndex is not null)
        {
            color = colors.GetColor(appearance.PaletteIndex ?? 0, this._owner.ActualTheme);
        }

        return appearance.FillOpacity is { } alpha && ChartPalette.GetHollowWidth(this._owner, false) == 0
            ? ChartColorSet.Fade(appearance.FillColor ?? color, alpha)
            : appearance.FillColor ?? color;
    }

    private (bool HighContrast, HeatmapColorScale? Scale, Color Low, Color High) GetColors()
    {
        if (this._accessibility.HighContrast)
        {
            return (true, null, this._settings.UIElementColor(UIElementType.Window),
                this._settings.UIElementColor(UIElementType.WindowText));
        }

        var theme = this._owner.ActualTheme;
        if (this._owner.ColorScale is null
            && ChartPalette.GetAssignedColors(this._owner) is { } palette)
        {
            var ramp = ChartPalette.CreateRamp(palette.GetColor(ChartPalette.GetAppearance(this._owner)?.PaletteIndex ?? 0, theme), 2);
            return (false, null, ramp.GetColor(0, theme), ramp.GetColor(1, theme));
        }

        var dark = theme == ElementTheme.Dark;
        var low = dark ? Color.FromArgb(255, 38, 48, 65) : Color.FromArgb(255, 225, 237, 250);
        var high = dark ? Color.FromArgb(255, 126, 199, 255) : Color.FromArgb(255, 8, 82, 160);
        return (false, this._owner.ColorScale?.ForTheme(theme), low, high);
    }

    public void RefreshLegend()
    {
        var source = ChartLegendSource.For(this._owner);
        if (this._owner.EffectiveData is not { HasValues: true } data)
        {
            source.Update(ChartLegendSwatch.Box, []);
            this._legend?.Update(false);
            return;
        }

        var (highContrast, scale, low, high) = this.GetColors();
        var stops = scale?.Stops;
        var minimum = stops?[0].Value ?? data.Minimum;
        var maximum = stops?[^1].Value ?? data.Maximum;
        var discrete = scale is { Interpolation: ChartColorInterpolationMode.Stepped or ChartColorInterpolationMode.Nearest };
        var count = discrete ? Math.Min(scale!.Stops.Count, 12) : minimum == maximum ? 1 : 7;
        var entries = new ChartLegendEntry[count];
        for (var index = 0; index < count; index++)
        {
            var fraction = count == 1 ? 0.5 : (double)index / (count - 1);
            var value = minimum * (1 - fraction) + maximum * fraction;
            var color = scale?.GetColor(value) ?? HeatmapColorScale.Interpolate(low, high, fraction);
            if (discrete && scale is not null)
            {
                var stop = scale.Stops[(int)Math.Round(fraction * (scale.Stops.Count - 1))];
                value = stop.Value;
                color = stop.Color;
            }

            entries[index] = new(FormatScaleValue(value), new SolidColorBrush(color), Stroke: highContrast ? this._owner.Foreground : null);
        }

        var lowLabel = FormatScaleValue(minimum);
        var highLabel = minimum == maximum
            ? null
            : FormatScaleValue(maximum, scale?.Interpolation == ChartColorInterpolationMode.Stepped ? "+" : string.Empty);
        source.Update(ChartLegendSwatch.Box, entries, scale: new ChartLegendScale(lowLabel, highLabel));
        this._legend?.Update(this._owner.ShowLegend, limitHeight: false);

        string FormatScaleValue(double value, string suffix = "")
        {
            var text = ChartInspectorPresenter.FormatValue(value, this._owner.ValueFormat) + suffix;
            return this._owner.LegendValueFormatter?.Invoke(
                       new ChartDataPoint(
                           ChartDataPointKind.HeatmapScaleValue, new ChartContextValue(text, value, scale), null, null, null), text)
                   ?? text;
        }
    }

    private float GetCornerRadius()
    {
        return double.IsFinite(this._owner.CellCornerRadius)
            ? (float)Math.Clamp(this._owner.CellCornerRadius, 0, Math.Min(this._layout.Width, this._layout.Height) / 2)
            : 0;
    }

    private int HitTest(Point pointer)
    {
        if (this._owner.EffectiveData is not { } data || !this._layout.TryHit(pointer, data, out var row, out var column))
        {
            return -1;
        }

        return data[row, column].HasValue ? row * data.ColumnCount + column : -1;
    }

    private int Move(int index, VirtualKey direction)
    {
        if (!this._layout.IsValid || this._owner.EffectiveData is not { } data)
        {
            return -1;
        }

        if (index < 0)
        {
            for (var start = 0; start < data.Count; start++)
            {
                if (data[start / data.ColumnCount, start % data.ColumnCount].HasValue)
                {
                    return start;
                }
            }

            return -1;
        }

        var row = index / data.ColumnCount;
        var column = index % data.ColumnCount;
        var dx = direction == VirtualKey.Left ? -1 : direction == VirtualKey.Right ? 1 : 0;
        var dy = direction == VirtualKey.Up ? -1 : direction == VirtualKey.Down ? 1 : 0;
        for (row += dy, column += dx; row >= 0 && row < data.RowCount && column >= 0 && column < data.ColumnCount; row += dy, column += dx)
        {
            if (data[row, column].HasValue)
            {
                return row * data.ColumnCount + column;
            }
        }

        return -1;
    }

    private ChartInspectionItem? ReadCell(int index)
    {
        if (!this._layout.IsValid || this._owner.EffectiveData is not { } data || index < 0 || index >= data.Count)
        {
            return null;
        }

        var row = index / data.ColumnCount;
        var column = index % data.ColumnCount;
        if (data[row, column] is not { } cell)
        {
            return null;
        }

        var bounds = this._layout.Cell(row, column);
        var (highContrast, scale, low, high) = this.GetColors();
        var color = this.GetCellColor(data, cell, scale, low, high, row, column, out _, out var fill);
        var swatch = fill?.CreateBrush() ?? new SolidColorBrush(color);
        return new ChartInspectionItem(
            new Point(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2), (ChartInspectionRow[])
            [
                new(GetLabel(data, row, column, cell), swatch, highContrast ? new SolidColorBrush(high) : null),
                new(ChartInspectorPresenter.FormatValue(cell.Value, this._owner.ValueFormat))
            ]);
    }

    private ChartDataPoint[] ReadContext(int index)
    {
        var data = this._owner.EffectiveData!;
        var row = index / data.ColumnCount;
        var column = index % data.ColumnCount;
        return [ChartDataPoint.At(this._owner, row, column)!];
    }

    internal static string GetLabel(HeatmapChartData data, int row, int column, HeatmapChartCell cell)
    {
        if (!string.IsNullOrEmpty(cell.Label))
        {
            return cell.Label;
        }

        if (cell.Timestamp is { } time)
        {
            return time.ToString("D", CultureInfo.CurrentCulture);
        }

        var rowLabel = data.RowLabels.Count == 0 ? null : data.RowLabels[row];
        var columnLabel = data.ColumnLabels.Count == 0 ? null : data.ColumnLabels[column];
        return WinUIResourceStrings.FormatDefault(
            "ListPairFormat", rowLabel ?? WinUIResourceStrings.FormatDefault("HeatmapRowFormat", row + 1),
            columnLabel ?? WinUIResourceStrings.FormatDefault("HeatmapColumnFormat", column + 1));
    }

    private void Highlight(int index)
    {
        this._selected = index;
        var visible = index >= 0 && this._layout.IsValid && this._owner.EffectiveData is { } data && index < data.Count;
        this._selection.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        if (visible)
        {
            var columns = this._owner.EffectiveData!.ColumnCount;
            var bounds = this._layout.Cell(index / columns, index % columns);
            this._selection.Stroke = this._owner.Foreground;
            this._selection.Width = bounds.Width;
            this._selection.Height = bounds.Height;
            this._selection.RadiusX = this._selection.RadiusY = this.GetCornerRadius();
            Canvas.SetLeft(this._selection, bounds.Left);
            Canvas.SetTop(this._selection, bounds.Top);
        }
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs args)
    {
        this.Render();
    }

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        this.CreateSurface();
        this.Render();
    }

    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        if (!ElementLifetime.IsConnected(this._owner))
        {
            this.RemoveSurface();
        }
    }

    private void CreateSurface()
    {
        if (this._surface is null)
        {
            this._surface = new CanvasControl { IsHitTestVisible = false };
            this._surface.Draw += this.OnDraw;
            this._plot.Children.Insert(0, this._surface);
        }
    }

    private void RemoveSurface()
    {
        this.ReleaseGrid();
        if (this._surface is not { } surface)
        {
            return;
        }

        this._surface = null;
        surface.Draw -= this.OnDraw;
        this._plot.Children.Remove(surface);
        surface.RemoveFromVisualTree();
    }
}
