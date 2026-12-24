// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;
using System.Globalization;

namespace JPSoftworks.DesktopToolkit.Charts;

public sealed partial class LineChart
{
    private InlineChartSource? _inline;
    private ObservableCollection<LineSeries>? _inlineSeries;
    private LineChartData? _inlineData;
    private InlineMilestones? _inlineMilestones;

    /// <summary>Gets the inline series used when Data is null. This is the default XAML content.</summary>
    public ObservableCollection<LineSeries> Series =>
        this._inlineSeries ??= (this._inline ??= new(this, this.Data is null, this.RefreshInline)).Create<LineSeries>();

    internal LineChartData? EffectiveData => this.Data ?? this._inlineData;

    /// <summary>Gets the inline events used when <see cref="Milestones"/> is null, independently of the series source.</summary>
    public ObservableCollection<MilestoneItem> MilestoneItems =>
        (this._inlineMilestones ??= new(this, this.Milestones is null, () => OnMarksChanged(this))).Items;

    internal ChartMilestones? EffectiveMilestones => this.Milestones ?? this._inlineMilestones?.Snapshot;

    private void RefreshInline(InlineChange change)
    {
        var previous = this._inlineData;
        this._inlineData = this.CreateSnapshot();
        if (change == InlineChange.Structure)
        {
            this.OnDataChanged(previous);
            this.NavigationExtentChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (change == InlineChange.Value)
        {
            ChartSelection.OnDataChanged(this, previous, this._inlineData, preserveIndices: true);
        }

        this._presenter?.Render();
        this.OverviewChanged?.Invoke(this, EventArgs.Empty);
    }

    private LineChartData? CreateSnapshot()
    {
        return InlineChartSource.Snapshot(this.BuildSnapshot);
    }

    private LineChartData? BuildSnapshot()
    {
        if (this.Series.Count == 0)
        {
            return null;
        }

        bool? timeBased = null;
        var traces = new LineChartSeries[this.Series.Count];
        for (var index = 0; index < traces.Length; index++)
        {
            var series = this.Series[index];
            var points = new LineChartPoint[series.Points.Count];
            var ordered = true;
            for (var i = 0; i < points.Length; i++)
            {
                var item = series.Points[i];
                timeBased ??= item.Timestamp.HasValue;
                // Bindings can temporarily leave a mix of numeric and time coordinates.
                if (timeBased != item.Timestamp.HasValue || (!item.Timestamp.HasValue && double.IsInfinity(item.X)))
                {
                    return null;
                }

                double? y = double.IsFinite(item.Y) ? item.Y : null;
                var point = item.Timestamp is { } time
                    ? new LineChartPoint(time, y)
                    : new LineChartPoint(double.IsNaN(item.X) ? i : item.X, y);
                points[i] = point with { Key = string.IsNullOrWhiteSpace(item.Key) ? null : item.Key, Appearance = item.Appearance, };
                if (i > 0 && (point.Timestamp < points[i - 1].Timestamp || point.X < points[i - 1].X))
                {
                    ordered = false;
                }
            }

            // Preserve declaration order for equal coordinates without changing the source collection.
            int[]? order = null;
            if (!ordered)
            {
                var indices = Enumerable.Range(0, points.Length);
                order = timeBased == true
                    ? indices.OrderBy(i => points[i].Timestamp).ToArray()
                    : indices.OrderBy(i => points[i].X).ToArray();
            }

            var title = string.IsNullOrWhiteSpace(series.Title) ? (index + 1).ToString(CultureInfo.CurrentCulture) : series.Title;
            var key = string.IsNullOrWhiteSpace(series.Key) ? null : series.Key;
            traces[index] = series.CreateSnapshot(title, key, points, order);
        }

        return new LineChartData(traces);
    }
}
