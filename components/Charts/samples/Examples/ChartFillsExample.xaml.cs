// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Charts;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Examples;

public sealed partial class ChartFillsExample : Page
{
    public static readonly DependencyProperty AreaOpacityProperty = DependencyProperty.Register(
        nameof(AreaOpacity), typeof(double), typeof(ChartFillsExample), new PropertyMetadata(65d));

    public double AreaOpacity
    {
        get => (double)this.GetValue(AreaOpacityProperty);
        set => this.SetValue(AreaOpacityProperty, value);
    }

    private ChartBrush Solid { get; } = ChartBrush.Solid(Colors.DodgerBlue);

    private ChartBrush Linear { get; } = ChartBrush.LinearGradient(Colors.MediumPurple, Colors.Lavender);

    private ChartBrush Stops { get; } = ChartBrush.LinearGradient(
        [
            new(0, Colors.Teal),
            new(0.35, Colors.MediumSeaGreen),
            new(0.7, Colors.Goldenrod),
            new(1, Colors.OrangeRed),
        ]) with
        {
            EndPoint = new(1, 0)
        };

    private ChartBrush Palette { get; } = ChartBrush.FromPalette(1, ChartPalette.Sunset) with { EndPoint = new(1, 0) };

    public ChartFillsExample()
    {
        this.InitializeComponent();
    }

    private LineChartData CreateData(ChartBrush brush, double opacity)
    {
        return new(
        [
            new LineChartSeries("Load", [new(0, 14), new(1, 41), new(2, 32), new(3, 65), new(4, 48), new(5, 58)])
            {
                Pen = new ChartPen { Brush = brush, Thickness = 3 }, Fill = brush with { Opacity = opacity / 100 },
            }
        ]);
    }
}
