// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;

namespace JPSoftworks.DesktopToolkit.Charts;

public sealed partial class LiveAreaGraph
{
    private InlineChartSource? _inline;
    private LiveGraphSeriesCollection? _inlineData;
    private ObservableCollection<LiveSeries>? _inlineTraces;

    /// <summary>Gets the inline traces used when SeriesSource is null. This is the default XAML content.</summary>
    /// <remarks>Configure traces on the UI thread before starting a producer. The columns are available before Loaded.</remarks>
    public ObservableCollection<LiveSeries> Traces =>
        this._inlineTraces ??= (this._inline ??= new(this, this.SeriesSource is null, this.RefreshInline,
            usesPalette: true, liveColumns: true)).Create<LiveSeries>();

    private void RefreshInline(InlineChange change)
    {
        this._inlineData = InlineChartSource.Snapshot(this.CreateSnapshot);
        this.ApplySeriesSource(this._inlineData, change);
    }

    private void UpdateSource()
    {
        this._inline?.SetEnabled(this.SeriesSource is null);
        this._inlineData = this._inline is not null && this.SeriesSource is null
            ? InlineChartSource.Snapshot(this.CreateSnapshot) : null;
        this.ApplySeriesSource(this.SeriesSource ?? this._inlineData);
    }

    private LiveGraphSeriesCollection? CreateSnapshot()
    {
        if (this.Traces.Count == 0)
        {
            return null;
        }

        var palette = ChartPalette.GetEffectiveColors(this);
        var columns = this.Traces.Select((trace, index) =>
        {
            var color = trace.Color ?? palette.GetColor(index, this.ActualTheme);
            return new LiveGraphSeries(InlineChartSource.Title(trace.Title, index), color, trace.FillColor ?? ChartColorSet.Fade(color, 0.22))
            {
                Key = trace.Key,
                Marker = trace.Marker,
                Pen = trace.Pen,
                Appearance = trace.Appearance,
            };
        }).ToArray();
        return new LiveGraphSeriesCollection(columns);
    }
}
