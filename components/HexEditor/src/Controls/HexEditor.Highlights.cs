// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls;

public partial class HexEditor
{
    /// <summary>Identifies the <see cref="HighlightBackground"/> dependency property.</summary>
    public static readonly DependencyProperty HighlightBackgroundProperty = DependencyProperty.Register(
        nameof(HighlightBackground), typeof(Brush), typeof(HexEditor),
        new PropertyMetadata(null, (sender, _) =>
        {
            var editor = (HexEditor)sender;
            if (editor.IsLoaded)
            {
                editor.RequestSelectionLayout();
            }
        }));

    /// <summary>Gets the host highlights in paint order. Update this collection on the UI thread.</summary>
    public ObservableCollection<HexEditorHighlight> Highlights { get; } = [];

    /// <summary>Gets or sets the background for highlights that use the editor's theme color.</summary>
    public Brush? HighlightBackground
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(HighlightBackgroundProperty);
        set => this.SetValue(HighlightBackgroundProperty, value);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Border))]
    private void PositionRangeHighlights()
    {
        if (this.RangeHighlightsLayer is not { } layer)
        {
            return;
        }

        var visuals = layer.Children;
        var count = 0;
        if (this.Highlights.Count > 0)
        {
            var start = this._firstRow * HexEditorRow.BytesPerRow;
            var end = start + Math.Min(this._buffer.Length - start, (long)this.Rows.Children.Count * HexEditorRow.BytesPerRow);
            var hex = HexEditorRow.HexStart(this._digits);
            var ascii = HexEditorRow.AsciiStart(this._digits);
            var defaultBackground = this.HighlightBackground;
            foreach (var highlight in this.Highlights)
            {
                var offset = Math.Max(start, highlight.Offset);
                var limit = Math.Min(end, highlight.Offset + highlight.Length);
                if (offset >= limit || (highlight.Background ?? defaultBackground) is not { } brush)
                {
                    continue;
                }

                while (offset < limit)
                {
                    var column = (int)(offset % HexEditorRow.BytesPerRow);
                    var length = (int)Math.Min(limit - offset, HexEditorRow.BytesPerRow - column);
                    var row = this.GetRow((int)(offset / HexEditorRow.BytesPerRow - this._firstRow));
                    PlaceHighlight(this.RangeBounds(row, hex + column * 3, length * 3 - 1), brush);
                    PlaceHighlight(this.RangeBounds(row, ascii + column, length), brush);
                    offset += length;
                }
            }
        }

        while (visuals.Count > count)
        {
            visuals.RemoveAt(visuals.Count - 1);
        }

        void PlaceHighlight(Rect bounds, Brush brush)
        {
            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                return;
            }

            if (count == visuals.Count)
            {
                visuals.Add(new Border());
            }

            var visual = (Border)visuals[count++];
            PlaceMark(visual, bounds);
            visual.Background = brush;
        }
    }
}
