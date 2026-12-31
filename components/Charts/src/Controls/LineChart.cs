// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Markup;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Plots supplied series on a shared numeric or time X axis.</summary>
[ContentProperty(Name = nameof(Series))]
[TemplatePart(Name = PlotPartName, Type = typeof(Canvas))]
[TemplatePart(Name = LegendPartName, Type = typeof(Panel))]
[TemplatePart(Name = DetailsPartName, Type = typeof(TextBlock))]
[TemplatePart(Name = ChartInspectorPresenter.PartName, Type = typeof(Popup))]
[WinRT.GeneratedBindableCustomProperty]
[TemplateVisualState(Name = "LegendBelow", GroupName = "LegendStates")]
[TemplateVisualState(Name = "LegendAbove", GroupName = "LegendStates")]
[TemplateVisualState(Name = "LegendStart", GroupName = "LegendStates")]
[TemplateVisualState(Name = "LegendBeside", GroupName = "LegendStates")]
public sealed partial class LineChart : CartesianChartBase, INotifyPropertyChanged
{
    /// <summary>Occurs when the current X viewport changes.</summary>
    public event EventHandler? ViewportChanged;

    /// <summary>Occurs when <see cref="SelectedRange"/> changes, including after a shared range is edited or cleared.</summary>
    public event EventHandler? RangeSelectionChanged;

    internal event EventHandler? NavigationExtentChanged;

    internal event EventHandler? OverviewChanged;

    private const string PlotPartName = "PART_Plot";
    private const string LegendPartName = "PART_Legend";
    private const string DetailsPartName = "PART_Details";

    /// <summary>Identifies the <see cref="Data"/> dependency property.</summary>
    public static readonly DependencyProperty DataProperty = DependencyProperty.Register(
        nameof(Data), typeof(LineChartData), typeof(LineChart), new PropertyMetadata(null, OnChartPropertyChanged));

    /// <summary>Identifies the <see cref="Mode"/> dependency property.</summary>
    public static readonly DependencyProperty ModeProperty = DependencyProperty.Register(
        nameof(Mode), typeof(LineChartMode), typeof(LineChart), new PropertyMetadata(LineChartMode.Line, OnChartPropertyChanged));

    /// <summary>Identifies the <see cref="Interpolation"/> dependency property.</summary>
    public static readonly DependencyProperty InterpolationProperty = DependencyProperty.Register(
        nameof(Interpolation), typeof(LineChartInterpolation), typeof(LineChart),
        new PropertyMetadata(LineChartInterpolation.Linear, OnChartPropertyChanged));

    /// <summary>Identifies the <see cref="InspectionGuideTransitionDuration"/> dependency property.</summary>
    public static readonly DependencyProperty InspectionGuideTransitionDurationProperty = DependencyProperty.Register(
        nameof(InspectionGuideTransitionDuration), typeof(TimeSpan), typeof(LineChart),
        new PropertyMetadata(TimeSpan.FromMilliseconds(120), OnInspectionGuideTransitionDurationChanged));

    /// <summary>Identifies the <see cref="AreaFillBaseline"/> dependency property.</summary>
    public static readonly DependencyProperty AreaFillBaselineProperty = DependencyProperty.Register(
        nameof(AreaFillBaseline), typeof(double), typeof(LineChart), new PropertyMetadata(0d, OnChartPropertyChanged));

    /// <summary>Identifies the <see cref="AreaFillMode"/> dependency property.</summary>
    public static readonly DependencyProperty AreaFillModeProperty = DependencyProperty.Register(
        nameof(AreaFillMode), typeof(ChartAreaFillMode), typeof(LineChart),
        new PropertyMetadata(ChartAreaFillMode.None, OnChartPropertyChanged));

    /// <summary>Identifies the <see cref="GridLineVisibility"/> dependency property.</summary>
    public static readonly DependencyProperty GridLineVisibilityProperty = DependencyProperty.Register(
        nameof(GridLineVisibility), typeof(ChartGridLineVisibility), typeof(LineChart),
        new PropertyMetadata(ChartGridLineVisibility.Auto, OnChartPropertyChanged));

    /// <summary>Identifies the <see cref="ShowLegend"/> dependency property.</summary>
    public static readonly DependencyProperty ShowLegendProperty = DependencyProperty.Register(
        nameof(ShowLegend), typeof(bool), typeof(LineChart), new PropertyMetadata(true, OnChartPropertyChanged));

    /// <summary>Identifies the <see cref="XValueFormat"/> dependency property.</summary>
    public static readonly DependencyProperty XValueFormatProperty = DependencyProperty.Register(
        nameof(XValueFormat), typeof(string), typeof(LineChart), new PropertyMetadata(null, OnChartPropertyChanged));

    /// <summary>Identifies the <see cref="ValueFormat"/> dependency property.</summary>
    public static readonly DependencyProperty ValueFormatProperty = DependencyProperty.Register(
        nameof(ValueFormat), typeof(string), typeof(LineChart), new PropertyMetadata("G6", OnChartPropertyChanged));

    /// <summary>Identifies the <see cref="XAxis"/> dependency property.</summary>
    public static readonly DependencyProperty XAxisProperty = DependencyProperty.Register(
        nameof(XAxis), typeof(ChartAxisOptions), typeof(LineChart), new PropertyMetadata(null, OnChartPropertyChanged));

    /// <summary>Identifies the <see cref="Milestones"/> dependency property.</summary>
    public static readonly DependencyProperty MilestonesProperty = DependencyProperty.Register(
        nameof(Milestones), typeof(ChartMilestones), typeof(LineChart), new PropertyMetadata(null, OnChartPropertyChanged));

    /// <summary>Identifies the <see cref="YAxis"/> dependency property.</summary>
    public static readonly DependencyProperty YAxisProperty = DependencyProperty.Register(
        nameof(YAxis), typeof(ChartAxisOptions), typeof(LineChart), new PropertyMetadata(null, OnChartPropertyChanged));

    /// <summary>Identifies the <see cref="Viewport"/> dependency property.</summary>
    public static readonly DependencyProperty ViewportProperty = DependencyProperty.Register(
        nameof(Viewport), typeof(LineChartViewport), typeof(LineChart), new PropertyMetadata(null, OnViewportChanged));

    /// <summary>Identifies the <see cref="ViewportGroup"/> dependency property.</summary>
    public static readonly DependencyProperty ViewportGroupProperty = DependencyProperty.Register(
        nameof(ViewportGroup), typeof(LineChartViewportGroup), typeof(LineChart), new PropertyMetadata(null, OnViewportGroupChanged));

    /// <summary>Identifies the <see cref="ViewportInteractions"/> dependency property.</summary>
    public static readonly DependencyProperty ViewportInteractionsProperty = DependencyProperty.Register(
        nameof(ViewportInteractions), typeof(ChartViewportInteractions), typeof(LineChart),
        new PropertyMetadata(ChartViewportInteractions.None, OnViewportInteractionChanged));

    /// <summary>Identifies the <see cref="IsRangeSelectionEnabled"/> dependency property.</summary>
    public static readonly DependencyProperty IsRangeSelectionEnabledProperty = DependencyProperty.Register(
        nameof(IsRangeSelectionEnabled), typeof(bool), typeof(LineChart), new PropertyMetadata(true, OnRangeSelectionEnabledChanged));

    private static readonly PropertyChangedEventArgs VisibleViewportChangedArgs = new(nameof(VisibleViewport));
    private static readonly PropertyChangedEventArgs SelectedRangeChangedArgs = new(nameof(SelectedRange));

    /// <summary>Identifies the <see cref="XAxisDefinition"/> dependency property.</summary>
    public static readonly DependencyProperty XAxisDefinitionProperty = DependencyProperty.Register(
        nameof(XAxisDefinition), typeof(ChartAxis), typeof(LineChart), ChartAxis.Metadata(OnAxisDefinitionChanged, OnMarksChanged));

    /// <summary>Identifies the <see cref="YAxisDefinition"/> dependency property.</summary>
    public static readonly DependencyProperty YAxisDefinitionProperty = DependencyProperty.Register(
        nameof(YAxisDefinition), typeof(ChartAxis), typeof(LineChart), ChartAxis.Metadata(OnAxisDefinitionChanged, OnMarksChanged));

    private readonly ChartMotionPreference _motion;

    private LineChartPresenter? _presenter;
    private LineChartViewport? _visibleViewport;
    private LineChartViewport? _sharedExtent;

    /// <summary>Gets or sets the Y value for Baseline fills. Nonfinite values fall back to zero.</summary>
    public double AreaFillBaseline
    {
        get => (double)this.GetValue(AreaFillBaselineProperty);
        set => this.SetValue(AreaFillBaselineProperty, value);
    }

    /// <summary>Bindable axis settings. When set, these take precedence over <see cref="XAxis"/>.</summary>
    public ChartAxis? XAxisDefinition
    {
        get => (ChartAxis?)this.GetValue(XAxisDefinitionProperty);
        set => this.SetValue(XAxisDefinitionProperty, value);
    }

    internal ChartAxisOptions? EffectiveXAxis => this.XAxisDefinition?.Snapshot ?? this.XAxis;

    /// <summary>Bindable axis settings. When set, these take precedence over <see cref="YAxis"/>.</summary>
    public ChartAxis? YAxisDefinition
    {
        get => (ChartAxis?)this.GetValue(YAxisDefinitionProperty);
        set => this.SetValue(YAxisDefinitionProperty, value);
    }

    internal ChartAxisOptions? EffectiveYAxis => this.YAxisDefinition?.Snapshot ?? this.YAxis;

    /// <summary>Gets or sets the X-axis settings. Null uses automatic settings. Numeric bounds apply to numeric data.</summary>
    public ChartAxisOptions? XAxis
    {
        get => (ChartAxisOptions?)this.GetValue(XAxisProperty);
        set => this.SetValue(XAxisProperty, value);
    }

    /// <summary>Gets or sets the milestone snapshot. Null uses <see cref="MilestoneItems"/>.</summary>
    public ChartMilestones? Milestones
    {
        get => (ChartMilestones?)this.GetValue(MilestonesProperty);
        set => this.SetValue(MilestonesProperty, value);
    }

    /// <summary>Gets or sets the Y-axis settings. Null uses automatic settings.</summary>
    public ChartAxisOptions? YAxis
    {
        get => (ChartAxisOptions?)this.GetValue(YAxisProperty);
        set => this.SetValue(YAxisProperty, value);
    }

    /// <summary>Gets or sets the requested X range. Null fits the chart or its viewport group.</summary>
    /// <remarks>Navigation changes <see cref="VisibleViewport"/> without replacing the binding on this property.</remarks>
    public LineChartViewport? Viewport
    {
        get => (LineChartViewport?)this.GetValue(ViewportProperty);
        set
        {
            if (this.Viewport == value)
            {
                this.RequestViewport(value);
            }
            else
            {
                this.SetValue(ViewportProperty, value);
            }
        }
    }

    /// <summary>Gets or sets the group that shares the chart's X window. Null makes the chart independent.</summary>
    public LineChartViewportGroup? ViewportGroup
    {
        get => (LineChartViewportGroup?)this.GetValue(ViewportGroupProperty);
        set => this.SetValue(ViewportGroupProperty, value);
    }

    /// <summary>Gets the current X viewport, or null when the chart uses its usual axis bounds independently.</summary>
    public LineChartViewport? VisibleViewport => this._visibleViewport;

    /// <summary>Gets or sets enabled plot gestures. Programmatic navigation and overview controls remain available independently.</summary>
    public ChartViewportInteractions ViewportInteractions
    {
        get => (ChartViewportInteractions)this.GetValue(ViewportInteractionsProperty);
        set => this.SetValue(ViewportInteractionsProperty, value);
    }

    /// <summary>Gets or sets whether this chart supports range selection, including synchronized selections.</summary>
    /// <remarks>Defaults to true. Plot gestures also require the RangeSelection flag in ViewportInteractions.</remarks>
    public bool IsRangeSelectionEnabled
    {
        get => (bool)this.GetValue(IsRangeSelectionEnabledProperty);
        set => this.SetValue(IsRangeSelectionEnabledProperty, value);
    }

    /// <summary>Gets the committed X selection, or null when there is no selection.</summary>
    public LineChartViewport? SelectedRange { get; private set; }

    /// <summary>Gets or sets the snapshot. Null uses the inline series, or clears the chart if there are none.</summary>
    public LineChartData? Data
    {
        get => (LineChartData?)this.GetValue(DataProperty);
        set => this.SetValue(DataProperty, value);
    }

    /// <summary>Gets or sets the display mode. Stacked area requires matching X coordinates in every series.</summary>
    public LineChartMode Mode
    {
        get => (LineChartMode)this.GetValue(ModeProperty);
        set => this.SetValue(ModeProperty, value);
    }

    /// <summary>Gets or sets how the chart connects samples. The default is straight segments.</summary>
    public LineChartInterpolation Interpolation
    {
        get => (LineChartInterpolation)this.GetValue(InterpolationProperty);
        set => this.SetValue(InterpolationProperty, value);
    }

    /// <summary>Gets or sets the inspection guide travel time. Defaults to 120 milliseconds. Use zero for instant movement.</summary>
    public TimeSpan InspectionGuideTransitionDuration
    {
        get => (TimeSpan)this.GetValue(InspectionGuideTransitionDurationProperty);
        set
        {
            if (value < TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            this.SetValue(InspectionGuideTransitionDurationProperty, value);
        }
    }

    /// <summary>Gets or sets the fill boundary for ordinary lines. Stacked areas always fill their bands.</summary>
    public ChartAreaFillMode AreaFillMode
    {
        get => (ChartAreaFillMode)this.GetValue(AreaFillModeProperty);
        set => this.SetValue(AreaFillModeProperty, value);
    }

    /// <summary>Gets or sets the grid line visibility. Auto uses the chart default.</summary>
    public ChartGridLineVisibility GridLineVisibility
    {
        get => (ChartGridLineVisibility)this.GetValue(GridLineVisibilityProperty);
        set => this.SetValue(GridLineVisibilityProperty, value);
    }

    /// <summary>Gets or sets whether to display the series legend.</summary>
    public bool ShowLegend
    {
        get => (bool)this.GetValue(ShowLegendProperty);
        set => this.SetValue(ShowLegendProperty, value);
    }

    /// <summary>Gets or sets the X value format. Time axes format timestamps in UTC.</summary>
    public string? XValueFormat
    {
        get => (string?)this.GetValue(XValueFormatProperty);
        set => this.SetValue(XValueFormatProperty, value);
    }

    /// <summary>Gets or sets the format for Y-axis labels and inspected Y values.</summary>
    public string? ValueFormat
    {
        get => (string?)this.GetValue(ValueFormatProperty);
        set => this.SetValue(ValueFormatProperty, value);
    }

    internal bool AnimationsEnabled => this._motion.AnimationsEnabled;

    internal LineChartViewport? VisibleExtent { get; private set; }

    internal LineChartViewport? NavigationExtent => this._sharedExtent ?? this.VisibleExtent;

    internal bool HasViewportGesture => this._presenter?.HasViewportGesture == true;

    internal bool SharesSelection =>
        this.IsRangeSelectionEnabled && this._sharedExtent is not null && this.ViewportGroup?.IsRangeSelectionSynchronized == true;

    /// <summary>Initializes a line chart with automatic axis bounds and a series legend.</summary>
    public LineChart()
    {
        this._motion = new ChartMotionPreference(this, () => this._presenter?.FinishGuideTransition());
        this.DefaultStyleKey = typeof(LineChart);
        WinUIResourceStrings.ObserveChanges(this, () => this._presenter?.Render());
        ChartPalette.RegisterCallbacks(this, this.OnAppearanceChanged);
        ChartAxisAppearance.RegisterCallbacks(this, this.OnAppearanceChanged);
        ChartLegend.RegisterCallbacks(this, this.OnAppearanceChanged);
        this.ActualThemeChanged += (_, _) => this._presenter?.Render();
        this.RegisterPropertyChangedCallback(ForegroundProperty, this.OnAppearanceChanged);
        this.RegisterPropertyChangedCallback(BorderBrushProperty, this.OnAppearanceChanged);
        this.RegisterPropertyChangedCallback(FontFamilyProperty, this.OnAppearanceChanged);
        this.RegisterPropertyChangedCallback(FontSizeProperty, this.OnAppearanceChanged);
    }

    /// <summary>Occurs when the visible viewport or committed selection changes.</summary>
    public new event PropertyChangedEventHandler? PropertyChanged
    {
        add => base.PropertyChanged += value;
        remove => base.PropertyChanged -= value;
    }

    private void MeasureVisibleSeries()
    {
        var data = this.EffectiveData;
        this.VisibleExtent = data is null || ChartSeriesVisibility.GetModel(this).Hidden.Count == 0
            ? data?.Extent
            : LineChartData.Measure(data.Series.Where((_, i) => ChartSeriesVisibility.IsNotHidden(this, i))).Extent;
    }

    internal void OnSeriesVisibilityChanged()
    {
        var previous = this.VisibleExtent;
        this.MeasureVisibleSeries();
        if (previous == this.VisibleExtent && previous is not null)
        {
            return;
        }

        this.ViewportGroup?.Refresh(visibilityChanged: true);
        if (this._sharedExtent is null)
        {
            this._presenter?.CancelGesture();
            var viewport = this.VisibleViewport;
            if (viewport is not null && viewport != this.Viewport && !viewport.FitsWithin(this.VisibleExtent))
            {
                viewport = null;
            }

            this.ApplyViewport(viewport, visibilityChanged: true);
            this.NavigationExtentChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Clears the selected range and cancels a selection drag on this chart.</summary>
    /// <remarks>Clears the range on other members when this chart participates in selection synchronization.</remarks>
    public void ClearRangeSelection()
    {
        this._presenter?.CancelSelectionDrag();
        this.SetSelectedRange(null);
    }

    /// <summary>Zooms to the selected X range and clears the selection.</summary>
    /// <returns>Whether there was a selection to zoom to.</returns>
    public bool ZoomToRangeSelection()
    {
        if (this.SelectedRange is not { } range)
        {
            return false;
        }

        this.RequestViewport(range);
        this.ClearRangeSelection();
        return true;
    }

    /// <summary>Fits the chart or its viewport group while preserving any binding on <see cref="Viewport"/>.</summary>
    public void ResetViewport()
    {
        if (this._visibleViewport is null)
        {
            this.ClearRangeSelection();
        }
        else
        {
            this.RequestViewport(null);
        }
    }

    /// <summary>Zooms around a position from 0 at the left edge to 1 at the right edge.</summary>
    /// <param name="factor">A finite factor greater than zero. A factor greater than one zooms in.</param>
    /// <param name="anchor">The relative position to hold in place while zooming.</param>
    /// <returns>Whether the viewport changed.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The factor is nonfinite or nonpositive, or the anchor is nonfinite or outside [0, 1].</exception>
    public bool ZoomBy(double factor, double anchor = 0.5)
    {
        if (!double.IsFinite(factor) || factor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(factor));
        }

        if (!double.IsFinite(anchor) || anchor < 0 || anchor > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(anchor));
        }

        return factor != 1 && this.Navigate(factor, anchor, 0);
    }

    /// <summary>Pans by a fraction of the visible width. Positive values move toward later X values.</summary>
    /// <param name="fraction">The signed fraction of the current visible width to move.</param>
    /// <returns>Whether the viewport changed.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The fraction is nonfinite.</exception>
    public bool PanBy(double fraction)
    {
        if (!double.IsFinite(fraction))
        {
            throw new ArgumentOutOfRangeException(nameof(fraction));
        }

        return fraction != 0 && this.Navigate(1, 0, fraction);
    }

    /// <inheritdoc />
    [WinRT.DynamicWindowsRuntimeCast(typeof(Canvas))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Panel))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBlock))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Popup))]
    protected override void OnApplyTemplate()
    {
        this._presenter?.Detach();
        this._presenter = null;
        base.OnApplyTemplate();

        if (this.GetTemplateChild(PlotPartName) is Canvas plot)
        {
            this._presenter = new LineChartPresenter(
                this, plot, this.GetTemplateChild(LegendPartName) as Panel, this.GetTemplateChild(DetailsPartName) as TextBlock,
                this.GetTemplateChild(ChartInspectorPresenter.PartName) as Popup);
            this._presenter.Render();
        }
    }

    /// <inheritdoc />
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new LineChartAutomationPeer(this);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(InputSystemCursor))]
    internal void SetViewportCursor(InputSystemCursorShape? shape)
    {
        var previous = this.ProtectedCursor as InputSystemCursor;
        if (previous?.CursorShape == shape)
        {
            return;
        }

        this.ProtectedCursor = shape is { } cursor ? InputSystemCursor.Create(cursor) : null;
        previous?.Dispose();
    }

    internal void SetSharedViewport(LineChartViewport? extent, LineChartViewport? viewport, bool visibilityChanged = false)
    {
        var previous = this._sharedExtent;
        this._sharedExtent = extent?.IsTimeBased == this.EffectiveData?.IsTimeBased ? extent : null;
        this.ApplyViewport(
            this._sharedExtent is null ? previous is null ? this.VisibleViewport : this.Viewport : viewport ?? this._sharedExtent,
            visibilityChanged);
        if (previous != this._sharedExtent)
        {
            this.NavigationExtentChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    internal void SetSelectedRange(LineChartViewport? range)
    {
        if (this.SharesSelection)
        {
            this.ViewportGroup!.SetSelection(range);
        }
        else
        {
            this.ApplySelectedRange(range);
        }
    }

    internal void SetSelectionPreview(LineChartViewport? range)
    {
        if (this.SharesSelection)
        {
            this.ViewportGroup!.SetSelectionPreview(this, range);
        }
        else
        {
            this.ApplySelectionPreview(range);
        }
    }

    internal void ApplySelectionPreview(LineChartViewport? range)
    {
        this._presenter?.ShowSelectionPreview(this.IsRangeSelectionEnabled ? range : null);
    }

    internal void ApplySelectedRange(LineChartViewport? range)
    {
        range = this.IsRangeSelectionEnabled ? range : null;
        if (this.SelectedRange != range)
        {
            this.SelectedRange = range;
            this._presenter?.RefreshSelection();
            this.NotifyPropertyChanged(SelectedRangeChangedArgs);
            this.RangeSelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    internal bool SetNavigationWindow(double first, double last)
    {
        if (this.NavigationExtent is not { } extent
            || extent.Slice(first, last) is not { } next
            || next == (this.VisibleViewport ?? extent))
        {
            return false;
        }

        this.RequestViewport(next == extent ? null : next);
        return true;
    }

    private bool Navigate(double factor, double anchor, double shift)
    {
        if (this.NavigationExtent is not { } extent)
        {
            return false;
        }

        var current = this.VisibleViewport ?? extent;
        var (first, last) = extent.GetFractions(current);
        var width = last - first;
        if (width <= 0)
        {
            return false;
        }

        var nextWidth = Math.Min(1, width / factor);
        var nextStart = Math.Clamp(first + (width - nextWidth) * anchor + width * shift, 0, 1 - nextWidth);
        return this.SetNavigationWindow(nextStart, nextStart + nextWidth);
    }

    internal void OnRenderingPreferenceChanged() => this._presenter?.Render(keepSelectionDrag: true);

    private static void OnMarksChanged(Control owner)
    {
        ((LineChart)owner)._presenter?.Render(keepSelectionDrag: true);
    }

    private static void OnAxisDefinitionChanged(Control owner, DependencyProperty property)
    {
        var chart = (LineChart)owner;
        chart._presenter?.ClearInspection();
        chart._presenter?.CancelGesture();
        if (property == XAxisDefinitionProperty)
        {
            chart.ClearRangeSelection();
        }

        chart._presenter?.Render();
    }

    private static void OnViewportChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((LineChart)sender).RequestViewport((LineChartViewport?)args.NewValue);
    }

    private static void OnViewportGroupChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var chart = (LineChart)sender;
        (args.OldValue as LineChartViewportGroup)?.Remove(chart);
        if (args.NewValue is LineChartViewportGroup group)
        {
            group.Add(chart);
        }
        else
        {
            chart.SetSharedViewport(null, null);
        }
    }

    private void RequestViewport(LineChartViewport? viewport)
    {
        if (this._sharedExtent is { } extent && (viewport is null || viewport.IsTimeBased == extent.IsTimeBased))
        {
            this.ViewportGroup?.RequestViewport(viewport);
        }
        else if (this._sharedExtent is null)
        {
            this.ApplyViewport(viewport);
        }
    }

    private static void OnViewportInteractionChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var chart = (LineChart)sender;
        chart._presenter?.CancelGesture();
        chart._presenter?.RefreshViewportInput();
    }

    private static void OnRangeSelectionEnabledChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var chart = (LineChart)sender;
        if (chart.IsRangeSelectionEnabled)
        {
            chart._presenter?.RefreshViewportInput();
            if (chart.SharesSelection)
            {
                chart.ViewportGroup!.Refresh();
            }
        }
        else
        {
            chart._presenter?.CancelSelectionDrag();
            chart.ViewportGroup?.SetSelectionPreview(chart, null);
            chart.ApplySelectionPreview(null);
            chart.ApplySelectedRange(null);
        }
    }

    private void ApplyViewport(LineChartViewport? viewport, bool visibilityChanged = false)
    {
        if (viewport?.IsTimeBased != this.EffectiveData?.IsTimeBased)
        {
            viewport = null;
        }

        var changed = this._visibleViewport != viewport;
        this._visibleViewport = viewport;
        if (changed)
        {
            this._presenter?.CancelSelectionDrag();
        }

        if (this.SelectedRange is { } range
            && (visibilityChanged ? !range.FitsWithin(this.SharesSelection ? this._sharedExtent : this.VisibleExtent, viewport) : changed))
        {
            this.ApplySelectedRange(null);
        }

        if (!changed)
        {
            return;
        }

        this.ApplySelectionPreview(null);
        if (!ChartInteractionGroup.HasPreview(this))
        {
            this._presenter?.ClearInspection();
        }

        this._presenter?.QueueViewportRender();
        this.NotifyPropertyChanged(VisibleViewportChangedArgs);
        this.ViewportChanged?.Invoke(this, EventArgs.Empty);
    }

    private static void OnChartPropertyChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var chart = (LineChart)sender;
        if (args.Property == MilestonesProperty)
        {
            chart._inlineMilestones?.SetEnabled(chart.Milestones is null);
            OnMarksChanged(chart);
            return;
        }

        if (args.Property == DataProperty)
        {
            var previous = (LineChartData?)args.OldValue ?? chart._inlineData;
            chart._inline?.SetEnabled(chart.Data is null);
            chart._inlineData = chart._inline is not null && chart.Data is null && chart.IsLoaded ? chart.CreateSnapshot() : null;
            chart.OnDataChanged(previous);
            return;
        }

        if (args.Property == ModeProperty || args.Property == XAxisProperty || args.Property == YAxisProperty)
        {
            chart._presenter?.ClearInspection();
            chart._presenter?.CancelGesture();
        }

        if (args.Property == XAxisProperty)
        {
            chart.ClearRangeSelection();
        }

        chart._presenter?.Render();
    }

    private void OnDataChanged(LineChartData? previous)
    {
        this.MeasureVisibleSeries();
        ChartSelection.OnDataChanged(this, previous, this.EffectiveData);
        if (!ChartInteractionGroup.HasPreview(this))
        {
            this._presenter?.ClearInspection();
        }

        this._presenter?.CancelGesture();
        this.ClearRangeSelection();
        this.ViewportGroup?.Refresh();
        if (this._sharedExtent is null)
        {
            this.ApplyViewport(this.Viewport);
        }

        this._presenter?.Render();
    }

    internal void RefreshPointSelection()
    {
        this._presenter?.RefreshPointSelection();
    }

    private void OnAppearanceChanged(DependencyObject sender, DependencyProperty property)
    {
        this._presenter?.Render();
    }

    private static void OnInspectionGuideTransitionDurationChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((LineChart)sender)._presenter?.FinishGuideTransition();
    }

    private sealed partial class LineChartAutomationPeer(LineChart owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override string GetClassNameCore()
        {
            return nameof(LineChart);
        }

        protected override AutomationControlType GetAutomationControlTypeCore()
        {
            return AutomationControlType.Group;
        }

        protected override string GetNameCore()
        {
            var name = base.GetNameCore();
            return string.IsNullOrWhiteSpace(name) ? WinUIResourceStrings.Get("LineChartName") : name;
        }
    }
}
