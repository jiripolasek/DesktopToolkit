// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;

namespace JPSoftworks.DesktopToolkit.Charts;

public sealed partial class SpiderChart
{
    private InlineChartSource? _inline;
    private SpiderChartData? _inlineData;
    private ObservableCollection<SpiderSeries>? _inlineSeries;

    /// <summary>Gets the inline series used when Data is null. This is the default XAML content.</summary>
    public ObservableCollection<SpiderSeries> Series =>
        this._inlineSeries ??= (this._inline ??= new(this, this.Data is null, this.RefreshInline)).Create<SpiderSeries>();

    internal SpiderChartData? EffectiveData => this.Data ?? this._inlineData;

    private void RefreshInline(InlineChange change)
    {
        var previous = this._inlineData;
        this._inlineData = InlineChartSource.Snapshot(this.CreateSnapshot);
        if (change != InlineChange.Appearance)
        {
            ChartSelection.OnDataChanged(this, previous, this.EffectiveData, preserveIndices: change != InlineChange.Structure);
        }

        if (change == InlineChange.Structure && !ChartInteractionGroup.HasPreview(this))
        {
            this._presenter?.ClearInspection();
        }

        this._presenter?.Render();
    }

    private void UpdateSource(SpiderChartData? previous)
    {
        previous ??= this._inlineData;
        this._inline?.SetEnabled(this.Data is null);
        this._inlineData = this._inline is not null && this.Data is null && this.IsLoaded
            ? InlineChartSource.Snapshot(this.CreateSnapshot)
            : null;
        ChartSelection.OnDataChanged(this, previous, this.EffectiveData);
    }

    private SpiderChartData? CreateSnapshot()
    {
        if (this.Series.Count == 0 || this.Series[0].Points.Count < 3)
        {
            return null;
        }

        var axes = this.Series[0].Points.Select((point, index) =>
            new SpiderChartAxis(InlineChartSource.Title(point.Label, index), point.Minimum, point.Maximum)
            {
                ValueFormat = point.ValueFormat,
            }).ToArray();
        var profiles = this.Series.Select((series, index) =>
        {
            var values = series.Points.Select(point => double.IsFinite(point.Value) ? (double?)point.Value : null).ToArray();
            return new SpiderChartSeries(InlineChartSource.Title(series.Title, index), values, series.LineColor)
            {
                Key = series.Key,
                Pen = series.Pen,
                Marker = series.Marker,
                FillBrush = series.Fill,
                Appearance = series.Appearance,
            };
        }).ToArray();
        return new SpiderChartData(axes, profiles);
    }
}
