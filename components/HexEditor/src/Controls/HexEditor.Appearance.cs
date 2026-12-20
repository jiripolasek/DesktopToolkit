// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI.ViewManagement;

namespace JPSoftworks.DesktopToolkit.Controls;

public partial class HexEditor
{
    // The byte row template draws these in order, with selection above the column bands.
    internal const int OffsetHighlight = 0;
    internal const int BandHighlight = 1;
    private const int CurrentRowHighlight = 2;
    private const int CurrentColumnHighlight = 3;
    internal const int InactiveHighlight = 4;
    internal const int ActiveHighlight = 5;

    /// <summary>Identifies the <see cref="ShowColumnHeaders"/> dependency property.</summary>
    public static readonly DependencyProperty ShowColumnHeadersProperty = DependencyProperty.Register(
        nameof(ShowColumnHeaders), typeof(bool), typeof(HexEditor),
        new PropertyMetadata(true, (sender, _) => ((HexEditor)sender).UpdateChromeVisibility()));

    /// <summary>Identifies the <see cref="ShowStatusBar"/> dependency property.</summary>
    public static readonly DependencyProperty ShowStatusBarProperty = DependencyProperty.Register(
        nameof(ShowStatusBar), typeof(bool), typeof(HexEditor),
        new PropertyMetadata(true, (sender, _) => ((HexEditor)sender).UpdateChromeVisibility()));

    /// <summary>Identifies the <see cref="SelectionBackground"/> dependency property.</summary>
    public static readonly DependencyProperty SelectionBackgroundProperty = RegisterBrush(nameof(SelectionBackground));

    /// <summary>Identifies the <see cref="SelectionForeground"/> dependency property.</summary>
    public static readonly DependencyProperty SelectionForegroundProperty = RegisterBrush(nameof(SelectionForeground));

    /// <summary>Identifies the <see cref="InactiveSelectionBorderBrush"/> dependency property.</summary>
    public static readonly DependencyProperty InactiveSelectionBorderBrushProperty = RegisterBrush(nameof(InactiveSelectionBorderBrush));

    /// <summary>Identifies the <see cref="InactiveSelectionBackground"/> dependency property.</summary>
    public static readonly DependencyProperty InactiveSelectionBackgroundProperty = RegisterBrush(nameof(InactiveSelectionBackground));

    /// <summary>Identifies the <see cref="InactiveSelectionForeground"/> dependency property.</summary>
    public static readonly DependencyProperty InactiveSelectionForegroundProperty = RegisterBrush(nameof(InactiveSelectionForeground));

    private readonly DispatcherTimer _caretBlink = new();
    private readonly UISettings _caretSettings = new();
    private bool _selectionLayoutPending;
    private bool _revealColumnAfterLayout;
    private bool _pointerOver;
    private bool _focusWithin;

    /// <summary>Shows the offset, hex byte and ASCII headings above the data rows.</summary>
    public bool ShowColumnHeaders
    {
        get => (bool)this.GetValue(ShowColumnHeadersProperty);
        set => this.SetValue(ShowColumnHeadersProperty, value);
    }

    /// <summary>Shows the status beneath the data rows. Automation status remains available when hidden.</summary>
    public bool ShowStatusBar
    {
        get => (bool)this.GetValue(ShowStatusBarProperty);
        set => this.SetValue(ShowStatusBarProperty, value);
    }

    /// <summary>Gets or sets the selection fill in the active pane.</summary>
    public Brush? SelectionBackground
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(SelectionBackgroundProperty);
        set => this.SetValue(SelectionBackgroundProperty, value);
    }

    /// <summary>Gets or sets the selected text brush in the active pane.</summary>
    public Brush? SelectionForeground
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(SelectionForegroundProperty);
        set => this.SetValue(SelectionForegroundProperty, value);
    }

    /// <summary>Gets or sets the selection outline brush in the other pane.</summary>
    public Brush? InactiveSelectionBorderBrush
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(InactiveSelectionBorderBrushProperty);
        set => this.SetValue(InactiveSelectionBorderBrushProperty, value);
    }

    /// <summary>Gets or sets the selection fill in the other pane and its fallback outline brush.</summary>
    public Brush? InactiveSelectionBackground
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(InactiveSelectionBackgroundProperty);
        set => this.SetValue(InactiveSelectionBackgroundProperty, value);
    }

    /// <summary>Gets or sets the selected text brush in the other pane.</summary>
    public Brush? InactiveSelectionForeground
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(InactiveSelectionForegroundProperty);
        set => this.SetValue(InactiveSelectionForegroundProperty, value);
    }

    private bool CanShowCaret => this.EditCaret is not null
                                 && this.IsEnabled
                                 && this._buffer.CanWriteByte(this._buffer.Caret)
                                 && this.FocusState != FocusState.Unfocused
                                 && this.OffsetPanel?.Visibility != Visibility.Visible;

    private void UpdateFieldState()
    {
        var state = this.BorderThickness == default ? "Normal" :
            !this.IsEnabled ? "Disabled" :
            this._focusWithin || this._menuOpen ? "Focused" :
            this._pointerOver ? "PointerOver" : "Normal";
        VisualStateManager.GoToState(this, state, false);
    }

    private static DependencyProperty RegisterBrush(string name)
    {
        return DependencyProperty.Register(
            name, typeof(Brush), typeof(HexEditor), new PropertyMetadata(
                null, (sender, _) =>
                {
                    var editor = (HexEditor)sender;
                    if (editor.IsLoaded && editor._templateReady)
                    {
                        editor.Rows.Children.Clear();
                        if (editor.SelectionOutline is { } outline)
                        {
                            outline.Data = null;
                        }

                        if (editor.SelectionFill is { } fill)
                        {
                            fill.Data = null;
                        }

                        editor.UpdateViewport(dataChanged: true);
                    }
                }));
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(RichTextBlock))]
    private RichTextBlock CreateRow()
    {
        var row = (RichTextBlock)this._rowTemplate!.LoadContent();
        row.SetValue(RowContentProperty, CreateRowContent(row));
        row.CharacterSpacing = this.CharacterSpacing;
        var inactive = row.TextHighlighters[InactiveHighlight];
        var active = row.TextHighlighters[ActiveHighlight];
        if (this.SelectionBackground is { } background)
        {
            active.Background = background;
        }

        if (this.SelectionForeground is { } foreground)
        {
            active.Foreground = foreground;
        }

        if (this.InactiveSelectionForeground is { } inactiveForeground)
        {
            inactive.Foreground = inactiveForeground;
        }

        return row;
    }

    private (RichTextBlock Row, Rect Bounds)? GetCharacterBounds(long offset)
    {
        var index = this._layout.RowIndex(offset) - this.FirstRow;
        if (index < 0 || index >= this.Rows.Children.Count)
        {
            return null;
        }

        var row = this.GetRow((int)index);
        var column = this._layout.Column(offset);
        var character = this._ascii
            ? this._layout.AsciiStart + column
            : this._layout.HexStart + (column * 3) + (this._buffer.LowNibble ? 1 : 0);
        if (offset == this._buffer.Length)
        {
            var insertion = RowTextPosition(row, 0, LogicalDirection.Forward)?.GetCharacterRect(LogicalDirection.Forward) ?? default;
            insertion.X = character * this.CellWidth;
            return insertion.Height > 0 ? (row, insertion) : null;
        }

        var position = RowTextPosition(row, character, LogicalDirection.Forward);
        return position?.GetCharacterRect(LogicalDirection.Forward) is { Height: > 0 } bounds ? (row, bounds) : null;
    }

    private void HideCaret()
    {
        this._caretBlink.Stop();
        if (this.EditCaret is { } caret)
        {
            caret.Visibility = Visibility.Collapsed;
        }
    }

    private void ClearSelectionVisuals()
    {
        if (this._templateReady)
        {
            this.Rows.LayoutUpdated -= this.ArrangeSelection;
        }

        this._selectionLayoutPending = false;
        if (this.SelectionOutline is { } outline)
        {
            outline.Data = null;
        }

        if (this.SelectionFill is { } fill)
        {
            fill.Data = null;
        }

        this.RangeHighlightsLayer?.Children.Clear();
        if (this.CurrentPositionLayer is { } shades)
        {
            shades.Visibility = Visibility.Collapsed;
        }

        this.HideCaret();
    }

    private void RequestSelectionLayout()
    {
        if (!this.IsLoaded || !this._templateReady || this.Rows.Children.Count == 0)
        {
            this.ClearSelectionVisuals();
            return;
        }

        if (!this.CanShowCaret)
        {
            this.HideCaret();
        }

        // A recycled row's text positions are valid after its next arrange.
        if (!this._selectionLayoutPending)
        {
            this._selectionLayoutPending = true;
            this.Rows.LayoutUpdated += this.ArrangeSelection;
            this.Rows.InvalidateArrange();
        }
    }

    private void ArrangeSelection(object? sender, object args)
    {
        if (!this._templateReady || !this._selectionLayoutPending)
        {
            return;
        }

        this.Rows.LayoutUpdated -= this.ArrangeSelection;
        this._selectionLayoutPending = false;
        this.PositionCurrentBackgrounds();
        this.PositionRangeHighlights();
        this.PositionSelectionOutline();
        this.UpdateHover(layoutChanged: true);
        if (this.CanShowCaret)
        {
            this.PositionCaret();
        }

        if (this._revealColumnAfterLayout)
        {
            this._revealColumnAfterLayout = false;
            this._pendingHorizontalOffset = 0;
            this.BringActiveCharacterIntoView();
        }
        else if (this._pendingHorizontalOffset > 0 && this.Viewport.ScrollableWidth > 0)
        {
            var offset = Math.Min(this._pendingHorizontalOffset, this.Viewport.ScrollableWidth);
            this._pendingHorizontalOffset = 0;
            this.Viewport.ChangeView(offset, null, null, disableAnimation: true);
        }
    }

    private void PositionSelectionOutline()
    {
        if (this.SelectionOutline is null && this.SelectionFill is null)
        {
            return;
        }

        // Each WinUI path needs its own geometry.
        var outline = new PathGeometry();
        var interior = new PathGeometry();
        var boundsByRow = new List<Rect>();
        foreach (RichTextBlock row in this.Rows.Children)
        {
            var ranges = row.TextHighlighters[InactiveHighlight].Ranges;
            if (ranges.Count == 0)
            {
                continue;
            }

            var range = ranges[0];
            var bounds = this.RangeBounds(row, range.StartIndex, range.Length);
            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                continue;
            }

            if (boundsByRow.Count > 0)
            {
                var previous = boundsByRow[^1];
                if (Math.Abs(previous.Bottom - bounds.Top) > 0.5 || previous.Right <= bounds.Left || bounds.Right <= previous.Left)
                {
                    AddSelectionFigure(outline, boundsByRow, isFilled: false);
                    AddSelectionFigure(interior, boundsByRow, isFilled: true);
                    boundsByRow.Clear();
                }
            }

            boundsByRow.Add(bounds);
        }

        if (boundsByRow.Count > 0)
        {
            AddSelectionFigure(outline, boundsByRow, isFilled: false);
            AddSelectionFigure(interior, boundsByRow, isFilled: true);
        }

        if (this.SelectionOutline is { } outlinePart)
        {
            if ((this.InactiveSelectionBorderBrush ?? this.InactiveSelectionBackground ?? this.SelectionBackground) is { } brush)
            {
                outlinePart.Stroke = brush;
            }
            else
            {
                outlinePart.ClearValue(Microsoft.UI.Xaml.Shapes.Shape.StrokeProperty);
            }

            outlinePart.Data = outline.Figures.Count > 0 ? outline : null;
        }

        if (this.SelectionFill is { } fillPart)
        {
            if ((this.InactiveSelectionBackground ?? this.SelectionBackground) is { } fill)
            {
                fillPart.Fill = fill;
            }
            else
            {
                fillPart.ClearValue(Microsoft.UI.Xaml.Shapes.Shape.FillProperty);
            }

            if (this.InactiveSelectionBackground is not null)
            {
                fillPart.Opacity = 1;
            }
            else
            {
                fillPart.ClearValue(OpacityProperty);
            }

            fillPart.Data = interior.Figures.Count > 0 ? interior : null;
        }
    }

    private static void AddSelectionFigure(PathGeometry geometry, List<Rect> bounds, bool isFilled)
    {
        var first = bounds[0];
        var last = bounds[^1];
        var edge = new PolyLineSegment();
        var points = edge.Points;
        points.Add(new Point(first.Right, first.Top));

        // Follow the right edge down and the left edge back up across each step.
        for (var index = 1; index < bounds.Count; index++)
        {
            var previous = bounds[index - 1];
            var current = bounds[index];
            if (previous.Right != current.Right)
            {
                points.Add(new Point(previous.Right, current.Top));
                points.Add(new Point(current.Right, current.Top));
            }
        }

        points.Add(new Point(last.Right, last.Bottom));
        points.Add(new Point(last.Left, last.Bottom));
        for (var index = bounds.Count - 1; index > 0; index--)
        {
            var current = bounds[index];
            var previous = bounds[index - 1];
            if (current.Left != previous.Left)
            {
                points.Add(new Point(current.Left, current.Top));
                points.Add(new Point(previous.Left, current.Top));
            }
        }

        var figure = new PathFigure { StartPoint = new Point(first.Left, first.Top), IsClosed = true, IsFilled = isFilled };
        figure.Segments.Add(edge);
        geometry.Figures.Add(figure);
    }

    private Rect RangeBounds(RichTextBlock row, int index, int length)
    {
        var start = RowTextPosition(row, index, LogicalDirection.Forward)?.GetCharacterRect(LogicalDirection.Forward);
        var end = RowTextPosition(row, index + length, LogicalDirection.Backward)?.GetCharacterRect(LogicalDirection.Backward);
        if (start is null || end is null || end.Value.X <= start.Value.X)
        {
            return default;
        }

        var origin = row.TransformToVisual(this.Rows).TransformPoint(new Point(start.Value.X, 0));
        return new Rect(origin.X, origin.Y, end.Value.X - start.Value.X, row.ActualHeight);
    }

    private static void PlaceMark(Border mark, Rect bounds)
    {
        Canvas.SetLeft(mark, bounds.X);
        Canvas.SetTop(mark, bounds.Y);
        mark.Width = bounds.Width;
        mark.Height = bounds.Height;
    }

    private void PositionCaret()
    {
        this._caretBlink.Stop();
        if (this.EditCaret is not { } caret || this.CaretPosition is not { } position)
        {
            return;
        }

        if (this.GetCharacterBounds(this._buffer.Caret) is not { } cell)
        {
            caret.Visibility = Visibility.Collapsed;
            return;
        }

        var bounds = cell.Row.TransformToVisual(this.Rows).TransformBounds(cell.Bounds);
        position.X = bounds.X;
        position.Y = bounds.Y;
        caret.Height = bounds.Height;
        caret.Width = Math.Max(1u, this._caretSettings.CaretWidth);
        caret.Background = this._buffer.Caret == this._buffer.Length
            ? this.Foreground
            : cell.Row.TextHighlighters[ActiveHighlight].Foreground;
        caret.Opacity = 1;
        caret.Visibility = Visibility.Visible;

        var interval = this._caretSettings.CaretBlinkRate;
        if (interval is > 0 and < uint.MaxValue && this._caretSettings.AnimationsEnabled)
        {
            this._caretBlink.Interval = TimeSpan.FromMilliseconds(interval);
            this._caretBlink.Start();
        }
    }
}
