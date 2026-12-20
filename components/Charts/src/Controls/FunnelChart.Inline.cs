// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;

namespace JPSoftworks.DesktopToolkit.Charts;

public sealed partial class FunnelChart
{
    private InlineChartSource? _inline;
    private FunnelChartData? _inlineData;
    private ObservableCollection<FunnelStage>? _inlineStages;
    private ObservableCollection<FunnelSeries>? _inlineSeries;

    /// <summary>Gets the inline stages used when Data is null. This is the default XAML content.</summary>
    public ObservableCollection<FunnelStage> Stages =>
        this._inlineStages ??= (this._inline ??= new(this, this.Data is null, this.RefreshInline)).Create<FunnelStage>();

    /// <summary>Gets the inline series used when Data is null. Cohorts take precedence over Stages.</summary>
    public ObservableCollection<FunnelSeries> Series =>
        this._inlineSeries ??= (this._inline ??= new(this, this.Data is null, this.RefreshInline)).Create<FunnelSeries>();

    internal FunnelChartData? EffectiveData => this.Data ?? this._inlineData;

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

        this.Render();
    }

    private void UpdateSource(FunnelChartData? previous)
    {
        previous ??= this._inlineData;
        this._inline?.SetEnabled(this.Data is null);
        this._inlineData = this._inline is not null && this.Data is null && this.IsLoaded
            ? InlineChartSource.Snapshot(this.CreateSnapshot)
            : null;
        ChartSelection.OnDataChanged(this, previous, this.EffectiveData);
    }

    private FunnelChartData? CreateSnapshot()
    {
        if (this.Series.Count > 0)
        {
            var labels = this.Series[0].Stages.Select((stage, index) => InlineChartSource.Title(stage.Label, index)).ToArray();
            var cohorts = this.Series.Select((series, index) => new FunnelChartSeries(
                InlineChartSource.Title(series.Title, index), series.Stages.Select(stage => stage.Value).ToArray(), series.Fill)
            {
                Key = series.Key, Appearance = series.Appearance,
            }).ToArray();
            return FunnelChartData.FromSeries(labels, cohorts).WithStageStyles(this.Series[0].Stages);
        }

        return this.Stages.Count == 0
            ? null
            : new FunnelChartData(
                this.Stages.Select((stage, index) =>
                        new FunnelChartStage(InlineChartSource.Title(stage.Label, index), stage.Value, stage.Fill) { Key = stage.Key })
                    .ToArray());
    }
}
