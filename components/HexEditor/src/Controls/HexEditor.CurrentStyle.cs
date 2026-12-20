// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI.Text;

namespace JPSoftworks.DesktopToolkit.Controls;

public partial class HexEditor
{
    /// <summary>Identifies the <see cref="CurrentRowBackground"/> dependency property.</summary>
    public static readonly DependencyProperty CurrentRowBackgroundProperty = RegisterCurrentStyle(
        nameof(CurrentRowBackground), typeof(Brush), null);

    /// <summary>Identifies the <see cref="CurrentRowForeground"/> dependency property.</summary>
    public static readonly DependencyProperty CurrentRowForegroundProperty = RegisterCurrentStyle(
        nameof(CurrentRowForeground), typeof(Brush), null);

    /// <summary>Identifies the <see cref="CurrentColumnBackground"/> dependency property.</summary>
    public static readonly DependencyProperty CurrentColumnBackgroundProperty
        = RegisterCurrentStyle(nameof(CurrentColumnBackground), typeof(Brush), null);

    /// <summary>Identifies the <see cref="CurrentColumnForeground"/> dependency property.</summary>
    public static readonly DependencyProperty CurrentColumnForegroundProperty
        = RegisterCurrentStyle(nameof(CurrentColumnForeground), typeof(Brush), null);

    /// <summary>Identifies the <see cref="CurrentRowFontStyle"/> dependency property.</summary>
    public static readonly DependencyProperty CurrentRowFontStyleProperty = RegisterCurrentStyle(
        nameof(CurrentRowFontStyle), typeof(FontStyle), FontStyle.Normal);

    /// <summary>Identifies the <see cref="CurrentRowFontWeight"/> dependency property.</summary>
    public static readonly DependencyProperty CurrentRowFontWeightProperty = RegisterCurrentStyle(
        nameof(CurrentRowFontWeight), typeof(FontWeight), FontWeights.Normal);

    /// <summary>Identifies the <see cref="CurrentColumnFontStyle"/> dependency property.</summary>
    public static readonly DependencyProperty CurrentColumnFontStyleProperty
        = RegisterCurrentStyle(nameof(CurrentColumnFontStyle), typeof(FontStyle), FontStyle.Normal);

    /// <summary>Identifies the <see cref="CurrentColumnFontWeight"/> dependency property.</summary>
    public static readonly DependencyProperty CurrentColumnFontWeightProperty = RegisterCurrentStyle(
        nameof(CurrentColumnFontWeight), typeof(FontWeight), FontWeights.Normal);

    /// <summary>Gets or sets the background of the caret row.</summary>
    public Brush? CurrentRowBackground
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(CurrentRowBackgroundProperty);
        set => this.SetValue(CurrentRowBackgroundProperty, value);
    }

    /// <summary>Gets or sets the foreground of the caret row, including its offset.</summary>
    public Brush? CurrentRowForeground
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(CurrentRowForegroundProperty);
        set => this.SetValue(CurrentRowForegroundProperty, value);
    }

    /// <summary>Gets or sets the background of the caret's byte column in both panes.</summary>
    public Brush? CurrentColumnBackground
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(CurrentColumnBackgroundProperty);
        set => this.SetValue(CurrentColumnBackgroundProperty, value);
    }

    /// <summary>Gets or sets the foreground of the caret's byte column in both panes.</summary>
    public Brush? CurrentColumnForeground
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(CurrentColumnForegroundProperty);
        set => this.SetValue(CurrentColumnForegroundProperty, value);
    }

    /// <summary>Gets or sets the font style of the caret row. Normal inherits the editor style.</summary>
    public FontStyle CurrentRowFontStyle
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(FontStyle))]
        get => (FontStyle)this.GetValue(CurrentRowFontStyleProperty);
        set => this.SetValue(CurrentRowFontStyleProperty, value);
    }

    /// <summary>Gets or sets the font weight of the caret row. Normal inherits the editor weight.</summary>
    public FontWeight CurrentRowFontWeight
    {
        get => (FontWeight)this.GetValue(CurrentRowFontWeightProperty);
        set => this.SetValue(CurrentRowFontWeightProperty, value);
    }

    /// <summary>Gets or sets the font style of the caret column. Normal inherits the editor style.</summary>
    public FontStyle CurrentColumnFontStyle
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(FontStyle))]
        get => (FontStyle)this.GetValue(CurrentColumnFontStyleProperty);
        set => this.SetValue(CurrentColumnFontStyleProperty, value);
    }

    /// <summary>Gets or sets the font weight of the caret column. Normal inherits the editor weight.</summary>
    public FontWeight CurrentColumnFontWeight
    {
        get => (FontWeight)this.GetValue(CurrentColumnFontWeightProperty);
        set => this.SetValue(CurrentColumnFontWeightProperty, value);
    }

    private static DependencyProperty RegisterCurrentStyle(string name, Type type, object? defaultValue)
    {
        return DependencyProperty.Register(
            name, type, typeof(HexEditor), new PropertyMetadata(defaultValue, (sender, _) => ((HexEditor)sender).UpdateViewport()));
    }

    private void UpdateCurrentText(RichTextBlock row, long offset)
    {
        var currentRow = this._layout.RowIndex(offset) == this._layout.RowIndex(this._buffer.Caret);
        var style = currentRow ? this.CurrentRowFontStyle : FontStyle.Normal;
        var weight = currentRow ? this.CurrentRowFontWeight : FontWeights.Normal;
        var column = this._layout.Column(this._buffer.Caret);
        var hex = this._layout.HexStart + column * 3;
        var ascii = this._layout.AsciiStart + column;
        var content = GetRowContent(row);
        content.ApplyRowStyle(row, style, weight);
        var hasByte = ascii < content.Text.Length;
        content.ApplyColumnStyle(hasByte ? hex : -1, ascii, this.CurrentColumnFontStyle, this.CurrentColumnFontWeight);

        SetCurrentForeground(
            row, row.TextHighlighters[CurrentRowHighlight], currentRow ? this.CurrentRowForeground : null, 0, content.Text.Length);
        SetCurrentForeground(
            row, row.TextHighlighters[CurrentColumnHighlight], hasByte ? this.CurrentColumnForeground : null, hex, 2, ascii);
    }

    private static void SetCurrentForeground(RichTextBlock row, TextHighlighter layer, Brush? brush, int start, int length, int ascii = -1)
    {
        var ranges = layer.Ranges;
        if (brush is null || length == 0)
        {
            if (ranges.Count > 0)
            {
                ranges.Clear();
                row.InvalidateArrange();
            }

            return;
        }

        if (layer.Foreground == brush
            && ranges.Count == (ascii < 0 ? 1 : 2)
            && ranges[0].StartIndex == start
            && ranges[0].Length == length
            && (ascii < 0 || ranges[1].StartIndex == ascii))
        {
            return;
        }

        layer.Foreground = brush;
        ranges.Clear();
        ranges.Add(new TextRange { StartIndex = start, Length = length });
        if (ascii >= 0)
        {
            ranges.Add(new TextRange { StartIndex = ascii, Length = 1 });
        }

        row.InvalidateArrange();
    }

    private void PositionCurrentBackgrounds()
    {
        if (this.CurrentPositionLayer is not { } layer
            || this.CurrentRowFill is not { } rowFill
            || this.CurrentHexColumnFill is not { } hexFill
            || this.CurrentAsciiColumnFill is not { } asciiFill)
        {
            return;
        }

        var rowBrush = this.CurrentRowBackground;
        var columnBrush = this.CurrentColumnBackground;
        if (rowBrush is null && columnBrush is null)
        {
            layer.Visibility = Visibility.Collapsed;
            return;
        }

        layer.Visibility = Visibility.Visible;
        var rowIndex = this._layout.RowIndex(this._buffer.Caret) - this.FirstRow;
        if (rowBrush is not null && rowIndex >= 0 && rowIndex < this.Rows.Children.Count)
        {
            var row = this.GetRow((int)rowIndex);
            var position = row.TransformToVisual(this.Rows).TransformPoint(default);
            Position(rowFill, rowBrush, new Rect(0, position.Y, this.RowSurface.ActualWidth, row.ActualHeight));
        }
        else
        {
            rowFill.Visibility = Visibility.Collapsed;
        }

        if (columnBrush is not null && this.CellWidth > 0)
        {
            var column = this._layout.Column(this._buffer.Caret);
            var cell = this.CellWidth;
            var height = this.Rows.ActualHeight;
            Position(hexFill, columnBrush, new Rect((this._layout.HexStart + column * 3 - 0.5) * cell, 0, cell * 3, height));
            Position(asciiFill, columnBrush, new Rect((this._layout.AsciiStart + column) * cell, 0, cell, height));
        }
        else
        {
            hexFill.Visibility = asciiFill.Visibility = Visibility.Collapsed;
        }

        static void Position(Border mark, Brush brush, Rect bounds)
        {
            PlaceMark(mark, bounds);
            mark.Background = brush;
            mark.Visibility = Visibility.Visible;
        }
    }
}
