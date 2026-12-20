// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;

namespace JPSoftworks.DesktopToolkit.Charts;

public sealed partial class SankeyChart
{
    private InlineChartSource? _inline;
    private SankeyChartData? _inlineData;
    private ObservableCollection<SankeyNode>? _inlineNodes;

    /// <summary>Gets the inline nodes used when Data is null. This is the default XAML content.</summary>
    public ObservableCollection<SankeyNode> Nodes =>
        this._inlineNodes ??= (this._inline ??= new(this, this.Data is null, this.RefreshInline)).Create<SankeyNode>();

    internal SankeyChartData? EffectiveData => this.Data ?? this._inlineData;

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

        this._presenter?.Render();
    }

    private void UpdateSource(SankeyChartData? previous)
    {
        previous ??= this._inlineData;
        this._inline?.SetEnabled(this.Data is null);
        this._inlineData = this._inline is not null && this.Data is null && this.IsLoaded
            ? InlineChartSource.Snapshot(this.CreateSnapshot) : null;
        ChartSelection.OnDataChanged(this, previous, this.EffectiveData);
    }

    private SankeyChartData? CreateSnapshot()
    {
        if (this.Nodes.Count == 0)
        {
            return null;
        }

        var nodes = this.Nodes.Select((node, index) =>
            new SankeyChartNode(node.Key ?? string.Empty, InlineChartSource.Title(node.Label ?? node.Key, index), node.Fill)).ToArray();
        var links = this.Nodes.SelectMany(node => node.Links.Select(link =>
            new SankeyChartLink(node.Key ?? string.Empty, link.TargetKey ?? string.Empty, link.Value, link.Fill)
            {
                Key = link.Key,
                Direction = link.Direction,
            })).ToArray();
        return new SankeyChartData(nodes, links);
    }
}
