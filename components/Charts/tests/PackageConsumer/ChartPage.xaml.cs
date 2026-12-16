// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;
using JPSoftworks.DesktopToolkit.Charts;
using JPSoftworks.DesktopToolkit.Localization;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace ChartsPackageConsumer;

public sealed partial class ChartPage : Page
{
    private static readonly Color SeriesColor = Color.FromArgb(255, 48, 128, 224);

    public LiveGraphSeriesCollection TimelineSeries { get; }
        = new(new LiveGraphSeries("Used", SeriesColor, Color.FromArgb(80, 48, 128, 224)));

    public ChartPage()
    {
        InitializeComponent();
        Bindings.Update();
        Doughnut.AddSeries("Used", SeriesColor);
        Doughnut.SetValues(42);
        Timeline.AppendSample(42);
        Bars.Data = new BarChartData(["Memory"], [new("Used", [42]), new("Free", [18])]);
        Line.Data = new LineChartData([new LineChartSeries("Memory", [new LineChartPoint(0, 42), new LineChartPoint(10, 50)])]);
    }

    internal async Task VerifyAsync()
    {
        await WaitForAsync(() =>
            IsLoaded
            && Doughnut.Template is not null
            && Timeline.Template is not null
            && Bars.Template is not null
            && Bars.ActualWidth > 0
            && Line.Template is not null);
        Line.Viewport = new LineChartViewport(2, 8);
        await WaitForAsync(() => ViewportReadout.Content is LineChartViewport { Minimum: 2, Maximum: 8 });
        Line.ResetViewport();
        await WaitForAsync(() => ViewportReadout.Content is null);
        await WaitForAsync(() => FindDescendant<ContentPresenter>(
            Bars,
            element => element.Content is ChartLegendItem { Name: "Used" }
                       && FindDescendant<TextBlock>(element, label => label.Text == "Used") is not null) is not null);
        await VerifyLegendAfterMoveAsync();
        if (!ChartSelection.GetHighlightOnHover(Bars) || ChartSelection.GetMode(Bars) != ListViewSelectionMode.Single)
        {
            throw new InvalidOperationException("The series interaction properties were not applied.");
        }

        ChartSelection.SetSelectedIndex(Bars, 1);
        await WaitForAsync(() => FindDescendant<Border>(Bars, mark => mark.Opacity is > 0.34 and < 0.36) is not null);
        var selectionBrush = new SolidColorBrush(SeriesColor);
        ChartSelection.SetOutlineBrush(Bars, selectionBrush);
        ChartSelection.SetShowOutline(Bars, true);
        await WaitForAsync(() => FindDescendant<Border>(Bars, mark => mark.BorderBrush == selectionBrush) is not null);
        ChartSelection.SetShowOutline(Bars, false);
        if (ChartSelection.GetSelectedIndex(Bars) != 1 || FindDescendant<Border>(Bars, mark => mark.BorderBrush == selectionBrush) is not null)
        {
            throw new InvalidOperationException("The selection and its outline must be independent.");
        }

        ChartSelection.SetSelectedIndex(Bars, -1);
        await VerifyGradientPalettesAsync();
        await VerifyInteractionContractsAsync();
        var generated = ChartPalette.CreateGradientFromAccent(SeriesColor, 3);
        ChartPalette.SetColors(Doughnut, generated);
        ChartPalette.SetColors(Timeline, generated);
        ChartPalette.SetIsOutlineOnly(Doughnut, true);
        var outline = new SolidColorBrush(SeriesColor);
        ChartPalette.SetOutlineBrush(Doughnut, outline);
        ChartPalette.SetOutlineBrush(Timeline, outline);
        ChartPalette.SetOutlineThickness(Timeline, 1.5);
        VerifyLocalizedAutomationNames();
        VerifyLocalizedDateTicks();
        var doughnut = FindDescendant<CanvasControl>(Doughnut)
                       ?? throw new InvalidOperationException("The doughnut canvas was not created.");
        var timeline = FindDescendant<CanvasAnimatedControl>(Timeline)
                       ?? throw new InvalidOperationException("The live graph canvas was not created.");

        var doughnutDrew = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var timelineDrew = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnDoughnutDraw(CanvasControl sender, CanvasDrawEventArgs args) => doughnutDrew.TrySetResult();
        void OnTimelineDraw(ICanvasAnimatedControl sender, CanvasAnimatedDrawEventArgs args) => timelineDrew.TrySetResult();

        doughnut.Draw += OnDoughnutDraw;
        timeline.Draw += OnTimelineDraw;
        try
        {
            doughnut.Invalidate();
            await Task.WhenAll(doughnutDrew.Task, timelineDrew.Task).WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally
        {
            doughnut.Draw -= OnDoughnutDraw;
            timeline.Draw -= OnTimelineDraw;
        }
    }

    private async Task VerifyInteractionContractsAsync()
    {
        await WaitForAsync(() => FindDescendant<TextBlock>(Doughnut, label => label.Text == "Capacity") is not null);
        if (ChartMotion.GetIsEnabled(Line) || ChartSelection.GetMode(Line) != ListViewSelectionMode.Extended
            || ChartSelection.GetUnit(Line) != ChartSelectionUnit.DataPoint)
        {
            throw new InvalidOperationException("The XAML interaction and reduced motion options did not apply.");
        }

        var old = Line.Data;
        var trace = new LineChartSeries("Samples",
            [new LineChartPoint(0, 42) { Key = "begin" }, new LineChartPoint(1, null), new LineChartPoint(2, 50) { Key = "end" }])
        {
            Key = "series",
            Appearance = new ChartAppearance { MarkerShape = ChartMarkerShape.Diamond, MarkerSize = 10 },
        };
        Line.Data = new LineChartData([trace]);
        var model = ChartSelection.GetModel(Line);
        var count = 0;
        void Changed(object? sender, ChartSelectionChangedEventArgs args) => count += args.AddedItems.Count == 2 ? 1 : 100;
        model.SelectionChanged += Changed;
        if (!ChartSelection.TrySelectPointsByIndex(Line, [(0, 0), (0, 2), (0, 2)]) || count != 1
            || ChartSelection.GetSelectedPoint(Line) is not { Key: "end", Index: 2, Context.Value: 50 }
            || ChartSelection.TrySelectPointsByIndex(Line, [(0, 1)]) || model.SelectedItems.Count != 2 || ChartSelection.GetSelectedIndex(Line) != -1)
        {
            throw new InvalidOperationException("Keyed point selection must skip gaps and commit atomically.");
        }

        model.SelectionChanged -= Changed;
        if (!ChartSelection.TrySelectPoint(Line, "series", "end")
            || !ChartSelection.TrySelectPointsByKey(Line, ("series", "begin"), ("series", "end"))
            || !ChartSelection.TrySelectSeriesByKey(Line, "series") || ChartSelection.GetUnit(Line) != ChartSelectionUnit.DataPoint)
        {
            throw new InvalidOperationException("Restoring by key changed the configured input unit.");
        }

        var gauge = new RadialGauge { BandsSource = [new(0, 100, SeriesColor, null, new() { Key = "normal", Appearance = new() })] };
        if (!ChartSelection.TrySelectSeriesByKey(gauge, "normal") || ChartSelection.GetSelectedIndex(gauge) != 1)
        {
            throw new InvalidOperationException("Gauge band metadata did not survive the XAML build.");
        }

        ChartSelection.Clear(Line);
        Line.Data = old;
        ChartPalette.SetAppearanceSelector(Bars, point => point.Value > 30
            ? new ChartAppearance { FillColor = SeriesColor, FillOpacity = 0.6, StrokeMode = ChartStrokeMode.Contrast } : null);
        await WaitForAsync(() => FindDescendant<Border>(Bars, mark => mark.Background is SolidColorBrush brush
            && brush.Color == SeriesColor && Math.Abs(brush.Opacity - 0.6) < 0.01 && mark.BorderBrush is not null) is not null);
        ChartPalette.SetAppearanceSelector(Bars, null);
        if (!ChartSeriesVisibility.SetVisible(Bars, 1, false) || ChartSeriesVisibility.IsVisible(Bars, 1)
            || !ChartSeriesVisibility.SetVisible(Bars, 1, true))
        {
            throw new InvalidOperationException("Series visibility did not round-trip.");
        }
    }

    private async Task VerifyGradientPalettesAsync()
    {
        var originalTheme = Bars.RequestedTheme;
        var originalPalette = ChartPalette.GetColors(Bars);
        var originalLinePalette = ChartPalette.GetColors(Line);
        var originalAreaFill = Line.ShowAreaFill;
        try
        {
            Line.ShowAreaFill = true;
            ChartPalette.SetOutlineBrush(Bars, new SolidColorBrush(SeriesColor));
            ChartPalette.SetOutlineThickness(Bars, 2);
            ChartPalette.SetColors(Line, ChartPalette.Papaya);
            await WaitForAsync(() => FindDescendant<Microsoft.UI.Xaml.Shapes.Path>(Line,
                path => path.Fill is LinearGradientBrush fill && fill.GradientStops.Count == 2
                    && fill.GradientStops[0].Color.A > fill.GradientStops[1].Color.A) is not null);
            ChartPalette.SetColors(Bars, ChartPalette.Sunset);
            await CheckAsync(ElementTheme.Light, 0xE66E21, 0xC04A13);
            await CheckAsync(ElementTheme.Dark, 0xFFB66B, 0xF37A32);
            ChartPalette.SetColors(Bars, ChartPalette.Papaya);
            await CheckAsync(ElementTheme.Dark, 0xFF9892, 0xF7537A);
            await CheckAsync(ElementTheme.Light, 0xF25B67, 0xCE305D);
            ChartPalette.SetIsOutlineOnly(Bars, true);
            await WaitForAsync(() => FindDescendant<Border>(
                Bars, bar => bar.Background is null && bar.BorderBrush is LinearGradientBrush && bar.BorderThickness.Left == 2) is not null);
        }
        finally
        {
            ChartPalette.SetColors(Line, originalLinePalette);
            Line.ShowAreaFill = originalAreaFill;
            ChartPalette.SetColors(Bars, originalPalette);
            ChartPalette.SetIsOutlineOnly(Bars, false);
            ChartPalette.SetOutlineBrush(Bars, null);
            ChartPalette.SetOutlineThickness(Bars, 1);
            Bars.RequestedTheme = originalTheme;
        }

        Task CheckAsync(ElementTheme theme, uint start, uint end)
        {
            Bars.RequestedTheme = theme;
            return WaitForAsync(() => Bars.ActualTheme == theme && FindDescendant<Border>(
                Bars, bar => bar.Background is LinearGradientBrush brush
                              && bar.BorderBrush is SolidColorBrush outline && outline.Color == SeriesColor
                              && bar.BorderThickness.Left == 2
                             && brush.GradientStops.Count == 2
                             && brush.GradientStops[0].Color == Rgb(start)
                             && brush.GradientStops[1].Color == Rgb(end)) is not null);
        }

        static Color Rgb(uint rgb) => Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
    }

    private async Task VerifyLegendAfterMoveAsync()
    {
        var panel = (StackPanel)Content;
        var index = panel.Children.IndexOf(DetachedLegend);
        var unloaded = false;
        DetachedLegend.Unloaded += (_, _) => unloaded = true;
        panel.Children.RemoveAt(index);
        panel.Children.Insert(index, DetachedLegend);
        panel.UpdateLayout();
        await WaitForAsync(() => unloaded && DetachedLegend.IsLoaded);
        if (FindDescendant<ScrollViewer>(DetachedLegend, view => view.Name == "PART_ScrollViewer")?.Content is null)
        {
            throw new InvalidOperationException("Moving the legend disconnected it from the chart.");
        }
    }

    private void VerifyLocalizedAutomationNames()
    {
        var scroll = FindDescendant<ScrollViewer>(DetachedLegend, view => view.Name == "PART_ScrollViewer")
                     ?? throw new InvalidOperationException("The detached legend did not load.");
        var slices = FindDescendant<ScrollViewer>(Doughnut, view => view.Name == "PART_Legend")
                     ?? throw new InvalidOperationException("The slice legend did not load.");
        var bar = FindDescendant<Border>(
                      Bars, item => AutomationProperties.GetName(item).StartsWith("Memory, Used:", StringComparison.Ordinal))
                  ?? throw new InvalidOperationException("The rendered bar did not have its initial description.");
        var originalLoader = ToolkitLocalization.StringResourceLoader;
        var loader = new ChartStringLoader();
        try
        {
            ToolkitLocalization.StringResourceLoader = loader;
            CheckNames("First");
            loader.Language = "Second";
            ToolkitLocalization.InvalidateStringResources();
            CheckNames("Second");

            AutomationProperties.SetName(scroll, "My legend");
            ToolkitLocalization.InvalidateStringResources();
            if (AutomationProperties.GetName(scroll) != "My legend")
            {
                throw new InvalidOperationException("A resource refresh replaced the explicit legend name.");
            }
        }
        finally
        {
            ToolkitLocalization.StringResourceLoader = originalLoader;
        }

        void CheckNames(string language)
        {
            if (AutomationProperties.GetName(scroll) != language + " legend"
                || AutomationProperties.GetName(slices) != language + " slices"
                || !AutomationProperties.GetName(bar).StartsWith(language + " Used / Memory / 42", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Existing legend and bar automation names did not follow the language change.");
            }
        }
    }

    private void VerifyLocalizedDateTicks()
    {
        var previousCulture = CultureInfo.CurrentCulture;
        var previousLoader = ToolkitLocalization.StringResourceLoader;
        var previousData = Line.Data;
        var start = new DateTimeOffset(2100, 1, 1, 12, 0, 0, TimeSpan.Zero);
        try
        {
            var culture = new CultureInfo("ar-SA", useUserOverride: false);
            culture.DateTimeFormat.Calendar = new UmAlQuraCalendar();
            culture.DateTimeFormat.TimeSeparator = "~";
            CultureInfo.CurrentCulture = culture;
            Line.Data = new LineChartData([new("Series", [new(start, 1), new(start.AddHours(1), 2)])]);
            var loader = new ChartStringLoader();
            ToolkitLocalization.StringResourceLoader = loader;
            CheckTick("First 2100-01-01");
            loader.Language = "Second";
            ToolkitLocalization.InvalidateStringResources();
            CheckTick("Second 2100-01-01");

            const string timeOnly = "'day' HH:mm tt";
            Line.XValueFormat = timeOnly;
            CheckTick(start.ToString(timeOnly, culture));
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
            Line.XValueFormat = null;
            Line.Data = previousData;
            ToolkitLocalization.StringResourceLoader = previousLoader;
        }

        void CheckTick(string expected)
        {
            if (FindDescendant<TextBlock>(Line, label => label.Text == expected) is null)
            {
                throw new InvalidOperationException("Missing visible time-axis label: " + expected);
            }
        }
    }

    private sealed class ChartStringLoader : IStringResourceLoader
    {
        public string Language { get; set; } = "First";

        public string? GetString(string catalogName, string key) => key switch
        {
            "ChartLegendName" => Language + " legend",
            "SliceLegendName" => Language + " slices",
            "MinuteTickFormat" => "'" + Language + "' yyyy-MM-dd",
            "BarDescriptionFormat" => Language + " {1} / {0} / {2}",
            _ => null,
        };
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(50);
        }

        throw new InvalidOperationException("The chart templates did not load.");
    }

    private static T? FindDescendant<T>(DependencyObject element, Func<T, bool>? matches = null)
        where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(element); index++)
        {
            var child = VisualTreeHelper.GetChild(element, index);
            if (child is T result && (matches is null || matches(result)))
            {
                return result;
            }

            if (FindDescendant(child, matches) is { } descendant)
            {
                return descendant;
            }
        }

        return null;
    }
}
