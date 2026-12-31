// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;
using System.Globalization;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Charts;

public sealed partial class ScatterChart
{
    private InlineChartSource? _inline;
    private ObservableCollection<ScatterSeries>? _inlineSeries;
    private ScatterChartData? _inlineData;
    private InlineMilestones? _inlineMilestones;

    /// <summary>Gets the inline series used when Data is null. This is the default XAML content.</summary>
    public ObservableCollection<ScatterSeries> Series =>
        this._inlineSeries ??= (this._inline ??= new(this, this.Data is null, this.RefreshInline)).Create<ScatterSeries>();

    internal ScatterChartData? EffectiveData => this.Data ?? this._inlineData;

    /// <summary>Gets the inline events used when <see cref="Milestones"/> is null, independently of the series source.</summary>
    public ObservableCollection<MilestoneItem> MilestoneItems =>
        (this._inlineMilestones ??= new(this, this.Milestones is null, () => OnMarksChanged(this))).Items;

    internal ChartMilestones? EffectiveMilestones => this.Milestones ?? this._inlineMilestones?.Snapshot;

    private void RefreshInline(InlineChange change)
    {
        var previous = this._inlineData;
        this._inlineData = this.CreateSnapshot();
        var preserve = change != InlineChange.Structure;
        if (change != InlineChange.Appearance)
        {
            ChartSelection.OnDataChanged(this, previous, this._inlineData, preserveIndices: preserve);
        }

        if (!preserve && !ChartInteractionGroup.HasPreview(this))
        {
            this._presenter?.ClearInspection();
        }

        if (preserve || !this.ApplyViewport(this.Viewport, navigate: false))
        {
            this._presenter?.Render(keepDrag: change < InlineChange.Coordinates);
        }
    }

    private ScatterChartData? CreateSnapshot()
    {
        return InlineChartSource.Snapshot(this.BuildSnapshot);
    }

    private ScatterChartData? BuildSnapshot()
    {
        if (this.Series.Count == 0)
        {
            return null;
        }

        var traces = new ScatterChartSeries[this.Series.Count];
        for (var index = 0; index < traces.Length; index++)
        {
            var series = this.Series[index];
            var points = new ScatterChartPoint[series.Points.Count];
            HashSet<int>? missing = null;
            Brush?[]? fills = null;
            for (var i = 0; i < points.Length; i++)
            {
                var item = series.Points[i];
                if (!double.IsFinite(item.X) || !double.IsFinite(item.Y))
                {
                    // Reserve the slot so an incomplete binding never shifts another point's index.
                    (missing ??= []).Add(i);
                    continue;
                }

                points[i] = new ScatterChartPoint(item.X, item.Y, item.Label)
                {
                    Key = string.IsNullOrWhiteSpace(item.Key) ? null : item.Key, Appearance = item.GetAppearance(),
                };
                if (item.Fill is { } fill)
                {
                    fills ??= new Brush?[points.Length];
                    fills[i] = fill;
                }
            }

            var title = string.IsNullOrWhiteSpace(series.Title) ? (index + 1).ToString(CultureInfo.CurrentCulture) : series.Title;
            traces[index] = new ScatterChartSeries(title, points, null, copy: false)
            {
                Key = string.IsNullOrWhiteSpace(series.Key) ? null : series.Key,
                Appearance = series.GetAppearance(),
                FillBrush = series.Fill,
                StrokeBrush = series.Stroke,
                PointFills = fills,
                MissingPoints = missing,
            };
        }

        return new ScatterChartData(traces);
    }
}
