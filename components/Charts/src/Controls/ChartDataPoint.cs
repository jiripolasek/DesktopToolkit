// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>A measurement in the source snapshot, independent of plot coordinates and drawing order.</summary>
public sealed class ChartDataPoint
{
    // Index only snapshots that need key lookup. Do not retain earlier data or chart controls.
    private static readonly ConditionalWeakTable<object, Dictionary<string, int>> KeyIndices = new();

    /// <summary>Gets the same data supplied to chart inspection and context menus.</summary>
    public ChartContextValue Context { get; }

    /// <summary>Gets the source series index, or the heatmap row. A hierarchy node has no series index.</summary>
    public int? SeriesIndex => this.Context.SeriesIndex;

    /// <summary>Gets the source point index, bar category or heatmap column. A hierarchy node uses its key.</summary>
    public int? Index { get; }

    /// <summary>Gets the source heatmap row, or null for other measurements.</summary>
    public int? RowIndex => this.Context.Item is HeatmapChartCell ? this.SeriesIndex : null;

    /// <summary>Gets the source heatmap column, or null for other measurements.</summary>
    public int? ColumnIndex => this.Context.Item is HeatmapChartCell ? this.Index : null;

    /// <summary>Gets the source bar category, or null for other measurements.</summary>
    public int? CategoryIndex => this.Context.Item is BarChartSeries ? this.Index : null;

    /// <summary>Gets the optional series key.</summary>
    public string? SeriesKey { get; }

    /// <summary>Gets the optional point, category, cell or node key.</summary>
    public string? Key { get; }

    private ChartDataPoint(ChartContextValue context, int? index, string? seriesKey, string? key)
    {
        this.Context = context;
        this.Index = index;
        this.SeriesKey = seriesKey;
        this.Key = key;
    }

    internal static ChartDataPoint Node(HierarchyChartNode node) =>
        new(new ChartContextValue(node.Label, node.Value, node), null, null, node.Key);

    internal static ChartDataPoint? At(Control chart, int series, int index)
    {
        switch (chart)
        {
            case ScatterChart { Data: { } scatter } when (uint)series < (uint)scatter.Series.Count:
                var markers = scatter.Series[series];
                if ((uint)index < (uint)markers.Points.Count)
                {
                    var point = markers.Points[index];
                    return new(new ChartContextValue(markers.Name, point.Y, point, series, X: point.X), index, markers.Key, point.Key);
                }

                break;
            case LineChart { Data: { } line } when (uint)series < (uint)line.Series.Count:
                var trace = line.Series[series];
                if ((uint)index < (uint)trace.Points.Count && trace.Points[index] is { Y: not null } sample)
                {
                    return new(new ChartContextValue(trace.Name, sample.Y, sample, series, X: sample.X, Timestamp: sample.Timestamp),
                        index, trace.Key, sample.Key);
                }

                break;
            case BarChart { Data: { } bar } when (uint)series < (uint)bar.Series.Count && (uint)index < (uint)bar.Categories.Count:
                var bars = bar.Series[series];
                if (bars.Values[index] is double value)
                {
                    return new(new ChartContextValue(bars.Name, value, bars, series, index, Category: bar.Categories[index]),
                        index, bars.Key, bar.CategoryKeys?[index]);
                }

                break;
            case HeatmapChart { Data: { } heat } when (uint)series < (uint)heat.RowCount && (uint)index < (uint)heat.ColumnCount:
                if (heat[series, index] is { } cell)
                {
                    return new(new ChartContextValue(HeatmapChartPresenter.GetLabel(heat, series, index, cell),
                        cell.Value, cell, series, index, X: index, Timestamp: cell.Timestamp), index, heat.RowKeys?[series], cell.Key);
                }

                break;
        }

        return null;
    }

    internal readonly record struct Identity(string? SeriesKey, string? Key, int? Row, int? Index);

    internal Identity GetIdentity() => new(this.RowIndex is null ? this.SeriesKey : null, this.Key, this.RowIndex, this.Index);

    internal ChartDataPoint? Resolve(Control chart, object? data) => Resolve(chart, data, this.GetIdentity());

    internal static ChartDataPoint? Resolve(Control chart, object? data, Identity identity)
    {
        if (identity.Key is null)
        {
            return null;
        }

        if (data is HierarchyChartData hierarchy)
        {
            return hierarchy.FindNode(identity.Key) is { } node ? Node(node) : null;
        }

        if (data is HeatmapChartData heat)
        {
            if (identity.Row is int row && identity.Index is int column && (uint)row < (uint)heat.RowCount
                && (uint)column < (uint)heat.ColumnCount && heat[row, column]?.Key == identity.Key)
            {
                return At(chart, row, column);
            }

            return FindCell(chart, heat, identity.Key);
        }

        var series = FindSeries(data, identity.SeriesKey);
        return series < 0 ? null : FindPoint(chart, data, series, identity.Key, identity.Index);
    }

    internal static ChartDataPoint? FindCell(Control chart, HeatmapChartData heat, string key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return null;
        }

        var cells = KeyIndices.GetValue(heat, static source => IndexCells((HeatmapChartData)source));
        return cells.TryGetValue(key, out var slot) ? At(chart, slot / heat.ColumnCount, slot % heat.ColumnCount) : null;
    }

    private static Dictionary<string, int> IndexCells(HeatmapChartData heat)
    {
        var cells = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var row = 0; row < heat.RowCount; row++)
        {
            for (var column = 0; column < heat.ColumnCount; column++)
            {
                if (heat[row, column]?.Key is { } key)
                {
                    cells.Add(key, row * heat.ColumnCount + column);
                }
            }
        }

        return cells;
    }

    internal static ChartDataPoint? FindPoint(Control chart, object? data, int series, string? key, int? hint = null)
    {
        var index = data switch
        {
            ScatterChartData scatter => Find(scatter.Series[series].Points, key, static point => point.Key, hint),
            LineChartData line => Find(line.Series[series].Points, key, static point => point.Key, hint),
            BarChartData { CategoryKeys: { } keys } => Find(keys, key, static value => value, hint),
            _ => -1,
        };
        return index < 0 ? null : At(chart, series, index);
    }

    internal static void ValidateKeys<T>(IEnumerable<T> items, Func<T, string?> key, string parameter)
    {
        HashSet<string>? keys = null;
        foreach (var item in items)
        {
            if (key(item) is { } value && (string.IsNullOrWhiteSpace(value) || !(keys ??= new(StringComparer.Ordinal)).Add(value)))
            {
                throw new ArgumentException("Keys must be nonempty and unique within the collection.", parameter);
            }
        }
    }

    internal static string? SeriesKeyAt(object? data, int index) => data switch
    {
        ScatterChartData scatter when (uint)index < (uint)scatter.Series.Count => scatter.Series[index].Key,
        LineChartData line when (uint)index < (uint)line.Series.Count => line.Series[index].Key,
        BarChartData bar when (uint)index < (uint)bar.Series.Count => bar.Series[index].Key,
        HierarchyChartData tree when (uint)index < (uint)tree.Root.Children.Count => tree.Root.Children[index].Key,
        _ => null,
    };

    internal static int FindSeries(object? data, string? key) => data switch
    {
        ScatterChartData scatter => Find(scatter.Series, key, static series => series.Key),
        LineChartData line => Find(line.Series, key, static series => series.Key),
        BarChartData bar => Find(bar.Series, key, static series => series.Key),
        HierarchyChartData tree => Find(tree.Root.Children, key, static node => node.Key),
        _ => -1,
    };

    internal static int FindCategory(IReadOnlyList<string> keys, string key) => Find(keys, key, static value => value);

    private static int Find<T>(IReadOnlyList<T> items, string? key, Func<T, string?> getKey, int? hint = null)
    {
        if (key is null)
        {
            return -1;
        }

        if (hint is int position && (uint)position < (uint)items.Count && getKey(items[position]) == key)
        {
            return position;
        }

        if (items.Count > 32)
        {
            if (!KeyIndices.TryGetValue(items, out var indices))
            {
                indices = BuildIndex(items, getKey);
            }

            return indices.GetValueOrDefault(key, -1);
        }

        for (var index = 0; index < items.Count; index++)
        {
            if (getKey(items[index]) == key)
            {
                return index;
            }
        }

        return -1;
    }

    private static Dictionary<string, int> BuildIndex<T>(IReadOnlyList<T> items, Func<T, string?> getKey) =>
        KeyIndices.GetValue(items, _ =>
        {
            var indices = new Dictionary<string, int>(StringComparer.Ordinal);
            for (var i = 0; i < items.Count; i++)
            {
                if (getKey(items[i]) is { } key)
                {
                    indices.Add(key, i);
                }
            }

            return indices;
        });
}
