// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Links charts by ordinal, case-sensitive source keys. Membership is weak.</summary>
public sealed class ChartInteractionGroup
{
    /// <summary>Identifies the interaction group attached property.</summary>
    public static readonly DependencyProperty GroupProperty = DependencyProperty.RegisterAttached(
        "Group", typeof(ChartInteractionGroup), typeof(ChartInteractionGroup), new PropertyMetadata(null, OnChanged));

    private readonly List<WeakReference<Control>> _members = [];
    private bool _publishing;
    private ChartInteractionLinks _links = ChartInteractionLinks.Selection | ChartInteractionLinks.Highlight;
    private WeakReference<Control>? _previewSource;
    private string? _highlightKey;
    private ChartDataPoint.Identity _measurement;

    /// <summary>Gets or sets the linked behaviors. Selection and highlight are linked by default.</summary>
    public ChartInteractionLinks Links
    {
        get => this._links;
        set
        {
            var changed = this._links ^ value;
            this._links = value;
            if ((changed & (ChartInteractionLinks.Inspection | ChartInteractionLinks.Highlight)) == 0 || this._previewSource is null)
            {
                return;
            }

            if (this._previewSource.TryGetTarget(out var source))
            {
                this.SendPreview(source);
                if (this.LinkHighlight || this.LinkInspection)
                {
                    return;
                }
            }
            else
            {
                foreach (var member in this._members.ToArray())
                {
                    if (member.TryGetTarget(out var target))
                    {
                        ChartLegendSource.For(target).Interaction?.PreviewLinked(null, -1);
                    }
                }
            }

            this._previewSource = null;
            this._highlightKey = null;
            this._measurement = default;
        }
    }

    internal bool LinkSelection => (this.Links & ChartInteractionLinks.Selection) != 0;

    internal bool LinkHighlight => (this.Links & ChartInteractionLinks.Highlight) != 0;

    internal bool LinkInspection => (this.Links & ChartInteractionLinks.Inspection) != 0;

    internal string? PreviewSeriesKey => this._highlightKey;

    /// <summary>Gets the chart's current group.</summary>
    public static ChartInteractionGroup? GetGroup(Control chart)
    {
        return (ChartInteractionGroup?)chart.GetValue(GroupProperty);
    }

    /// <summary>Joins the group or leaves it when the group is null.</summary>
    public static void SetGroup(Control chart, ChartInteractionGroup? group)
    {
        chart.SetValue(GroupProperty, group);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Control))]
    private static void OnChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (sender is not Control owner || !ChartSelection.IsSupported(owner))
        {
            return;
        }

        if (args.OldValue is ChartInteractionGroup old)
        {
            old._members.RemoveAll(reference => !reference.TryGetTarget(out var member) || member == owner);
            old.Preview(owner, null, -1);
            ChartLegendSource.For(owner).Interaction?.PreviewLinked(null, -1);
        }

        (args.NewValue as ChartInteractionGroup)?._members.Add(new(owner));
    }

    internal static void PublishSelection(Control chart)
    {
        if (GetGroup(chart) is not { LinkSelection: true } group)
        {
            return;
        }

        var source = ChartSelection.GetSelectedItems(chart);
        group.Send(
            chart, target =>
            {
                var resolved = source.Select(item => Resolve(target, item)).OfType<ChartSelectionItem>().ToArray();
                if (source.Count == 0 || source.Any(item => (item.Point?.Key ?? item.SeriesKey ?? item.CategoryKey) is not null))
                {
                    ChartSelection.GetModel(target).Replace(target, resolved, ChartSelectionChangeReason.Linked);
                }
            });
    }

    internal static void PublishPreview(Control chart, ChartDataPoint? point, int series)
    {
        GetGroup(chart)?.Preview(chart, point, series);
    }

    private void Preview(Control chart, ChartDataPoint? point, int series)
    {
        if (this._publishing || !this.LinkHighlight && !this.LinkInspection)
        {
            return;
        }

        if (point is null
            && series < 0
            && (this._previewSource is null || !this._previewSource.TryGetTarget(out var owner) || owner != chart))
        {
            return;
        }

        if (point is null && series < 0)
        {
            this._previewSource = null;
        }
        else if (this._previewSource is null || !this._previewSource.TryGetTarget(out var previous) || previous != chart)
        {
            this._previewSource = new(chart);
        }

        // Keep only source keys and lookup hints. A point can retain an entire snapshot.
        this._highlightKey = series >= 0
            ? ChartSelection.KeyAt(chart, series)
            : point?.SourceKey ?? point?.SeriesKey ?? ChartSelection.KeyAt(chart, point?.SeriesIndex ?? -1);
        this._measurement = point?.GetIdentity() ?? default;
        this.SendPreview(chart);
    }

    private void SendPreview(Control chart)
    {
        this.Send(
            chart,
            target => ChartLegendSource.For(target).Interaction?.PreviewLinked(
                this.LinkInspection ? this.ResolveInspection(target) : null, this.LinkHighlight ? this.ResolveHighlight(target) : -1));
    }

    private int ResolveHighlight(Control chart)
    {
        return this._highlightKey is { } key ? ChartSelection.FindSeries(chart, key) : -1;
    }

    internal static ChartInteractionGroup? SourcePreview(Control chart)
    {
        var group = GetGroup(chart);
        return group?._previewSource?.TryGetTarget(out var source) == true && source == chart ? group : null;
    }

    internal static bool HasPreview(Control chart)
    {
        return SourcePreview(chart) is not null || ChartLegendSource.For(chart).Interaction?.Inspector?.HasLinkedInspection == true;
    }

    internal ChartDataPoint? ResolveInspection(Control chart)
    {
        var point = this._measurement.Key is null ? null : ResolvePoint(chart, this._measurement);
        return point?.SeriesIndex is int series && !ChartSeriesVisibility.IsNotHidden(chart, series) ? null : point;
    }

    internal void RefreshPreview(Control chart)
    {
        if (this._previewSource is null)
        {
            return;
        }

        if (!this._previewSource.TryGetTarget(out var source))
        {
            this._previewSource = null;
            this._highlightKey = null;
            this._measurement = default;
            ChartLegendSource.For(chart).Interaction?.PreviewLinked(null, -1);
            this.SendPreview(chart);
            return;
        }

        var interaction = ChartLegendSource.For(chart).Interaction;
        if (chart != source)
        {
            interaction?.InvalidatePreview(this.LinkHighlight ? this.ResolveHighlight(chart) : -1);
            return;
        }

        if (this._highlightKey is null && this._measurement.Key is null)
        {
            return;
        }

        var point = this.ResolveInspection(chart);
        var key = point?.Kind == ChartDataPointKind.HeatmapCell ? point.SeriesKey : this._highlightKey;
        var index = key is null ? -1 : ChartSelection.FindSeries(chart, key);
        if (index < 0 && point is null)
        {
            this.Preview(chart, null, -1);
            interaction?.Inspector?.Clear();
            return;
        }

        // A series can survive a removed sample, and a cell can move to another row.
        key = index < 0 ? null : key;
        if (this._highlightKey != key || this._measurement.Key != point?.Key)
        {
            this._highlightKey = key;
            this._measurement = point?.GetIdentity() ?? default;
            this.SendPreview(chart);
        }

        interaction?.RestoreHover(index);
    }

    private void Send(Control source, Action<Control> send)
    {
        if (this._publishing)
        {
            return;
        }

        this._publishing = true;
        try
        {
            this._members.RemoveAll(reference => !reference.TryGetTarget(out _));
            foreach (var reference in this._members.ToArray())
            {
                if (reference.TryGetTarget(out var member) && member != source && GetGroup(member) == this)
                {
                    send(member);
                }
            }
        }
        finally
        {
            this._publishing = false;
        }
    }

    private static ChartSelectionItem? Resolve(Control target, ChartSelectionItem item)
    {
        if (item.Point is { } point)
        {
            return ResolvePoint(target, point.GetIdentity()) is { } match ? new(match) : null;
        }

        if (item.CategoryKey is { } category)
        {
            return ChartSelection.ResolveCategory(target, category);
        }

        return item.SeriesKey is { } key ? ChartSelection.ItemAt(target, item.Unit, 0, ChartSelection.FindSeries(target, key)) : null;
    }

    private static ChartDataPoint? ResolvePoint(Control chart, ChartDataPoint.Identity source)
    {
        var data = ChartSelection.Data(chart);
        if (source.Key is null || source.SeriesLookupKey is not null || data is HierarchyChartData or HeatmapChartData or SankeyChartData)
        {
            return ChartDataPoint.Resolve(chart, data, source);
        }

        ChartDataPoint? result = null;
        var count = ChartSelection.Count(chart);
        for (var series = 0; series < count; series++)
        {
            if (ChartDataPoint.FindPoint(chart, data, series, source.Key, source.Index) is { } point)
            {
                if (result is not null)
                {
                    return null;
                }

                result = point;
            }
        }

        return result;
    }
}
