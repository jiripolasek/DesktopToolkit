// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Controls;

public partial class HexEditor
{
    /// <summary>Identifies the <see cref="BytesPerRow"/> dependency property.</summary>
    public static readonly DependencyProperty BytesPerRowProperty = DependencyProperty.Register(
        nameof(BytesPerRow), typeof(int), typeof(HexEditor), new PropertyMetadata(HexEditorRow.DefaultBytesPerRow, OnBytesPerRowChanged));

    /// <summary>Identifies the <see cref="BytesPerRowMode"/> dependency property.</summary>
    public static readonly DependencyProperty BytesPerRowModeProperty = DependencyProperty.Register(
        nameof(BytesPerRowMode), typeof(HexEditorBytesPerRowMode), typeof(HexEditor),
        new PropertyMetadata(HexEditorBytesPerRowMode.Fixed, (sender, _) => ((HexEditor)sender).UpdateRowWidth()));

    /// <summary>Identifies the <see cref="ActualBytesPerRow"/> dependency property.</summary>
    public static readonly DependencyProperty ActualBytesPerRowProperty = DependencyProperty.Register(
        nameof(ActualBytesPerRow), typeof(int), typeof(HexEditor), new PropertyMetadata(HexEditorRow.DefaultBytesPerRow));

    /// <summary>Identifies the <see cref="ColumnBandSize"/> dependency property.</summary>
    public static readonly DependencyProperty ColumnBandSizeProperty = DependencyProperty.Register(
        nameof(ColumnBandSize), typeof(int), typeof(HexEditor), new PropertyMetadata(0, OnBandChanged));

    /// <summary>Identifies the <see cref="ColumnBandBrush"/> dependency property.</summary>
    public static readonly DependencyProperty ColumnBandBrushProperty = DependencyProperty.Register(
        nameof(ColumnBandBrush), typeof(Brush), typeof(HexEditor),
        new PropertyMetadata(null, (sender, _) => ((HexEditor)sender).UpdateColumns()));

    /// <summary>Identifies the <see cref="ColumnBandForeground"/> dependency property.</summary>
    public static readonly DependencyProperty ColumnBandForegroundProperty = DependencyProperty.Register(
        nameof(ColumnBandForeground), typeof(Brush), typeof(HexEditor), new PropertyMetadata(null, OnBandChanged));

    private readonly List<TextBlock> _byteLabels = [];
    private Style? _columnLabelStyle;
    private double _measuredCellWidth;

    /// <summary>Gets or sets the fixed number of bytes per row in this view. The default is 16.</summary>
    /// <remarks>Automatic modes retain this setting for the next switch to fixed sizing.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside the range 1 through 256.</exception>
    public int BytesPerRow
    {
        get => (int)this.GetValue(BytesPerRowProperty);
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, HexEditorRow.MaxBytesPerRow);
            this.SetValue(BytesPerRowProperty, value);
        }
    }

    /// <summary>Gets or sets how this view fits bytes to the viewport. The default is <see cref="HexEditorBytesPerRowMode.Fixed"/>.</summary>
    /// <remarks>Changing the width preserves the caret, selection and highlight offsets.</remarks>
    public HexEditorBytesPerRowMode BytesPerRowMode
    {
        get => (HexEditorBytesPerRowMode)this.GetValue(BytesPerRowModeProperty);
        set => this.SetValue(BytesPerRowModeProperty, value);
    }

    /// <summary>Gets the number of bytes in a full row. Before measurement this is <see cref="BytesPerRow"/>.</summary>
    public int ActualBytesPerRow => (int)this.GetValue(ActualBytesPerRowProperty);

    /// <summary>Number of bytes in each alternating column group. Zero disables banding.</summary>
    public int ColumnBandSize
    {
        get => (int)this.GetValue(ColumnBandSizeProperty);
        set => this.SetValue(ColumnBandSizeProperty, value);
    }

    /// <summary>Gets or sets the background of alternating byte column groups.</summary>
    public Brush? ColumnBandBrush
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(ColumnBandBrushProperty);
        set => this.SetValue(ColumnBandBrushProperty, value);
    }

    /// <summary>Foreground for bytes in alternating column groups in both panes. Null uses the normal text color.</summary>
    public Brush? ColumnBandForeground
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(ColumnBandForegroundProperty);
        set => this.SetValue(ColumnBandForegroundProperty, value);
    }

    /// <summary>Identifies the <see cref="ByteSeparatorInterval"/> dependency property.</summary>
    public static readonly DependencyProperty ByteSeparatorIntervalProperty = DependencyProperty.Register(
        nameof(ByteSeparatorInterval), typeof(int), typeof(HexEditor),
        new PropertyMetadata(0, (sender, _) => ((HexEditor)sender).UpdateColumns()));

    /// <summary>Identifies the <see cref="ByteSeparatorBrush"/> dependency property.</summary>
    public static readonly DependencyProperty ByteSeparatorBrushProperty = DependencyProperty.Register(
        nameof(ByteSeparatorBrush), typeof(Brush), typeof(HexEditor),
        new PropertyMetadata(null, (sender, _) => ((HexEditor)sender).UpdateColumns()));

    /// <summary>Number of bytes between separator lines in the hex pane. Zero disables separators.</summary>
    public int ByteSeparatorInterval
    {
        get => (int)this.GetValue(ByteSeparatorIntervalProperty);
        set => this.SetValue(ByteSeparatorIntervalProperty, value);
    }

    /// <summary>Gets or sets the brush used to draw byte separator lines.</summary>
    public Brush? ByteSeparatorBrush
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(ByteSeparatorBrushProperty);
        set => this.SetValue(ByteSeparatorBrushProperty, value);
    }

    private double CellWidth => !this._templateReady || this.ColumnRuler.Text.Length == 0
        ? 0 : this.ColumnRuler.ActualWidth / this.ColumnRuler.Text.Length;

    private static void OnBytesPerRowChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var editor = (HexEditor)sender;
        var width = (int)args.NewValue;
        if (width is < 1 or > HexEditorRow.MaxBytesPerRow)
        {
            editor.SetValue(BytesPerRowProperty, args.OldValue);
            throw new ArgumentOutOfRangeException(nameof(BytesPerRow));
        }

        editor.UpdateRowWidth();
    }

    private bool UpdateRowWidth()
    {
        var width = this.BytesPerRow;
        var mode = this.BytesPerRowMode;
        if (mode != HexEditorBytesPerRowMode.Fixed && this._templateReady && this._measuredCellWidth > 0 && this.Viewport.ActualWidth > 0)
        {
            var available = this.Viewport.ActualWidth - this.Padding.Left - this.Padding.Right;
            width = this._layout.FitBytesPerRow(available, this._measuredCellWidth, mode);
        }

        if (width == this._layout.BytesPerRow)
        {
            return false;
        }

        var revealCaret = this.IsLoaded && this._templateReady && this.IsCaretRowVisible;
        this._layout = this._layout with { BytesPerRow = width };
        this.UpdateColumnLabels();
        if (revealCaret)
        {
            this.Reveal(this._buffer.Caret);
            this.RevealColumn();
        }

        this.UpdateViewport(dataChanged: true);
        // Several writes before layout can leave the ruler at its original size.
        this.UpdateColumns();
        this.SetValue(ActualBytesPerRowProperty, this._layout.BytesPerRow);
        return true;
    }

    private void UpdateColumnLabels()
    {
        if (this.ColumnLabels is not { } labels)
        {
            return;
        }

        while (this._byteLabels.Count > this._layout.BytesPerRow)
        {
            labels.Children.Remove(this._byteLabels[^1]);
            this._byteLabels.RemoveAt(this._byteLabels.Count - 1);
        }

        for (var i = this._byteLabels.Count; i < this._layout.BytesPerRow; i++)
        {
            var label = new TextBlock
            {
                Style = this._columnLabelStyle, Text = i.ToString("X2", CultureInfo.InvariantCulture), TextAlignment = TextAlignment.Center
            };
            this._byteLabels.Add(label);
            labels.Children.Add(label);
        }
    }

    private void ColumnHeader_SizeChanged(object sender, SizeChangedEventArgs args)
    {
        if (this.ColumnHeaderClip is { } clip)
        {
            clip.Rect = new Windows.Foundation.Rect(0, 0, args.NewSize.Width, args.NewSize.Height);
        }
    }

    private static void OnBandChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var editor = (HexEditor)sender;
        if (editor.IsLoaded && editor._templateReady)
        {
            editor.UpdateColumns();
            foreach (RichTextBlock row in editor.Rows.Children)
            {
                editor.UpdateBandText(row);
            }
        }
    }

    private void UpdateBandText(RichTextBlock row)
    {
        var layer = row.TextHighlighters[BandHighlight];
        var ranges = layer.Ranges;
        var size = this.ColumnBandSize;
        if (size <= 0 || size >= this._layout.BytesPerRow || this.ColumnBandForeground is not { } foreground)
        {
            if (ranges.Count > 0)
            {
                ranges.Clear();
                row.InvalidateArrange();
            }

            return;
        }

        layer.Foreground = foreground;
        ranges.Clear();
        var ascii = this._layout.AsciiStart;
        var count = RowText(row).Length - ascii;
        for (var column = size; column < count; column += 2 * size)
        {
            var bytes = Math.Min(size, count - column);
            ranges.Add(new TextRange { StartIndex = this._layout.HexStart + column * 3, Length = bytes * 3 - 1 });
            ranges.Add(new TextRange { StartIndex = ascii + column, Length = bytes });
        }

        row.InvalidateArrange();
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Border))]
    private void UpdateColumns()
    {
        if (!this.IsLoaded || this.CellWidth <= 0)
        {
            return;
        }

        var cell = this.CellWidth;
        var hex = this._layout.HexStart;
        var ascii = this._layout.AsciiStart;
        for (var i = 0; i < this._byteLabels.Count; i++)
        {
            var label = this._byteLabels[i];
            label.Margin = new Thickness((hex + i * 3) * cell, 0, 0, 0);
            label.Width = 2 * cell;
        }

        if (this.AsciiLabel is { } asciiLabel)
        {
            asciiLabel.Margin = new Thickness(ascii * cell, 0, 0, 0);
        }

        if (this.OffsetDivider is { } offsetDivider)
        {
            offsetDivider.Margin = new Thickness((hex - 1.5) * cell, 0, 0, 0);
        }

        if (this.AsciiDivider is { } asciiDivider)
        {
            asciiDivider.Margin = new Thickness((ascii - 1.5) * cell, 0, 0, 0);
        }

        this.UpdateSeparators(hex, cell);

        if (this.ColumnBands is not { } bandLayer)
        {
            return;
        }

        var bands = bandLayer.Children;
        var count = 0;
        var size = this.ColumnBandSize;
        if (size > 0 && size < this._layout.BytesPerRow && this.Rows.ActualHeight > 0)
        {
            for (var column = size; column < this._layout.BytesPerRow; column += 2 * size)
            {
                var bytes = Math.Min(size, this._layout.BytesPerRow - column);
                PlaceBand(hex + column * 3 - 0.5, bytes * 3);
                PlaceBand(ascii + column, bytes);
            }
        }

        while (bands.Count > count)
        {
            bands.RemoveAt(bands.Count - 1);
        }

        void PlaceBand(double start, int width)
        {
            if (count == bands.Count)
            {
                bands.Add(new Border());
            }

            var band = (Border)bands[count++];
            Canvas.SetLeft(band, start * cell);
            band.Width = width * cell;
            band.Height = this.Rows.ActualHeight;
            band.Background = this.ColumnBandBrush;
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Border))]
    private void UpdateSeparators(int hex, double cell)
    {
        if (this.ByteSeparators is not { } separatorLayer)
        {
            return;
        }

        var lines = separatorLayer.Children;
        var count = 0;
        var interval = this.ByteSeparatorInterval;
        var height = this.Rows.ActualHeight;
        if (interval > 0 && interval < this._layout.BytesPerRow && height > 0 && this.ByteSeparatorBrush is { } brush)
        {
            for (var column = interval; column < this._layout.BytesPerRow; column += interval)
            {
                if (count == lines.Count)
                {
                    lines.Add(new Border { Width = 1 });
                }

                var line = (Border)lines[count++];
                Canvas.SetLeft(line, (hex + column * 3 - 0.5) * cell - 0.5);
                line.Height = height;
                line.Background = brush;
            }
        }

        while (lines.Count > count)
        {
            lines.RemoveAt(lines.Count - 1);
        }
    }
}
