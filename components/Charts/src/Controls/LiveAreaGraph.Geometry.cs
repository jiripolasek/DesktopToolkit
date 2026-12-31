// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.Graphics.Canvas;

namespace JPSoftworks.DesktopToolkit.Charts;

public sealed partial class LiveAreaGraph
{
    private volatile ChartRenderingPreference _preference;
    private readonly List<SeriesGeometry> _geometries = [];
    private GeometryWindow? _window;

    private readonly record struct GeometryWindow(
        CanvasDevice Device, float Width, float Height, TimeSpan History, double Minimum, double Maximum,
        ChartAreaFillMode Fill, double Baseline, GraphSample Last, DateTimeOffset Time);

    private void ClearGeometries()
    {
        foreach (var geometry in this._geometries)
        {
            geometry.Dispose();
        }

        this._geometries.Clear();
        this._window = null;
    }

    private float PrepareGeometries(CanvasDevice device, float width, float height, RenderSnapshot snapshot)
    {
        var last = snapshot.Samples[snapshot.SampleCount - 1];
        var window = new GeometryWindow(device, width, height, snapshot.HistoryDuration, snapshot.Minimum, snapshot.Maximum,
            snapshot.AreaFillMode, snapshot.AreaFillBaseline, last, snapshot.GraphTime);

        // Only a settled, solid trace can slide without moving a brush, dash or endpoint.
        var cache = (this._preference == ChartRenderingPreference.PreferPerformance
                     || this._preference == ChartRenderingPreference.Auto && snapshot.SampleCount >= 256)
                    && snapshot.GraphTime.UtcTicks >= snapshot.HistoryDuration.Ticks
                    && snapshot.GraphTime - last.Timestamp >= last.TransitionDuration
                    && snapshot.MarkerPlacement == ChartMarkerPlacement.None && snapshot.LabelStyle is null
                    && snapshot.Outline.Width == 0 && snapshot.Selection.Outlined.Count == 0
                    && Array.TrueForAll(snapshot.Series, static series => series.Pen is null && series.Fill is null
                        && series.EdgeLineStyle != LiveGraphEdgeLineStyle.Dashed && series.Appearance?.OutlinePen is null);

        if (cache && this._window is { } previous && ReferenceEquals(previous.Last, last)
            && previous == (window with { Time = previous.Time }))
        {
            var fraction = (snapshot.GraphTime - previous.Time) / snapshot.HistoryDuration;
            if (fraction is >= 0 and <= 0.125)
            {
                return (float)(fraction * width);
            }
        }

        this.ClearGeometries();
        for (var index = 0; index < snapshot.Series.Length; index++)
        {
            this._geometries.Add(this.CreateSeriesGeometry(device, index, width, height, snapshot, cache));
        }

        this._window = cache ? window : null;
        return 0;
    }
}
