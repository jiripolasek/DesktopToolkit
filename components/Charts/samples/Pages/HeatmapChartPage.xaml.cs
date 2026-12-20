// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;
using JPSoftworks.DesktopToolkit.Charts;
using JPSoftworks.DesktopToolkit.Controls.Demo.Controls;
using JPSoftworks.DesktopToolkit.Controls.Demo.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Pages;

public sealed partial class HeatmapChartPage : Page
{
    private double AspectRatio(bool square) => square ? 1 : double.NaN;

    private static readonly double[] ContributionStops = [0, 1, 3, 5, 8];
    private static readonly ChartColorSet LatencyRamp = ChartPalette.CreateRamp(Color.FromArgb(255, 209, 103, 40), 4);

    public HeatmapChartData CalendarData { get; }

    public string CalendarRange { get; }

    public HeatmapColorScale TemperatureScale { get; } = new([
        new(-12, Color.FromArgb(255, 54, 74, 188)),
        new(-4, Color.FromArgb(255, 48, 147, 222)),
        new(4, Color.FromArgb(255, 93, 204, 207)),
        new(12, Color.FromArgb(255, 224, 232, 178)),
        new(20, Color.FromArgb(255, 255, 202, 97)),
        new(28, Color.FromArgb(255, 255, 130, 73)),
        new(36, Color.FromArgb(255, 203, 54, 86)),
    ]);

    public HeatmapChartData Temperatures { get; } = new(
        new double?[,]
        {
            { -8, -6, -1,  5, 10, 15, 19, 18, 12,  6,  0, -5 },
            {-11, -9, -3,  3,  8, 13, 17, 16, 10,  4, -2, -8 },
            {-12, -8, -2,  5, 11, 16, 20, 19, 11,  3, -3, -9 },
            { -7, -3,  4, 12, 18, 24, 27, 26, 19, 10,  2, -4 },
            { -2,  2, 10, 17, 23, 29, 33, 32, 24, 15,  7,  0 },
            {  1,  5, 12, 20, 26, 32, 36, 34, 27, 17,  8,  2 },
            { -3,  1,  8, 16, 23, 29, 33, 31, 22, 12,  4, -1 },
            { -6, -3,  3, 10, 16, 21, 25, 23, 16,  8,  1, -3 },
        },
        ["00:00", "03:00", "06:00", "09:00", "12:00", "15:00", "18:00", "21:00"],
        CultureInfo.CurrentCulture.DateTimeFormat.AbbreviatedMonthNames[..12]);

    public HeatmapChartData LatencyData { get; } = new(
        new double?[,] { { 42, 38, 56, 61, 40, 26 }, { 48, 51, 72, 47, 39, 31 }, { 21, 25, 42, 77, 64, 39 }, { 39, 67, 73, 51, 48, null } },
        ["Americas", "Europe", "Asia Pacific", "Oceania"], ["00:00", "04:00", "08:00", "12:00", "16:00", "20:00"]);

    public HeatmapChartPage()
    {
        var end = DateTime.Today;
        var start = end.AddDays(-364);
        this.CalendarData = CreateCalendar(start, end);
        this.CalendarRange = $"{start:d} to {end:d}";
        this.InitializeComponent();
        this.InlineExample.UseEmbeddedSource(typeof(Examples.InlineHeatmapChartExample));
        this.LabelsExample.UseEmbeddedSource(typeof(Examples.HeatmapLabelsExample));
        this.CellLabelsBox.ItemsSource = ChartSampleOptions.Names("OptionNone", "OptionValues", "OptionLabels", "OptionLabelsAndValues");
        this.CellLabelsBox.SelectedIndex = (int)this.LabelsPreview.LabelMode;
        this.CellLabelsBox.SelectionChanged += (_, _) =>
        {
            if (this.CellLabelsBox.SelectedIndex >= 0)
            {
                this.LabelsPreview.LabelMode = (ChartLabelMode)this.CellLabelsBox.SelectedIndex;
            }
        };
        this.MatrixUnit.SelectedIndex = (int)this.Latency.SelectionUnit;
        this.MatrixUnit.SelectionChanged += (_, _) =>
        {
            if (this.MatrixUnit.SelectedIndex >= 0)
            {
                this.Latency.SelectionUnit = (ChartSelectionUnit)this.MatrixUnit.SelectedIndex;
                this.LatencyOptions.UpdateFromTarget();
            }
        };
        this.Latency.RegisterPropertyChangedCallback(ChartBase.SelectionUnitProperty,
            (_, _) => this.MatrixUnit.SelectedIndex = (int)this.Latency.SelectionUnit);
        this.Latency.RegisterPropertyChangedCallback(ChartBase.SelectionModeProperty,
            (_, _) => this.MatrixUnit.IsEnabled = this.Latency.SelectionMode != ListViewSelectionMode.None);
        this.Temperature.SelectionChanged += this.OnTemperatureChanged;
        this.Temperature.ContextMenuProvider = ChartDetailsMenuProvider.Instance;
        this.TemperatureExample.Xaml = """
                                       <StackPanel Spacing="8">
                                           <charts:HeatmapChart
                                               x:Name="Temperature"
                                               Height="300"
                                               SelectionMode="Single"
                                               SelectionEffect="Outline"
                                               SelectionUnit="DataPoint"
                                               AutomationProperties.Name="Hourly temperatures by month in degrees Celsius"
                                               CellCornerRadius="4"
                                               CellSpacing="3"
                                               ColorScale="{x:Bind TemperatureScale}"
                                               Data="{x:Bind Temperatures}"
                                               ValueFormat="0' &#xB0;C'" />
                                           <TextBlock
                                               x:Name="TemperatureDetails"
                                               AutomationProperties.LiveSetting="Polite"
                                               Foreground="{ThemeResource TextFillColorSecondaryBrush}"
                                               Text="Select a cell to see the temperature." />
                                       </StackPanel>
                                       """;
        this.TemperatureExample.CSharp = """
                                         using System.Globalization;
                                         using Windows.UI;

                                         public HeatmapColorScale TemperatureScale { get; } = new([
                                             new(-12, Color.FromArgb(255, 54, 74, 188)),
                                             new(-4, Color.FromArgb(255, 48, 147, 222)),
                                             new(4, Color.FromArgb(255, 93, 204, 207)),
                                             new(12, Color.FromArgb(255, 224, 232, 178)),
                                             new(20, Color.FromArgb(255, 255, 202, 97)),
                                             new(28, Color.FromArgb(255, 255, 130, 73)),
                                             new(36, Color.FromArgb(255, 203, 54, 86)),
                                         ]);

                                         public HeatmapChartData Temperatures { get; } = new(
                                             new double?[,]
                                             {
                                                 { -8, -6, -1,  5, 10, 15, 19, 18, 12,  6,  0, -5 },
                                                 {-11, -9, -3,  3,  8, 13, 17, 16, 10,  4, -2, -8 },
                                                 {-12, -8, -2,  5, 11, 16, 20, 19, 11,  3, -3, -9 },
                                                 { -7, -3,  4, 12, 18, 24, 27, 26, 19, 10,  2, -4 },
                                                 { -2,  2, 10, 17, 23, 29, 33, 32, 24, 15,  7,  0 },
                                                 {  1,  5, 12, 20, 26, 32, 36, 34, 27, 17,  8,  2 },
                                                 { -3,  1,  8, 16, 23, 29, 33, 31, 22, 12,  4, -1 },
                                                 { -6, -3,  3, 10, 16, 21, 25, 23, 16,  8,  1, -3 },
                                             },
                                             ["00:00", "03:00", "06:00", "09:00", "12:00", "15:00", "18:00", "21:00"],
                                             CultureInfo.CurrentCulture.DateTimeFormat.AbbreviatedMonthNames[..12]);

                                         // Call ConnectTemperature after InitializeComponent.
                                         private void ConnectTemperature() =>
                                             this.Temperature.SelectionChanged += this.OnTemperatureChanged;

                                         private void OnTemperatureChanged(object? sender, ChartSelectionChangedEventArgs args)
                                         {
                                             this.TemperatureDetails.Text = this.Temperature.SelectedPoint is { Context: var cell }
                                                 ? $"{cell.Label}  /  {cell.Value:0} \u00b0C"
                                                 : "Select a cell to see the temperature.";
                                         }
                                         """;
        this.UpdateCalendarScale();
        this.Calendar.ActualThemeChanged += (_, _) => this.UpdateCalendarScale();
        this.Latency.ActualThemeChanged += (_, _) => this.UpdateLatencyScale();
        this.Calendar.ContextMenuProvider = ChartDetailsMenuProvider.Instance;
        this.Latency.ContextMenuProvider = ChartDetailsMenuProvider.Instance;
        this.LatencyTiles.ContextMenuProvider = ChartDetailsMenuProvider.Instance;
        this.CalendarExample.Xaml = """
                                    <charts:HeatmapChart Height="180" Data="{x:Bind CalendarData}" ColorScale="{x:Bind ContributionScale}"
                                        CellAspectRatio="1" ValueFormat="0" />
                                    """;
        this.CalendarExample.CSharp = """
                                      public HeatmapColorScale ContributionScale { get; } =
                                          HeatmapColorScale.FromPalette(ChartPalette.ActivityGreen, [0, 1, 3, 5, 8], interpolation: ChartColorInterpolationMode.Stepped);

                                      public HeatmapChartData CalendarData { get; } = CreateCalendar();

                                      private static HeatmapChartData CreateCalendar()
                                      {
                                          var end = DateTime.UtcNow.Date;
                                          var start = end.AddDays(-364);
                                          var firstSunday = start.AddDays(-(int)start.DayOfWeek);
                                          var weeks = (end - firstSunday).Days / 7 + 1;
                                          var cells = new HeatmapChartCell?[7, weeks];
                                          var months = new string?[weeks];
                                          var random = new Random(415);
                                          for (var day = start; day <= end; day = day.AddDays(1))
                                          {
                                              var week = (day - firstSunday).Days / 7;
                                              cells[(int)day.DayOfWeek, week] = new(random.Next(9),
                                                  Timestamp: new DateTimeOffset(day));
                                              if (day == start || day.Day == 1)
                                              {
                                                  months[week] = day.ToString("MMM");
                                              }
                                          }

                                          return new HeatmapChartData(cells, [null, "Mon", null, "Wed", null, "Fri", null], months);
                                      }
                                      """;
        this.MatrixExample.Xaml = """
                                  <charts:HeatmapChart Height="230" Data="{x:Bind LatencyData}" ColorScale="{x:Bind LatencyBands}"
                                      CellSpacing="2" CellCornerRadius="2" ValueFormat="0' ms'" />
                                  """;
        this.MatrixExample.CSharp = """
                                    public HeatmapChartData LatencyData { get; } = new(
                                        new double?[,] { { 42, 38, 56 }, { 21, 38, null } },
                                        ["Americas", "Europe"], ["00:00", "04:00", "08:00"]);

                                    public HeatmapColorScale LatencyBands { get; } = HeatmapColorScale.FromPalette(
                                        ChartPalette.CreateRamp(Windows.UI.Color.FromArgb(255, 209, 103, 40), 4),
                                        [20, 40, 60, 80], interpolation: ChartColorInterpolationMode.Stepped);
                                    """;
        this.TilesExample.Xaml = """
                                 <charts:HeatmapChart Height="154" Data="{x:Bind LatencyData}"
                                     AxisPresentation="Hidden" CellSpacing="5" CellCornerRadius="6"
                                     ValueFormat="0' ms'" AutomationProperties.Name="Compact heatmap of request latency by region and period" />
                                 """;
        this.TilesExample.CSharp = """
                                   public HeatmapChartData LatencyData { get; } = new(
                                       new double?[,] { { 42, 38, 56 }, { 21, 38, null } },
                                       ["Americas", "Europe"], ["00:00", "04:00", "08:00"]);
                                   """;
    }

    private void OnTemperatureChanged(object? sender, ChartSelectionChangedEventArgs args)
    {
        this.TemperatureDetails.Text = this.Temperature.SelectedPoint is { Context: var cell }
            ? $"{cell.Label}  /  {cell.Value:0} \u00b0C"
            : "Select a cell to see the temperature.";
    }

    private void UpdateCalendarScale()
    {
        this.Calendar.ColorScale = HeatmapColorScale.FromPalette(
            ChartPalette.ActivityGreen, ContributionStops, this.Calendar.ActualTheme, interpolation: ChartColorInterpolationMode.Stepped);
    }

    private void OnScaleChanged(object sender, SelectionChangedEventArgs args)
    {
        this.UpdateLatencyScale();
    }

    private void UpdateLatencyScale()
    {
        if (this.Latency is not null && this.ScaleBox is not null)
        {
            this.Latency.ColorScale = this.ScaleBox.SelectedIndex == 1
                ? HeatmapColorScale.FromPalette(LatencyRamp, [20, 40, 60, 80], this.Latency.ActualTheme, interpolation: ChartColorInterpolationMode.Stepped)
                : null;
            this.LatencyOptions?.UpdateFromTarget();
        }
    }

    private static HeatmapChartData CreateCalendar(DateTime start, DateTime end)
    {
        var culture = CultureInfo.CurrentCulture;
        var firstSunday = start.AddDays(-(int)start.DayOfWeek);
        var weeks = (end - firstSunday).Days / 7 + 1;
        var cells = new HeatmapChartCell?[7, weeks];
        var months = new string?[weeks];
        var random = new Random(415);
        for (var day = start; day <= end; day = day.AddDays(1))
        {
            var row = (int)day.DayOfWeek;
            var week = (day - firstSunday).Days / 7;
            var weekday = row is >= 1 and <= 5;
            var activity = 0.60 + 0.20 * Math.Sin(week * 0.43) + 0.12 * Math.Cos(week * 1.13);
            var count = random.NextDouble() < (weekday ? activity : activity * 0.38)
                ? 1 + (int)(Math.Pow(random.NextDouble(), 1.8) * (weekday ? 12 : 8))
                : 0;
            cells[row, week] = new HeatmapChartCell(count, Timestamp: new DateTimeOffset(day.Ticks, TimeSpan.Zero));
            if (day == start || day.Day == 1)
            {
                months[week] = day.ToString("MMM", culture);
            }
        }

        string?[] days =
        [
            null, culture.DateTimeFormat.GetAbbreviatedDayName(DayOfWeek.Monday), null,
            culture.DateTimeFormat.GetAbbreviatedDayName(DayOfWeek.Wednesday), null,
            culture.DateTimeFormat.GetAbbreviatedDayName(DayOfWeek.Friday), null
        ];
        return new HeatmapChartData(cells, days, months);
    }
}
