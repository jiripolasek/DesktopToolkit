// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI.ViewManagement;

namespace JPSoftworks.DesktopToolkit.Charts;

internal sealed class BarChartPresenter
{
    private readonly BarChart _owner;
    private readonly Canvas _plot;
    private readonly ChartMark _markLabels;
    private readonly ChartLegendHost? _legend;
    private readonly ChartInspectorPresenter _inspector;
    private readonly ChartPixelSnap _pixels;
    private readonly Canvas _selection = new() { IsHitTestVisible = false };
    private readonly List<BarMark> _marks = [];
    private IReadOnlyList<string>? _measuredCategories;
    private CategoryFont _categoryFont;
    private Size _categorySize;

    private readonly record struct CategoryFont(
        FontFamily Family, double Size, double TextScale, double PixelScale, string Language, FlowDirection Direction);
    private readonly Dictionary<(int Series, int Side), ChartShapeLayer> _layers = [];
    private readonly AccessibilitySettings _accessibility = new();
    private readonly UISettings _uiSettings = new();
    private int _highlightedLegendSeries = -1;
    private int[][]? _groups;
    private int[] _groupByMark = [];
    private int _hoveredMark = -1;
    private Brush? _outline;

    public BarChartPresenter(BarChart owner, Canvas plot, Panel? legend, Popup? popup, TextBlock? details)
    {
        this._owner = owner;
        this._plot = plot;
        this._markLabels = new ChartMark(plot, owner);
        this._legend = legend is null ? null : new ChartLegendHost(owner, legend);
        this._inspector = new ChartInspectorPresenter(
            owner, plot, popup, () => this._groups?.Length ?? this._marks.Count, this.HitTest, this.ReadSelection, this.HighlightSelection,
            details, readContext: this.ReadContext, series: new(
                owner, () => owner.EffectiveData?.Series.Count ?? 0, this.HighlightLegendSeries,
                (_, _) => this._marks[this._hoveredMark].Series, (hit, pointer) =>
                {
                    var mark = this._marks[pointer.HasValue ? this._hoveredMark : this._groups?[hit][0] ?? hit];
                    return ChartDataPoint.At(owner, mark.Series, mark.Category);
                }), linkedIndex: this.LinkedIndex);
        this._pixels = new ChartPixelSnap(plot, this.Render);
        this._plot.SizeChanged += this.OnPlotSizeChanged;
    }

    public void Detach()
    {
        this._inspector.Detach();
        this._pixels.Detach();
        this._plot.SizeChanged -= this.OnPlotSizeChanged;
    }

    private void OnPlotSizeChanged(object sender, SizeChangedEventArgs e)
    {
        this.Render();
    }

    public void Render()
    {
        var selectedIndex = this._inspector.FocusedIndex;
        BarIdentity? selected = selectedIndex >= 0 ? this.GetInspectionIdentity(selectedIndex) : null;
        var previous = this._marks.ToDictionary(static mark => mark.Identity.VisualKey);
        this._markLabels.Reset();
        this._plot.Children.Clear();
        this._selection.Children.Clear();
        this._marks.Clear();
        this._groups = null;

        var data = this._owner.EffectiveData;
        if (data is null || data.Categories.Count == 0 || data.Series.Count == 0)
        {
            this._layers.Clear();
            this._measuredCategories = null;
            this.RebuildLegend(null, []);
            this.ClearInspection();
            return;
        }

        var highContrast = this._accessibility.HighContrast;
        var palette = ChartPalette.GetEffectiveColors(this._owner);
        var theme = this._owner.ActualTheme;
        var horizontal = this._owner.Orientation == Orientation.Horizontal;
        var brushes = new Brush[data.Series.Count];
        for (var index = 0; index < brushes.Length; index++)
        {
            var series = data.Series[index];
            var style = ChartPalette.Resolve(this._owner, series.Appearance);
            brushes[index] = highContrast
                ? new SolidColorBrush(this._uiSettings.UIElementColor(index % 2 == 0 ? UIElementType.Highlight : UIElementType.WindowText))
                : series.Fill?.CreateBrush(style.Palette ?? palette, theme)
                  ?? series.Brush ?? style.CreateBrush(palette, ChartPalette.Slot(this._owner, series.Key, index), theme, horizontal);
        }

        this._outline = highContrast
            ? new SolidColorBrush(this._uiSettings.UIElementColor(UIElementType.WindowText))
            : this._owner.Foreground;
        this.RebuildLegend(data, brushes);

        var width = this._plot.ActualWidth;
        var height = this._plot.ActualHeight;
        if (width <= 2 || height <= 2)
        {
            this.ClearInspection();
            return;
        }

        this._plot.Clip = new RectangleGeometry { Rect = new Rect(0, 0, width, height) };
        var mode = this._owner.Mode;
        var percent = mode == BarChartMode.Stacked100;
        var visible = ChartSeriesVisibility.VisibleIndices(this._owner, data.Series.Count);
        var segments = BarChartSegments.CreateVisible(data, mode, visible);
        var axisLength = horizontal ? width : height;
        var valueAxis = this._owner.EffectiveValueAxis;
        var categoryAxis = this._owner.EffectiveCategoryAxis;
        var scale = percent
            ? ChartScale.Percent
            : ChartScale.ForBars(
                segments.Minimum, segments.Maximum, valueAxis?.Minimum ?? this._owner.Minimum, valueAxis?.Maximum ?? this._owner.Maximum,
                (int)Math.Clamp(axisLength / 52, 2, 6), valueAxis?.BoundsMode ?? ChartAxisBoundsMode.Automatic);
        var presentation = ChartAxisAppearance.GetPresentation(this._owner);
        var showLabels = presentation != ChartAxisPresentation.Hidden;
        var showLines = presentation == ChartAxisPresentation.Standard;
        var showGrid = showLines && (valueAxis?.ShowGridLines ?? this._owner.GridLineVisibility != ChartGridLineVisibility.Collapsed);
        var showBaseline = showLines && valueAxis?.ShowAxisLine != false && scale.Ticks.Contains(0d);
        var tickLabels = !showLabels || valueAxis?.ShowLabels == false
            ? []
            : scale.Ticks.Select(value => this.MeasureLabel(
                    valueAxis?.TickFormatter?.Invoke(value)
                    ?? (percent
                        ? value.ToString("P0", CultureInfo.CurrentCulture)
                        : ChartInspectorPresenter.FormatValue(value, valueAxis?.TickLabelFormat ?? this._owner.ValueFormat, "G4")),
                    valueAxis))
                .ToArray();
        var categories = showLabels && categoryAxis?.ShowLabels != false ? data.Categories : null;
        var categorySize = categories is null ? default : this.MeasureCategories(categories);
        var tickHeight = tickLabels.Select(label => label.DesiredSize.Height).DefaultIfEmpty().Max();
        var textHeight = Math.Max(tickHeight, categorySize.Height);
        var tickWidth = Math.Min(tickLabels.Select(label => label.DesiredSize.Width).DefaultIfEmpty().Max(), width * 0.24);
        var categoryWidth = Math.Min(categorySize.Width, width * 0.32);
        var fullPlot = tickLabels.Length == 0 && categories is null && !showBaseline && !showGrid;
        var left = (horizontal ? Math.Max(categoryWidth, tickWidth / 2) : tickWidth)
                   + (tickLabels.Length > 0 || (horizontal && categories is not null) ? 8 : 2);
        var right = width - (horizontal ? tickWidth / 2 + 2 : 4);
        var top = horizontal ? 4 : (tickLabels.Length > 0 ? textHeight / 2 : 0) + 2;
        var hasBottomLabels = horizontal ? tickLabels.Length > 0 : categories is not null;
        var bottom = height - (hasBottomLabels ? textHeight + 8 : (horizontal ? 0 : tickHeight / 2) + 2);
        if (right - left < 1 || bottom - top < 1)
        {
            this.ClearInspection();
            return;
        }

        var bounds = fullPlot ? new Rect(0, 0, width, height) : new Rect(left, top, right - left, bottom - top);
        var layout = PlotLayout.Create(
            horizontal, bounds, data.Categories.Count, Math.Max(1, visible.Length), mode, this._owner.BarSpacing);
        ChartReferenceBand.Draw(this._plot, this._owner, bounds, scale, valueAxis, horizontal, highContrast);
        this.DrawValueAxis(layout, scale, tickLabels, tickWidth, textHeight, showGrid, showBaseline);
        if (categories is not null)
        {
            this.DrawCategoryLabels(layout, categories, categoryAxis, categorySize.Width, categoryWidth, textHeight);
        }

        this.DrawBars(data, segments.Items, layout, scale, brushes, highContrast, showBaseline, previous);
        this.DrawSelectedSeries(highContrast);
        ChartReferenceLineRenderer.Draw(
            this._owner, this._plot, bounds, scale, valueAxis?.ReferenceLines, horizontal,
            highContrast ? this._outline : this._owner.Foreground, this._owner.FontFamily, highContrast);
        this._plot.Children.Add(this._selection);
        this.BuildInspectionGroups();
        var restored = -1;
        if (selected is BarIdentity identity)
        {
            var count = this._groups?.Length ?? this._marks.Count;
            for (var index = 0; index < count; index++)
            {
                if (this.GetInspectionIdentity(index) == identity)
                {
                    restored = index;
                    break;
                }
            }
        }

        this._inspector.Refresh(restored);
    }

    private void DrawSelectedSeries(bool highContrast)
    {
        var outlines = new Canvas { IsHitTestVisible = false };
        var brush = ChartSelection.SelectionBrush(this._owner, highContrast);
        var pen = ChartSelection.Pen(this._owner, highContrast);
        var backdrop = highContrast ? new SolidColorBrush(this._uiSettings.UIElementColor(UIElementType.Window)) : null;
        foreach (var mark in this._marks)
        {
            if (!ChartSelection.Marked(this._owner, mark.Series, mark.Category)
                && !ChartSelection.IsEmphasized(this._owner, mark.Series)
                && !ChartSelection.IsOutlined(this._owner, mark.Series))
            {
                continue;
            }

            var inset = mark.Fill is null ? ChartBorder.Width(mark.Visual) : 0;
            var bounds = mark.Bounds;
            var offset = Math.Min(inset, Math.Max(0, Math.Min(bounds.Width, bounds.Height) / 2 - 1));
            var outline = new Border
            {
                Width = bounds.Width - 2 * offset,
                Height = bounds.Height - 2 * offset,
                BorderBrush = brush,
                BorderThickness = new Thickness(pen?.Thickness ?? 2),
                CornerRadius = ChartBorder.Inset(mark.Visual.CornerRadius, offset),
            };
            ChartBorder.ApplyPen(outline, pen);
            ChartBorder.Layout(outline, outline.Width, outline.Height);
            if (backdrop is not null)
            {
                outline.Child = new Border { BorderBrush = backdrop, BorderThickness = new Thickness(1) };
            }

            Canvas.SetLeft(outline, bounds.Left + offset);
            Canvas.SetTop(outline, bounds.Top + offset);
            outlines.Children.Add(outline);
        }

        if (outlines.Children.Count > 0)
        {
            this._plot.Children.Add(outlines);
        }
    }

    private BarIdentity GetInspectionIdentity(int index)
    {
        var mark = this._marks[this._groups is null ? index : this._groups[index][0]];
        if (this._groups is null)
        {
            return mark.Identity;
        }

        return this._owner.InspectionMode switch
        {
            BarChartInspectionMode.Category => mark.Identity with { Series = default },
            BarChartInspectionMode.Series => mark.Identity with { Category = default },
            _ => mark.Identity,
        };
    }

    public void ClearInspection()
    {
        this._inspector.Clear();
    }

    public void UpdateInspectionMode()
    {
        this.ClearInspection();
        this.BuildInspectionGroups();
    }

    private void BuildInspectionGroups()
    {
        this._hoveredMark = -1;
        var mode = this._owner.InspectionMode;
        var unit = ChartSelection.EffectiveUnit(this._owner);
        if (unit == ChartSelectionUnit.DataPoint
            || unit == ChartSelectionUnit.Category && mode == BarChartInspectionMode.Series
            || mode is not (BarChartInspectionMode.Category or BarChartInspectionMode.Series))
        {
            this._groups = null;
            this._groupByMark = [];
            return;
        }

        this._groups = Enumerable.Range(0, this._marks.Count)
            .GroupBy(index => mode == BarChartInspectionMode.Category ? this._marks[index].Category : this._marks[index].Series)
            .OrderBy(group => group.Key).Select(group => group.ToArray()).ToArray();
        this._groupByMark = new int[this._marks.Count];
        for (var group = 0; group < this._groups.Length; group++)
        {
            foreach (var mark in this._groups[group])
            {
                this._groupByMark[mark] = group;
            }
        }
    }

    private int LinkedIndex(ChartDataPoint point)
    {
        for (var index = 0; index < this._marks.Count; index++)
        {
            var mark = this._marks[index];
            if (mark.Series == point.SeriesIndex && mark.Category == point.Index)
            {
                return this._groups is null ? index : this._groupByMark[index];
            }
        }

        return -1;
    }

    private int HitTest(Point point)
    {
        this._hoveredMark = this._marks.FindIndex(mark => mark.Bounds.Contains(point));
        return this._hoveredMark >= 0 && this._groups is not null ? this._groupByMark[this._hoveredMark] : this._hoveredMark;
    }

    private ChartInspectionItem? ReadSelection(int index)
    {
        if (this._groups is null)
        {
            var mark = this._marks[index];
            return new ChartInspectionItem(
                GetAnchor(mark), (ChartInspectionRow[])[new(mark.Description, mark.Fill, mark.Visual.BorderBrush)]);
        }

        var data = this._owner.EffectiveData!;
        var group = this._groups[index];
        var first = this._marks[group[0]];
        var byCategory = this._owner.InspectionMode == BarChartInspectionMode.Category;
        var rows = new ChartInspectionRow[group.Length + 1];
        rows[0] = byCategory
            ? new(data.Categories[first.Category])
            : new(data.Series[first.Series].Name, first.Fill, first.Visual.BorderBrush);
        for (var row = 0; row < group.Length; row++)
        {
            var mark = this._marks[group[row]];
            var label = byCategory ? data.Series[mark.Series].Name : data.Categories[mark.Category];
            rows[row + 1] = new(
                WinUIResourceStrings.FormatDefault("LabelValueFormat", label, mark.ValueText), byCategory ? mark.Fill : null,
                byCategory ? mark.Visual.BorderBrush : null);
        }

        var anchor = this._hoveredMark >= 0 && this._groupByMark[this._hoveredMark] == index ? this._marks[this._hoveredMark] : first;
        return new ChartInspectionItem(GetAnchor(anchor), rows);
    }

    private void HighlightSelection(int index)
    {
        this._selection.Children.Clear();

        if (index < 0)
        {
            return;
        }

        if (this._groups is null)
        {
            this.Highlight(this._marks[index]);
            return;
        }

        foreach (var mark in this._groups[index])
        {
            this.Highlight(this._marks[mark]);
        }
    }

    private ChartDataPoint[] ReadContext(int index)
    {
        return this._groups is null ? [ReadMark(index)] : this._groups[index].Select(ReadMark).ToArray();

        ChartDataPoint ReadMark(int markIndex)
        {
            var mark = this._marks[markIndex];
            return ChartDataPoint.At(this._owner, mark.Series, mark.Category)!;
        }
    }

    private void Highlight(BarMark mark)
    {
        var bounds = mark.Bounds;
        var backdrop = this._accessibility.HighContrast
            ? new SolidColorBrush(this._uiSettings.UIElementColor(UIElementType.Window))
            : this._owner.Background;
        AddStroke(backdrop, 4);
        AddStroke(this._outline, 1.5);

        void AddStroke(Brush? brush, double thickness)
        {
            var outline = new Border
            {
                Width = bounds.Width,
                Height = bounds.Height,
                CornerRadius = mark.Visual.CornerRadius,
                BorderBrush = brush,
                BorderThickness = new Thickness(Math.Min(thickness, Math.Min(bounds.Width, bounds.Height))),
                HighContrastAdjustment = ElementHighContrastAdjustment.None,
            };
            Canvas.SetLeft(outline, bounds.Left);
            Canvas.SetTop(outline, bounds.Top);
            this._selection.Children.Add(outline);
        }
    }

    private static Point GetAnchor(BarMark mark)
    {
        return new(mark.Bounds.Right, mark.Bounds.Top + mark.Bounds.Height / 2);
    }

    private void DrawValueAxis(
        PlotLayout layout,
        ChartScale scale,
        TextBlock[] labels,
        double labelWidth,
        double textHeight,
        bool showGrid,
        bool showBaseline)
    {
        var bounds = layout.Bounds;
        var lastLabelEnd = double.NegativeInfinity;
        var baselineBrush = this._accessibility.HighContrast
            ? this._outline
            : ChartAxisAppearance.GetLineBrush(this._owner) ?? this._outline;
        var gridBrush = ChartAxisAppearance.GetGridLineBrush(this._owner) ?? this._owner.BorderBrush;
        var axisPen = this._accessibility.HighContrast ? null : ChartAxisAppearance.GetLinePen(this._owner);
        var gridPen = this._accessibility.HighContrast ? null : ChartAxisAppearance.GetGridLinePen(this._owner);
        baselineBrush = axisPen?.GetBrush(this._owner, baselineBrush ?? this._owner.Foreground) ?? baselineBrush;
        gridBrush = gridPen?.GetBrush(this._owner, gridBrush) ?? gridBrush;
        for (var index = 0; index < scale.Ticks.Count; index++)
        {
            var tick = scale.Ticks[index];
            var value = layout.ValuePosition(scale.Normalize(tick));
            var baseline = tick == 0;
            if (baseline ? showBaseline : showGrid)
            {
                var pen = baseline ? axisPen : gridPen;
                var guide = new Line
                {
                    X1 = layout.Horizontal ? value : bounds.Left,
                    X2 = layout.Horizontal ? value : bounds.Right,
                    Y1 = layout.Horizontal ? bounds.Top : value,
                    Y2 = layout.Horizontal ? bounds.Bottom : value,
                    Stroke = baseline ? baselineBrush : gridBrush,
                    StrokeThickness = pen?.Thickness ?? 1,
                    Opacity = baseline || pen?.Brush is not null || pen?.Color is not null ? 1 : 0.85,
                    IsHitTestVisible = false,
                };
                pen?.ApplyPattern(guide);
                this._plot.Children.Add(guide);
            }

            if (labels.Length == 0)
            {
                continue;
            }

            var label = labels[index];
            if (layout.Horizontal)
            {
                var start = value - labelWidth / 2;
                if (start >= lastLabelEnd)
                {
                    this.PlaceLabel(label, start, bounds.Bottom + 5, labelWidth, TextAlignment.Center);
                    lastLabelEnd = start + labelWidth + 4;
                }
            }
            else if (index == 0 || lastLabelEnd - value >= textHeight + 2)
            {
                this.PlaceLabel(label, 0, value - textHeight / 2, labelWidth, TextAlignment.Right);
                lastLabelEnd = value;
            }
        }
    }

    private Size MeasureCategories(IReadOnlyList<string> categories)
    {
        var font = new CategoryFont(this._owner.FontFamily, this._owner.FontSize, this._uiSettings.TextScaleFactor,
            this._pixels.Scale, this._owner.Language, this._owner.FlowDirection);
        var retain = categories.Count >= 64 && ChartRendering.GetPreference(this._owner) != ChartRenderingPreference.PreferMemory;
        if (retain && font == this._categoryFont && this._measuredCategories is { } previous && categories.SequenceEqual(previous))
        {
            this._measuredCategories = categories;
            return this._categorySize;
        }

        // Most labels in dense plots are skipped by the stride calculation.
        var probe = this.OpenLabel(string.Empty);
        var available = new Size(double.PositiveInfinity, double.PositiveInfinity);
        var maximum = new Size();
        foreach (var category in categories)
        {
            probe.Text = category;
            probe.Measure(available);
            maximum.Width = Math.Max(maximum.Width, probe.DesiredSize.Width);
            maximum.Height = Math.Max(maximum.Height, probe.DesiredSize.Height);
        }

        this._measuredCategories = retain ? categories : null;
        this._categoryFont = font;
        this._categorySize = maximum;
        return maximum;
    }

    private void DrawCategoryLabels(
        PlotLayout layout, IReadOnlyList<string> labels, ChartAxisOptions? options, double widest, double horizontalWidth, double textHeight)
    {
        var bounds = layout.Bounds;
        var slot = layout.CategoryPitch;
        var labelSize = layout.Horizontal ? textHeight : Math.Min(bounds.Width, widest);
        var stride = Math.Max(1, (int)Math.Ceiling((labelSize + 4) / slot));
        for (var category = 0; category < labels.Count; category += stride)
        {
            var center = layout.CategoryCenter(category);
            var label = this.MeasureLabel(labels[category], options);
            if (layout.Horizontal)
            {
                this.PlaceLabel(label, 0, bounds.Top + center - textHeight / 2, horizontalWidth, TextAlignment.Right);
            }
            else
            {
                var width = Math.Min(bounds.Width, slot * stride - 4);
                var x = Math.Clamp(bounds.Left + center - width / 2, bounds.Left, bounds.Right - width);
                this.PlaceLabel(label, x, bounds.Bottom + 5, width, TextAlignment.Center);
            }
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
    private void DrawBars(
        BarChartData data,
        IReadOnlyList<BarChartSegment> segments,
        PlotLayout layout,
        ChartScale scale,
        Brush[] brushes,
        bool highContrast,
        bool showBaseline,
        Dictionary<BarIdentity, BarMark> previous)
    {
        var stacked = this._owner.Mode is BarChartMode.Stacked or BarChartMode.Stacked100;
        var visible = ChartSeriesVisibility.VisibleIndices(this._owner, brushes.Length);
        var barsPerCategory = stacked ? 1 : visible.Length;
        var thickness = layout.BarThickness;
        var pixelScale = this._pixels.Scale;
        var pixelSize = pixelScale > 0 ? 1 / pixelScale : 1;
        var gap = this._owner.SegmentGap;
        var halfGap = stacked && double.IsFinite(gap) && gap > 0 ? gap / 2 : 0;
        var cornerRadius = this._owner.SegmentCornerRadius;
        if (!double.IsFinite(cornerRadius) || cornerRadius < 0)
        {
            cornerRadius = 0;
        }

        double? baseline = showBaseline ? ValuePosition(0) : null;
        var outerOnly = stacked && this._owner.SegmentRounding != BarChartSegmentRounding.AllCorners;
        var compose = segments.Count >= 64 && visible.Length <= 8 && !highContrast && (!stacked || cornerRadius == 0)
                      && this._owner.DataLabel is null && ChartPalette.GetAppearanceSelector(this._owner) is null
                      && ChartPalette.GetAppearance(this._owner) is null && ChartPalette.GetOutline(this._owner, false).Brush is null
                      && ChartPalette.GetHollowWidth(this._owner, false) == 0
                      && data.Series.All(series => series is { Stroke: null, Brush: null, ItemStyles: null, Appearance: null })
                      && brushes.All(brush => brush is SolidColorBrush);
        if (compose != (this._layers.Count > 0))
        {
            previous.Clear();
        }

        var stackExtents = halfGap > 0 || (outerOnly && cornerRadius > 0)
            ? GetStackExtents(segments, layout.CategoryCount, ValuePosition)
            : null;
        foreach (var segment in segments)
        {
            var slot = stacked ? 0 : Array.IndexOf(visible, segment.Series);
            var offset = layout.CategoryCenter(segment.Category) + (slot - (barsPerCategory - 1) / 2d) * layout.BarPitch - thickness / 2;
            var first = ValuePosition(segment.Start);
            var last = ValuePosition(segment.End);
            var start = Math.Min(first, last);
            var end = Math.Max(first, last);
            var length = end - start;
            if (stacked && length == 0)
            {
                continue;
            }

            if (!stacked && length < 1)
            {
                var lowerEdge = layout.Horizontal ? layout.Bounds.Left : layout.Bounds.Top;
                var upperEdge = layout.Horizontal ? layout.Bounds.Right : layout.Bounds.Bottom;
                start = Math.Clamp(start - 0.5, lowerEdge, upperEdge - 1);
                length = 1;
                end = start + length;
            }

            var (stackStart, stackEnd) = stackExtents?[segment.Category] ?? (start, end);
            var startsStack = start == stackStart;
            var endsStack = end == stackEnd;
            if (halfGap > 0)
            {
                var inset = Math.Min(halfGap, Math.Min(length / 4, Math.Max(0, length - pixelSize) / 2));
                start += startsStack ? 0 : inset;
                end -= endsStack ? 0 : inset;
                length = end - start;
            }

            var series = data.Series[segment.Series];
            var identity = new BarIdentity(
                ItemIdentity.Create(this._owner.ItemSourceIdentity, data.CategoryKeys?[segment.Category], segment.Category),
                ItemIdentity.Create(this._owner.ItemSourceIdentity, series.Key, segment.Series));
            var prior = previous.GetValueOrDefault(identity.VisualKey);
            var bar = prior?.Visual ?? new Border();
            var rule = highContrast || compose
                ? null
                : ChartPalette.GetAppearanceSelector(this._owner)?.Invoke(
                    new ChartContextValue(
                        series.Name, segment.Value, series, segment.Series, segment.Category, Category: data.Categories[segment.Category]));
            var item = highContrast ? default : series.ItemStyles?[segment.Category];
            var local = ChartAppearance.Resolve(rule, item?.Appearance);
            var style = compose
                ? ChartAppearance.Empty
                : ChartAppearance.Resolve(ChartPalette.Resolve(this._owner, series.Appearance).WithSeriesStroke(series.Stroke), local);
            var brush = item?.Fill
                        ?? (local is { Fill: not null } or { FillColor: not null } or { Palette: not null } or { PaletteIndex: not null }
                            ? ChartPalette.ApplyCycleMode(this._owner, style).CreateBrush(
                                ChartPalette.GetEffectiveColors(this._owner), ChartPalette.Slot(this._owner, series.Key, segment.Series),
                                this._owner.ActualTheme, layout.Horizontal)
                            : brushes[segment.Series]);
            var radius = stacked ? Math.Min(cornerRadius, Math.Min(length, thickness) / 2) : 2;
            var startRadius = start != baseline && (!outerOnly || startsStack) ? radius : 0;
            var endRadius = end != baseline && (!outerOnly || endsStack) ? radius : 0;
            var corners = layout.Horizontal
                ? new CornerRadius(startRadius, endRadius, endRadius, startRadius)
                : new CornerRadius(startRadius, startRadius, endRadius, endRadius);

            var barWidth = layout.Horizontal ? length : thickness;
            var barHeight = layout.Horizontal ? thickness : length;
            if (prior is null || !prior.Corners.Equals(corners))
            {
                bar.CornerRadius = corners;
            }

            if (prior?.Bounds.Width != barWidth)
            {
                bar.Width = barWidth;
            }

            if (prior?.Bounds.Height != barHeight)
            {
                bar.Height = barHeight;
            }

            var x = layout.Horizontal ? start : layout.Bounds.Left + offset;
            var y = layout.Horizontal ? layout.Bounds.Top + offset : start;
            var bounds = new Rect(x, y, barWidth, barHeight);
            Brush? interior;
            if (compose)
            {
                // Keep the named border at the original bounds for automation and selection.
                interior = brush;
                this.DrawShape(segment.Series, bounds, layout.Horizontal, startRadius, endRadius, (SolidColorBrush)brush);
            }
            else
            {
                this.UpdateBarBrushes(bar, brush, highContrast, segment.Series, style, series.Stroke);
                bar.Opacity = ChartSelection.Opacity(this._owner, segment.Series, this._highlightedLegendSeries);
                ChartBorder.ApplyPen(bar, highContrast ? null : style.OutlinePen);
                ChartBorder.Layout(bar, barWidth, barHeight);
                interior = bar.Background;
                ChartBorder.ApplyOpacity(bar, highContrast ? null : style.FillOpacity);
            }

            if (prior?.Bounds.X != x)
            {
                Canvas.SetLeft(bar, x);
            }

            if (prior?.Bounds.Y != y)
            {
                Canvas.SetTop(bar, y);
            }

            var valueText = this.FormatValue(segment.Value);
            if (segment.Share is double share)
            {
                valueText = WinUIResourceStrings.FormatDefault("ValueWithShareFormat", valueText, share);
            }

            var description = WinUIResourceStrings.FormatDefault(
                "BarDescriptionFormat", data.Categories[segment.Category], series.Name, valueText);
            var source = this._owner.AutomationFormatter is not null || this._owner.DataLabel?.Formatter is not null
                ? ChartDataPoint.At(this._owner, segment.Series, segment.Category)
                : null;
            var name = this._owner.AutomationFormatter?.Invoke(source!, description) ?? description;
            if (prior?.Name != name)
            {
                AutomationProperties.SetName(bar, name);
            }

            this._plot.Children.Add(bar);
            var labels = this._owner.DataLabel;
            var caption = labels is null
                ? valueText
                : labels.Caption(
                    data.Categories[segment.Category],
                    labels.ValueFormat is null ? valueText : ChartInspectorPresenter.FormatValue(segment.Value, labels.ValueFormat),
                    source);
            if (labels is not null || style.LabelPosition is > ChartLabelPosition.None)
            {
                this._markLabels.Label(
                    labels, bounds, layout.Bounds, caption, style.LabelPosition, fill: highContrast ? null : ChartBorder.Fill(bar));
            }

            this._marks.Add(
                new BarMark(
                    identity, bar, interior, bounds, segment.Category, segment.Series, valueText,
                    description, name, corners));
        }

        foreach (var (key, layer) in this._layers)
        {
            if (layer.Host.Parent is null)
            {
                this._layers.Remove(key);
            }
            else
            {
                layer.FinishRectangles();
                layer.Host.Opacity = ChartSelection.Opacity(this._owner, key.Series, this._highlightedLegendSeries);
                if (key.Side != 0 && baseline is double zero)
                {
                    var clip = new Rect(0, 0, this._plot.ActualWidth, this._plot.ActualHeight);
                    var start = key.Side > 0 ? zero : 0;
                    var end = key.Side < 0 ? zero : layout.Horizontal ? clip.Right : clip.Bottom;
                    layer.Host.Clip = new RectangleGeometry
                    {
                        Rect = layout.Horizontal ? new Rect(start, 0, end - start, clip.Height) : new Rect(0, start, clip.Width, end - start),
                    };
                }
            }
        }

        double ValuePosition(double value)
        {
            var position = layout.ValuePosition(scale.Normalize(value));
            return stacked && pixelScale > 0 ? ChartPixelSnap.Round(position, pixelScale) : position;
        }
    }

    private void DrawShape(int series, Rect bounds, bool horizontal, double startRadius, double endRadius, SolidColorBrush brush)
    {
        // Extend rounded rectangles past the baseline and clip once for each side.
        var side = startRadius == endRadius ? 0 : startRadius == 0 ? 1 : -1;
        var key = (series, side);
        if (!this._layers.TryGetValue(key, out var layer))
        {
            layer = new ChartShapeLayer(this._plot);
            this._layers.Add(key, layer);
        }
        else if (layer.Host.Parent is null)
        {
            layer.Attach(this._plot);
        }

        var radius = Math.Min(Math.Max(startRadius, endRadius), (horizontal ? bounds.Height : bounds.Width) / 2);
        if (side != 0)
        {
            var origin = side > 0 ? radius : 0;
            if (horizontal)
            {
                bounds = new Rect(bounds.Left - origin, bounds.Top, bounds.Width + radius, bounds.Height);
            }
            else
            {
                bounds = new Rect(bounds.Left, bounds.Top - origin, bounds.Width, bounds.Height + radius);
            }
        }

        layer.Rectangle(bounds, radius, ChartColorSet.Fade(brush.Color, brush.Opacity));
    }

    private static (double Start, double End)[] GetStackExtents(
        IReadOnlyList<BarChartSegment> segments,
        int categoryCount,
        Func<double, double> valuePosition)
    {
        var zero = valuePosition(0);
        var extents = new (double Start, double End)[categoryCount];
        Array.Fill(extents, (zero, zero));
        foreach (var segment in segments)
        {
            var end = valuePosition(segment.End);
            ref var extent = ref extents[segment.Category];
            extent = (Math.Min(extent.Start, end), Math.Max(extent.End, end));
        }

        return extents;
    }

    private void RebuildLegend(BarChartData? data, Brush[] brushes)
    {
        var highContrast = this._accessibility.HighContrast;
        var showValues = ChartLegend.GetValueMode(this._owner) == ChartLegendValueMode.Value;
        var entries = new ChartLegendEntry[brushes.Length];
        for (var index = 0; index < entries.Length; index++)
        {
            var series = data!.Series[index];
            var outlined = highContrast && index % 4 >= 2;
            var fill = outlined ? new SolidColorBrush(this._uiSettings.UIElementColor(UIElementType.Window)) : brushes[index];
            string? text = null;
            if (showValues)
            {
                for (var last = series.Values.Count - 1; last >= 0; last--)
                {
                    if (series.Values[last] is double value)
                    {
                        text = this.FormatValue(value);
                        text = this._owner.LegendValueFormatter?.Invoke(ChartDataPoint.At(this._owner, index, last)!, text) ?? text;
                        break;
                    }
                }
            }

            entries[index] = new(series.Name, fill, text, outlined ? brushes[index] : null);
            if (!highContrast)
            {
                var style = ChartPalette.Resolve(this._owner, series.Appearance).WithSeriesStroke(series.Stroke);
                entries[index] = entries[index].WithPaint(this._owner, style, series.Stroke);
            }
        }

        ChartLegendSource.For(this._owner).Update(ChartLegendSwatch.Box, entries, this.HighlightLegendSeries);
        this._legend?.Update(this._owner.ShowLegend);
    }

    private void HighlightLegendSeries(int index)
    {
        this._highlightedLegendSeries = index;
        if (this._layers.Count > 0)
        {
            foreach (var (key, layer) in this._layers)
            {
                layer.Host.Opacity = ChartSelection.Opacity(this._owner, key.Series, index);
            }

            return;
        }

        foreach (var mark in this._marks)
        {
            mark.Visual.Opacity = ChartSelection.Opacity(this._owner, mark.Series, index);
        }
    }

    private void UpdateBarBrushes(Border bar, Brush brush, bool highContrast, int index, ChartAppearance appearance, Brush? stroke)
    {
        var outlined = highContrast && index % 4 >= 2;
        bar.HighContrastAdjustment = highContrast ? ElementHighContrastAdjustment.None : ElementHighContrastAdjustment.Application;
        if (!highContrast)
        {
            var style = appearance.FillOpacity is < 1 ? appearance with { FillOpacity = null } : appearance;
            var paint = style.Paint(this._owner, brush, seriesStroke: stroke);
            bar.Background = paint.Fill;
            bar.BorderBrush = paint.Stroke;
            bar.BorderThickness = new Thickness(paint.Width);
            return;
        }

        bar.Background = outlined ? new SolidColorBrush(this._uiSettings.UIElementColor(UIElementType.Window)) : brush;
        var outline = ChartPalette.GetOutline(this._owner, highContrast);
        bar.BorderBrush = outlined ? brush : outline.Brush;
        bar.BorderThickness = new Thickness(outlined ? 1 : outline.Width);
    }

    private TextBlock OpenLabel(string text)
    {
        return new()
        {
            Text = text,
            Foreground = this._owner.Foreground,
            FontFamily = this._owner.FontFamily,
            FontSize = this._owner.FontSize,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
        };
    }

    private TextBlock MeasureLabel(string text, ChartAxisOptions? options)
    {
        var label = this.OpenLabel(text);
        label.Foreground = ChartAxisAppearance.GetLabelBrush(this._owner) ?? this._owner.Foreground;
        label.Opacity = options?.LabelOpacity ?? 1;
        label.IsHitTestVisible = false;
        label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return label;
    }

    private void PlaceLabel(TextBlock label, double x, double y, double width, TextAlignment alignment)
    {
        label.Width = width;
        label.TextAlignment = alignment;
        Canvas.SetLeft(label, x);
        Canvas.SetTop(label, y);
        this._plot.Children.Add(label);
    }

    private string FormatValue(double value)
    {
        try
        {
            return value.ToString(this._owner.ValueFormat ?? "G4", CultureInfo.CurrentCulture);
        }
        catch (FormatException)
        {
            return value.ToString("G4", CultureInfo.CurrentCulture);
        }
    }

    private readonly record struct ItemIdentity(object? Snapshot, string? Key, int Index)
    {
        public static ItemIdentity Create(object data, string? key, int index)
        {
            return key is null ? new(data, null, index) : new(null, key, 0);
        }
    }

    private readonly record struct BarIdentity(ItemIdentity Category, ItemIdentity Series)
    {
        // Unkeyed visuals can be recycled by position. Focus remains scoped to the data snapshot.
        internal BarIdentity VisualKey => new(this.Category with { Snapshot = null }, this.Series with { Snapshot = null });
    }

    private sealed record BarMark(
        BarIdentity Identity,
        Border Visual,
        Brush? Fill,
        Rect Bounds,
        int Category,
        int Series,
        string ValueText,
        string Description,
        string Name,
        CornerRadius Corners);

    private readonly record struct PlotLayout(
        bool Horizontal,
        Rect Bounds,
        int CategoryCount,
        double CategoryPitch,
        double CategoryOffset,
        double BarPitch,
        double BarThickness)
    {
        public static PlotLayout Create(
            bool horizontal,
            Rect bounds,
            int categoryCount,
            int seriesCount,
            BarChartMode mode,
            double barSpacing)
        {
            var stacked = mode is BarChartMode.Stacked or BarChartMode.Stacked100;
            var span = horizontal ? bounds.Height : bounds.Width;
            var slot = span / categoryCount;
            var barsPerCategory = stacked ? 1 : seriesCount;
            if (!double.IsFinite(barSpacing) || barSpacing < 0)
            {
                var groupWidth = Math.Min(slot * 0.78, stacked ? 64 : 40 * (double)seriesCount);
                var pitch = groupWidth / barsPerCategory;
                return new(horizontal, bounds, categoryCount, slot, 0, pitch, pitch * 0.84);
            }

            var barCount = (double)categoryCount * barsPerCategory;
            var gap = Math.Min(barSpacing, Math.Max(0, (span - barCount) / Math.Max(1, barCount - 1)));
            var barPitch = (span + gap) / barCount;
            return new(horizontal, bounds, categoryCount, barPitch * barsPerCategory, gap / 2, barPitch, barPitch - gap);
        }

        public double CategoryCenter(int category)
        {
            return (category + 0.5) * this.CategoryPitch - this.CategoryOffset;
        }

        public double ValuePosition(double normalized)
        {
            return this.Horizontal
                ? this.Bounds.Left + normalized * this.Bounds.Width
                : this.Bounds.Bottom - normalized * this.Bounds.Height;
        }
    }
}
