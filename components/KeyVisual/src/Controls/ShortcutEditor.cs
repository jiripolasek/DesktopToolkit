// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Displays and edits an application keyboard shortcut with a WinUI dialog.</summary>
[TemplatePart(Name = "PART_EditButton", Type = typeof(ButtonBase))]
[TemplatePart(Name = "PART_AssignText", Type = typeof(TextBlock))]
[TemplateVisualState(Name = "Assigned", GroupName = "AssignmentStates")]
[TemplateVisualState(Name = "Unassigned", GroupName = "AssignmentStates")]
public sealed partial class ShortcutEditor : Control
{
    private ButtonBase? _editButton;
    private TextBlock? _assignText;
    private Binding? _defaultHelpText;
    private EditSession? _session;

    internal ContentDialog? ActiveDialog => this._session?.Dialog;

    /// <summary>Identifies the <see cref="Strings"/> dependency property.</summary>
    public static DependencyProperty StringsProperty { get; } = DependencyProperty.Register(
        nameof(Strings), typeof(ShortcutEditorStrings), typeof(ShortcutEditor), new PropertyMetadata(null, OnPreviewChanged));

    /// <summary>Identifies the <see cref="Shortcut"/> dependency property.</summary>
    public static DependencyProperty ShortcutProperty { get; } = DependencyProperty.Register(
        nameof(Shortcut), typeof(KeyboardShortcut), typeof(ShortcutEditor), new PropertyMetadata(null, OnPreviewChanged));

    /// <summary>Identifies the <see cref="EditButtonStyle"/> dependency property.</summary>
    public static DependencyProperty EditButtonStyleProperty { get; } = DependencyProperty.Register(
        nameof(EditButtonStyle), typeof(Style), typeof(ShortcutEditor), new PropertyMetadata(null));

    /// <summary>Identifies the <see cref="PreviewKeycapStyle"/> dependency property.</summary>
    public static DependencyProperty PreviewKeycapStyleProperty { get; } = DependencyProperty.Register(
        nameof(PreviewKeycapStyle), typeof(Style), typeof(ShortcutEditor), new PropertyMetadata(null));

    /// <summary>Identifies the <see cref="DefaultShortcut"/> dependency property.</summary>
    public static DependencyProperty DefaultShortcutProperty { get; } = DependencyProperty.Register(
        nameof(DefaultShortcut), typeof(KeyboardShortcut), typeof(ShortcutEditor), new PropertyMetadata(null));

    /// <summary>Identifies the <see cref="AllowClear"/> dependency property.</summary>
    public static DependencyProperty AllowClearProperty { get; } = DependencyProperty.Register(
        nameof(AllowClear), typeof(bool), typeof(ShortcutEditor), new PropertyMetadata(false));

    /// <summary>Identifies the <see cref="IncludeWindowsKey"/> dependency property.</summary>
    public static DependencyProperty IncludeWindowsKeyProperty { get; } = DependencyProperty.Register(
        nameof(IncludeWindowsKey), typeof(bool), typeof(ShortcutEditor), new PropertyMetadata(false));

    /// <summary>Gets or sets the labels, instructions, and feedback. Changes apply to the next dialog.</summary>
    public ShortcutEditorStrings Strings
    {
        get => (ShortcutEditorStrings?)this.GetValue(StringsProperty) ?? ShortcutEditorStrings.Default;
        set => this.SetValue(StringsProperty, value);
    }

    /// <summary>Gets or sets the saved shortcut. Null represents an unassigned shortcut.</summary>
    public KeyboardShortcut? Shortcut
    {
        get => (KeyboardShortcut?)this.GetValue(ShortcutProperty);
        set => this.SetValue(ShortcutProperty, value);
    }

    /// <summary>Gets or sets the style for the button that opens the editor. Null uses the WinUI subtle button style.</summary>
    public Style? EditButtonStyle
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
        get => (Style?)this.GetValue(EditButtonStyleProperty);
        set => this.SetValue(EditButtonStyleProperty, value);
    }

    /// <summary>Gets or sets the style for the keycaps in the edit button. Null uses the accent style.</summary>
    public Style? PreviewKeycapStyle
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
        get => (Style?)this.GetValue(PreviewKeycapStyleProperty);
        set => this.SetValue(PreviewKeycapStyleProperty, value);
    }

    /// <summary>Gets or sets the shortcut made available through the Use default button.</summary>
    public KeyboardShortcut? DefaultShortcut
    {
        get => (KeyboardShortcut?)this.GetValue(DefaultShortcutProperty);
        set => this.SetValue(DefaultShortcutProperty, value);
    }

    /// <summary>Gets or sets whether the user can clear the shortcut.</summary>
    public bool AllowClear
    {
        get => (bool)this.GetValue(AllowClearProperty);
        set => this.SetValue(AllowClearProperty, value);
    }

    /// <summary>Gets or sets whether to add the Windows modifier to each newly captured shortcut.</summary>
    public bool IncludeWindowsKey
    {
        get => (bool)this.GetValue(IncludeWindowsKeyProperty);
        set => this.SetValue(IncludeWindowsKeyProperty, value);
    }

    /// <summary>Gets or sets a callback that returns an error message for a restricted shortcut, or null to allow it.</summary>
    /// <remarks>The callback runs on the UI thread while editing and when the user submits the shortcut.</remarks>
    public Func<KeyboardShortcut, string?>? ValidateShortcut { get; set; }

    /// <summary>Gets or sets an asynchronous callback that returns an error message for a restricted shortcut, or null to allow it.</summary>
    /// <remarks>Takes precedence over <see cref="ValidateShortcut"/>. The token is canceled when the draft changes or the dialog closes.</remarks>
    public Func<KeyboardShortcut, CancellationToken, Task<string?>>? ValidateShortcutAsync { get; set; }

    /// <summary>Gets or sets a callback that finds an existing assignment for a shortcut, or returns null if it is available.</summary>
    /// <remarks>The callback runs on the UI thread while editing and when the user submits the shortcut.</remarks>
    public Func<KeyboardShortcut, ShortcutConflict?>? FindConflict { get; set; }

    /// <summary>Gets or sets an asynchronous callback that finds an existing assignment, or returns null if the shortcut is available.</summary>
    /// <remarks>Takes precedence over <see cref="FindConflict"/>. The token is canceled when the draft changes or the dialog closes.</remarks>
    public Func<KeyboardShortcut, CancellationToken, Task<ShortcutConflict?>>? FindConflictAsync { get; set; }

    /// <summary>Creates a keyboard shortcut editor.</summary>
    public ShortcutEditor()
    {
        this.DefaultStyleKey = typeof(ShortcutEditor);
        this.RegisterPropertyChangedCallback(AutomationProperties.NameProperty, (_, _) => this.UpdateButtonAutomation());
        this.RegisterPropertyChangedCallback(AutomationProperties.HelpTextProperty, (_, _) => this.UpdateButtonAutomation());
        WinUIResourceStrings.ObserveChanges(this, this.OnResourcesChanged);
        ElementLifetime.OnDetached(this, () => this._session?.Dismiss());
    }

    /// <inheritdoc />
    [WinRT.DynamicWindowsRuntimeCast(typeof(ButtonBase))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBlock))]
    protected override void OnApplyTemplate()
    {
        if (this._editButton is not null)
        {
            this._editButton.Click -= this.OnEditClick;
        }

        base.OnApplyTemplate();
        this._editButton = this.GetTemplateChild("PART_EditButton") as ButtonBase;
        this._assignText = this.GetTemplateChild("PART_AssignText") as TextBlock;
        this._defaultHelpText = null;
        if (this._editButton is not null)
        {
            this._editButton.Click += this.OnEditClick;
        }

        this.UpdatePreview();
    }

    /// <summary>Shows the editor dialog and returns whether the user changed the shortcut.</summary>
    /// <remarks>Returns false if another content dialog is already open on the UI thread.</remarks>
    public async Task<bool> EditAsync()
    {
        if (this.ActiveDialog is not null || this.XamlRoot is not { } xamlRoot || !this.IsEnabled)
        {
            return false;
        }

        var strings = this.Strings;
        var capture = new ShortcutCaptureView(this.Shortcut, this.DefaultShortcut, this.AllowClear, this.IncludeWindowsKey, strings);
        var dialog = new ContentDialog
        {
            XamlRoot = xamlRoot,
            RequestedTheme = this.ActualTheme,
            Title = strings.DialogTitle,
            Content = capture,
            PrimaryButtonText = strings.SaveButtonText,
            CloseButtonText = strings.CancelButtonText,
        };
        using var session = new EditSession(this, dialog, capture, strings);
        this._session = session;

        try
        {
            session.RefreshDraft();
            await dialog.ShowAsync();
            return session.ShortcutChanged;
        }
        catch (COMException error) when (error.HResult == unchecked((int)0x80000019))
        {
            // WinUI permits only one open ContentDialog on the UI thread.
            return false;
        }
        finally
        {
            this._session = null;
        }
    }

    internal Task<bool> TrySubmitDraftAsync(ShortcutCaptureView capture)
    {
        return this._session is { } session && ReferenceEquals(session.Dialog.Content, capture)
            ? session.ReviewAsync(submit: true)
            : Task.FromResult(false);
    }

    private async Task<DraftReview> ReviewDraftAsync(
        ShortcutCaptureView capture,
        CancellationToken cancellationToken)
    {
        if (!capture.CanSave)
        {
            return default;
        }

        if (capture.Draft is not { } draft || this.Shortcut == draft)
        {
            return new DraftReview(true);
        }

        try
        {
            var error = this.ValidateShortcutAsync is { } validateAsync
                ? await validateAsync(draft, cancellationToken).WaitAsync(cancellationToken)
                : this.ValidateShortcut?.Invoke(draft);
            cancellationToken.ThrowIfCancellationRequested();
            if (!string.IsNullOrWhiteSpace(error))
            {
                return new DraftReview(false, _ => error);
            }

            var conflict = this.FindConflictAsync is { } findAsync
                ? await findAsync(draft, cancellationToken).WaitAsync(cancellationToken)
                : this.FindConflict?.Invoke(draft);
            if (conflict is null)
            {
                return new DraftReview(true);
            }

            var owner = conflict.OwnerName;
            return conflict.CanReplace
                ? new DraftReview(
                    true,
                    strings => WinUIResourceStrings.Format(
                        strings.ReplaceableConflictMessageFormat, nameof(ShortcutEditorStrings.ReplaceableConflictMessageFormat),
                        owner, strings.ReplaceButtonText), conflict)
                : new DraftReview(
                    false,
                    strings => WinUIResourceStrings.Format(
                        strings.ConflictMessageFormat, nameof(ShortcutEditorStrings.ConflictMessageFormat), owner));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception error)
        {
            Trace.TraceError("Shortcut check failed: {0}", error);
            return new DraftReview(false, static strings => strings.CheckFailedMessage);
        }
    }

    private static async Task<bool> TryReplaceAsync(ShortcutConflict conflict)
    {
        try
        {
            return conflict.TryReplaceAsync is { } tryReplaceAsync ? await tryReplaceAsync() : conflict.TryReplace?.Invoke() == true;
        }
        catch (Exception error)
        {
            Trace.TraceError("Shortcut replacement failed: {0}", error);
            return false;
        }
    }

    private static void OnPreviewChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((ShortcutEditor)sender).UpdatePreview();
    }

    private async void OnEditClick(object sender, RoutedEventArgs args)
    {
        await this.EditAsync();
    }

    private void OnResourcesChanged()
    {
        this.UpdatePreview();
        this._session?.RefreshStrings();
    }

    private void UpdatePreview()
    {
        VisualStateManager.GoToState(this, this.Shortcut is null ? "Unassigned" : "Assigned", false);
        if (this._assignText is not null)
        {
            this._assignText.Text = this.Strings.AssignButtonText;
        }

        this.UpdateButtonAutomation();
    }

    private void UpdateButtonAutomation()
    {
        if (this._editButton is not { } button)
        {
            return;
        }

        var shortcut = this.Shortcut;
        var strings = this.Strings;
        var name = AutomationProperties.GetName(this);
        if (string.IsNullOrWhiteSpace(name))
        {
            name = shortcut is null ? strings.AssignButtonText : strings.EditButtonText;
        }

        WinUIResourceStrings.SetDefaultAutomationName(button, name);
        var property = AutomationProperties.HelpTextProperty;
        var binding = button.GetBindingExpression(property)?.ParentBinding;
        var ownsHelp = binding is not null && binding == this._defaultHelpText;
        if (!ownsHelp && (binding is not null || button.ReadLocalValue(property) != DependencyProperty.UnsetValue
                          || !string.IsNullOrEmpty(AutomationProperties.GetHelpText(button))))
        {
            return;
        }

        var help = AutomationProperties.GetHelpText(this);
        if (string.IsNullOrWhiteSpace(help))
        {
            help = shortcut?.ToString() ?? strings.UnassignedText;
        }

        if (!ownsHelp || !Equals(binding!.Source, help))
        {
            this._defaultHelpText = new Binding { Source = help, Mode = BindingMode.OneTime };
            button.SetBinding(property, this._defaultHelpText);
        }
    }

    private readonly record struct DraftReview(
        bool CanSubmit,
        Func<ShortcutEditorStrings, string>? Message = null,
        ShortcutConflict? Conflict = null)
    {
        public string? ReplaceableOwnerId => this.Conflict is { CanReplace: true } conflict ? conflict.OwnerId : null;
    }

    private sealed partial class EditSession : IDisposable
    {
        private readonly ShortcutEditor _editor;
        private readonly ShortcutCaptureView _capture;
        private readonly ShortcutEditorStrings _strings;
        private CancellationTokenSource? _lookup;
        private string? _offeredOwnerId;
        private Func<ShortcutEditorStrings, string>? _feedback;
        private KeyVisualState _feedbackState;
        private bool _closing;
        private bool _replacing;
        private bool _dismissRequested;

        public ContentDialog Dialog { get; }

        public bool ShortcutChanged { get; private set; }

        public EditSession(ShortcutEditor editor, ContentDialog dialog, ShortcutCaptureView capture, ShortcutEditorStrings strings)
        {
            this._editor = editor;
            this._capture = capture;
            this._strings = strings;
            this.Dialog = dialog;
            this.Dialog.Opened += this.OnOpened;
            this.Dialog.Closing += this.OnClosing;
            this.Dialog.PrimaryButtonClick += this.OnPrimaryButtonClick;
            this._capture.DraftChanged += this.RefreshDraft;
        }

        public void Dispose()
        {
            this.StopLookup();
            this.Dialog.Opened -= this.OnOpened;
            this.Dialog.Closing -= this.OnClosing;
            this.Dialog.PrimaryButtonClick -= this.OnPrimaryButtonClick;
            this._capture.DraftChanged -= this.RefreshDraft;
        }

        public void RefreshStrings()
        {
            if (this._closing)
            {
                return;
            }

            this.Dialog.Title = this._strings.DialogTitle;
            this.Dialog.CloseButtonText = this._strings.CancelButtonText;
            this._capture.RefreshStrings();
            this.UpdatePrimaryButtonText();
            this.RenderFeedback();
        }

        public void RefreshDraft()
        {
            _ = this.ReviewAsync(submit: false);
        }

        public async Task<bool> ReviewAsync(bool submit)
        {
            if (this._closing || this._replacing || (submit && !this.Dialog.IsPrimaryButtonEnabled))
            {
                return false;
            }

            var previous = this._editor.Shortcut;
            var draft = this._capture.Draft;
            var offeredOwnerId = this._offeredOwnerId;
            var pending = this._lookup;
            using var lookup = new CancellationTokenSource();
            this._lookup = lookup;
            Cancel(pending);
            try
            {
                var reviewTask = this._editor.ReviewDraftAsync(this._capture, lookup.Token);
                if (!reviewTask.IsCompleted && this.IsCurrent(lookup))
                {
                    this.ShowStatus(static strings => strings.CheckingMessage);
                }

                var review = await reviewTask;
                if (!this.IsCurrent(lookup))
                {
                    return false;
                }

                if (!submit || !review.CanSubmit || review.ReplaceableOwnerId != offeredOwnerId)
                {
                    this.ApplyReview(review);
                    return false;
                }

                if (review.Conflict is { CanReplace: true } conflict)
                {
                    return await this.ReplaceAsync(conflict, review, previous, draft);
                }

                this.Commit(previous, draft);
                return true;
            }
            catch (OperationCanceledException) when (lookup.IsCancellationRequested)
            {
                return false;
            }
            finally
            {
                if (ReferenceEquals(this._lookup, lookup))
                {
                    this._lookup = null;
                }
            }
        }

        private async Task<bool> ReplaceAsync(
            ShortcutConflict conflict,
            DraftReview review,
            KeyboardShortcut? previous,
            KeyboardShortcut? draft)
        {
            this._replacing = true;
            try
            {
                var owner = conflict.OwnerName;
                var replacement = TryReplaceAsync(conflict);
                if (!replacement.IsCompleted)
                {
                    this._capture.IsEnabled = false;
                    this.ShowStatus(strings => WinUIResourceStrings.Format(
                        strings.ReplacingMessageFormat, nameof(ShortcutEditorStrings.ReplacingMessageFormat), owner));
                }

                if (!await replacement)
                {
                    this.ApplyReview(
                        review with
                        {
                            Message = strings => WinUIResourceStrings.Format(
                                strings.ReplacementFailedMessageFormat, nameof(ShortcutEditorStrings.ReplacementFailedMessageFormat), owner),
                        }, KeyVisualState.Error);
                    return false;
                }

                this.Commit(previous, draft);
                return true;
            }
            finally
            {
                this._capture.IsEnabled = true;
                this._replacing = false;
            }
        }

        private void Commit(KeyboardShortcut? previous, KeyboardShortcut? draft)
        {
            if (this._editor.Shortcut != draft)
            {
                this._editor.Shortcut = draft;
            }

            this.ShortcutChanged |= previous != draft;
        }

        private bool IsCurrent(CancellationTokenSource lookup)
        {
            return !this._closing && ReferenceEquals(this._lookup, lookup);
        }

        private void ShowStatus(Func<ShortcutEditorStrings, string> message)
        {
            this.Dialog.IsPrimaryButtonEnabled = false;
            this._feedback = message;
            this._feedbackState = KeyVisualState.Normal;
            this.RenderFeedback();
        }

        private void ApplyReview(DraftReview review, KeyVisualState? state = null)
        {
            this._offeredOwnerId = review.ReplaceableOwnerId;
            this._feedback = review.Message;
            this._feedbackState = state ?? (review.CanSubmit ? KeyVisualState.Warning : KeyVisualState.Error);
            this.RenderFeedback();
            this.UpdatePrimaryButtonText();
            this.Dialog.IsPrimaryButtonEnabled = review.CanSubmit;
        }

        private void RenderFeedback()
        {
            // Localize the current result without restarting validation or replacement.
            this._capture.RenderDraft(this._feedback?.Invoke(this._strings), this._feedbackState);
        }

        private void UpdatePrimaryButtonText()
        {
            var action = this._offeredOwnerId is null ? this._strings.SaveButtonText : this._strings.ReplaceButtonText;
            if (this.Dialog.PrimaryButtonText != action)
            {
                this.Dialog.PrimaryButtonText = action;
            }
        }

        private void OnOpened(ContentDialog sender, ContentDialogOpenedEventArgs args)
        {
            this._capture.FocusCapture();
        }

        private async void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
        {
            var submission = this.ReviewAsync(submit: true);
            if (submission.IsCompletedSuccessfully)
            {
                args.Cancel = !submission.Result;
                return;
            }

            var deferral = args.GetDeferral();
            try
            {
                args.Cancel = !await submission;
            }
            finally
            {
                deferral.Complete();
                if (this._dismissRequested && !this._closing)
                {
                    this.Dialog.Hide();
                }
            }
        }

        private void OnClosing(ContentDialog sender, ContentDialogClosingEventArgs args)
        {
            if (this._replacing)
            {
                args.Cancel = true;
                return;
            }

            this.StopLookup();
        }

        public void Dismiss()
        {
            this._dismissRequested = true;
            if (!this._replacing)
            {
                this.Dialog.Hide();
            }
        }

        private void StopLookup()
        {
            this._closing = true;
            var lookup = this._lookup;
            this._lookup = null;
            Cancel(lookup);
        }

        private static void Cancel(CancellationTokenSource? lookup)
        {
            try
            {
                lookup?.Cancel();
            }
            catch (AggregateException error)
            {
                Trace.TraceError("Shortcut check cancellation failed: {0}", error);
            }
        }
    }
}
