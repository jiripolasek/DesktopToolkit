// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;
using Windows.UI.ViewManagement;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>The data selected by pointing at a chart. Unsupported units use series interaction.</summary>
public enum ChartSelectionUnit
{
    /// <summary>Select a series or top-level branch.</summary>
    Series,

    /// <summary>Select an individual measurement, cell, node or link on charts that support it.</summary>
    DataPoint,

    /// <summary>Select a category across bars or a column of cells.</summary>
    Category,
}

/// <summary>Controls the transient visual feedback for a series.</summary>
public enum ChartHighlightEffect
{
    /// <summary>Leave the plot unchanged.</summary>
    None,

    /// <summary>Fade the other series.</summary>
    DimOthers,

    /// <summary>Strengthen the active line or outline the active marks.</summary>
    Emphasize,

    /// <summary>Strengthen the active series and fade the others.</summary>
    EmphasizeAndDimOthers,
}

/// <summary>Combines persistent visual effects without changing the selected items.</summary>
[Flags]
public enum ChartSelectionEffect
{
    /// <summary>Keep the selection without drawing feedback.</summary>
    None = 0,

    /// <summary>Fade unselected series or flows. Other point selections use a marker.</summary>
    DimOthers = 1,

    /// <summary>Strengthen the selected line or mark.</summary>
    Emphasize = 2,

    /// <summary>Strengthen the selection and fade the others.</summary>
    EmphasizeAndDimOthers = Emphasize | DimOthers,

    /// <summary>Apply the selection outline pen or the contrasting default edge.</summary>
    Outline = 4,
}

/// <summary>The committed selection. Its source indices are independent of sorting in the plot.</summary>
public sealed class ChartSelectionItem
{
    /// <summary>Gets the kind of target.</summary>
    public ChartSelectionUnit Unit { get; }

    /// <summary>Gets the source series or row index.</summary>
    public int? SeriesIndex { get; }

    /// <summary>Gets the selected measurement.</summary>
    public ChartDataPoint? Point { get; }

    /// <summary>Gets the series key when provided.</summary>
    public string? SeriesKey { get; }

    /// <summary>Gets the selected bar category or heatmap column.</summary>
    public int? CategoryIndex { get; }

    /// <summary>Gets the category key when provided.</summary>
    public string? CategoryKey { get; }

    private bool IsKeyedCell => this.Point is { Kind: ChartDataPointKind.HeatmapCell, Key: not null };

    internal int? Ordinal => this.CategoryIndex ?? (this.Point is null ? this.SeriesIndex : this.Point.Index);

    internal (int? Series, int? Index, string? Key) Target =>
        (this.SeriesIndex, this.CategoryIndex ?? this.Point?.Index, this.Point?.Index is null ? this.Point?.Key : null);

    internal (ChartSelectionUnit Unit, string? Series, int? SeriesIndex, string? Key, int? Index) Identity =>
        (this.Unit, this.IsKeyedCell ? null : this.Point?.SourceKey ?? this.SeriesKey,
            this.SeriesKey is not null || this.IsKeyedCell ? null : this.SeriesIndex, this.Point?.Key ?? this.CategoryKey,
            this.Point?.Key is null && this.CategoryKey is null ? this.Point?.Index ?? this.CategoryIndex : null);

    internal ChartSelectionItem(Control owner, int index)
    {
        this.Unit = ChartSelectionUnit.Series;
        this.SeriesIndex = index;
        this.SeriesKey = ChartSelection.KeyAt(owner, index);
    }

    internal ChartSelectionItem(ChartDataPoint point)
    {
        this.Unit = ChartSelectionUnit.DataPoint;
        this.Point = point;
        this.SeriesIndex = point.SeriesIndex;
        this.SeriesKey = point.SeriesKey;
    }

    internal ChartSelectionItem(int index, string? categoryKey)
    {
        this.Unit = ChartSelectionUnit.Category;
        this.CategoryIndex = index;
        this.CategoryKey = categoryKey;
    }
}

/// <summary>Controls independent previews and persistent selection of a series or measurement.</summary>
public static class ChartSelection
{
    /// <summary>Identifies the OutlinePen attached property.</summary>
    public static readonly DependencyProperty OutlinePenProperty = DependencyProperty.RegisterAttached(
        "OutlinePen", typeof(ChartPen), typeof(ChartSelection), ChartProperty.Metadata(
            null, static target => target switch
            {
                ChartBase => ChartBase.SelectionOutlinePenProperty,
                ChartRangeBase => ChartRangeBase.SelectionOutlinePenProperty,
                _ => null,
            }));

    /// <summary>Identifies the pointer and keyboard selection mode.</summary>
    public static readonly DependencyProperty ModeProperty = DependencyProperty.RegisterAttached(
        "Mode", typeof(ListViewSelectionMode), typeof(ChartSelection), ChartProperty.Metadata(
            ListViewSelectionMode.None, static target => target switch
            {
                ChartBase => ChartBase.SelectionModeProperty,
                ChartRangeBase => ChartRangeBase.SelectionModeProperty,
                _ => null,
            }, OnChanged));

    private static readonly object Unsupported = new();

    internal static readonly DependencyProperty RevisionProperty = DependencyProperty.RegisterAttached(
        "SelectionRevision", typeof(int), typeof(ChartSelection), new PropertyMetadata(0));

    /// <summary>Identifies the Unit attached property.</summary>
    public static readonly DependencyProperty UnitProperty = DependencyProperty.RegisterAttached(
        "Unit", typeof(ChartSelectionUnit), typeof(ChartSelection), ChartProperty.Metadata(
            ChartSelectionUnit.Series, static target => target switch
            {
                ChartBase => ChartBase.SelectionUnitProperty,
                ChartRangeBase => ChartRangeBase.SelectionUnitProperty,
                _ => null,
            }, OnChanged));

    /// <summary>Identifies the committed selection. Observe this property to update a details panel.</summary>
    public static readonly DependencyProperty SelectedItemProperty = DependencyProperty.RegisterAttached(
        "SelectedItem", typeof(ChartSelectionItem), typeof(ChartSelection), ChartProperty.Metadata(
            null, static target => target switch
            {
                ChartBase => ChartBase.SelectedItemProperty,
                ChartRangeBase => ChartRangeBase.SelectedItemProperty,
                _ => null,
            }, OnChanged));

    /// <summary>Identifies the HoverEffect attached property.</summary>
    public static readonly DependencyProperty HoverEffectProperty = DependencyProperty.RegisterAttached(
        "HoverEffect", typeof(ChartHighlightEffect), typeof(ChartSelection), ChartProperty.Metadata(
            ChartHighlightEffect.None, static target => target switch
            {
                ChartBase => ChartBase.HoverEffectProperty,
                ChartRangeBase => ChartRangeBase.HoverEffectProperty,
                _ => null,
            }, OnChanged));

    /// <summary>Identifies the SelectionEffect attached property.</summary>
    public static readonly DependencyProperty SelectionEffectProperty = DependencyProperty.RegisterAttached(
        "SelectionEffect", typeof(ChartSelectionEffect), typeof(ChartSelection), ChartProperty.Metadata(
            ChartSelectionEffect.DimOthers, static target => target switch
            {
                ChartBase => ChartBase.SelectionEffectProperty,
                ChartRangeBase => ChartRangeBase.SelectionEffectProperty,
                _ => null,
            }, OnChanged));

    internal static readonly DependencyProperty EmphasizedIndexProperty = DependencyProperty.RegisterAttached(
        "EmphasizedIndex", typeof(int), typeof(ChartSelection), new PropertyMetadata(-1));

    /// <summary>Identifies the SelectedIndex attached property.</summary>
    public static readonly DependencyProperty SelectedIndexProperty = DependencyProperty.RegisterAttached(
        "SelectedIndex", typeof(int), typeof(ChartSelection), ChartProperty.Metadata(
            -1, static target => target switch
            {
                ChartBase => ChartBase.SelectedIndexProperty,
                ChartRangeBase => ChartRangeBase.SelectedIndexProperty,
                _ => null,
            }, OnChanged));

    /// <summary>Identifies the OutlineBrush attached property.</summary>
    public static readonly DependencyProperty OutlineBrushProperty = DependencyProperty.RegisterAttached(
        "OutlineBrush", typeof(SolidColorBrush), typeof(ChartSelection), ChartProperty.Metadata(
            null, static target => target switch
            {
                ChartBase => ChartBase.SelectionOutlineBrushProperty,
                ChartRangeBase => ChartRangeBase.SelectionOutlineBrushProperty,
                _ => null,
            }));

    /// <summary>Gets the pen for selection outlines.</summary>
    public static ChartPen? GetOutlinePen(DependencyObject chart)
    {
        return (ChartPen?)chart.GetValue(OutlinePenProperty);
    }

    /// <summary>Sets the pen for selection outlines. Null restores the default.</summary>
    public static void SetOutlinePen(DependencyObject chart, ChartPen? value)
    {
        chart.SetValue(OutlinePenProperty, value);
    }

    /// <summary>Gets the input mode. Programmatic selection is always available.</summary>
    [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewSelectionMode))]
    public static ListViewSelectionMode GetMode(DependencyObject chart)
    {
        return (ListViewSelectionMode)chart.GetValue(ModeProperty);
    }

    /// <summary>Sets the input mode. Single enables selection with one setting.</summary>
    public static void SetMode(DependencyObject chart, ListViewSelectionMode mode)
    {
        if (GetMode(chart) != mode)
        {
            chart.SetValue(ModeProperty, mode);
        }
    }

    /// <summary>Gets whether the control supports chart selection, even before data is assigned.</summary>
    public static bool IsSupported(Control chart)
    {
        return Data(chart) != Unsupported;
    }

    /// <summary>Gets the model for observing batched item selection changes.</summary>
    public static ChartSelectionModel GetModel(Control chart)
    {
        var source = ChartLegendSource.For(chart);
        return source.SupportsSelection ? source.Selection : throw new ArgumentException("Expected a chart control.", nameof(chart));
    }

    /// <summary>Gets the current immutable selection.</summary>
    public static IReadOnlyList<ChartSelectionItem> GetSelectedItems(Control chart)
    {
        return GetModel(chart).SelectedItems;
    }

    internal static void Invalidate(Control chart)
    {
        chart.SetValue(RevisionProperty, (int)chart.GetValue(RevisionProperty) + 1);
    }

    /// <summary>Selects a bar category or heatmap column across all series.</summary>
    public static bool TrySelectCategory(Control chart, int index)
    {
        if (ItemAt(chart, ChartSelectionUnit.Category, 0, index) is not { } item)
        {
            return false;
        }

        GetModel(chart).Replace(chart, [item]);
        return true;
    }

    /// <summary>Replaces the point selection as one operation. An invalid position leaves it unchanged.</summary>
    public static bool TrySelectPointsByIndex(Control chart, params (int SeriesIndex, int PointIndex)[] points)
    {
        return TrySelectPointsByIndex(chart, points, ChartSelectionChangeReason.Programmatic);
    }

    internal static bool TrySelectPointsByIndex(
        Control chart,
        (int SeriesIndex, int PointIndex)[] points,
        ChartSelectionChangeReason reason)
    {
        ArgumentNullException.ThrowIfNull(points);
        if (chart is not (BarChart or LineChart or ScatterChart or HeatmapChart))
        {
            return false;
        }

        var model = GetModel(chart);
        if (model.TryReusePoints(points))
        {
            return true;
        }

        var items = new ChartSelectionItem[points.Length];
        for (var i = 0; i < points.Length; i++)
        {
            var (series, index) = points[i];
            if (!ChartSeriesVisibility.IsNotHidden(chart, series) || ChartDataPoint.At(chart, series, index) is not { } point)
            {
                return false;
            }

            items[i] = new ChartSelectionItem(point);
        }

        model.Replace(chart, items, reason);
        return true;
    }

    /// <summary>Gets the selection unit. SankeyChart defaults to DataPoint. Other charts default to Series.</summary>
    public static ChartSelectionUnit GetUnit(DependencyObject chart)
    {
        return ReadUnit(chart, UnitProperty);
    }

    internal static ChartSelectionUnit ReadUnit(DependencyObject chart, DependencyProperty property)
    {
        var unit = (ChartSelectionUnit)chart.GetValue(property);
        // Before WinUI applies the theme, honor either spelling without installing a local default.
        if (unit == ChartSelectionUnit.Series
            && chart is SankeyChart sankey
            && sankey.ReadLocalValue(ChartBase.SelectionUnitProperty) == DependencyProperty.UnsetValue
            && sankey.ReadLocalValue(UnitProperty) == DependencyProperty.UnsetValue
            && !ChartProperty.HasSetter(sankey.Style, ChartBase.SelectionUnitProperty)
            && !ChartProperty.HasSetter(sankey.Style, UnitProperty))
        {
            return ChartSelectionUnit.DataPoint;
        }

        return unit;
    }

    // A shared style can request a unit that a particular chart cannot hit-test.
    internal static ChartSelectionUnit EffectiveUnit(Control chart)
    {
        return GetUnit(chart) switch
        {
            ChartSelectionUnit.DataPoint when chart is BarChart or LineChart or ScatterChart or HeatmapChart or HierarchyChartBase
                or SankeyChart => ChartSelectionUnit.DataPoint,
            ChartSelectionUnit.Category when chart is BarChart or HeatmapChart => ChartSelectionUnit.Category,
            _ => ChartSelectionUnit.Series,
        };
    }

    /// <summary>Changes the pointer and keyboard unit without altering committed items.</summary>
    public static void SetUnit(DependencyObject chart, ChartSelectionUnit value)
    {
        chart.SetValue(UnitProperty, value);
    }

    /// <summary>Gets the effect when pointing at a series in the plot.</summary>
    public static ChartHighlightEffect GetHoverEffect(DependencyObject chart)
    {
        return (ChartHighlightEffect)chart.GetValue(HoverEffectProperty);
    }

    /// <summary>Sets the transient series effect independently of selection.</summary>
    public static void SetHoverEffect(DependencyObject chart, ChartHighlightEffect value)
    {
        chart.SetValue(HoverEffectProperty, value);
    }

    /// <summary>Gets the persistent effect. Series default to dimming. Points use a marker.</summary>
    public static ChartSelectionEffect GetSelectionEffect(DependencyObject chart)
    {
        return (ChartSelectionEffect)chart.GetValue(SelectionEffectProperty);
    }

    /// <summary>Sets the combined persistent selection effects.</summary>
    public static void SetSelectionEffect(DependencyObject chart, ChartSelectionEffect value)
    {
        chart.SetValue(SelectionEffectProperty, value);
    }

    /// <summary>Gets the committed item, or null when the chart has no selection. Hover never changes this value.</summary>
    public static ChartSelectionItem? GetSelectedItem(DependencyObject chart)
    {
        return (ChartSelectionItem?)chart.GetValue(SelectedItemProperty);
    }

    /// <summary>Gets the selected source measurement. Returns null for a series selection.</summary>
    public static ChartDataPoint? GetSelectedPoint(DependencyObject chart)
    {
        return GetSelectedItem(chart)?.Point;
    }

    internal static void CommitPoint(Control owner, ChartDataPoint? point)
    {
        GetModel(owner).Replace(owner, point is null ? [] : [new ChartSelectionItem(point)]);
    }

    /// <summary>Selects a source point by index, or a cell by row and column. Gaps and invalid positions return false.</summary>
    public static bool TrySelectPoint(Control chart, int seriesIndex, int pointIndex)
    {
        if (chart is not (BarChart or LineChart or ScatterChart or HeatmapChart))
        {
            return false;
        }

        if (GetModel(chart).TryReusePoints([(seriesIndex, pointIndex)]))
        {
            return true;
        }

        if (!ChartSeriesVisibility.IsNotHidden(chart, seriesIndex) || ChartDataPoint.At(chart, seriesIndex, pointIndex) is not { } point)
        {
            return false;
        }

        CommitPoint(chart, point);
        return true;
    }

    /// <summary>Selects a line or scatter point, or a bar, by series and measurement key.</summary>
    public static bool TrySelectPoint(Control chart, string seriesKey, string pointKey)
    {
        return TrySelectPointsByKey(chart, (seriesKey, pointKey));
    }

    /// <summary>Replaces points by key. Missing, hidden or empty measurements leave the selection unchanged.</summary>
    public static bool TrySelectPointsByKey(Control chart, params (string SeriesKey, string PointKey)[] points)
    {
        ArgumentNullException.ThrowIfNull(points);
        if (chart is not (BarChart or LineChart or ScatterChart))
        {
            return false;
        }

        var data = Data(chart);
        var items = new ChartSelectionItem[points.Length];
        for (var i = 0; i < points.Length; i++)
        {
            var (seriesKey, pointKey) = points[i];
            var series = ChartDataPoint.FindSeries(data, seriesKey);
            if (series < 0
                || !ChartSeriesVisibility.IsNotHidden(chart, series)
                || ChartDataPoint.FindPoint(chart, data, series, pointKey) is not { } point)
            {
                return false;
            }

            items[i] = new ChartSelectionItem(point);
        }

        GetModel(chart).Replace(chart, items);
        return true;
    }

    /// <summary>Selects a heatmap cell by its unique key, independent of row and column.</summary>
    public static bool TrySelectCell(HeatmapChart chart, string key)
    {
        if (chart.EffectiveData is not { } data || ChartDataPoint.FindCell(chart, data, key) is not { } point)
        {
            return false;
        }

        CommitPoint(chart, point);
        return true;
    }

    /// <summary>Selects a bar category or heatmap column by key.</summary>
    public static bool TrySelectCategory(Control chart, string key)
    {
        if (ResolveCategory(chart, key) is not { } item)
        {
            return false;
        }

        GetModel(chart).Replace(chart, [item]);
        return true;
    }

    /// <summary>Replaces series by key in one operation. Missing or hidden series leave selection unchanged.</summary>
    public static bool TrySelectSeriesByKey(Control chart, params string[] keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var indices = new int[keys.Length];
        for (var i = 0; i < keys.Length; i++)
        {
            indices[i] = FindSeries(chart, keys[i]);
            if (indices[i] < 0)
            {
                return false;
            }
        }

        return TrySelectSeriesByIndex(chart, indices);
    }

    /// <summary>Replaces series by source index. None and Single retain the last distinct series.</summary>
    public static bool TrySelectSeriesByIndex(Control chart, params int[] indices)
    {
        ArgumentNullException.ThrowIfNull(indices);
        if (!IsSupported(chart))
        {
            return false;
        }

        var items = new ChartSelectionItem[indices.Length];
        for (var i = 0; i < indices.Length; i++)
        {
            if (ItemAt(chart, ChartSelectionUnit.Series, 0, indices[i]) is not { } item
                || !ChartSeriesVisibility.IsNotHidden(chart, indices[i]))
            {
                return false;
            }

            items[i] = item;
        }

        GetModel(chart).Replace(chart, items);
        return true;
    }

    internal static int FindSeries(Control chart, string key)
    {
        return string.IsNullOrEmpty(key)
            ? -1
            : Enumerable.Range(0, Count(chart)).FirstOrDefault(
                index => ChartSeriesVisibility.IsNotHidden(chart, index) && KeyAt(chart, index) == key, -1);
    }

    /// <summary>Selects a hierarchy node by key. Returns false if the key is absent.</summary>
    public static bool TrySelectNode(Control chart, string key)
    {
        if (chart is SankeyChart sankey)
        {
            return sankey.TrySelectNode(key);
        }

        var data = chart switch
        {
            TreemapChart tree => tree.EffectiveData,
            IcicleChart icicle => icicle.EffectiveData,
            SunburstChart sunburst => sunburst.EffectiveData,
            _ => null,
        };
        if (string.IsNullOrEmpty(key) || data?.FindNode(key) is not { } node)
        {
            return false;
        }

        CommitPoint(chart, ChartDataPoint.Node(node));
        return true;
    }

    /// <summary>Clears the selected point or series without changing a line chart's selected range.</summary>
    [WinRT.DynamicWindowsRuntimeCast(typeof(Control))]
    public static void Clear(DependencyObject chart)
    {
        if (chart is Control owner && IsSupported(owner))
        {
            GetModel(owner).Replace(owner, []);
        }
    }

    internal static object? Data(Control chart)
    {
        return chart switch
        {
            BarChart bar => bar.EffectiveData,
            LineChart line => line.EffectiveData,
            ScatterChart scatter => scatter.EffectiveData,
            TreemapChart tree => tree.EffectiveData,
            IcicleChart icicle => icicle.EffectiveData,
            SunburstChart sunburst => sunburst.EffectiveData,
            HeatmapChart heat => heat.EffectiveData,
            DoughnutGraph pie => pie.EffectiveData,
            VerticalUsageBar usage => usage.EffectiveData,
            LiveAreaGraph live => live.Series,
            RadialGauge gauge => gauge.Bands,
            SpiderChart spider => spider.EffectiveData,
            FunnelChart funnel => funnel.EffectiveData,
            SankeyChart sankey => sankey.EffectiveData,
            _ => Unsupported,
        };
    }

    internal static int Count(Control chart)
    {
        return Data(chart) switch
        {
            BarChartData bars => bars.Series.Count,
            LineChartData lines => lines.Series.Count,
            ScatterChartData scatter => scatter.Series.Count,
            HierarchyChartData tree => ChartHierarchy.Root(chart, tree)!.Children.Count,
            HeatmapChartData heat => heat.RowCount,
            DoughnutGraphData pie => pie.Series.Count,
            VerticalUsageBarData usage => Math.Max(1, usage.Series.Count),
            IReadOnlyList<LiveGraphSeries> live => live.Count,
            IReadOnlyList<RadialGaugeBand> bands => bands.Count + 1,
            SpiderChartData spider => spider.Series.Count,
            FunnelChartData funnel => chart is FunnelChart { Presentation: FunnelChartPresentation.Flow }
                ? Math.Max(1, funnel.Series.Count)
                : funnel.Stages.Count,
            SankeyChartData sankey => sankey.Nodes.Count,
            _ => chart switch
            {
                DoughnutGraph pie => pie.SeriesCount,
                VerticalUsageBar meter => meter.SeriesCount,
                _ => 0,
            },
        };
    }

    internal static string? KeyAt(Control chart, int index)
    {
        if ((uint)index >= (uint)Count(chart))
        {
            return null;
        }

        return Data(chart) switch
        {
            HierarchyChartData tree => ChartHierarchy.Root(chart, tree)!.Children[index].Key,
            HeatmapChartData heat => heat.RowKeys?[index],
            DoughnutGraphData pie => pie.Series[index].Key,
            VerticalUsageBarData usage when index < usage.Series.Count => usage.Series[index].Key,
            IReadOnlyList<LiveGraphSeries> live => live[index].Key,
            IReadOnlyList<RadialGaugeBand> bands => index > 0 ? bands[index - 1].Key : null,
            SpiderChartData spider => spider.Series[index].Key,
            FunnelChartData funnel => chart is FunnelChart { Presentation: FunnelChartPresentation.Flow }
                ? funnel.Series.ElementAtOrDefault(index)?.Key
                : funnel.Stages[index].Key,
            SankeyChartData sankey => sankey.Nodes[index].Key,
            var other => ChartDataPoint.SeriesKeyAt(other, index),
        };
    }

    internal static ChartSelectionItem? ItemAt(Control chart, ChartSelectionUnit unit, int series, int index)
    {
        if (unit == ChartSelectionUnit.Category)
        {
            return Data(chart) switch
            {
                BarChartData bars when (uint)index < (uint)bars.Categories.Count => new(index, bars.CategoryKeys?[index]),
                HeatmapChartData heat when (uint)index < (uint)heat.ColumnCount => new(index, heat.ColumnKeys?[index]),
                _ => null,
            };
        }

        if (unit == ChartSelectionUnit.Series)
        {
            return (uint)index < (uint)Count(chart) ? new(chart, index) : null;
        }

        if (chart is SankeyChart { EffectiveData: { } data })
        {
            return data.LinkPoint(index) is { } link ? new(link) : null;
        }

        return ChartDataPoint.At(chart, series, index) is { } point ? new(point) : null;
    }

    internal static void OnDataChanged(Control owner, object? previous, object? data, bool preserveIndices = false)
    {
        ChartLegendSource.For(owner).Interaction?.ResetHover();
        var model = GetModel(owner);
        if (model.SelectedItems.Count != 0)
        {
            model.Replace(
                owner, model.SelectedItems.Select(Resolve).OfType<ChartSelectionItem>().ToArray(), ChartSelectionChangeReason.DataRefresh);
        }

        ChartInteractionGroup.GetGroup(owner)?.RefreshPreview(owner);
        if (ChartSeriesVisibility.SupportsVisibility(owner))
        {
            ChartSeriesVisibility.GetModel(owner).OnDataChanged(owner, previous);
        }

        ChartSelectionItem? Resolve(ChartSelectionItem item)
        {
            if (owner is SankeyChart && preserveIndices && item.Point is { Kind: ChartDataPointKind.SankeyLink, Index: int linkIndex })
            {
                return ItemAt(owner, item.Unit, 0, linkIndex);
            }

            if (preserveIndices && item.Point is { SeriesIndex: int series, Index: int sourceIndex })
            {
                return ItemAt(owner, item.Unit, series, sourceIndex);
            }

            if (preserveIndices && item.CategoryIndex is int column)
            {
                return ItemAt(owner, item.Unit, 0, column);
            }

            if (item.Point is { } point)
            {
                return point.Resolve(owner, Data(owner)) is { } current ? new(current) : null;
            }

            if (item.Unit == ChartSelectionUnit.Category)
            {
                return item.CategoryKey is { } category ? ResolveCategory(owner, category) : null;
            }

            var index = item.SeriesKey is { } key
                ? Enumerable.Range(0, Count(owner)).FirstOrDefault(i => KeyAt(owner, i) == key, -1)
                : item.SeriesIndex!.Value;
            return ItemAt(owner, item.Unit, 0, index);
        }
    }

    internal static ChartSelectionItem? ResolveCategory(Control owner, string category)
    {
        var keys = Data(owner) switch
        {
            BarChartData bars => bars.CategoryKeys,
            HeatmapChartData heat => heat.ColumnKeys,
            _ => null,
        };
        return keys is null ? null : ItemAt(owner, ChartSelectionUnit.Category, 0, ChartDataPoint.FindCategory(keys, category));
    }

    /// <summary>Gets the selection outline override, or null for a contrasting theme color.</summary>
    [WinRT.DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
    public static SolidColorBrush? GetOutlineBrush(DependencyObject chart)
    {
        return (SolidColorBrush?)chart.GetValue(OutlineBrushProperty);
    }

    /// <summary>Overrides the theme brush used for selection outlines.</summary>
    public static void SetOutlineBrush(DependencyObject chart, SolidColorBrush? brush)
    {
        chart.SetValue(OutlineBrushProperty, brush);
    }

    /// <summary>Gets the last selected series index, or -1 when no whole series is selected.</summary>
    public static int GetSelectedIndex(DependencyObject chart)
    {
        return (int)chart.GetValue(SelectedIndexProperty);
    }

    /// <summary>Selects a series by index. Use -1 to deselect a series, or Clear to clear any selection unit.</summary>
    public static void SetSelectedIndex(DependencyObject chart, int value)
    {
        chart.SetValue(SelectedIndexProperty, value);
    }

    internal static ChartPen? Pen(Control owner, bool highContrast)
    {
        return highContrast ? null : GetOutlinePen(owner);
    }

    internal static ChartPen? CanvasPen(Control owner, bool highContrast)
    {
        return Pen(owner, highContrast)?.ResolveBrush(ChartPalette.GetEffectiveColors(owner), owner.ActualTheme);
    }

    internal static Brush SelectionBrush(Control owner, bool highContrast)
    {
        var fallback = ContrastBrush(owner, highContrast);
        return Pen(owner, highContrast)?.GetBrush(owner, fallback) ?? fallback;
    }

    internal static void ApplyStroke(Control owner, Shape shape, Brush brush, double width, bool highContrast)
    {
        var pen = Pen(owner, highContrast);
        shape.Stroke = brush;
        shape.StrokeThickness = pen?.Thickness ?? width;
        pen?.ApplyPattern(shape);
    }

    internal static Brush? Outline(Control owner, int series, bool highContrast)
    {
        if (series < 0 || (!IsOutlined(owner, series) && (owner is LineChart || !IsEmphasized(owner, series))))
        {
            return null;
        }

        return SelectionBrush(owner, highContrast);
    }

    internal static double Opacity(Control owner, int index, int active)
    {
        if (active >= 0 && ChartLegendSource.For(owner).Interaction?.PreviewIndex is not >= 0 && GetModel(owner).Contains(index))
        {
            return 1;
        }

        return ChartLegendHighlight.OpacityFor(index, active);
    }

    internal static bool IsEmphasized(Control owner, int index)
    {
        return index >= 0
               && ((int)owner.GetValue(EmphasizedIndexProperty) == index
                   || (GetSelectionEffect(owner) & ChartSelectionEffect.Emphasize) != 0 && GetModel(owner).Contains(index));
    }

    internal static bool IsOutlined(Control owner, int index)
    {
        return index >= 0 && (GetSelectionEffect(owner) & ChartSelectionEffect.Outline) != 0 && GetModel(owner).Contains(index);
    }

    internal static bool Visible(Control owner)
    {
        return GetSelectionEffect(owner) != ChartSelectionEffect.None;
    }

    internal static bool Marked(Control owner, int series, int index)
    {
        return Visible(owner) && (GetModel(owner).Contains(series, index) || GetModel(owner).Contains(null, index));
    }

    internal readonly struct HierarchyMarks(Control owner)
    {
        private readonly ChartSelectionModel _model = GetModel(owner);
        private readonly ChartSelectionEffect _effect = GetSelectionEffect(owner);
        private readonly int _emphasized = (int)owner.GetValue(EmphasizedIndexProperty);

        public bool Contains(int branch, string key)
        {
            return branch >= 0 && (this._emphasized == branch
                    || (this._effect & (ChartSelectionEffect.Outline | ChartSelectionEffect.Emphasize)) != 0 && this._model.Contains(branch))
                || this._effect != ChartSelectionEffect.None && this._model.Contains(null, null, key);
        }
    }

    internal static IEnumerable<ChartDataPoint> VisiblePoints(Control owner)
    {
        return Visible(owner) ? GetSelectedItems(owner).Select(item => item.Point).OfType<ChartDataPoint>() : Array.Empty<ChartDataPoint>();
    }

    internal static SolidColorBrush ContrastBrush(Control owner, bool highContrast)
    {
        return highContrast
            ? new SolidColorBrush(new UISettings().UIElementColor(UIElementType.WindowText))
            : GetOutlineBrush(owner)
              ?? new SolidColorBrush(owner.ActualTheme == ElementTheme.Dark ? Microsoft.UI.Colors.White : Microsoft.UI.Colors.Black);
    }

    internal static void UpdateMarkers(
        Control owner,
        Canvas plot,
        ref Path? outline,
        bool highContrast,
        Func<ChartSelectionModel, IEnumerable<(Windows.Foundation.Point Center, double Radius, ChartMarkerShape? Shape)>> selected)
    {
        if (outline is not null)
        {
            plot.Children.Remove(outline);
            outline = null;
        }

        var model = GetModel(owner);
        if (model.SelectedItems.Count == 0 || model.SelectedItems[^1].Point is null || !Visible(owner))
        {
            return;
        }

        var rings = new GeometryGroup();
        foreach (var (center, radius, shape) in selected(model))
        {
            rings.Children.Add(ChartMark.Geometry(center, radius - 1, shape));
        }

        if (rings.Children.Count == 0)
        {
            return;
        }

        outline = new Path { Data = rings, Stretch = Stretch.None, IsHitTestVisible = false, };
        ApplyStroke(owner, outline, SelectionBrush(owner, highContrast), 2, highContrast);
        Canvas.SetZIndex(outline, 6);
        plot.Children.Add(outline);
    }

    internal static void ApplyOutline(Control owner, Shape shape, int series, bool highContrast)
    {
        if (Outline(owner, series, highContrast) is { } brush)
        {
            ApplyStroke(owner, shape, brush, Math.Max(2, shape.StrokeThickness), highContrast);
        }
    }

    internal static (HashSet<int> Outlined, HashSet<int> Selected, Color Color) CanvasSelection(Control owner, bool highContrast)
    {
        var selected = GetSelectedItems(owner).Where(item => item.Unit == ChartSelectionUnit.Series).Select(item => item.SeriesIndex!.Value)
            .ToHashSet();
        var outlined = selected.Where(index => IsOutlined(owner, index) || IsEmphasized(owner, index)).ToHashSet();
        var preview = (int)owner.GetValue(EmphasizedIndexProperty);
        if (preview >= 0)
        {
            outlined.Add(preview);
        }

        var brush = ContrastBrush(owner, highContrast);
        return (outlined, selected, ChartColorSet.Fade(brush.Color, brush.Opacity));
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Control))]
    private static void OnChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (sender is Control chart && IsSupported(chart))
        {
            var model = GetModel(chart);
            if (model.Updating)
            {
                return;
            }

            if (args.Property == ModeProperty)
            {
                Invalidate(chart);
                var mode = GetMode(chart);
                if (mode is ListViewSelectionMode.Single or ListViewSelectionMode.None && model.SelectedItems.Count > 1)
                {
                    model.Replace(chart, [model.SelectedItems[^1]], ChartSelectionChangeReason.SelectionModeChanged);
                }
            }
            else if (args.Property == SelectedIndexProperty)
            {
                var index = GetSelectedIndex(chart);
                var count = Count(chart);
                var hasData = chart switch
                {
                    LiveAreaGraph live => live.SeriesSource is not null || live.Series.Count != 0,
                    RadialGauge gauge => gauge.BandsSource is not null || gauge.Bands.Count != 0,
                    VerticalUsageBar meter => meter.EffectiveData is not null || meter.SeriesCount > 1,
                    _ => Data(chart) is not null || count > 0,
                };
                if (index < -1
                    || index >= 0 && (!ChartSeriesVisibility.IsNotHidden(chart, index) || index >= count && (hasData || chart.IsLoaded)))
                {
                    model.RestoreIndex(chart, (int)args.OldValue);
                    return;
                }

                model.Replace(chart, index < 0 ? [] : [new ChartSelectionItem(chart, index)]);
            }

            ChartLegendSource.For(chart).Interaction?.Refresh();
        }
    }
}
