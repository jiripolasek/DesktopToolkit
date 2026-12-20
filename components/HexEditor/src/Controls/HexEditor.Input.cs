// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Windows.System;
using Windows.UI.Core;

namespace JPSoftworks.DesktopToolkit.Controls;

public partial class HexEditor
{
    private const int MaxClipboardBytes = 1024 * 1024;
    private readonly DispatcherTimer _dragScrollTimer = new() { Interval = TimeSpan.FromMilliseconds(50) };
    private readonly MenuFlyoutItem _goToOffsetItem = new();
    private readonly MenuFlyoutItem _copyOffsetItem = new();
    private readonly MenuFlyoutItem _undoItem = new();
    private readonly MenuFlyoutItem _redoItem = new();
    private readonly MenuFlyoutItem _copyHexItem = new();
    private readonly MenuFlyoutItem _copyAsciiItem = new();
    private readonly MenuFlyoutItem _pasteItem = new();
    private readonly MenuFlyoutItem _pasteOverwriteItem = new();
    private uint? _dragPointer;
    private int _dragScrollDirection;
    private double _panRemainder;
    private object? _offsetRequest;
    private long? _menuOffset;

    /// <summary>Optional host prompt. Receives the current and last valid offsets. Return null to cancel.</summary>
    public Func<long, long, Task<long?>>? OffsetPromptAsync { get; set; }

    /// <summary>Optionally prepares text pasted in the hex pane. Return hexadecimal text to paste or null to cancel.</summary>
    public Func<string, Task<string?>>? PrepareHexPasteAsync { get; set; }

    /// <summary>Optional decoder for additional hex clipboard formats, invoked after the paste prompt.</summary>
    public HexPasteReader? ReadCustomHexPaste { get; set; }

    internal bool HasEditorKeyboardFocus => this._templateReady
                                            && this.IsEnabled
                                            && this.XamlRoot is { } root
                                            && ReferenceEquals(FocusManager.GetFocusedElement(root), this);

    /// <summary>Gets whether this view can undo an edit under its current editing restrictions.</summary>
    public bool CanUndo => this._buffer.CanReplayHistory(redo: false);

    /// <summary>Gets whether this view can redo an edit under its current editing restrictions.</summary>
    public bool CanRedo => this._buffer.CanReplayHistory(redo: true);

    private void InitializeMenu()
    {
        var menu = new MenuFlyout();
        menu.Opening += this.Menu_Opening;
        menu.Closed += this.Menu_Closed;
        this._goToOffsetItem.Click += this.GoTo_Click;
        this._copyOffsetItem.Click += this.CopyOffset_Click;
        this._undoItem.Click += this.Undo_Click;
        this._redoItem.Click += this.Redo_Click;
        this._copyHexItem.Click += this.CopyHex_Click;
        this._copyAsciiItem.Click += this.CopyAscii_Click;
        this._pasteItem.Click += this.Paste_Click;
        this._pasteOverwriteItem.Click += this.PasteOverwrite_Click;
        menu.Items.Add(this._goToOffsetItem);
        menu.Items.Add(this._copyOffsetItem);
        menu.Items.Add(new MenuFlyoutSeparator());
        menu.Items.Add(this._undoItem);
        menu.Items.Add(this._redoItem);
        menu.Items.Add(this._copyHexItem);
        menu.Items.Add(this._copyAsciiItem);
        menu.Items.Add(this._pasteItem);
        menu.Items.Add(this._pasteOverwriteItem);
        this.ContextFlyout = menu;
    }

    private static bool IsDown(VirtualKey key)
    {
        return (InputKeyboardSource.GetKeyStateForCurrentThread(key) & CoreVirtualKeyStates.Down) != 0;
    }

    private void Editor_CharacterReceived(UIElement sender, CharacterReceivedRoutedEventArgs args)
    {
        var ctrl = IsDown(VirtualKey.Control);
        var alt = IsDown(VirtualKey.Menu);
        // AltGr layouts deliver printable characters with both Ctrl and Alt down.
        if (!this.HasEditorKeyboardFocus || this.OffsetPanel?.Visibility == Visibility.Visible || ctrl != alt)
        {
            return;
        }

        try
        {
            if (!this._buffer.Type(args.Character, this._ascii))
            {
                return;
            }
        }
        catch (Exception ex) when (IsSourceError(ex) || ex is OverflowException)
        {
            this.ShowStatus(ex.Message);
            return;
        }

        args.Handled = true;
        this.RunInputEdit(this.PublishEdit);
    }

    private async void Editor_KeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (!this.HasEditorKeyboardFocus || this.OffsetPanel?.Visibility == Visibility.Visible || IsDown(VirtualKey.Menu))
        {
            return;
        }

        var ctrl = IsDown(VirtualKey.Control);
        var shift = IsDown(VirtualKey.Shift);
        var caret = this._buffer.Caret;
        switch (args.Key)
        {
            case VirtualKey.F6 when !ctrl:
                this._ascii = !this._ascii;
                this._buffer.MoveTo(caret, extend: true);
                break;
            case VirtualKey.A when ctrl:
                this._buffer.Select(0, this._buffer.Length);
                break;
            case VirtualKey.C when ctrl && shift:
                this.CopyOffset(this._buffer.Caret);
                args.Handled = true;
                return;
            case VirtualKey.C when ctrl:
                this.Copy(this._ascii);
                args.Handled = true;
                return;
            case VirtualKey.V when ctrl:
                args.Handled = true;
                await this.PasteFromInputAsync(ReadClipboardTextAsync, overwrite: shift);
                return;
            case VirtualKey.Z or VirtualKey.Y when ctrl:
                args.Handled = true;
                this.RunInputEdit(() => this.ReplayHistory(redo: args.Key == VirtualKey.Y || shift));
                return;
            case VirtualKey.G when ctrl:
                _ = this.GoToOffsetAsync();
                args.Handled = true;
                return;
            case VirtualKey.Escape when this._offsetTip.IsOpen:
                this.ClearHover();
                args.Handled = true;
                return;
            case VirtualKey.Back or VirtualKey.Delete when !ctrl:
                if (this._buffer.Delete(args.Key == VirtualKey.Back))
                {
                    this.RunInputEdit(this.PublishEdit);
                }

                args.Handled = true;
                return;
            case VirtualKey.Home:
                this._buffer.MoveTo(ctrl ? 0 : caret - this._layout.Column(caret), extend: shift);
                break;
            case VirtualKey.End:
                var remaining = this._layout.BytesPerRow - 1 - this._layout.Column(caret);
                this._buffer.MoveBy(ctrl ? this._buffer.LastPosition - caret : remaining, extend: shift);
                break;
            default:
                var page = (long)this._pageRows * this._layout.BytesPerRow;
                var delta = args.Key switch
                {
                    VirtualKey.Left => -1,
                    VirtualKey.Right => 1,
                    VirtualKey.Up => -this._layout.BytesPerRow,
                    VirtualKey.Down => this._layout.BytesPerRow,
                    VirtualKey.PageUp => -page,
                    VirtualKey.PageDown => page,
                    _ => 0L
                };
                if (ctrl || delta == 0)
                {
                    return;
                }

                this._buffer.MoveBy(delta, extend: shift);
                break;
        }

        args.Handled = true;
        this.Refresh();
        this.RevealColumn();
    }

    private void GoTo_Click(object sender, RoutedEventArgs args)
    {
        _ = this.GoToOffsetAsync();
    }

    /// <summary>Opens the host's offset prompt or the built-in hexadecimal input.</summary>
    public async Task GoToOffsetAsync()
    {
        if (!this.IsLoaded || !this.IsEnabled || this.LastRow < 0 || this._offsetRequest is not null)
        {
            return;
        }

        this.ClearHover();
        if (this.OffsetPromptAsync is not { } prompt)
        {
            if (this.OffsetPanel is { } panel && this.OffsetBox is { } box)
            {
                panel.Visibility = Visibility.Visible;
                box.Text = this._buffer.Caret.ToString("X", CultureInfo.InvariantCulture);
                box.Focus(FocusState.Keyboard);
                box.SelectAll();
                this.RequestSelectionLayout();
            }

            return;
        }

        var request = this._offsetRequest = new object();
        try
        {
            var offset = await prompt(this._buffer.Caret, this._buffer.LastPosition);
            if (this._offsetRequest == request && this.IsEnabled && offset.HasValue)
            {
                this.ApplyOffset(offset.Value);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            if (this._offsetRequest == request)
            {
                this.ShowStatus(ex.Message);
            }
        }
        finally
        {
            if (this._offsetRequest == request)
            {
                this._offsetRequest = null;
            }
        }
    }

    private void OffsetPanel_KeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.Key == VirtualKey.Escape)
        {
            args.Handled = true;
            this.CloseOffsetPanel();
        }
        else if (args.Key == VirtualKey.Enter && this.OffsetBox is { FocusState: not FocusState.Unfocused })
        {
            args.Handled = true;
            this.SubmitOffset();
        }
    }

    private void SubmitOffset_Click(object sender, RoutedEventArgs args)
    {
        this.SubmitOffset();
    }

    private void CloseOffset_Click(object sender, RoutedEventArgs args)
    {
        this.CloseOffsetPanel();
    }

    private void SubmitOffset()
    {
        if (this.OffsetBox is not { } box)
        {
            return;
        }

        var text = box.Text.AsSpan().Trim();
        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            text = text[2..];
        }

        this.ApplyOffset(long.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var offset) ? offset : -1);
    }

    private void ApplyOffset(long offset)
    {
        if (offset < 0 || offset > this._buffer.LastPosition || this.LastRow < 0)
        {
            this.ShowStatus(WinUIResourceStrings.FormatDefault("OffsetOutOfRange", this._buffer.LastPosition));
            return;
        }

        this._buffer.MoveTo(offset);
        this.CloseOffsetPanel();
    }

    private void ResetOffsetPrompt()
    {
        this._offsetRequest = null;
        if (this.OffsetPanel is { } panel)
        {
            panel.Visibility = Visibility.Collapsed;
        }
    }

    private void CloseOffsetPanel()
    {
        this.ResetOffsetPrompt();
        this.Focus(FocusState.Programmatic);
        this.Refresh();
        this.RevealColumn();
    }

    private void RevealColumn()
    {
        this._pendingHorizontalOffset = 0;
        this._revealColumnAfterLayout = true;
        this.RequestSelectionLayout();
    }

    private void BringActiveCharacterIntoView()
    {
        if (this.Viewport.ScrollableWidth > 0 && this.GetCharacterBounds(this._buffer.Caret) is { } cell)
        {
            var width = Math.Max(this._caretSettings.CaretWidth, Math.Ceiling(this.CellWidth));
            var offset = this.Viewport.HorizontalOffset;
            var left = cell.Row.TransformToVisual(this.Viewport).TransformBounds(cell.Bounds).X + offset;
            if (!this._ascii && this._buffer.Caret < this._buffer.Length && this.Viewport.ViewportWidth >= 2 * width)
            {
                if (this._buffer.LowNibble)
                {
                    left -= this.CellWidth;
                }

                width += this.CellWidth;
            }

            if (left < offset || left + width > offset + this.Viewport.ViewportWidth)
            {
                var target = left < offset ? left : Math.Min(left, left + width - this.Viewport.ViewportWidth);
                this.Viewport.ChangeView(target, null, null, disableAnimation: true);
            }
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(RichTextBlock))]
    private (long Offset, bool Ascii)? HitTestByte(Point point, bool exact, bool includeAppend = false)
    {
        if (!this._templateReady || point.Y < 0 || point.Y >= this.VisibleRowsHeight || point.X < 0)
        {
            return null;
        }

        var index = (int)(point.Y / this.RowHeight);
        if (index >= this.Rows.Children.Count || this.Rows.Children[index] is not RichTextBlock row || row.Tag is not long start)
        {
            return null;
        }

        var local = this.Rows.TransformToVisual(row).TransformPoint(point);
        var cell = this.CellWidth;
        if (cell <= 0 || local.X < 0 || local.X >= cell * this.ColumnRuler.Text.Length)
        {
            return null;
        }

        var character = (int)(local.X / cell);
        if (!this._layout.TryGetColumn(character, out var column, out var ascii)
            || column > this._buffer.LastPosition - start
            || (exact && !ascii && (character - this._layout.HexStart) % 3 == 2))
        {
            return null;
        }

        var offset = start + column;
        var append = includeAppend && offset == this._buffer.Length && this.IsEnabled && this._buffer.CanWriteByte(offset);
        return !exact || offset < this._buffer.Length || append ? (offset, ascii) : null;
    }

    private bool SelectAt(Point point, bool extend)
    {
        if (this.HitTestByte(point, exact: false) is not { } hit)
        {
            return false;
        }

        this._ascii = hit.Ascii;
        this._buffer.MoveTo(hit.Offset, extend);
        this.Focus(FocusState.Pointer);
        this.Refresh();
        return true;
    }

    private void Rows_PointerPressed(object sender, PointerRoutedEventArgs args)
    {
        if (!this.IsCurrentRows(sender) || args.Pointer.PointerDeviceType != PointerDeviceType.Mouse)
        {
            return;
        }

        var rows = this.Rows;
        var point = args.GetCurrentPoint(rows);
        if (!point.Properties.IsLeftButtonPressed || !this.SelectAt(point.Position, IsDown(VirtualKey.Shift)))
        {
            return;
        }

        args.Handled = true;
        if (this.IsCurrentRows(rows) && this.IsLoaded && this.IsEnabled && rows.CapturePointer(args.Pointer) && this.IsCurrentRows(rows))
        {
            this._dragPointer = args.Pointer.PointerId;
        }
    }

    private void Rows_PointerMoved(object sender, PointerRoutedEventArgs args)
    {
        if (!this.IsCurrentRows(sender))
        {
            return;
        }

        var rows = this.Rows;
        if (this._dragPointer == args.Pointer.PointerId)
        {
            this.UpdateDragSelection(args.GetCurrentPoint(rows).Position);
        }

        if (this.IsCurrentRows(rows) && args.Pointer.PointerDeviceType != PointerDeviceType.Touch)
        {
            this.HoverAt(rows.TransformToVisual(this.Viewport).TransformPoint(args.GetCurrentPoint(rows).Position));
        }
    }

    internal void UpdateDragSelection(Point point)
    {
        if (!this._templateReady)
        {
            return;
        }

        if (point.Y >= 0 && point.Y < this.VisibleRowsHeight)
        {
            this._dragScrollTimer.Stop();
            this.SelectAt(point, extend: true);
            return;
        }

        var direction = point.Y < 0 ? -1 : 1;
        if (this._dragScrollTimer.IsEnabled && this._dragScrollDirection == direction)
        {
            return;
        }

        this._dragScrollDirection = direction;
        this._dragScrollTimer.Start();
        this.ExtendDragSelectionAtEdge();
    }

    private void ExtendDragSelectionAtEdge()
    {
        if (!this.IsLoaded || !this._templateReady || !this.IsEnabled || this.LastRow < 0)
        {
            this._dragScrollTimer.Stop();
            return;
        }

        this.FirstRow += Math.Clamp(this._dragScrollDirection, -this.FirstRow, this.MaxFirstRow - this.FirstRow);
        var edge = this._dragScrollDirection < 0
            ? this.FirstRow
            : this.FirstRow + Math.Min(this._pageRows - 1, this.LastRow - this.FirstRow);
        var start = this._layout.RowOffset(edge);
        var column = this._layout.Column(this._buffer.Caret);
        this._buffer.MoveTo(start + Math.Min(column, this._buffer.LastPosition - start), extend: true);
        if (this.FirstRow == (this._dragScrollDirection < 0 ? 0 : this.MaxFirstRow))
        {
            this._dragScrollTimer.Stop();
        }

        this.Refresh(revealCaret: false);
    }

    private void Rows_PointerEnded(object sender, PointerRoutedEventArgs args)
    {
        if (this.IsCurrentRows(sender) && this._dragPointer == args.Pointer.PointerId)
        {
            this.StopDragSelection();
        }
    }

    private void StopDragSelection()
    {
        this._dragPointer = null;
        this._dragScrollTimer.Stop();
    }

    private void Rows_Tapped(object sender, TappedRoutedEventArgs args)
    {
        if (this.IsCurrentRows(sender) && args.PointerDeviceType != PointerDeviceType.Mouse)
        {
            this.SelectAt(args.GetPosition(this.Rows), extend: false);
        }
    }

    private void Editor_PointerWheelChanged(object sender, PointerRoutedEventArgs args)
    {
        var point = args.GetCurrentPoint(this);
        if (this._templateReady
            && !point.Properties.IsHorizontalMouseWheel
            && !IsDown(VirtualKey.Shift)
            && this.TryScrollWheel(point.Properties.MouseWheelDelta))
        {
            args.Handled = true;
        }
    }

    internal bool TryScrollWheel(int delta)
    {
        if ((delta > 0 && this.FirstRow > 0) || (delta < 0 && this.FirstRow < this.MaxFirstRow))
        {
            this.Pan(-delta / 120.0 * 3 * this.RowHeight);
            return true;
        }

        return false;
    }

    private void Pan(double distance)
    {
        this._panRemainder += distance;
        var height = this.RowHeight;
        var rows = (long)(this._panRemainder / height);
        if (rows != 0)
        {
            this._panRemainder -= rows * height;
            this.ScrollRows(rows);
        }
    }

    private void Menu_Opening(object? sender, object args)
    {
        this._menuOpen = true;
        this.UpdateFieldState();
        this.ClearHover();
        this._undoItem.Visibility = this._redoItem.Visibility = this.IsReadOnly ? Visibility.Collapsed : Visibility.Visible;
        this._undoItem.IsEnabled = this.CanUndo;
        this._redoItem.IsEnabled = this.CanRedo;
        this._copyOffsetItem.IsEnabled = (this._menuOffset ?? this._buffer.Caret) < this._buffer.Length;
        this._copyHexItem.IsEnabled = this._copyAsciiItem.IsEnabled = this.SelectionLength > 0;
        this._pasteItem.Visibility
            = this._pasteOverwriteItem.Visibility = this._buffer.CanWrite ? Visibility.Visible : Visibility.Collapsed;
        this._pasteOverwriteItem.IsEnabled = this.SelectionLength > 0;
    }

    private void Menu_Closed(object? sender, object args)
    {
        this._menuOpen = false;
        this._menuOffset = null;
        this.UpdateFieldState();
    }

    private void CopyOffset_Click(object sender, RoutedEventArgs args)
    {
        this.CopyOffset(this._menuOffset ?? this._buffer.Caret);
    }

    private void CopyOffset(long offset)
    {
        if (offset < this._buffer.Length)
        {
            this.CopyText(this.FormatOffset(offset));
        }
    }

    private string FormatOffset(long offset)
    {
        return "0x" + offset.ToString(this._layout.Digits == 8 ? "X8" : "X16", CultureInfo.InvariantCulture);
    }

    private void CopyHex_Click(object sender, RoutedEventArgs args)
    {
        this.Copy(false);
    }

    private void CopyAscii_Click(object sender, RoutedEventArgs args)
    {
        this.Copy(true);
    }

    private async void Paste_Click(object sender, RoutedEventArgs args)
    {
        await this.PasteFromInputAsync(ReadClipboardTextAsync, overwrite: false);
    }

    private async void PasteOverwrite_Click(object sender, RoutedEventArgs args)
    {
        await this.PasteFromInputAsync(ReadClipboardTextAsync, overwrite: true);
    }

    private void Undo_Click(object sender, RoutedEventArgs args)
    {
        this.RunInputEdit(() => this.Undo());
    }

    private void Redo_Click(object sender, RoutedEventArgs args)
    {
        this.RunInputEdit(() => this.Redo());
    }

    private void RunInputEdit(Action edit)
    {
        try
        {
            edit();
        }
        catch (Exception error)
        {
            this.ShowStatus(error.Message);
        }
    }

    internal async Task PasteFromInputAsync(Func<Task<string?>> readText, bool overwrite)
    {
        var generation = this._templateGeneration;

        bool IsCurrentTemplate()
        {
            return this._templateReady && generation == this._templateGeneration;
        }

        try
        {
            await this.PasteAsync(readText, overwrite, IsCurrentTemplate);
        }
        catch (Exception error)
        {
            this.ShowStatus(error.Message);
        }
    }

    /// <summary>Undoes an edit through this view. Returns false when undo is unavailable or disallowed.</summary>
    public bool Undo()
    {
        return this.ReplayHistory(redo: false);
    }

    /// <summary>Redoes an edit through this view. Returns false when redo is unavailable or disallowed.</summary>
    public bool Redo()
    {
        return this.ReplayHistory(redo: true);
    }

    private bool ReplayHistory(bool redo)
    {
        if (!this._buffer.ReplayHistory(redo))
        {
            return false;
        }

        this.PublishEdit();
        return true;
    }

    private void Copy(bool ascii)
    {
        if (this.Document is null || this.SelectionLength == 0)
        {
            return;
        }

        if (this.SelectionLength > MaxClipboardBytes)
        {
            this.ShowStatus(WinUIResourceStrings.Get("CopyLimit"));
            return;
        }

        try
        {
            var bytes = new byte[(int)this.SelectionLength];
            this.Document.Read(this.SelectionStart, bytes);
            var text = ascii
                ? string.Create(
                    bytes.Length, bytes, static (chars, values) =>
                    {
                        for (var i = 0; i < chars.Length; i++)
                        {
                            chars[i] = HexEditorRow.Printable(values[i]);
                        }
                    })
                : BitConverter.ToString(bytes).Replace('-', ' ');
            this.CopyText(text);
        }
        catch (Exception ex) when (IsSourceError(ex))
        {
            this.ShowStatus(ex.Message);
        }
    }

    private void CopyText(string text)
    {
        try
        {
            var content = new DataPackage();
            content.SetText(text);
            Clipboard.SetContent(content);
        }
        catch (System.Runtime.InteropServices.COMException ex)
        {
            this.ShowStatus(ex.Message);
        }
    }

    /// <summary>Pastes clipboard text in the active pane. Overwrite starts at the first selected byte and preserves the document length.</summary>
    public Task PasteAsync(bool overwrite = false)
    {
        return this.PasteAsync(ReadClipboardTextAsync, overwrite);
    }

    private static async Task<string?> ReadClipboardTextAsync()
    {
        var content = Clipboard.GetContent();
        return content.Contains(StandardDataFormats.Text) ? await content.GetTextAsync() : null;
    }

    internal async Task PasteAsync(Func<Task<string?>> readText, bool overwrite, Func<bool>? isInputCurrent = null)
    {
        var target = this._buffer.CapturePasteTarget();
        if (!this.IsLoaded || !this.IsEnabled || target.Document is null || !this._buffer.CanWrite || isInputCurrent?.Invoke() == false)
        {
            return;
        }

        var ascii = this._ascii;

        bool CanApply()
        {
            return this.IsLoaded
                   && this.IsEnabled
                   && ascii == this._ascii
                   && isInputCurrent?.Invoke() != false
                   && target == this._buffer.CapturePasteTarget();
        }

        bool changed;
        HexEditorBuffer.PasteNotice? message;
        try
        {
            var text = await readText();
            if (text is null || !CanApply())
            {
                return;
            }

            if (!this._ascii && this.PrepareHexPasteAsync is { } prepare)
            {
                string? prepared;
                try
                {
                    prepared = await prepare(text);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (Exception ex)
                {
                    if (CanApply())
                    {
                        this.ShowStatus(ex.Message);
                    }

                    return;
                }

                if (prepared is null || !CanApply())
                {
                    return;
                }

                text = prepared;
            }

            var readCustom = this.ReadCustomHexPaste;
            changed = this._buffer.TryPaste(text, ascii, out message, overwrite, readCustom, readCustom is null ? null : CanApply);
        }
        catch (Exception ex) when (IsSourceError(ex) || ex is System.Runtime.InteropServices.COMException or OverflowException)
        {
            if (isInputCurrent?.Invoke() != false)
            {
                this.ShowStatus(ex.Message);
            }

            return;
        }

        if (changed)
        {
            this.PublishEdit();
        }

        if (message is { } notice)
        {
            var key = notice.Kind.ToString();
            this.ShowStatus(
                notice.Kind == HexEditorBuffer.PasteNoticeKind.PasteMaximumLength
                    ? WinUIResourceStrings.FormatDefault(key, notice.BytesPasted, notice.MaximumLength)
                    : WinUIResourceStrings.Get(key));
        }
    }

    private sealed partial class HexEditorAutomationPeer : FrameworkElementAutomationPeer, IValueProvider
    {
        private readonly HexEditor _editor;

        internal HexEditorAutomationPeer(HexEditor editor)
            : base(editor)
        {
            this._editor = editor;
        }

        public bool IsReadOnly => !this._editor.IsLoaded || !this._editor._buffer.CanWriteByte(this._editor._buffer.Caret);

        public string Value => this._editor.CurrentByte();

        public void SetValue(string value)
        {
            if (!this._editor.IsEnabled || this.IsReadOnly)
            {
                throw new InvalidOperationException(WinUIResourceStrings.Get("ByteReadOnly"));
            }

            if (value.Length != 2 || !byte.TryParse(value, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var parsed))
            {
                throw new ArgumentException(WinUIResourceStrings.Get("EnterTwoHexDigits"), nameof(value));
            }

            var buffer = this._editor._buffer;
            var offset = buffer.Caret;
            buffer.Document!.ReplaceCore(offset, offset < buffer.Length ? 1 : 0, [parsed]);
            buffer.MoveTo(offset);
            this._editor.PublishEdit();
        }

        protected override object GetPatternCore(PatternInterface patternInterface)
        {
            return patternInterface == PatternInterface.Value ? this : base.GetPatternCore(patternInterface);
        }

        protected override string GetClassNameCore()
        {
            return nameof(HexEditor);
        }

        protected override string GetHelpTextCore()
        {
            var help = base.GetHelpTextCore();
            return string.IsNullOrEmpty(help)
                   && this._editor.ReadLocalValue(AutomationProperties.HelpTextProperty) == DependencyProperty.UnsetValue
                ? WinUIResourceStrings.Get("KeyboardHelp")
                : help;
        }

        protected override string GetLocalizedControlTypeCore()
        {
            return WinUIResourceStrings.Get(this._editor.IsReadOnly ? "ViewerControlType" : "EditorControlType");
        }
    }
}
