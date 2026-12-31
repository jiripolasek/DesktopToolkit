// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace JPSoftworks.DesktopToolkit.Charts;

internal sealed class HierarchyChartPresenter
{
    private readonly List<(Brush? Fill, Brush? Outline)> _swatches = [];
    private readonly HierarchyChartBase _owner;
    private readonly Canvas _plot;
    private readonly Func<HierarchyChartData?> _data;
    private readonly Func<string?> _valueFormat;
    private readonly Func<HierarchyChartNode, Rect, double, List<HierarchyTile>> _layout;
    private readonly TreemapChart? _treemap;
    private readonly ChartInspectorPresenter _inspector;
    private readonly ChartLegendHighlight _branches = new();
    private readonly List<(ChartShapeLayer Layer, int Shape, int Branch, Color Color)> _blocks = [];
    private readonly List<ChartShapeLayer> _layers = [];
    private LayoutKey? _layoutKey;

    private readonly record struct LayoutKey(
        HierarchyChartNode Root, Rect Bounds, double LabelHeight, int Depth, double Spacing, double Padding, Orientation Orientation);
    private readonly AccessibilitySettings _accessibility = new();
    private readonly UISettings _settings = new();
    private readonly Rectangle _outlineOuter = new() { IsHitTestVisible = false };
    private readonly Rectangle _outlineInner = new() { IsHitTestVisible = false };
    private List<HierarchyTile> _tiles = [];

    public HierarchyChartPresenter(
        HierarchyChartBase owner,
        Canvas plot,
        Popup? popup,
        Func<HierarchyChartData?> data,
        Func<string?> valueFormat,
        Func<HierarchyChartNode, Rect, double, List<HierarchyTile>> layout,
        Func<HierarchyChartNode, bool> invoke)
    {
        this._owner = owner;
        this._branches.Owner = owner;
        this._plot = plot;
        this._data = data;
        this._valueFormat = valueFormat;
        this._layout = layout;
        this._treemap = owner as TreemapChart;
        this._inspector = new ChartInspectorPresenter(
            owner, plot, popup, () => this._tiles.Count, this.HitTest, this.ReadTile, this.Highlight,
            invoke: index => invoke(this._tiles[index].Node), readContext: index =>
            {
                var node = this._tiles[index].Node;
                return [ChartDataPoint.Node(node)];
            },
            series: new(
                owner, () => ChartHierarchy.Root(owner, data())?.Children.Count ?? 0, this.HighlightBranch,
                (hit, _) => this._tiles[hit].Branch, (hit, _) => ChartDataPoint.Node(this._tiles[hit].Node)),
            linkedIndex: point => this._tiles.FindIndex(tile => tile.Node.Key == point.Key));
        plot.SizeChanged += this.OnSizeChanged;
    }

    public void Detach()
    {
        this._plot.SizeChanged -= this.OnSizeChanged;
        this._inspector.Detach();
    }

    public bool TryGetTileBounds(string key, out Rect bounds)
    {
        var index = this._tiles.FindIndex(tile => tile.Node.Key == key);
        if (index < 0 || !this._owner.IsLoaded)
        {
            bounds = Rect.Empty;
            return false;
        }

        var tile = this._tiles[index].Bounds;
        bounds = this._plot.TransformToVisual(this._owner).TransformBounds(tile);
        return bounds.Width > 0 && bounds.Height > 0;
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        this.Render();
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
    public void Render()
    {
        var index = this._inspector.FocusedIndex;
        var selected = index >= 0 ? this._tiles[index].Node.Key : null;
        this._plot.Children.Clear();
        this._branches.ClearMarks();
        var usedLayers = 0;
        this._blocks.Clear();
        this._swatches.Clear();
        var width = this._plot.ActualWidth;
        var height = this._plot.ActualHeight;
        var data = this._data();
        var root = ChartHierarchy.Root(this._owner, data);
        if (root is null || root.Value == 0 || width < 2 || height < 2)
        {
            this._tiles.Clear();
            this._layers.Clear();
            this._layoutKey = null;
            this._inspector.Clear();
            return;
        }

        var highContrast = this._accessibility.HighContrast;
        var chartPalette = ChartPalette.GetEffectiveColors(this._owner);
        var theme = this._owner.ActualTheme;
        var text = highContrast ? this.SystemBrush(UIElementType.WindowText) : this._owner.Foreground;
        var selection = ChartSelection.SelectionBrush(this._owner, highContrast);
        var valueOpacity = highContrast ? 1 : this._treemap?.EffectiveValueLabelOpacity ?? 1;
        var labels = this._owner.DataLabel;
        var fixedText = !highContrast && labels?.TextColor is { } color ? new SolidColorBrush(color) : text;
        var mode = ChartLabel.AutomaticMode(labels, ChartLabelMode.LabelAndValue);
        var showValues = mode == ChartLabelMode.LabelAndValue && valueOpacity > 0;
        var surface = highContrast ? this.SystemBrush(UIElementType.Window) : new SolidColorBrush(HierarchyChartPalette.Surface(theme));
        var brushes = new Dictionary<(int Branch, int Depth, bool Expanded, ChartAppearance Style),
            (Brush? Fill, Brush? Stroke, double Width, Brush? Text)>();
        var bounds = new Rect(0, 0, width, height);
        this._plot.Clip = new RectangleGeometry { Rect = bounds };
        var marks = labels is { Visible: true, Position: not ChartLabelPosition.Auto } or { Visible: true, Formatter: not null }
            ? new ChartMark(this._plot, this._owner)
            : null;
        var labelHeight = (labels?.Size(this._owner) ?? this._owner.FontSize) * 1.5;
        var icicle = this._owner as IcicleChart;
        var layoutKey = new LayoutKey(root, bounds, labelHeight, this._treemap?.MaxDepth ?? icicle!.MaxDepth,
            this._treemap?.TileSpacing ?? 0, this._treemap?.EffectiveBranchPadding ?? 0, icicle?.Orientation ?? default);
        if (this._treemap?.Layout is not null || this._layoutKey != layoutKey)
        {
            this._tiles = this._layout(root, bounds, labelHeight);
            this._layoutKey = this._treemap?.Layout is null ? layoutKey : null;
        }

        ChartShapeLayer? layer = null;
        var useShapes = this._treemap?.Layout is null && !highContrast && this._tiles.Count >= 64;
        var solids = useShapes ? HierarchyChartPalette.SolidFills.Create(this._owner, chartPalette) : null;
        var selectedMarks = new ChartSelection.HierarchyMarks(this._owner);
        foreach (var tile in this._tiles)
        {
            var local = data!.GetAppearance(tile.Node);
            var plain = solids is not null && local is null && tile.Branch >= 0 && !tile.IsExpanded;
            var style = highContrast || plain ? ChartAppearance.Empty : ChartPalette.Resolve(this._owner, local);
            var key = (tile.Branch, tile.Depth, tile.IsExpanded, style);
            (Brush? Fill, Brush? Stroke, double Width, Brush? Text) tileBrushes;
            if (plain)
            {
                tileBrushes = (solids!.Get(data, tile.Branch, tile.ColorIndex, LeafTint(tile.Depth)), null, 0, null);
            }
            else if (!brushes.TryGetValue(key, out tileBrushes))
            {
                var palette = style.Palette ?? chartPalette;
                var slot = style.PaletteIndex ?? tile.ColorIndex
                    ?? ChartPalette.Slot(this._owner, ChartDataPoint.SeriesKeyAt(data, tile.Branch), tile.Branch);
                var hollow = style.HollowWidth(this._owner, highContrast);
                var (fill, stroke) = this.GetTileBrushes(tile, surface, text, highContrast, palette, theme, slot);
                if (highContrast || tile.Branch < 0)
                {
                    tileBrushes = (hollow > 0 ? null : fill, stroke, stroke is null ? 0 : 1, text);
                }
                else
                {
                    if (style.Fill is not null || style.FillColor is not null || hollow > 0)
                    {
                        fill = style.CreateBrush(palette, slot, theme, this._owner is IcicleChart { Orientation: Orientation.Horizontal });
                    }

                    var paint = style.Paint(this._owner, fill, stroke, 1);
                    tileBrushes = (paint.Fill, paint.Stroke, paint.Width, null);
                }

                brushes.Add(key, tileBrushes);
            }

            this._swatches.Add((tileBrushes.Fill, tileBrushes.Stroke));

            var radius = this.CornerRadius(tile);
            var firstVisual = this._plot.Children.Count;
            if (useShapes && !tile.IsExpanded && tile.Branch >= 0 && tileBrushes.Stroke is null
                && tileBrushes.Fill is SolidColorBrush solid)
            {
                if (layer is null)
                {
                    if (usedLayers == this._layers.Count)
                    {
                        layer = new ChartShapeLayer(this._plot);
                        this._layers.Add(layer);
                    }
                    else
                    {
                        layer = this._layers[usedLayers];
                        layer.Attach(this._plot);
                    }

                    usedLayers++;
                }

                var tint = ChartColorSet.Fade(solid.Color, solid.Opacity);
                var shape = layer.Rectangle(tile.Bounds, radius, ChartColorSet.Fade(tint, this._branches.GetOpacity(tile.Branch)));
                this._blocks.Add((layer, shape, tile.Branch, tint));
                firstVisual = this._plot.Children.Count;
            }
            else
            {
                layer?.FinishRectangles();
                layer = null;
                var block = new Rectangle
                {
                    Fill = tileBrushes.Fill,
                    Stroke = tileBrushes.Stroke,
                    StrokeThickness = tileBrushes.Width,
                    RadiusX = radius,
                    RadiusY = radius,
                    HighContrastAdjustment = ElementHighContrastAdjustment.None,
                    IsHitTestVisible = false,
                };
                style.OutlinePen?.ApplyPattern(block);
                this.Place(block, tile.Bounds);
            }

            var header = this._treemap is not null && tile.IsExpanded;
            var fits = tile.Bounds.Width >= 43 && tile.Bounds.Height >= labelHeight + 8;
            var automatic = mode != ChartLabelMode.None && (header || fits);
            var fixedContrast = labels is { ContrastMode: not ChartLabelContrastMode.Auto };
            if ((marks is not null || automatic) && !fixedContrast && !highContrast && tile.Branch >= 0 && tileBrushes.Text is null)
            {
                tileBrushes.Text = HierarchyChartPalette.LabelBrush(this._owner, text, tileBrushes.Fill);
                if (!plain)
                {
                    brushes[key] = tileBrushes;
                }
            }

            var labelBrush = fixedContrast ? fixedText : tileBrushes.Text;
            if (marks is not null && labels is not null)
            {
                var area = tile.Bounds;
                var caption = labels.Format(
                    tile.Node.Label, tile.Node.Value, this._valueFormat(),
                    labels.Formatter is null ? null : ChartDataPoint.Node(tile.Node));
                if (this._treemap is not null && tile.IsExpanded)
                {
                    area.Height = Math.Min(area.Height, labelHeight + 8);
                    caption = caption?.ReplaceLineEndings("  ");
                }

                marks.Label(labels, area, bounds, caption, inside: true, foreground: labelBrush);
            }
            else if (automatic)
            {
                var primary = mode == ChartLabelMode.Value ? this.Format(tile.Node.Value) : tile.Node.Label;
                if (this._treemap is { } treemap && tile.IsExpanded)
                {
                    this.DrawBranchHeader(tile, primary, labelHeight, labelBrush, treemap.EffectiveBranchPadding, showValues, valueOpacity);
                }
                else
                {
                    this.DrawLabel(primary, labelBrush, tile, 4, labelHeight, strong: true);
                    if (showValues && !tile.IsExpanded && tile.Bounds.Height >= 2 * labelHeight + 10)
                    {
                        this.DrawLabel(
                            this.Format(tile.Node.Value), labelBrush, tile, labelHeight + 5, labelHeight, strong: false,
                            opacity: valueOpacity);
                    }
                }
            }

            if (tile.Branch >= 0)
            {
                for (var visual = firstVisual; visual < this._plot.Children.Count; visual++)
                {
                    this._branches.Add(this._plot.Children[visual], tile.Branch);
                }
            }

            if (selectedMarks.Contains(tile.Branch, tile.Node.Key))
            {
                var border = new Rectangle { RadiusX = radius, RadiusY = radius, IsHitTestVisible = false, };
                ChartSelection.ApplyStroke(this._owner, border, selection, 2, highContrast);
                this.Place(border, tile.Bounds);
            }
        }

        layer?.FinishRectangles();
        this._layers.RemoveRange(usedLayers, this._layers.Count - usedLayers);
        this._outlineOuter.Stroke = surface;
        this._outlineInner.Stroke = text;
        this._outlineOuter.HighContrastAdjustment = this._outlineInner.HighContrastAdjustment = ElementHighContrastAdjustment.None;
        this.Highlight(-1);
        this._plot.Children.Add(this._outlineOuter);
        this._plot.Children.Add(this._outlineInner);
        this._inspector.Refresh(selected is null ? -1 : this._tiles.FindIndex(tile => tile.Node.Key == selected));
    }

    private void HighlightBranch(int index)
    {
        this._branches.Select(index);
        foreach (var (layer, shape, branch, color) in this._blocks)
        {
            layer.SetFill(shape, ChartColorSet.Fade(color, this._branches.GetOpacity(branch)));
        }
    }

    private static double LeafTint(int depth) => 0.37 + ((depth % 3) * 0.04);

    private (Brush Fill, Brush? Outline) GetTileBrushes(
        HierarchyTile tile,
        SolidColorBrush surface,
        Brush? text,
        bool highContrast,
        ChartColorSet palette,
        ElementTheme theme,
        int slot)
    {
        if (highContrast || tile.Branch < 0)
        {
            return (surface, highContrast ? text : null);
        }

        var tint = tile.IsExpanded ? (tile.Depth == 1 ? 0.12 : 0.23) : LeafTint(tile.Depth);
        var horizontal = this._owner is IcicleChart { Orientation: Orientation.Horizontal };
        var fill = HierarchyChartPalette.CreateFill(palette, slot, theme, surface.Color, tint, horizontal);
        var outline = tile.IsExpanded
            ? new SolidColorBrush(HierarchyChartPalette.Blend(surface.Color, palette.GetColor(slot, theme), 0.42))
            : null;
        return (fill, outline);
    }

    private double CornerRadius(HierarchyTile tile)
    {
        if (this._treemap is not { } treemap)
        {
            return 0;
        }

        var limit = Math.Min(tile.Bounds.Width, tile.Bounds.Height) / 4;
        if (tile.IsExpanded)
        {
            // Keep children inside the rounded frame.
            limit = Math.Min(limit, 3 * treemap.EffectiveBranchPadding);
        }

        return Math.Min(treemap.GetTileCornerRadius(tile.IsExpanded), limit);
    }

    private void DrawBranchHeader(
        HierarchyTile tile,
        string primary,
        double labelHeight,
        Brush? text,
        double padding,
        bool showValues,
        double valueOpacity)
    {
        var bounds = tile.Bounds;
        var width = bounds.Width - 2 * padding;
        var row = new Grid { ColumnSpacing = 6, IsHitTestVisible = false };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.Children.Add(this.CreateLabel(primary, text, strong: true));
        if (showValues)
        {
            var value = this.CreateLabel(this.Format(tile.Node.Value), text, strong: false, opacity: valueOpacity);
            value.Measure(new Size(double.PositiveInfinity, labelHeight));
            if (width >= value.DesiredSize.Width + 48)
            {
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                Grid.SetColumn(value, 1);
                row.Children.Add(value);
            }
        }

        this.Place(row, new Rect(bounds.X + padding, bounds.Y + 4, width, labelHeight));
    }

    private void DrawLabel(string value, Brush? brush, HierarchyTile tile, double top, double height, bool strong, double opacity = 1)
    {
        var padding = this._treemap is null ? 6 : 8;
        this.Place(
            this.CreateLabel(value, brush, strong, opacity),
            new Rect(tile.Bounds.X + padding, tile.Bounds.Y + top, tile.Bounds.Width - 2 * padding, height));
    }

    private TextBlock CreateLabel(string value, Brush? brush, bool strong, double opacity = 1)
    {
        return new()
        {
            Text = value,
            FontFamily = this._owner.FontFamily,
            FontSize = this._owner.DataLabel?.Size(this._owner) ?? this._owner.FontSize,
            FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal,
            Foreground = brush,
            Opacity = opacity,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
            IsHitTestVisible = false,
        };
    }

    private void Place(FrameworkElement visual, Rect bounds)
    {
        SizeAt(visual, bounds);
        this._plot.Children.Add(visual);
    }

    private static void SizeAt(FrameworkElement visual, Rect bounds)
    {
        visual.Width = bounds.Width;
        visual.Height = bounds.Height;
        Canvas.SetLeft(visual, bounds.X);
        Canvas.SetTop(visual, bounds.Y);
    }

    private int HitTest(Point point)
    {
        return this._tiles.FindLastIndex(tile => tile.Bounds.Contains(point));
    }

    private ChartInspectionItem? ReadTile(int index)
    {
        var tile = this._tiles[index];
        var anchor = new Point(tile.Bounds.Right, tile.Bounds.Top + Math.Min(14, tile.Bounds.Height / 2));
        var (fill, outline) = this._swatches[index];
        return HierarchyChartReadout.Read(
            this._tiles, index, ChartHierarchy.Root(this._owner, this._data())!, static item => (item.Node, item.Parent), anchor,
            this._valueFormat()).WithSwatch(fill, outline);
    }

    private void Highlight(int index)
    {
        var visibility = index >= 0 ? Visibility.Visible : Visibility.Collapsed;
        this._outlineInner.Visibility = this._outlineOuter.Visibility = visibility;
        if (index < 0)
        {
            return;
        }

        var bounds = this._tiles[index].Bounds;
        var radius = this.CornerRadius(this._tiles[index]);
        this._outlineOuter.RadiusX = this._outlineOuter.RadiusY = this._outlineInner.RadiusX = this._outlineInner.RadiusY = radius;
        var narrow = Math.Min(bounds.Width, bounds.Height);
        this._outlineOuter.StrokeThickness = Math.Min(4, narrow);
        this._outlineInner.StrokeThickness = Math.Min(1.5, narrow);
        SizeAt(this._outlineOuter, bounds);
        SizeAt(this._outlineInner, bounds);
    }

    private string Format(double value)
    {
        return ChartInspectorPresenter.FormatValue(value, this._owner.DataLabel?.ValueFormat ?? this._valueFormat());
    }

    private SolidColorBrush SystemBrush(UIElementType element)
    {
        return new(this._settings.UIElementColor(element));
    }
}
