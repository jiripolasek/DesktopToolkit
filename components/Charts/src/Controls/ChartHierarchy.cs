// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Provides key-based navigation on treemap, icicle and sunburst views.</summary>
public static class ChartHierarchy
{
    /// <summary>Identifies automatic navigation for an unhandled node invocation.</summary>
    public static readonly DependencyProperty IsDrillDownEnabledProperty = DependencyProperty.RegisterAttached(
        "IsDrillDownEnabled", typeof(bool), typeof(ChartHierarchy),
        ChartProperty.Metadata(false, static chart => chart is HierarchyChartBase ? HierarchyChartBase.IsDrillDownEnabledProperty : null));

    /// <summary>Identifies the visible root. Null shows the complete hierarchy.</summary>
    public static readonly DependencyProperty CurrentRootKeyProperty = DependencyProperty.RegisterAttached(
        "CurrentRootKey", typeof(string), typeof(ChartHierarchy),
        ChartProperty.Metadata(null, static chart => chart is HierarchyChartBase ? HierarchyChartBase.CurrentRootKeyProperty : null));

    /// <summary>Identifies the display label of the implicit root for inline nodes.</summary>
    public static readonly DependencyProperty RootLabelProperty = DependencyProperty.RegisterAttached(
        "RootLabel", typeof(string), typeof(ChartHierarchy),
        ChartProperty.Metadata(null, static chart => chart is HierarchyChartBase ? HierarchyChartBase.RootLabelProperty : null));

    /// <summary>Gets the label of the implicit root, or null for the localized chart name.</summary>
    public static string? GetRootLabel(DependencyObject chart)
    {
        return (string?)chart.GetValue(RootLabelProperty);
    }

    /// <summary>Labels the implicit root of inline nodes. An explicit data source supplies its own root.</summary>
    public static void SetRootLabel(DependencyObject chart, string? value)
    {
        chart.SetValue(RootLabelProperty, value);
    }

    /// <summary>Gets whether invocation navigates to child nodes.</summary>
    public static bool GetIsDrillDownEnabled(DependencyObject chart)
    {
        return (bool)chart.GetValue(IsDrillDownEnabledProperty);
    }

    /// <summary>Enables navigating to unhandled branches by pointer or keyboard.</summary>
    public static void SetIsDrillDownEnabled(DependencyObject chart, bool value)
    {
        chart.SetValue(IsDrillDownEnabledProperty, value);
    }

    /// <summary>Gets the visible subtree key or null for the full hierarchy.</summary>
    public static string? GetCurrentRootKey(DependencyObject chart)
    {
        return (string?)chart.GetValue(CurrentRootKeyProperty);
    }

    /// <summary>Shows an existing branch without replacing the source snapshot.</summary>
    public static bool TryNavigateTo(Control chart, string key)
    {
        if (ChartSelection.Data(chart) is not HierarchyChartData data || data.FindNode(key) is not { Children.Count: > 0 })
        {
            return false;
        }

        chart.SetValue(CurrentRootKeyProperty, key == data.Root.Key ? null : key);
        return true;
    }

    /// <summary>Gets whether the view can move up one level.</summary>
    public static bool CanNavigateBack(Control chart)
    {
        return GetCurrentRootKey(chart) is not null;
    }

    /// <summary>Moves up to the parent in the current snapshot.</summary>
    public static bool TryNavigateBack(Control chart)
    {
        return GetCurrentRootKey(chart) is { } key
               && ChartSelection.Data(chart) is HierarchyChartData data
               && data.ParentKey(key) is { } parent
               && TryNavigateTo(chart, parent);
    }

    internal static HierarchyChartNode? Root(Control owner, HierarchyChartData? data)
    {
        return GetCurrentRootKey(owner) is { } key && data?.FindNode(key) is { Children.Count: > 0 } branch ? branch : data?.Root;
    }

    internal static void Refresh(Control owner, HierarchyChartData? data)
    {
        if (GetCurrentRootKey(owner) is { } key && (data?.FindNode(key) is not { Children.Count: > 0 } || data.Root.Key == key))
        {
            ChartSelection.GetModel(owner).Replace(owner, [], ChartSelectionChangeReason.DataRefresh);
            owner.ClearValue(CurrentRootKeyProperty);
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Control))]
    internal static void OnRootChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (sender is Control chart)
        {
            ChartSelection.Clear(chart);
            ChartSelection.Invalidate(chart);
            if (chart is HierarchyChartBase hierarchy)
            {
                hierarchy.NotifyPropertyChanged(new(nameof(HierarchyChartBase.CanNavigateBack)));
            }
        }
    }
}
