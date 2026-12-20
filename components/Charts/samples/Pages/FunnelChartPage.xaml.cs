// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Charts;
using JPSoftworks.DesktopToolkit.Controls.Demo.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Pages;

public sealed partial class FunnelChartPage : Page
{
    public FunnelChartData Conversion { get; } = new(
        new("Site visits", 24000), new("Trial starts", 7200), new("Accounts created", 3900), new("Activated trials", 1260),
        new("Paid", 720));

    public ChartColorSet SupportColors { get; } = ChartPalette.Papaya;

    public FunnelChartData SupportRequests { get; } = FunnelChartData.FromSeries(
        ["Logged", "Triaged", "Assigned", "Resolved", "Closed"], new("Web", [840, 680, 545, 489, 414]),
        new("Email", [450, 390, 310, 256, 212]), new("Chat", [330, 292, 235, 175, 148]));

    public FunnelChartPage()
    {
        this.InitializeComponent();
        this.InlineExample.UseEmbeddedSource(typeof(Examples.InlineFunnelChartExample));
        this.Diagram.SelectionChanged += (_, _) =>
        {
            var index = this.Diagram.SelectedIndex;
            this.StageDetails.Text = index < 0 ? string.Empty : this.DescribeStage(index);
        };
        this.Diagram.ContextMenuProvider = ChartDetailsMenuProvider.Instance;
        this.CohortFlow.ContextMenuProvider = ChartDetailsMenuProvider.Instance;
        this.FlowExample.Xaml = """
                                <StackPanel Spacing="8">
                                    <charts:FunnelChart x:Name="Diagram" SelectionMode="Single" Height="318" Data="{x:Bind Conversion}" ValueFormat="N0"
                                        StageAlignment="Left" StageShape="Tapered" StageSpacing="6" StageCornerRadius="6"
                                        AutomationProperties.Name="Trial to paid subscription conversion stages">
                                        <charts:FunnelChart.DataLabel>
                                            <charts:ChartLabel Mode="LabelAndValue" />
                                        </charts:FunnelChart.DataLabel>
                                    </charts:FunnelChart>
                                    <TextBlock x:Name="StageDetails" TextWrapping="Wrap" />
                                </StackPanel>
                                """;
        this.FlowExample.CSharp = """
                                  public FunnelChartData Conversion { get; } = new(
                                      new("Site visits", 24000),
                                      new("Trial starts", 7200),
                                      new("Accounts created", 3900),
                                      new("Activated trials", 1260),
                                      new("Paid", 720));

                                  private string DescribeStage(int index)
                                  {
                                      var stage = this.Conversion.Stages[index];
                                      var previous = this.Conversion.Stages[Math.Max(0, index - 1)];
                                      var name = index == this.Conversion.Stages.Count - 1 ? "Paid subscriptions" : stage.Label;
                                      var rate = index == 0 ? "Starting audience" : $"{stage.Value / previous.Value:P1} of {previous.Label.ToLowerInvariant()}";
                                      return $"{name}: {stage.Value:N0}\n{rate}";
                                  }

                                  public FunnelChartPage()
                                  {
                                      InitializeComponent();
                                      this.Diagram.SelectionChanged += (_, _) =>
                                      {
                                          var index = this.Diagram.SelectedIndex;
                                          this.StageDetails.Text = index < 0 ? string.Empty : this.DescribeStage(index);
                                      };
                                  }
                                  """;
        this.CohortExample.Xaml = """
                                  <charts:FunnelChart Height="290" Data="{x:Bind SupportRequests}" Presentation="Flow"
                                      Palette="{x:Bind SupportColors}"
                                      LegendHoverEffect="DimOthers" ValueFormat="N0" />
                                  """;
        this.CohortExample.CSharp = """
                                    public ChartColorSet SupportColors { get; } = ChartPalette.Papaya;

                                    public FunnelChartData SupportRequests { get; } = FunnelChartData.FromSeries(
                                        ["Logged", "Triaged", "Assigned", "Resolved", "Closed"],
                                        new("Web", [840, 680, 545, 489, 414]),
                                        new("Email", [450, 390, 310, 256, 212]),
                                        new("Chat", [330, 292, 235, 175, 148]));
                                    """;
    }

    private FunnelStageShape Shape(bool taper)
    {
        return taper ? FunnelStageShape.Tapered : FunnelStageShape.Rectangle;
    }

    private string DescribeStage(int index)
    {
        var stage = this.Conversion.Stages[index];
        var previous = this.Conversion.Stages[Math.Max(0, index - 1)];
        var name = index == this.Conversion.Stages.Count - 1 ? "Paid subscriptions" : stage.Label;
        var rate = index == 0 ? "Starting audience" : $"{stage.Value / previous.Value:P1} of {previous.Label.ToLowerInvariant()}";
        return $"{name}: {stage.Value:N0}\n{rate}";
    }

    private ChartLabelMode GetLabelMode(bool show)
    {
        return show ? ChartLabelMode.LabelAndValue : ChartLabelMode.None;
    }

    private HorizontalAlignment GetStageAlignment(int index)
    {
        return index switch
        {
            0 => HorizontalAlignment.Left,
            2 => HorizontalAlignment.Right,
            _ => HorizontalAlignment.Center,
        };
    }
}
