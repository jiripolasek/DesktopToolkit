// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Charts;

internal sealed partial class HeatmapCellLabels : IDisposable
{
    private readonly CanvasTextFormat _format;
    private readonly HeatmapChart _chart;
    private readonly ChartLabel _labels;
    private readonly Color? _foreground;
    private readonly string? _valueFormat;
    private readonly bool _mirror;
    private readonly Color _background;
    private readonly Color _dark;
    private readonly Color _light;
    private readonly double _threshold;

    [WinRT.DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
    private HeatmapCellLabels(HeatmapChart chart, ChartLabel labels, float fontSize, bool highContrast, Color window, Color text)
    {
        this._chart = chart;
        this._labels = labels;
        this._valueFormat = labels.ValueFormat ?? chart.ValueFormat;
        this._foreground = highContrast
            ? null
            : labels.TextColor
              ?? (labels.ContrastMode == ChartLabelContrastMode.Foreground && chart.Foreground is SolidColorBrush brush
                  ? ChartColorSet.Fade(brush.Color, brush.Opacity)
                  : null);
        this._mirror = chart.FlowDirection == FlowDirection.RightToLeft;
        this._background = highContrast ? window : BackgroundColor(chart);
        var first = highContrast ? window : Microsoft.UI.Colors.Black;
        var second = highContrast ? text : Microsoft.UI.Colors.White;
        var firstLuminance = ChartColorGenerator.Luminance(first);
        var secondLuminance = ChartColorGenerator.Luminance(second);
        (this._dark, this._light) = firstLuminance < secondLuminance ? (first, second) : (second, first);
        // Equal contrast ratios between the two available text colors.
        this._threshold = Math.Sqrt((firstLuminance + 0.05) * (secondLuminance + 0.05)) - 0.05;

        var family = chart.FontFamily.Source;
        this._format = new CanvasTextFormat
        {
            FontFamily = family == "XamlAutoFontFamily" ? "Segoe UI" : family,
            FontSize = fontSize,
            FontWeight = chart.FontWeight,
            FontStyle = chart.FontStyle,
            LocaleName = chart.Language,
            Direction = this._mirror ? CanvasTextDirection.RightToLeftThenTopToBottom : CanvasTextDirection.LeftToRightThenTopToBottom,
            HorizontalAlignment = labels.Position switch
            {
                ChartLabelPosition.Left => this._mirror ? CanvasHorizontalAlignment.Right : CanvasHorizontalAlignment.Left,
                ChartLabelPosition.Right => this._mirror ? CanvasHorizontalAlignment.Left : CanvasHorizontalAlignment.Right,
                _ => CanvasHorizontalAlignment.Center,
            },
            VerticalAlignment = labels.Position switch
            {
                ChartLabelPosition.Above => CanvasVerticalAlignment.Top,
                ChartLabelPosition.Below => CanvasVerticalAlignment.Bottom,
                _ => CanvasVerticalAlignment.Center,
            },
            WordWrapping = CanvasWordWrapping.NoWrap,
        };
    }

    public void Dispose()
    {
        this._format.Dispose();
    }

    internal static HeatmapCellLabels? Create(
        HeatmapChart chart,
        ChartLabel labels,
        HeatmapLayout layout,
        double textScale,
        bool highContrast,
        Color window,
        Color text)
    {
        var fontSize = (float)(labels.Size(chart) * textScale);
        return layout.Height < fontSize + 4 || layout.Width < fontSize / 2 + 4
            ? null
            : new HeatmapCellLabels(chart, labels, fontSize, highContrast, window, text);
    }

    internal void Draw(
        CanvasDrawingSession session,
        HeatmapChartCell cell,
        int row,
        int column,
        Rect bounds,
        double border,
        Color? color,
        ChartBrush? fill,
        double opacity)
    {
        var padding = 2 + border;
        var width = (float)(bounds.Width - 2 * padding);
        var height = (float)(bounds.Height - 2 * padding);
        if (width <= 0 || height < this._format.FontSize || this.GetText(cell, row, column) is not { Length: > 0 } text)
        {
            return;
        }

        using var layout = new CanvasTextLayout(session, text, this._format, width, height);
        var ink = layout.DrawBounds;
        if (ink.Left < 0 || ink.Top < 0 || ink.Right > width || ink.Bottom > height)
        {
            return;
        }

        var surface = color is { } solid ? this.Composite(CenterColor(fill, solid), opacity) : this._background;
        var foreground = this._foreground ?? (ChartColorGenerator.Luminance(surface) > this._threshold ? this._dark : this._light);
        var x = (float)(bounds.Left + padding);
        var y = (float)(bounds.Top + padding);
        if (!this._mirror)
        {
            session.DrawTextLayout(layout, x, y, foreground);
            return;
        }

        // XAML mirrors the surface. Keep the text readable at the same cell coordinates.
        var transform = session.Transform;
        try
        {
            session.Transform = Matrix3x2.CreateScale(-1, 1, new Vector2(x + width / 2, 0)) * transform;
            session.DrawTextLayout(layout, x, y, foreground);
        }
        finally
        {
            session.Transform = transform;
        }
    }

    private string? GetText(HeatmapChartCell cell, int row, int column)
    {
        return this._labels.Format(
            cell.Label, cell.Value, this._valueFormat, this._labels.Formatter is null ? null : ChartDataPoint.At(this._chart, row, column));
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
    private static Color BackgroundColor(HeatmapChart chart)
    {
        var surface = HierarchyChartPalette.Surface(chart.ActualTheme);
        return chart.Background is SolidColorBrush brush
            ? HeatmapColorScale.Interpolate(surface, brush.Color, brush.Opacity * brush.Color.A / 255)
            : surface;
    }

    private Color Composite(Color color, double opacity)
    {
        return color.A == 255 && opacity == 1 ? color : HeatmapColorScale.Interpolate(this._background, color, opacity * color.A / 255);
    }

    private static Color CenterColor(ChartBrush? brush, Color fallback)
    {
        if (brush?.GradientStops is not { Count: > 0 } stops)
        {
            return fallback;
        }

        var dx = brush.EndPoint.X - brush.StartPoint.X;
        var dy = brush.EndPoint.Y - brush.StartPoint.Y;
        var offset = ((0.5 - brush.StartPoint.X) * dx + (0.5 - brush.StartPoint.Y) * dy) / (dx * dx + dy * dy);
        offset = double.IsFinite(offset) ? Math.Clamp(offset, 0, 1) : 0;
        var index = 0;
        while (index < stops.Count && stops[index].Offset <= offset)
        {
            index++;
        }

        var left = stops[Math.Max(0, index - 1)];
        var right = stops[Math.Min(index, stops.Count - 1)];
        var color = left.Offset == right.Offset
            ? left.Color
            : HeatmapColorScale.Interpolate(left.Color, right.Color, (offset - left.Offset) / (right.Offset - left.Offset));
        return ChartColorSet.Fade(color, brush.Opacity);
    }
}
