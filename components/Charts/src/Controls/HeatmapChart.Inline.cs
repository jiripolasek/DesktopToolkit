// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;

namespace JPSoftworks.DesktopToolkit.Charts;

public sealed partial class HeatmapChart
{
    private InlineChartSource? _inline;
    private HeatmapChartData? _inlineData;
    private ObservableCollection<HeatmapRow>? _inlineRows;

    /// <summary>Gets the inline rows used when Data is null. This is the default XAML content.</summary>
    public ObservableCollection<HeatmapRow> Rows =>
        this._inlineRows ??= (this._inline ??= new(this, this.Data is null, this.RefreshInline)).Create<HeatmapRow>();

    internal HeatmapChartData? EffectiveData => this.Data ?? this._inlineData;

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

        this.RefreshLayout();
    }

    private void UpdateSource(HeatmapChartData? previous)
    {
        previous ??= this._inlineData;
        this._inline?.SetEnabled(this.Data is null);
        this._inlineData = this._inline is not null && this.Data is null && this.IsLoaded
            ? InlineChartSource.Snapshot(this.CreateSnapshot)
            : null;
        ChartSelection.OnDataChanged(this, previous, this.EffectiveData);
    }

    private HeatmapChartData? CreateSnapshot()
    {
        if (this.Rows.Count == 0)
        {
            return null;
        }

        var columns = this.Rows.Max(row => row.Cells.Count);
        var cells = new HeatmapChartCell?[this.Rows.Count, columns];
        var labels = new string?[columns];
        var keys = new string[columns];
        for (var row = 0; row < this.Rows.Count; row++)
        {
            var source = this.Rows[row].Cells;
            for (var column = 0; column < source.Count; column++)
            {
                var cell = source[column];
                labels[column] ??= cell.ColumnLabel;
                if (!string.IsNullOrWhiteSpace(cell.ColumnKey))
                {
                    if (keys[column] is { } existing && existing != cell.ColumnKey)
                    {
                        return null;
                    }

                    keys[column] = cell.ColumnKey;
                }

                if (double.IsFinite(cell.Value))
                {
                    cells[row, column] = new HeatmapChartCell(cell.Value, cell.Label, cell.Timestamp)
                    {
                        Key = cell.Key, Appearance = InlineChartSource.WithColor(cell.Appearance, cell.Color),
                    };
                }
            }
        }

        return new HeatmapChartData(
            cells, this.Rows.Select(row => row.Label).ToArray(), labels,
            this.Rows.All(row => !string.IsNullOrWhiteSpace(row.Key)) ? this.Rows.Select(row => row.Key!).ToArray() : null,
            Array.Exists(keys, string.IsNullOrWhiteSpace) ? null : keys);
    }
}
