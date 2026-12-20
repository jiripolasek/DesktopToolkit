// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Provides node selection and subtree navigation for hierarchical charts.</summary>
public abstract partial class HierarchyChartBase : ChartBase
{
    /// <summary>Identifies the <see cref="IsDrillDownEnabled"/> dependency property.</summary>
    public static readonly DependencyProperty IsDrillDownEnabledProperty = DependencyProperty.Register(
        nameof(IsDrillDownEnabled), typeof(bool), typeof(HierarchyChartBase),
        ChartProperty.Metadata(false, static _ => ChartHierarchy.IsDrillDownEnabledProperty));

    /// <summary>Identifies the <see cref="CurrentRootKey"/> dependency property.</summary>
    public static readonly DependencyProperty CurrentRootKeyProperty = DependencyProperty.Register(
        nameof(CurrentRootKey), typeof(string), typeof(HierarchyChartBase),
        ChartProperty.Metadata(null, static _ => ChartHierarchy.CurrentRootKeyProperty, ChartHierarchy.OnRootChanged));

    /// <summary>Identifies the <see cref="RootLabel"/> dependency property.</summary>
    public static readonly DependencyProperty RootLabelProperty = DependencyProperty.Register(
        nameof(RootLabel), typeof(string), typeof(HierarchyChartBase),
        ChartProperty.Metadata(null, static _ => ChartHierarchy.RootLabelProperty));

    /// <summary>Gets or sets whether invoking a branch navigates to it.</summary>
    public bool IsDrillDownEnabled
    {
        get => (bool)this.GetValue(IsDrillDownEnabledProperty);
        set => this.SetValue(IsDrillDownEnabledProperty, value);
    }

    /// <summary>Gets the visible subtree key, or null for the full hierarchy.</summary>
    public string? CurrentRootKey => (string?)this.GetValue(CurrentRootKeyProperty);

    /// <summary>Gets or sets the label of the implicit root for inline nodes.</summary>
    public string? RootLabel
    {
        get => (string?)this.GetValue(RootLabelProperty);
        set => this.SetValue(RootLabelProperty, value);
    }

    /// <summary>Gets whether the current view has a parent.</summary>
    public bool CanNavigateBack => ChartHierarchy.CanNavigateBack(this);

    private protected HierarchyChartBase()
    {
    }

    /// <summary>Selects a hierarchy node by key.</summary>
    public bool TrySelectNode(string key)
    {
        return ChartSelection.TrySelectNode(this, key);
    }

    /// <summary>Shows a branch by key without replacing the data source.</summary>
    public bool TryNavigateTo(string key)
    {
        return ChartHierarchy.TryNavigateTo(this, key);
    }

    /// <summary>Returns to the parent of the visible branch.</summary>
    public bool TryNavigateBack()
    {
        return ChartHierarchy.TryNavigateBack(this);
    }
}
