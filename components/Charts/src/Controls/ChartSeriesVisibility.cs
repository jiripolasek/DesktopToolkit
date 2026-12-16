// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Describes the hidden series after a visibility change.</summary>
public sealed class ChartSeriesVisibilityChangedEventArgs : EventArgs
{
    /// <summary>Gets the hidden source indices in order in the current data snapshot.</summary>
    public IReadOnlyList<int> HiddenIndices { get; }

    internal ChartSeriesVisibilityChangedEventArgs(int[] hiddenIndices) => this.HiddenIndices = Array.AsReadOnly(hiddenIndices);
}

/// <summary>Observes visibility changes local to one bar, line or scatter chart.</summary>
public sealed class ChartSeriesVisibilityModel
{
    internal HashSet<(string? Key, int Index)> Hidden { get; } = [];

    internal ChartSeriesVisibilityModel()
    {
    }

    /// <summary>Raised after a visibility change, a reset of remembered keys or a change to the hidden indices on refresh.</summary>
    public event EventHandler<ChartSeriesVisibilityChangedEventArgs>? VisibilityChanged;

    internal void NotifyChanged(Control chart) =>
        this.VisibilityChanged?.Invoke(this, new(this.GetHiddenIndices(ChartSelection.Data(chart))));

    internal void OnDataChanged(Control chart, object? previous)
    {
        if (this.Hidden.Count == 0 || this.VisibilityChanged is not { } changed)
        {
            return;
        }

        // A selection handler may have replaced Data again.
        var current = this.GetHiddenIndices(ChartSelection.Data(chart));
        if (!current.AsSpan().SequenceEqual(this.GetHiddenIndices(previous)))
        {
            changed(this, new(current));
        }
    }

    internal int[] GetHiddenIndices(object? data)
    {
        if (this.Hidden.Count == 0)
        {
            return [];
        }

        var count = data switch
        {
            BarChartData bars => bars.Series.Count,
            LineChartData lines => lines.Series.Count,
            ScatterChartData scatter => scatter.Series.Count,
            _ => 0,
        };
        return Enumerable.Range(0, count).Where(index => this.Hidden.Contains(Identity(data, index))).ToArray();
    }

    internal static (string?, int) Identity(object? data, int index) =>
        ChartDataPoint.SeriesKeyAt(data, index) is { } key ? (key, -1) : (null, index);
}

/// <summary>Controls visibility in a chart view without mutating the data shared with another view.</summary>
public static class ChartSeriesVisibility
{
    /// <summary>Identifies the opt-in legend toggle behavior.</summary>
    [WinRT.DynamicWindowsRuntimeCast(typeof(Control))]
    public static readonly DependencyProperty ToggleOnLegendTapProperty = DependencyProperty.RegisterAttached(
        "ToggleOnLegendTap", typeof(bool), typeof(ChartSeriesVisibility), new PropertyMetadata(false, static (sender, _) =>
        {
            if (sender is Control chart && SupportsVisibility(chart))
            {
                ChartSelection.Invalidate(chart);
            }
        }));

    /// <summary>Gets whether tapping a legend entry toggles its series.</summary>
    public static bool GetToggleOnLegendTap(DependencyObject chart) => (bool)chart.GetValue(ToggleOnLegendTapProperty);

    /// <summary>Enables legend visibility toggles in place of legend selection.</summary>
    public static void SetToggleOnLegendTap(DependencyObject chart, bool value) => chart.SetValue(ToggleOnLegendTapProperty, value);

    /// <summary>Gets the model for observing visibility changes in this view.</summary>
    public static ChartSeriesVisibilityModel GetModel(Control chart) =>
        SupportsVisibility(chart) ? ChartLegendSource.For(chart).Visibility
            : throw new ArgumentException("Expected a bar, line or scatter chart.", nameof(chart));

    /// <summary>Gets hidden source indices in the current snapshot.</summary>
    public static IReadOnlyList<int> GetHiddenIndices(Control chart) => GetModel(chart).GetHiddenIndices(ChartSelection.Data(chart));

    /// <summary>Restores all series, including keys absent from the current snapshot. Returns false for unsupported charts.</summary>
    public static bool ShowAll(Control chart)
    {
        if (!SupportsVisibility(chart))
        {
            return false;
        }

        var model = GetModel(chart);
        if (model.Hidden.Count > 0)
        {
            model.Hidden.Clear();
            ChartInteractionGroup.GetGroup(chart)?.RefreshPreview(chart);
            (chart as LineChart)?.OnSeriesVisibilityChanged();
            ChartSelection.Invalidate(chart);
            model.NotifyChanged(chart);
        }

        return true;
    }

    internal static bool SupportsVisibility(Control chart) => chart is BarChart or LineChart or ScatterChart;

    /// <summary>Gets current visibility. Unsupported charts and invalid indices return false.</summary>
    public static bool IsVisible(Control chart, int index) =>
        SupportsVisibility(chart) && (uint)index < (uint)ChartSelection.Count(chart) && IsNotHidden(chart, index);

    internal static bool IsNotHidden(Control chart, int index)
    {
        var hidden = ChartLegendSource.For(chart).Visibility.Hidden;
        return hidden.Count == 0 || !hidden.Contains(ChartSeriesVisibilityModel.Identity(ChartSelection.Data(chart), index));
    }

    /// <summary>Shows or hides a Cartesian series. Returns false for unsupported charts and invalid indices.</summary>
    public static bool SetVisible(Control chart, int index, bool visible)
    {
        if (!SupportsVisibility(chart) || (uint)index >= (uint)ChartSelection.Count(chart))
        {
            return false;
        }

        var hidden = ChartLegendSource.For(chart).Visibility.Hidden;
        var key = ChartSeriesVisibilityModel.Identity(ChartSelection.Data(chart), index);
        if (visible ? hidden.Remove(key) : hidden.Add(key))
        {
            ChartInteractionGroup.GetGroup(chart)?.RefreshPreview(chart);
            (chart as LineChart)?.OnSeriesVisibilityChanged();
            var model = ChartSelection.GetModel(chart);
            var retained = model.SelectedItems.Where(item => item.SeriesIndex != index).ToArray();
            if (!visible && retained.Length < model.SelectedItems.Count)
            {
                model.Replace(chart, retained, change: SelectionChange.Visibility);
            }
            else
            {
                ChartSelection.Invalidate(chart);
            }

            GetModel(chart).NotifyChanged(chart);
        }

        return true;
    }

    internal static int[] VisibleIndices(Control chart, int count) =>
        Enumerable.Range(0, count).Where(index => IsNotHidden(chart, index)).ToArray();
}
