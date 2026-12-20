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

    internal ChartSeriesVisibilityChangedEventArgs(int[] hiddenIndices)
    {
        this.HiddenIndices = Array.AsReadOnly(hiddenIndices);
    }
}

/// <summary>Observes visibility changes local to one bar, line or scatter chart.</summary>
public sealed class ChartSeriesVisibilityModel
{
    /// <summary>Raised after a visibility change, a reset of remembered keys or a change to the hidden indices on refresh.</summary>
    public event EventHandler<ChartSeriesVisibilityChangedEventArgs>? VisibilityChanged;

    internal event EventHandler<ChartSeriesVisibilityChangedEventArgs>? OwnerChanged;

    private ChartChangeQueue<ChartSeriesVisibilityChangedEventArgs>? _changes;

    internal HashSet<(string? Key, int Index)> Hidden { get; } = [];

    internal ChartSeriesVisibilityModel()
    {
    }

    internal void NotifyChanged(Control chart)
    {
        this.RaiseChanged(chart, this.GetHiddenIndices(ChartSelection.Data(chart)));
    }

    private void RaiseChanged(Control chart, int[] indices)
    {
        if (this.VisibilityChanged is not null || this.OwnerChanged is not null)
        {
            var args = new ChartSeriesVisibilityChangedEventArgs(indices);
            (this._changes ??= new()).Raise(this, chart, args, this.VisibilityChanged, this.OwnerChanged);
        }

        if (chart is CartesianChartBase cartesian)
        {
            cartesian.NotifyPropertyChanged(new(nameof(CartesianChartBase.HiddenSeriesIndices)));
        }
    }

    internal void OnDataChanged(Control chart, object? previous)
    {
        if (this.Hidden.Count == 0)
        {
            return;
        }

        // A selection handler may have replaced Data again.
        var current = this.GetHiddenIndices(ChartSelection.Data(chart));
        if (!current.AsSpan().SequenceEqual(this.GetHiddenIndices(previous)))
        {
            this.RaiseChanged(chart, current);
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

    internal static (string?, int) Identity(object? data, int index)
    {
        return ChartDataPoint.SeriesKeyAt(data, index) is { } key ? (key, -1) : (null, index);
    }
}

/// <summary>Controls visibility in a chart view without mutating the data shared with another view.</summary>
public static class ChartSeriesVisibility
{
    /// <summary>Identifies the opt-in legend toggle behavior.</summary>
    public static readonly DependencyProperty LegendTapActionProperty = DependencyProperty.RegisterAttached(
        "LegendTapAction", typeof(ChartLegendTapAction), typeof(ChartSeriesVisibility),
        ChartProperty.Metadata(
            ChartLegendTapAction.Auto, static chart => chart is CartesianChartBase ? CartesianChartBase.LegendTapActionProperty : null));

    /// <summary>Gets the action for tapping a legend entry.</summary>
    public static ChartLegendTapAction GetLegendTapAction(DependencyObject chart)
    {
        return (ChartLegendTapAction)chart.GetValue(LegendTapActionProperty);
    }

    /// <summary>Sets the legend action for a Cartesian chart.</summary>
    public static void SetLegendTapAction(DependencyObject chart, ChartLegendTapAction value)
    {
        chart.SetValue(LegendTapActionProperty, value);
    }

    /// <summary>Gets the model for observing visibility changes in this view.</summary>
    public static ChartSeriesVisibilityModel GetModel(Control chart)
    {
        return SupportsVisibility(chart)
            ? ChartLegendSource.For(chart).Visibility
            : throw new ArgumentException("Expected a bar, line or scatter chart.", nameof(chart));
    }

    /// <summary>Gets hidden source indices in the current snapshot.</summary>
    public static IReadOnlyList<int> GetHiddenIndices(Control chart)
    {
        return GetModel(chart).GetHiddenIndices(ChartSelection.Data(chart));
    }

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

    internal static bool SupportsVisibility(Control chart)
    {
        return chart is CartesianChartBase;
    }

    /// <summary>Gets current visibility. Unsupported charts and invalid indices return false.</summary>
    public static bool IsVisible(Control chart, int index)
    {
        return SupportsVisibility(chart) && (uint)index < (uint)ChartSelection.Count(chart) && IsNotHidden(chart, index);
    }

    internal static bool IsNotHidden(Control chart, int index)
    {
        if (chart is SankeyChart { EffectiveData: { } data })
        {
            return data.IsActiveNode(index);
        }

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
            OnVisibilityChanged(chart);
        }

        return true;
    }

    internal static void Isolate(Control chart, int index)
    {
        var count = ChartSelection.Count(chart);
        if ((uint)index >= (uint)count)
        {
            return;
        }

        var visibility = GetModel(chart);
        var data = ChartSelection.Data(chart);
        var hidden = visibility.Hidden;
        var restore = IsNotHidden(chart, index) && VisibleIndices(chart, count).Length == 1;
        for (var i = 0; i < count; i++)
        {
            var key = ChartSeriesVisibilityModel.Identity(data, i);
            if (restore || i == index)
            {
                hidden.Remove(key);
            }
            else
            {
                hidden.Add(key);
            }
        }

        OnVisibilityChanged(chart);
    }

    private static void OnVisibilityChanged(Control chart)
    {
        ChartInteractionGroup.GetGroup(chart)?.RefreshPreview(chart);
        (chart as LineChart)?.OnSeriesVisibilityChanged();
        var model = ChartSelection.GetModel(chart);
        var retained = model.SelectedItems.Where(item => item.SeriesIndex is not int series || IsNotHidden(chart, series)).ToArray();
        if (retained.Length != model.SelectedItems.Count)
        {
            model.Replace(chart, retained, ChartSelectionChangeReason.SeriesVisibilityChanged);
        }
        else
        {
            ChartSelection.Invalidate(chart);
        }

        GetModel(chart).NotifyChanged(chart);
    }

    internal static int[] VisibleIndices(Control chart, int count)
    {
        return Enumerable.Range(0, count).Where(index => IsNotHidden(chart, index)).ToArray();
    }
}
