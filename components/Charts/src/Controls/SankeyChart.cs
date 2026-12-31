// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Shows weighted flows between nodes in a directed network.</summary>
[TemplatePart(Name = "PART_Plot", Type = typeof(Canvas))]
[TemplatePart(Name = ChartInspectorPresenter.PartName, Type = typeof(Popup))]
[Microsoft.UI.Xaml.Markup.ContentProperty(Name = nameof(Nodes))]
public sealed partial class SankeyChart : ChartBase
{
    private const double DefaultLinkOpacity = 0.46;

    /// <summary>Identifies the <see cref="Data"/> dependency property.</summary>
    public static readonly DependencyProperty DataProperty = DependencyProperty.Register(
        nameof(Data), typeof(SankeyChartData), typeof(SankeyChart), new PropertyMetadata(null, OnChartChanged));

    /// <summary>Identifies the <see cref="FeedbackLinkPlacement"/> dependency property.</summary>
    public static readonly DependencyProperty FeedbackLinkPlacementProperty = DependencyProperty.Register(
        nameof(FeedbackLinkPlacement), typeof(SankeyFeedbackLinkPlacement), typeof(SankeyChart),
        new PropertyMetadata(SankeyFeedbackLinkPlacement.Auto, OnChartChanged));

    /// <summary>Identifies the <see cref="NodeWidth"/> dependency property.</summary>
    public static readonly DependencyProperty NodeWidthProperty = DependencyProperty.Register(
        nameof(NodeWidth), typeof(double), typeof(SankeyChart), new PropertyMetadata(16d, OnChartChanged));

    /// <summary>Identifies the <see cref="NodeSpacing"/> dependency property.</summary>
    public static readonly DependencyProperty NodeSpacingProperty = DependencyProperty.Register(
        nameof(NodeSpacing), typeof(double), typeof(SankeyChart), new PropertyMetadata(14d, OnChartChanged));

    /// <summary>Identifies the <see cref="LinkFillMode"/> dependency property.</summary>
    public static readonly DependencyProperty LinkFillModeProperty = DependencyProperty.Register(
        nameof(LinkFillMode), typeof(SankeyLinkFillMode), typeof(SankeyChart),
        new PropertyMetadata(SankeyLinkFillMode.Source, OnChartChanged));

    /// <summary>Identifies the <see cref="LinkOpacity"/> dependency property.</summary>
    public static readonly DependencyProperty LinkOpacityProperty = DependencyProperty.Register(
        nameof(LinkOpacity), typeof(double), typeof(SankeyChart), new PropertyMetadata(DefaultLinkOpacity, OnChartChanged));

    /// <summary>Identifies the <see cref="LinkEndpointOpacity"/> dependency property.</summary>
    public static readonly DependencyProperty LinkEndpointOpacityProperty = DependencyProperty.Register(
        nameof(LinkEndpointOpacity), typeof(double), typeof(SankeyChart), new PropertyMetadata(1d, OnChartChanged));

    /// <summary>Identifies the <see cref="LinkOpacityMode"/> dependency property.</summary>
    public static readonly DependencyProperty LinkOpacityModeProperty = DependencyProperty.Register(
        nameof(LinkOpacityMode), typeof(SankeyLinkOpacityMode), typeof(SankeyChart),
        new PropertyMetadata(SankeyLinkOpacityMode.Uniform, OnChartChanged));

    /// <summary>Identifies the <see cref="NodeLabelPlacement"/> dependency property.</summary>
    public static readonly DependencyProperty NodeLabelPlacementProperty = DependencyProperty.Register(
        nameof(NodeLabelPlacement), typeof(SankeyNodeLabelPlacement), typeof(SankeyChart),
        new PropertyMetadata(SankeyNodeLabelPlacement.OutsidePlot, OnChartChanged));

    /// <summary>Identifies the <see cref="NodeLabel"/> dependency property.</summary>
    public static readonly DependencyProperty NodeLabelProperty = DependencyProperty.Register(
        nameof(NodeLabel), typeof(ChartLabel), typeof(SankeyChart), new PropertyMetadata(null, ChartLabel.OnDataLabelChanged));

    /// <summary>Identifies the <see cref="LinkLabel"/> dependency property.</summary>
    public static readonly DependencyProperty LinkLabelProperty = DependencyProperty.Register(
        nameof(LinkLabel), typeof(ChartLabel), typeof(SankeyChart), new PropertyMetadata(null, ChartLabel.OnDataLabelChanged));

    /// <summary>Identifies the <see cref="ValueFormat"/> dependency property.</summary>
    public static readonly DependencyProperty ValueFormatProperty = DependencyProperty.Register(
        nameof(ValueFormat), typeof(string), typeof(SankeyChart), new PropertyMetadata("G6", OnChartChanged));

    private FlowChartPresenter? _presenter;

    /// <summary>Gets or sets the flow snapshot. Null uses the inline nodes.</summary>
    public SankeyChartData? Data
    {
        get => (SankeyChartData?)this.GetValue(DataProperty);
        set => this.SetValue(DataProperty, value);
    }

    /// <summary>Gets or sets where return links and self-loops appear. Defaults to Auto.</summary>
    public SankeyFeedbackLinkPlacement FeedbackLinkPlacement
    {
        get => (SankeyFeedbackLinkPlacement)this.GetValue(FeedbackLinkPlacementProperty);
        set => this.SetValue(FeedbackLinkPlacementProperty, value);
    }

    /// <summary>Gets or sets the desired node width in DIPs. Defaults to sixteen.</summary>
    public double NodeWidth
    {
        get => (double)this.GetValue(NodeWidthProperty);
        set => this.SetValue(NodeWidthProperty, value);
    }

    /// <summary>Gets or sets the desired vertical space between nodes in DIPs. Defaults to fourteen.</summary>
    public double NodeSpacing
    {
        get => (double)this.GetValue(NodeSpacingProperty);
        set => this.SetValue(NodeSpacingProperty, value);
    }

    /// <summary>Gets or sets the fill for ribbons without an explicit brush. Defaults to the source node fill.</summary>
    public SankeyLinkFillMode LinkFillMode
    {
        get => (SankeyLinkFillMode)this.GetValue(LinkFillModeProperty);
        set => this.SetValue(LinkFillModeProperty, value);
    }

    /// <summary>Gets or sets the ribbon opacity from zero to one. Defaults to 0.46.</summary>
    public double LinkOpacity
    {
        get => (double)this.GetValue(LinkOpacityProperty);
        set
        {
            if (value is not (>= 0 and <= 1))
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Link opacity must be between zero and one.");
            }

            this.SetValue(LinkOpacityProperty, value);
        }
    }

    /// <summary>Gets or sets the opacity at both ends in FadeMiddle mode. Defaults to one.</summary>
    public double LinkEndpointOpacity
    {
        get => (double)this.GetValue(LinkEndpointOpacityProperty);
        set => this.SetValue(
            LinkEndpointOpacityProperty, value is >= 0 and <= 1 ? value : throw new ArgumentOutOfRangeException(nameof(value)));
    }

    /// <summary>Gets or sets how LinkOpacity is applied along each ribbon. Defaults to uniform.</summary>
    public SankeyLinkOpacityMode LinkOpacityMode
    {
        get => (SankeyLinkOpacityMode)this.GetValue(LinkOpacityModeProperty);
        set => this.SetValue(LinkOpacityModeProperty, value);
    }

    /// <summary>Gets or sets the placement of automatic node labels. Defaults to outside the outer columns.</summary>
    public SankeyNodeLabelPlacement NodeLabelPlacement
    {
        get => (SankeyNodeLabelPlacement)this.GetValue(NodeLabelPlacementProperty);
        set => this.SetValue(NodeLabelPlacementProperty, value);
    }

    /// <summary>Gets or sets the node labels. Null uses DataLabel, then node names.</summary>
    public ChartLabel? NodeLabel
    {
        get => (ChartLabel?)this.GetValue(NodeLabelProperty);
        set => this.SetValue(NodeLabelProperty, value);
    }

    /// <summary>Gets or sets the link labels. Null uses DataLabel, then no link labels.</summary>
    public ChartLabel? LinkLabel
    {
        get => (ChartLabel?)this.GetValue(LinkLabelProperty);
        set => this.SetValue(LinkLabelProperty, value);
    }

    /// <summary>Gets or sets the numeric format for inspected flows and node totals.</summary>
    public string? ValueFormat
    {
        get => (string?)this.GetValue(ValueFormatProperty);
        set => this.SetValue(ValueFormatProperty, value);
    }

    internal double EffectiveLinkOpacity =>
        this.LinkOpacity is >= 0 and <= 1 ? this.LinkOpacity : DefaultLinkOpacity;

    /// <summary>Initializes a Sankey chart with labeled nodes.</summary>
    public SankeyChart()
    {
        this.DefaultStyleKey = typeof(SankeyChart);
        this.RegisterPropertyChangedCallback(ChartRendering.PreferenceProperty, (_, _) => this._presenter?.Render());
        FlowChartPresenter.ObserveAppearance(this, () => this._presenter?.Render());
    }

    /// <summary>Selects the unique positive link on this route. Returns false for missing or ambiguous routes.</summary>
    public bool TrySelectLink(string sourceKey, string targetKey)
    {
        return this.SelectPoint(this.EffectiveData?.FindLink(sourceKey, targetKey));
    }

    /// <summary>Selects a positive link by its unique key.</summary>
    public bool TrySelectLink(string key)
    {
        return this.SelectPoint(this.EffectiveData?.LinkPoint(key));
    }

    /// <summary>Selects a visible node by its key.</summary>
    public bool TrySelectNode(string key)
    {
        return this.SelectPoint(this.EffectiveData?.NodePoint(key));
    }

    private bool SelectPoint(ChartDataPoint? point)
    {
        if (point is null)
        {
            return false;
        }

        ChartSelection.CommitPoint(this, point);
        return true;
    }

    /// <inheritdoc />
    [WinRT.DynamicWindowsRuntimeCast(typeof(Canvas))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Popup))]
    protected override void OnApplyTemplate()
    {
        this._presenter?.Detach();
        this._presenter = null;
        base.OnApplyTemplate();
        if (this.GetTemplateChild("PART_Plot") is Canvas plot)
        {
            this._presenter = new(
                this, plot, this.GetTemplateChild(ChartInspectorPresenter.PartName) as Popup,
                (presenter, bounds) => SankeyChartRenderer.Draw(this, presenter, bounds));
            this._presenter.Render();
        }
    }

    /// <inheritdoc />
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new FlowChartAutomationPeer(this, nameof(SankeyChart), "SankeyChartName");
    }

    private static void OnChartChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var chart = (SankeyChart)sender;
        var presenter = chart._presenter;
        if (args.Property == DataProperty)
        {
            chart.UpdateSource((SankeyChartData?)args.OldValue);
            if (!ChartInteractionGroup.HasPreview(chart))
            {
                presenter?.ClearInspection();
            }
        }

        presenter?.Render();
    }
}
