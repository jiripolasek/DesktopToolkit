// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.Graphics.Canvas.Text;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.ViewManagement;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace JPSoftworks.DesktopToolkit.Charts;

internal sealed class SunburstChartPresenter
{
    private readonly SunburstChart _owner;
    private readonly Canvas _plot;
    private readonly ChartInspectorPresenter _inspector;
    private readonly ChartLegendHighlight _branches = new();
    private readonly AccessibilitySettings _accessibility = new();
    private readonly UISettings _settings = new();
    private readonly Canvas _ringLabels = new() { IsHitTestVisible = false };
    private readonly List<(Brush? Fill, Brush? Stroke)> _swatches = [];
    private readonly List<(SunburstSector Sector, Color Color, int Branch)> _sectors = [];
    private readonly List<ChartDrawingLayer> _layers = [];
    private readonly Path _outlineOuter = MakePath(4);
    private readonly Path _outlineInner = MakePath(1.5);
    private List<SunburstTile> _tiles = [];
    private int _highlightedIndex = -1;
    private bool _canRotate;

    public SunburstChartPresenter(SunburstChart owner, Canvas plot, Popup? popup, Func<HierarchyChartNode, bool> invoke)
    {
        this._owner = owner;
        this._branches.Owner = owner;
        this._plot = plot;
        this._inspector = new ChartInspectorPresenter(
            owner, plot, popup, () => this._tiles.Count, this.HitTest, this.ReadTile, this.Highlight,
            invoke: index => invoke(this._tiles[index].Partition.Node), readContext: index =>
            {
                var node = this._tiles[index].Partition.Node;
                return [ChartDataPoint.Node(node)];
            },
            series: new(
                owner, () => ChartHierarchy.Root(owner, owner.EffectiveData)?.Children.Count ?? 0, this.HighlightBranch,
                (hit, _) => this._tiles[hit].Partition.Branch, (hit, _) => ChartDataPoint.Node(this._tiles[hit].Partition.Node)),
            linkedIndex: point => point.Key is { } key ? this.FindTile(key) : -1);
        plot.SizeChanged += this.OnSizeChanged;
    }

    public void Detach()
    {
        this._plot.SizeChanged -= this.OnSizeChanged;
        this._inspector.Detach();
        ChartDrawingFrame.Clear(this._plot, this._layers);
    }

    public bool TryGetTileBounds(string key, out Rect bounds)
    {
        var index = this.FindTile(key);
        if (index < 0 || !this._owner.IsLoaded)
        {
            bounds = Rect.Empty;
            return false;
        }

        bounds = this._plot.TransformToVisual(this._owner).TransformBounds(this._tiles[index].Sector.GetBounds());
        return bounds.Width > 0 && bounds.Height > 0;
    }

    private void HighlightBranch(int index)
    {
        this._branches.Select(index);
        if (this._layers.Count > 0)
        {
            ((SunburstDrawing)this._layers[0]).ClearRing();
            this._layers[0].Invalidate();
        }
    }

    internal bool TryRotate()
    {
        if (!this._canRotate || this._highlightedIndex >= 0 || this._inspector.FocusedIndex >= 0
            || this._layers is not [SunburstDrawing { HasRing: true } layer])
        {
            return false;
        }

        // Derive every angle from the partition so repeated turns cannot accumulate drift.
        var angle = this._owner.EffectiveStartAngle * (Math.PI / 180);
        for (var i = 1; i < this._tiles.Count; i++)
        {
            var (partition, sector) = this._tiles[i];
            var rotated = sector with { Start = angle + partition.Start * Math.Tau };
            this._tiles[i] = new SunburstTile(partition, rotated);
            var paint = this._sectors[i - 1];
            this._sectors[i - 1] = (rotated, paint.Color, paint.Branch);
        }

        layer.Invalidate();
        return true;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
    public void Render()
    {
        this._canRotate = false;
        var index = this._inspector.FocusedIndex;
        var selected = index >= 0 ? this._tiles[index].Partition.Node.Key : null;
        using var frame = new ChartDrawingFrame(this._plot, this._layers);
        this._branches.ClearMarks();
        this._ringLabels.Children.Clear();
        this._swatches.Clear();
        this._sectors.Clear();
        var bounds = new Rect(0, 0, this._plot.ActualWidth, this._plot.ActualHeight);
        var depth = Math.Clamp(this._owner.MaxDepth, 1, 32);
        var data = this._owner.EffectiveData;
        this._tiles = data is not null
            ? SunburstLayout.Create(ChartHierarchy.Root(this._owner, data)!, bounds, depth, this._owner.EffectiveStartAngle)
            : [];
        if (data is null || this._tiles.Count == 0)
        {
            this._inspector.Clear();
            return;
        }

        this._plot.Clip = new RectangleGeometry { Rect = bounds };
        var highContrast = this._accessibility.HighContrast;
        var theme = this._owner.ActualTheme;
        var palette = ChartPalette.GetEffectiveColors(this._owner);
        var surface = new SolidColorBrush(
            highContrast ? this._settings.UIElementColor(UIElementType.Window) : HierarchyChartPalette.Surface(theme));
        var foreground = highContrast
            ? new SolidColorBrush(this._settings.UIElementColor(UIElementType.WindowText))
            : this._owner.Foreground;
        var fills = new Dictionary<(int Branch, int Depth, ChartAppearance Style), Brush>();
        var labels = this._owner.DataLabel;
        var marks = new ChartMark(this._ringLabels, this._owner);
        var fontFamily = this._owner.FontFamily.Source;
        var mirrorCoordinates = this._plot.FlowDirection == FlowDirection.RightToLeft;
        var fontSize = (float)((labels?.Size(this._owner) ?? this._owner.FontSize) * this._settings.TextScaleFactor);
        using var labelFormat = new CanvasTextFormat
        {
            FontFamily = fontFamily == "XamlAutoFontFamily" ? "Segoe UI" : fontFamily,
            FontSize = fontSize,
            FontWeight = FontWeights.Normal,
            LocaleName = this._owner.Language,
            Direction = this._owner.FlowDirection == FlowDirection.RightToLeft
                ? CanvasTextDirection.RightToLeftThenTopToBottom
                : CanvasTextDirection.LeftToRightThenTopToBottom,
            WordWrapping = CanvasWordWrapping.NoWrap,
            TrimmingGranularity = CanvasTextTrimmingGranularity.Character,
            TrimmingSign = CanvasTrimmingSign.Ellipsis,
        };
        var selection = ChartSelection.SelectionBrush(this._owner, highContrast);
        var useCanvas = !highContrast && this._tiles.Count >= 64 && ChartDrawingLayer.Fits(this._plot);
        var solids = useCanvas ? HierarchyChartPalette.SolidFills.Create(this._owner, palette) : null;
        var hasSelection = false;
        var selectedMarks = new ChartSelection.HierarchyMarks(this._owner);
        foreach (var (partition, sector) in this._tiles)
        {
            var local = data.GetAppearance(partition.Node);
            var plain = solids is not null && local is null && partition.Branch >= 0;
            var style = highContrast || plain ? ChartAppearance.Empty : ChartPalette.Resolve(this._owner, local);
            var tint = 0.27 + 0.075 * Math.Min(partition.Depth, 3);
            Brush? interior;
            Brush? stroke;
            double width;
            if (plain)
            {
                interior = solids!.Get(data, partition.Branch, null, tint);
                stroke = null;
                width = 0;
            }
            else if (highContrast || partition.Branch < 0)
            {
                interior = style.HollowWidth(this._owner, highContrast) > 0 ? null : surface;
                stroke = highContrast ? foreground : null;
                width = highContrast ? 1 : 0;
            }
            else
            {
                var key = (partition.Branch, partition.Depth, style);
                if (!fills.TryGetValue(key, out var branchFill))
                {
                    var branchPalette = style.Palette ?? palette;
                    var slot = style.PaletteIndex ?? ChartPalette.Slot(
                        this._owner, ChartDataPoint.SeriesKeyAt(data, partition.Branch), partition.Branch);
                    branchFill = style.HollowWidth(this._owner, false) > 0 || style.Fill is not null || style.FillColor is not null
                        ? style.CreateBrush(branchPalette, slot, theme)
                        : HierarchyChartPalette.CreateFill(branchPalette, slot, theme, surface.Color, tint, horizontal: false);
                    fills.Add(key, branchFill);
                }

                (interior, stroke, width) = style.Paint(this._owner, branchFill);
            }

            this._swatches.Add((interior, stroke));
            if (useCanvas && !sector.IsFullCircle && sector.InnerRadius > 0 && interior is SolidColorBrush solid && stroke is null)
            {
                if (this._sectors.Count == 0)
                {
                    var layer = frame.Acquire<SunburstDrawing>();
                    layer.ClearRing();
                    layer.Update(this._plot, session => layer.Draw(
                        session, this._sectors, this._branches, ChartRendering.GetPreference(this._owner)), 0, null);
                }

                this._sectors.Add((sector, ChartColorSet.Fade(solid.Color, solid.Opacity), partition.Branch));
            }
            else
            {
                var path = MakePath(width);
                path.Data = sector.CreateGeometry();
                path.Fill = interior;
                path.Stroke = stroke;
                if (!highContrast && partition.Branch >= 0)
                {
                    style.OutlinePen?.ApplyPattern(path);
                }

                if (partition.Branch >= 0)
                {
                    this._branches.Add(path, partition.Branch);
                }

                this._plot.Children.Add(path);
            }
            if (selectedMarks.Contains(partition.Branch, partition.Node.Key))
            {
                hasSelection = true;
                var outlinePath = MakePath(2);
                outlinePath.Data = sector.CreateGeometry();
                ChartSelection.ApplyStroke(this._owner, outlinePath, selection, 2, highContrast);
                this._plot.Children.Add(outlinePath);
            }

            if (labels is { Visible: false })
            {
                continue;
            }

            var caption = labels is null
                ? partition.Node.Label
                : labels.Format(
                    partition.Node.Label, partition.Node.Value, this._owner.ValueFormat,
                    labels.Formatter is null ? null : ChartDataPoint.Node(partition.Node));
            if (labels is not null && (partition.Depth == 0 || labels.Position != ChartLabelPosition.Auto))
            {
                var point = partition.Depth == 0 ? sector.Center : sector.At(sector.MidRadius, sector.MidAngle);
                var mark = new Rect(point.X, point.Y, 0, 0);
                var label = marks.Label(
                    labels, mark, bounds, caption, labels.Position == ChartLabelPosition.Auto ? ChartLabelPosition.Center : labels.Position,
                    foreground: highContrast || labels.ContrastMode != ChartLabelContrastMode.Auto
                        ? foreground
                        : HierarchyChartPalette.LabelBrush(this._owner, foreground, interior));
                if (label is not null && partition.Branch >= 0)
                {
                    this._branches.Add(label, partition.Branch);
                }
            }
            else if (partition.Depth == 0)
            {
                this.DrawCenter(partition.Node, sector, foreground);
            }
            else if (caption is not null
                     && SunburstLabelGeometry.Create(caption, sector, labelFormat, fontSize, mirrorCoordinates) is
                         { } geometry)
            {
                var label = MakePath(0);
                label.Data = geometry;
                label.Fill = highContrast || partition.Branch < 0 || labels?.ContrastMode == ChartLabelContrastMode.Foreground
                    ?
                    foreground
                    : labels?.TextColor is { } color
                        ? new SolidColorBrush(color)
                        : HierarchyChartPalette.LabelBrush(this._owner, foreground, interior);
                this._ringLabels.Children.Add(label);
                this._branches.Add(label, partition.Branch);
            }
        }

        // Only the center may remain stationary while the bitmap rotates.
        this._canRotate = !hasSelection && this._sectors.Count == this._tiles.Count - 1
                          && this._ringLabels.Children.Count == 0;
        this._plot.Children.Add(this._ringLabels);
        this._outlineOuter.Stroke = surface;
        this._outlineInner.Stroke = foreground;
        this.Highlight(-1);
        this._plot.Children.Add(this._outlineOuter);
        this._plot.Children.Add(this._outlineInner);
        this._inspector.Refresh(selected is null ? -1 : this.FindTile(selected));
    }

    private void DrawCenter(HierarchyChartNode root, SunburstSector sector, Brush? foreground)
    {
        var labelHeight = this._owner.FontSize * 1.4;
        var width = sector.OuterRadius * 1.55;
        if (width < 36 || sector.OuterRadius * 1.15 < labelHeight)
        {
            return;
        }

        var showValue = sector.OuterRadius * 1.15 >= 2 * labelHeight + 2;
        var height = showValue ? 2 * labelHeight + 2 : labelHeight;
        var labels = new StackPanel { Spacing = 2, Width = width, Height = height, IsHitTestVisible = false };
        labels.Children.Add(this.CreateLabel(root.Label, width, labelHeight, foreground));
        if (showValue)
        {
            var value = ChartInspectorPresenter.FormatValue(root.Value, this._owner.ValueFormat);
            labels.Children.Add(this.CreateLabel(value, width, labelHeight, foreground));
        }

        Canvas.SetLeft(labels, sector.Center.X - width / 2);
        Canvas.SetTop(labels, sector.Center.Y - height / 2);
        this._plot.Children.Add(labels);
    }

    private TextBlock CreateLabel(string text, double width, double height, Brush? brush)
    {
        return new()
        {
            Text = text,
            Width = width,
            Height = height,
            FontFamily = this._owner.FontFamily,
            FontSize = this._owner.FontSize,
            FontWeight = FontWeights.Normal,
            Foreground = brush,
            TextAlignment = TextAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
            IsHitTestVisible = false,
        };
    }

    private static Path MakePath(double strokeThickness)
    {
        return new()
        {
            StrokeThickness = strokeThickness,
            StrokeLineJoin = PenLineJoin.Round,
            Stretch = Stretch.None,
            HighContrastAdjustment = ElementHighContrastAdjustment.None,
            IsHitTestVisible = false,
        };
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs args)
    {
        this.Render();
    }

    private int FindTile(string key)
    {
        return this._tiles.FindIndex(tile => tile.Partition.Node.Key == key);
    }

    private int HitTest(Point point)
    {
        return this._tiles.FindLastIndex(tile => tile.Sector.Contains(point));
    }

    private ChartInspectionItem? ReadTile(int index)
    {
        var (partition, sector) = this._tiles[index];
        var anchor = partition.Depth == 0 ? sector.Center : sector.At(sector.MidRadius, sector.MidAngle);
        var (fill, stroke) = this._swatches[index];
        return HierarchyChartReadout.Read(
            this._tiles, index, ChartHierarchy.Root(this._owner, this._owner.EffectiveData)!,
            static tile => (tile.Partition.Node, tile.Partition.Parent), anchor, this._owner.ValueFormat).WithSwatch(
            fill ?? stroke, fill is null ? null : stroke);
    }

    private void Highlight(int index)
    {
        if (index >= 0 && index == this._highlightedIndex)
        {
            return;
        }

        this._highlightedIndex = index;
        var visible = index >= 0;
        this._outlineOuter.Data = visible ? this._tiles[index].Sector.CreateGeometry() : null;
        this._outlineInner.Data = visible ? this._tiles[index].Sector.CreateGeometry() : null;
        this._outlineOuter.Visibility = this._outlineInner.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
    }
}
