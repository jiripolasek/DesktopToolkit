// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class SynthwaveArtwork : Grid
{
    public SynthwaveArtwork()
    {
        this.InitializeComponent();
        this.Waves.Data = CreateWaves();
    }

    private static PathGeometry CreateWaves()
    {
        var path = new PathGeometry();
        for (var i = 0; i <= 20; i++)
        {
            var phase = i / 20d;
            var curve = new PolyLineSegment();
            for (var x = 0; x <= 200; x++)
            {
                var t = x / 200d;
                var wave = Math.Sin((3.6 * t - .65 * phase) * Math.Tau);
                var y = 36 * wave * Math.Sin(t * Math.PI) + 8 * Math.Sin((t + phase) * Math.Tau);
                curve.Points.Add(new Point(x, 44 + y));
            }

            path.Figures.Add(new PathFigure { StartPoint = curve.Points[0], Segments = { curve } });
        }

        return path;
    }

    private void DrawGrid(object sender, SizeChangedEventArgs args)
    {
        var size = args.NewSize;
        var grid = new GeometryGroup();
        for (var x = 16; x < size.Width; x += 24)
        {
            grid.Children.Add(new LineGeometry { StartPoint = new(x, 0), EndPoint = new(x, size.Height) });
        }

        for (var y = 16; y < size.Height; y += 24)
        {
            grid.Children.Add(new LineGeometry { StartPoint = new(0, y), EndPoint = new(size.Width, y) });
        }

        this.GridLines.Data = grid;
    }
}
