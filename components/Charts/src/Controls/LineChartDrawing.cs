// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Charts;

internal sealed class LineChartDrawing(int series, ChartPen pen, Color? area, double baseline)
{
    private readonly List<Vector2[]> _runs = [];
    private readonly ChartDrawingLayer _stroke = new();
    private readonly ChartDrawingLayer? _fill = area is null ? null : new();
    private Grid? _strokeHost;
    private Grid? _areaHost;
    private bool _emphasized;

    public int Series => series;

    public bool HasArea => area is { A: > 0 };

    // Preserve endpoints and both extrema in sample order within each physical pixel.
    public void AddRun(List<Point> run, double scale)
    {
        var reduced = new List<Vector2>();
        for (var start = 0; start < run.Count;)
        {
            var column = Math.Floor(run[start].X * scale);
            var low = start;
            var high = start;
            var end = start + 1;
            while (end < run.Count && Math.Floor(run[end].X * scale) == column)
            {
                if (run[end].Y < run[low].Y)
                {
                    low = end;
                }

                if (run[end].Y > run[high].Y)
                {
                    high = end;
                }

                end++;
            }

            Append(start);
            var first = Math.Min(low, high);
            var second = Math.Max(low, high);
            if (first > start && first < end - 1)
            {
                Append(first);
            }

            if (second > first && second < end - 1)
            {
                Append(second);
            }

            if (end > start + 1)
            {
                Append(end - 1);
            }

            start = end;
        }

        this._runs.Add(reduced.ToArray());

        void Append(int index) => reduced.Add(new Vector2((float)run[index].X, (float)run[index].Y));
    }

    public void Attach(Canvas plot, CartesianPlotPresenter cartesian, Rect? clip, bool emphasized)
    {
        this._emphasized = emphasized;
        if (this._fill is not null)
        {
            this._areaHost = AttachLayer(this._fill, 1, session => this.Draw(session, true));
        }

        this._strokeHost = AttachLayer(this._stroke, 2, session => this.Draw(session, false));

        Grid AttachLayer(ChartDrawingLayer layer, int z, Action<CanvasDrawingSession> draw)
        {
            var host = layer.Attach(plot, draw, z);
            if (clip is { } bounds)
            {
                host.Clip = new RectangleGeometry { Rect = bounds };
            }

            cartesian.TrackSeriesVisual(host, series);
            return host;
        }
    }

    public void Emphasize(bool value)
    {
        if (value != this._emphasized)
        {
            this._emphasized = value;
            this._stroke.Invalidate();
        }
    }

    public void Preview(double scale, double offset)
    {
        Transform(this._areaHost);
        Transform(this._strokeHost);

        void Transform(Grid? host)
        {
            if (host?.Children.FirstOrDefault() is UIElement surface)
            {
                ElementCompositionPreview.GetElementVisual(surface).TransformMatrix =
                    Matrix4x4.CreateScale((float)scale, 1, 1) * Matrix4x4.CreateTranslation((float)offset, 0, 0);
            }
        }
    }

    private void Draw(CanvasDrawingSession session, bool fill)
    {
        if (this._runs.Count == 0)
        {
            return;
        }

        using var builder = new CanvasPathBuilder(session);
        foreach (var run in this._runs)
        {
            builder.BeginFigure(run[0]);
            for (var i = 1; i < run.Length; i++)
            {
                builder.AddLine(run[i]);
            }

            if (fill)
            {
                builder.AddLine(run[^1].X, (float)baseline);
                builder.AddLine(run[0].X, (float)baseline);
            }

            builder.EndFigure(fill ? CanvasFigureLoop.Closed : CanvasFigureLoop.Open);
        }

        using var geometry = CanvasGeometry.CreatePath(builder);
        if (fill)
        {
            session.FillGeometry(geometry, area!.Value);
        }
        else
        {
            using var style = pen.CreateCanvasStyle();
            session.DrawGeometry(geometry, pen.Color!.Value, (float)(pen.Thickness!.Value + (this._emphasized ? 1.5 : 0)), style);
        }
    }
}
