// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI.ViewManagement;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace JPSoftworks.DesktopToolkit.Charts;

internal sealed class FlowChartPresenter
{
    private readonly Control _owner;
    private readonly Canvas _plot;
    private readonly ChartMark _labels;
    private readonly Action<FlowChartPresenter, Rect> _draw;
    private readonly ChartInspectorPresenter _inspector;
    private readonly AccessibilitySettings _accessibility = new();
    private readonly UISettings _settings = new();
    private readonly List<Mark> _marks = [];
    private readonly ChartLegendHighlight _seriesHighlight = new();
    private Func<Point, int>? _ribbonAt;
    private int _highlighted = -1;
    private ChartShapeLayer? _ribbonLayer;
    private SankeyRibbonShape[]? _ribbons;
    private readonly List<Path> _nodePaths = [];
    private int _nodeCount;
    private SankeyLayout? _layout;
    private LayoutKey? _layoutKey;
    private ChartDataPoint?[] _linkPoints = [];
    private ChartDataPoint?[] _nodePoints = [];
    private string? _linkFormat;

    private readonly record struct LayoutKey(
        SankeyChartData Data, Rect Bounds, double Width, double Spacing, SankeyFeedbackLinkPlacement Placement);

    public bool HighContrast => this._accessibility.HighContrast;

    public FlowChartPresenter(Control owner, Canvas plot, Popup? popup, Action<FlowChartPresenter, Rect> draw)
    {
        this._owner = owner;
        this._seriesHighlight.Owner = owner;
        this._plot = plot;
        this._labels = new ChartMark(plot, owner);
        this._draw = draw;
        this._inspector = new(
            owner, plot, popup, () => this._marks.Count, this.HitTest, index => this._marks[index].Inspection, this.Highlight,
            readContext: index => [this.ReadPoint(index)],
            series: new(
                owner, this.SeriesCount, this.HighlightSeries, (hit, point) => this._ribbonAt?.Invoke(point) ?? this._marks[hit].Series,
                pointAt: owner is SankeyChart ? (hit, _) => this.PointAt(hit) : null),
            linkedIndex: owner is SankeyChart ? this.FindMark : null);
        this._plot.SizeChanged += this.OnSizeChanged;
    }

    public static void ObserveAppearance(Control owner, Action render)
    {
        WinUIResourceStrings.ObserveChanges(owner, render);
        owner.ActualThemeChanged += (_, _) => render();
        ChartPalette.RegisterCallbacks(owner, OnChanged);
        owner.RegisterPropertyChangedCallback(Control.ForegroundProperty, OnChanged);
        owner.RegisterPropertyChangedCallback(Control.FontFamilyProperty, OnChanged);
        owner.RegisterPropertyChangedCallback(Control.FontSizeProperty, OnChanged);

        void OnChanged(DependencyObject sender, DependencyProperty property)
        {
            render();
        }
    }

    public void Detach()
    {
        this._plot.SizeChanged -= this.OnSizeChanged;
        this._inspector.Detach();
    }

    public void ClearInspection()
    {
        this._inspector.Clear();
    }

    private ChartDataPoint ReadPoint(int index)
    {
        var mark = this._marks[index];
        return mark.Point ?? StagePoint(mark.Value);
    }

    private static ChartDataPoint StagePoint(ChartContextValue value)
    {
        return new(ChartDataPointKind.FunnelStage, value, value.CategoryIndex, null, (value.Item as FunnelChartStage)?.Key);
    }

    private ChartDataPoint? PointAt(int index)
    {
        return (uint)index < (uint)this._marks.Count ? this._marks[index].Point : null;
    }

    private int FindMark(ChartDataPoint point)
    {
        // Node and link keys have separate namespaces. Unkeyed links retain their source index.
        return this._marks.FindIndex(mark => mark.Point is { } candidate
                                             && candidate.Kind == point.Kind
                                             && (point.Key is null
                                                 ? candidate.Index == point.Index
                                                 : candidate.Key == point.Key && candidate.SourceKey == point.SourceKey));
    }

    public void Render()
    {
        var focused = this.PointAt(this._inspector.FocusedIndex);
        this._plot.Children.Clear();
        this._marks.Clear();
        this._labels.Reset();
        this._seriesHighlight.ClearMarks();
        this._ribbonAt = null;
        this._highlighted = -1;
        this._nodeCount = 0;
        if (this._layoutKey is { } key && (this._owner is not SankeyChart chart || chart.EffectiveData != key.Data
            || ChartRendering.GetPreference(chart) == ChartRenderingPreference.PreferMemory))
        {
            this._layoutKey = null;
            this._layout = null;
            this._nodePoints = [];
            this._linkPoints = [];
        }

        var bounds = new Rect(0, 0, this._plot.ActualWidth, this._plot.ActualHeight);
        this._plot.Clip = new RectangleGeometry { Rect = bounds };
        if (bounds.Width > 8 && bounds.Height > 8)
        {
            this._draw(this, bounds);
        }

        this._nodePaths.RemoveRange(this._nodeCount, this._nodePaths.Count - this._nodeCount);
        if (this._ribbonLayer is { Host.Parent: null })
        {
            this._ribbons = null;
            this._ribbonLayer = null;
        }

        if (this._marks.Count == 0)
        {
            this._inspector.Clear();
        }
        else
        {
            this._inspector.Refresh(focused is null ? null : this.FindMark(focused));
        }
    }

    public Brush Fill(int index, ChartBrush? fill, Brush? brush, ChartAppearance? appearance = null, string? key = null)
    {
        if (this._accessibility.HighContrast)
        {
            return new SolidColorBrush(this._settings.UIElementColor(UIElementType.Highlight));
        }

        var style = ChartPalette.Resolve(this._owner, appearance);
        var palette = style.Palette ?? ChartPalette.GetEffectiveColors(this._owner);
        var theme = this._owner.ActualTheme;
        return fill?.CreateBrush(palette, theme) ?? brush
               ?? style.CreateBrush(palette, ChartPalette.Slot(this._owner, key, index), theme, horizontal: true);
    }

    private Interior? AddInterior(Path path, int series, ChartAppearance? appearance = null)
    {
        var multiplier = ChartPalette.Resolve(this._owner, appearance).FillOpacity;
        if (path.Fill is null || this._accessibility.HighContrast || multiplier is not < 1)
        {
            return null;
        }

        var interior = new Path
        {
            Data = ChartGeometry.Copy(path.Data), Fill = path.Fill, Opacity = path.Opacity * multiplier.Value, IsHitTestVisible = false,
        };
        path.Fill = null;
        this._seriesHighlight.Add(interior, series);
        this._plot.Children.Add(interior);
        return new Interior(interior, multiplier.Value);
    }

    public SankeyLayout Layout(SankeyChartData data, Rect bounds, double width, double spacing, SankeyFeedbackLinkPlacement placement)
    {
        if (ChartRendering.GetPreference(this._owner) == ChartRenderingPreference.PreferMemory)
        {
            return SankeyLayout.Create(data, bounds, width, spacing, placement);
        }

        var format = WinUIResourceStrings.Get("SankeyLinkFormat");
        if (this._layoutKey?.Data != data)
        {
            this._nodePoints = new ChartDataPoint?[data.Nodes.Count];
            this._linkPoints = new ChartDataPoint?[data.Links.Count];
        }
        else if (format != this._linkFormat)
        {
            Array.Clear(this._linkPoints);
        }

        this._linkFormat = format;
        var key = new LayoutKey(data, bounds, width, spacing, placement);
        if (key != this._layoutKey)
        {
            this._layout = SankeyLayout.Create(data, bounds, width, spacing, placement);
            this._layoutKey = key;
        }

        return this._layout!;
    }

    public ChartDataPoint LinkPoint(SankeyChartData data, SankeyChartData.IndexedLink edge) =>
        this._linkPoints.Length == 0 ? data.LinkPoint(edge) : this._linkPoints[edge.Index] ??= data.LinkPoint(edge);

    public ChartDataPoint? NodePoint(SankeyChartData data, int index) =>
        this._nodePoints.Length == 0 ? data.NodePoint(index) : this._nodePoints[index] ??= data.NodePoint(index);

    [WinRT.DynamicWindowsRuntimeCast(typeof(RectangleGeometry))]
    public Path PrepareNode(Rect bounds)
    {
        if (this._nodeCount == this._nodePaths.Count)
        {
            this._nodePaths.Add(new Path { Data = new RectangleGeometry() });
        }

        var path = this._nodePaths[this._nodeCount++];
        ((RectangleGeometry)path.Data).Rect = bounds;
        path.Stroke = null;
        path.StrokeThickness = 0;
        return path;
    }

    public SankeyRibbonShape[] PrepareRibbons(int count)
    {
        if (this._ribbonLayer is not null && this._ribbons?.Length == count)
        {
            this._ribbonLayer.Attach(this._plot);
            return this._ribbons;
        }

        this._ribbonLayer = new ChartShapeLayer(this._plot);
        this._ribbons = new SankeyRibbonShape[count];
        for (var i = 0; i < count; i++)
        {
            this._ribbons[i] = new SankeyRibbonShape(this._ribbonLayer);
        }

        return this._ribbons;
    }

    public void AddMark(
        Geometry geometry,
        Rect bounds,
        Brush fill,
        ChartInspectionItem inspection,
        ChartContextValue value,
        double opacity = 1,
        Func<Point, bool>? contains = null,
        int series = -1,
        Brush? fadedFill = null,
        ChartDataPoint? point = null,
        bool? selected = null,
        SankeyRibbonShape? ribbon = null,
        Path? node = null)
    {
        var path = ribbon?.Overlay ?? node ?? new Path { Data = geometry };
        if (ribbon is null)
        {
            path.Fill = fill;
        }

        path.Opacity = opacity;
        var hollow = false;
        Interior? interior = null;
        if (ribbon is not null)
        {
            // Keep the named element and its bounds for automation. Only hover needs the XAML curve.
            this._seriesHighlight.Add(path, series);
            ribbon.SetOpacity(path.Opacity);
        }
        else if (series >= 0)
        {
            ChartPalette.ApplyOutline(this._owner, path, this._accessibility.HighContrast);
            ChartSelection.ApplyOutline(this._owner, path, series, this._accessibility.HighContrast);
            hollow = path.Fill is null;
            if (!hollow && fadedFill is not null)
            {
                path.Fill = fadedFill;
                path.Opacity = opacity = 1;
            }

            var effect = ChartSelection.GetSelectionEffect(this._owner);
            if (selected == true && (effect & (ChartSelectionEffect.Emphasize | ChartSelectionEffect.Outline)) != 0)
            {
                ChartSelection.ApplyStroke(
                    this._owner, path, ChartSelection.SelectionBrush(this._owner, this.HighContrast), 2, this.HighContrast);
            }
            else if (selected == false && (effect & ChartSelectionEffect.DimOthers) != 0)
            {
                path.Opacity = opacity *= 0.35;
            }

            interior = this.AddInterior(path, series);
            this._seriesHighlight.Add(path, series);
        }

        var description = ChartFormatting.Automation(this._owner)?.Invoke(point ?? StagePoint(value), inspection.Text);
        AutomationProperties.SetName(path, description ?? inspection.Text);
        this._marks.Add(
            new Mark(
                path, bounds, inspection, value, opacity, contains, series, hollow, path.Stroke, path.StrokeThickness, interior, point, ribbon));
        this._plot.Children.Add(path);
    }

    public void HighlightSeries(int index)
    {
        this._seriesHighlight.Select(index);
        foreach (var mark in this._marks)
        {
            mark.Ribbon?.SetOpacity(mark.Path.Opacity);
        }
    }

    public void SetRibbonHitTest(Func<Point, int> ribbonAt)
    {
        this._ribbonAt = ribbonAt;
    }

    private int SeriesCount()
    {
        return this._owner switch
        {
            SankeyChart { EffectiveData: { } data } => data.Nodes.Count,
            FunnelChart { EffectiveData: { } data, Presentation: FunnelChartPresentation.Flow } => Math.Max(1, data.Series.Count),
            FunnelChart { EffectiveData: { } data } => data.Stages.Count,
            _ => 0,
        };
    }

    public void AddSeriesShape(Geometry geometry, Brush fill, int index, ChartAppearance? appearance)
    {
        var path = new Path { Data = geometry, Fill = fill, IsHitTestVisible = false };
        ChartPalette.ApplyOutline(this._owner, path, this._accessibility.HighContrast);
        ChartSelection.ApplyOutline(this._owner, path, index, this._accessibility.HighContrast);
        AutomationProperties.SetAccessibilityView(path, AccessibilityView.Raw);
        this.AddInterior(path, index, appearance);
        this._seriesHighlight.Add(path, index);
        this._plot.Children.Add(path);
    }

    public void AddDataLabel(
        ChartLabel labels,
        Rect mark,
        Rect bounds,
        string? text,
        Brush? fill,
        ChartLabelPosition preferred = ChartLabelPosition.Center,
        bool inside = false)
    {
        this._labels.Label(
            labels, mark, bounds, text, preferred: preferred, inside: inside,
            fill: this.HighContrast || ChartPalette.GetHollowWidth(this._owner, false) > 0 ? null : fill);
    }

    public void AddLabel(
        string text,
        double left,
        double centerY,
        double width,
        TextAlignment alignment,
        double fontSize,
        int lines = 1,
        bool backdrop = false,
        double availableHeight = double.PositiveInfinity,
        ChartLabel? options = null)
    {
        if (width <= 0 || (backdrop && width < fontSize + 8))
        {
            return;
        }

        var label = new TextBlock
        {
            Text = text,
            MaxWidth = width,
            TextAlignment = alignment,
            Padding = backdrop ? new Thickness(4, 1, 4, 2) : default,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = lines,
            Foreground = !this.HighContrast && options?.TextColor is { } color ? new SolidColorBrush(color) : this._owner.Foreground,
            FontFamily = this._owner.FontFamily,
            FontSize = fontSize,
            IsHitTestVisible = false,
        };
        AutomationProperties.SetAccessibilityView(label, AccessibilityView.Raw);
        label.Measure(new Size(width, double.PositiveInfinity));
        var size = label.DesiredSize;
        if (size.Height > availableHeight)
        {
            return;
        }

        var x = alignment switch
        {
            TextAlignment.Right => left + width - size.Width,
            TextAlignment.Center => left + (width - size.Width) / 2,
            _ => left,
        };
        var top = centerY - size.Height / 2;
        if (backdrop)
        {
            var surface = new Border
            {
                Background = this.HighContrast
                    ? new SolidColorBrush(this._settings.UIElementColor(UIElementType.Window))
                    : new SolidColorBrush(HierarchyChartPalette.Surface(this._owner.ActualTheme)) { Opacity = 0.82 },
                Width = size.Width,
                Height = size.Height,
                CornerRadius = new CornerRadius(3),
                IsHitTestVisible = false,
            };
            AutomationProperties.SetAccessibilityView(surface, AccessibilityView.Raw);
            Canvas.SetLeft(surface, x);
            Canvas.SetTop(surface, top);
            this._plot.Children.Add(surface);
        }

        Canvas.SetLeft(label, x);
        Canvas.SetTop(label, top);
        this._labels.Reserve(new Rect(x, top, size.Width, size.Height));
        this._plot.Children.Add(label);
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs args)
    {
        this.Render();
    }

    private int HitTest(Point point)
    {
        for (var index = this._marks.Count - 1; index >= 0; index--)
        {
            var mark = this._marks[index];
            if (mark.Bounds.Contains(point) && (mark.Contains is null || mark.Contains(point)))
            {
                return index;
            }
        }

        return -1;
    }

    private void Highlight(int index)
    {
        if (this._highlighted >= 0)
        {
            var previous = this._marks[this._highlighted];
            previous.Path.Stroke = previous.Stroke;
            previous.Path.StrokeThickness = previous.StrokeThickness;
            previous.SetHighlight(false, previous.Series < 0 ? 1 : this._seriesHighlight.GetOpacity(previous.Series));
        }

        this._highlighted = (uint)index < (uint)this._marks.Count ? index : -1;
        if (this._highlighted >= 0)
        {
            var mark = this._marks[this._highlighted];
            mark.Path.Stroke = mark.Hollow ? mark.Stroke : this._owner.Foreground;
            mark.Path.StrokeThickness = mark.Hollow ? mark.StrokeThickness + 1 : 1.5;
            mark.SetHighlight(true, 1);
        }
    }

    private readonly record struct Interior(Path Path, double Opacity);

    private sealed record Mark(
        Path Path,
        Rect Bounds,
        ChartInspectionItem Inspection,
        ChartContextValue Value,
        double Opacity,
        Func<Point, bool>? Contains,
        int Series,
        bool Hollow,
        Brush? Stroke,
        double StrokeThickness,
        Interior? Interior,
        ChartDataPoint? Point,
        SankeyRibbonShape? Ribbon)
    {
        public void SetHighlight(bool active, double multiplier)
        {
            this.Path.Opacity = active && this.Point is null ? 1 : this.Opacity * multiplier;
            if (this.Ribbon is { } ribbon)
            {
                ribbon.SetOpacity(this.Path.Opacity);
                this.Path.Data = active ? SankeyChartRenderer.CreateRibbon(ribbon.Ribbon) : ribbon.Bounds;
            }

            if (this.Interior is { } interior)
            {
                interior.Path.Opacity = this.Path.Opacity * interior.Opacity;
            }
        }
    }
}

internal sealed partial class FlowChartAutomationPeer(Control owner, string className, string nameResourceKey)
    : FrameworkElementAutomationPeer(owner)
{
    protected override string GetClassNameCore()
    {
        return className;
    }

    protected override AutomationControlType GetAutomationControlTypeCore()
    {
        return AutomationControlType.Group;
    }

    protected override string GetNameCore()
    {
        var label = base.GetNameCore();
        return string.IsNullOrWhiteSpace(label) ? WinUIResourceStrings.Get(nameResourceKey) : label;
    }
}
