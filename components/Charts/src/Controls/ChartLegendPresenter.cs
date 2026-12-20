// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace JPSoftworks.DesktopToolkit.Charts;

internal enum ChartLegendSwatch
{
    Box,
    Line,
    Dot,
}

internal sealed class ChartLegendPresenter
{
    private readonly Control _owner;
    private readonly ChartLegendSource _source;
    private readonly ChartLegendPanel _panel = new();
    private readonly List<Entry> _entries = [];
    private int _hovered = -1;
    private bool _highlightEnabled;
    private DataTemplate? _itemTemplate;

    public Panel Root { get; }

    private bool IsInteractive => this._source.Scale is null
                                  && this._source.Interaction is { } interaction
                                  && (this.TogglesVisibility(interaction.Owner)
                                      || ChartSeriesVisibility.GetLegendTapAction(interaction.Owner) != ChartLegendTapAction.None
                                      && (!interaction.SelectsPoints
                                          || ChartSeriesVisibility.GetLegendTapAction(interaction.Owner) == ChartLegendTapAction.Select)
                                      && ChartSelection.GetMode(interaction.Owner) != ListViewSelectionMode.None);

    public ChartLegendPresenter(Control owner, ChartLegendSource source)
    {
        this._owner = owner;
        this._source = source;
        this.Root = owner is HeatmapChart ? new Grid() : this._panel;
    }

    public ScrollViewer CreateScrollViewer()
    {
        return new()
        {
            Content = this.Root,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            HorizontalScrollMode = ScrollMode.Disabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            IsTabStop = false,
        };
    }

    public bool Update(bool visible, Orientation autoOrientation)
    {
        visible &= this._source.Entries.Length > 0;
        this.Root.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        var orientation = ChartLegend.GetLayout(this._owner) switch
        {
            ChartLegendLayout.Horizontal => Orientation.Horizontal,
            ChartLegendLayout.Vertical => Orientation.Vertical,
            _ => autoOrientation,
        };
        this._highlightEnabled = visible && ChartLegend.GetHoverEffect(this._owner) != ChartHighlightEffect.None;
        if (!this._highlightEnabled)
        {
            this.ClearHover();
        }

        if (!visible)
        {
            if (this._source.Entries.Length == 0)
            {
                this.SetCount(0);
                if (this.Root != this._panel)
                {
                    this.Root.Children.Clear();
                }
            }

            return false;
        }

        var template = ChartLegend.GetItemTemplate(this._owner);
        if (this._source.Scale is { } scale)
        {
            this.Root.Children.Clear();
            this.Root.Children.Add(this.CreateScale(scale, orientation, template));
            return true;
        }

        if (template != this._itemTemplate)
        {
            this._itemTemplate = template;
            foreach (var entry in this._entries)
            {
                this.ApplyItemTemplate(entry);
            }
        }

        this._panel.HorizontalAlignment = ChartLegend.GetAlignment(this._owner);
        var spacing = ChartLegend.GetItemSpacing(this._owner);
        this._panel.SetLayout(orientation, double.IsFinite(spacing) && spacing >= 0 ? spacing : 12);
        this.SetCount(this._source.Entries.Length);
        for (var index = 0; index < this._entries.Count; index++)
        {
            this.SetEntry(index, this._source.Entries[index]);
        }

        return true;
    }

    public void ClearHover()
    {
        this.SetHovered(-1);
    }

    private void SetCount(int count)
    {
        if (count == this._entries.Count)
        {
            return;
        }

        this.SetHovered(-1);
        for (var index = this._entries.Count - 1; index >= count; index--)
        {
            this._panel.Children.RemoveAt(index);
            this._entries.RemoveAt(index);
        }

        while (this._entries.Count < count)
        {
            var index = this._entries.Count;
            var entry = this.CreateEntry(index, this._source.Entries[index].Swatch ?? this._source.Swatch);
            this._entries.Add(entry);
            this._panel.Children.Add(entry.Root);
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Line))]
    private void SetEntry(int index, ChartLegendEntry data)
    {
        var entry = this._entries[index];
        var swatch = data.Swatch ?? this._source.Swatch;
        if (entry.Swatch != swatch || (entry.Toggle is not null) != this.IsInteractive)
        {
            if (this._hovered == index)
            {
                this.ClearHover();
            }

            entry = this.CreateEntry(index, swatch);
            this._entries[index] = entry;
            this._panel.Children[index] = entry.Root;
        }

        var hidden = this._source.Interaction is { } interaction && !ChartSeriesVisibility.IsNotHidden(interaction.Owner, index);
        entry.Row.Opacity = hidden ? 0.65 : 1;
        entry.Name.TextDecorations = hidden ? Windows.UI.Text.TextDecorations.Strikethrough : Windows.UI.Text.TextDecorations.None;
        entry.Mark.Fill = data.Fill;
        if (entry.Mark is Line line)
        {
            line.Stroke = data.Fill;
            if (entry.Pen != data.Pen)
            {
                var pen = data.Pen ?? ChartPen.Default;
                line.StrokeThickness = pen.Thickness ?? 2;
                var patternLength = pen.DashStyle?.Dashes.Sum() ?? 0;
                line.Width = Math.Clamp(patternLength * line.StrokeThickness + 4, 20, 52);
                line.X2 = line.Width - 1;
                line.Height = Math.Max(3, line.StrokeThickness);
                line.Y1 = line.Y2 = line.Height / 2;
                pen.ApplyPattern(line);
                entry.Pen = data.Pen;
            }
        }
        else
        {
            entry.Mark.Stroke = data.Stroke;
            entry.Mark.StrokeThickness = data.Stroke is null ? 0 : Math.Min(data.StrokeThickness, 2);
        }

        entry.Name.Text = data.Name;
        this.UpdateToggle(entry, index, hidden);
        if (entry.Toggle is { } toggle)
        {
            toggle.Foreground = this._owner.Foreground;
        }
        else
        {
            entry.Name.Foreground = entry.Value.Foreground = this._owner.Foreground;
        }

        entry.Name.FontFamily = entry.Value.FontFamily = this._owner.FontFamily;
        entry.Name.FontSize = entry.Value.FontSize = this._owner.FontSize;
        // Center the swatch on the visible lettering within the text line box.
        entry.Mark.Translation = new(0, (float)(this._owner.FontSize / 12), 0);
        this.UpdateMarker(entry, data);
        this.SetValue(index, data.Value);
    }

    private void UpdateMarker(Entry entry, ChartLegendEntry data)
    {
        entry.Marker = data.Marker;
        entry.FillOpacity = data.FillOpacity;
        if (entry.Edge is { } edge)
        {
            entry.Row.Children.Remove(edge);
            entry.Edge = null;
        }

        entry.Mark.Visibility = this._itemTemplate is null && (data.Marker?.IsVisible != true || entry.Swatch == ChartLegendSwatch.Line)
            ? Visibility.Visible
            : Visibility.Collapsed;
        if (entry.Symbol is { } previous)
        {
            entry.Row.Children.Remove(previous);
            entry.Symbol = null;
        }

        if (this._itemTemplate is null && data.Marker is { IsVisible: true } marker)
        {
            var radius = Math.Clamp((marker.Size ?? 8) / 2, 3, 7);
            var border = marker.OutlinePen;
            var extent = radius + Math.Min(data.Stroke is not null ? data.StrokeThickness : border?.Thickness ?? 1, 2);
            var symbol = new Path
            {
                Width = 2 * extent,
                Height = 2 * extent,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Data = ChartMark.Geometry(new Point(extent, extent), radius, marker.Shape),
                Fill = entry.Swatch == ChartLegendSwatch.Dot ? data.Fill : marker.Fill?.CreateBrush() ?? data.Fill,
                Translation = entry.Mark.Translation,
                IsHitTestVisible = false,
            };
            if (entry.Swatch == ChartLegendSwatch.Dot)
            {
                symbol.Stroke = data.Stroke;
                symbol.StrokeThickness = data.Stroke is null ? 0 : Math.Min(data.StrokeThickness, 2);
                border?.ApplyPattern(symbol);
            }
            else if (border is not null)
            {
                border.Apply(symbol, this._owner, this._owner.Foreground, 1);
                symbol.StrokeThickness = Math.Min(symbol.StrokeThickness, 2);
            }

            entry.Symbol = symbol;
            entry.Row.Children.Add(symbol);
        }

        if (this._itemTemplate is null && entry.Swatch != ChartLegendSwatch.Line)
        {
            ApplyOpacity(entry, entry.Symbol ?? entry.Mark);
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Path))]
    private static void ApplyOpacity(Entry entry, Shape mark)
    {
        mark.Opacity = entry.FillOpacity;
        if (entry.FillOpacity >= 1 || mark.Stroke is null)
        {
            return;
        }

        Shape outline = mark is Path symbol ? new Path { Data = ChartGeometry.Copy(symbol.Data) } :
            entry.Swatch == ChartLegendSwatch.Dot ? new Ellipse() : new Rectangle { RadiusX = 2, RadiusY = 2 };
        outline.Width = mark.Width;
        outline.Height = mark.Height;
        outline.VerticalAlignment = mark.VerticalAlignment;
        outline.HorizontalAlignment = mark.HorizontalAlignment;
        outline.Translation = mark.Translation;
        outline.IsHitTestVisible = false;
        outline.Stroke = mark.Stroke;
        outline.StrokeThickness = mark.StrokeThickness;
        entry.Marker?.OutlinePen?.ApplyPattern(outline);
        mark.Stroke = null;
        entry.Edge = outline;
        entry.Row.Children.Add(outline);
    }

    private void SetValue(int index, string? value)
    {
        var entry = this._entries[index];
        var text = value ?? string.Empty;
        if (entry.Value.Text != text)
        {
            entry.Value.Text = text;
        }

        entry.Value.Visibility = value is null || entry.Presenter is not null ? Visibility.Collapsed : Visibility.Visible;
        entry.Item?.Update(entry.Name.Text, value, entry.Mark.Fill, entry.Outline, entry.Pen, entry.Marker, entry.FillOpacity);
        var tooltip = value is null ? entry.Name.Text : WinUIResourceStrings.FormatDefault("LabelValueFormat", entry.Name.Text, value);
        if (!Equals(ToolTipService.GetToolTip(entry.Row), tooltip))
        {
            ToolTipService.SetToolTip(entry.Row, tooltip);
        }
    }

    private bool TogglesVisibility(Control owner)
    {
        return ChartSeriesVisibility.SupportsVisibility(owner)
               && ChartSeriesVisibility.GetLegendTapAction(owner) is ChartLegendTapAction.ToggleVisibility or ChartLegendTapAction.Isolate;
    }

    private void UpdateToggle(Entry entry, int index, bool hidden)
    {
        if (entry.Toggle is not { } toggle || this._source.Interaction is not { } interaction)
        {
            return;
        }

        var visibility = this.TogglesVisibility(interaction.Owner);
        toggle.IsEnabled = interaction.Owner.IsEnabled && (visibility || !hidden);
        toggle.IsChecked = visibility ? !hidden : this._source.Selection.Contains(index);
        var action = ChartSeriesVisibility.GetLegendTapAction(interaction.Owner) == ChartLegendTapAction.Isolate ? "LegendIsolateFormat" :
            visibility ? "LegendVisibilityFormat" : "LegendSelectFormat";
        AutomationProperties.SetName(toggle, WinUIResourceStrings.FormatDefault(action, entry.Name.Text));
    }

    private ToggleButton CreateToggle(Grid row, int index)
    {
        var toggle = new ToggleButton { Content = row };
        toggle.Click += (_, _) =>
        {
            if (this._source.Interaction is not { } interaction || !interaction.Owner.IsEnabled)
            {
                return;
            }

            var chart = interaction.Owner;
            if (ChartSeriesVisibility.GetLegendTapAction(chart) == ChartLegendTapAction.Isolate)
            {
                ChartSeriesVisibility.Isolate(chart, index);
            }
            else if (this.TogglesVisibility(chart))
            {
                ChartSeriesVisibility.SetVisible(chart, index, !ChartSeriesVisibility.IsNotHidden(chart, index));
            }
            else
            {
                interaction.SelectSeries(index, focusChart: false);
            }

            if (index < this._entries.Count)
            {
                this.UpdateToggle(this._entries[index], index, !ChartSeriesVisibility.IsNotHidden(chart, index));
            }
        };
        return toggle;
    }

    private Entry CreateEntry(int index, ChartLegendSwatch swatch)
    {
        var row = new Grid { ColumnSpacing = 6, Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent), };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Shape mark = swatch switch
        {
            ChartLegendSwatch.Dot => new Ellipse { Width = 8, Height = 8 },
            ChartLegendSwatch.Line => new Line
            {
                Width = 20,
                X1 = 1,
                X2 = 19,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            },
            _ => new Rectangle { Width = 10, Height = 10, RadiusX = 2, RadiusY = 2 },
        };
        mark.VerticalAlignment = VerticalAlignment.Center;
        mark.HighContrastAdjustment = ElementHighContrastAdjustment.None;
        var name = MakeLabel();
        var value = MakeLabel();
        value.Opacity = 0.76;
        Grid.SetColumn(name, 1);
        Grid.SetColumn(value, 2);
        row.Children.Add(mark);
        row.Children.Add(name);
        row.Children.Add(value);
        row.PointerEntered += (_, _) =>
        {
            if (this._highlightEnabled)
            {
                this.SetHovered(index);
            }
        };
        row.PointerExited += (_, _) =>
        {
            if (this._hovered == index)
            {
                this.SetHovered(-1);
            }
        };
        ElementLifetime.OnDetached(
            row, () =>
            {
                if (this._hovered == index)
                {
                    this.SetHovered(-1);
                }
            });
        var entry = new Entry(row, mark, name, value, swatch) { Toggle = this.IsInteractive ? this.CreateToggle(row, index) : null, };
        if (this._itemTemplate is not null)
        {
            this.ApplyItemTemplate(entry);
        }

        return entry;
    }

    private void ApplyItemTemplate(Entry entry)
    {
        var useDefault = this._itemTemplate is null;
        entry.Name.Visibility = useDefault ? Visibility.Visible : Visibility.Collapsed;
        if (useDefault)
        {
            entry.Value.Visibility = entry.Item?.ValueText is null ? Visibility.Collapsed : Visibility.Visible;
            if (entry.Presenter is { } existing)
            {
                entry.Row.Children.Remove(existing);
                entry.Presenter = null;
                entry.Item = null;
            }

            return;
        }

        var value = entry.Item?.ValueText ?? (entry.Value.Visibility == Visibility.Visible ? entry.Value.Text : null);
        entry.Value.Visibility = Visibility.Collapsed;
        entry.Item ??= new ChartLegendItem();
        entry.Item.Update(entry.Name.Text, value, entry.Mark.Fill, entry.Outline, entry.Pen, entry.Marker, entry.FillOpacity);
        if (entry.Presenter is null)
        {
            entry.Presenter = new ContentPresenter { Content = entry.Item };
            Grid.SetColumnSpan(entry.Presenter, 3);
            entry.Row.Children.Add(entry.Presenter);
        }

        entry.Presenter.ContentTemplate = this._itemTemplate;
    }

    private void SetHovered(int index)
    {
        if (this._hovered != index)
        {
            this._hovered = index;
            this._source.SetHovered(this, index);
        }
    }

    private StackPanel CreateScale(ChartLegendScale scale, Orientation orientation, DataTemplate? template)
    {
        var ramp = new StackPanel { Orientation = orientation, Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
        foreach (var entry in this._source.Entries)
        {
            if (template is not null)
            {
                var item = new ChartLegendItem();
                item.Update(entry.Name, null, entry.Fill, entry.Stroke);
                ramp.Children.Add(new ContentPresenter { Content = item, ContentTemplate = template });
                continue;
            }

            var swatch = new Border
            {
                Width = 11,
                Height = 11,
                CornerRadius = new CornerRadius(2),
                Background = entry.Fill,
                BorderThickness = new Thickness(entry.Stroke is null ? 0 : 1),
                BorderBrush = entry.Stroke,
                HighContrastAdjustment = ElementHighContrastAdjustment.None,
            };
            ToolTipService.SetToolTip(swatch, entry.Name);
            ramp.Children.Add(swatch);
        }

        var key = new StackPanel { Orientation = orientation, Spacing = 6, HorizontalAlignment = ChartLegend.GetAlignment(this._owner), };
        key.Children.Add(this.CreateScaleLabel(scale.Minimum));
        key.Children.Add(ramp);
        if (scale.Maximum is { } maximum)
        {
            key.Children.Add(this.CreateScaleLabel(maximum));
        }

        return key;
    }

    private TextBlock CreateScaleLabel(string text)
    {
        return new()
        {
            Text = text,
            Foreground = this._owner.Foreground,
            FontFamily = this._owner.FontFamily,
            FontSize = this._owner.FontSize,
            VerticalAlignment = VerticalAlignment.Center,
        };
    }

    private static TextBlock MakeLabel()
    {
        return new()
        {
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
        };
    }

    private sealed record Entry(Grid Row, Shape Mark, TextBlock Name, TextBlock Value, ChartLegendSwatch Swatch)
    {
        public ToggleButton? Toggle { get; init; }

        public FrameworkElement Root => (FrameworkElement?)this.Toggle ?? this.Row;

        public Brush? Outline
        {
            [WinRT.DynamicWindowsRuntimeCast(typeof(Line))]
            get => this.Mark is Line ? null : this.Mark.Stroke;
        }

        public Shape? Edge { get; set; }

        public double FillOpacity { get; set; } = 1;

        public ChartPen? Pen { get; set; }

        public ChartMarker? Marker { get; set; }

        public Path? Symbol { get; set; }

        public ChartLegendItem? Item { get; set; }

        public ContentPresenter? Presenter { get; set; }
    }
}
