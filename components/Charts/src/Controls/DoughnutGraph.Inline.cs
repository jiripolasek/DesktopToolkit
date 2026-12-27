// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;

namespace JPSoftworks.DesktopToolkit.Charts;

public sealed partial class DoughnutGraph
{
    private InlineChartSource? _inline;
    private DoughnutGraphData? _inlineData;
    private ObservableCollection<DoughnutSlice>? _inlineSlices;

    /// <summary>Gets the inline slices used when Data is null. This is the default XAML content.</summary>
    public ObservableCollection<DoughnutSlice> Slices =>
        this._inlineSlices
            ??= (this._inline ??= new(this, this.Data is null, this.RefreshInline, usesPalette: true)).Create<DoughnutSlice>();

    internal DoughnutGraphData? EffectiveData => this.Data ?? this._inlineData;

    private void RefreshInline(InlineChange change)
    {
        var previous = this._inlineData;
        this._inlineData = InlineChartSource.Snapshot(this.CreateSnapshot);
        ApplyData(this, previous, this._inlineData, change);
    }

    private void UpdateSource(DoughnutGraphData? previous)
    {
        previous ??= this._inlineData;
        this._inline?.SetEnabled(this.Data is null);
        this._inlineData = this._inline is not null && this.Data is null && this.IsLoaded
            ? InlineChartSource.Snapshot(this.CreateSnapshot)
            : null;
        ApplyData(this, previous, this.EffectiveData, InlineChange.Structure);
    }

    private DoughnutGraphData? CreateSnapshot()
    {
        if (this.Slices.Count == 0)
        {
            return null;
        }

        var palette = ChartPalette.GetEffectiveColors(this);
        var series = this.Slices.Select((slice, index) =>
            new DoughnutGraphSeries(
                InlineChartSource.Title(slice.Title, index), slice.Color ?? palette.GetColor(ChartPalette.Slot(this, slice.Key, index), this.ActualTheme))
            {
                Key = slice.Key, Appearance = InlineChartSource.WithColor(slice.Appearance, slice.Color), Offset = slice.Offset,
            }).ToArray();
        return new DoughnutGraphData(series, this.Slices.Select(slice => slice.Value).ToArray());
    }
}
