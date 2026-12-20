// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>One named endpoint in a Sankey diagram.</summary>
/// <param name="Key">The unique, ordinal identifier used by links.</param>
/// <param name="Label">The display label.</param>
/// <param name="Brush">An optional fill that overrides the chart palette.</param>
public sealed record SankeyChartNode(string Key, string Label, Brush? Brush = null)
{
    /// <summary>Gets the fill that takes precedence over the existing brush or color.</summary>
    public ChartBrush? Fill { get; init; }
}

/// <summary>A weighted flow from one Sankey node to another.</summary>
/// <param name="SourceKey">The key of the originating node.</param>
/// <param name="TargetKey">The key of the receiving node.</param>
/// <param name="Value">The finite, non-negative amount. Zero leaves the link out of the diagram.</param>
/// <param name="Brush">An optional fill that overrides the chart link fill mode.</param>
public sealed record SankeyChartLink(string SourceKey, string TargetKey, double Value, Brush? Brush = null)
{
    /// <summary>Gets the optional unique key for restoring this link across snapshots.</summary>
    public string? Key { get; init; }

    /// <summary>Gets the layout direction. Defaults to Auto.</summary>
    public SankeyLinkDirection Direction { get; init; }

    /// <summary>Gets the fill that takes precedence over the existing brush or color.</summary>
    public ChartBrush? Fill { get; init; }
}

/// <summary>Holds a directed network of weighted flows.</summary>
public sealed class SankeyChartData
{
    private readonly Dictionary<string, int> _nodeIndices = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _linkIndices = new(StringComparer.Ordinal);

    /// <summary>Gets the nodes in input order.</summary>
    public IReadOnlyList<SankeyChartNode> Nodes { get; }

    /// <summary>Gets the links in input order, including links with a value of zero.</summary>
    public IReadOnlyList<SankeyChartLink> Links { get; }

    internal IndexedLink[] Edges { get; }

    internal int[][] Layers { get; }

    internal double[] IncomingTotals { get; }

    internal double[] OutgoingTotals { get; }

    /// <summary>Creates a snapshot and detects return links and self-loops in input order.</summary>
    /// <remarks>Only positive links participate. Use <see cref="SankeyChart.FeedbackLinkPlacement"/> to position returns.</remarks>
    /// <exception cref="ArgumentNullException">The nodes or links array is null.</exception>
    /// <exception cref="ArgumentException">A node, link or flow total is invalid, or link directions conflict.</exception>
    public SankeyChartData(SankeyChartNode[] nodes, SankeyChartLink[] links)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        ArgumentNullException.ThrowIfNull(links);

        var nodeSnapshot = (SankeyChartNode[])nodes.Clone();
        var linkSnapshot = (SankeyChartLink[])links.Clone();
        for (var index = 0; index < nodeSnapshot.Length; index++)
        {
            var node = nodeSnapshot[index];
            if (node is null
                || string.IsNullOrWhiteSpace(node.Key)
                || string.IsNullOrWhiteSpace(node.Label)
                || !this._nodeIndices.TryAdd(node.Key, index))
            {
                throw new ArgumentException("Each node needs a unique key and a label.", nameof(nodes));
            }
        }

        var outgoing = new List<int>[nodeSnapshot.Length];
        this.IncomingTotals = new double[nodeSnapshot.Length];
        this.OutgoingTotals = new double[nodeSnapshot.Length];
        var edges = new List<IndexedLink>();
        for (var index = 0; index < linkSnapshot.Length; index++)
        {
            var link = linkSnapshot[index];
            if (link?.Key is { } key && (string.IsNullOrWhiteSpace(key) || !this._linkIndices.TryAdd(key, index)))
            {
                throw new ArgumentException("Link keys must be nonempty and unique.", nameof(links));
            }

            if (link is null
                || link.SourceKey is null
                || link.TargetKey is null
                || !this._nodeIndices.TryGetValue(link.SourceKey, out var source)
                || !this._nodeIndices.TryGetValue(link.TargetKey, out var target)
                || !double.IsFinite(link.Value)
                || link.Value < 0)
            {
                throw new ArgumentException("Each link needs two known nodes and a finite, non-negative value.", nameof(links));
            }

            if (link.Direction is not (SankeyLinkDirection.Auto or SankeyLinkDirection.Forward or SankeyLinkDirection.Return))
            {
                throw new ArgumentException("Unknown Sankey link direction.", nameof(links));
            }

            if (link.Value == 0)
            {
                continue;
            }

            this.OutgoingTotals[source] += link.Value;
            this.IncomingTotals[target] += link.Value;
            if (!double.IsFinite(this.OutgoingTotals[source]) || !double.IsFinite(this.IncomingTotals[target]))
            {
                throw new ArgumentException("The total flow entering or leaving a node must be finite.", nameof(links));
            }

            var edge = new IndexedLink(source, target, link, index, link.Direction == SankeyLinkDirection.Return);
            (outgoing[edge.Left] ??= []).Add(edges.Count);
            edges.Add(edge);
        }

        this.Edges = edges.ToArray();
        var depth = this.GetDepths(outgoing);
        var last = depth.Length == 0 ? 0 : depth.Max();
        this.Layers = Enumerable.Range(0, nodeSnapshot.Length).Where(this.IsActiveNode)
            .GroupBy(index => outgoing[index] is not null ? depth[index] : last).OrderBy(layer => layer.Key)
            .Select(layer => layer.ToArray()).ToArray();
        this.Nodes = Array.AsReadOnly(nodeSnapshot);
        this.Links = Array.AsReadOnly(linkSnapshot);
    }

    internal bool IsActiveNode(int index)
    {
        return (uint)index < (uint)this.IncomingTotals.Length && (this.IncomingTotals[index] > 0 || this.OutgoingTotals[index] > 0);
    }

    internal ChartDataPoint? NodePoint(string key)
    {
        return key is not null && this._nodeIndices.TryGetValue(key, out var index) ? this.NodePoint(index) : null;
    }

    internal ChartDataPoint? LinkPoint(string key)
    {
        return key is not null && this._linkIndices.TryGetValue(key, out var index) ? this.LinkPoint(index) : null;
    }

    internal ChartDataPoint? LinkPoint(int index)
    {
        if ((uint)index >= (uint)this.Links.Count || this.Links[index] is not { Value: > 0 } link)
        {
            return null;
        }

        return this.LinkPoint(new IndexedLink(this._nodeIndices[link.SourceKey], this._nodeIndices[link.TargetKey], link, index));
    }

    internal ChartDataPoint? NodePoint(int index)
    {
        var node = this.Nodes[index];
        var total = Math.Max(this.IncomingTotals[index], this.OutgoingTotals[index]);
        return total > 0 ? ChartDataPoint.SankeyNode(new(node.Label, total, node), node.Key) : null;
    }

    internal ChartDataPoint? FindLink(string sourceKey, string targetKey)
    {
        IndexedLink? result = null;
        foreach (var edge in this.Edges)
        {
            if (edge.Link.SourceKey == sourceKey && edge.Link.TargetKey == targetKey)
            {
                if (result.HasValue)
                {
                    return null;
                }

                result = edge;
            }
        }

        return result is { } selected ? this.LinkPoint(selected) : null;
    }

    internal ChartDataPoint LinkPoint(IndexedLink edge)
    {
        var label = WinUIResourceStrings.FormatDefault("SankeyLinkFormat", this.Nodes[edge.Source].Label, this.Nodes[edge.Target].Label);
        return ChartDataPoint.SankeyLink(new(label, edge.Link.Value, edge.Link), edge.Index, edge.Link.Key);
    }

    private int[] GetDepths(List<int>[] outgoing)
    {
        var order = this.TryOrderNodes(outgoing);
        if (order is null)
        {
            // An explicit link closed a cycle. Keep it and find an automatic link to return instead.
            this.ResolveOverrides(outgoing);
            order = this.TryOrderNodes(outgoing)
                    ?? throw new ArgumentException("Explicit Sankey link directions require conflicting node positions.", "links");
        }

        var depth = new int[outgoing.Length];
        var visited = new bool[outgoing.Length];
        foreach (var node in order)
        {
            visited[node] = true;
            if (outgoing[node] is not { } links)
            {
                continue;
            }

            foreach (var index in links)
            {
                var edge = this.Edges[index];
                if (!visited[edge.Right])
                {
                    depth[edge.Right] = Math.Max(depth[edge.Right], depth[node] + 1);
                }
                else if (!edge.IsFeedback)
                {
                    this.Edges[index] = edge with { IsFeedback = true };
                }
            }
        }

        return depth;
    }

    private Stack<int>? TryOrderNodes(List<int>[] outgoing)
    {
        var state = new byte[outgoing.Length];
        var stack = new Stack<(int Node, int Next)>();
        var order = new Stack<int>();
        for (var root = 0; root < outgoing.Length; root++)
        {
            if (state[root] != 0)
            {
                continue;
            }

            stack.Push((root, 0));
            while (stack.TryPop(out var frame))
            {
                var node = frame.Node;
                state[node] = 1;
                if (outgoing[node] is not { } links || frame.Next == links.Count)
                {
                    state[node] = 2;
                    order.Push(node);
                    continue;
                }

                stack.Push((node, frame.Next + 1));
                var edge = this.Edges[links[frame.Next]];
                if (state[edge.Right] == 0)
                {
                    stack.Push((edge.Right, 0));
                }
                else if (state[edge.Right] == 1
                         && edge.Link.Direction != SankeyLinkDirection.Auto
                         && !(edge.IsFeedback && edge.Source == edge.Target))
                {
                    return null;
                }
            }
        }

        return order;
    }

    private void ResolveOverrides(List<int>[] outgoing)
    {
        foreach (var links in outgoing)
        {
            links?.RemoveAll(index => this.Edges[index].Link.Direction == SankeyLinkDirection.Auto);
        }

        // Add an automatic link unless the existing column constraints already lead back to its source.
        var seen = new int[outgoing.Length];
        var pending = new Stack<int>();
        for (var index = 0; index < this.Edges.Length; index++)
        {
            var edge = this.Edges[index];
            if (edge.Link.Direction != SankeyLinkDirection.Auto)
            {
                continue;
            }

            pending.Clear();
            pending.Push(edge.Target);
            while (pending.TryPop(out var node))
            {
                if (node == edge.Source)
                {
                    this.Edges[index] = edge with { IsFeedback = true };
                    break;
                }

                if (seen[node] != index + 1 && outgoing[node] is { } links)
                {
                    seen[node] = index + 1;
                    foreach (var next in links)
                    {
                        pending.Push(this.Edges[next].Right);
                    }
                }
            }

            if (!this.Edges[index].IsFeedback)
            {
                outgoing[edge.Source].Add(index);
            }
        }
    }

    internal readonly record struct IndexedLink(int Source, int Target, SankeyChartLink Link, int Index, bool IsFeedback = false)
    {
        internal int Left => this.IsFeedback ? this.Target : this.Source;

        internal int Right => this.IsFeedback ? this.Source : this.Target;
    }
}
