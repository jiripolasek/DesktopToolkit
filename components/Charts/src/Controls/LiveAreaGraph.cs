// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Buffers;
using System.Globalization;
using System.Numerics;
using System.Text;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Brushes;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.System;
using Windows.UI;
using DispatcherQueue = Microsoft.UI.Dispatching.DispatcherQueue;
using DispatcherQueueTimer = Microsoft.UI.Dispatching.DispatcherQueueTimer;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>
/// Displays continuously scrolling time-series areas with optional pointer and keyboard inspection.
/// </summary>
[TemplatePart(Name = CanvasHostPartName, Type = typeof(Grid))]
[TemplatePart(Name = TooltipPartName, Type = typeof(Border))]
[TemplatePart(Name = TooltipTimePartName, Type = typeof(TextBlock))]
[TemplatePart(Name = TooltipValuesPartName, Type = typeof(StackPanel))]
[TemplateVisualState(Name = "Standard", GroupName = "PresentationStates")]
[TemplateVisualState(Name = "Sparkline", GroupName = "PresentationStates")]
[Microsoft.UI.Xaml.Markup.ContentProperty(Name = nameof(Traces))]
public sealed partial class LiveAreaGraph : ChartBase
{
    private const string CanvasHostPartName = "PART_CanvasHost";
    private const string TooltipPartName = "PART_Tooltip";
    private const string TooltipTimePartName = "PART_TooltipTime";
    private const string TooltipValuesPartName = "PART_TooltipValues";
    private const string DefaultTooltipValueFormat = "0.#";
    private const double DefaultMaximum = 100;
    private const float PointOutlineRadius = 4.25f;
    private const float PointFillRadius = 2.75f;
    private static readonly TimeSpan RenderInterval = TimeSpan.FromMilliseconds(1000d / 30d);
    private static readonly TimeSpan InspectionInterval = TimeSpan.FromMilliseconds(100);

    /// <summary>Identifies the <see cref="TooltipValueFormat"/> dependency property.</summary>
    public static readonly DependencyProperty TooltipValueFormatProperty = DependencyProperty.Register(
        nameof(TooltipValueFormat), typeof(string), typeof(LiveAreaGraph),
        new PropertyMetadata(DefaultTooltipValueFormat, OnTooltipPresentationChanged));

    /// <summary>Identifies the <see cref="TooltipValueSuffix"/> dependency property.</summary>
    public static readonly DependencyProperty TooltipValueSuffixProperty = DependencyProperty.Register(
        nameof(TooltipValueSuffix), typeof(string), typeof(LiveAreaGraph),
        new PropertyMetadata(string.Empty, OnTooltipPresentationChanged));

    /// <summary>Identifies the <see cref="Presentation"/> dependency property.</summary>
    public static readonly DependencyProperty PresentationProperty = DependencyProperty.Register(
        nameof(Presentation), typeof(LiveGraphPresentation), typeof(LiveAreaGraph),
        new PropertyMetadata(LiveGraphPresentation.Standard, OnPlotPresentationChanged));

    /// <summary>Identifies the <see cref="AreaFillBaseline"/> dependency property.</summary>
    public static readonly DependencyProperty AreaFillBaselineProperty = DependencyProperty.Register(
        nameof(AreaFillBaseline), typeof(double), typeof(LiveAreaGraph), new PropertyMetadata(0d, OnPlotPresentationChanged));

    /// <summary>Identifies the <see cref="AreaFillMode"/> dependency property.</summary>
    public static readonly DependencyProperty AreaFillModeProperty = DependencyProperty.Register(
        nameof(AreaFillMode), typeof(ChartAreaFillMode), typeof(LiveAreaGraph),
        new PropertyMetadata(ChartAreaFillMode.Minimum, OnPlotPresentationChanged));

    /// <summary>Identifies the <see cref="MarkerPlacement"/> dependency property.</summary>
    public static readonly DependencyProperty MarkerPlacementProperty = DependencyProperty.Register(
        nameof(MarkerPlacement), typeof(ChartMarkerPlacement), typeof(LiveAreaGraph),
        new PropertyMetadata(ChartMarkerPlacement.None, OnPlotPresentationChanged));

    /// <summary>Identifies the <see cref="Interpolation"/> dependency property.</summary>
    public static readonly DependencyProperty InterpolationProperty = DependencyProperty.Register(
        nameof(Interpolation), typeof(LiveGraphInterpolation), typeof(LiveAreaGraph),
        new PropertyMetadata(LiveGraphInterpolation.Eased, OnInterpolationChanged));

    /// <summary>Identifies the <see cref="HistoryDuration"/> dependency property.</summary>
    public static readonly DependencyProperty HistoryDurationProperty = DependencyProperty.Register(
        nameof(HistoryDuration), typeof(TimeSpan), typeof(LiveAreaGraph),
        new PropertyMetadata(
            TimeSpan.FromSeconds(60), static (sender, args) => ((LiveAreaGraph)sender).SetHistoryDurationCore((TimeSpan)args.NewValue)));

    /// <summary>Identifies the <see cref="GridMode"/> dependency property.</summary>
    public static readonly DependencyProperty GridModeProperty = DependencyProperty.Register(
        nameof(GridMode), typeof(LiveGraphGridMode), typeof(LiveAreaGraph),
        new PropertyMetadata(
            LiveGraphGridMode.Cross, static (sender, args) => ((LiveAreaGraph)sender).SetGridModeCore((LiveGraphGridMode)args.NewValue)));

    /// <summary>Identifies the <see cref="TransitionDuration"/> dependency property.</summary>
    public static readonly DependencyProperty TransitionDurationProperty = DependencyProperty.Register(
        nameof(TransitionDuration), typeof(TimeSpan), typeof(LiveAreaGraph),
        new PropertyMetadata(
            TimeSpan.FromMilliseconds(420),
            static (sender, args) => ((LiveAreaGraph)sender).SetTransitionDurationCore((TimeSpan)args.NewValue)));

    /// <summary>Identifies the <see cref="GridSpacing"/> dependency property.</summary>
    public static readonly DependencyProperty GridSpacingProperty = DependencyProperty.Register(
        nameof(GridSpacing), typeof(double), typeof(LiveAreaGraph),
        new PropertyMetadata(32d, static (sender, args) => ((LiveAreaGraph)sender).SetGridSpacingCore((double)args.NewValue)));

    /// <summary>Identifies the <see cref="IsPaused"/> dependency property.</summary>
    public static readonly DependencyProperty IsPausedProperty = DependencyProperty.Register(
        nameof(IsPaused), typeof(bool), typeof(LiveAreaGraph),
        new PropertyMetadata(false, static (sender, args) => ((LiveAreaGraph)sender).SetIsPausedCore((bool)args.NewValue)));

    /// <summary>Identifies the <see cref="ValueRange"/> dependency property.</summary>
    public static readonly DependencyProperty ValueRangeProperty = DependencyProperty.Register(
        nameof(ValueRange), typeof(LiveGraphRange), typeof(LiveAreaGraph),
        new PropertyMetadata(null, static (sender, args) => ((LiveAreaGraph)sender).ApplyValueRange((LiveGraphRange?)args.NewValue)));

    /// <summary>Identifies the <see cref="SeriesSource"/> dependency property.</summary>
    public static readonly DependencyProperty SeriesSourceProperty = DependencyProperty.Register(
        nameof(SeriesSource), typeof(LiveGraphSeriesCollection), typeof(LiveAreaGraph),
        new PropertyMetadata(null, static (sender, _) => ((LiveAreaGraph)sender).UpdateSource()));

    private readonly object _syncRoot = new();
    private readonly MonotonicClock _clock;
    private readonly SampleHistory _samples = new();
    private readonly List<TextBlock> _tooltipValueTexts = [];
    private readonly DispatcherTimer _inspectionTimer;
    private readonly ChartLegendSource _legendSource;
    private readonly DispatcherQueue _uiDispatcher;
    private readonly Windows.UI.ViewManagement.AccessibilitySettings _accessibility = new();
    private readonly Windows.UI.ViewManagement.UISettings _labelSettings = new();
    private readonly ChartSeriesPresenter _interaction;
    private readonly int _ownerThread = Environment.CurrentManagedThreadId;
    private readonly object _strokeStyleLock = new();
    private readonly ChartMotionPreference _motion;
    private LiveGraphSeries[]? _legendSeries;
    private volatile bool _legendShowsValues;
    private volatile bool _hasLabelFormatter;
    private int _legendUpdateQueued;
    private LiveGraphSeries[] _seriesSnapshot = [];
    private ChartCanvasLabelStyle? _labelStyle;
    private ChartColorSet? _palette;
    private ChartPaletteMap? _paletteMap;
    private bool _repeatPalette;
    private ChartAppearance? _appearance;
    private bool _useSystemColors;
    private ElementTheme _paletteTheme;
    private (Color Color, float Width, float HollowWidth) _outline;
    private ChartPen? _gridPen;
    private ChartPen? _crosshairPen;
    private ChartPen? _selectionPen;
    private (HashSet<int> Outlined, HashSet<int> Selected, Color Color) _selection = ([], [], default);
    private int _highlightedSeries = -1;
    private IReadOnlyList<LiveGraphSeries> _seriesView = Array.Empty<LiveGraphSeries>();
    private bool _usesSeriesSource;
    private Brush[] _tooltipSwatches = [];
    private LiveGraphSeries[]? _tooltipSeries;
    private ContentPresenter? _customTooltipPresenter;
    private ChartInspectionContent? _customTooltipContent;
    private DispatcherQueueTimer? _hoverTimer;
    private Point _pendingInspection;
    private ChartContextMenuPresenter? _contextMenu;
    private ChartInspectorMotion? _tooltipMotion;
    private Grid? _canvasHost;
    private CanvasAnimatedControl? _canvas;
    private CanvasLifetime? _canvasLifetime;
    private Border? _tooltipBorder;
    private TextBlock? _tooltipTimeText;
    private StackPanel? _tooltipValuesPanel;
    private LiveGraphSeries[]? _strokeSeries;
    private CanvasStrokeStyle?[] _edgeStyles = [];
    private CanvasStrokeStyle?[] _outlineStyles = [];
    private TimeSpan _historyDuration = TimeSpan.FromSeconds(60);
    private TimeSpan _transitionDuration = TimeSpan.FromMilliseconds(420);
    private LiveGraphInterpolation _interpolation;
    private LiveGraphGridMode _gridMode = LiveGraphGridMode.Cross;
    private bool _isSparkline;
    private ChartAreaFillMode _areaFillMode = ChartAreaFillMode.Minimum;
    private double _areaFillBaseline;
    private double _outlineThickness = 1;
    private ChartMarkerPlacement _markerPlacement;
    private double _gridSpacing = 32;
    private double _minimum = 0;
    private double _maximum = DefaultMaximum;
    private Color _effectiveGridColor;
    private Color _effectiveInspectionLineColor;
    private Color _effectiveInspectionPointOutlineColor;
    private bool _isPaused;
    private DateTimeOffset _pausedAt;
    private bool _isInspectionVisible;
    private bool _isPointerOver;
    private bool _isInspectionPinned;
    private double _inspectionX;
    private double _inspectionY;

    /// <summary>Gets or sets the Y value for Baseline fills. Nonfinite values fall back to zero.</summary>
    public double AreaFillBaseline
    {
        get => (double)this.GetValue(AreaFillBaselineProperty);
        set => this.SetValue(AreaFillBaselineProperty, value);
    }

    /// <summary>
    /// Gets a snapshot of the configured series, in the same order expected by
    /// <see cref="AppendSample(double[])"/>.
    /// </summary>
    public IReadOnlyList<LiveGraphSeries> Series
    {
        get
        {
            lock (this._syncRoot)
            {
                return this._seriesView;
            }
        }
    }

    /// <summary>
    /// Gets or sets the numeric format used for values in the inspection tooltip.
    /// </summary>
    public string TooltipValueFormat
    {
        get => (string?)this.GetValue(TooltipValueFormatProperty) ?? DefaultTooltipValueFormat;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            this.SetValue(TooltipValueFormatProperty, value);
        }
    }

    /// <summary>
    /// Gets or sets text appended to each formatted inspection value, such as "%".
    /// </summary>
    public string TooltipValueSuffix
    {
        get => (string?)this.GetValue(TooltipValueSuffixProperty) ?? string.Empty;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            this.SetValue(TooltipValueSuffixProperty, value);
        }
    }

    /// <summary>Gets or sets the graph layout. Defaults to Standard.</summary>
    public LiveGraphPresentation Presentation
    {
        get => (LiveGraphPresentation)this.GetValue(PresentationProperty);
        set => this.SetValue(PresentationProperty, value);
    }

    /// <summary>Gets or sets the fill boundary for live series. Defaults to Minimum.</summary>
    public ChartAreaFillMode AreaFillMode
    {
        get => (ChartAreaFillMode)this.GetValue(AreaFillModeProperty);
        set => this.SetValue(AreaFillModeProperty, value);
    }

    /// <summary>Gets or sets the placement of endpoint markers. Defaults to None.</summary>
    public ChartMarkerPlacement MarkerPlacement
    {
        get => (ChartMarkerPlacement)this.GetValue(MarkerPlacementProperty);
        set => this.SetValue(MarkerPlacementProperty, value);
    }

    /// <summary>Gets or sets how incoming values change the curve. Changing the mode redraws retained history.</summary>
    public LiveGraphInterpolation Interpolation
    {
        get => (LiveGraphInterpolation)this.GetValue(InterpolationProperty);
        set => this.SetValue(InterpolationProperty, value);
    }

    /// <summary>
    /// Gets or sets the amount of time visible in the graph.
    /// </summary>
    public TimeSpan HistoryDuration
    {
        get
        {
            lock (this._syncRoot)
            {
                return this._historyDuration;
            }
        }

        set => this.SetValue(HistoryDurationProperty, value);
    }

    /// <summary>Gets or sets the background guide pattern.</summary>
    public LiveGraphGridMode GridMode
    {
        get
        {
            lock (this._syncRoot)
            {
                return this._gridMode;
            }
        }

        set => this.SetValue(GridModeProperty, value);
    }

    /// <summary>
    /// Gets or sets how long a newly appended endpoint takes to reach its sampled value.
    /// Set this to <see cref="TimeSpan.Zero"/> for immediate, step-like updates.
    /// Smooth mode can extend a nonzero duration to cover the recent cadence, up to twice the configured duration.
    /// </summary>
    public TimeSpan TransitionDuration
    {
        get
        {
            lock (this._syncRoot)
            {
                return this._transitionDuration;
            }
        }

        set => this.SetValue(TransitionDurationProperty, value);
    }

    /// <summary>
    /// Gets or sets the grid interval in effective pixels.
    /// </summary>
    public double GridSpacing
    {
        get
        {
            lock (this._syncRoot)
            {
                return this._gridSpacing;
            }
        }

        set => this.SetValue(GridSpacingProperty, value);
    }

    /// <summary>Gets or sets the finite lower bound, which must be less than Maximum.</summary>
    public double Minimum
    {
        get
        {
            lock (this._syncRoot)
            {
                return this._minimum;
            }
        }

        set
        {
            var other = this.Maximum;
            if (!double.IsFinite(value) || value >= other)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Minimum must be finite and lower than Maximum.");
            }

            this.ValueRange = new LiveGraphRange(value, other);
        }
    }

    /// <summary>Gets or sets the finite upper bound, which must be greater than Minimum.</summary>
    public double Maximum
    {
        get
        {
            lock (this._syncRoot)
            {
                return this._maximum;
            }
        }

        set
        {
            var other = this.Minimum;
            if (!double.IsFinite(value) || value <= other)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Maximum must be finite and higher than Minimum.");
            }

            this.ValueRange = new LiveGraphRange(other, value);
        }
    }

    /// <summary>
    /// Freezes the graph at its current position. Samples cannot be appended while paused.
    /// Resuming shifts the retained timestamps so the visible graph continues where it stopped.
    /// </summary>
    public bool IsPaused
    {
        get
        {
            lock (this._syncRoot)
            {
                return this._isPaused;
            }
        }

        set => this.SetValue(IsPausedProperty, value);
    }

    /// <summary>Gets or sets the bindable series configuration.</summary>
    /// <remarks>
    /// The order defines the sample columns. Replacing only their appearance retains history.
    /// Changing names, keys or order clears history. Null clears the graph and restores imperative setup.
    /// </remarks>
    public LiveGraphSeriesCollection? SeriesSource
    {
        get => (LiveGraphSeriesCollection?)this.GetValue(SeriesSourceProperty);
        set => this.SetValue(SeriesSourceProperty, value);
    }

    /// <summary>Gets or sets both vertical bounds. Null restores the default range of 0 to 100.</summary>
    public LiveGraphRange? ValueRange
    {
        get => (LiveGraphRange?)this.GetValue(ValueRangeProperty);
        set => this.SetValue(ValueRangeProperty, value);
    }

    private bool CanInspect =>
        this.IsEnabled && this._contextMenu?.IsOpen != true && ChartInspection.GetIsEnabled(this);

    /// <summary>Initializes a new instance with the default theme and animation settings.</summary>
    public LiveAreaGraph()
        : this(TimeProvider.System)
    {
    }

    internal LiveAreaGraph(TimeProvider timeProvider)
    {
        this._motion = new ChartMotionPreference(this, this.FinishTransition);
        this._clock = new MonotonicClock(timeProvider);
        this._uiDispatcher = this.DispatcherQueue;
        this._legendSource = ChartLegendSource.For(this);
        this._legendSource.RefreshFromChart = this.RefreshLegend;
        this._interaction = new ChartSeriesPresenter(this, () => this.Series.Count, this.HighlightSeries);
        WinUIResourceStrings.ObserveChanges(
            this, () =>
            {
                this.RefreshLegend();
                this.UpdateInspectionTooltip();
            });
        ChartLegend.RegisterCallbacks(this, OnLegendAppearanceChanged);
        this.RegisterPropertyChangedCallback(ForegroundProperty, OnLegendAppearanceChanged);
        this.RegisterPropertyChangedCallback(FontSizeProperty, OnLegendAppearanceChanged);
        this.RegisterPropertyChangedCallback(FontFamilyProperty, OnLegendAppearanceChanged);
        this.RegisterPropertyChangedCallback(LanguageProperty, OnLegendAppearanceChanged);
        this.RegisterPropertyChangedCallback(FlowDirectionProperty, OnLegendAppearanceChanged);
        this.RegisterPropertyChangedCallback(ChartRendering.PreferenceProperty, (_, _) =>
        {
            this._preference = ChartRendering.GetPreference(this);
            this._canvas?.Invalidate();
        });
        this.DefaultStyleKey = typeof(LiveAreaGraph);
        this.IsTabStop = true;
        this.UseSystemFocusVisuals = true;

        this._inspectionTimer = new DispatcherTimer { Interval = InspectionInterval, };
        this._inspectionTimer.Tick += this.OnInspectionTimerTick;

        ElementLifetime.Observe(this, this.OnLoaded, this.OnUnloaded);
        this.ActualThemeChanged += this.OnActualThemeChanged;
        ChartPalette.RegisterCallbacks(this, (_, _) => this.RefreshPalette(), (_, _) => this.RefreshLabels());
        this.RegisterPropertyChangedCallback(ChartAxisAppearance.GridLinePenProperty, (_, _) => this.RefreshPalette());
        this.PointerEntered += this.OnPointerEnteredOrMoved;
        this.PointerMoved += this.OnPointerEnteredOrMoved;
        this.PointerExited += this.OnPointerExited;
        this.Tapped += this.OnTapped;
        this.RegisterPropertyChangedCallback(
            ChartInspection.IsEnabledProperty, (_, _) =>
            {
                if (!ChartInspection.GetIsEnabled(this))
                {
                    this.HideInspection();
                }
            });
        this.RegisterPropertyChangedCallback(
            ChartInspection.ContentTemplateProperty, (_, _) =>
            {
                this.ResetTooltipRows();
                this.UpdateInspectionTooltip();
            });
        this.IsEnabledChanged += (_, _) =>
        {
            if (!this.IsEnabled)
            {
                this.HideInspection();
            }
        };
        this.GotFocus += this.OnGotFocus;
        this.LostFocus += this.OnLostFocus;
        this.KeyDown += this.OnKeyDown;

        this.UpdateEffectiveGridColor();
    }

    private void FinishTransition()
    {
        lock (this._syncRoot)
        {
            if (this._samples.Count > 0)
            {
                var last = this._samples[^1];
                this._samples[^1] = last with
                {
                    StartValues = last.TargetValues,
                    RequestedDuration = TimeSpan.Zero,
                    TransitionDuration = TimeSpan.Zero,
                    SmoothControls = null
                };
            }
        }

        this._canvas?.Invalidate();
    }

    private void ApplySeriesSource(LiveGraphSeriesCollection? source, InlineChange change = InlineChange.Structure)
    {
        var previous = this._seriesView;
        var next = source?.Snapshot ?? Array.Empty<LiveGraphSeries>();
        lock (this._syncRoot)
        {
            var sameColumns = this._seriesSnapshot.Length == next.Length
                              && !(source is not null && source == this._inlineData && change == InlineChange.Structure);
            for (var index = 0; sameColumns && index < next.Length; index++)
            {
                sameColumns = previous[index].Key == next[index].Key
                              && string.Equals(previous[index].Name, next[index].Name, StringComparison.Ordinal);
            }

            if (!sameColumns)
            {
                this._samples.Clear();
            }

            this._seriesView = source?.Series ?? Array.Empty<LiveGraphSeries>();
            this._seriesSnapshot = this.ResolveSeries(next);
            this._usesSeriesSource = source is not null;
        }

        if (change != InlineChange.Appearance)
        {
            ChartSelection.OnDataChanged(this, previous, this._seriesView);
        }

        this._interaction.Refresh();
        this.HideInspection();
        this.ResetTooltipRows();
        this.RefreshLegend();
        if (this._hasLabelFormatter)
        {
            this.RefreshLabels();
        }
    }

    private void ApplyValueRange(LiveGraphRange? range)
    {
        lock (this._syncRoot)
        {
            this._minimum = range?.Minimum ?? 0;
            this._maximum = range?.Maximum ?? DefaultMaximum;
        }

        this._canvas?.Invalidate();
    }

    private void SetHistoryDurationCore(TimeSpan value)
    {
        if (value < TimeSpan.FromSeconds(1))
        {
            throw new ArgumentOutOfRangeException(nameof(value), "HistoryDuration must be at least one second.");
        }

        lock (this._syncRoot)
        {
            this._historyDuration = value;
            this.TrimSamplesCore(this._samples.Count > 0 ? this._samples[^1].Timestamp : this._clock.Now);
        }

        this._canvas?.Invalidate();
    }

    private void SetGridModeCore(LiveGraphGridMode value)
    {
        lock (this._syncRoot)
        {
            this._gridMode = value;
        }

        this._canvas?.Invalidate();
    }

    private void SetTransitionDurationCore(TimeSpan value)
    {
        if (value < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(value));
        }

        lock (this._syncRoot)
        {
            this._transitionDuration = value;
        }
    }

    private void SetGridSpacingCore(double value)
    {
        if (!double.IsFinite(value) || value < 8)
        {
            throw new ArgumentOutOfRangeException(nameof(value), "GridSpacing must be a finite value of at least 8 pixels.");
        }

        lock (this._syncRoot)
        {
            this._gridSpacing = value;
        }

        this._canvas?.Invalidate();
    }

    private void SetIsPausedCore(bool value)
    {
        CanvasAnimatedControl? canvas;

        lock (this._syncRoot)
        {
            if (this._isPaused == value)
            {
                return;
            }

            if (value)
            {
                this._pausedAt = this._clock.Now;
            }
            else if (this._samples.Count > 0)
            {
                // Limit the whole shift so even the last instant fits and sample spacing is preserved.
                var elapsed = this._clock.Now - this._pausedAt;
                var remaining = DateTimeOffset.MaxValue - this._samples[^1].Timestamp;
                var shift = elapsed < remaining ? elapsed : remaining;
                for (var index = 0; index < this._samples.Count; index++)
                {
                    var sample = this._samples[index];
                    var time = sample.Timestamp;
                    if (time.Ticks > DateTimeOffset.MaxValue.Ticks - shift.Ticks)
                    {
                        time = time.ToUniversalTime();
                    }

                    this._samples[index] = sample with { Timestamp = time + shift };
                }
            }

            this._isPaused = value;
            canvas = this._canvas;
        }

        if (canvas is not null)
        {
            canvas.Paused = value;
        }
    }

    /// <summary>
    /// Adds a series and returns its immutable descriptor. Configure every series before
    /// appending the first sample so each sample has a stable value-to-series mapping.
    /// </summary>
    public LiveGraphSeries AddSeries(
        string name,
        Color edgeLineColor,
        Color fillColor,
        float edgeLineThickness = 2f,
        LiveGraphEdgeLineStyle edgeLineStyle = LiveGraphEdgeLineStyle.Solid)
    {
        return this.AddSeriesCore(new LiveGraphSeries(name, edgeLineColor, fillColor, edgeLineThickness, edgeLineStyle), nameof(name));
    }

    /// <summary>Adds a configured series before the first sample and returns the same descriptor.</summary>
    public LiveGraphSeries AddSeries(LiveGraphSeries series)
    {
        ArgumentNullException.ThrowIfNull(series);
        return this.AddSeriesCore(series, nameof(series));
    }

    private LiveGraphSeries AddSeriesCore(LiveGraphSeries series, string parameter)
    {
        lock (this._syncRoot)
        {
            if (this._usesSeriesSource)
            {
                throw new InvalidOperationException("Use SeriesSource to configure series when it is set.");
            }

            if (this._samples.Count != 0)
            {
                throw new InvalidOperationException("All graph series must be configured before the first sample is appended.");
            }

            if (this._seriesSnapshot.Any(existing => string.Equals(existing.Name, series.Name, StringComparison.Ordinal)))
            {
                throw new ArgumentException($"A graph series named '{series.Name}' already exists.", parameter);
            }

            LiveGraphSeries[] next = [.. this._seriesView, series];
            ChartDataPoint.ValidateKeys(next, static item => item.Key, parameter);
            this._seriesView = Array.AsReadOnly(next);
            this._seriesSnapshot = this.ResolveSeries(next);
        }

        this.QueueLegendUpdate();
        return series;
    }

    /// <summary>
    /// Appends one value per configured series using the graph clock.
    /// </summary>
    /// <remarks>A producer thread can append before Loaded once the UI thread has configured the series.</remarks>
    public void AppendSample(params double[] values)
    {
        this.AppendSample(this._clock.Now, values);
    }

    /// <summary>
    /// Appends one timestamped value for every configured series.
    /// </summary>
    /// <remarks>A producer thread can append before Loaded once the UI thread has configured the series.</remarks>
    public void AppendSample(DateTimeOffset timestamp, params double[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        lock (this._syncRoot)
        {
            if (this._isPaused)
            {
                throw new InvalidOperationException("Resume the graph before appending samples.");
            }

            if (this._seriesSnapshot.Length == 0)
            {
                throw new InvalidOperationException("Add at least one graph series before appending samples.");
            }

            if (values.Length != this._seriesSnapshot.Length)
            {
                throw new ArgumentException(
                    $"Expected {this._seriesSnapshot.Length} values, but received {values.Length}.", nameof(values));
            }

            foreach (var value in values)
            {
                if (!double.IsFinite(value))
                {
                    throw new ArgumentException("Graph samples must contain only finite values.", nameof(values));
                }
            }

            if (this._samples.Count > 0 && timestamp < this._samples[^1].Timestamp)
            {
                throw new ArgumentOutOfRangeException(nameof(timestamp), "Sample timestamps must be monotonic.");
            }

            var previous = this._samples.Count > 0 ? this._samples[^1] : null;
            this._samples.Add(
                this.CreateSample(
                    previous, timestamp, (double[])values.Clone(),
                    this._motion.AnimationsEnabled ? this._transitionDuration : TimeSpan.Zero));
            this.TrimSamplesCore(timestamp);
        }

        if (this._legendShowsValues || this._hasLabelFormatter)
        {
            this.QueueLegendUpdate();
        }
    }

    /// <summary>Removes retained samples while preserving the configured series and pause state.</summary>
    public void Clear()
    {
        lock (this._syncRoot)
        {
            this._samples.Clear();
            this._isInspectionVisible = false;
        }

        this.QueueLegendUpdate();
        if (Environment.CurrentManagedThreadId == this._ownerThread)
        {
            this.HideInspection();
        }
        else
        {
            this._uiDispatcher.TryEnqueue(() =>
            {
                // A new inspection may have started since the producer cleared the samples.
                if (!this._isInspectionVisible)
                {
                    this.HideInspection();
                }
            });
        }
    }

    private void QueueLegendUpdate()
    {
        if ((!this._hasLabelFormatter && !this._legendSource.HasListeners) || Interlocked.Exchange(ref this._legendUpdateQueued, 1) != 0)
        {
            return;
        }

        if (!this._uiDispatcher.TryEnqueue(() =>
            {
                Volatile.Write(ref this._legendUpdateQueued, 0);
                this.RefreshLegend();
                if (this._hasLabelFormatter)
                {
                    this.RefreshLabels();
                }
            }))
        {
            Volatile.Write(ref this._legendUpdateQueued, 0);
        }
    }

    private static void OnLegendAppearanceChanged(DependencyObject sender, DependencyProperty property)
    {
        var graph = (LiveAreaGraph)sender;
        graph.RefreshLegend();
        if (graph.DataLabel is not null)
        {
            graph.RefreshLabels();
        }
    }

    private static ChartDataPoint SamplePoint(LiveGraphSeries series, int index, double value, DateTimeOffset timestamp)
    {
        return new(
            ChartDataPointKind.LiveSample, new ChartContextValue(series.Name, value, series, index, Timestamp: timestamp), null, series.Key,
            null);
    }

    private string FormatSample(InspectionSnapshot snapshot, int index)
    {
        var text = this.FormatTooltipValue(snapshot.Values[index]);
        return this.InspectionFormatter?.Invoke(
                   SamplePoint(snapshot.Source[index], index, snapshot.Values[index], snapshot.Timestamp), text)
               ?? text;
    }

    private ChartCanvasLabelStyle? CaptureLabels(bool highContrast)
    {
        var style = ChartCanvasLabelStyle.Capture(
            this, this._labelSettings, highContrast, this.TooltipValueFormat, this.TooltipValueSuffix);
        var formatter = this.DataLabel?.Formatter;
        this._hasLabelFormatter = style is not null && formatter is not null;
        if (style is null || formatter is null)
        {
            return style;
        }

        // Capture the latest submitted values on the UI thread, outside the render lock.
        IReadOnlyList<LiveGraphSeries> source;
        GraphSample sample;
        lock (this._syncRoot)
        {
            if (this._samples.Count == 0)
            {
                return style;
            }

            source = this._seriesView;
            sample = this._samples[^1];
        }

        var captions = new string?[source.Count];
        for (var index = 0; index < source.Count; index++)
        {
            var value = sample.TargetValues[index];
            captions[index] = formatter(
                SamplePoint(source[index], index, value, sample.Timestamp), style.Caption(source[index].Name, value) ?? string.Empty);
        }

        return style with { Captions = captions };
    }

    private void RefreshLabels()
    {
        var style = this.CaptureLabels(this._accessibility.HighContrast);
        lock (this._syncRoot)
        {
            this._labelStyle = style;
        }

        this._canvas?.Invalidate();
    }

    private void RefreshLegend()
    {
        if (!this._legendSource.HasListeners)
        {
            return;
        }

        this._legendShowsValues = ChartLegend.GetValueMode(this) == ChartLegendValueMode.Value;
        LiveGraphSeries[] series;
        double[]? values;
        IReadOnlyList<LiveGraphSeries> source;
        DateTimeOffset timestamp;
        lock (this._syncRoot)
        {
            source = this._seriesView;
            timestamp = this._samples.Count > 0 ? this._samples[^1].Timestamp : default;
            series = this._seriesSnapshot;
            values = this._legendShowsValues && this._samples.Count > 0 ? this._samples[^1].TargetValues : null;
        }

        var entries = this._legendSource.Entries;
        if (this._legendSeries != series)
        {
            this._legendSeries = series;
            entries = new ChartLegendEntry[series.Length];
            for (var index = 0; index < series.Length; index++)
            {
                var item = series[index];
                var fillOnly = item.EdgeLineStyle == LiveGraphEdgeLineStyle.None && item.HollowWidth == 0;
                // The original Win2D Dash style uses square caps.
                var pattern = item.EdgeLineStyle == LiveGraphEdgeLineStyle.Dashed ? ChartDashStyle.LiveEdge : ChartDashStyle.Solid;
                var width = item.Pen?.Thickness ?? (item.HollowWidth > 0 ? item.HollowWidth : item.EdgeLineThickness);
                entries[index] = new(
                    item.Name, CreateSwatch(item),
                    Pen: fillOnly ? null : ChartPen.ResolveLine(item.Pen, item.EdgeLineColor, width, pattern, PenLineJoin.Miter),
                    Swatch: fillOnly ? ChartLegendSwatch.Box : ChartLegendSwatch.Line,
                    Marker: this.MarkerPlacement != ChartMarkerPlacement.None ? item.Marker : null);
            }
        }

        for (var index = 0; index < entries.Length; index++)
        {
            var text = values is null ? null : this.FormatTooltipValue(values[index]);
            if (text is not null && this.LegendValueFormatter is { } formatter)
            {
                text = formatter.Apply(SamplePoint(source[index], index, values![index], timestamp), text);
            }

            entries[index] = entries[index] with { Value = text };
        }

        this._legendSource.Update(ChartLegendSwatch.Line, entries);
    }

    /// <inheritdoc />
    [WinRT.DynamicWindowsRuntimeCast(typeof(Grid))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Border))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBlock))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(StackPanel))]
    protected override void OnApplyTemplate()
    {
        this._contextMenu?.Detach();
        this._contextMenu = null;
        this._hoverTimer?.Stop();
        this._tooltipMotion?.Reset();
        this._tooltipMotion = null;
        this.ResetTooltipRows();
        this.DestroyCanvas();

        base.OnApplyTemplate();

        this._canvasHost = this.GetTemplateChild(CanvasHostPartName) as Grid;
        this._tooltipBorder = this.GetTemplateChild(TooltipPartName) as Border;
        this._tooltipTimeText = this.GetTemplateChild(TooltipTimePartName) as TextBlock;
        this._tooltipValuesPanel = this.GetTemplateChild(TooltipValuesPartName) as StackPanel;
        if (this._canvasHost is { } host)
        {
            this._contextMenu = new ChartContextMenuPresenter(this, host, this.ReadContext, this.HideInspection);
        }

        this.UpdatePresentationState();
        this.UpdateInspectionTooltip();
        this.CreateCanvas();
    }

    private void OnLoaded()
    {
        this._interaction.Refresh();
        this.RefreshPalette();
        this.UpdateEffectiveGridColor();
        this.CreateCanvas();

        if (this._canvas is not null)
        {
            this._canvas.Paused = this._isPaused;
            // A graph paused before its first load still needs an initial frame.
            this._canvas.Invalidate();
        }

        if (this._isInspectionVisible)
        {
            this._inspectionTimer.Start();
            this.UpdateInspectionTooltip();
        }
    }

    private void OnUnloaded()
    {
        this._interaction.Hover(-1, default);
        this._hoverTimer?.Stop();
        this._isPointerOver = false;
        this._inspectionTimer.Stop();
        this._tooltipMotion?.Reset();
        this.DestroyCanvas();
    }

    private void CreateCanvas()
    {
        if (this._canvas is not null || this._canvasHost is null)
        {
            return;
        }

        var canvas = new CanvasAnimatedControl
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            ClearColor = Color.FromArgb(0, 0, 0, 0),
            TargetElapsedTime = RenderInterval,
            Paused = this._isPaused || !this.IsLoaded,
        };
        canvas.Draw += this.OnCanvasDraw;
        canvas.SizeChanged += OnCanvasSizeChanged;

        this._canvasLifetime = new CanvasLifetime(canvas);
        this._canvas = canvas;
        this._canvasHost.Children.Insert(0, canvas);
    }

    private void DestroyCanvas()
    {
        if (this._canvas is not { } canvas || this._canvasLifetime is not { } lifetime)
        {
            return;
        }

        lock (this._strokeStyleLock)
        {
            this._canvas = null;
            this._canvasLifetime = null;
            this.ReleaseStrokeStyles();
        }

        canvas.Draw -= this.OnCanvasDraw;
        canvas.SizeChanged -= OnCanvasSizeChanged;
        canvas.Paused = true;
        this._canvasHost?.Children.Remove(canvas);
        lifetime.Retire(canvas);
    }

    private void ReleaseStrokeStyles()
    {
        this.ClearGeometries();
        foreach (var style in this._edgeStyles)
        {
            style?.Dispose();
        }

        this._edgeStyles = [];
        this._strokeSeries = null;
        foreach (var style in this._outlineStyles)
        {
            style?.Dispose();
        }

        this._outlineStyles = [];
    }

    private void PrepareStrokeStyles(LiveGraphSeries[] series)
    {
        if (this._strokeSeries == series)
        {
            return;
        }

        this.ReleaseStrokeStyles();
        this._edgeStyles = new CanvasStrokeStyle?[series.Length];
        this._outlineStyles = new CanvasStrokeStyle?[series.Length];
        for (var index = 0; index < series.Length; index++)
        {
            var item = series[index];
            this._outlineStyles[index] = item.Appearance?.OutlinePen?.CreateCanvasStyle();
            if (item.Pen is { } pen)
            {
                this._edgeStyles[index] = pen.CreateCanvasStyle();
            }
            else if (item.EdgeLineStyle == LiveGraphEdgeLineStyle.Dashed)
            {
                this._edgeStyles[index] = new CanvasStrokeStyle { DashStyle = CanvasDashStyle.Dash };
            }
        }

        this._strokeSeries = series;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(CanvasAnimatedControl))]
    private static void OnCanvasSizeChanged(object sender, SizeChangedEventArgs args)
    {
        // Resizing recreates the surface even when the animation loop is paused.
        ((CanvasAnimatedControl)sender).Invalidate();
    }

    private void OnActualThemeChanged(FrameworkElement sender, object args)
    {
        this.UpdateEffectiveGridColor();
        this.RefreshPalette();
    }

    private void RefreshPalette()
    {
        var highContrast = this._accessibility.HighContrast;
        var labelStyle = this.CaptureLabels(highContrast);
        var appearance = ChartPalette.GetAppearance(this);
        var palette = highContrast ? null : ChartPalette.GetAssignedColors(this);
        var theme = this.ActualTheme;
        var outline = ChartPalette.GetCanvasOutline(this, highContrast);
        var selection = ChartSelection.CanvasSelection(this, highContrast);
        var selectionPen = ChartSelection.CanvasPen(this, highContrast);
        var gridPen = highContrast ? null : ChartAxisAppearance.GetGridLinePen(this)?.ResolveBrush(palette, theme);
        var crosshairPen = highContrast ? null : ChartInspection.GetCrosshairPen(this)?.ResolveBrush(palette, theme);
        lock (this._syncRoot)
        {
            this._outline = outline;
            this._outlineThickness = ChartPalette.GetOutlineThickness(this);
            this._labelStyle = labelStyle;
            this._selection = selection;
            this._gridPen = gridPen;
            this._crosshairPen = crosshairPen;
            this._selectionPen = selectionPen;
            this._palette = palette;
            this._paletteMap = this.PaletteMap;
            this._repeatPalette = this.PaletteCycleMode == ChartPaletteCycleMode.Repeat;
            this._appearance = appearance;
            this._useSystemColors = highContrast;
            this._paletteTheme = theme;
            this._seriesSnapshot = this.ResolveSeries(this._seriesView.ToArray());
        }

        this.ResetTooltipRows();
        this.RefreshLegend();
        this._canvas?.Invalidate();
    }

    private static Brush CreateSwatch(LiveGraphSeries item)
    {
        if (item.EdgeLineStyle != LiveGraphEdgeLineStyle.None)
        {
            return item.Pen?.Brush?.CreateBrush() ?? new SolidColorBrush(item.EdgeLineColor);
        }

        if (item.HollowWidth > 0 && item.Fill is null)
        {
            return new SolidColorBrush(Color.FromArgb(255, item.FillColor.R, item.FillColor.G, item.FillColor.B));
        }

        return item.Fill?.CreateBrush()
               ?? (item.FillEndColor is { } end
                   ? ChartColorSet.CreateGradient(item.FillColor, end, horizontal: false)
                   : new SolidColorBrush(item.FillColor));
    }

    // Producer threads share this snapshot. Keep it free of XAML objects.
    private LiveGraphSeries[] ResolveSeries(LiveGraphSeries[] source)
    {
        if (this._outline.HollowWidth == 0
            && this._palette is null
            && this._appearance is null
            && Array.TrueForAll(
                source, static item => item.Appearance is null && item.Pen is null && item.Fill is null && item.Marker is null))
        {
            return source;
        }

        var resolved = new LiveGraphSeries[source.Length];
        for (var index = 0; index < source.Length; index++)
        {
            var item = source[index];
            var style = this._useSystemColors ? ChartAppearance.Empty : ChartAppearance.Resolve(this._appearance, item.Appearance);
            var palette = (this._repeatPalette ? style.Palette?.Repeating : style.Palette) ?? this._palette;
            var slot = style.PaletteIndex ?? this._paletteMap?.Resolve(item.Key, index) ?? index;
            var pen = this._useSystemColors && item.Pen is not null
                ? item.Pen with { Brush = null, Color = null }
                : item.Pen?.ResolveBrush(palette, this._paletteTheme);
            if (style.OutlinePen?.Brush is not null)
            {
                style = style with { OutlinePen = style.OutlinePen.ResolveBrush(palette, this._paletteTheme) };
            }

            var markerStyle = ChartAppearance.Resolve(
                ChartAppearance.ForMarkers(this._appearance), ChartAppearance.ForMarkers(item.Appearance, item.Marker));
            var marker = markerStyle.GetMarker(palette, this._paletteTheme, this._useSystemColors);
            var paint = this._useSystemColors ? null : (item.Fill ?? style.Fill)?.Resolve(palette, this._paletteTheme);
            var edge = pen?.Brush?.RepresentativeColor ?? pen?.Color ?? palette?.GetColor(slot, this._paletteTheme) ?? item.EdgeLineColor;
            var edgeStyle = pen is not null && item.EdgeLineStyle == LiveGraphEdgeLineStyle.None
                ? LiveGraphEdgeLineStyle.Solid
                : item.EdgeLineStyle;
            var fill = paint is null && style.FillColor is null ? palette?.GetAreaGradient(slot, this._paletteTheme) : null;
            var width = style.OutlineWidth ?? (this._outline.HollowWidth > 0 ? this._outline.HollowWidth : this._outlineThickness);
            var hollow = style.FillMode is { } mode ? mode == ChartFillMode.OutlineOnly : this._outline.HollowWidth > 0;
            var hollowWidth = !this._useSystemColors && hollow && width is > 0 and <= float.MaxValue ? (float)width : 0;
            var opacity = hollowWidth > 0 ? 1 : style.FillOpacity ?? 1;
            var start = paint?.RepresentativeColor
                        ?? style.FillColor ?? fill?.Start ?? (palette is null ? item.FillColor : ChartColorSet.Fade(edge, 0.22));
            resolved[index] = new LiveGraphSeries(item.Name, edge, ChartColorSet.Fade(start, opacity), item.EdgeLineThickness, edgeStyle)
            {
                Marker = marker,
                Pen = pen is { DashStyle: null } && edgeStyle == LiveGraphEdgeLineStyle.Dashed
                    ? pen with { DashStyle = ChartDashStyle.LiveEdge }
                    : pen,
                Appearance = style,
                HollowWidth = hollowWidth,
                Fill = paint is null || opacity == 1 ? paint : paint with { Opacity = paint.Opacity * opacity },
                FillEndColor = fill is { } gradient ? ChartColorSet.Fade(gradient.End, opacity) : null,
            };
        }

        return resolved;
    }

    private void UpdateEffectiveGridColor()
    {
        var isLight = this.ActualTheme == ElementTheme.Light;
        var gridColor = isLight ? Color.FromArgb(28, 0, 0, 0) : Color.FromArgb(28, 255, 255, 255);
        var inspectionLineColor = isLight ? Color.FromArgb(120, 0, 0, 0) : Color.FromArgb(136, 255, 255, 255);
        var inspectionPointOutlineColor = isLight ? Color.FromArgb(230, 255, 255, 255) : Color.FromArgb(230, 28, 28, 28);

        lock (this._syncRoot)
        {
            this._effectiveGridColor = gridColor;
            this._effectiveInspectionLineColor = inspectionLineColor;
            this._effectiveInspectionPointOutlineColor = inspectionPointOutlineColor;
        }
    }

    /// <inheritdoc />
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new LiveAreaGraphAutomationPeer(this);
    }

    private static void OnTooltipPresentationChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var graph = (LiveAreaGraph)sender;
        graph.UpdateInspectionTooltip();
        graph.RefreshLegend();
        graph.RefreshLabels();
    }

    private static void OnPlotPresentationChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var graph = (LiveAreaGraph)sender;
        lock (graph._syncRoot)
        {
            graph._isSparkline = graph.Presentation == LiveGraphPresentation.Sparkline;
            graph._areaFillMode = graph.AreaFillMode;
            graph._areaFillBaseline = graph.AreaFillBaseline;
            graph._markerPlacement = graph.MarkerPlacement;
        }

        if (args.Property == PresentationProperty)
        {
            graph.UpdatePresentationState();
        }
        else if (args.Property == MarkerPlacementProperty)
        {
            graph._legendSeries = null;
            graph.RefreshLegend();
            graph.UpdateInspectionTooltip();
        }

        graph._canvas?.Invalidate();
    }

    private void UpdatePresentationState()
    {
        VisualStateManager.GoToState(this, this.Presentation == LiveGraphPresentation.Sparkline ? "Sparkline" : "Standard", false);
    }

    private static void OnInterpolationChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var graph = (LiveAreaGraph)sender;
        lock (graph._syncRoot)
        {
            graph._interpolation = (LiveGraphInterpolation)args.NewValue;
            if (graph._samples.Count > 0)
            {
                var first = graph._samples[0];
                graph._samples[0] = first with
                {
                    TransitionDuration = first.TransitionDuration == TimeSpan.Zero ? TimeSpan.Zero : first.RequestedDuration,
                    SmoothControls = null,
                };
            }

            for (var index = 1; index < graph._samples.Count; index++)
            {
                var sample = graph._samples[index];
                graph._samples[index] = graph.CreateSample(
                    graph._samples[index - 1], sample.Timestamp, sample.TargetValues, sample.RequestedDuration);
            }
        }

        graph.UpdateInspectionTooltip();
        graph._canvas?.Invalidate();
    }

    private void HighlightSeries(int index)
    {
        lock (this._syncRoot)
        {
            this._highlightedSeries = index;
        }

        this._canvas?.Invalidate();
    }

    private int SeriesAt(Point point)
    {
        if (this._canvas is not { } canvas
            || point.X < 0
            || point.Y < 0
            || point.X > canvas.ActualWidth
            || point.Y > canvas.ActualHeight
            || this.ReadInspectionSnapshot(point.X, point.Y, canvas.ActualWidth, canvas.ActualHeight) is not { } snapshot)
        {
            return -1;
        }

        var inset = GetPlotInset(canvas.ActualWidth, canvas.ActualHeight, this.MarkerPlacement, snapshot.Series);
        var height = canvas.ActualHeight - 2 * inset;
        var first = this.MarkerPlacement == ChartMarkerPlacement.First
                    || this.MarkerPlacement == ChartMarkerPlacement.Endpoints && point.X < canvas.ActualWidth / 2;
        var dx = point.X - (first ? inset : canvas.ActualWidth - inset);
        if (this.MarkerPlacement != ChartMarkerPlacement.None
            && Math.Abs(dx) <= 24
            && this.ReadInspectionSnapshot(first ? 0 : canvas.ActualWidth, point.Y, canvas.ActualWidth, canvas.ActualHeight) is { } latest)
        {
            for (var i = latest.Values.Length - 1; i >= 0; i--)
            {
                var marker = latest.Series[i].Marker;
                var radius = marker is null ? Math.Min(PointOutlineRadius, inset) : (marker.Size ?? 7) / 2;
                var y = inset + height * (1 - ChartScale.Normalize(latest.Values[i], this._minimum, this._maximum));
                if (marker?.IsVisible != false && ChartMark.HitRadius(radius, marker?.Shape, dx, point.Y - y) <= 0)
                {
                    return i;
                }
            }
        }

        var closest = -1;
        var distance = double.PositiveInfinity;
        for (var index = 0; index < snapshot.Values.Length; index++)
        {
            var value = ChartScale.Normalize(snapshot.Values[index], this._minimum, this._maximum);
            var boundary = inset + height * (1 - value);
            var delta = Math.Abs(point.Y - boundary);
            var baseline = inset
                           + height * (1 - ChartScale.FillFraction(this.AreaFillMode, this.AreaFillBaseline, this._minimum, this._maximum));
            var inside = this.AreaFillMode != ChartAreaFillMode.None
                         && snapshot.Series[index].HollowWidth == 0
                         && point.Y >= Math.Min(boundary, baseline)
                         && point.Y <= Math.Max(boundary, baseline)
                         && (snapshot.Series[index].Fill?.IsVisible
                             ?? (snapshot.Series[index].FillColor.A > 0 || snapshot.Series[index].FillEndColor?.A > 0));
            if (delta < distance && (inside || delta <= 8))
            {
                closest = index;
                distance = delta;
            }
        }

        return closest;
    }

    private void OnTapped(object sender, TappedRoutedEventArgs e)
    {
        if (e.Handled || this._canvas is not { } canvas || this._contextMenu?.IsOpen == true)
        {
            return;
        }

        var position = e.GetPosition(canvas);
        if (this._interaction.CanSelect && this._interaction.Toggle(this.SeriesAt(position)))
        {
            e.Handled = true;
        }
        else if (e.PointerDeviceType == Microsoft.UI.Input.PointerDeviceType.Touch && this.CanInspect)
        {
            this.InspectTouch(position);
            e.Handled = true;
        }
    }

    private void InspectTouch(Point position)
    {
        if (this._isInspectionPinned && this._isInspectionVisible && Math.Abs(position.X - this._inspectionX) < 4)
        {
            this.HideInspection();
            return;
        }

        this.Focus(FocusState.Pointer);
        this._isInspectionPinned = true;
        this.ShowInspection(position.X, position.Y);
    }

    private void OnPointerEnteredOrMoved(object sender, PointerRoutedEventArgs e)
    {
        if (e.Pointer.PointerDeviceType == Microsoft.UI.Input.PointerDeviceType.Touch)
        {
            return;
        }

        if (this._interaction.CanHover && this._canvas is { } canvas)
        {
            var position = e.GetCurrentPoint(canvas).Position;
            this._interaction.Hover(this.SeriesAt(position), position);
        }

        if (!this.CanInspect || this._canvas is null)
        {
            return;
        }

        var point = e.GetCurrentPoint(this._canvas).Position;
        this._isPointerOver = true;
        this.PreviewInspection(point);
    }

    private void PreviewInspection(Point point)
    {
        var delay = ChartInspection.GetHoverDelay(this);
        if (this._isInspectionVisible || delay <= TimeSpan.Zero)
        {
            this.ShowInspection(point.X, point.Y);
            return;
        }

        this._pendingInspection = point;
        if (this._hoverTimer is null)
        {
            this._hoverTimer = ChartTimer.Create(
                this.DispatcherQueue, this, static (graph, timer, args) => graph.OnHoverDelayElapsed(timer, args));
            this._hoverTimer.IsRepeating = false;
        }

        if (!this._hoverTimer.IsRunning)
        {
            this._hoverTimer.Interval = delay;
            this._hoverTimer.Start();
        }
    }

    private void OnHoverDelayElapsed(DispatcherQueueTimer sender, object args)
    {
        if (this._isPointerOver && this.CanInspect)
        {
            this.ShowInspection(this._pendingInspection.X, this._pendingInspection.Y);
        }
    }

    private void OnPointerExited(object sender, PointerRoutedEventArgs e)
    {
        this._interaction.Hover(-1, default);
        this._hoverTimer?.Stop();
        this._isPointerOver = false;
        if (!this._isInspectionPinned)
        {
            this.HideInspection();
        }
    }

    private void OnGotFocus(object sender, RoutedEventArgs e)
    {
        if (this.FocusState == FocusState.Pointer || !this.CanInspect || this._canvas is null)
        {
            return;
        }

        this._isInspectionPinned = true;
        if (!this._isPointerOver)
        {
            this.ShowInspectionCore(this._canvas.ActualWidth, this._canvas.ActualHeight / 2, this.FocusState == FocusState.Keyboard);
        }
    }

    private void OnLostFocus(object sender, RoutedEventArgs e)
    {
        this._isInspectionPinned = false;
        if (!this._isPointerOver)
        {
            this.HideInspection();
        }
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Handled || !this.CanInspect || this._canvas is null)
        {
            return;
        }

        var width = this._canvas.ActualWidth;
        var height = this._canvas.ActualHeight;
        var inset = GetPlotInset(width, height, this.MarkerPlacement, this._seriesSnapshot);
        double seconds;
        lock (this._syncRoot)
        {
            seconds = this._historyDuration.TotalSeconds;
        }

        var step = Math.Max(4, (width - 2 * inset) / Math.Max(1, seconds));
        var handled = true;

        switch (ChartInspection.NavigationKey(this, e.Key))
        {
            case VirtualKey.Left:
                this._inspectionX -= step;
                break;
            case VirtualKey.Right:
                this._inspectionX += step;
                break;
            case VirtualKey.Home:
                this._inspectionX = inset;
                break;
            case VirtualKey.End:
                this._inspectionX = width - inset;
                break;
            case VirtualKey.Escape:
                this._isInspectionPinned = false;
                this.HideInspection();
                e.Handled = true;
                return;
            default:
                handled = false;
                break;
        }

        if (!handled)
        {
            return;
        }

        this._isInspectionPinned = true;
        this.ShowInspectionCore(
            Math.Clamp(this._inspectionX, inset, width - inset), Math.Clamp(this._inspectionY, 0, height), announce: true);
        e.Handled = true;
    }

    private void ShowInspection(double x, double y)
    {
        this.ShowInspectionCore(x, y, announce: false);
    }

    private void ShowInspectionCore(double x, double y, bool announce)
    {
        this._hoverTimer?.Stop();
        if (this._canvas is null)
        {
            return;
        }

        lock (this._syncRoot)
        {
            this._inspectionX = Math.Clamp(x, 0, this._canvas.ActualWidth);
            this._inspectionY = Math.Clamp(y, 0, this._canvas.ActualHeight);
            this._isInspectionVisible = true;
        }

        this._inspectionTimer.Start();
        this.UpdateInspectionTooltip(announce);
        this._canvas.Invalidate();
    }

    private void HideInspection()
    {
        this._isInspectionPinned = false;
        this._hoverTimer?.Stop();
        lock (this._syncRoot)
        {
            this._isInspectionVisible = false;
        }

        this._inspectionTimer.Stop();
        this.HideInspectionTooltip();
        this._canvas?.Invalidate();
    }

    private void HideInspectionTooltip()
    {
        this._tooltipMotion?.Reset();
        if (this._customTooltipPresenter is { } presenter)
        {
            presenter.Content = null;
            this._customTooltipContent = null;
        }

        if (this._tooltipBorder is not null)
        {
            this._tooltipBorder.Visibility = Visibility.Collapsed;
        }
    }

    private void OnInspectionTimerTick(object? sender, object e)
    {
        this.UpdateInspectionTooltip();
        this._canvas?.Invalidate();
    }

    private void UpdateInspectionTooltip(bool announce = false)
    {
        if (this._tooltipBorder is not { } tooltip
            || this._tooltipTimeText is null
            || this._tooltipValuesPanel is null
            || this._canvas is null)
        {
            return;
        }

        var width = this._canvas.ActualWidth;
        var height = this._canvas.ActualHeight;
        var snapshot = this._isInspectionVisible ? this.ReadInspectionSnapshot(this._inspectionX, this._inspectionY, width, height) : null;

        if (snapshot is null)
        {
            this.HideInspectionTooltip();
            return;
        }

        if (announce && FrameworkElementAutomationPeer.FromElement(this) is { } peer)
        {
            peer.RaiseNotificationEvent(
                AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.MostRecent,
                this.DescribeInspection(snapshot, this.AutomationFormatter ?? this.InspectionFormatter), "ChartInspection");
        }

        if (this._tooltipSeries != snapshot.Series)
        {
            this.RebuildTooltipRows(snapshot.Series);
        }

        if (this._customTooltipPresenter is { } presenter)
        {
            this._customTooltipContent ??= new ChartInspectionContent();
            var values = ReadInspectionValues(snapshot);
            var age = FormatAge(snapshot.Age);
            var rows = new ChartInspectionRow[values.Length + 1];
            rows[0] = new ChartInspectionRow(age);
            var text = new StringBuilder(age);
            for (var index = 0; index < values.Length; index++)
            {
                var line = WinUIResourceStrings.FormatDefault(
                    "LabelValueFormat", snapshot.Series[index].Name, this.FormatSample(snapshot, index));
                rows[index + 1] = new ChartInspectionRow(line, this._tooltipSwatches[index]);
                text.AppendLine().Append(line);
            }

            this._customTooltipContent.Update(text.ToString(), rows, values);
            if (presenter.Content != this._customTooltipContent)
            {
                presenter.Content = this._customTooltipContent;
            }
        }
        else
        {
            this._tooltipTimeText.Text = FormatAge(snapshot.Age);
            for (var index = 0; index < snapshot.Values.Length && index < this._tooltipValueTexts.Count; index++)
            {
                this._tooltipValueTexts[index].Text = this.FormatSample(snapshot, index);
            }
        }

        tooltip.Visibility = Visibility.Visible;
        tooltip.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var tooltipSize = tooltip.DesiredSize;
        const double margin = 8;
        const double gap = 12;
        var opensRight = snapshot.X + gap + tooltipSize.Width <= width;
        var left = opensRight ? snapshot.X + gap : snapshot.X - tooltipSize.Width - gap;
        var top = snapshot.Y - tooltipSize.Height / 2;

        this._tooltipMotion ??= new ChartInspectorMotion(
            this, position =>
            {
                Canvas.SetLeft(tooltip, position.X);
                Canvas.SetTop(tooltip, position.Y);
            });
        var limits = new Rect(
            margin, margin, Math.Max(0, width - tooltipSize.Width - 2 * margin), Math.Max(0, height - tooltipSize.Height - 2 * margin));
        this._tooltipMotion.MoveTo(new Point(left, top), limits, opensRight);
    }

    private ChartContextTarget? ReadContext(Point? position)
    {
        if (this._canvas is not { } canvas
            || this._canvasHost is not { } host
            || (position is null && !(this._isInspectionPinned && this._isInspectionVisible)))
        {
            return null;
        }

        var point = position is Point pointer
            ? host.TransformToVisual(canvas).TransformPoint(pointer)
            : new Point(this._inspectionX, this._inspectionY);
        if (this.ReadInspectionSnapshot(point.X, point.Y, canvas.ActualWidth, canvas.ActualHeight) is not { } snapshot)
        {
            return null;
        }

        var anchor = canvas.TransformToVisual(host).TransformPoint(new Point(snapshot.X, snapshot.Y));
        var description = this.DescribeInspection(snapshot, this.InspectionFormatter);
        return new ChartContextTarget(new ChartInspectionItem(anchor, description), ReadInspectionValues(snapshot));
    }

    private string DescribeInspection(InspectionSnapshot snapshot, ChartValueFormatter? formatter)
    {
        var text = new StringBuilder(FormatAge(snapshot.Age));
        for (var index = 0; index < snapshot.Values.Length; index++)
        {
            var value = this.FormatTooltipValue(snapshot.Values[index]);
            var sample = SamplePoint(snapshot.Source[index], index, snapshot.Values[index], snapshot.Timestamp);
            text.AppendLine().Append(
                WinUIResourceStrings.FormatDefault(
                    "LabelValueFormat", snapshot.Series[index].Name, formatter?.Invoke(sample, value) ?? value));
        }

        return text.ToString();
    }

    private static ChartDataPoint[] ReadInspectionValues(InspectionSnapshot snapshot)
    {
        var values = new ChartDataPoint[snapshot.Values.Length];
        for (var index = 0; index < values.Length; index++)
        {
            var series = snapshot.Source[index];
            values[index] = SamplePoint(series, index, snapshot.Values[index], snapshot.Timestamp);
        }

        return values;
    }

    private InspectionSnapshot? ReadInspectionSnapshot(double x, double y, double width, double height)
    {
        lock (this._syncRoot)
        {
            if (this._samples.Count == 0 || this._seriesSnapshot.Length == 0 || width <= 0 || height <= 0)
            {
                return null;
            }

            var graphTime = this._isPaused ? this._pausedAt : this._clock.Now;
            x = Math.Clamp(x, 0, width);
            var inset = GetPlotInset(width, height, this._markerPlacement, this._seriesSnapshot);
            var timestamp = GetInspectionTimestampCore(x - inset, width - 2 * inset, graphTime, this._historyDuration);
            return this.TryGetValuesAtTimeCore(timestamp, out var values)
                ? new InspectionSnapshot(
                    graphTime - timestamp, x, Math.Clamp(y, 0, height), this._seriesSnapshot, this._seriesView, values, timestamp)
                : null;
        }
    }

    private static string FormatAge(TimeSpan age)
    {
        return age.TotalMilliseconds < 50
            ? WinUIResourceStrings.Get("LiveGraphNow")
            : WinUIResourceStrings.FormatDefault("LiveGraphSecondsAgoFormat", age.TotalSeconds);
    }

    private void ResetTooltipRows()
    {
        this._tooltipSeries = null;
        this._tooltipValuesPanel?.Children.Clear();
        this._tooltipValueTexts.Clear();
        this._customTooltipPresenter = null;
        this._customTooltipContent = null;
        this._tooltipSwatches = [];
    }

    private void RebuildTooltipRows(LiveGraphSeries[] series)
    {
        if (this._tooltipValuesPanel is null)
        {
            return;
        }

        this.ResetTooltipRows();
        this._tooltipSeries = series;
        var template = ChartInspection.GetContentTemplate(this);
        if (this._tooltipTimeText is not null)
        {
            this._tooltipTimeText.Visibility = template is null ? Visibility.Visible : Visibility.Collapsed;
        }

        if (template is not null)
        {
            this._tooltipSwatches = series.Select(CreateSwatch).ToArray();
            this._customTooltipPresenter = new ContentPresenter { ContentTemplate = template };
            this._tooltipValuesPanel.Children.Add(this._customTooltipPresenter);
            return;
        }

        foreach (var graphSeries in series)
        {
            var row = new Grid { ColumnSpacing = 8, MinWidth = 166, };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var swatch = new Ellipse
            {
                Width = 8, Height = 8, VerticalAlignment = VerticalAlignment.Center, Fill = CreateSwatch(graphSeries),
            };
            var nameText = new TextBlock
            {
                MaxWidth = 96,
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 12,
                Opacity = 0.78,
                Text = graphSeries.Name,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            var valueText = new TextBlock
            {
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 12,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                TextAlignment = TextAlignment.Right,
            };

            Grid.SetColumn(nameText, 1);
            Grid.SetColumn(valueText, 2);
            row.Children.Add(swatch);
            row.Children.Add(nameText);
            row.Children.Add(valueText);
            this._tooltipValuesPanel.Children.Add(row);
            this._tooltipValueTexts.Add(valueText);
        }
    }

    private string FormatTooltipValue(double value)
    {
        string formatted;
        try
        {
            formatted = value.ToString(this.TooltipValueFormat, CultureInfo.CurrentCulture);
        }
        catch (FormatException)
        {
            formatted = value.ToString("G", CultureInfo.CurrentCulture);
        }

        return formatted + this.TooltipValueSuffix;
    }

    private void TrimSamplesCore(DateTimeOffset newestTimestamp)
    {
        var visibleStart = GetWindowStart(newestTimestamp, this._historyDuration);
        var retentionCutoff = GetWindowStart(visibleStart, TimeSpan.FromSeconds(2));
        while (this._samples.Count > 1 && this._samples[1].Timestamp < retentionCutoff)
        {
            this._samples.RemoveFirst();
        }
    }

    private void OnCanvasDraw(ICanvasAnimatedControl sender, CanvasAnimatedDrawEventArgs args)
    {
        var width = (float)sender.Size.Width;
        var height = (float)sender.Size.Height;

        if (width <= 0 || height <= 0)
        {
            return;
        }

        var snapshot = this.CaptureRenderSnapshot(out var rentedSamples);
        var drawingSession = args.DrawingSession;
        var inset = (float)GetPlotInset(width, height, snapshot.MarkerPlacement, snapshot.Series);
        var originalTransform = inset > 0 ? drawingSession.Transform : Matrix3x2.Identity;
        try
        {
            if (inset > 0)
            {
                drawingSession.Transform = Matrix3x2.CreateTranslation(inset, inset) * originalTransform;
                width -= 2 * inset;
                height -= 2 * inset;
            }

            this.DrawGrid(drawingSession, width, height, snapshot);
            var device = sender.Device;
            lock (this._strokeStyleLock)
            {
                if (!ReferenceEquals(sender, this._canvas))
                {
                    return;
                }

                this.DrawSeries(drawingSession, device, width, height, inset, snapshot);
            }

            this.DrawInspection(drawingSession, width, height, inset, snapshot);
        }
        finally
        {
            if (rentedSamples is not null)
            {
                ArrayPool<GraphSample>.Shared.Return(rentedSamples, clearArray: true);
            }

            if (inset > 0)
            {
                drawingSession.Transform = originalTransform;
            }
        }
    }

    private static double GetPlotInset(double width, double height, ChartMarkerPlacement placement, LiveGraphSeries[] series)
    {
        if (placement == ChartMarkerPlacement.None)
        {
            return 0;
        }

        double radius = 0;
        foreach (var item in series)
        {
            if (item.Marker?.IsVisible != false)
            {
                var extent = item.Marker is { } marker
                    ? (marker.Size ?? 7) / 2 + (marker.OutlinePen?.Thickness ?? 1.5) / 2
                    : PointOutlineRadius;
                radius = Math.Max(radius, extent + 0.75);
            }
        }

        return Math.Min(radius, Math.Min(width, height) / 4);
    }

    private RenderSnapshot CaptureRenderSnapshot(out GraphSample[]? rentedSamples)
    {
        rentedSamples = null;
        var now = this._clock.Now;

        lock (this._syncRoot)
        {
            var graphTime = this._isPaused ? this._pausedAt : now;
            var sampleCount = 0;
            GraphSample[] samples = [];

            if (this._samples.Count > 0)
            {
                var visibleStart = GetWindowStart(graphTime, this._historyDuration);
                // Retain the sample that reaches across the left edge.
                var firstSampleIndex = Math.Max(0, this._samples.Bound(visibleStart, after: false) - 1);
                var lastSampleIndex = this._samples.Bound(graphTime, after: true) - 1;
                if (lastSampleIndex >= firstSampleIndex)
                {
                    sampleCount = lastSampleIndex - firstSampleIndex + 1;
                    rentedSamples = ArrayPool<GraphSample>.Shared.Rent(sampleCount);
                    this._samples.CopyTo(firstSampleIndex, rentedSamples, sampleCount);
                    samples = rentedSamples;
                }
            }

            return new RenderSnapshot(
                graphTime, this._historyDuration, this._isSparkline ? LiveGraphGridMode.None : this._gridMode, this._gridSpacing,
                this._minimum, this._maximum, this._effectiveGridColor, this._effectiveInspectionLineColor,
                this._effectiveInspectionPointOutlineColor, this._areaFillMode, this._areaFillBaseline, this._markerPlacement,
                this._isInspectionVisible, this._inspectionX, this._outline, this._selection, this._selectionPen, this._gridPen,
                this._crosshairPen, this._highlightedSeries, this._seriesSnapshot, samples, sampleCount, this._labelStyle);
        }
    }

    private void DrawGrid(CanvasDrawingSession drawingSession, float width, float height, RenderSnapshot snapshot)
    {
        if (snapshot.GridMode == LiveGraphGridMode.None)
        {
            return;
        }

        var spacing = (float)snapshot.GridSpacing;
        var pixelsPerSecond = width / (float)snapshot.HistoryDuration.TotalSeconds;
        var elapsedSeconds = snapshot.GraphTime.ToUnixTimeMilliseconds() / 1000d;
        var phase = (float)((elapsedSeconds * pixelsPerSecond) % spacing);
        var rightmostX = width - phase;

        var pen = snapshot.GridLinePen;
        using var brush = pen?.CreateCanvasBrush(drawingSession, new Rect(0, 0, width, height), snapshot.GridColor);
        using var pattern = pen?.CreateCanvasStyle();
        var thickness = (float)(pen?.Thickness ?? 1);
        var radius = (float)(pen?.Thickness / 2 ?? 1.15);

        void DrawLine(float x1, float y1, float x2, float y2)
        {
            if (brush is null)
            {
                drawingSession.DrawLine(x1, y1, x2, y2, snapshot.GridColor, 1);
            }
            else
            {
                drawingSession.DrawLine(x1, y1, x2, y2, brush, thickness, pattern);
            }
        }

        void DrawDot(float x, float y)
        {
            if (brush is null)
            {
                drawingSession.FillCircle(x, y, radius, snapshot.GridColor);
            }
            else
            {
                drawingSession.FillCircle(x, y, radius, brush);
            }
        }

        if (snapshot.GridMode == LiveGraphGridMode.Cross)
        {
            for (var x = rightmostX; x >= 0; x -= spacing)
            {
                DrawLine(x, 0, x, height);
            }

            for (var x = rightmostX + spacing; x <= width; x += spacing)
            {
                DrawLine(x, 0, x, height);
            }

            for (var y = height; y >= 0; y -= spacing)
            {
                DrawLine(0, y, width, y);
            }

            return;
        }

        for (var y = height; y >= 0; y -= spacing)
        {
            for (var x = rightmostX; x >= 0; x -= spacing)
            {
                DrawDot(x, y);
            }

            for (var x = rightmostX + spacing; x <= width; x += spacing)
            {
                DrawDot(x, y);
            }
        }
    }

    private void DrawSeries(
        CanvasDrawingSession drawingSession,
        CanvasDevice device,
        float width,
        float height,
        float inset,
        RenderSnapshot snapshot)
    {
        if (snapshot.Series.Length == 0 || snapshot.SampleCount == 0)
        {
            this.ClearGeometries();
            return;
        }

        this.PrepareStrokeStyles(snapshot.Series);
        var bounds = new Rect(0, 0, width, height);
        var geometries = this._geometries;
        var transform = drawingSession.Transform;
        try
        {
            var shift = this.PrepareGeometries(device, width, height, snapshot);
            if (shift > 0)
            {
                drawingSession.Transform = Matrix3x2.CreateTranslation(-shift, 0) * transform;
            }

            for (var index = 0; index < geometries.Count; index++)
            {
                if (geometries[index].Fill is { } fill)
                {
                    var series = snapshot.Series[index];
                    var opacity = snapshot.Selection.Selected.Contains(index)
                        ? 1
                        : ChartLegendHighlight.OpacityFor(index, snapshot.HighlightedSeries);
                    if (series.Fill is { } paint)
                    {
                        using var brush = paint.CreateCanvasBrush(device, bounds, opacity);
                        drawingSession.FillGeometry(fill, brush);
                    }
                    else if (series.FillEndColor is { } end)
                    {
                        using var brush = new CanvasLinearGradientBrush(device, series.FillColor, end)
                        {
                            StartPoint = Vector2.Zero, EndPoint = new Vector2(0, height), Opacity = (float)opacity,
                        };
                        drawingSession.FillGeometry(fill, brush);
                    }
                    else
                    {
                        drawingSession.FillGeometry(fill, ChartColorSet.Fade(series.FillColor, opacity));
                    }

                    var pen = series.Appearance?.OutlinePen;
                    if (snapshot.Outline.Width > 0 || pen is not null)
                    {
                        var color = pen?.Color ?? (snapshot.Outline.Width > 0 ? snapshot.Outline.Color : series.EdgeLineColor);
                        var borderWidth = (float)(pen?.Thickness ?? (snapshot.Outline.Width > 0 ? snapshot.Outline.Width : 1));
                        using var border = pen?.Brush?.CreateCanvasBrush(device, bounds, opacity);
                        if (border is not null)
                        {
                            drawingSession.DrawGeometry(fill, border, borderWidth, this._outlineStyles[index]);
                        }
                        else
                        {
                            drawingSession.DrawGeometry(fill, ChartColorSet.Fade(color, opacity), borderWidth, this._outlineStyles[index]);
                        }
                    }
                }
            }

            for (var index = 0; index < geometries.Count; index++)
            {
                var series = snapshot.Series[index];
                var hollow = series.HollowWidth;
                if (series.EdgeLineStyle == LiveGraphEdgeLineStyle.None && hollow == 0 && !snapshot.Selection.Outlined.Contains(index))
                {
                    continue;
                }

                var color = series.EdgeLineStyle == LiveGraphEdgeLineStyle.None
                    ? Color.FromArgb(255, series.FillColor.R, series.FillColor.G, series.FillColor.B)
                    : series.EdgeLineColor;
                var opacity = snapshot.Selection.Selected.Contains(index)
                    ? 1
                    : ChartLegendHighlight.OpacityFor(index, snapshot.HighlightedSeries);
                var thickness = (float)(series.Pen?.Thickness ?? (hollow > 0 ? hollow : series.EdgeLineThickness));
                if (snapshot.Selection.Outlined.Contains(index))
                {
                    var selected = snapshot.SelectionPen;
                    using var halo = selected?.CreateCanvasBrush(device, bounds, snapshot.Selection.Color);
                    using var pattern = selected?.CreateCanvasStyle();
                    if (halo is null)
                    {
                        drawingSession.DrawGeometry(geometries[index].Stroke, snapshot.Selection.Color, thickness + 3);
                    }
                    else
                    {
                        ChartStrokeOutline.Draw(drawingSession, geometries[index].Stroke, thickness, halo, selected!, pattern);
                    }
                }

                var paint = series.Pen?.Brush ?? (series.EdgeLineStyle == LiveGraphEdgeLineStyle.None ? series.Fill : null);
                using var edge = paint?.CreateCanvasBrush(device, bounds, opacity);
                if (edge is not null)
                {
                    drawingSession.DrawGeometry(geometries[index].Stroke, edge, thickness, this._edgeStyles[index]);
                }
                else
                {
                    drawingSession.DrawGeometry(
                        geometries[index].Stroke, ChartColorSet.Fade(color, opacity), thickness, this._edgeStyles[index]);
                }
            }

            if (snapshot.MarkerPlacement != ChartMarkerPlacement.None)
            {
                var radius = Math.Min(PointOutlineRadius, inset);
                for (var index = 0; index < geometries.Count; index++)
                {
                    if (snapshot.MarkerPlacement is ChartMarkerPlacement.First or ChartMarkerPlacement.Endpoints)
                    {
                        DrawPointMarker(
                            drawingSession, geometries[index].StartPoint, radius, snapshot.InspectionPointOutlineColor,
                            snapshot.Series[index]);
                    }

                    if (snapshot.MarkerPlacement is ChartMarkerPlacement.Last or ChartMarkerPlacement.Endpoints)
                    {
                        DrawPointMarker(
                            drawingSession, geometries[index].EndPoint, radius, snapshot.InspectionPointOutlineColor,
                            snapshot.Series[index]);
                    }
                }
            }

            if (snapshot.LabelStyle is { } style
                && TryGetValuesAtTimeCore(
                    snapshot.Samples, snapshot.SampleCount, snapshot.Series.Length, snapshot.GraphTime, out var values))
            {
                using var labels = new ChartCanvasLabels(style, bounds);
                for (var index = 0; index < geometries.Count; index++)
                {
                    labels.Draw(
                        drawingSession, geometries[index].EndPoint, snapshot.Series[index].Name, values[index], ChartLabelPosition.Left,
                        style.Captions is { } captions && index < captions.Length ? captions[index] : null);
                }
            }
        }
        finally
        {
            drawingSession.Transform = transform;
            if (this._window is null)
            {
                this.ClearGeometries();
            }
        }
    }

    private void DrawInspection(CanvasDrawingSession drawingSession, float width, float height, float inset, RenderSnapshot snapshot)
    {
        if (!snapshot.IsInspectionVisible)
        {
            return;
        }

        var x = (float)Math.Clamp(snapshot.InspectionX - inset, 0, width);
        if (snapshot.CrosshairPen is { } pen)
        {
            using var brush = pen.CreateCanvasBrush(drawingSession, new Rect(0, 0, width, height), snapshot.InspectionLineColor);
            using var pattern = pen.CreateCanvasStyle();
            drawingSession.DrawLine(x, 0, x, height, brush, (float)(pen.Thickness ?? 1.25), pattern);
        }
        else
        {
            drawingSession.DrawLine(x, 0, x, height, snapshot.InspectionLineColor, 1.25f);
        }

        var timestamp = GetInspectionTimestampCore(x, width, snapshot.GraphTime, snapshot.HistoryDuration);
        if (!TryGetValuesAtTimeCore(snapshot.Samples, snapshot.SampleCount, snapshot.Series.Length, timestamp, out var values))
        {
            return;
        }

        for (var index = 0; index < values.Length && index < snapshot.Series.Length; index++)
        {
            var normalized = ChartScale.Normalize(values[index], snapshot.Minimum, snapshot.Maximum);
            var y = height - ((float)normalized * height);

            DrawPointMarker(
                drawingSession, new Vector2(x, y), PointOutlineRadius, snapshot.InspectionPointOutlineColor, snapshot.Series[index]);
        }
    }

    private static void DrawPointMarker(CanvasDrawingSession session, Vector2 center, float radius, Color outline, LiveGraphSeries series)
    {
        if (series.Marker is not { } marker)
        {
            session.FillCircle(center.X, center.Y, radius, outline);
            session.FillCircle(center.X, center.Y, radius * (PointFillRadius / PointOutlineRadius), series.EdgeLineColor);
            return;
        }

        if (!marker.IsVisible)
        {
            return;
        }

        var r = (float)(marker.Size ?? 7) / 2;
        var bounds = new Rect(center.X - r, center.Y - r, 2 * r, 2 * r);
        using var geometry = marker.Shape switch
        {
            ChartMarkerShape.Square => CanvasGeometry.CreateRectangle(session, bounds),
            ChartMarkerShape.Diamond => CanvasGeometry.CreatePolygon(
                session, [center - new Vector2(0, r), center + new Vector2(r, 0), center + new Vector2(0, r), center - new Vector2(r, 0)]),
            ChartMarkerShape.Triangle => CanvasGeometry.CreatePolygon(
                session, [center - new Vector2(0, r), center + new Vector2(r, r), center + new Vector2(-r, r)]),
            _ => CanvasGeometry.CreateCircle(session, center, r),
        };
        using var fill = marker.Fill?.CreateCanvasBrush(session, bounds) ?? new CanvasSolidColorBrush(session, series.EdgeLineColor);
        session.FillGeometry(geometry, fill);
        var pen = marker.OutlinePen ?? ChartPen.Default;
        using var edge = pen.CreateCanvasBrush(session, bounds, outline);
        using var style = pen.CreateCanvasStyle();
        session.DrawGeometry(geometry, edge, (float)(pen.Thickness ?? 1.5), style);
    }

    private SeriesGeometry CreateSeriesGeometry(
        CanvasDevice device, int seriesIndex, float width, float height, RenderSnapshot snapshot, bool extend)
    {
        var baseline = height
                       * (float)(1
                                 - ChartScale.FillFraction(
                                     snapshot.AreaFillMode, snapshot.AreaFillBaseline, snapshot.Minimum, snapshot.Maximum));
        using var fillBuilder = snapshot.AreaFillMode != ChartAreaFillMode.None && snapshot.Series[seriesIndex].HollowWidth == 0
            ? new CanvasPathBuilder(device)
            : null;
        using var strokeBuilder = new CanvasPathBuilder(device);

        var firstPoint = Vector2.Zero;
        var lastPoint = Vector2.Zero;
        var started = false;
        var visibleStart = GetWindowStart(snapshot.GraphTime, snapshot.HistoryDuration);

        void AddPoint(DateTimeOffset timestamp, double value)
        {
            var point = this.GetPoint(timestamp, value, visibleStart, width, height, snapshot);
            if (!started)
            {
                firstPoint = point;
                fillBuilder?.BeginFigure(new Vector2(point.X, baseline));
                fillBuilder?.AddLine(point);
                strokeBuilder.BeginFigure(point);
                started = true;
            }
            else if (lastPoint != point)
            {
                fillBuilder?.AddLine(point);
                strokeBuilder.AddLine(point);
            }

            lastPoint = point;
        }

        var firstSample = snapshot.Samples[0];
        if (firstSample.Timestamp > visibleStart)
        {
            AddPoint(visibleStart, firstSample.StartValues[seriesIndex]);
        }

        for (var sampleIndex = 0; sampleIndex < snapshot.SampleCount; sampleIndex++)
        {
            var sample = snapshot.Samples[sampleIndex];
            var segmentStart = sample.Timestamp < visibleStart ? visibleStart : sample.Timestamp;
            var segmentEnd = sampleIndex < snapshot.SampleCount - 1 ? snapshot.Samples[sampleIndex + 1].Timestamp : snapshot.GraphTime;

            if (segmentEnd > snapshot.GraphTime)
            {
                segmentEnd = snapshot.GraphTime;
            }

            if (segmentEnd < visibleStart || segmentStart > snapshot.GraphTime || segmentEnd < segmentStart)
            {
                continue;
            }

            AddPoint(segmentStart, GetRenderedValue(sample, seriesIndex, segmentStart));

            if (sample.TransitionDuration > TimeSpan.Zero)
            {
                var visibleDuration = segmentEnd - sample.Timestamp;
                var visibleTransitionEnd = visibleDuration < sample.TransitionDuration
                    ? segmentEnd
                    : sample.Timestamp + sample.TransitionDuration;

                if (visibleTransitionEnd > segmentStart)
                {
                    var segmentCount = (int)Math.Clamp(Math.Ceiling(sample.TransitionDuration.TotalMilliseconds / 50d), 2, 32);

                    for (var transitionIndex = 1; transitionIndex < segmentCount; transitionIndex++)
                    {
                        var offset = sample.TransitionDuration * (transitionIndex / (double)segmentCount);

                        if (offset > segmentStart - sample.Timestamp && offset < visibleTransitionEnd - sample.Timestamp)
                        {
                            var transitionTime = sample.Timestamp + offset;
                            AddPoint(transitionTime, GetRenderedValue(sample, seriesIndex, transitionTime));
                        }
                    }

                    AddPoint(visibleTransitionEnd, GetRenderedValue(sample, seriesIndex, visibleTransitionEnd));
                }
            }

            // Hold the most recent sampled value through the unsampled interval. For the
            // newest sample this point is always at the right edge, so even a five-second
            // cadence scrolls continuously instead of revealing a wide segment at once.
            AddPoint(segmentEnd, GetRenderedValue(sample, seriesIndex, segmentEnd));
        }

        // Extend the held value beyond the clipped canvas to cover the next scroll interval.
        var end = lastPoint;
        if (extend)
        {
            end.X += width / 8;
            fillBuilder?.AddLine(end);
            strokeBuilder.AddLine(end);
        }

        fillBuilder?.AddLine(new Vector2(end.X, baseline));
        fillBuilder?.EndFigure(CanvasFigureLoop.Closed);
        strokeBuilder.EndFigure(CanvasFigureLoop.Open);
        return new SeriesGeometry(
            fillBuilder is null ? null : CanvasGeometry.CreatePath(fillBuilder), CanvasGeometry.CreatePath(strokeBuilder), firstPoint,
            lastPoint);
    }

    private Vector2 GetPoint(
        DateTimeOffset timestamp,
        double value,
        DateTimeOffset visibleStart,
        float width,
        float height,
        RenderSnapshot snapshot)
    {
        var timeRange = (snapshot.GraphTime - visibleStart).TotalMilliseconds;
        var sampleOffset = (timestamp - visibleStart).TotalMilliseconds;
        var x = timeRange > 0 ? (float)(sampleOffset / timeRange * width) : width;

        var normalized = ChartScale.Normalize(value, snapshot.Minimum, snapshot.Maximum);
        var y = height - ((float)normalized * height);

        return new Vector2(x, y);
    }

    private bool TryGetValuesAtTimeCore(DateTimeOffset timestamp, out double[] values)
    {
        return TryGetValuesAtTimeCore(this._samples, this._samples.Count, this._seriesSnapshot.Length, timestamp, out values);
    }

    private static DateTimeOffset GetWindowStart(DateTimeOffset end, TimeSpan duration)
    {
        return new DateTimeOffset(Math.Max(0, end.UtcTicks - duration.Ticks), TimeSpan.Zero);
    }

    private static DateTimeOffset GetInspectionTimestampCore(double x, double width, DateTimeOffset graphTime, TimeSpan historyDuration)
    {
        var position = width <= 0 ? 1 : Math.Clamp(x / width, 0, 1);
        var start = GetWindowStart(graphTime, historyDuration);
        var ticks = (graphTime - start).Ticks;
        return start.AddTicks(Math.Min(ticks, (long)(ticks * position)));
    }

    private static bool TryGetValuesAtTimeCore(
        IReadOnlyList<GraphSample> samples,
        int sampleCount,
        int seriesCount,
        DateTimeOffset timestamp,
        out double[] values)
    {
        if (sampleCount == 0 || seriesCount == 0)
        {
            values = [];
            return false;
        }

        var low = 0;
        var high = sampleCount - 1;
        var sampleIndex = -1;
        while (low <= high)
        {
            var middle = low + ((high - low) / 2);
            if (samples[middle].Timestamp <= timestamp)
            {
                sampleIndex = middle;
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        var sample = sampleIndex >= 0 ? samples[sampleIndex] : samples[0];
        values = new double[seriesCount];
        for (var index = 0; index < values.Length; index++)
        {
            values[index] = GetRenderedValue(sample, index, timestamp);
        }

        return true;
    }

    private static double GetRenderedValue(GraphSample sample, int seriesIndex, DateTimeOffset graphTime)
    {
        if (sample.TransitionDuration == TimeSpan.Zero)
        {
            return sample.TargetValues[seriesIndex];
        }

        var elapsed = graphTime - sample.Timestamp;
        if (elapsed <= TimeSpan.Zero)
        {
            return sample.StartValues[seriesIndex];
        }

        if (elapsed >= sample.TransitionDuration)
        {
            return sample.TargetValues[seriesIndex];
        }

        var progress = elapsed / sample.TransitionDuration;
        var start = sample.StartValues[seriesIndex];
        var target = sample.TargetValues[seriesIndex];
        var easedProgress = progress * progress * (3 - 2 * progress);
        if (sample.SmoothControls is { } controls)
        {
            var firstWeight = 3 * progress / (1 + 2 * progress);
            start = Blend(start, controls[seriesIndex], firstWeight);
        }

        return Blend(start, target, easedProgress);
    }

    private GraphSample CreateSample(GraphSample? previous, DateTimeOffset timestamp, double[] targets, TimeSpan requestedDuration)
    {
        if (previous is null || requestedDuration == TimeSpan.Zero)
        {
            return new GraphSample(timestamp, targets, targets, requestedDuration, TimeSpan.Zero, null);
        }

        var elapsed = timestamp - previous.Timestamp;
        var smooth = this._interpolation == LiveGraphInterpolation.Smooth;
        var duration = requestedDuration;
        if (smooth && requestedDuration.Ticks <= long.MaxValue / 2)
        {
            duration *= Math.Clamp(1.5 * (elapsed / requestedDuration), 1, 2);
        }

        var starts = new double[targets.Length];
        var controls = smooth ? new double[targets.Length] : null;
        for (var index = 0; index < starts.Length; index++)
        {
            var start = GetRenderedValue(previous, index, timestamp);
            starts[index] = start;
            if (controls is not null)
            {
                controls[index] = GetFirstControl(previous, index, elapsed, duration, start, targets[index]);
            }
        }

        return new GraphSample(timestamp, starts, targets, requestedDuration, duration, controls);
    }

    private static double GetFirstControl(GraphSample previous, int index, TimeSpan elapsed, TimeSpan duration, double start, double target)
    {
        if (previous.TransitionDuration == TimeSpan.Zero || elapsed >= previous.TransitionDuration || start == target)
        {
            return start;
        }

        var first = previous.StartValues[index];
        var control = previous.SmoothControls?[index] ?? first;
        var last = previous.TargetValues[index];
        var scale = Math.Max(Math.Max(Math.Abs(first), Math.Abs(last)), Math.Abs(target));
        var progress = elapsed / previous.TransitionDuration;
        var remaining = 1 - progress;
        // One third of the previous cubic's slope, scaled to the new duration.
        var rate = ((control / scale - first / scale) * remaining + 2 * (last / scale - control / scale) * progress) * remaining;
        var next = start / scale + rate * (duration / previous.TransitionDuration);
        return Math.Clamp(next * scale, Math.Min(start, target), Math.Max(start, target));
    }

    private static double Blend(double start, double target, double amount)
    {
        return Math.Clamp((1 - amount) * start + amount * target, Math.Min(start, target), Math.Max(start, target));
    }

    // Win2D can process queued redraws even when paused, until its last Unloaded event.
    private sealed class CanvasLifetime
    {
        private int _loadCount;
        private bool _retired;

        public CanvasLifetime(CanvasAnimatedControl canvas)
        {
            canvas.Loaded += this.OnLoaded;
            canvas.Unloaded += this.OnUnloaded;
        }

        public void Retire(CanvasAnimatedControl canvas)
        {
            this._retired = true;
            this.TryRelease(canvas);
        }

        private void OnLoaded(object sender, RoutedEventArgs args)
        {
            this._loadCount++;
        }

        [WinRT.DynamicWindowsRuntimeCast(typeof(CanvasAnimatedControl))]
        private void OnUnloaded(object sender, RoutedEventArgs args)
        {
            this._loadCount--;
            this.TryRelease((CanvasAnimatedControl)sender);
        }

        private void TryRelease(CanvasAnimatedControl canvas)
        {
            if (!this._retired || this._loadCount != 0)
            {
                return;
            }

            canvas.Loaded -= this.OnLoaded;
            canvas.Unloaded -= this.OnUnloaded;
            canvas.RemoveFromVisualTree();
        }
    }

    private readonly record struct RenderSnapshot(
        DateTimeOffset GraphTime,
        TimeSpan HistoryDuration,
        LiveGraphGridMode GridMode,
        double GridSpacing,
        double Minimum,
        double Maximum,
        Color GridColor,
        Color InspectionLineColor,
        Color InspectionPointOutlineColor,
        ChartAreaFillMode AreaFillMode,
        double AreaFillBaseline,
        ChartMarkerPlacement MarkerPlacement,
        bool IsInspectionVisible,
        double InspectionX,
        (Color Color, float Width, float HollowWidth) Outline,
        (HashSet<int> Outlined, HashSet<int> Selected, Color Color) Selection,
        ChartPen? SelectionPen,
        ChartPen? GridLinePen,
        ChartPen? CrosshairPen,
        int HighlightedSeries,
        LiveGraphSeries[] Series,
        GraphSample[] Samples,
        int SampleCount,
        ChartCanvasLabelStyle? LabelStyle);

    private sealed record GraphSample(
        DateTimeOffset Timestamp,
        double[] StartValues,
        double[] TargetValues,
        TimeSpan RequestedDuration,
        TimeSpan TransitionDuration,
        double[]? SmoothControls);

    private sealed record InspectionSnapshot(
        TimeSpan Age,
        double X,
        double Y,
        LiveGraphSeries[] Series,
        IReadOnlyList<LiveGraphSeries> Source,
        double[] Values,
        DateTimeOffset Timestamp);

    private sealed partial class LiveAreaGraphAutomationPeer(LiveAreaGraph owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override string GetClassNameCore()
        {
            return nameof(LiveAreaGraph);
        }

        protected override string GetNameCore()
        {
            var name = base.GetNameCore();
            return string.IsNullOrWhiteSpace(name) ? WinUIResourceStrings.Get("LiveAreaGraphName") : name;
        }

        protected override AutomationControlType GetAutomationControlTypeCore()
        {
            return AutomationControlType.Group;
        }
    }

    private sealed partial class SeriesGeometry(CanvasGeometry? fill, CanvasGeometry stroke, Vector2 startPoint, Vector2 endPoint)
        : IDisposable
    {
        public CanvasGeometry? Fill { get; } = fill;

        public CanvasGeometry Stroke { get; } = stroke;

        public Vector2 StartPoint { get; } = startPoint;

        public Vector2 EndPoint { get; } = endPoint;

        public void Dispose()
        {
            this.Fill?.Dispose();
            this.Stroke.Dispose();
        }
    }
}
