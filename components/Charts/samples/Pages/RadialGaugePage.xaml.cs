// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Charts;
using Microsoft.UI.Xaml.Controls;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Pages;

public sealed partial class RadialGaugePage : Page
{
    private readonly RadialGaugeBand[] _batteryBands =
    [
        new(0, 20, Color.FromArgb(255, 212, 68, 78), "Low"),
        new(20, 40, Color.FromArgb(255, 190, 125, 36), "Reserve"),
        new(40, 100, Color.FromArgb(255, 43, 151, 110), "Normal"),
    ];

    public RadialGaugePage()
    {
        this.InitializeComponent();
        this.InlineExample.UseEmbeddedSource(typeof(Examples.InlineRadialGaugeExample));
        this.SavingsExample.UseEmbeddedSource(typeof(Examples.RadialSavingsExample));
        this.BatteryExample.Xaml = """
                                   <StackPanel Spacing="12">
                                       <charts:RadialGauge x:Name="Gauge" Height="224" MaxWidth="360" Maximum="100"
                                           Value="{x:Bind ChargeSlider.Value, Mode=OneWay}" BandsSource="{x:Bind GetBands(BandLocation.SelectedIndex), Mode=OneWay}"
                                           StartAngle="180" SweepAngle="180"
                                           BandPlacement="{x:Bind GetBandPlacement(BandLocation.SelectedIndex), Mode=OneWay}"
                                           ValueFormat="0'%'" AutomationProperties.Name="Battery charge" />
                                       <Slider x:Name="ChargeSlider" Header="Charge (%)" Maximum="100" Value="68" />
                                       <ComboBox x:Name="BandLocation" Header="Threshold bands" SelectedIndex="1">
                                           <ComboBoxItem Content="Off" />
                                           <ComboBoxItem Content="Inner" />
                                           <ComboBoxItem Content="On track" />
                                       </ComboBox>
                                   </StackPanel>
                                   """;
        this.BatteryExample.CSharp = """
                                     using JPSoftworks.DesktopToolkit.Charts;
                                     using Windows.UI;

                                     public RadialGaugeBand[] BatteryBands { get; } =
                                     [
                                         new RadialGaugeBand(0, 20, Color.FromArgb(255, 212, 68, 78), "Low"),
                                         new RadialGaugeBand(20, 40, Color.FromArgb(255, 190, 125, 36), "Reserve"),
                                         new RadialGaugeBand(40, 100, Color.FromArgb(255, 43, 151, 110), "Normal"),
                                     ];

                                     private RadialGaugeBandPlacement GetBandPlacement(int placement) =>
                                         placement == 2 ? RadialGaugeBandPlacement.Track : RadialGaugeBandPlacement.Inner;

                                     private RadialGaugeBand[]? GetBands(int placement) => placement > 0 ? BatteryBands : null;
                                     """;
    }

    private ChartLabelPosition CenterPosition(bool center)
    {
        return center ? ChartLabelPosition.Center : ChartLabelPosition.Auto;
    }

    private GaugeIndicatorColorMode IndicatorMode(bool band)
    {
        return band ? GaugeIndicatorColorMode.ActiveBand : GaugeIndicatorColorMode.Fixed;
    }

    private bool HasBands(int placement)
    {
        return placement > 0;
    }

    private RadialGaugeBandPlacement GetBandPlacement(int placement)
    {
        return placement == 2 ? RadialGaugeBandPlacement.Track : RadialGaugeBandPlacement.Inner;
    }

    private RadialGaugeBand[]? GetBatteryBands(int placement)
    {
        return this.HasBands(placement) ? this._batteryBands : null;
    }

    private void OnReset(object sender, Microsoft.UI.Xaml.RoutedEventArgs args)
    {
        this.ChargeSlider.Value = 68;
        this.BandLocation.SelectedIndex = 1;
        this.StartAngleSlider.Value = this.SweepAngleSlider.Value = 180;
        this.ArcThicknessSlider.Value = 0;
        this.BandColorSwitch.IsOn = this.ReverseDirectionSwitch.IsOn = this.CenterLabelSwitch.IsOn = false;
        this.GaugeAppearance.IsExpanded = false;
    }
}
