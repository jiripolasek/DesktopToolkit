// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;
using System.Globalization;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Charts;

public sealed partial class BarChart
{
    private InlineChartSource? _inline;
    private ObservableCollection<BarSeries>? _inlineSeries;
    private BarChartData? _inlineData;
    private object _inlineIdentity = new();

    internal object ItemSourceIdentity => (object?)this.Data ?? this._inlineIdentity;

    /// <summary>Gets the inline series used when Data is null. This is the default XAML content.</summary>
    public ObservableCollection<BarSeries> Series =>
        this._inlineSeries ??= (this._inline ??= new(this, this.Data is null, this.RefreshInline)).Create<BarSeries>();

    internal BarChartData? EffectiveData => this.Data ?? this._inlineData;

    private void OnDataSourceChanged(BarChartData? previous)
    {
        previous ??= this._inlineData;
        this._inlineIdentity = new();
        this._inline?.SetEnabled(this.Data is null);
        this._inlineData = this._inline is not null && this.Data is null && this.IsLoaded ? this.CreateSnapshot() : null;
        ChartSelection.OnDataChanged(this, previous, this.EffectiveData);
    }

    private void RefreshInline(InlineChange change)
    {
        var previous = this._inlineData;
        this._inlineData = this.CreateSnapshot();
        if (change == InlineChange.Structure)
        {
            this._inlineIdentity = new();
        }

        if (change != InlineChange.Appearance)
        {
            ChartSelection.OnDataChanged(this, previous, this._inlineData, preserveIndices: change == InlineChange.Value);
        }

        this._presenter?.Render();
    }

    private BarChartData? CreateSnapshot()
    {
        return InlineChartSource.Snapshot(this.BuildSnapshot);
    }

    private BarChartData? BuildSnapshot()
    {
        if (this.Series.Count == 0)
        {
            return null;
        }

        var count = this.Series.Max(series => series.Items.Count);
        var categories = new string[count];
        var keys = new string[count];
        var rows = new BarChartSeries[this.Series.Count];
        for (var index = 0; index < rows.Length; index++)
        {
            var series = this.Series[index];
            var values = new double?[count];
            var styles = new (Brush? Fill, ChartAppearance? Appearance)[count];
            for (var column = 0; column < series.Items.Count; column++)
            {
                var item = series.Items[column];
                if (!string.IsNullOrEmpty(item.Label))
                {
                    categories[column] ??= item.Label;
                }

                if (!string.IsNullOrWhiteSpace(item.Key))
                {
                    if (keys[column] is { } existing && existing != item.Key)
                    {
                        return null;
                    }

                    keys[column] = item.Key;
                }

                values[column] = double.IsFinite(item.Value) ? item.Value : null;
                styles[column] = (item.Fill, item.Appearance);
            }

            var title = string.IsNullOrWhiteSpace(series.Title) ? (index + 1).ToString(CultureInfo.CurrentCulture) : series.Title;
            rows[index] = new BarChartSeries(title, values, series.Fill, copy: false)
            {
                Key = string.IsNullOrWhiteSpace(series.Key) ? null : series.Key,
                Appearance = series.GetAppearance(),
                Stroke = series.Stroke,
                ItemStyles = styles,
            };
        }

        for (var column = 0; column < count; column++)
        {
            categories[column] ??= (column + 1).ToString(CultureInfo.CurrentCulture);
        }

        // A binding can supply keys over several updates. Only publish a complete set.
        var keyed = !Array.Exists(keys, string.IsNullOrEmpty);
        return new BarChartData(categories, rows, keyed ? keys : null);
    }
}
