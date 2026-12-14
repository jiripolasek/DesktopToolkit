// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Input;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>A keyboard-accessible editor for a seekable byte document.</summary>
public partial class HexEditor : Control
{
    /// <summary>Raised after a user edit has been applied to the draft.</summary>
    public event EventHandler? Edited;

    /// <summary>Occurs when <see cref="SelectionStart"/> or <see cref="SelectionLength"/> changes.</summary>
    public event EventHandler? SelectionChanged;

    /// <summary>Identifies the <see cref="Document"/> dependency property.</summary>
    public static readonly DependencyProperty DocumentProperty = DependencyProperty.Register(
        nameof(Document), typeof(HexDocument), typeof(HexEditor), new PropertyMetadata(null, OnDocumentChanged));

    /// <summary>Identifies the <see cref="IsReadOnly"/> dependency property.</summary>
    public static readonly DependencyProperty IsReadOnlyProperty = DependencyProperty.Register(
        nameof(IsReadOnly), typeof(bool), typeof(HexEditor), new PropertyMetadata(false, OnEditOptionsChanged));

    /// <summary>Identifies the <see cref="IsFixedLength"/> dependency property.</summary>
    public static readonly DependencyProperty IsFixedLengthProperty = DependencyProperty.Register(
        nameof(IsFixedLength), typeof(bool), typeof(HexEditor), new PropertyMetadata(false, OnEditOptionsChanged));

    /// <summary>Identifies the <see cref="MaxLength"/> dependency property.</summary>
    public static readonly DependencyProperty MaxLengthProperty = DependencyProperty.Register(
        nameof(MaxLength), typeof(long), typeof(HexEditor), new PropertyMetadata(0L, OnMaxLengthChanged));

    private readonly HexEditorBuffer _buffer = new();
    private long _scrollAnchor;
    private long? _pendingScrollOffset;
    private (long Start, long Length) _reportedSelection;
    private int _pageRows = 1;
    private HexEditorRow _layout = new(8);
    private bool _settingScroll;
    private bool _ascii;
    private string _automationValue = string.Empty;
    private bool _automationReadOnly = true;
    private long? _detachedRevision;

    /// <summary>The editable draft. The caller owns its backing stream.</summary>
    public HexDocument? Document
    {
        get => (HexDocument?)this.GetValue(DocumentProperty);
        set => this.SetValue(DocumentProperty, value);
    }

    /// <summary>Gets or sets whether this view allows edits.</summary>
    public bool IsReadOnly
    {
        get => (bool)this.GetValue(IsReadOnlyProperty);
        set => this.SetValue(IsReadOnlyProperty, value);
    }

    /// <summary>Restricts this view to overwriting existing bytes.</summary>
    public bool IsFixedLength
    {
        get => (bool)this.GetValue(IsFixedLengthProperty);
        set => this.SetValue(IsFixedLengthProperty, value);
    }

    /// <summary>Maximum byte count for user input. Zero allows unrestricted growth.</summary>
    public long MaxLength
    {
        get => (long)this.GetValue(MaxLengthProperty);
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            this.SetValue(MaxLengthProperty, value);
        }
    }

    /// <summary>Gets the zero-based start of the selection or the caret offset.</summary>
    public long SelectionStart => this.HasStaleDetachedSelection ? 0 : this._buffer.SelectionStart;

    /// <summary>Gets the length of the selection in bytes.</summary>
    public long SelectionLength => this.HasStaleDetachedSelection ? 0 : this._buffer.SelectionLength;

    private bool HasStaleDetachedSelection => this._detachedRevision is { } revision && this.Document?.Revision != revision;

    // At one byte per row the append row can have index long.MaxValue.
    private long LastRow => this._buffer.Document is null || (!this._buffer.CanResize && this._buffer.Length == 0)
        ? -1
        : this._layout.RowIndex(this._buffer.LastPosition);

    private long MaxFirstRow => Math.Max(0, this.LastRow - (this._pageRows - 1));

    // Clamp the visible row without losing the requested byte when a wider page reaches the end.
    private long FirstRow
    {
        get => Math.Min(this._layout.RowIndex(this._scrollAnchor), this.MaxFirstRow);
        set
        {
            if (value != this.FirstRow)
            {
                this._scrollAnchor = this._layout.RowOffset(value);
            }
        }
    }

    private bool IsCaretRowVisible
    {
        get
        {
            var index = this._layout.RowIndex(this._buffer.Caret) - this.FirstRow;
            return index >= 0 && index < this._pageRows;
        }
    }

    private double RowViewportHeight => Math.Max(0, this.Viewport.ViewportHeight - this.Padding.Top - this.Padding.Bottom);

    private double VisibleRowsHeight => Math.Min(this.Rows.ActualHeight, this.RowViewportHeight);

    private double RowHeight => this.Rows.Children.Count > 0 && this.Rows.Children[0] is FrameworkElement { ActualHeight: > 0 } row
        ? row.ActualHeight
        : this.FontSize * 1.5;

    /// <summary>Initializes a new hex editor.</summary>
    public HexEditor()
    {
        this.DefaultStyleKey = typeof(HexEditor);
        this._rowsPointerMoved = new PointerEventHandler(this.Rows_PointerMoved);
        this.InitializeMenu();
        this.InitializeHover();
        this.Highlights.CollectionChanged += (_, _) => this.RequestSelectionLayout();
        this.ApplyLocalizedText();
        WinUIResourceStrings.ObserveChanges(this, this.ApplyLocalizedText);
        this.CharacterReceived += this.Editor_CharacterReceived;
        this.KeyDown += this.Editor_KeyDown;
        this.PointerEntered += (_, _) =>
        {
            this._pointerOver = true;
            this.UpdateFieldState();
        };
        this.PointerExited += (_, _) =>
        {
            this._pointerOver = false;
            this.UpdateFieldState();
        };
        this.GotFocus += (_, args) =>
        {
            if (ReferenceEquals(args.OriginalSource, this) && this.OffsetPanel?.Visibility == Visibility.Visible)
            {
                this.ResetOffsetPrompt();
            }

            this._focusWithin = true;
            this.UpdateFieldState();
        };
        this.LostFocus += (_, _) =>
        {
            this._focusWithin = false;
            this.UpdateFieldState();
        };
        this.RegisterPropertyChangedCallback(
            CharacterSpacingProperty, (_, _) =>
            {
                if (!this._templateReady)
                {
                    return;
                }

                foreach (RichTextBlock row in this.Rows.Children)
                {
                    row.CharacterSpacing = this.CharacterSpacing;
                }

                this.RequestSelectionLayout();
            });
        this.RegisterPropertyChangedCallback(TemplateProperty, (_, _) => this.ClearTemplate());
        this.RegisterPropertyChangedCallback(PaddingProperty, (_, _) => this.UpdateViewportSize());
        this.RegisterPropertyChangedCallback(BorderThicknessProperty, (_, _) => this.UpdateFieldState());
        this.RegisterPropertyChangedCallback(FocusStateProperty, (_, _) => this.RequestSelectionLayout());
        this.IsEnabledChanged += (_, _) =>
        {
            this.UpdateFieldState();
            if (!this.IsEnabled)
            {
                this.StopDragSelection();
                this.Rows?.ReleasePointerCaptures();
                this.ClearHover();
            }

            this.RequestSelectionLayout();
        };
        this.ActualThemeChanged += (_, _) => this.RequestSelectionLayout();
        this._caretBlink.Tick += (_, _) =>
        {
            if (this.EditCaret is { } caret)
            {
                caret.Opacity = caret.Opacity == 0 ? 1 : 0;
            }
        };
        this._dragScrollTimer.Tick += (_, _) => this.ExtendDragSelectionAtEdge();
        this.AddHandler(PointerWheelChangedEvent, new PointerEventHandler(this.Editor_PointerWheelChanged), true);
        this.Loaded += (_, _) =>
        {
            this.InvalidateDetachedSelection();
            this._detachedRevision = null;
            this.UpdateFieldState();
            if (this.Document is { } document)
            {
                document.ViewEdited -= this.OtherViewEdited;
                document.ViewEdited += this.OtherViewEdited;
            }

            this._buffer.SetEditOptions(this.IsReadOnly, this.IsFixedLength);
            this.UpdateRowWidth();
            var scrollOffset = this._pendingScrollOffset ?? -1;
            this._pendingScrollOffset = null;
            var scrollRequested = this.IsScrollableOffset(scrollOffset);
            if (scrollRequested)
            {
                this._scrollAnchor = scrollOffset;
            }

            this.Refresh(dataChanged: true, revealCaret: !scrollRequested);
            this.UpdateColumns();
            if (!scrollRequested && this._buffer.HasSelection)
            {
                this.RevealColumn();
            }
        };
        ElementLifetime.OnDetached(
            this, () =>
            {
                this._templateGeneration++;
                this._pointerOver = this._focusWithin = false;
                this.StopDragSelection();
                this.ResetOffsetPrompt();
                this.ClearHover();
                this._editCursor?.Dispose();
                this._editCursor = null;
                this.ClearSelectionVisuals();
                if (this.Document is { } document)
                {
                    document.ViewEdited -= this.OtherViewEdited;
                    this._detachedRevision = document.Revision;
                }
            });
    }

    /// <inheritdoc/>
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new HexEditorAutomationPeer(this);
    }

    private static void OnDocumentChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var editor = (HexEditor)sender;
        if (args.OldValue is HexDocument oldDocument)
        {
            oldDocument.ViewEdited -= editor.OtherViewEdited;
        }

        if (editor.IsLoaded && args.NewValue is HexDocument newDocument)
        {
            newDocument.ViewEdited += editor.OtherViewEdited;
        }

        editor.StopDragSelection();
        editor.Rows?.ReleasePointerCaptures();
        editor.ResetOffsetPrompt();
        editor.ClearHover();
        var document = (HexDocument?)args.NewValue;
        editor._buffer.Load(document);
        editor._detachedRevision = editor.IsLoaded ? null : document?.Revision;
        editor._scrollAnchor = 0;
        editor._pendingScrollOffset = null;
        editor._pendingHorizontalOffset = 0;
        editor._revealColumnAfterLayout = false;
        editor.Refresh(dataChanged: true);
    }

    private void InvalidateDetachedSelection()
    {
        if (this.HasStaleDetachedSelection)
        {
            this._buffer.MoveTo(0);
            this._scrollAnchor = 0;
            this._detachedRevision = this.Document?.Revision;
        }
    }

    private static void OnEditOptionsChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var editor = (HexEditor)sender;
        editor._buffer.SetEditOptions(editor.IsReadOnly, editor.IsFixedLength);
        editor.Refresh(dataChanged: true, revealCaret: false);
    }

    private static void OnMaxLengthChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var editor = (HexEditor)sender;
        var length = (long)args.NewValue;
        if (length < 0)
        {
            editor.SetValue(MaxLengthProperty, args.OldValue);
            throw new ArgumentOutOfRangeException(nameof(MaxLength));
        }

        editor._buffer.MaxLength = length;
        if (editor.IsLoaded)
        {
            editor.UpdateStatus();
            editor.RequestSelectionLayout();
        }
    }

    /// <summary>Scrolls to an existing offset and selects up to the requested number of bytes.</summary>
    public void Highlight(long offset, long length)
    {
        this.InvalidateDetachedSelection();
        if (offset < 0 || offset >= this._buffer.Length || length <= 0)
        {
            this.NotifySelectionChanged();
            return;
        }

        this._pendingScrollOffset = null;
        this._buffer.Select(offset, length);
        this.Reveal(offset);
        this.Refresh(revealCaret: false);
        this.RevealColumn();
    }

    /// <summary>Scrolls the row containing an offset to the top when possible, without changing the caret or selection.</summary>
    /// <param name="offset">The zero-based byte offset. Offsets outside the document's navigable range are ignored.</param>
    public void ScrollToOffset(long offset)
    {
        if (!this.IsScrollableOffset(offset))
        {
            return;
        }

        if (!this.IsLoaded)
        {
            this._pendingScrollOffset = offset;
            return;
        }

        this._scrollAnchor = offset;
        this.UpdateViewport();
    }

    private bool IsScrollableOffset(long offset)
    {
        return offset >= 0 && offset <= this._buffer.LastPosition && this.LastRow >= 0;
    }

    private void Reveal(long offset)
    {
        var row = this._layout.RowIndex(offset);
        this.FirstRow = Math.Clamp(this.FirstRow, Math.Max(0, row - this._pageRows + 1), row);
    }

    private void Refresh(bool dataChanged = false, bool revealCaret = true)
    {
        if (revealCaret)
        {
            this.Reveal(this._buffer.Caret);
        }

        if (this.UpdateViewport(dataChanged))
        {
            this.UpdateStatus();
        }

        this.NotifySelectionChanged();
    }

    private void NotifySelectionChanged()
    {
        var selection = (this.SelectionStart, this.SelectionLength);
        if (this._reportedSelection != selection)
        {
            this._reportedSelection = selection;
            var notifications = new EditNotifications();
            notifications.Invoke(this.SelectionChanged, handler => handler(this, EventArgs.Empty));
            notifications.ThrowIfFailed();
        }
    }

    private bool UpdateViewport(bool dataChanged = false)
    {
        if (!this.IsLoaded || !this._templateReady)
        {
            return false;
        }

        var rowsInViewport = this.RowViewportHeight / this.RowHeight;
        var caretWasVisible = this.IsCaretRowVisible;
        this._pageRows = Math.Max(1, (int)rowsInViewport);
        this.UpdateRowClip();
        if (caretWasVisible)
        {
            this.Reveal(this._buffer.Caret);
        }

        this._scrollAnchor = Math.Min(this._scrollAnchor, this._buffer.LastPosition);
        if (this.RowScroll is { } scroll)
        {
            this._settingScroll = true;
            try
            {
                scroll.Maximum = this.MaxFirstRow;
                scroll.ViewportSize = scroll.LargeChange = this._pageRows;
                scroll.Value = this.FirstRow;
                scroll.Visibility = this.MaxFirstRow > 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            finally
            {
                this._settingScroll = false;
            }
        }

        var digits = this._buffer.LastPosition > uint.MaxValue ? 16 : 8;
        if (this._layout.Digits != digits || this.ColumnRuler.Text.Length != this._layout.CharacterCount)
        {
            this._layout = this._layout with { Digits = digits };
            dataChanged = true;
            this.ColumnRuler.Text = new string('0', this._layout.CharacterCount);
        }

        var realizedRows = Math.Max(this._pageRows, (int)Math.Ceiling(rowsInViewport));
        var count = (int)Math.Min(realizedRows - 1, this.LastRow - this.FirstRow) + 1;
        if (this.EmptyMessage is { } emptyMessage)
        {
            emptyMessage.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        while (this.Rows.Children.Count > count)
        {
            this.Rows.Children.RemoveAt(this.Rows.Children.Count - 1);
        }

        Span<byte> bytes = stackalloc byte[this._layout.BytesPerRow];
        try
        {
            for (var i = 0; i < count; i++)
            {
                if (i == this.Rows.Children.Count)
                {
                    this.Rows.Children.Add(this.CreateRow());
                }

                var row = this.GetRow(i);
                var offset = this._layout.RowOffset(this.FirstRow + i);
                if (dataChanged || row.Tag is not long previous || previous != offset)
                {
                    var read = this.Document!.Read(offset, bytes);
                    GetRowContent(row).Text = this._layout.Format(bytes[..read], offset);
                    row.Tag = offset;
                    var address = row.TextHighlighters[OffsetHighlight].Ranges;
                    address.Clear();
                    address.Add(new TextRange { StartIndex = 0, Length = digits });
                    this.UpdateBandText(row);
                }

                this.UpdateCurrentText(row, offset);
                this.UpdateHighlight(row, offset);
            }

            this.RequestSelectionLayout();
            return true;
        }
        catch (Exception ex) when (IsSourceError(ex))
        {
            this.Rows.Children.Clear();
            this.ClearHover();
            this.ClearSelectionVisuals();
            this.ShowStatus(ex.Message);
            return false;
        }
    }

    private void UpdateRowClip()
    {
        Windows.Foundation.Rect bounds = new(0, 0, this.RowSurface.ActualWidth, this.RowViewportHeight);
        if (this.RowSurfaceClip.Rect != bounds)
        {
            this.RowSurfaceClip.Rect = bounds;
        }
    }

    private void UpdateHighlight(RichTextBlock row, long offset)
    {
        var active = row.TextHighlighters[ActiveHighlight].Ranges;
        var first = this.SelectionStart;
        var last = first + (this.SelectionLength - 1);
        var start = Math.Max(first, offset) - offset;
        var end = Math.Min(last - offset, this._layout.BytesPerRow - 1);
        if (start > end && active.Count == 0)
        {
            return;
        }

        var inactive = row.TextHighlighters[InactiveHighlight].Ranges;
        active.Clear();
        inactive.Clear();
        // WinUI can keep painting the previous ranges until the row is arranged again.
        row.InvalidateArrange();
        if (start > end)
        {
            return;
        }

        var hex = new TextRange
        {
            StartIndex = this._layout.HexStart + ((int)start * 3), Length = (int)((end - start) * 3) + 2
        };
        var ascii = new TextRange { StartIndex = this._layout.AsciiStart + (int)start, Length = (int)(end - start) + 1 };
        active.Add(this._ascii ? ascii : hex);
        inactive.Add(this._ascii ? hex : ascii);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(RichTextBlock))]
    private RichTextBlock GetRow(int index)
    {
        return (RichTextBlock)this.Rows.Children[index];
    }

    private void Viewport_ViewChanged(object? sender, ScrollViewerViewChangedEventArgs args)
    {
        if (!this._templateReady || !ReferenceEquals(sender, this.Viewport))
        {
            return;
        }

        if (this.ColumnHeaderScroll is { } headerScroll)
        {
            headerScroll.X = -this.Viewport.HorizontalOffset;
        }

        this.UpdateHover(layoutChanged: true);
    }

    private void RowScroll_ValueChanged(object sender, RangeBaseValueChangedEventArgs args)
    {
        if (!this._settingScroll && this.RowScroll is { } scroll && ReferenceEquals(sender, scroll))
        {
            this.FirstRow = args.NewValue >= scroll.Maximum ? this.MaxFirstRow : (long)Math.Round(args.NewValue);
            this.UpdateViewport();
        }
    }

    private void ScrollRows(long delta)
    {
        this.FirstRow += Math.Clamp(delta, -this.FirstRow, this.MaxFirstRow - this.FirstRow);
        this.UpdateViewport();
    }

    private void PublishEdit()
    {
        if (!this.IsLoaded)
        {
            this._detachedRevision = this.Document?.Revision;
        }

        var notifications = new EditNotifications();
        this.Document?.NotifyEdit(this, ref notifications);
        notifications.Invoke(() => this.Refresh(dataChanged: true));
        notifications.Invoke(this.RevealColumn);
        notifications.Invoke(this.Edited, handler => handler(this, EventArgs.Empty));
        notifications.ThrowIfFailed();
    }

    private void OtherViewEdited(HexDocument document, object origin, HexDocument.Change change)
    {
        if (!ReferenceEquals(origin, this) && this.IsLoaded && ReferenceEquals(document, this.Document))
        {
            this._buffer.ApplyExternalChange(change);
            this._scrollAnchor = change.MapPosition(this._scrollAnchor);
            this.Refresh(dataChanged: true, revealCaret: false);
        }
    }

    private static bool IsSourceError(Exception ex)
    {
        return ex is IOException or ObjectDisposedException or UnauthorizedAccessException;
    }

    private void UpdateStatus()
    {
        var mode = WinUIResourceStrings.Get(this._ascii ? "Ascii" : "Hex");
        string value;
        try
        {
            value = this.CurrentByte();
        }
        catch (Exception ex) when (IsSourceError(ex))
        {
            this.ShowStatus(ex.Message);
            return;
        }

        var readOnly = !this._buffer.CanWriteByte(this._buffer.Caret);
        if (FrameworkElementAutomationPeer.FromElement(this) is { } peer)
        {
            if (value != this._automationValue)
            {
                peer.RaisePropertyChangedEvent(ValuePatternIdentifiers.ValueProperty, this._automationValue, value);
            }

            if (readOnly != this._automationReadOnly)
            {
                peer.RaisePropertyChangedEvent(ValuePatternIdentifiers.IsReadOnlyProperty, this._automationReadOnly, readOnly);
            }
        }

        this._automationValue = value;
        this._automationReadOnly = readOnly;

        var status = value.Length == 0
            ? WinUIResourceStrings.FormatDefault("StatusEndOfData", mode)
            : WinUIResourceStrings.FormatDefault("StatusByte", mode, this._buffer.Caret, value);

        void AppendStatus(string detail)
        {
            status = WinUIResourceStrings.FormatDefault("StatusWithDetail", status, detail);
        }

        if (this.SelectionLength > 1)
        {
            AppendStatus(WinUIResourceStrings.FormatDefault("StatusSelectionLength", this.SelectionLength));
        }
        else if (!this._ascii && !this.IsReadOnly && value.Length > 0)
        {
            AppendStatus(WinUIResourceStrings.Get(this._buffer.LowNibble ? "StatusLowDigit" : "StatusHighDigit"));
        }

        if (this.IsReadOnly)
        {
            AppendStatus(WinUIResourceStrings.Get("StatusReadOnly"));
        }
        else if (this.Document is not null && !this._buffer.CanResize)
        {
            AppendStatus(WinUIResourceStrings.Get("StatusFixedLength"));
        }
        else if (value.Length == 0 && this.MaxLength > 0 && this._buffer.Length >= this.MaxLength)
        {
            AppendStatus(WinUIResourceStrings.FormatDefault("StatusMaximumLength", this.MaxLength));
        }
        else if (this.SelectionLength == 0 && this._buffer.CanWriteByte(this._buffer.Caret))
        {
            AppendStatus(WinUIResourceStrings.Get("StatusAppend"));
        }

        this.ShowStatus(status);
    }

    private string CurrentByte()
    {
        if (this.HasStaleDetachedSelection)
        {
            return string.Empty;
        }

        Span<byte> value = stackalloc byte[1];
        return this.Document?.Read(this._buffer.Caret, value) == 1 ? Convert.ToHexString(value) : string.Empty;
    }

    private void ShowStatus(string text)
    {
        if (this.Status is { } status && status.Text != text)
        {
            status.Text = text;
        }

        if (AutomationProperties.GetItemStatus(this) == text)
        {
            return;
        }

        AutomationProperties.SetItemStatus(this, text);
        if (this.FocusState == FocusState.Unfocused && this.OffsetPanel?.Visibility != Visibility.Visible)
        {
            return;
        }

        if (!this.ShowStatusBar || this.Status is null)
        {
            FrameworkElementAutomationPeer.CreatePeerForElement(this)?.RaiseNotificationEvent(
                AutomationNotificationKind.Other, AutomationNotificationProcessing.MostRecent, text, "HexEditorStatus");
        }
        else if (AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged))
        {
            FrameworkElementAutomationPeer.CreatePeerForElement(this.Status)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }
    }
}
