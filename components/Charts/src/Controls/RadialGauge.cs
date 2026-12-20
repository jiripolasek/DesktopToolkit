// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Presentation of the measured gauge value.</summary>
public enum RadialGaugeIndicatorMode
{
    /// <summary>Use a needle and a progress arc unless bands occupy the track.</summary>
    Auto,

    /// <summary>Use only a needle.</summary>
    Needle,

    /// <summary>Use only a progress arc.</summary>
    Progress,

    /// <summary>Use both a progress arc and a needle.</summary>
    Both,
}

/// <summary>Where the gauge displays threshold bands.</summary>
public enum RadialGaugeBandPlacement
{
    /// <summary>Use a separate inner arc alongside the value arc.</summary>
    Inner,

    /// <summary>Color the track by threshold and indicate the value with the needle.</summary>
    Track,
}

/// <summary>Displays a range value on an arc with optional threshold bands.</summary>
[TemplatePart(Name = PlotPartName, Type = typeof(Canvas))]
[TemplatePart(Name = ValueLabelPartName, Type = typeof(TextBlock))]
[TemplatePart(Name = StatusLabelPartName, Type = typeof(TextBlock))]
[TemplatePart(Name = LabelsPartName, Type = typeof(FrameworkElement))]
[TemplatePart(Name = ChartInspectorPresenter.PartName, Type = typeof(Popup))]
[TemplateVisualState(Name = "SemicircleArc", GroupName = "ArcStates")]
[TemplateVisualState(Name = "CustomArc", GroupName = "ArcStates")]
[TemplateVisualState(Name = "CenteredArc", GroupName = "ArcStates")]
[TemplateVisualState(Name = "DefaultCenter", GroupName = "CenterStates")]
[TemplateVisualState(Name = "CustomCenter", GroupName = "CenterStates")]
[Microsoft.UI.Xaml.Markup.ContentProperty(Name = nameof(Thresholds))]
public sealed partial class RadialGauge : ChartRangeBase
{
    private const string PlotPartName = "PART_Plot";
    private const string ValueLabelPartName = "PART_ValueLabel";
    private const string StatusLabelPartName = "PART_StatusLabel";
    private const string LabelsPartName = "PART_Labels";
    private const string DefaultValueFormat = "0.#";
    private const double DefaultStartAngle = 180;
    private const double DefaultSweepAngle = 180;

    /// <summary>Identifies custom content for the center of the chart.</summary>
    public static readonly DependencyProperty CenterContentProperty = DependencyProperty.Register(
        nameof(CenterContent), typeof(object), typeof(RadialGauge), new PropertyMetadata(null, OnCenterChanged));

    /// <summary>Identifies the data template for custom center content.</summary>
    public static readonly DependencyProperty CenterContentTemplateProperty = DependencyProperty.Register(
        nameof(CenterContentTemplate), typeof(DataTemplate), typeof(RadialGauge), new PropertyMetadata(null, OnCenterChanged));

    /// <summary>Identifies the <see cref="BandsSource"/> dependency property.</summary>
    public static readonly DependencyProperty BandsSourceProperty = DependencyProperty.Register(
        nameof(BandsSource), typeof(RadialGaugeBand[]), typeof(RadialGauge),
        new PropertyMetadata(null, static (sender, _) => ((RadialGauge)sender).UpdateSource()));

    /// <summary>Identifies the <see cref="IndicatorBrush"/> dependency property.</summary>
    public static readonly DependencyProperty IndicatorBrushProperty = DependencyProperty.Register(
        nameof(IndicatorBrush), typeof(Brush), typeof(RadialGauge), new PropertyMetadata(null, OnAppearanceChanged));

    /// <summary>Identifies the <see cref="ArcThickness"/> dependency property.</summary>
    public static readonly DependencyProperty ArcThicknessProperty = DependencyProperty.Register(
        nameof(ArcThickness), typeof(double), typeof(RadialGauge), new PropertyMetadata(double.NaN, OnAppearanceChanged));

    /// <summary>Identifies the <see cref="TrackBrush"/> dependency property.</summary>
    public static readonly DependencyProperty TrackBrushProperty = DependencyProperty.Register(
        nameof(TrackBrush), typeof(Brush), typeof(RadialGauge), new PropertyMetadata(null, OnAppearanceChanged));

    /// <summary>Identifies the IndicatorMode dependency property.</summary>
    public static readonly DependencyProperty IndicatorModeProperty = DependencyProperty.Register(
        nameof(IndicatorMode), typeof(RadialGaugeIndicatorMode), typeof(RadialGauge),
        new PropertyMetadata(RadialGaugeIndicatorMode.Auto, OnAppearanceChanged));

    /// <summary>Identifies the BandPlacement dependency property.</summary>
    public static readonly DependencyProperty BandPlacementProperty = DependencyProperty.Register(
        nameof(BandPlacement), typeof(RadialGaugeBandPlacement), typeof(RadialGauge),
        new PropertyMetadata(RadialGaugeBandPlacement.Inner, OnAppearanceChanged));

    /// <summary>Identifies the <see cref="IndicatorColorMode"/> dependency property.</summary>
    public static readonly DependencyProperty IndicatorColorModeProperty = DependencyProperty.Register(
        nameof(IndicatorColorMode), typeof(GaugeIndicatorColorMode), typeof(RadialGauge),
        new PropertyMetadata(GaugeIndicatorColorMode.Fixed, OnAppearanceChanged));

    /// <summary>Identifies the <see cref="IsMirrored"/> dependency property.</summary>
    public static readonly DependencyProperty IsMirroredProperty = DependencyProperty.Register(
        nameof(IsMirrored), typeof(bool), typeof(RadialGauge), new PropertyMetadata(false, OnAppearanceChanged));

    /// <summary>Identifies the <see cref="IsDirectionReversed"/> dependency property.</summary>
    public static readonly DependencyProperty IsDirectionReversedProperty = DependencyProperty.Register(
        nameof(IsDirectionReversed), typeof(bool), typeof(RadialGauge), new PropertyMetadata(false, OnAppearanceChanged));

    /// <summary>Identifies the <see cref="StartAngle"/> dependency property.</summary>
    public static readonly DependencyProperty StartAngleProperty = DependencyProperty.Register(
        nameof(StartAngle), typeof(double), typeof(RadialGauge), new PropertyMetadata(DefaultStartAngle, OnArcChanged));

    /// <summary>Identifies the <see cref="SweepAngle"/> dependency property.</summary>
    public static readonly DependencyProperty SweepAngleProperty = DependencyProperty.Register(
        nameof(SweepAngle), typeof(double), typeof(RadialGauge), new PropertyMetadata(DefaultSweepAngle, OnArcChanged));

    /// <summary>Identifies the <see cref="CenterContentPosition"/> dependency property.</summary>
    public static readonly DependencyProperty CenterContentPositionProperty = DependencyProperty.Register(
        nameof(CenterContentPosition), typeof(ChartLabelPosition), typeof(RadialGauge),
        new PropertyMetadata(ChartLabelPosition.Auto, OnArcChanged));

    /// <summary>Identifies the <see cref="ValueFormat"/> dependency property.</summary>
    public static readonly DependencyProperty ValueFormatProperty = DependencyProperty.Register(
        nameof(ValueFormat), typeof(string), typeof(RadialGauge), new PropertyMetadata(DefaultValueFormat, OnFormatChanged));

    private readonly AccessibilitySettings _accessibility = new();
    private IReadOnlyList<RadialGaugeBand> _bands = [];
    private RadialGaugePresenter? _presenter;
    private TextBlock? _valueLabel;
    private LabelOverride? _valueLabelOverride;
    private TextBlock? _statusLabel;
    private LabelOverride? _statusLabelOverride;
    private string _itemStatus = "0";

    /// <summary>Gets or sets content displayed in place of the default labels.</summary>
    public object? CenterContent
    {
        get => this.GetValue(CenterContentProperty);
        set => this.SetValue(CenterContentProperty, value);
    }

    /// <summary>Gets or sets the noninteractive center presentation.</summary>
    public DataTemplate? CenterContentTemplate
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
        get => (DataTemplate?)this.GetValue(CenterContentTemplateProperty);
        set => this.SetValue(CenterContentTemplateProperty, value);
    }

    /// <summary>Gets or sets the presentation of the current value.</summary>
    public RadialGaugeIndicatorMode IndicatorMode
    {
        get => (RadialGaugeIndicatorMode)this.GetValue(IndicatorModeProperty);
        set => this.SetValue(IndicatorModeProperty, value);
    }

    /// <summary>Gets or sets threshold bands. Replace the array to update the chart.</summary>
    public RadialGaugeBand[]? BandsSource
    {
        get => (RadialGaugeBand[]?)this.GetValue(BandsSourceProperty);
        set => this.SetValue(BandsSourceProperty, value);
    }

    /// <summary>Gets or sets the requested track and indicator thickness in DIPs.</summary>
    /// <remarks>The renderer limits the thickness to the available size. NaN uses automatic sizing.</remarks>
    public double ArcThickness
    {
        get => (double)this.GetValue(ArcThicknessProperty);
        set => this.SetValue(ArcThicknessProperty, value);
    }

    /// <summary>Gets or sets the brush for the arc that indicates the current value.</summary>
    /// <remarks>Null uses the chart palette or the template's accent brush.</remarks>
    public Brush? IndicatorBrush
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(IndicatorBrushProperty);
        set => this.SetValue(IndicatorBrushProperty, value);
    }

    /// <summary>Gets or sets the brush for the unfilled track.</summary>
    public Brush? TrackBrush
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(TrackBrushProperty);
        set => this.SetValue(TrackBrushProperty, value);
    }

    /// <summary>Gets or sets the band placement. The default is Inner.</summary>
    public RadialGaugeBandPlacement BandPlacement
    {
        get => (RadialGaugeBandPlacement)this.GetValue(BandPlacementProperty);
        set => this.SetValue(BandPlacementProperty, value);
    }

    /// <summary>Gets or sets the indicator color source. Defaults to Fixed.</summary>
    public GaugeIndicatorColorMode IndicatorColorMode
    {
        get => (GaugeIndicatorColorMode)this.GetValue(IndicatorColorModeProperty);
        set => this.SetValue(IndicatorColorModeProperty, value);
    }

    /// <summary>Gets or sets whether to reflect the arc horizontally after applying its angles.</summary>
    public bool IsMirrored
    {
        get => (bool)this.GetValue(IsMirroredProperty);
        set => this.SetValue(IsMirroredProperty, value);
    }

    /// <summary>Gets or sets whether values increase from the end of the configured arc toward its start.</summary>
    public bool IsDirectionReversed
    {
        get => (bool)this.GetValue(IsDirectionReversedProperty);
        set => this.SetValue(IsDirectionReversedProperty, value);
    }

    /// <summary>Gets or sets the arc's start in degrees clockwise from the right, before mirroring. Defaults to 180.</summary>
    public double StartAngle
    {
        get => (double)this.GetValue(StartAngleProperty);
        set
        {
            if (!double.IsFinite(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), "The start angle must be finite.");
            }

            this.SetValue(StartAngleProperty, value);
        }
    }

    /// <summary>Gets or sets the arc span in degrees, greater than zero and at most 360. Defaults to 180.</summary>
    public double SweepAngle
    {
        get => (double)this.GetValue(SweepAngleProperty);
        set
        {
            if (value is not (> 0 and <= 360))
            {
                throw new ArgumentOutOfRangeException(nameof(value), "The sweep angle must be greater than zero and at most 360.");
            }

            this.SetValue(SweepAngleProperty, value);
        }
    }

    /// <summary>Gets or sets the position of center content. Explicit DataLabel placement overrides it for default content.</summary>
    public ChartLabelPosition CenterContentPosition
    {
        get => (ChartLabelPosition)this.GetValue(CenterContentPositionProperty);
        set => this.SetValue(CenterContentPositionProperty, value);
    }

    /// <summary>Gets or sets the numeric format of the displayed and accessible value label.</summary>
    public string? ValueFormat
    {
        get => (string?)this.GetValue(ValueFormatProperty);
        set => this.SetValue(ValueFormatProperty, value);
    }

    /// <summary>Gets the configured threshold bands in ascending order.</summary>
    public IReadOnlyList<RadialGaugeBand> Bands => this._bands;

    internal double EffectiveStartAngle => double.IsFinite(this.StartAngle) ? ((this.StartAngle % 360) + 360) % 360 : DefaultStartAngle;

    internal double EffectiveSweepAngle => this.SweepAngle is > 0 and <= 360 ? this.SweepAngle : DefaultSweepAngle;

    internal bool UsesSemicircleLayout => this.EffectiveStartAngle == DefaultStartAngle && this.EffectiveSweepAngle == DefaultSweepAngle;

    internal ChartLabelPosition LabelPosition =>
        this.CenterContent is null
        && this.CenterContentTemplate is null
        && this.DataLabel is { Visible: true, Position: not ChartLabelPosition.Auto } labels ? labels.Position :
        this.CenterContentPosition == ChartLabelPosition.None ? ChartLabelPosition.Auto : this.CenterContentPosition;

    internal bool CenterLabels => this.LabelPosition != ChartLabelPosition.Auto;

    /// <summary>Initializes a read-only gauge with the standard RangeBase range.</summary>
    public RadialGauge()
    {
        this.DefaultStyleKey = typeof(RadialGauge);
        WinUIResourceStrings.ObserveChanges(this, this.UpdateLabels);
        var colors = new UISettings();
        var dispatcher = this.DispatcherQueue;

        void OnColorsChanged(UISettings sender, object args)
        {
            dispatcher.TryEnqueue(this.RefreshLabelContrast);
        }

        ElementLifetime.Observe(
            this, () => colors.ColorValuesChanged += OnColorsChanged, () => colors.ColorValuesChanged -= OnColorsChanged,
            this.RefreshLabelContrast);
        this.ActualThemeChanged += (_, _) => this._presenter?.Render();
        ChartPalette.RegisterCallbacks(
            this, (_, _) => this._presenter?.Render(), (_, _) =>
            {
                this.UpdateLabels();
                this.UpdateArcState();
                this._presenter?.Render();
            });
        this.RegisterPropertyChangedCallback(FontSizeProperty, (_, _) => this.UpdateLabels());
        this.RegisterPropertyChangedCallback(ForegroundProperty, (_, _) => this._presenter?.Render());
    }

    private static void OnCenterChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var gauge = (RadialGauge)sender;
        gauge.UpdateCenter();
        gauge.UpdateArcState();
        gauge._presenter?.Render();
    }

    private void UpdateCenter()
    {
        VisualStateManager.GoToState(
            this, this.CenterContent is null && this.CenterContentTemplate is null ? "DefaultCenter" : "CustomCenter", false);
    }

    private void RefreshLabelContrast()
    {
        if (this.IsLoaded && this.DataLabel?.TextColor is not null)
        {
            this.UpdateLabels();
        }
    }

    /// <summary>
    /// Replaces the non-overlapping threshold bands on the UI thread.
    /// Pass no arguments to remove them. Bands are clipped to the gauge range.
    /// </summary>
    public void SetBands(params RadialGaugeBand[] bands)
    {
        ArgumentNullException.ThrowIfNull(bands);
        if (!this.DispatcherQueue.HasThreadAccess)
        {
            throw new InvalidOperationException("SetBands must be called from the UI thread.");
        }

        this.BandsSource = (RadialGaugeBand[])bands.Clone();
    }

    private void ApplyBands(RadialGaugeBand[] bands, InlineChange change = InlineChange.Structure)
    {
        var snapshot = (RadialGaugeBand[])bands.Clone();
        if (Array.Exists(snapshot, band => band is null))
        {
            throw new ArgumentException("Bands cannot be null.", nameof(bands));
        }

        Array.Sort(snapshot, static (left, right) => left.Minimum.CompareTo(right.Minimum));
        for (var index = 1; index < snapshot.Length; index++)
        {
            if (snapshot[index].Minimum < snapshot[index - 1].Maximum)
            {
                throw new ArgumentException("Threshold bands cannot overlap.", nameof(bands));
            }
        }

        ChartDataPoint.ValidateKeys(snapshot, static item => item.Key, nameof(bands));
        var previous = this._bands;
        this._bands = Array.AsReadOnly(snapshot);
        if (change != InlineChange.Appearance)
        {
            ChartSelection.OnDataChanged(this, previous, this._bands);
        }

        this._presenter?.Render();
        this.UpdateLabels();
    }

    /// <inheritdoc />
    [WinRT.DynamicWindowsRuntimeCast(typeof(Canvas))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Popup))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBlock))]
    protected override void OnApplyTemplate()
    {
        this.ClearValueLabelOverride();
        this._valueLabel = null;
        this._statusLabelOverride?.Stop();
        this._statusLabelOverride = null;
        this._statusLabel = null;
        this._presenter?.Detach();
        this._presenter = null;
        base.OnApplyTemplate();
        this.UpdateCenter();
        this.UpdateArcState();

        if (this.GetTemplateChild(PlotPartName) is Canvas plot)
        {
            this._presenter = new RadialGaugePresenter(
                this, plot, this.GetTemplateChild(ChartInspectorPresenter.PartName) as Popup,
                this.GetTemplateChild(LabelsPartName) as FrameworkElement, this._accessibility);
            this._presenter.Render();
        }

        this._valueLabel = this.GetTemplateChild(ValueLabelPartName) as TextBlock;
        this._statusLabel = this.GetTemplateChild(StatusLabelPartName) as TextBlock;
        this.UpdateLabels();
    }

    /// <inheritdoc />
    protected override void OnValueChanged(double oldValue, double newValue)
    {
        base.OnValueChanged(oldValue, newValue);
        this._presenter?.UpdateValue();
        this.UpdateLabels();
        this.NotifyAutomation(RangeValuePatternIdentifiers.ValueProperty, oldValue, newValue);
    }

    /// <inheritdoc />
    protected override void OnMinimumChanged(double oldMinimum, double newMinimum)
    {
        base.OnMinimumChanged(oldMinimum, newMinimum);
        this._presenter?.Render();
        this.UpdateLabels();
        this.NotifyAutomation(RangeValuePatternIdentifiers.MinimumProperty, oldMinimum, newMinimum);
    }

    /// <inheritdoc />
    protected override void OnMaximumChanged(double oldMaximum, double newMaximum)
    {
        base.OnMaximumChanged(oldMaximum, newMaximum);
        this._presenter?.Render();
        this.UpdateLabels();
        this.NotifyAutomation(RangeValuePatternIdentifiers.MaximumProperty, oldMaximum, newMaximum);
    }

    /// <inheritdoc />
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new RadialGaugeAutomationPeer(this);
    }

    internal string FormatValue(double value)
    {
        return ChartInspectorPresenter.FormatValue(value, this.ValueFormat ?? DefaultValueFormat, DefaultValueFormat);
    }

    internal RadialGaugeBand? GetActiveBand()
    {
        var value = this.Value;
        var minimum = this.Minimum;
        var maximum = this.Maximum;
        return maximum > minimum
            ? this._bands.FirstOrDefault(item =>
                item.Minimum < maximum
                && item.Maximum > minimum
                && value >= item.Minimum
                && (value < item.Maximum || (value == maximum && value == item.Maximum)))
            : null;
    }

    internal bool IsBandVisible(RadialGaugeBand band)
    {
        return band.Minimum < this.Maximum && band.Maximum > this.Minimum;
    }

    internal string? DescribeIndicatorOrBand(int index)
    {
        if (index == 0)
        {
            var value = this.FormatValue(this.Value);
            var status = this.GetActiveBand()?.Label;
            return string.IsNullOrWhiteSpace(status)
                ? WinUIResourceStrings.FormatDefault("GaugeValueFormat", value)
                : WinUIResourceStrings.FormatDefault("GaugeValueWithStatusFormat", value, status);
        }

        if (this.Bands.ElementAtOrDefault(index - 1) is not { } band)
        {
            return null;
        }

        var label = string.IsNullOrWhiteSpace(band.Label) ? WinUIResourceStrings.Get("ThresholdLabel") : band.Label;
        var visible = this.IsBandVisible(band);
        return WinUIResourceStrings.FormatDefault(
            "GaugeThresholdFormat", label, this.FormatValue(visible ? Math.Max(this.Minimum, band.Minimum) : band.Minimum),
            this.FormatValue(visible ? Math.Min(this.Maximum, band.Maximum) : band.Maximum));
    }

    internal ChartDataPoint ValuePoint()
    {
        return new(
            ChartDataPointKind.GaugeValue, new ChartContextValue(WinUIResourceStrings.Get("ValueLabel"), this.Value), null, null, null);
    }

    private void UpdateLabels()
    {
        var formatted = this.FormatValue(this.Value);
        var status = this.GetActiveBand()?.Label;
        var labels = this.DataLabel;
        if (this._valueLabel is not null)
        {
            var text = labels is null ? formatted :
                labels.Visible ? labels.Format(
                    status, this.Value, this.ValueFormat ?? DefaultValueFormat, labels.Formatter is null ? null : this.ValuePoint()) : null;
            this._valueLabel.Text = text ?? string.Empty;
            if (labels is null)
            {
                this.ClearValueLabelOverride();
            }
            else
            {
                this.ApplyValueLabelOverride(
                    this._valueLabel, labels.Size(this), string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible,
                    this._accessibility.HighContrast ? null : labels.TextColor);
            }
        }

        if (this._statusLabel is not null)
        {
            this._statusLabel.Text = status ?? string.Empty;
            if (labels is null && !string.IsNullOrWhiteSpace(status))
            {
                this._statusLabelOverride?.Stop();
                this._statusLabelOverride = null;
            }
            else
            {
                this._statusLabelOverride ??= new LabelOverride(this._statusLabel, Visibility.Collapsed);
            }
        }

        var previous = this._itemStatus;
        this._itemStatus = string.IsNullOrWhiteSpace(status)
            ? formatted
            : WinUIResourceStrings.FormatDefault("ListPairFormat", formatted, status);
        this._itemStatus = this.AutomationFormatter?.Invoke(this.ValuePoint(), this._itemStatus) ?? this._itemStatus;
        if (previous != this._itemStatus && string.IsNullOrEmpty(AutomationProperties.GetItemStatus(this)))
        {
            this.NotifyAutomation(AutomationElementIdentifiers.ItemStatusProperty, previous, this._itemStatus);
        }

        this._presenter?.RefreshInspection();
    }

    private void ClearValueLabelOverride()
    {
        this._valueLabelOverride?.Stop();
        this._valueLabelOverride = null;
    }

    private void ApplyValueLabelOverride(TextBlock label, double size, Visibility visibility, Color? color)
    {
        if (this._valueLabelOverride is { } current
            && current.TextColor == color
            && label.FontSize == size
            && label.Visibility == visibility)
        {
            return;
        }

        // A zero-duration storyboard overrides the template without replacing its bindings or theme resources.
        this.ClearValueLabelOverride();
        this._valueLabelOverride = new LabelOverride(label, visibility, size, color);
    }

    private static void OnAppearanceChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((RadialGauge)sender)._presenter?.Render();
    }

    private static void OnArcChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var gauge = (RadialGauge)sender;
        gauge.UpdateArcState();
        gauge._presenter?.Render();
    }

    private void UpdateArcState()
    {
        VisualStateManager.GoToState(
            this, this.CenterLabels ? "CenteredArc" : this.UsesSemicircleLayout ? "SemicircleArc" : "CustomArc", false);
    }

    private static void OnFormatChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((RadialGauge)sender).UpdateLabels();
    }

    // WinUI can replace a held animation value when a template binding updates.
    private sealed class LabelOverride
    {
        private readonly TextBlock _label;
        private readonly Storyboard _storyboard = new();
        private readonly Visibility _visibility;
        private readonly double? _size;
        private readonly SolidColorBrush? _foreground;
        private readonly long _visibilityToken;
        private readonly long? _fontToken;
        private readonly long? _foregroundToken;
        private bool _applying;

        internal Color? TextColor => this._foreground?.Color;

        internal LabelOverride(TextBlock label, Visibility visibility, double? size = null, Color? color = null)
        {
            this._label = label;
            this._visibility = visibility;
            this._size = size;
            if (size is double fontSize)
            {
                var font = new DoubleAnimation { To = fontSize, Duration = TimeSpan.Zero, EnableDependentAnimation = true };
                Storyboard.SetTarget(font, label);
                Storyboard.SetTargetProperty(font, nameof(TextBlock.FontSize));
                this._storyboard.Children.Add(font);
            }

            void Override(string property, object value)
            {
                var animation = new ObjectAnimationUsingKeyFrames { Duration = TimeSpan.Zero, EnableDependentAnimation = true };
                animation.KeyFrames.Add(new DiscreteObjectKeyFrame { KeyTime = TimeSpan.Zero, Value = value });
                Storyboard.SetTarget(animation, label);
                Storyboard.SetTargetProperty(animation, property);
                this._storyboard.Children.Add(animation);
            }

            Override(nameof(Visibility), visibility);
            if (color is { } textColor)
            {
                this._foreground = new SolidColorBrush(textColor);
                Override(nameof(TextBlock.Foreground), this._foreground);
            }

            this.Apply();

            var weak = new WeakReference<LabelOverride>(this);

            void Restore(DependencyObject sender, DependencyProperty property)
            {
                if (weak.TryGetTarget(out var current) && !current._applying && !current.IsApplied())
                {
                    current.Apply();
                }
            }

            this._visibilityToken = label.RegisterPropertyChangedCallback(VisibilityProperty, Restore);
            if (size.HasValue)
            {
                this._fontToken = label.RegisterPropertyChangedCallback(TextBlock.FontSizeProperty, Restore);
            }

            if (color.HasValue)
            {
                this._foregroundToken = label.RegisterPropertyChangedCallback(TextBlock.ForegroundProperty, Restore);
            }
        }

        private bool IsApplied()
        {
            return this._label.Visibility == this._visibility
                   && (!this._size.HasValue || this._label.FontSize == this._size)
                   && (this._foreground is null || this._label.Foreground == this._foreground);
        }

        private void Apply()
        {
            this._applying = true;
            try
            {
                this._storyboard.Begin();
                this._storyboard.SeekAlignedToLastTick(TimeSpan.Zero);
            }
            finally
            {
                this._applying = false;
            }
        }

        internal void Stop()
        {
            this._label.UnregisterPropertyChangedCallback(VisibilityProperty, this._visibilityToken);
            if (this._fontToken is long token)
            {
                this._label.UnregisterPropertyChangedCallback(TextBlock.FontSizeProperty, token);
            }

            if (this._foregroundToken is long foregroundToken)
            {
                this._label.UnregisterPropertyChangedCallback(TextBlock.ForegroundProperty, foregroundToken);
            }

            this._storyboard.Stop();
        }
    }

    private sealed partial class RadialGaugeAutomationPeer(RadialGauge owner) : FrameworkElementAutomationPeer(owner), IRangeValueProvider
    {
        bool IRangeValueProvider.IsReadOnly => true;

        double IRangeValueProvider.LargeChange => owner.LargeChange;

        double IRangeValueProvider.Maximum => owner.Maximum;

        double IRangeValueProvider.Minimum => owner.Minimum;

        double IRangeValueProvider.SmallChange => owner.SmallChange;

        double IRangeValueProvider.Value => owner.Value;

        void IRangeValueProvider.SetValue(double value)
        {
            throw new InvalidOperationException("RadialGauge is a read-only value indicator.");
        }

        protected override string GetClassNameCore()
        {
            return nameof(RadialGauge);
        }

        protected override AutomationControlType GetAutomationControlTypeCore()
        {
            return AutomationControlType.ProgressBar;
        }

        protected override object? GetPatternCore(PatternInterface patternInterface)
        {
            return patternInterface == PatternInterface.RangeValue ? this : base.GetPatternCore(patternInterface);
        }

        protected override string GetNameCore()
        {
            var name = base.GetNameCore();
            return string.IsNullOrWhiteSpace(name) ? WinUIResourceStrings.Get("RadialGaugeName") : name;
        }

        protected override string GetItemStatusCore()
        {
            var status = base.GetItemStatusCore();
            return string.IsNullOrWhiteSpace(status) ? owner._itemStatus : status;
        }
    }
}
