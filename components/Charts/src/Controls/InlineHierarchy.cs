// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;

namespace JPSoftworks.DesktopToolkit.Charts;

internal sealed class InlineHierarchy
{
    private readonly string _rootKey = Guid.NewGuid().ToString("N");
    private readonly FrameworkElement _owner;
    private readonly InlineChartSource _source;
    private readonly string _nameResource;

    internal ObservableCollection<HierarchyNode> Nodes { get; }

    internal InlineHierarchy(FrameworkElement owner, string nameResource, bool enabled, Action<InlineChange> refresh)
    {
        this._owner = owner;
        this._nameResource = nameResource;
        this._source = new(owner, enabled, refresh);
        this.Nodes = this._source.Create<HierarchyNode>();
        owner.RegisterPropertyChangedCallback(ChartHierarchy.RootLabelProperty, (_, _) => this.RefreshLabel());
    }

    internal void SetEnabled(bool enabled)
    {
        this._source.SetEnabled(enabled);
    }

    internal void RefreshLabel()
    {
        this._source.Invalidate(InlineChange.Value);
    }

    internal HierarchyChartData? CreateSnapshot()
    {
        return InlineChartSource.Snapshot(this.Create);
    }

    private HierarchyChartData? Create()
    {
        var nodes = this.Nodes;
        if (nodes.Count == 0)
        {
            return null;
        }

        var seen = new HashSet<HierarchyNode>(ReferenceEqualityComparer.Instance);
        var customLabel = ChartHierarchy.GetRootLabel(this._owner);
        var rootLabel = string.IsNullOrWhiteSpace(customLabel) ? WinUIResourceStrings.Get(this._nameResource) : customLabel;
        return new HierarchyChartData(new HierarchyChartNode(this._rootKey, rootLabel, Children(nodes)));

        HierarchyChartNode[] Children(IReadOnlyList<HierarchyNode> siblings)
        {
            var result = new HierarchyChartNode[siblings.Count];
            for (var i = 0; i < result.Length; i++)
            {
                var item = siblings[i];
                if (!seen.Add(item))
                {
                    throw new ArgumentException("A hierarchy node must have one parent.", nameof(nodes));
                }

                var label = InlineChartSource.Title(item.Label, i);
                var key = item.EffectiveKey;
                var appearance = InlineChartSource.WithColor(item.Appearance, item.Color);
                result[i] = item.Children.Count == 0
                    ? new HierarchyChartNode(key, label, item.Value) { Appearance = appearance }
                    : new HierarchyChartNode(key, label, Children(item.Children)) { Appearance = appearance };
            }

            return result;
        }
    }
}
