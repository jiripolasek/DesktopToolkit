// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Identifies the source of a measurement independently of its key or index.</summary>
public enum ChartDataPointKind
{
    /// <summary>A point on a line or area.</summary>
    LinePoint,

    /// <summary>A marker on a scatter plot.</summary>
    ScatterPoint,

    /// <summary>A bar segment in a category.</summary>
    Bar,

    /// <summary>A cell at a row and column.</summary>
    HeatmapCell,

    /// <summary>A treemap, icicle or sunburst node.</summary>
    HierarchyNode,

    /// <summary>A Sankey node.</summary>
    SankeyNode,

    /// <summary>A Sankey ribbon connecting two nodes.</summary>
    SankeyLink,

    /// <summary>A doughnut slice.</summary>
    DoughnutSlice,

    /// <summary>A funnel stage.</summary>
    FunnelStage,

    /// <summary>A value on a spider chart axis.</summary>
    SpiderValue,

    /// <summary>The current gauge reading.</summary>
    GaugeValue,

    /// <summary>A gauge threshold band.</summary>
    GaugeBand,

    /// <summary>A single usage reading.</summary>
    UsageValue,

    /// <summary>A stacked usage segment.</summary>
    UsageSegment,

    /// <summary>A live series sample.</summary>
    LiveSample,

    /// <summary>A cohort value in a funnel flow legend.</summary>
    FunnelCohort,

    /// <summary>A color scale reading in a heatmap legend.</summary>
    HeatmapScaleValue,
}

/// <summary>A measurement in the source snapshot, independent of plot coordinates and drawing order.</summary>
public sealed class ChartDataPoint
{
    // Index only snapshots that need key lookup. Do not retain earlier data or chart controls.
    private static readonly ConditionalWeakTable<object, Dictionary<string, int>> KeyIndices = new();

    /// <summary>Gets the kind of source measurement.</summary>
    public ChartDataPointKind Kind { get; }

    /// <summary>Gets the source node key for a Sankey link, otherwise null.</summary>
    public string? SourceKey => (this.Context.Item as SankeyChartLink)?.SourceKey;

    /// <summary>Gets the target node key for a Sankey link, otherwise null.</summary>
    public string? TargetKey => (this.Context.Item as SankeyChartLink)?.TargetKey;

    /// <summary>Gets the same data supplied to chart inspection and context menus.</summary>
    public ChartContextValue Context { get; }

    /// <summary>Gets the source series index, or the heatmap row. Hierarchy and Sankey points have no series index.</summary>
    public int? SeriesIndex => this.Context.SeriesIndex;

    /// <summary>Gets the source index within a series or collection, if applicable. Nodes use their key.</summary>
    public int? Index { get; }

    /// <summary>Gets the source heatmap row, or null for other measurements.</summary>
    public int? RowIndex => this.Kind == ChartDataPointKind.HeatmapCell ? this.SeriesIndex : null;

    /// <summary>Gets the source heatmap column, or null for other measurements.</summary>
    public int? ColumnIndex => this.Kind == ChartDataPointKind.HeatmapCell ? this.Index : null;

    /// <summary>Gets the bar category, funnel stage or spider axis, or null for other measurements.</summary>
    public int? CategoryIndex =>
        this.Kind is ChartDataPointKind.Bar or ChartDataPointKind.FunnelStage or ChartDataPointKind.FunnelCohort
            or ChartDataPointKind.SpiderValue
            ? this.Index
            : null;

    /// <summary>Gets the optional series or heatmap row key.</summary>
    public string? SeriesKey { get; }

    /// <summary>Gets the optional point, category, cell, node or link key.</summary>
    public string? Key { get; }

    internal ChartDataPoint(ChartDataPointKind kind, ChartContextValue context, int? index, string? seriesKey, string? key)
    {
        this.Kind = kind;
        this.Context = context;
        this.Index = index;
        this.SeriesKey = seriesKey;
        this.Key = key;
    }

    internal static ChartDataPoint SankeyNode(ChartContextValue context, string key)
    {
        return new(ChartDataPointKind.SankeyNode, context, null, null, key);
    }

    internal static ChartDataPoint SankeyLink(ChartContextValue context, int index, string? key)
    {
        return new(ChartDataPointKind.SankeyLink, context, index, null, key);
    }

    internal static ChartDataPoint Stage(FunnelChartStage stage, int index)
    {
        return new(
            ChartDataPointKind.FunnelStage, new ChartContextValue(stage.Label, stage.Value, stage, CategoryIndex: index), index, null,
            stage.Key);
    }

    internal static ChartDataPoint Node(HierarchyChartNode node)
    {
        return new(ChartDataPointKind.HierarchyNode, new ChartContextValue(node.Label, node.Value, node), null, null, node.Key);
    }

    internal static ChartDataPoint? At(Control chart, int series, int index)
    {
        switch (chart)
        {
            case ScatterChart { EffectiveData: { } scatter } when (uint)series < (uint)scatter.Series.Count:
                var markers = scatter.Series[series];
                if ((uint)index < (uint)markers.Points.Count && !markers.IsMissing(index))
                {
                    var point = markers.Points[index];
                    return new(
                        ChartDataPointKind.ScatterPoint, new ChartContextValue(markers.Name, point.Y, point, series, X: point.X), index,
                        markers.Key, point.Key);
                }

                break;
            case LineChart { EffectiveData: { } line } when (uint)series < (uint)line.Series.Count:
                var trace = line.Series[series];
                if ((uint)index < (uint)trace.SelectionPoints.Count && trace.SelectionPoints[index] is { Y: not null } sample)
                {
                    return new(
                        ChartDataPointKind.LinePoint,
                        new ChartContextValue(trace.Name, sample.Y, sample, series, X: sample.X, Timestamp: sample.Timestamp), index,
                        trace.Key, sample.Key);
                }

                break;
            case BarChart { EffectiveData: { } bar } when (uint)series < (uint)bar.Series.Count && (uint)index < (uint)bar.Categories.Count:
                var bars = bar.Series[series];
                if (bars.Values[index] is double value)
                {
                    return new(
                        ChartDataPointKind.Bar,
                        new ChartContextValue(bars.Name, value, bars, series, index, Category: bar.Categories[index]), index, bars.Key,
                        bar.CategoryKeys?[index]);
                }

                break;
            case HeatmapChart { EffectiveData: { } heat } when (uint)series < (uint)heat.RowCount && (uint)index < (uint)heat.ColumnCount:
                if (heat[series, index] is { } cell)
                {
                    return new(
                        ChartDataPointKind.HeatmapCell,
                        new ChartContextValue(
                            HeatmapChartPresenter.GetLabel(heat, series, index, cell), cell.Value, cell, series, index, X: index,
                            Timestamp: cell.Timestamp), index, heat.RowKeys?[series], cell.Key);
                }

                break;
        }

        return null;
    }

    internal Identity GetIdentity()
    {
        return new(
            this.Kind, this.Kind == ChartDataPointKind.HeatmapCell ? null : this.SeriesKey, this.Key, this.RowIndex, this.Index,
            this.SourceKey);
    }

    internal ChartDataPoint? Resolve(Control chart, object? data)
    {
        return Resolve(chart, data, this.GetIdentity());
    }

    internal static ChartDataPoint? Resolve(Control chart, object? data, Identity identity)
    {
        if (identity.Key is null)
        {
            return null;
        }

        if (data is SankeyChartData sankey)
        {
            if (identity.Kind is ChartDataPointKind.SankeyNode or ChartDataPointKind.HierarchyNode)
            {
                return sankey.NodePoint(identity.Key);
            }

            return identity.Kind == ChartDataPointKind.SankeyLink
                   && sankey.LinkPoint(identity.Key) is { } link
                   && link.SourceKey == identity.SourceKey
                ? link
                : null;
        }

        if (data is HierarchyChartData hierarchy)
        {
            return hierarchy.FindNode(identity.Key) is { } node ? Node(node) : null;
        }

        if (data is HeatmapChartData heat)
        {
            if (identity.Row is int row
                && identity.Index is int column
                && (uint)row < (uint)heat.RowCount
                && (uint)column < (uint)heat.ColumnCount
                && heat[row, column]?.Key == identity.Key)
            {
                return At(chart, row, column);
            }

            return FindCell(chart, heat, identity.Key);
        }

        var series = FindSeries(data, identity.SeriesLookupKey);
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
            LineChartData line => Find(line.Series[series].SelectionPoints, key, static point => point.Key, hint),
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

    internal static string? SeriesKeyAt(object? data, int index)
    {
        return data switch
        {
            ScatterChartData scatter when (uint)index < (uint)scatter.Series.Count => scatter.Series[index].Key,
            LineChartData line when (uint)index < (uint)line.Series.Count => line.Series[index].Key,
            BarChartData bar when (uint)index < (uint)bar.Series.Count => bar.Series[index].Key,
            HierarchyChartData tree when (uint)index < (uint)tree.Root.Children.Count => tree.Root.Children[index].Key,
            _ => null,
        };
    }

    internal static int FindSeries(object? data, string? key)
    {
        return data switch
        {
            ScatterChartData scatter => Find(scatter.Series, key, static series => series.Key),
            LineChartData line => Find(line.Series, key, static series => series.Key),
            BarChartData bar => Find(bar.Series, key, static series => series.Key),
            HierarchyChartData tree => Find(tree.Root.Children, key, static node => node.Key),
            _ => -1,
        };
    }

    internal static int FindCategory(IReadOnlyList<string> keys, string key)
    {
        return Find(keys, key, static value => value);
    }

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

    private static Dictionary<string, int> BuildIndex<T>(IReadOnlyList<T> items, Func<T, string?> getKey)
    {
        return KeyIndices.GetValue(
            items, _ =>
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

    internal readonly record struct Identity(
        ChartDataPointKind Kind,
        string? SeriesKey,
        string? Key,
        int? Row,
        int? Index,
        string? SourceKey)
    {
        public string? SeriesLookupKey => this.Kind == ChartDataPointKind.SankeyLink ? this.SourceKey : this.SeriesKey;
    }
}
