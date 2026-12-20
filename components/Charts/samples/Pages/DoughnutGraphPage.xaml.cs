// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Charts;
using JPSoftworks.DesktopToolkit.Controls.Demo.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Pages;

public sealed partial class DoughnutGraphPage : Page
{
    private bool _initialized;
    private bool _alternateValues;

    public DoughnutGraphPage()
    {
        this.InitializeComponent();
        this.InlineExample.UseEmbeddedSource(typeof(Examples.InlineDoughnutGraphExample));
        foreach (var series in StorageSeries(false))
        {
            this.ShapeGraph.AddSeries(series.Name, series.Color);
        }

        this.Graph.RingThickness = 18;
        this.Graph.Palette = ChartPalette.Sunset;
        this.PieGraph.Palette = ChartPalette.Papaya;
        this.ShapeGraph.RingThickness = this.ThicknessSlider.Value;
        this.ShapeGraph.GapAngle = this.GapSlider.Value;
        this.ShapeGraph.TransitionDuration = TimeSpan.FromMilliseconds(420);
        this.ShapeGraph.SetValues(42, 26, 32);
        this.SliceOffset.ValueChanged += (_, _) => this.UpdatePieSource();
        this.UpdatePieSource();
        this.ShapeExample.Xaml = """
                                 <StackPanel Spacing="12">
                                     <charts:DoughnutGraph x:Name="Graph" Width="240" Height="240"
                                         CenterValue="68%" CenterLabel="used" />
                                     <Button Content="Change values" Click="OnRetargetClick" />
                                 </StackPanel>
                                 """;
        this.ShapeExample.CSharp = """
                                   private bool _alternateValues;

                                   public DoughnutGraphPage()
                                   {
                                       InitializeComponent();
                                       Graph.AddSeries("Applications", Windows.UI.Color.FromArgb(255, 0, 120, 212));
                                       Graph.AddSeries("Documents", Windows.UI.Color.FromArgb(255, 156, 93, 216));
                                       Graph.AddSeries("Available", Windows.UI.Color.FromArgb(255, 96, 117, 138));
                                       Graph.RingThickness = 18;
                                       Graph.GapAngle = 3;
                                       Graph.TransitionDuration = TimeSpan.FromMilliseconds(420);
                                       Graph.SetValues(42, 26, 32);
                                   }

                                   private void OnRetargetClick(object sender, RoutedEventArgs args)
                                   {
                                       _alternateValues = !_alternateValues;
                                       Graph.SetValues(_alternateValues ? [25, 50, 25] : [42, 26, 32]);
                                       Graph.CenterValue = _alternateValues ? "75%" : "68%";
                                   }
                                   """;
        this._initialized = true;
        this.UpdateValues();
    }

    private static DoughnutGraphSeries[] StorageSeries(bool outline, double availableOffset = 0)
    {
        return
        [
            new("Applications", SamplePalette.Blue),
            new("Documents", SamplePalette.Purple),
            new("Available", SamplePalette.Slate)
            {
                Offset = availableOffset,
                Appearance = outline ? new ChartAppearance { FillMode = ChartFillMode.OutlineOnly, StrokeThickness = 2 } : null,
            },
        ];
    }

    private void UpdatePieSource()
    {
        this.PieExample.Xaml = FormattableString.Invariant(
            $$"""
              <charts:DoughnutGraph x:Name="Pie" MaxWidth="540" Height="270"
                  Palette="{x:Bind charts:ChartPalette.Papaya}"
                  SelectionMode="Single" SelectedOffset="{{this.SliceOffset.Value}}"
                  Mode="Pie" TransitionDuration="0:0:0" ShowLegend="True"
                  Data="{x:Bind StorageData}" ValueFormat="0.#' GB'"
                  AutomationProperties.Name="Storage composition pie" />
              """);
    }

    private void OnValuesChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (this._initialized)
        {
            this.UpdateValues();
        }
    }

    private void OnStorageStyleChanged(object sender, RoutedEventArgs args)
    {
        if (this._initialized)
        {
            this.UpdateValues();
        }
    }

    private void OnResetStorage(object sender, RoutedEventArgs args)
    {
        this._initialized = false;
        this.AppsValue.Value = 42;
        this.DocsValue.Value = 26;
        this.FreeValue.Value = 32;
        this.OutlineAvailable.IsChecked = false;
        this.OffsetAvailable.IsChecked = false;
        this.SliceOffset.Value = 12;
        this.Graph.ClearSelection();
        this.PieGraph.ClearSelection();
        this._initialized = true;
        this.UpdateValues();
    }

    private void UpdateValues()
    {
        var apps = double.IsFinite(this.AppsValue.Value) ? this.AppsValue.Value : 0;
        var docs = double.IsFinite(this.DocsValue.Value) ? this.DocsValue.Value : 0;
        var free = double.IsFinite(this.FreeValue.Value) ? this.FreeValue.Value : 0;
        var total = apps + docs + free;
        var outline = this.OutlineAvailable.IsChecked == true;
        var pieOffset = this.OffsetAvailable.IsChecked == true ? 10 : 0;
        this.Graph.Data = new DoughnutGraphData(StorageSeries(outline), [apps, docs, free]);
        this.PieGraph.Data = pieOffset == 0
            ? this.Graph.Data
            : new DoughnutGraphData(StorageSeries(outline, pieOffset), [apps, docs, free]);
        this.ValuesExample.CSharp = StorageCode(0);
        this.PieExample.CSharp = StorageCode(pieOffset);
        this.Graph.CenterValue = total == 0 ? "0%" : $"{(apps + docs) / total:0%}";
        this.ValuesExample.Xaml = $$"""
                                    <charts:DoughnutGraph x:Name="Graph" Width="240" Height="285" RingThickness="18" ShowLegend="True"
                                        Palette="{x:Bind charts:ChartPalette.Sunset}"
                                        SelectionMode="Single" SelectedOffset="8"
                                        Data="{x:Bind StorageData}" ValueFormat="0.#' GB'" CenterValue="{{this.Graph.CenterValue}}" CenterLabel="used"
                                        AutomationProperties.Name="Storage composition" />
                                    """;
        var summary = $"Applications {apps:0.#} GB, Documents {docs:0.#} GB, Available {free:0.#} GB";
        AutomationProperties.SetHelpText(this.Graph, summary);
        AutomationProperties.SetHelpText(this.PieGraph, summary);

        string StorageCode(int offset)
        {
            var properties = new List<string>();
            if (offset > 0)
            {
                properties.Add($"Offset = {offset}");
            }

            if (outline)
            {
                properties.Add("Appearance = new ChartAppearance { FillMode = ChartFillMode.OutlineOnly, StrokeThickness = 2 }");
            }

            var initializer = properties.Count == 0 ? string.Empty : $" {{ {string.Join(", ", properties)} }}";
            return FormattableString.Invariant(
                $$"""
                  using Windows.UI;

                  public DoughnutGraphData StorageData { get; } = new(
                      [new("Applications", Color.FromArgb(255, 0, 120, 212)),
                       new("Documents", Color.FromArgb(255, 156, 93, 216)),
                       new("Available", Color.FromArgb(255, 96, 117, 138)){{initializer}}],
                      [{{apps}}, {{docs}}, {{free}}]);
                  """);
        }
    }

    private void OnShapeChanged(object sender, RangeBaseValueChangedEventArgs args)
    {
        if (!this._initialized)
        {
            return;
        }

        this.ShapeGraph.RingThickness = this.ThicknessSlider.Value;
        this.ShapeGraph.GapAngle = this.GapSlider.Value;
    }

    private void OnAnimationClick(object sender, RoutedEventArgs args)
    {
        this.ShapeGraph.TransitionDuration = this.AnimationBox.IsChecked == true ? TimeSpan.FromMilliseconds(420) : TimeSpan.Zero;
    }

    private void OnRetargetClick(object sender, RoutedEventArgs args)
    {
        this._alternateValues = !this._alternateValues;
        this.ShapeGraph.SetValues(this._alternateValues ? [25, 50, 25] : [42, 26, 32]);
        this.ShapeGraph.CenterValue = this._alternateValues ? "75%" : "68%";
    }
}
