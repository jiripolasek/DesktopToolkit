// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using SelectionPath = Microsoft.UI.Xaml.Shapes.Path;

namespace JPSoftworks.DesktopToolkit.Controls;

[TemplatePart(Name = "PART_Root", Type = typeof(FrameworkElement))]
[TemplatePart(Name = "PART_Viewport", Type = typeof(ScrollViewer))]
[TemplatePart(Name = "PART_RowSurface", Type = typeof(FrameworkElement))]
[TemplatePart(Name = "PART_Rows", Type = typeof(StackPanel))]
[TemplatePart(Name = "PART_ColumnRuler", Type = typeof(TextBlock))]
[TemplatePart(Name = "PART_Header", Type = typeof(FrameworkElement))]
[TemplatePart(Name = "PART_ColumnHeader", Type = typeof(FrameworkElement))]
[TemplatePart(Name = "PART_ColumnHeaderContent", Type = typeof(FrameworkElement))]
[TemplatePart(Name = "PART_ColumnLabels", Type = typeof(Grid))]
[TemplatePart(Name = "PART_OffsetLabel", Type = typeof(TextBlock))]
[TemplatePart(Name = "PART_AsciiLabel", Type = typeof(TextBlock))]
[TemplatePart(Name = "PART_OffsetDivider", Type = typeof(FrameworkElement))]
[TemplatePart(Name = "PART_AsciiDivider", Type = typeof(FrameworkElement))]
[TemplatePart(Name = "PART_ColumnBands", Type = typeof(Canvas))]
[TemplatePart(Name = "PART_CurrentPositionLayer", Type = typeof(Canvas))]
[TemplatePart(Name = "PART_CurrentRowFill", Type = typeof(Border))]
[TemplatePart(Name = "PART_CurrentHexColumnFill", Type = typeof(Border))]
[TemplatePart(Name = "PART_CurrentAsciiColumnFill", Type = typeof(Border))]
[TemplatePart(Name = "PART_RangeHighlightsLayer", Type = typeof(Canvas))]
[TemplatePart(Name = "PART_ByteSeparators", Type = typeof(Canvas))]
[TemplatePart(Name = "PART_SelectionFill", Type = typeof(SelectionPath))]
[TemplatePart(Name = "PART_SelectionOutline", Type = typeof(SelectionPath))]
[TemplatePart(Name = "PART_HoverMarks", Type = typeof(Canvas))]
[TemplatePart(Name = "PART_HexHover", Type = typeof(Border))]
[TemplatePart(Name = "PART_AsciiHover", Type = typeof(Border))]
[TemplatePart(Name = "PART_AppendHover", Type = typeof(Border))]
[TemplatePart(Name = "PART_EditCaret", Type = typeof(Border))]
[TemplatePart(Name = "PART_EmptyMessage", Type = typeof(TextBlock))]
[TemplatePart(Name = "PART_RowScroll", Type = typeof(ScrollBar))]
[TemplatePart(Name = "PART_OffsetPanel", Type = typeof(FrameworkElement))]
[TemplatePart(Name = "PART_OffsetBox", Type = typeof(TextBox))]
[TemplatePart(Name = "PART_SubmitOffsetButton", Type = typeof(ButtonBase))]
[TemplatePart(Name = "PART_CloseOffsetButton", Type = typeof(ButtonBase))]
[TemplatePart(Name = "PART_StatusBar", Type = typeof(FrameworkElement))]
[TemplatePart(Name = "PART_Status", Type = typeof(TextBlock))]
public partial class HexEditor
{
    private readonly PointerEventHandler _rowsPointerMoved;
    private DataTemplate? _rowTemplate;
    private bool _templateReady;
    private long _templateGeneration;
    private double _pendingHorizontalOffset;

    private RectangleGeometry RowSurfaceClip { get; set; } = null!;

    private RectangleGeometry? ColumnHeaderClip { get; set; }

    private TranslateTransform? ColumnHeaderScroll { get; set; }

    private TranslateTransform? CaretPosition { get; set; }

    private ScrollViewer Viewport { get; set; } = null!;

    private FrameworkElement RowSurface { get; set; } = null!;

    private StackPanel Rows { get; set; } = null!;

    private TextBlock ColumnRuler { get; set; } = null!;

    private FrameworkElement? Header { get; set; }

    private FrameworkElement? ColumnHeader { get; set; }

    private FrameworkElement? ColumnHeaderContent { get; set; }

    private Grid? ColumnLabels { get; set; }

    private TextBlock? OffsetLabel { get; set; }

    private TextBlock? AsciiLabel { get; set; }

    private FrameworkElement? OffsetDivider { get; set; }

    private FrameworkElement? AsciiDivider { get; set; }

    private Canvas? ColumnBands { get; set; }

    private Canvas? CurrentPositionLayer { get; set; }

    private Border? CurrentRowFill { get; set; }

    private Border? CurrentHexColumnFill { get; set; }

    private Border? CurrentAsciiColumnFill { get; set; }

    private Canvas? RangeHighlightsLayer { get; set; }

    private Canvas? ByteSeparators { get; set; }

    private SelectionPath? SelectionFill { get; set; }

    private SelectionPath? SelectionOutline { get; set; }

    private Canvas? HoverMarks { get; set; }

    private Border? HexHover { get; set; }

    private Border? AsciiHover { get; set; }

    private Border? AppendHover { get; set; }

    private Border? EditCaret { get; set; }

    private TextBlock? EmptyMessage { get; set; }

    private ScrollBar? RowScroll { get; set; }

    private FrameworkElement? OffsetPanel { get; set; }

    private TextBox? OffsetBox { get; set; }

    private ButtonBase? SubmitOffsetButton { get; set; }

    private ButtonBase? CloseOffsetButton { get; set; }

    private FrameworkElement? StatusBar { get; set; }

    private TextBlock? Status { get; set; }

    /// <inheritdoc/>
    [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    protected override void OnApplyTemplate()
    {
        var generation = this.ClearTemplate();
        if (generation != this._templateGeneration)
        {
            return;
        }

        base.OnApplyTemplate();
        var resources = this.ReadTemplateParts(apply: true);
        this._rowTemplate = resources?.ContainsKey("HexEditorByteRowTemplate") == true
            ? resources["HexEditorByteRowTemplate"] as DataTemplate
            : null;
        this._templateReady = this._rowTemplate is not null
                              && this.Viewport is not null
                              && this.RowSurface is not null
                              && this.Rows is not null
                              && this.ColumnRuler is not null;
        if (this._templateReady)
        {
            this.AttachTemplate(
                resources?.ContainsKey("HexEditorColumnLabelStyle") == true ? resources["HexEditorColumnLabelStyle"] as Style : null);
        }

        this.UpdateChromeVisibility();
        this.ApplyLocalizedText();
        this.UpdateFieldState();
        this.Refresh(dataChanged: true, revealCaret: false);
    }

    private long ClearTemplate()
    {
        var generation = ++this._templateGeneration;
        var rows = this._templateReady ? this.Rows : null;
        var prompt = this.OffsetPanel;
        var hover = this.HoverMarks;
        if (rows is not null)
        {
            if (this._pendingHorizontalOffset == 0)
            {
                this._pendingHorizontalOffset = this.Viewport.HorizontalOffset;
            }

            this.DetachTemplateHandlers();
        }

        this.ReadTemplateParts(apply: false);
        this._rowTemplate = null;
        this.RowSurfaceClip = null!;
        this.ColumnHeaderClip = null;
        this.ColumnHeaderScroll = null;
        this.CaretPosition = null;
        if (rows is null)
        {
            return generation;
        }

        this._selectionLayoutPending = false;
        this._offsetRequest = null;
        this.StopDragSelection();
        this._caretBlink.Stop();
        this._hoverPoint = null;
        this._hoverByte = null;
        this._hoverDelay.Stop();
        this.ProtectedCursor = null;
        this._offsetTip.IsOpen = false;

        // Collapsing the old prompt or releasing capture can reenter template application.
        if (hover is not null)
        {
            ToolTipService.SetToolTip(hover, null);
        }

        if (prompt is not null)
        {
            prompt.Visibility = Visibility.Collapsed;
        }

        rows.ReleasePointerCaptures();
        return generation;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ScrollViewer))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(StackPanel))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBlock))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Grid))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Canvas))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Border))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(SelectionPath))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ScrollBar))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBox))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ButtonBase))]
    private ResourceDictionary? ReadTemplateParts(bool apply)
    {
        DependencyObject? FindPart(string name)
        {
            return apply ? this.GetTemplateChild("PART_" + name) : null;
        }

        this.Viewport = (FindPart(nameof(this.Viewport)) as ScrollViewer)!;
        this.RowSurface = (FindPart(nameof(this.RowSurface)) as FrameworkElement)!;
        this.Rows = (FindPart(nameof(this.Rows)) as StackPanel)!;
        this.ColumnRuler = (FindPart(nameof(this.ColumnRuler)) as TextBlock)!;
        this.Header = FindPart(nameof(this.Header)) as FrameworkElement;
        this.ColumnHeader = FindPart(nameof(this.ColumnHeader)) as FrameworkElement;
        this.ColumnHeaderContent = FindPart(nameof(this.ColumnHeaderContent)) as FrameworkElement;
        this.ColumnLabels = FindPart(nameof(this.ColumnLabels)) as Grid;
        this.OffsetLabel = FindPart(nameof(this.OffsetLabel)) as TextBlock;
        this.AsciiLabel = FindPart(nameof(this.AsciiLabel)) as TextBlock;
        this.OffsetDivider = FindPart(nameof(this.OffsetDivider)) as FrameworkElement;
        this.AsciiDivider = FindPart(nameof(this.AsciiDivider)) as FrameworkElement;
        this.ColumnBands = FindPart(nameof(this.ColumnBands)) as Canvas;
        this.CurrentPositionLayer = FindPart(nameof(this.CurrentPositionLayer)) as Canvas;
        this.CurrentRowFill = FindPart(nameof(this.CurrentRowFill)) as Border;
        this.CurrentHexColumnFill = FindPart(nameof(this.CurrentHexColumnFill)) as Border;
        this.CurrentAsciiColumnFill = FindPart(nameof(this.CurrentAsciiColumnFill)) as Border;
        this.RangeHighlightsLayer = FindPart(nameof(this.RangeHighlightsLayer)) as Canvas;
        this.ByteSeparators = FindPart(nameof(this.ByteSeparators)) as Canvas;
        this.SelectionFill = FindPart(nameof(this.SelectionFill)) as SelectionPath;
        this.SelectionOutline = FindPart(nameof(this.SelectionOutline)) as SelectionPath;
        this.HoverMarks = FindPart(nameof(this.HoverMarks)) as Canvas;
        this.HexHover = FindPart(nameof(this.HexHover)) as Border;
        this.AsciiHover = FindPart(nameof(this.AsciiHover)) as Border;
        this.AppendHover = FindPart(nameof(this.AppendHover)) as Border;
        this.EditCaret = FindPart(nameof(this.EditCaret)) as Border;
        this.EmptyMessage = FindPart(nameof(this.EmptyMessage)) as TextBlock;
        this.RowScroll = FindPart(nameof(this.RowScroll)) as ScrollBar;
        this.OffsetPanel = FindPart(nameof(this.OffsetPanel)) as FrameworkElement;
        this.OffsetBox = FindPart(nameof(this.OffsetBox)) as TextBox;
        this.SubmitOffsetButton = FindPart(nameof(this.SubmitOffsetButton)) as ButtonBase;
        this.CloseOffsetButton = FindPart(nameof(this.CloseOffsetButton)) as ButtonBase;
        this.StatusBar = FindPart(nameof(this.StatusBar)) as FrameworkElement;
        this.Status = FindPart(nameof(this.Status)) as TextBlock;
        return (FindPart("Root") as FrameworkElement)?.Resources;
    }

    internal DependencyObject GetTemplatePart(string name)
    {
        return this.GetTemplateChild(name) ?? throw new InvalidOperationException($"Missing Hex Editor template part: {name}.");
    }

    private void AttachTemplate(Style? labelStyle)
    {
        this.ColumnRuler.Text = string.Empty;
        this.RowSurface.Clip = this.RowSurfaceClip = new RectangleGeometry();
        this.ColumnHeaderClip = null;
        if (this.ColumnHeader is { } header)
        {
            header.Clip = this.ColumnHeaderClip = new RectangleGeometry();
            header.SizeChanged += this.ColumnHeader_SizeChanged;
        }

        this.ColumnHeaderScroll = null;
        if (this.ColumnHeaderContent is { } headerContent)
        {
            headerContent.RenderTransform = this.ColumnHeaderScroll = new TranslateTransform();
        }

        this.CaretPosition = null;
        if (this.EditCaret is { } caret)
        {
            caret.RenderTransform = this.CaretPosition = new TranslateTransform();
        }

        if (this.HoverMarks is { } hover)
        {
            ToolTipService.SetToolTip(hover, this._offsetTip);
        }

        this._columnLabelStyle = labelStyle;
        this.UpdateColumnLabels();
        this.Viewport.SizeChanged += this.Viewport_SizeChanged;
        this.Viewport.ViewChanged += this.Viewport_ViewChanged;
        this.RowSurface.SizeChanged += this.RowSurface_SizeChanged;
        this.ColumnRuler.SizeChanged += this.ColumnRuler_SizeChanged;
        this.Rows.SizeChanged += this.Rows_SizeChanged;
        this.Rows.PointerPressed += this.Rows_PointerPressed;
        this.Rows.AddHandler(PointerMovedEvent, this._rowsPointerMoved, true);
        this.Rows.PointerReleased += this.Rows_PointerReleased;
        this.Rows.PointerCaptureLost += this.Rows_PointerEnded;
        this.Rows.PointerCanceled += this.Rows_PointerEnded;
        this.Rows.PointerExited += this.Rows_PointerExited;
        this.Rows.ContextRequested += this.Rows_ContextRequested;
        this.Rows.Tapped += this.Rows_Tapped;
        this.Rows.ManipulationDelta += this.Rows_ManipulationDelta;
        this.Rows.ManipulationStarted += this.Rows_ManipulationStarted;
        if (this.RowScroll is { } scroll)
        {
            scroll.ValueChanged += this.RowScroll_ValueChanged;
        }

        if (this.OffsetPanel is { } prompt)
        {
            prompt.KeyDown += this.OffsetPanel_KeyDown;
        }

        if (this.SubmitOffsetButton is { } submit)
        {
            submit.Click += this.SubmitOffset_Click;
        }

        if (this.CloseOffsetButton is { } close)
        {
            close.Click += this.CloseOffset_Click;
        }
    }

    private void DetachTemplateHandlers()
    {
        this.Rows.LayoutUpdated -= this.ArrangeSelection;
        this.Viewport.SizeChanged -= this.Viewport_SizeChanged;
        this.Viewport.ViewChanged -= this.Viewport_ViewChanged;
        this.RowSurface.SizeChanged -= this.RowSurface_SizeChanged;
        this.ColumnRuler.SizeChanged -= this.ColumnRuler_SizeChanged;
        this.Rows.SizeChanged -= this.Rows_SizeChanged;
        this.Rows.PointerPressed -= this.Rows_PointerPressed;
        this.Rows.RemoveHandler(PointerMovedEvent, this._rowsPointerMoved);
        this.Rows.PointerReleased -= this.Rows_PointerReleased;
        this.Rows.PointerCaptureLost -= this.Rows_PointerEnded;
        this.Rows.PointerCanceled -= this.Rows_PointerEnded;
        this.Rows.PointerExited -= this.Rows_PointerExited;
        this.Rows.ContextRequested -= this.Rows_ContextRequested;
        this.Rows.Tapped -= this.Rows_Tapped;
        this.Rows.ManipulationDelta -= this.Rows_ManipulationDelta;
        this.Rows.ManipulationStarted -= this.Rows_ManipulationStarted;
        if (this.ColumnHeader is { } header)
        {
            header.SizeChanged -= this.ColumnHeader_SizeChanged;
        }

        if (this.RowScroll is { } scroll)
        {
            scroll.ValueChanged -= this.RowScroll_ValueChanged;
        }

        if (this.OffsetPanel is { } prompt)
        {
            prompt.KeyDown -= this.OffsetPanel_KeyDown;
        }

        if (this.SubmitOffsetButton is { } submit)
        {
            submit.Click -= this.SubmitOffset_Click;
        }

        if (this.CloseOffsetButton is { } close)
        {
            close.Click -= this.CloseOffset_Click;
        }

        this._byteLabels.Clear();
        this._columnLabelStyle = null;
        this.CellWidth = 0;
        this._templateReady = false;
    }

    private void Viewport_SizeChanged(object sender, SizeChangedEventArgs args)
    {
        this.UpdateViewportSize();
    }

    private void UpdateViewportSize()
    {
        if (!this.UpdateRowWidth())
        {
            this.UpdateViewport();
        }
    }

    private void RowSurface_SizeChanged(object sender, SizeChangedEventArgs args)
    {
        if (this._templateReady && ReferenceEquals(sender, this.RowSurface))
        {
            this.UpdateRowClip();
        }
    }

    private bool IsCurrentRows(object sender)
    {
        return this._templateReady && ReferenceEquals(sender, this.Rows);
    }

    private void ColumnRuler_SizeChanged(object sender, SizeChangedEventArgs args)
    {
        if (!this._templateReady || !ReferenceEquals(sender, this.ColumnRuler) || this.ColumnRuler.Text.Length == 0)
        {
            return;
        }

        // ActualWidth preserves subpixel advances. WinUI omits the gap after the last glyph.
        var ruler = this.ColumnRuler;
        var scale = ruler.IsTextScaleFactorEnabled ? this._caretSettings.TextScaleFactor : 1;
        var gap = ruler.CharacterSpacing * ruler.FontSize * scale / 1000;
        var width = ruler.ActualWidth + gap;

        // Keep subpixel rounding of different ruler lengths from toggling the fitted width.
        if (gap != this._characterGap || Math.Abs(this.CellWidth * ruler.Text.Length - width) > 1)
        {
            this._characterGap = gap;
            this.CellWidth = width / ruler.Text.Length;
        }

        if (!this.UpdateRowWidth())
        {
            this.UpdateColumns();
        }
    }

    private void Rows_SizeChanged(object sender, SizeChangedEventArgs args)
    {
        this.UpdateColumns();
        this.UpdateViewport();
    }

    private void Rows_PointerReleased(object sender, PointerRoutedEventArgs args)
    {
        if (this.IsCurrentRows(sender))
        {
            this.Rows_PointerEnded(sender, args);
            this.Rows.ReleasePointerCapture(args.Pointer);
        }
    }

    private void Rows_ManipulationDelta(object sender, ManipulationDeltaRoutedEventArgs args)
    {
        if (this.IsCurrentRows(sender) && args.PointerDeviceType != PointerDeviceType.Mouse)
        {
            this.Pan(-args.Delta.Translation.Y);
        }
    }

    private void Rows_ManipulationStarted(object sender, ManipulationStartedRoutedEventArgs args)
    {
        if (this.IsCurrentRows(sender))
        {
            this._panRemainder = 0;
        }
    }

    private void UpdateChromeVisibility()
    {
        var headerVisibility = this.ShowColumnHeaders ? Visibility.Visible : Visibility.Collapsed;
        if (this.Header is { } header)
        {
            header.Visibility = headerVisibility;
        }

        if (this.ColumnHeader is { } labels)
        {
            labels.Visibility = headerVisibility;
        }

        if (this.StatusBar is { } status)
        {
            status.Visibility = this.ShowStatusBar ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
