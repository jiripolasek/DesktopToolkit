// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Charts;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Examples;

public sealed partial class ChartMarkersExample : Page
{
    public static readonly DependencyProperty SymbolSizeProperty = DependencyProperty.Register(
        nameof(SymbolSize), typeof(double), typeof(ChartMarkersExample), new PropertyMetadata(12d));

    public double SymbolSize
    {
        get => (double)this.GetValue(SymbolSizeProperty);
        set => this.SetValue(SymbolSizeProperty, value);
    }

    public ChartMarkersExample()
    {
        this.InitializeComponent();
        this.MarkersChart.XAxis = new(0.5, 7.5, showGridLines: false, showLabels: false) { ShowAxisLine = false };
        this.MarkersChart.YAxis = new(0, 100, showGridLines: true, showLabels: false) { ShowAxisLine = false };
        this.MarkersChart.GridLinePen = new ChartPen
        {
            Brush = ChartBrush.Solid(Colors.Gray) with { Opacity = 0.4 },
            DashStyle = ChartDashStyle.Dotted,
            Thickness = 1.5,
        };
        this.MarkersChart.CrosshairPen = new ChartPen { DashStyle = ChartDashStyle.Dashed };
    }

    private LineChartData CreateData(double size)
    {
        var marker = new ChartMarker
        {
            Size = size,
            OutlinePen = new ChartPen { Color = Colors.White, Thickness = 1.5 },
        };

        return new LineChartData(
        [
            Trace("Circle", ChartMarkerShape.Circle, 0, [73, 84, 78, 89, 80, 85, 77]),
            Trace("Square", ChartMarkerShape.Square, 1, [59, 52, 62, 54, 59, 51, 65]),
            Trace("Diamond", ChartMarkerShape.Diamond, 2, [32, 44, 37, 43, 30, 40, 35]),
            Trace("Triangle", ChartMarkerShape.Triangle, 3, [20, 12, 21, 14, 18, 11, 16]),
        ]);

        LineChartSeries Trace(string name, ChartMarkerShape shape, int slot, double[] values)
        {
            var color = ChartBrush.FromPalette(slot);
            return new LineChartSeries(name, values.Select((value, i) => new LineChartPoint(i + 1, value)).ToArray())
            {
                Pen = new ChartPen { Brush = color, Thickness = 2 },
                Marker = marker with { Shape = shape, Fill = color },
            };
        }
    }
}
