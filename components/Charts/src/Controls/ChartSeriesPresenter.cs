// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;
using Windows.System;
using Windows.UI.Core;

namespace JPSoftworks.DesktopToolkit.Charts;

internal sealed class ChartSeriesPresenter
{
    private readonly Control _owner;
    private readonly long _enabledToken;
    private readonly Func<int> _count;
    private readonly Action<int> _highlight;
    private readonly Func<int, Point, int>? _resolve;
    private readonly Func<Point, int>? _traceHitTest;
    private readonly Func<int, Point?, ChartDataPoint?>? _pointAt;
    private readonly Action<int>? _emphasize;
    private int _hovered = -1;
    private int _legend = -1;
    private int _linked = -1;
    private int _active = -1;

    public bool CanHover => this._owner.IsEnabled && ChartSelection.GetHoverEffect(this._owner) != ChartHighlightEffect.None;

    public bool CanSelect => this._owner.IsEnabled && ChartSelection.GetMode(this._owner) != ListViewSelectionMode.None;

    public bool SelectsPoints => ChartSelection.EffectiveUnit(this._owner) != ChartSelectionUnit.Series;

    internal Control Owner => this._owner;

    internal int PreviewIndex => this._legend >= 0 ? this._legend : this._hovered >= 0 ? this._hovered : this._linked;

    internal ChartInspectorPresenter? Inspector { get; set; }

    public ChartSeriesPresenter(
        Control owner,
        Func<int> count,
        Action<int> highlight,
        Func<int, Point, int>? resolve = null,
        Func<int, Point?, ChartDataPoint?>? pointAt = null,
        Action<int>? emphasize = null,
        Func<Point, int>? traceHitTest = null)
    {
        this._owner = owner;
        this._count = count;
        this._highlight = highlight;
        this._resolve = resolve;
        this._traceHitTest = traceHitTest;
        this._pointAt = pointAt;
        this._emphasize = emphasize;
        ChartLegendSource.For(owner).Interaction = this;
        owner.PreviewKeyDown += this.OnPreviewKeyDown;
        this._enabledToken = owner.RegisterPropertyChangedCallback(Control.IsEnabledProperty, this.OnEnabledChanged);
    }

    public void Detach()
    {
        this._owner.PreviewKeyDown -= this.OnPreviewKeyDown;
        this._owner.UnregisterPropertyChangedCallback(Control.IsEnabledProperty, this._enabledToken);
        var source = ChartLegendSource.For(this._owner);
        if (source.Interaction == this)
        {
            source.Interaction = null;
            source.Update(source.Swatch, []);
        }
    }

    private void OnEnabledChanged(DependencyObject sender, DependencyProperty property)
    {
        if (ChartSelection.GetMode(this._owner) != ListViewSelectionMode.None
            || ChartSeriesVisibility.GetLegendTapAction(this._owner) is ChartLegendTapAction.Isolate
                or ChartLegendTapAction.ToggleVisibility)
        {
            ChartSelection.Invalidate(this._owner);
        }
    }

    private int ResolveSeries(int hit, Point position)
    {
        return this._traceHitTest?.Invoke(position) ?? (hit < 0 ? -1 : this._resolve?.Invoke(hit, position) ?? hit);
    }

    public void ClearHover()
    {
        ChartInteractionGroup.PublishPreview(this._owner, null, -1);
        this.SetHovered(-1);
    }

    private int HoveredSeries(int hit, Point position)
    {
        return !this.CanHover || this.SelectsPoints ? -1 : this.ResolveSeries(hit, position);
    }

    internal bool RefreshHover(int hit, Point position, string? seriesKey)
    {
        // A redraw must not publish a different series to peers under a stationary pointer.
        if (seriesKey is null)
        {
            this.SetHovered(this.HoveredSeries(hit, position));
            return true;
        }

        // Shared readouts cover every series on the axis or in the column.
        return hit >= 0
               && this._owner switch
               {
                   SpiderChart => true,
                   BarChart { InspectionMode: BarChartInspectionMode.Category } when ChartSelection.EffectiveUnit(this._owner)
                                                                                     != ChartSelectionUnit.DataPoint => true,
                   LineChart => ChartSelection.EffectiveUnit(this._owner) != ChartSelectionUnit.DataPoint
                                || this._pointAt?.Invoke(hit, null)?.SeriesKey == seriesKey,
                   _ => ChartSelection.KeyAt(this._owner, this.ResolveSeries(hit, position)) == seriesKey,
               };
    }

    public void Hover(int hit, Point position)
    {
        var series = this.HoveredSeries(hit, position);
        var linked = ChartInteractionGroup.GetGroup(this._owner);
        if (linked is { LinkHighlight: true } or { LinkInspection: true })
        {
            var point = hit >= 0 ? this._pointAt?.Invoke(hit, position) : null;
            if (linked.LinkHighlight && series < 0 && point is null && (!this.CanHover || this.SelectsPoints))
            {
                ChartInteractionGroup.PublishPreview(this._owner, null, this.ResolveSeries(hit, position));
            }
            else
            {
                ChartInteractionGroup.PublishPreview(this._owner, point, series);
            }
        }

        this.SetHovered(series);
    }

    private void SetHovered(int series)
    {
        if (this._hovered != series)
        {
            this._hovered = series;
            this.Refresh();
        }
    }

    internal void InvalidatePreview(int index)
    {
        this._linked = index;
        this.Inspector?.InvalidateLinkedInspection();
    }

    internal void ResetHover()
    {
        this._hovered = -1;
        this._linked = -1;
    }

    internal void RestoreHover(int index)
    {
        this._hovered = this.CanHover && !this.SelectsPoints ? index : -1;
    }

    internal void PreviewLinked(ChartDataPoint? point, int index)
    {
        this.Inspector?.PreviewLinked(point);
        if (this._linked != index)
        {
            this._linked = index;
            this.Refresh();
        }
    }

    public void HoverLegend(int index)
    {
        this._legend = index >= 0 && !ChartSeriesVisibility.IsNotHidden(this._owner, index) ? -1 : index;
        this.Refresh();
    }

    public bool Tap(int hit, Point position)
    {
        if (this.SelectsPoints)
        {
            return this.TogglePoint(hit, position);
        }

        return this.CanSelect && this.Toggle(this.ResolveSeries(hit, position));
    }

    public bool TogglePoint(int hit, Point? position)
    {
        if (!this.CanSelect || hit < 0 || this._pointAt?.Invoke(hit, position) is not { } point)
        {
            return false;
        }

        if (position.HasValue)
        {
            this._owner.Focus(FocusState.Pointer);
        }

        var item = ChartSelection.EffectiveUnit(this._owner) switch
        {
            ChartSelectionUnit.Category when point.Index is int column => ChartSelection.ItemAt(
                this._owner, ChartSelectionUnit.Category, 0, column),
            ChartSelectionUnit.Series when point.SeriesIndex is int index => new ChartSelectionItem(this._owner, index),
            ChartSelectionUnit.DataPoint => new ChartSelectionItem(point),
            _ => null,
        };
        if (item is null)
        {
            return false;
        }

        ChartSelection.GetModel(this._owner).Gesture(this._owner, item);
        return true;
    }

    public bool Toggle(int index)
    {
        return this.SelectSeries(index, focusChart: true);
    }

    public bool SelectSeries(int index, bool focusChart)
    {
        if (!this.CanSelect
            || this.SelectsPoints && (focusChart || ChartSeriesVisibility.GetLegendTapAction(this._owner) != ChartLegendTapAction.Select)
            || index < 0
            || index >= this._count()
            || !ChartSeriesVisibility.IsNotHidden(this._owner, index))
        {
            return false;
        }

        if (focusChart)
        {
            this._owner.Focus(FocusState.Pointer);
        }

        ChartSelection.GetModel(this._owner).Gesture(this._owner, new ChartSelectionItem(this._owner, index));
        return true;
    }

    public void Refresh()
    {
        var selected = ChartSelection.GetSelectedIndex(this._owner);
        if (!this.CanHover || this.SelectsPoints)
        {
            this._hovered = -1;
        }

        if (this._legend >= 0
            && (ChartLegend.GetHoverEffect(this._owner) == ChartHighlightEffect.None
                || !ChartSeriesVisibility.IsNotHidden(this._owner, this._legend)))
        {
            this._legend = -1;
        }

        if (this._hovered >= 0 && !ChartSeriesVisibility.IsNotHidden(this._owner, this._hovered))
        {
            this._hovered = -1;
        }

        if (this._linked >= 0 && !ChartSeriesVisibility.IsNotHidden(this._owner, this._linked))
        {
            this._linked = -1;
        }

        var emphasized = (int)this._owner.GetValue(ChartSelection.EmphasizedIndexProperty);
        if (selected < 0 && this._active < 0 && this.PreviewIndex < 0 && emphasized < 0)
        {
            return;
        }

        var count = this._count();
        if (selected >= count && (count > 0 || this._active >= 0))
        {
            ChartSelection.GetModel(this._owner).Replace(this._owner, [], ChartSelectionChangeReason.DataRefresh);
            return;
        }

        var preview = this.PreviewIndex;
        var effect = this._legend >= 0 ? ChartLegend.GetHoverEffect(this._owner) : ChartSelection.GetHoverEffect(this._owner);
        // LinkHighlight is independent of local plot hover.
        if (preview >= 0 && preview == this._linked && effect == ChartHighlightEffect.None)
        {
            effect = ChartHighlightEffect.DimOthers;
        }

        bool dim;
        bool emphasize;
        if (preview < 0 || preview >= count || effect == ChartHighlightEffect.None)
        {
            preview = selected < count ? selected : -1;
            var selection = ChartSelection.GetSelectionEffect(this._owner);
            dim = (selection & ChartSelectionEffect.DimOthers) != 0;
            emphasize = (selection & ChartSelectionEffect.Emphasize) != 0;
        }
        else
        {
            dim = effect is ChartHighlightEffect.DimOthers or ChartHighlightEffect.EmphasizeAndDimOthers;
            emphasize = effect is ChartHighlightEffect.Emphasize or ChartHighlightEffect.EmphasizeAndDimOthers;
        }

        var active = dim ? preview : -1;
        var strong = emphasize ? preview : -1;
        if (active != this._active || this._active >= 0 && this._owner is (LineChart or BarChart or ScatterChart))
        {
            this._active = active;
            this._highlight(active);
        }

        if (strong != emphasized)
        {
            this._owner.SetValue(ChartSelection.EmphasizedIndexProperty, strong);
            this._emphasize?.Invoke(strong);
        }
    }

    private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (!this.CanSelect
            || args.Handled
            || this._owner.FocusState == FocusState.Unfocused
            || args.Key is not (VirtualKey.Up or VirtualKey.Down or VirtualKey.Escape))
        {
            return;
        }

        if ((InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control) & CoreVirtualKeyStates.Down) != 0
            || (args.Key == VirtualKey.Escape && this._owner is LineChart { HasViewportGesture: true }))
        {
            return;
        }

        if (this.SelectsPoints || this._owner is HeatmapChart)
        {
            if (args.Key == VirtualKey.Escape && ChartSelection.GetSelectedItem(this._owner) is not null)
            {
                ChartSelection.GetModel(this._owner).Replace(this._owner, [], ChartSelectionChangeReason.UserInteraction);
                args.Handled = true;
            }

            return;
        }

        var current = ChartSelection.GetSelectedIndex(this._owner);
        var visible = ChartSeriesVisibility.VisibleIndices(this._owner, this._count());
        if (this._owner is RadialGauge gauge)
        {
            visible = Array.FindAll(visible, i => i == 0 || gauge.IsBandVisible(gauge.Bands[i - 1]));
        }

        var count = visible.Length;
        var slot = Array.IndexOf(visible, current);
        switch (args.Key)
        {
            case VirtualKey.Up when count > 0:
                current = visible[slot <= 0 ? count - 1 : slot - 1];
                break;
            case VirtualKey.Down when count > 0:
                current = visible[(slot + 1) % count];
                break;
            case VirtualKey.Escape when ChartSelection.GetSelectedItem(this._owner) is not null:
                current = -1;
                break;
            default:
                return;
        }

        this.ClearHover();
        if (current < 0)
        {
            ChartSelection.GetModel(this._owner).Replace(this._owner, [], ChartSelectionChangeReason.UserInteraction);
        }
        else
        {
            ChartSelection.GetModel(this._owner).Gesture(this._owner, new ChartSelectionItem(this._owner, current));
        }

        args.Handled = true;
    }
}
