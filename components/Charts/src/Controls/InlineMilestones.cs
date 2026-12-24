// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;

namespace JPSoftworks.DesktopToolkit.Charts;

internal sealed class InlineMilestones
{
    private readonly InlineChartSource _source;
    private ChartMilestones? _snapshot;

    internal ObservableCollection<MilestoneItem> Items { get; }

    internal ChartMilestones? Snapshot => this.Items.Count == 0 ? null : this._snapshot ??= this.CreateSnapshot();

    internal InlineMilestones(FrameworkElement owner, bool enabled, Action render)
    {
        this._source = new InlineChartSource(
            owner, enabled, _ =>
            {
                this._snapshot = null;
                render();
            });
        this.Items = this._source.Create<MilestoneItem>(owner);
    }

    internal void SetEnabled(bool enabled)
    {
        this._snapshot = null;
        this._source.SetEnabled(enabled);
    }

    private ChartMilestones CreateSnapshot()
    {
        var items = new List<ChartMilestone>(this.Items.Count);
        foreach (var item in this.Items)
        {
            if (item.IsVisible && InlineChartSource.Snapshot(item.CreateSnapshot) is { } milestone)
            {
                items.Add(milestone);
            }
        }

        return new ChartMilestones([.. items]);
    }
}
