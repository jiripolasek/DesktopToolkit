// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Compares ordered stages as bands or connected ribbons proportional to their values.</summary>
[TemplatePart(Name = "PART_Plot", Type = typeof(Canvas))]
[TemplatePart(Name = "PART_Legend", Type = typeof(Panel))]
[TemplatePart(Name = ChartInspectorPresenter.PartName, Type = typeof(Popup))]
[TemplateVisualState(Name = "LegendBelow", GroupName = "LegendStates")]
[TemplateVisualState(Name = "LegendAbove", GroupName = "LegendStates")]
[TemplateVisualState(Name = "LegendStart", GroupName = "LegendStates")]
[TemplateVisualState(Name = "LegendBeside", GroupName = "LegendStates")]
[Microsoft.UI.Xaml.Markup.ContentProperty(Name = nameof(Stages))]
public sealed partial class FunnelChart : LegendChartBase
{
    /// <summary>Identifies the <see cref="Data"/> dependency property.</summary>
    public static readonly DependencyProperty DataProperty = DependencyProperty.Register(
        nameof(Data), typeof(FunnelChartData), typeof(FunnelChart), new PropertyMetadata(null, OnChartChanged));

    /// <summary>Identifies the <see cref="Presentation"/> dependency property.</summary>
    public static readonly DependencyProperty PresentationProperty = DependencyProperty.Register(
        nameof(Presentation), typeof(FunnelChartPresentation), typeof(FunnelChart),
        new PropertyMetadata(FunnelChartPresentation.Stages, OnChartChanged));

    /// <summary>Identifies the <see cref="StageAlignment"/> dependency property.</summary>
    public static readonly DependencyProperty StageAlignmentProperty = DependencyProperty.Register(
        nameof(StageAlignment), typeof(HorizontalAlignment), typeof(FunnelChart),
        new PropertyMetadata(HorizontalAlignment.Center, OnChartChanged));

    /// <summary>Identifies the <see cref="ShowLegend"/> dependency property.</summary>
    public static readonly DependencyProperty ShowLegendProperty = DependencyProperty.Register(
        nameof(ShowLegend), typeof(bool), typeof(FunnelChart), new PropertyMetadata(true, OnChartChanged));

    /// <summary>Identifies the <see cref="StageShape"/> dependency property.</summary>
    public static readonly DependencyProperty StageShapeProperty = DependencyProperty.Register(
        nameof(StageShape), typeof(FunnelStageShape), typeof(FunnelChart), new PropertyMetadata(FunnelStageShape.Tapered, OnChartChanged));

    /// <summary>Identifies the <see cref="StageSpacing"/> dependency property.</summary>
    public static readonly DependencyProperty StageSpacingProperty = DependencyProperty.Register(
        nameof(StageSpacing), typeof(double), typeof(FunnelChart), new PropertyMetadata(6d, OnChartChanged));

    /// <summary>Identifies the <see cref="StageCornerRadius"/> dependency property.</summary>
    public static readonly DependencyProperty StageCornerRadiusProperty = DependencyProperty.Register(
        nameof(StageCornerRadius), typeof(double), typeof(FunnelChart), new PropertyMetadata(0d, OnChartChanged));

    /// <summary>Identifies the <see cref="ValueFormat"/> dependency property.</summary>
    public static readonly DependencyProperty ValueFormatProperty = DependencyProperty.Register(
        nameof(ValueFormat), typeof(string), typeof(FunnelChart), new PropertyMetadata("G6", OnChartChanged));

    private FlowChartPresenter? _presenter;
    private ChartLegendHost? _legend;

    /// <summary>Gets or sets the stage snapshot. Null clears the chart.</summary>
    public FunnelChartData? Data
    {
        get => (FunnelChartData?)this.GetValue(DataProperty);
        set => this.SetValue(DataProperty, value);
    }

    /// <summary>Gets or sets whether to display individual stages or connected ribbons.</summary>
    public FunnelChartPresentation Presentation
    {
        get => (FunnelChartPresentation)this.GetValue(PresentationProperty);
        set => this.SetValue(PresentationProperty, value);
    }

    /// <summary>Gets or sets the horizontal alignment of the bands in the Stages presentation.</summary>
    /// <remarks>Defaults to Center. Stretch is treated as Center.</remarks>
    public HorizontalAlignment StageAlignment
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(HorizontalAlignment))]
        get => (HorizontalAlignment)this.GetValue(StageAlignmentProperty);
        set => this.SetValue(StageAlignmentProperty, value);
    }

    /// <summary>Gets or sets whether to show the cohort legend in the Flow presentation.</summary>
    public bool ShowLegend
    {
        get => (bool)this.GetValue(ShowLegendProperty);
        set => this.SetValue(ShowLegendProperty, value);
    }

    /// <summary>Gets or sets the shape of separate stages. Defaults to Tapered.</summary>
    public FunnelStageShape StageShape
    {
        get => (FunnelStageShape)this.GetValue(StageShapeProperty);
        set => this.SetValue(StageShapeProperty, value);
    }

    /// <summary>Gets or sets the vertical space between separate stage bands in DIPs. Defaults to six.</summary>
    public double StageSpacing
    {
        get => (double)this.GetValue(StageSpacingProperty);
        set => this.SetValue(StageSpacingProperty, value);
    }

    /// <summary>Gets or sets the maximum corner radius in DIPs for separate stage bands. Defaults to zero.</summary>
    public double StageCornerRadius
    {
        get => (double)this.GetValue(StageCornerRadiusProperty);
        set => this.SetValue(StageCornerRadiusProperty, value);
    }

    /// <summary>Gets or sets the numeric format for stage values and inspection.</summary>
    public string? ValueFormat
    {
        get => (string?)this.GetValue(ValueFormatProperty);
        set => this.SetValue(ValueFormatProperty, value);
    }

    /// <summary>Initializes a tapered funnel chart.</summary>
    public FunnelChart()
    {
        this.DefaultStyleKey = typeof(FunnelChart);
        FlowChartPresenter.ObserveAppearance(this, this.Render);
        ChartLegend.RegisterCallbacks(this, (_, _) => this.Render());
    }

    /// <inheritdoc />
    [WinRT.DynamicWindowsRuntimeCast(typeof(Canvas))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Popup))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Panel))]
    protected override void OnApplyTemplate()
    {
        this._presenter?.Detach();
        this._presenter = null;
        this._legend = null;
        base.OnApplyTemplate();
        if (this.GetTemplateChild("PART_Plot") is Canvas plot)
        {
            this._presenter = new(
                this, plot, this.GetTemplateChild(ChartInspectorPresenter.PartName) as Popup,
                (presenter, bounds) => FunnelChartRenderer.Draw(this, presenter, bounds));
            if (this.GetTemplateChild("PART_Legend") is Panel legend)
            {
                this._legend = new ChartLegendHost(this, legend);
            }

            this.Render();
        }
    }

    private void Render()
    {
        if (this._presenter is null)
        {
            return;
        }

        var series = this.Presentation == FunnelChartPresentation.Flow && this.EffectiveData is { Stages.Count: > 0 } data
            ? data.Series
            : [];
        var showValue = ChartLegend.GetValueMode(this) == ChartLegendValueMode.Value;
        var entries = new ChartLegendEntry[series.Count];
        for (var index = 0; index < series.Count; index++)
        {
            var cohort = series[index];
            var text = showValue ? ChartInspectorPresenter.FormatValue(cohort.Values[^1], this.ValueFormat) : null;
            if (text is not null && this.LegendValueFormatter is { } formatter)
            {
                var context = new ChartContextValue(cohort.Label, cohort.Values[^1], cohort, index, cohort.Values.Count - 1);
                text = formatter.Apply(
                    new ChartDataPoint(ChartDataPointKind.FunnelCohort, context, context.CategoryIndex, cohort.Key, null), text);
            }

            entries[index] = new(
                cohort.Label, this._presenter.Fill(index, cohort.Fill, cohort.Brush, cohort.Appearance, cohort.Key), text,
                FillOpacity: ChartPalette.Resolve(this, cohort.Appearance).FillOpacity ?? 1);
        }

        ChartLegendSource.For(this).Update(ChartLegendSwatch.Box, entries, this._presenter.HighlightSeries);
        this._legend?.Update(this.ShowLegend);
        this._presenter.Render();
    }

    /// <inheritdoc />
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new FlowChartAutomationPeer(this, nameof(FunnelChart), "FunnelChartName");
    }

    private static void OnChartChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var chart = (FunnelChart)sender;
        if (args.Property == DataProperty || args.Property == PresentationProperty)
        {
            if (args.Property == DataProperty)
            {
                chart.UpdateSource((FunnelChartData?)args.OldValue);
            }
            else
            {
                ChartSelection.OnDataChanged(chart, args.OldValue, args.NewValue);
            }

            if (args.Property == PresentationProperty || !ChartInteractionGroup.HasPreview(chart))
            {
                chart._presenter?.ClearInspection();
            }
        }

        chart.Render();
    }
}
