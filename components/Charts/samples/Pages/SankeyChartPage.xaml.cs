// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Charts;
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
        this.EnergyExample.UseEmbeddedSource(typeof(Examples.SankeyEnergyExample));
        ChartSelection.GetModel(this.Diagram).SelectionChanged += (_, _) =>
        {
            var index = ChartSelection.GetSelectedIndex(this.Diagram);
            if (index < 0)
            {
                this.RouteDetails.Text = "Search brought 640 visitors. Where did they go?";
                return;
            }

            var node = this.Acquisition.Nodes[index];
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
        ChartContextMenu.SetProvider(this.Diagram, ChartDetailsMenuProvider.Instance);
        this.FlowExample.Xaml = """
                                <StackPanel Spacing="8">
                                    <charts:SankeyChart x:Name="Diagram" charts:ChartSelection.Mode="Single" Height="356" Data="{x:Bind Acquisition}" ValueFormat="N0"
                                        NodeWidth="16" NodeSpacing="14" ShowLabels="True"
                                        AutomationProperties.Name="Visitors by channel, landing page, and outcome" />
                                    <TextBlock x:Name="RouteDetails" TextWrapping="Wrap" />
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
                                      ChartSelection.GetModel(this.Diagram).SelectionChanged += (_, _) =>
                                      {
                                          var index = ChartSelection.GetSelectedIndex(this.Diagram);
                                          if (index < 0)
                                          {
                                              this.RouteDetails.Text = "Search brought 640 visitors. Where did they go?";
                                              return;
                                          }

                                          var node = this.Acquisition.Nodes[index];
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
}
