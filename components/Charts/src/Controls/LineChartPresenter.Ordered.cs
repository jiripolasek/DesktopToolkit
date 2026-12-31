// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Charts;

internal sealed partial class LineChartPresenter
{
    private OrderedTrace[]? _ordered;
    private LineChartExtrema[]? _extrema;
    private bool? _aligned;
    private int _columnWidth;

    private int ColumnCount => this._ordered is null ? this._columns.Count : this.PointCount / this._columnWidth;

    private int PointCount => this._ordered is { } traces ? traces[0].Count * traces.Length : this._points.Count;

    private int ColumnStart(int column) => this._ordered is null ? this._columns[column] : column * this._columnWidth;

    private PlottedPoint Sample(int index) => this._ordered is { } traces
        ? traces[index % traces.Length].Sample(index / traces.Length)
        : this._points[index];

    private void HighlightSeries(int index)
    {
        this._cartesian.HighlightSeries(index);
        if (this._ordered is { Length: > 1 })
        {
            foreach (var layer in this._layers)
            {
                layer.Invalidate();
            }
        }
    }

    private IEnumerable<TraceSegment> Nearby(double x)
    {
        foreach (var trace in this._ordered!)
        {
            foreach (var segment in trace.Nearby(x))
            {
                yield return segment;
            }
        }
    }

    private void TrimProjectionBuffers()
    {
        this._points.TrimExcess();
        this._segments.TrimExcess();
        this._columns.TrimExcess();
    }

    private void ReleaseExtrema()
    {
        if (this._extrema is { } summaries)
        {
            foreach (var summary in summaries)
            {
                summary.Cancel();
            }

            this._extrema = null;
        }
    }

    private void OnPlotUnloaded(object sender, Microsoft.UI.Xaml.RoutedEventArgs args) => this.ReleaseExtrema();

    private void TryDrawOrdered(LineChartData data, CartesianPlotLayout layout, Brush[] brushes, ChartPen[] pens,
        ChartAppearance[] styles, ChartDrawingFrame frame, bool cache)
    {
        var visible = this._visibleSeries;
        if (visible.Length == 0 || this._owner.Interpolation != LineChartInterpolation.Linear
            || this._owner.DataLabel is { Visible: true } || ChartPalette.GetAppearanceSelector(this._owner) is not null)
        {
            return;
        }

        var points = data.Series[visible[0]].Points;
        var (first, end) = this._hasViewport
            ? FindVisibleRange(points, data.GetX, layout.X, neighbors: 2)
            : (0, points.Count);
        if (end - first < 2048 || points.Count > int.MaxValue / visible.Length || !ChartDrawingLayer.Fits(this._plot))
        {
            return;
        }

        var traces = new OrderedTrace[visible.Length];
        for (var slot = 0; slot < visible.Length; slot++)
        {
            var index = visible[slot];
            var series = data.Series[index];
            var (filled, baseline) = this.GetArea(series, layout);
            if (series.HasGaps || series.HasRepeatedX || series.HasPointAppearance || series.Points.Count != points.Count
                || !layout.Y.Contains(series.MinimumY) || !layout.Y.Contains(series.MaximumY)
                || styles[index] is not { Marker: null, MarkerShape: null, MarkerSize: null, LabelPosition: null or ChartLabelPosition.None }
                || ChartSelection.IsOutlined(this._owner, index)
                || this.CreateDrawing(series, index, pens[index], filled, baseline) is not { } drawing)
            {
                this._drawings.Clear();
                return;
            }

            traces[slot] = new OrderedTrace(data, series, index, brushes[index], layout, first, end, filled ? baseline : null);
            this._drawings.Add(drawing);
        }

        // Aligned snapshots can be inspected in series order without merging or sorting the samples.
        if (!(this._aligned ??= HasSharedCoordinates(data, visible)))
        {
            this._drawings.Clear();
            return;
        }

        this._ordered = traces;
        this._columnWidth = ChartSelection.EffectiveUnit(this._owner) == ChartSelectionUnit.DataPoint ? 1 : visible.Length;
        if (this._points.Capacity > 8192)
        {
            this.TrimProjectionBuffers();
        }

        if (cache && this._plot.IsLoaded && points.Count >= 16_384)
        {
            this._extrema ??= visible.Select(index => new LineChartExtrema(data.Series[index])).ToArray();
        }

        var scale = this._plot.XamlRoot?.RasterizationScale ?? 1;
        for (var slot = 0; slot < visible.Length; slot++)
        {
            var drawing = this._drawings[slot];
            drawing.AddTrace(data, data.Series[drawing.Series], layout, scale, first, end, this._extrema?[slot]);
            drawing.Emphasize(ChartSelection.IsEmphasized(this._owner, drawing.Series));
        }

        Rect? clip = this.NeedsClip ? this._plotBounds : null;
        if (visible.Length == 1)
        {
            this._drawings[0].Attach(frame, this._cartesian, clip, ChartSelection.IsEmphasized(this._owner, visible[0]));
        }
        else
        {
            LineChartDrawing.AttachGroup(this._drawings, frame, this._cartesian, clip);
        }
    }

    private static bool HasSharedCoordinates(LineChartData data, int[] visible)
    {
        var first = data.Series[visible[0]].PointSpan;
        for (var slot = 1; slot < visible.Length; slot++)
        {
            var other = data.Series[visible[slot]].PointSpan;
            for (var i = 0; i < first.Length; i++)
            {
                if (first[i].X != other[i].X || first[i].Timestamp != other[i].Timestamp)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private sealed class OrderedTrace(
        LineChartData data, LineChartSeries series, int seriesIndex, Brush brush, CartesianPlotLayout layout,
        int first, int end, double? baseline)
    {
        private readonly (int First, int End) _visible = FindVisibleRange(series.Points, data.GetX, layout.X, neighbors: 0);

        internal int Count => this._visible.End - this._visible.First;

        internal PlottedPoint Sample(int index)
        {
            var point = this._visible.First + index;
            return new PlottedPoint(this.Position(point), series, seriesIndex, brush, series.SourceIndex(point));
        }

        internal IEnumerable<TraceSegment> Nearby(double x)
        {
            // Include the segment crossing the pointer even if neither endpoint is nearby.
            var (low, high) = FindVisibleRange(series.Points, point => layout.MapX(data.GetX(point)), x - 8, x + 8, neighbors: 1);
            var start = Math.Max(first, low);
            var stop = Math.Min(end, high);
            if (start >= stop)
            {
                yield break;
            }

            var previous = this.Position(start);
            for (var i = start + 1; i < stop; i++)
            {
                var next = this.Position(i);
                yield return new TraceSegment(previous, next, baseline, baseline, seriesIndex, null);
                previous = next;
            }
        }

        private Point Position(int index)
        {
            ref readonly var point = ref series.PointSpan[index];
            return new Point(layout.MapX(data.GetX(point)), layout.MapY(point.Y.GetValueOrDefault()));
        }
    }
}
