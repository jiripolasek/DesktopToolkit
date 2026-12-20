// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Charts;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Pages;

public sealed partial class IcicleChartPage : Page
{
    public IcicleChartPage()
    {
        this.InitializeComponent();
        this.InlineExample.UseEmbeddedSource(typeof(Examples.InlineIcicleChartExample));
        this.ScheduleExample.UseEmbeddedSource(typeof(Examples.IcicleScheduleExample));
        this.Loaded += this.OnFirstLoad;
        this.FolderExample.Xaml = """
                                  <StackPanel Spacing="8">
                                      <charts:IcicleChart x:Name="Folders" Height="360" Data="{x:Bind FolderData}"
                                          Orientation="Vertical" MaxDepth="3" ValueFormat="0.#' GB'"
                                          IsDrillDownEnabled="True"
                                          AutomationProperties.Name="Workspace folder sizes by hierarchy level">
                                          <charts:IcicleChart.DataLabel>
                                              <charts:ChartLabel Mode="LabelAndValue" />
                                          </charts:IcicleChart.DataLabel>
                                      </charts:IcicleChart>
                                      <Button Content="Back" Click="OnBack" />
                                  </StackPanel>
                                  """;
        this.FolderExample.CSharp = """
                                    public HierarchyChartData FolderData { get; } = new(
                                        new HierarchyChartNode("workspace", "Workspace",
                                            new("projects", "Projects", new("web", "Web app", 26), new("mobile", "Mobile app", 19)),
                                            HierarchyChartNode.CreateDeferredBranch("packages", "Packages", 40),
                                            new("tools", "Tools", 8)));

                                    private void OnBack(object sender, RoutedEventArgs args) =>
                                        Folders.TryNavigateBack();
                                    """;
    }

    private ChartLabelMode GetLabelMode(bool show)
    {
        return show ? ChartLabelMode.LabelAndValue : ChartLabelMode.Label;
    }

    private void OnFirstLoad(object sender, RoutedEventArgs args)
    {
        this.Loaded -= this.OnFirstLoad;
        if (this.ActualWidth is > 0 and < 600)
        {
            this.LevelsBox.SelectedIndex = 1;
        }
    }

    private void OnOrientationToggled(object sender, RoutedEventArgs args)
    {
        if (this.Folders is not null)
        {
            this.Folders.Orientation = ((ToggleSwitch)sender).IsOn ? Orientation.Horizontal : Orientation.Vertical;
        }
    }

    private void OnLoadPackageFolders(object sender, RoutedEventArgs args)
    {
        this.FolderNavigation.LoadPackages();
        this.LoadPackageFoldersButton.IsEnabled = false;
    }

    private void OnLevelsChanged(object sender, SelectionChangedEventArgs args)
    {
        if (this.Folders is not null && sender is ComboBox { SelectedIndex: >= 0 } picker)
        {
            this.Folders.MaxDepth = picker.SelectedIndex + 1;
        }
    }
}
