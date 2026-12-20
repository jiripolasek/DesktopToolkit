// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Dispatching;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using Windows.UI.Core;
using DispatcherQueueTimer = Microsoft.UI.Dispatching.DispatcherQueueTimer;

namespace JPSoftworks.DesktopToolkit.Controls;

// Inline editing in the style of the Win32 list view: F2 or a slow second click on an already selected row opens a
// text box over the cell; Enter or leaving the box commits, Escape cancels. The host validates in EditCommitting.
public sealed partial class ColumnListView
{
    /// <summary>Occurs when the user confirms an edit with changed text.</summary>
    public event EventHandler<ColumnEditCommittingEventArgs>? EditCommitting;

    /// <summary>Occurs when an inline edit closes.</summary>
    /// <remarks>When a row is detached or re-bound, the notification is dispatched after the row update.</remarks>
    public event EventHandler<ColumnEditEndedEventArgs>? EditEnded;

    private const int PendingEditAttemptLimit = 12;

    /// <summary>Matches the default Windows double-click time; a second click sooner than this is a double-click.</summary>
    private static readonly TimeSpan SlowClickDelay = TimeSpan.FromMilliseconds(500);

    private EditSession? _edit;
    private EditSession? _committingEdit;
    private PendingEdit? _pendingEdit;
    private DispatcherQueueTimer? _pendingEditTimer;
    private DispatcherQueueTimer? _slowClickTimer;
    private DateTime _lastSelectionChange = DateTime.MinValue;

    /// <summary>Gets or sets whether F2 starts editing the focused row.</summary>
    public bool EditOnF2 { get; set; } = true;

    /// <summary>Gets or sets whether a slow second click starts editing the selected row.</summary>
    public bool EditOnSlowClick { get; set; } = true;

    /// <summary>
    ///     Optional veto for editing an item in a column (item, column id); F2, slow click and
    ///     <see cref="BeginEdit" /> all respect it. Use it for read-only rows.
    /// </summary>
    public Func<object, string, bool>? CanEditItem { get; set; }

    /// <summary>Gets whether an inline editor is open.</summary>
    public bool IsEditing => this._edit is not null;

    /// <summary>Gets the item being edited.</summary>
    public object? EditingItem => this._edit?.Item;

    /// <summary>
    ///     Requests the inline editor for <paramref name="item" /> in <paramref name="columnId" /> (default: the first
    ///     eligible column in display order). Returns true if the editor opens or is queued while the row scrolls
    ///     into view.
    /// </summary>
    public bool BeginEdit(object item, string? columnId = null)
    {
        this.StopSlowClick();
        this.StopPendingEdit();
        if (this._edit is not null && (!this.CommitEdit() || this._edit is not null || this._pendingEdit is not null))
        {
            return false;
        }

        if (!this.ShowColumns || !this.Items.IsLoaded)
        {
            return false;
        }

        bool CanEditColumn(ListColumn? candidate)
        {
            return candidate is { IsEditable: true } && this.CanEditItem?.Invoke(item, candidate.Id) != false;
        }

        var column = columnId is null ? this._layout.Visible.Select(state => this.FindColumn(state.Id)).FirstOrDefault(CanEditColumn) :
            this.IsColumnVisible(columnId) ? this.FindColumn(columnId) : null;
        if (column is null || (columnId is not null && !CanEditColumn(column)))
        {
            return false;
        }

        if (this.RowFor(item) is { } row)
        {
            return this.OpenEditor(row, column);
        }

        if (!this.Items.IsLoaded || this.FindItemIndex(item) < 0)
        {
            return false;
        }

        this.Items.ScrollIntoView(item);
        this._pendingEdit = new PendingEdit(item, column);
        if (this._pendingEditTimer is null)
        {
            this._pendingEditTimer = this.DispatcherQueue.CreateTimer();
            this._pendingEditTimer.Interval = TimeSpan.FromMilliseconds(20);
            this._pendingEditTimer.IsRepeating = true;
            this._pendingEditTimer.Tick += this.OpenPendingEdit;
        }

        this._pendingEditTimer.Start();
        return true;
    }

    private void OpenPendingEdit(DispatcherQueueTimer timer, object state)
    {
        if (this._edit is not null
            || this._pendingEdit is not { } pending
            || pending.Attempts++ >= PendingEditAttemptLimit
            || !this.ShowColumns
            || !this.Items.IsLoaded
            || !this.IsColumnVisible(pending.Column.Id)
            || !ReferenceEquals(this.FindColumn(pending.Column.Id), pending.Column)
            || this.FindItemIndex(pending.Item) < 0)
        {
            this.StopPendingEdit();
            return;
        }

        if (this.RowFor(pending.Item) is { } row)
        {
            this.StopPendingEdit();
            if (pending.Column.IsEditable && this.CanEditItem?.Invoke(pending.Item, pending.Column.Id) != false)
            {
                this.OpenEditor(row, pending.Column);
            }
        }
    }

    private void StopPendingEdit()
    {
        this._pendingEdit = null;
        this._pendingEditTimer?.Stop();
    }

    private bool OpenEditor(ColumnRow row, ListColumn column)
    {
        if (row.DataContext is not { } currentItem)
        {
            return false;
        }

        var text = column.TextForEdit(currentItem);
        var box = row.ShowEditor(column, text);
        this._edit = new EditSession(currentItem, column, row, box, text);
        box.KeyDown += this.EditorKeyDown;
        box.LostFocus += this.EditorLostFocus;
        box.Loaded += (_, _) =>
        {
            if (ReferenceEquals(this._edit?.Box, box))
            {
                box.Focus(FocusState.Programmatic);
                box.SelectAll();
            }
        };
        return true;
    }

    /// <summary>
    ///     Confirms the open edit. Returns false when the host rejects the text or a commit is already in progress.
    /// </summary>
    public bool CommitEdit(bool refocusOnRejection = true)
    {
        if (this._edit is not { } edit)
        {
            this.StopPendingEdit();
            return true;
        }

        if (ReferenceEquals(this._committingEdit, edit))
        {
            return false;
        }

        var text = edit.Box.Text;
        if (text == edit.Original)
        {
            this.FinishEdit(edit, false);
            return true;
        }

        var args = new ColumnEditCommittingEventArgs(edit.Item, edit.Column.Id, edit.Original, text);
        var previousCommit = this._committingEdit;
        this._committingEdit = edit;
        try
        {
            this.EditCommitting?.Invoke(this, args);
        }
        finally
        {
            this._committingEdit = previousCommit;
        }

        if (!ReferenceEquals(this._edit, edit))
        {
            return true;
        }

        if (args.Cancel)
        {
            if (edit.Invalidated)
            {
                this.FinishEdit(edit, false);
            }
            else
            {
                ShowError(edit, args.Error);
                if (refocusOnRejection)
                {
                    edit.Box.Focus(FocusState.Programmatic);
                    edit.Box.SelectAll();
                }
            }

            return false;
        }

        this.FinishEdit(edit, true);
        return true;
    }

    /// <summary>Closes the current editor and discards its pending text.</summary>
    public void CancelEdit()
    {
        this.StopPendingEdit();
        if (this._edit is { } edit)
        {
            this.FinishEdit(edit, false);
        }
    }

    private void InitializeEditing()
    {
        this.Items.KeyDown += this.ItemsKeyDown;
        this.Items.AddHandler(TappedEvent, new TappedEventHandler(this.ItemsTapped), true);
        this.Items.AddHandler(DoubleTappedEvent, new DoubleTappedEventHandler((_, _) => this.StopSlowClick()), true);
        this.Items.SelectionChanged += (_, _) =>
        {
            this._lastSelectionChange = DateTime.UtcNow;
            this.StopSlowClick();
        };
    }

    private ColumnRow? RowFor(object item)
    {
        var index = this.FindItemIndex(item);
        return index >= 0 ? this.Items.RowFor(index, item) : null;
    }

    private static bool IsSameItem(object? current, object item)
    {
        return ItemIdentityComparer.Instance.Equals(current, item);
    }

    private void FinishEdit(EditSession edit, bool committed, bool deferNotification = false)
    {
        this._edit = null;
        edit.Box.KeyDown -= this.EditorKeyDown;
        edit.Box.LostFocus -= this.EditorLostFocus;
        var hadFocus = edit.Box.FocusState != FocusState.Unfocused;
        if (edit.ErrorTip is { } tip)
        {
            tip.IsOpen = false;
        }

        edit.Row.HideEditor();
        if (committed)
        {
            edit.Row.RefreshText();
            edit.Row.UpdateAutomationName();
        }

        if (hadFocus && !edit.Invalidated && edit.Row.Container is { } container)
        {
            container.Focus(FocusState.Programmatic);
        }

        if (this.EditEnded is not null)
        {
            var args = new ColumnEditEndedEventArgs(edit.Item, edit.Column.Id, committed, edit.Box.Text);
            if (deferNotification)
            {
                // Let WinUI finish updating its containers before allowing host collection changes.
                this.DispatcherQueue.TryEnqueue(() => this.EditEnded?.Invoke(this, args));
            }
            else
            {
                this.EditEnded?.Invoke(this, args);
            }
        }
    }

    // Called when layout or recycling makes the open editor invalid.
    private void AbandonEditIf(Func<EditSession, bool> stale, bool deferNotification = false)
    {
        if (this._edit is { } edit && stale(edit))
        {
            edit.Invalidated = true;
            if (!ReferenceEquals(this._committingEdit, edit))
            {
                this.FinishEdit(edit, false, deferNotification);
            }
        }
    }

    private void EditorKeyDown(object sender, KeyRoutedEventArgs args)
    {
        switch (args.Key)
        {
            case VirtualKey.Enter:
                this.CommitEdit();
                args.Handled = true;
                break;
            case VirtualKey.Escape:
                this.CancelEdit();
                args.Handled = true;
                break;
            default:
                // Keep list keyboard handling (type-ahead, selection keys) away from the text box.
                args.Handled = args.Key is not VirtualKey.Tab;
                break;
        }
    }

    private void EditorLostFocus(object sender, RoutedEventArgs args)
    {
        if (this._edit is not { } edit || !ReferenceEquals(edit.Box, sender) || ReferenceEquals(this._committingEdit, edit))
        {
            return;
        }

        // Leaving the box commits like the Win32 control; rejected text is abandoned instead of trapping focus.
        this.CommitOrAbandonEdit(edit);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewItem))]
    private void ItemsKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.Key != VirtualKey.F2 || !this.EditOnF2 || this._edit is not null)
        {
            return;
        }

        var item = FocusManager.GetFocusedElement(this.XamlRoot) is ListViewItem focused
            ? this.Items.ItemFromContainer(focused)
            : this.Items.SelectedItem;
        if (item is not null && this.BeginEdit(item))
        {
            args.Handled = true;
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(DependencyObject))]
    private void ItemsTapped(object sender, TappedRoutedEventArgs args)
    {
        this.StopSlowClick();
        if (!this.EditOnSlowClick
            || this._edit is not null
            || this.SelectedItemCount != 1
            || DateTime.UtcNow - this._lastSelectionChange < SlowClickDelay
            || ModifierDown())
        {
            return;
        }

        var row = FindRow(args.OriginalSource as DependencyObject);
        var item = row?.DataContext;
        if (row is null
            || item is null
            || !IsSameItem(this.Items.SelectedItem, item)
            || row.ColumnAt(args.GetPosition(row).X) is not { IsEditable: true } column)
        {
            return;
        }

        this._slowClickTimer ??= this.DispatcherQueue.CreateTimer();
        this._slowClickTimer.Interval = SlowClickDelay;
        this._slowClickTimer.IsRepeating = false;
        this._slowClickTimer.Tick += Fire;
        this._slowClickTimer.Start();

        void Fire(DispatcherQueueTimer timer, object state)
        {
            timer.Tick -= Fire;
            if (IsSameItem(this.Items.SelectedItem, item))
            {
                this.BeginEdit(item, column.Id);
            }
        }
    }

    private void StopSlowClick()
    {
        if (this._slowClickTimer is { IsRunning: true } timer)
        {
            timer.Stop();
        }

        // Ticks are attached per click; recreate the timer so no stale handler survives.
        this._slowClickTimer = null;
    }

    // Like the Win32 control, scrolling the edited row out of view dismisses the edit (commit, or cancel if rejected).
    private void DismissOffscreenEditor()
    {
        if (this._edit is not { } edit || ReferenceEquals(this._committingEdit, edit) || this._itemsScroll is not { } scroll)
        {
            return;
        }

        try
        {
            var top = edit.Row.TransformToVisual(scroll).TransformPoint(default).Y;
            if (top + edit.Row.ActualHeight > 0 && top < scroll.ViewportHeight)
            {
                return;
            }
        }
        catch (ArgumentException)
        {
            // Recycling can detach the row before its Unloaded event runs.
        }

        this.CommitOrAbandonEdit(edit);
    }

    private void CommitOrAbandonEdit(EditSession edit)
    {
        if (!this.CommitEdit(refocusOnRejection: false) && ReferenceEquals(this._edit, edit))
        {
            this.FinishEdit(edit, false);
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ListView))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBox))]
    private static ColumnRow? FindRow(DependencyObject? element)
    {
        for (; element is not null and not Microsoft.UI.Xaml.Controls.ListView; element = VisualTreeHelper.GetParent(element))
        {
            if (element is ColumnRow row)
            {
                return row;
            }

            if (element is TextBox)
            {
                return null;
            }
        }

        return null;
    }

    private static bool ModifierDown()
    {
        return Down(VirtualKey.Control) || Down(VirtualKey.Shift) || Down(VirtualKey.Menu);

        static bool Down(VirtualKey key)
        {
            return InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);
        }
    }

    private static void ShowError(EditSession edit, string? error)
    {
        if (string.IsNullOrWhiteSpace(error))
        {
            return;
        }

        if (edit.ErrorTip is null)
        {
            edit.ErrorTip = new ToolTip { Placement = Microsoft.UI.Xaml.Controls.Primitives.PlacementMode.Bottom };
            ToolTipService.SetToolTip(edit.Box, edit.ErrorTip);
        }

        edit.ErrorTip.Content = error;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetHelpText(edit.Box, error);
        edit.ErrorTip.IsOpen = true;
    }

    private sealed record EditSession(object Item, ListColumn Column, ColumnRow Row, TextBox Box, string Original)
    {
        internal ToolTip? ErrorTip { get; set; }

        internal bool Invalidated { get; set; }
    }

    private sealed record PendingEdit(object Item, ListColumn Column)
    {
        internal int Attempts { get; set; }
    }
}
