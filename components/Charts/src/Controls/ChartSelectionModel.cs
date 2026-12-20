// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Windows.System;
using Windows.UI.Core;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Identifies the operation that changed a chart's selection.</summary>
public enum ChartSelectionChangeReason
{
    /// <summary>A pointer, keyboard or legend gesture committed selection.</summary>
    UserInteraction,

    /// <summary>The app changed selection through a property or method.</summary>
    Programmatic,

    /// <summary>Another chart in the interaction group sent the selection.</summary>
    Linked,

    /// <summary>The source changed. Updated details can have no added or removed items.</summary>
    DataRefresh,

    /// <summary>Hiding a series removed its selection in this view.</summary>
    SeriesVisibilityChanged,

    /// <summary>The selection mode limited the number of items in this view.</summary>
    SelectionModeChanged,
}

/// <summary>Describes a single change to the committed selection.</summary>
public sealed class ChartSelectionChangedEventArgs : EventArgs
{
    /// <summary>Gets newly selected source items.</summary>
    public IReadOnlyList<ChartSelectionItem> AddedItems { get; }

    /// <summary>Gets items no longer selected.</summary>
    public IReadOnlyList<ChartSelectionItem> RemovedItems { get; }

    /// <summary>Gets the cause of the change, including refreshes of selected source objects.</summary>
    public ChartSelectionChangeReason Reason { get; }

    internal ChartSelectionChangedEventArgs(ChartSelectionItem[] added, ChartSelectionItem[] removed, ChartSelectionChangeReason reason)
    {
        this.AddedItems = Array.AsReadOnly(added);
        this.RemovedItems = Array.AsReadOnly(removed);
        this.Reason = reason;
    }
}

/// <summary>Observes the chart's committed selection independently of inspection or range selection.</summary>
public sealed class ChartSelectionModel
{
    /// <summary>Raised once per operation, including a refresh of selected source objects.</summary>
    public event EventHandler<ChartSelectionChangedEventArgs>? SelectionChanged;

    internal event EventHandler<ChartSelectionChangedEventArgs>? OwnerChanged;

    private ChartChangeQueue<ChartSelectionChangedEventArgs>? _changes;
    private ChartSelectionItem? _anchor;
    private HashSet<(int? Series, int? Index, string? Key)> _targets = [];

    /// <summary>Gets the committed items in selection order.</summary>
    public IReadOnlyList<ChartSelectionItem> SelectedItems { get; private set; } = Array.Empty<ChartSelectionItem>();

    internal bool Updating { get; private set; }

    internal ChartSelectionModel()
    {
    }

    internal bool Contains(int? series, int? index = null, string? node = null)
    {
        return this._targets.Contains((series, index, node));
    }

    internal void RestoreIndex(Control chart, int index)
    {
        this.Updating = true;
        try
        {
            ChartSelection.SetSelectedIndex(chart, index);
        }
        finally
        {
            this.Updating = false;
        }
    }

    internal void Gesture(Control chart, ChartSelectionItem next)
    {
        var mode = ChartSelection.GetMode(chart);
        var control = Down(VirtualKey.Control);
        if (mode == ListViewSelectionMode.Extended
            && Down(VirtualKey.Shift)
            && this._anchor is { } anchor
            && anchor.Unit == next.Unit
            && anchor.Ordinal is int start
            && next.Ordinal is int end
            && (next.Point is null || anchor.SeriesIndex == next.SeriesIndex))
        {
            var range = new List<ChartSelectionItem>();
            var step = start < end ? 1 : -1;
            for (var i = start;; i += step)
            {
                if (ChartSelection.ItemAt(chart, next.Unit, next.SeriesIndex ?? 0, i) is { } item)
                {
                    range.Add(item);
                }

                if (i == end)
                {
                    break;
                }
            }

            this.Replace(
                chart, (control ? this.SelectedItems.Concat(range) : range).ToArray(), ChartSelectionChangeReason.UserInteraction,
                preserveAnchor: true);
            return;
        }

        var toggle = mode == ListViewSelectionMode.Multiple || mode == ListViewSelectionMode.Extended && control;
        var selected = this._targets.Contains(next.Target);
        if (toggle && this.SelectedItems.LastOrDefault()?.Unit == next.Unit)
        {
            var items = selected ? this.SelectedItems.Where(i => i.Target != next.Target) : this.SelectedItems.Append(next);
            this.Replace(chart, items.ToArray(), ChartSelectionChangeReason.UserInteraction);
        }
        else
        {
            this.Replace(chart, selected && mode == ListViewSelectionMode.Single ? [] : [next], ChartSelectionChangeReason.UserInteraction);
        }

        static bool Down(VirtualKey key)
        {
            return (InputKeyboardSource.GetKeyStateForCurrentThread(key) & CoreVirtualKeyStates.Down) != 0;
        }
    }

    internal bool TryReusePoints(ReadOnlySpan<(int SeriesIndex, int PointIndex)> points)
    {
        if (this.SelectedItems.Count != points.Length)
        {
            return false;
        }

        for (var i = 0; i < points.Length; i++)
        {
            if (this.SelectedItems[i].Point is not { } point
                || point.SeriesIndex != points[i].SeriesIndex
                || point.Index != points[i].PointIndex)
            {
                return false;
            }
        }

        this._anchor = this.SelectedItems.LastOrDefault();
        return true;
    }

    private static bool SameSelection(IReadOnlyList<ChartSelectionItem> previous, ChartSelectionItem[] next)
    {
        if (previous.Count != next.Length)
        {
            return false;
        }

        for (var index = 0; index < next.Length; index++)
        {
            if (previous[index].Unit != next[index].Unit || previous[index].Target != next[index].Target)
            {
                return false;
            }
        }

        return true;
    }

    internal void Replace(
        Control chart,
        ChartSelectionItem[] items,
        ChartSelectionChangeReason reason = ChartSelectionChangeReason.Programmatic,
        bool preserveAnchor = false)
    {
        var next = items.Length <= 1
            ? items.Length == 1 && !IsVisible(items[0]) ? [] : items
            : items.Where(IsVisible).DistinctBy(item => item.Target).ToArray();
        if (next.Length > 1 && ChartSelection.GetMode(chart) is ListViewSelectionMode.None or ListViewSelectionMode.Single)
        {
            next = [next[^1]];
        }

        var previous = this.SelectedItems;
        // Data replacement refreshes detail contexts even when the selection has not moved.
        var publish = reason is ChartSelectionChangeReason.UserInteraction or ChartSelectionChangeReason.Programmatic;
        var compareTargets = publish || reason == ChartSelectionChangeReason.Linked;
        if (compareTargets ? SameSelection(previous, next) : previous.SequenceEqual(next))
        {
            if (!preserveAnchor)
            {
                this._anchor = previous.LastOrDefault();
            }

            return;
        }

        var current = next.LastOrDefault();
        if (!preserveAnchor)
        {
            this._anchor = current;
        }

        this.SelectedItems = Array.AsReadOnly(next);
        // Release large brush selections when the chart goes back to a small selection.
        var capacity = this._targets.EnsureCapacity(0);
        if (capacity > 1024 && next.Length < capacity / 4)
        {
            this._targets = new(next.Length);
        }
        else
        {
            this._targets.Clear();
        }

        foreach (var item in next)
        {
            this._targets.Add(item.Target);
        }

        this.Updating = true;
        try
        {
            var index = current?.Unit == ChartSelectionUnit.Series ? current.SeriesIndex!.Value : -1;
            if (ChartSelection.GetSelectedIndex(chart) != index)
            {
                ChartSelection.SetSelectedIndex(chart, index);
            }

            chart.SetValue(ChartSelection.SelectedItemProperty, current);
        }
        finally
        {
            this.Updating = false;
        }

        ChartLegendSource.For(chart).Interaction?.Refresh();
        this.RefreshVisuals(chart, previous, reason);
        if (publish)
        {
            this.AnnounceSelection(chart);
        }

        if (this.SelectionChanged is not null || this.OwnerChanged is not null)
        {
            var before = previous.Select(item => item.Identity).ToHashSet();
            var identities = next.Select(item => item.Identity).ToHashSet();
            var args = new ChartSelectionChangedEventArgs(
                next.Where(item => !before.Contains(item.Identity)).ToArray(),
                previous.Where(item => !identities.Contains(item.Identity)).ToArray(), reason);
            (this._changes ??= new()).Raise(this, chart, args, this.SelectionChanged, this.OwnerChanged);
        }

        if (chart is ChartBase owner)
        {
            owner.NotifySelectionChanged();
        }
        else if (chart is ChartRangeBase meter)
        {
            meter.NotifySelectionChanged();
        }

        if (publish
            && ChartInteractionGroup.GetGroup(chart) is { LinkSelection: true }
            && !previous.Select(item => item.Identity).SequenceEqual(next.Select(item => item.Identity)))
        {
            ChartInteractionGroup.PublishSelection(chart);
        }

        bool IsVisible(ChartSelectionItem item)
        {
            return item.SeriesIndex is not int index || ChartSeriesVisibility.IsNotHidden(chart, index);
        }
    }

    private void AnnounceSelection(Control chart)
    {
        if (FrameworkElementAutomationPeer.FromElement(chart) is not { } peer)
        {
            return;
        }

        var items = this.SelectedItems;
        var description = items.Count switch
        {
            0 => WinUIResourceStrings.Get("SelectionCleared"),
            1 => WinUIResourceStrings.FormatDefault("ItemSelectedFormat", Describe(items[0])),
            _ => WinUIResourceStrings.FormatDefault("ItemsSelectedFormat", items.Count),
        };
        peer.RaiseNotificationEvent(
            AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.MostRecent, description, "ChartSelection");

        string Describe(ChartSelectionItem item)
        {
            if (item.Point is { Context: var point } selected)
            {
                var label = point.Category is null
                    ? point.Label
                    : WinUIResourceStrings.FormatDefault("LabelValueFormat", point.Label, point.Category);
                var description = point.Value is double value
                    ? WinUIResourceStrings.FormatDefault("LabelValueFormat", label, value)
                    : label;
                return ChartFormatting.Automation(chart)?.Invoke(selected, description) ?? description;
            }

            if (item.CategoryIndex is int column)
            {
                var name = chart switch
                {
                    BarChart { EffectiveData: { } bars } => bars.Categories.ElementAtOrDefault(column),
                    HeatmapChart { EffectiveData: { } heat } => heat.ColumnLabels.ElementAtOrDefault(column),
                    _ => null,
                };
                return DisplayName(name, column);
            }

            return DescribeSeries(chart, item.SeriesIndex!.Value);
        }
    }

    private static string DisplayName(string? name, int index)
    {
        return string.IsNullOrWhiteSpace(name) ? ((long)index + 1).ToString(System.Globalization.CultureInfo.CurrentCulture) : name;
    }

    private static string DescribeSeries(Control chart, int index)
    {
        var name = ChartSelection.Data(chart) switch
        {
            BarChartData bars => bars.Series.ElementAtOrDefault(index)?.Name,
            LineChartData lines => lines.Series.ElementAtOrDefault(index)?.Name,
            ScatterChartData scatter => scatter.Series.ElementAtOrDefault(index)?.Name,
            SpiderChartData spider => spider.Series.ElementAtOrDefault(index)?.Name,
            HeatmapChartData heat => heat.RowLabels.ElementAtOrDefault(index),
            HierarchyChartData tree => ChartHierarchy.Root(chart, tree)?.Children.ElementAtOrDefault(index)?.Label,
            SankeyChartData sankey => sankey.Nodes.ElementAtOrDefault(index)?.Label,
            FunnelChartData funnel when chart is FunnelChart { Presentation: FunnelChartPresentation.Flow } => funnel.Series
                    .ElementAtOrDefault(index)?.Label
                ?? WinUIResourceStrings.Get("ValueLabel"),
            FunnelChartData funnel => funnel.Stages.ElementAtOrDefault(index)?.Label,
            _ when chart is DoughnutGraph pie => pie.Series.ElementAtOrDefault(index)?.Name,
            _ when chart is VerticalUsageBar meter =>
                meter.Series.ElementAtOrDefault(index)?.Name ?? WinUIResourceStrings.Get("ValueLabel"),
            _ when chart is LiveAreaGraph live => live.Series.ElementAtOrDefault(index)?.Name,
            _ when chart is RadialGauge gauge => gauge.DescribeIndicatorOrBand(index),
            _ => null,
        };
        return DisplayName(name, index);
    }

    private void RefreshVisuals(Control chart, IReadOnlyList<ChartSelectionItem> previous, ChartSelectionChangeReason reason)
    {
        // The data callback renders these plots after resolving the new selection.
        if (reason == ChartSelectionChangeReason.DataRefresh && chart is BarChart or LineChart or ScatterChart)
        {
            return;
        }

        if (reason is ChartSelectionChangeReason.Programmatic or ChartSelectionChangeReason.UserInteraction
                or ChartSelectionChangeReason.Linked
            && (previous.Count == 0 || previous[^1].Point is not null)
            && (this.SelectedItems.Count == 0 || this.SelectedItems[^1].Point is not null))
        {
            if (chart is ScatterChart scatter)
            {
                scatter.RefreshPointSelection();
                return;
            }

            if (chart is LineChart line)
            {
                line.RefreshPointSelection();
                return;
            }
        }

        ChartSelection.Invalidate(chart);
    }
}
