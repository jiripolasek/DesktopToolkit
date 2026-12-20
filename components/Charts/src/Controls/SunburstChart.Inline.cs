// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;

namespace JPSoftworks.DesktopToolkit.Charts;

public sealed partial class SunburstChart
{
    private InlineHierarchy? _inline;
    private HierarchyChartData? _inlineData;

    /// <summary>Gets the inline nodes used when Data is null. This is the default XAML content.</summary>
    public ObservableCollection<HierarchyNode> Nodes =>
        (this._inline ??= new(this, "SunburstChartName", this.Data is null, this.RefreshInline)).Nodes;

    internal HierarchyChartData? EffectiveData => this.Data ?? this._inlineData;

    private void RefreshInline(InlineChange change)
    {
        var previous = this._inlineData;
        this._inlineData = this._inline?.CreateSnapshot();
        ChartHierarchy.Refresh(this, this.EffectiveData);
        if (change != InlineChange.Appearance)
        {
            ChartSelection.OnDataChanged(this, previous, this.EffectiveData, preserveIndices: change != InlineChange.Structure);
        }

        this._presenter?.Render();
    }

    private void UpdateSource(HierarchyChartData? previous)
    {
        previous ??= this._inlineData;
        this._inline?.SetEnabled(this.Data is null);
        this._inlineData = this.Data is null && this.IsLoaded ? this._inline?.CreateSnapshot() : null;
        ChartHierarchy.Refresh(this, this.EffectiveData);
        ChartSelection.OnDataChanged(this, previous, this.EffectiveData);
    }
}
