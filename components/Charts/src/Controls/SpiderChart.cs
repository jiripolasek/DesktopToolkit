// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Compares several numeric dimensions on radial spokes.</summary>
[TemplatePart(Name = "PART_Plot", Type = typeof(Canvas))]
[TemplatePart(Name = "PART_Legend", Type = typeof(Panel))]
[TemplatePart(Name = ChartInspectorPresenter.PartName, Type = typeof(Popup))]
[TemplatePart(Name = "PART_Details", Type = typeof(TextBlock))]
[TemplateVisualState(Name = "LegendBelow", GroupName = "LegendStates")]
[TemplateVisualState(Name = "LegendAbove", GroupName = "LegendStates")]
[TemplateVisualState(Name = "LegendStart", GroupName = "LegendStates")]
[TemplateVisualState(Name = "LegendBeside", GroupName = "LegendStates")]
[Microsoft.UI.Xaml.Markup.ContentProperty(Name = nameof(Series))]
public sealed partial class SpiderChart : LegendChartBase
{
    /// <summary>Identifies the <see cref="Data"/> dependency property.</summary>
    public static readonly DependencyProperty DataProperty = DependencyProperty.Register(
        nameof(Data), typeof(SpiderChartData), typeof(SpiderChart), new PropertyMetadata(null, OnChartChanged));

    /// <summary>Identifies the <see cref="RingCount"/> dependency property.</summary>
    public static readonly DependencyProperty RingCountProperty = DependencyProperty.Register(
        nameof(RingCount), typeof(int), typeof(SpiderChart), new PropertyMetadata(4, OnChartChanged));

    /// <summary>Identifies the <see cref="ShowLegend"/> dependency property.</summary>
    public static readonly DependencyProperty ShowLegendProperty = DependencyProperty.Register(
        nameof(ShowLegend), typeof(bool), typeof(SpiderChart), new PropertyMetadata(true, OnChartChanged));

    /// <summary>Identifies the <see cref="AxisOptions"/> dependency property.</summary>
    public static readonly DependencyProperty AxisOptionsProperty = DependencyProperty.Register(
        nameof(AxisOptions), typeof(ChartAxisOptions), typeof(SpiderChart), new PropertyMetadata(null, OnChartChanged));

    private SpiderChartPresenter? _presenter;

    /// <summary>Gets or sets the axis and series snapshot. Null clears the chart.</summary>
    public SpiderChartData? Data
    {
        get => (SpiderChartData?)this.GetValue(DataProperty);
        set => this.SetValue(DataProperty, value);
    }

    /// <summary>Gets or sets the number of grid rings, from 1 through 12.</summary>
    public int RingCount
    {
        get => (int)this.GetValue(RingCountProperty);
        set => this.SetValue(RingCountProperty, value);
    }

    /// <summary>Gets or sets whether to show the series legend.</summary>
    public bool ShowLegend
    {
        get => (bool)this.GetValue(ShowLegendProperty);
        set => this.SetValue(ShowLegendProperty, value);
    }

    /// <summary>Identifies the <see cref="AxisDefinition"/> dependency property.</summary>
    public static readonly DependencyProperty AxisDefinitionProperty = DependencyProperty.Register(
        nameof(AxisDefinition), typeof(ChartAxis), typeof(SpiderChart), ChartAxis.Metadata(OnAxisDefinitionChanged));

    /// <summary>Bindable axis settings. When set, these take precedence over <see cref="AxisOptions"/>.</summary>
    public ChartAxis? AxisDefinition
    {
        get => (ChartAxis?)this.GetValue(AxisDefinitionProperty);
        set => this.SetValue(AxisDefinitionProperty, value);
    }

    internal ChartAxisOptions? EffectiveAxisOptions => this.AxisDefinition?.Snapshot ?? this.AxisOptions;

    /// <summary>Gets or sets presentation options for the spokes, grid rings, and axis labels.</summary>
    public ChartAxisOptions? AxisOptions
    {
        get => (ChartAxisOptions?)this.GetValue(AxisOptionsProperty);
        set => this.SetValue(AxisOptionsProperty, value);
    }

    /// <summary>Initializes a spider chart with optional filled polygons and a legend.</summary>
    public SpiderChart()
    {
        this.DefaultStyleKey = typeof(SpiderChart);
        WinUIResourceStrings.ObserveChanges(this, () => this._presenter?.Render());
        ChartAxisAppearance.RegisterCallbacks(this, (_, _) => this._presenter?.Render());
        ChartLegend.RegisterCallbacks(this, (_, _) => this._presenter?.Render());
        ChartPalette.RegisterCallbacks(this, (_, _) => this._presenter?.Render());
        this.ActualThemeChanged += (_, _) => this._presenter?.Render();
        this.RegisterPropertyChangedCallback(ForegroundProperty, (_, _) => this._presenter?.Render());
        this.RegisterPropertyChangedCallback(BorderBrushProperty, (_, _) => this._presenter?.Render());
        this.RegisterPropertyChangedCallback(FontSizeProperty, (_, _) => this._presenter?.Render());
        this.RegisterPropertyChangedCallback(FontFamilyProperty, (_, _) => this._presenter?.Render());
    }

    /// <inheritdoc />
    [WinRT.DynamicWindowsRuntimeCast(typeof(Canvas))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Panel))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Popup))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBlock))]
    protected override void OnApplyTemplate()
    {
        this._presenter?.Detach();
        this._presenter = null;
        base.OnApplyTemplate();
        if (this.GetTemplateChild("PART_Plot") is Canvas plot)
        {
            this._presenter = new SpiderChartPresenter(
                this, plot, this.GetTemplateChild("PART_Legend") as Panel, this.GetTemplateChild(ChartInspectorPresenter.PartName) as Popup,
                this.GetTemplateChild("PART_Details") as TextBlock);
            this._presenter.Render();
        }
    }

    /// <inheritdoc />
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new SpiderAutomationPeer(this);
    }

    private static void OnAxisDefinitionChanged(Control owner, DependencyProperty property)
    {
        var chart = (SpiderChart)owner;
        chart._presenter?.ClearInspection();
        chart._presenter?.Render();
    }

    private static void OnChartChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var chart = (SpiderChart)sender;
        var presenter = chart._presenter;
        if (args.Property == DataProperty)
        {
            chart.UpdateSource((SpiderChartData?)args.OldValue);
            if (chart.EffectiveData is null || !ChartInteractionGroup.HasPreview(chart))
            {
                presenter?.ClearInspection();
            }
        }

        presenter?.Render();
    }

    private sealed partial class SpiderAutomationPeer(SpiderChart owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override string GetClassNameCore()
        {
            return nameof(SpiderChart);
        }

        protected override AutomationControlType GetAutomationControlTypeCore()
        {
            return AutomationControlType.Group;
        }

        protected override string GetNameCore()
        {
            var name = base.GetNameCore();
            return string.IsNullOrWhiteSpace(name) ? WinUIResourceStrings.Get("SpiderChartName") : name;
        }
    }
}
