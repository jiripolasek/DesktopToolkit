// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Windows.Foundation;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Charts;

internal sealed class LineChartDrawing(int series, ChartPen pen, Color? area, double baseline)
{
    private readonly List<Vector2[]> _runs = [];
    private ChartDrawingLayer? _stroke;
    private ChartDrawingLayer? _fill;
    private bool _emphasized;

    public int Series => series;

    public bool HasArea => area is { A: > 0 };

    // Preserve endpoints and both extrema in sample order within each physical pixel.
    public void AddRun(List<Point> run, double scale)
    {
        var reduced = new List<Vector2>();
        Span<int> indices = stackalloc int[4];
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

            foreach (var index in ColumnSamples(indices, start, end, low, high))
            {
                reduced.Add(new Vector2((float)run[index].X, (float)run[index].Y));
            }

            start = end;
        }

        this._runs.Add(reduced.ToArray());
    }

    // Reduce directly from the ordered snapshot. Only the emitted vertices need a Y projection.
    internal void AddTrace(LineChartData data, LineChartSeries trace, CartesianPlotLayout layout, double scale,
        int first, int end, LineChartExtrema? cache)
    {
        const int block = LineChartExtrema.BlockSize;
        var blocks = cache?.Blocks;
        var points = trace.PointSpan;
        Span<int> indices = stackalloc int[4];
        var reduced = new List<Vector2>(Math.Min(end - first, 4 * (int)Math.Ceiling(layout.Bounds.Width * scale)));
        for (var start = first; start < end;)
        {
            var column = Column(start);
            var low = start;
            var high = start;
            var i = start;
            do
            {
                var min = i;
                var max = i;
                if (blocks is not null && i % block == 0 && end - i >= block && Column(i + block - 1) == column)
                {
                    (min, max) = blocks[i / block];
                    i += block;
                }
                else
                {
                    i++;
                }

                if (points[min].Y.GetValueOrDefault() < points[low].Y.GetValueOrDefault())
                {
                    low = min;
                }

                if (points[max].Y.GetValueOrDefault() > points[high].Y.GetValueOrDefault())
                {
                    high = max;
                }
            }
            while (i < end && Column(i) == column);

            foreach (var index in ColumnSamples(indices, start, i, low, high))
            {
                ref readonly var point = ref points[index];
                reduced.Add(new Vector2((float)layout.MapX(data.GetX(point)), (float)layout.MapY(point.Y.GetValueOrDefault())));
            }

            start = i;
        }

        this._runs.Add(reduced.ToArray());

        double Column(int index) => Math.Floor((float)layout.MapX(data.GetX(trace.PointSpan[index])) * scale);
    }

    private static ReadOnlySpan<int> ColumnSamples(Span<int> indices, int start, int end, int low, int high)
    {
        var count = 0;
        indices[count++] = start;
        var first = Math.Min(low, high);
        var second = Math.Max(low, high);
        if (first > start && first < end - 1)
        {
            indices[count++] = first;
        }

        if (second > first && second < end - 1)
        {
            indices[count++] = second;
        }

        if (end > start + 1)
        {
            indices[count++] = end - 1;
        }

        return indices[..count];
    }

    public void Attach(ChartDrawingFrame frame, CartesianPlotPresenter cartesian, Rect? clip, bool emphasized)
    {
        this._emphasized = emphasized;
        if (area is not null)
        {
            this._fill = frame.Add(session => this.Draw(session, true), 1, clip);
            cartesian.TrackSeriesVisual(this._fill.Host, series);
        }

        this._stroke = frame.Add(session => this.Draw(session, false), 2, clip);
        cartesian.TrackSeriesVisual(this._stroke.Host, series);
    }

    // Keep dense series on at most two surfaces, with all fills behind the strokes.
    internal static void AttachGroup(List<LineChartDrawing> drawings, ChartDrawingFrame frame, CartesianPlotPresenter cartesian, Rect? clip)
    {
        ChartDrawingLayer? fill = drawings.Exists(static d => d.HasArea) ? frame.Add(session => DrawAll(session, true), 1, clip) : null;
        var stroke = frame.Add(session => DrawAll(session, false), 2, clip);
        foreach (var drawing in drawings)
        {
            drawing._fill = fill;
            drawing._stroke = stroke;
        }

        void DrawAll(CanvasDrawingSession session, bool areas)
        {
            foreach (var drawing in drawings)
            {
                if (!areas || drawing.HasArea)
                {
                    drawing.Draw(session, areas, cartesian.SeriesOpacity(drawing.Series));
                }
            }
        }
    }

    public void Emphasize(bool value)
    {
        if (value != this._emphasized)
        {
            this._emphasized = value;
            this._stroke?.Invalidate();
        }
    }

    public void Preview(double scale, double offset)
    {
        var transform = Matrix4x4.CreateScale((float)scale, 1, 1) * Matrix4x4.CreateTranslation((float)offset, 0, 0);
        this._fill?.Preview(transform);
        this._stroke?.Preview(transform);
    }

    private void Draw(CanvasDrawingSession session, bool fill, double opacity = 1)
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
            session.FillGeometry(geometry, ChartColorSet.Fade(area!.Value, opacity));
        }
        else
        {
            using var style = pen.CreateCanvasStyle();
            session.DrawGeometry(geometry, ChartColorSet.Fade(pen.Color!.Value, opacity),
                (float)(pen.Thickness!.Value + (this._emphasized ? 1.5 : 0)), style);
        }
    }
}
