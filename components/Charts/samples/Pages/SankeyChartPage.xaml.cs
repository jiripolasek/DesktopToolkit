// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Charts;
using JPSoftworks.DesktopToolkit.Controls.Demo.Controls;
using JPSoftworks.DesktopToolkit.Controls.Demo.Services;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Pages;

public sealed partial class SankeyChartPage : Page
{
    public SankeyChartData Acquisition { get; } = new(
    [
        new("search", "Search"), new("referral", "Referral"), new("direct", "Direct"),
        new("product", "Product page"), new("pricing", "Pricing page"),
        new("trial", "Trial"), new("purchase", "Purchase"), new("browse", "Browse only"),
    ], [
        new("search", "product", 490), new("search", "pricing", 150),
        new("referral", "product", 220), new("referral", "pricing", 90),
        new("direct", "product", 190), new("direct", "pricing", 60),
        new("product", "trial", 330), new("product", "purchase", 110), new("product", "browse", 460),
        new("pricing", "trial", 60), new("pricing", "purchase", 110), new("pricing", "browse", 130),
    ]);

    public SankeyChartPage()
    {
        this.InitializeComponent();
        this.PlacementBox.ItemsSource = ChartSampleOptions.Names("OptionOutsidePlot", "OptionBetweenNodes", "OptionInNode");
        this.PlacementBox.SelectedIndex = 1;
        this.PlacementBox.SelectionChanged += (_, _) =>
        {
            if (this.PlacementBox.SelectedIndex == 2 && this.NodeWidthSlider.Value < 100)
            {
                this.NodeWidthSlider.Value = 110;
            }
        };
        this.LinkFillBox.ItemsSource = ChartSampleOptions.Names("OptionSource", "OptionTarget", "OptionGradient");
        this.LinkFillBox.SelectedIndex = 2;
        this.LinkOpacityModeBox.ItemsSource = ChartSampleOptions.Names("OptionUniform", "OptionFadeMiddle");
        this.LinkOpacityModeBox.SelectedIndex = 1;
        this.FeedbackPlacementBox.ItemsSource = ChartSampleOptions.Names("OptionAuto", "OptionAbove", "OptionBelow");
        this.FeedbackPlacementBox.SelectedIndex = 0;
        this.FeedbackExample.UseEmbeddedSource(typeof(Examples.SankeyFeedbackExample));
        this.InlineExample.UseEmbeddedSource(typeof(Examples.InlineSankeyChartExample));
        this.EnergyExample.UseEmbeddedSource(typeof(Examples.SankeyEnergyExample));
        foreach (var card in new[] { this.FeedbackExample, this.InlineExample, this.EnergyExample })
        {
            if (card.Example is Page { Content: SankeyChart chart })
            {
                card.Options = card.Example is Examples.SankeyFeedbackExample feedback
                    ? new ChartSampleOptions(nameof(feedback.Sorbet), feedback.Sorbet) { Target = chart }
                    : new ChartSampleOptions { Target = chart };
            }
        }

        this.Diagram.SelectionChanged += (_, _) =>
        {
            if (this.Diagram.SelectedPoint is { Kind: ChartDataPointKind.SankeyLink, Context.Value: double value } flow)
            {
                var total = this.Acquisition.Links.Where(item => item.SourceKey == flow.SourceKey).Sum(item => item.Value);
                this.RouteDetails.Text = $"{flow.Context.Label}: {value:N0} visitors ({value / total:P0} of source)";
                return;
            }

            var node = this.Diagram.SelectedItem is { Unit: ChartSelectionUnit.Series, SeriesIndex: int index }
                ? this.Acquisition.Nodes[index]
                : this.Diagram.SelectedPoint?.Context.Item as SankeyChartNode;
            if (node is null)
            {
                this.RouteDetails.Text = "Search brought 640 visitors. Where did they go?";
                return;
            }

            var outgoing = this.Acquisition.Links.Where(link => link.SourceKey == node.Key).ToArray();
            var routes = outgoing.Length > 0 ? outgoing : this.Acquisition.Links.Where(link => link.TargetKey == node.Key).ToArray();
            var count = routes.Sum(link => link.Value);
            var shares = routes.Select(link =>
            {
                var key = outgoing.Length > 0 ? link.TargetKey : link.SourceKey;
                var label = this.Acquisition.Nodes.First(item => item.Key == key).Label;
                return $"{label}: {link.Value:N0} ({link.Value / count:P0})";
            });
            this.RouteDetails.Text = $"{node.Label}: {count:N0} visitors\n" + string.Join("\n", shares);
        };
        this.Diagram.ContextMenuProvider = ChartDetailsMenuProvider.Instance;
        this.FlowExample.Xaml = """
                                <StackPanel Spacing="8">
                                    <charts:SankeyChart x:Name="Diagram" SelectionMode="Single" SelectionEffect="EmphasizeAndDimOthers" Height="356" Data="{x:Bind Acquisition}" ValueFormat="N0"
                                        NodeWidth="16" NodeSpacing="14" NodeLabelPlacement="BetweenNodes"
                                        LinkFillMode="Gradient" LinkOpacityMode="FadeMiddle" LinkOpacity="0.25" LinkEndpointOpacity="0.65"
                                        AutomationProperties.Name="Visitors by channel, landing page, and outcome">
                                        <charts:SankeyChart.NodeLabel>
                                            <charts:ChartLabel Mode="Label" IsVisible="{x:Bind LabelsSwitch.IsOn, Mode=OneWay}" />
                                        </charts:SankeyChart.NodeLabel>
                                        <charts:SankeyChart.LinkLabel>
                                            <charts:ChartLabel Mode="Value" Position="Center" IsVisible="{x:Bind LinkLabelsSwitch.IsOn, Mode=OneWay}" />
                                        </charts:SankeyChart.LinkLabel>
                                    </charts:SankeyChart>
                                    <ToggleSwitch x:Name="LabelsSwitch" Header="Show node labels" IsOn="True" />
                                    <ToggleSwitch x:Name="LinkLabelsSwitch" Header="Show link labels" />
                                    <ScrollViewer
                                        Height="80"
                                        HorizontalScrollBarVisibility="Disabled"
                                        VerticalScrollBarVisibility="Auto"
                                        VerticalScrollMode="Auto">
                                        <TextBlock
                                            x:Name="RouteDetails"
                                            AutomationProperties.LiveSetting="Polite"
                                            Text="Search brought 640 visitors. Where did they go?"
                                            TextWrapping="Wrap" />
                                    </ScrollViewer>
                                </StackPanel>
                                """;
        this.FlowExample.CSharp = """
                                  public SankeyChartData Acquisition { get; } = new(
                                  [
                                      new("search", "Search"), new("referral", "Referral"), new("direct", "Direct"),
                                      new("product", "Product page"), new("pricing", "Pricing page"),
                                      new("trial", "Trial"), new("purchase", "Purchase"), new("browse", "Browse only"),
                                  ],
                                  [
                                      new("search", "product", 490), new("search", "pricing", 150),
                                      new("referral", "product", 220), new("referral", "pricing", 90),
                                      new("direct", "product", 190), new("direct", "pricing", 60),
                                      new("product", "trial", 330), new("product", "purchase", 110), new("product", "browse", 460),
                                      new("pricing", "trial", 60), new("pricing", "purchase", 110), new("pricing", "browse", 130),
                                  ]);

                                  public SankeyChartPage()
                                  {
                                      InitializeComponent();
                                      this.Diagram.SelectionChanged += (_, _) =>
                                      {
                                          if (this.Diagram.SelectedPoint is { Kind: ChartDataPointKind.SankeyLink, Context.Value: double value } flow)
                                          {
                                              var total = this.Acquisition.Links.Where(item => item.SourceKey == flow.SourceKey).Sum(item => item.Value);
                                              this.RouteDetails.Text = $"{flow.Context.Label}: {value:N0} visitors ({value / total:P0} of source)";
                                              return;
                                          }

                                          var node = this.Diagram.SelectedItem is { Unit: ChartSelectionUnit.Series, SeriesIndex: int index }
                                              ? this.Acquisition.Nodes[index]
                                              : this.Diagram.SelectedPoint?.Context.Item as SankeyChartNode;
                                          if (node is null)
                                          {
                                              this.RouteDetails.Text = "Search brought 640 visitors. Where did they go?";
                                              return;
                                          }

                                          var outgoing = this.Acquisition.Links.Where(link => link.SourceKey == node.Key).ToArray();
                                          var routes = outgoing.Length > 0 ? outgoing : this.Acquisition.Links.Where(link => link.TargetKey == node.Key).ToArray();
                                          var count = routes.Sum(link => link.Value);
                                          var shares = routes.Select(link =>
                                          {
                                              var key = outgoing.Length > 0 ? link.TargetKey : link.SourceKey;
                                              var label = this.Acquisition.Nodes.First(item => item.Key == key).Label;
                                              return $"{label}: {link.Value:N0} ({link.Value / count:P0})";
                                          });
                                          this.RouteDetails.Text = $"{node.Label}: {count:N0} visitors\n" + string.Join("\n", shares);
                                      };
                                  }
                                  """;
    }

    private SankeyLinkFillMode GetLinkFillMode(int index)
    {
        return index switch
        {
            1 => SankeyLinkFillMode.Target,
            2 => SankeyLinkFillMode.Gradient,
            _ => SankeyLinkFillMode.Source,
        };
    }

    private SankeyFeedbackLinkPlacement GetFeedbackPlacement(int index)
    {
        return index switch
        {
            1 => SankeyFeedbackLinkPlacement.Above,
            2 => SankeyFeedbackLinkPlacement.Below,
            _ => SankeyFeedbackLinkPlacement.Auto,
        };
    }

    private SankeyLinkOpacityMode GetOpacityMode(int index)
    {
        return index == 1 ? SankeyLinkOpacityMode.FadeMiddle : SankeyLinkOpacityMode.Uniform;
    }

    private bool IsFading(int index)
    {
        return index == 1;
    }

    private SankeyNodeLabelPlacement GetNodePlacement(int index)
    {
        return index == 2 ? SankeyNodeLabelPlacement.InNode :
            index == 1 ? SankeyNodeLabelPlacement.BetweenNodes : SankeyNodeLabelPlacement.OutsidePlot;
    }
}
