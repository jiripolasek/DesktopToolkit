// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Provides editable text, asynchronous suggestions, and an optional display surface.</summary>
[TemplatePart(Name = "PART_Editor", Type = typeof(AutoSuggestBox))]
[TemplatePart(Name = "PART_EditorHost", Type = typeof(FrameworkElement))]
[TemplatePart(Name = "PART_DisplayHost", Type = typeof(FrameworkElement))]
[TemplatePart(Name = "PART_DisplayPresenter", Type = typeof(ContentPresenter))]
[TemplatePart(Name = "PART_DisplayText", Type = typeof(TextBlock))]
[TemplatePart(Name = "PART_EditButton", Type = typeof(ButtonBase))]
[TemplatePart(Name = "PART_ScopeButton", Type = typeof(ButtonBase))]
[TemplatePart(Name = "PART_AddressRow", Type = typeof(Grid))]
[TemplatePart(Name = "PART_EditorSlot", Type = typeof(Grid))]
[TemplatePart(Name = "PART_EditorAccessories", Type = typeof(FrameworkElement))]
[TemplatePart(Name = "PART_DisplayFrame", Type = typeof(UIElement))]
[TemplatePart(Name = "PART_TrailingPresenter", Type = typeof(ContentPresenter))]
[TemplatePart(Name = "PART_DisplayIcon", Type = typeof(ContentPresenter))]
[TemplatePart(Name = "PART_EditorIcon", Type = typeof(ContentPresenter))]
[TemplatePart(Name = "PART_ClearButton", Type = typeof(ButtonBase))]
public sealed partial class Omnibox : Control, INotifyPropertyChanged
{
    /// <summary>Occurs when a submission, command, suggestion action, or clipboard copy fails.</summary>
    public event EventHandler<Exception>? InteractionFailed;

    /// <summary>Occurs before a typed query or selected suggestion is accepted.</summary>
    public event EventHandler<OmniboxQuerySubmittedEventArgs>? QuerySubmitted;

    /// <summary>Occurs when the current request for suggestions fails.</summary>
    public event EventHandler<Exception>? SuggestionsFailed;

    /// <summary>Identifies the <see cref="Text"/> dependency property.</summary>
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(Omnibox), new PropertyMetadata(string.Empty, OnTextChanged));

    /// <summary>Identifies the <see cref="PlaceholderText"/> dependency property.</summary>
    public static readonly DependencyProperty PlaceholderTextProperty = DependencyProperty.Register(
        nameof(PlaceholderText), typeof(string), typeof(Omnibox), new PropertyMetadata(string.Empty, OnEditorOptionsChanged));

    /// <summary>Identifies the <see cref="IsDisplayModeEnabled"/> dependency property.</summary>
    public static readonly DependencyProperty IsDisplayModeEnabledProperty = DependencyProperty.Register(
        nameof(IsDisplayModeEnabled), typeof(bool), typeof(Omnibox),
        new PropertyMetadata(false, (sender, _) => ((Omnibox)sender).OnEditorPresentationChanged()));

    /// <summary>Identifies the <see cref="DisplayContent"/> dependency property.</summary>
    public static readonly DependencyProperty DisplayContentProperty = DependencyProperty.Register(
        nameof(DisplayContent), typeof(object), typeof(Omnibox), new PropertyMetadata(null, OnDisplayOptionsChanged));

    /// <summary>Identifies the <see cref="DisplayContentTemplate"/> dependency property.</summary>
    public static readonly DependencyProperty DisplayContentTemplateProperty = DependencyProperty.Register(
        nameof(DisplayContentTemplate), typeof(DataTemplate), typeof(Omnibox), new PropertyMetadata(null, OnDisplayOptionsChanged));

    /// <summary>Identifies the <see cref="TrailingContent"/> dependency property.</summary>
    public static readonly DependencyProperty TrailingContentProperty = DependencyProperty.Register(
        nameof(TrailingContent), typeof(object), typeof(Omnibox), new PropertyMetadata(null));

    /// <summary>Identifies the <see cref="TrailingContentTemplate"/> dependency property.</summary>
    public static readonly DependencyProperty TrailingContentTemplateProperty = DependencyProperty.Register(
        nameof(TrailingContentTemplate), typeof(DataTemplate), typeof(Omnibox), new PropertyMetadata(null));

    /// <summary>Identifies the <see cref="SuggestionItemTemplate"/> dependency property.</summary>
    public static readonly DependencyProperty SuggestionItemTemplateProperty = DependencyProperty.Register(
        nameof(SuggestionItemTemplate), typeof(DataTemplate), typeof(Omnibox), new PropertyMetadata(null, OnEditorOptionsChanged));

    /// <summary>Identifies the <see cref="SuggestionIconColumnMode"/> dependency property.</summary>
    public static readonly DependencyProperty SuggestionIconColumnModeProperty = DependencyProperty.Register(
        nameof(SuggestionIconColumnMode), typeof(OmniboxSuggestionIconColumnMode), typeof(Omnibox),
        new PropertyMetadata(OmniboxSuggestionIconColumnMode.Auto, (sender, _) => ((Omnibox)sender).UpdateSuggestionIconColumn()));

    /// <summary>Identifies the <see cref="EditorStyle"/> dependency property.</summary>
    public static readonly DependencyProperty EditorStyleProperty = DependencyProperty.Register(
        nameof(EditorStyle), typeof(Style), typeof(Omnibox), new PropertyMetadata(null));

    /// <summary>Identifies the <see cref="ActionButtonStyle"/> dependency property.</summary>
    public static readonly DependencyProperty ActionButtonStyleProperty = DependencyProperty.Register(
        nameof(ActionButtonStyle), typeof(Style), typeof(Omnibox), new PropertyMetadata(null));

    /// <summary>Identifies the <see cref="QueryIconSource"/> dependency property.</summary>
    public static readonly DependencyProperty QueryIconSourceProperty = DependencyProperty.Register(
        nameof(QueryIconSource), typeof(IconSource), typeof(Omnibox),
        new PropertyMetadata(null, (sender, _) => ((Omnibox)sender).UpdateQueryIcon()));

    /// <summary>Identifies the <see cref="Strings"/> dependency property.</summary>
    public static readonly DependencyProperty StringsProperty = DependencyProperty.Register(
        nameof(Strings), typeof(OmniboxStrings), typeof(Omnibox), new PropertyMetadata(null, OnEditorOptionsChanged));

    /// <summary>Identifies the <see cref="Scopes"/> dependency property.</summary>
    public static readonly DependencyProperty ScopesProperty = DependencyProperty.Register(
        nameof(Scopes), typeof(object), typeof(Omnibox), new PropertyMetadata(null, (sender, _) => ((Omnibox)sender).ClearSuggestions()));

    /// <summary>Identifies the <see cref="ShowSuggestionsOnOpen"/> dependency property.</summary>
    public static readonly DependencyProperty ShowSuggestionsOnOpenProperty = DependencyProperty.Register(
        nameof(ShowSuggestionsOnOpen), typeof(bool), typeof(Omnibox), new PropertyMetadata(false));

    /// <summary>Identifies the <see cref="IsTabCompletionEnabled"/> dependency property.</summary>
    public static readonly DependencyProperty IsTabCompletionEnabledProperty = DependencyProperty.Register(
        nameof(IsTabCompletionEnabled), typeof(bool), typeof(Omnibox),
        new PropertyMetadata(false, (sender, _) => ((Omnibox)sender).OnTabCompletionChanged()));

    private AutoSuggestBox? _editor;
    private FrameworkElement? _editorHost;
    private FrameworkElement? _displayHost;
    private ContentPresenter? _displayPresenter;
    private TextBlock? _displayText;
    private ButtonBase? _editButton;
    private ButtonBase? _scopeButton;
    private CancellationTokenSource? _suggestionsRequest;
    private Func<OmniboxQuery, CancellationToken, Task<IReadOnlyList<OmniboxSuggestion>>>? _suggestionProvider;
    private DataTemplate? _defaultSuggestionTemplate;
    private OmniboxScope? _activeScope;
    private string _draft = string.Empty;
    private bool _isEditing;
    private bool _editorVisible = true;
    private bool _focusOnLoad;
    private Action? _detachMenuClosed;
    private bool _committing;
    private int _focusRequest;

    /// <summary>Gets or sets the optional source for a result's secondary actions.</summary>
    public Func<OmniboxSuggestion, IReadOnlyList<OmniboxSuggestionAction>>? SuggestionActionProvider { get; set; }

    /// <summary>Gets or sets an asynchronous handler that accepts or rejects a submission.</summary>
    public Func<OmniboxQuerySubmittedEventArgs, CancellationToken, Task<OmniboxSubmissionResult>>? SubmissionHandler { get; set; }

    /// <summary>Gets or sets the committed text. Call <see cref="CancelEdit"/> to replace an active draft.</summary>
    public string Text
    {
        get => (string?)this.GetValue(TextProperty) ?? string.Empty;
        set => this.SetValue(TextProperty, value ?? string.Empty);
    }

    /// <summary>Gets or sets the placeholder shown when the editor has no text.</summary>
    public string PlaceholderText
    {
        get => (string?)this.GetValue(PlaceholderTextProperty) ?? string.Empty;
        set => this.SetValue(PlaceholderTextProperty, value);
    }

    /// <summary>Gets or sets whether to show display content between editing sessions.</summary>
    public bool IsDisplayModeEnabled
    {
        get => (bool)this.GetValue(IsDisplayModeEnabledProperty);
        set => this.SetValue(IsDisplayModeEnabledProperty, value);
    }

    /// <summary>Gets or sets the read-only surface. The default content is the committed text.</summary>
    public object? DisplayContent
    {
        get => this.GetValue(DisplayContentProperty);
        set => this.SetValue(DisplayContentProperty, value);
    }

    /// <summary>Gets or sets the template used for the display content.</summary>
    public DataTemplate? DisplayContentTemplate
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
        get => (DataTemplate?)this.GetValue(DisplayContentTemplateProperty);
        set => this.SetValue(DisplayContentTemplateProperty, value);
    }

    /// <summary>Gets or sets accessory content visible in both display and edit modes.</summary>
    public object? TrailingContent
    {
        get => this.GetValue(TrailingContentProperty);
        set => this.SetValue(TrailingContentProperty, value);
    }

    /// <summary>Gets or sets the template used for the accessory content.</summary>
    public DataTemplate? TrailingContentTemplate
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
        get => (DataTemplate?)this.GetValue(TrailingContentTemplateProperty);
        set => this.SetValue(TrailingContentTemplateProperty, value);
    }

    /// <summary>Gets or sets a template for an <see cref="OmniboxSuggestion"/> row.</summary>
    public DataTemplate? SuggestionItemTemplate
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
        get => (DataTemplate?)this.GetValue(SuggestionItemTemplateProperty);
        set => this.SetValue(SuggestionItemTemplateProperty, value);
    }

    /// <summary>Gets or sets the icon column mode for built-in suggestion rows. Defaults to <see cref="OmniboxSuggestionIconColumnMode.Auto"/>.</summary>
    public OmniboxSuggestionIconColumnMode SuggestionIconColumnMode
    {
        get => (OmniboxSuggestionIconColumnMode)this.GetValue(SuggestionIconColumnModeProperty);
        set => this.SetValue(SuggestionIconColumnModeProperty, value);
    }

    /// <summary>Gets or sets a style for the inner <see cref="AutoSuggestBox"/>.</summary>
    public Style? EditorStyle
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
        get => (Style?)this.GetValue(EditorStyleProperty);
        set => this.SetValue(EditorStyleProperty, value);
    }

    /// <summary>Gets or sets the style applied to the edit and clear-text buttons in the default template.</summary>
    public Style? ActionButtonStyle
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
        get => (Style?)this.GetValue(ActionButtonStyleProperty);
        set => this.SetValue(ActionButtonStyleProperty, value);
    }

    /// <summary>Gets or sets the icon for the submit button. A null value hides the button.</summary>
    public IconSource? QueryIconSource
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(IconSource))]
        get => (IconSource?)this.GetValue(QueryIconSourceProperty);
        set => this.SetValue(QueryIconSourceProperty, value);
    }

    /// <summary>Gets or sets labels for this instance. Clearing the property restores toolkit resources.</summary>
    public OmniboxStrings Strings
    {
        get => (OmniboxStrings?)this.GetValue(StringsProperty) ?? OmniboxStrings.Default;
        set => this.SetValue(StringsProperty, value);
    }

    /// <summary>Gets or sets the scopes available through typed keywords and aliases.</summary>
    public IReadOnlyList<OmniboxScope> Scopes
    {
        get => (IReadOnlyList<OmniboxScope>?)this.GetValue(ScopesProperty) ?? Array.Empty<OmniboxScope>();
        set => this.SetValue(ScopesProperty, value);
    }

    /// <summary>Gets or sets whether <see cref="BeginEdit"/> requests suggestions for the initial draft.</summary>
    public bool ShowSuggestionsOnOpen
    {
        get => (bool)this.GetValue(ShowSuggestionsOnOpenProperty);
        set => this.SetValue(ShowSuggestionsOnOpenProperty, value);
    }

    /// <summary>Gets or sets whether Tab completes scopes and cycles results. Defaults to normal focus traversal.</summary>
    public bool IsTabCompletionEnabled
    {
        get => (bool)this.GetValue(IsTabCompletionEnabledProperty);
        set => this.SetValue(IsTabCompletionEnabledProperty, value);
    }

    /// <summary>Gets or sets the asynchronous suggestion provider, called on the control's dispatcher.</summary>
    public Func<OmniboxQuery, CancellationToken, Task<IReadOnlyList<OmniboxSuggestion>>>? SuggestionProvider
    {
        get => this._suggestionProvider;
        set
        {
            this.ClearSuggestions();
            this._suggestionProvider = value;
        }
    }

    /// <summary>Gets the draft without the scope prefix or a temporary suggestion preview.</summary>
    public string QueryText => this._draft;

    /// <summary>Gets the active scope, if any.</summary>
    public OmniboxScope? ActiveScope => this._activeScope;

    /// <summary>Gets whether the editable input is visible.</summary>
    public bool IsEditing => this._isEditing || !this.IsDisplayModeEnabled;

    private bool HasEditorFocus => this.HasFocus(this._editorHost) || this.HasFocus(this._suggestionsList);

    /// <summary>Initializes an omnibox.</summary>
    public Omnibox()
    {
        this.DefaultStyleKey = typeof(Omnibox);
        this.Loaded += this.OnLoaded;
        this.Unloaded += this.OnUnloaded;
        this.AccessKeyInvoked += this.OnEditAccessKeyInvoked;
        this.RegisterPropertyChangedCallback(
            IsEnabledProperty, (_, _) =>
            {
                if (!this.IsEnabled)
                {
                    this.ResetEditor(restoreFocus: false);
                }
            });
        this.RegisterPropertyChangedCallback(AutomationProperties.NameProperty, (_, _) => this.UpdateEditorOptions());
        this.RegisterPropertyChangedCallback(AutomationProperties.LabeledByProperty, (_, _) => this.UpdateEditorOptions());
        WinUIResourceStrings.ObserveChanges(this, this.UpdateEditorOptions);
    }

    /// <summary>Occurs when QueryText, ActiveScope, or IsEditing changes.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Shows and focuses the editor. An explicit scope starts with an empty draft.</summary>
    /// <remarks>If the display menu vetoes dismissal, the current mode and draft are preserved.</remarks>
    public void BeginEdit(OmniboxScope? scope = null)
    {
        if (!this.IsEnabled)
        {
            return;
        }

        this._detachMenuClosed?.Invoke();
        var display = this.DisplayContent as INavigationDisplayContent<UIElement, FlyoutBase>;
        var menu = display?.OpenMenu ?? this._displayMenu;
        var showSuggestions = this.ShowSuggestionsOnOpen || scope is not null;
        var editing = false;
        if (menu is { IsOpen: true } closingMenu)
        {
            this._detachMenuClosed = Detach;
            closingMenu.Closed += OnMenuClosed;

            void Detach()
            {
                closingMenu.Closed -= OnMenuClosed;
                this._detachMenuClosed = null;
            }

            void OnMenuClosed(object? sender, object args)
            {
                Detach();
                if (editing)
                {
                    this.QueueEditorFocus(selectAll: true, showSuggestions);
                }
            }
        }

        if (display?.TryDismissMenu() == false)
        {
            this._detachMenuClosed?.Invoke();
            return;
        }

        this._displayMenu?.Hide();
        var resetDraft = this.IsDisplayModeEnabled || scope is not null || !this._isEditing;
        this._isEditing = true;
        if (resetDraft)
        {
            this.CancelSubmission();
            this.SetDraft(scope is null ? this.Text : string.Empty, scope);
        }

        this._focusOnLoad = true;
        this.UpdateMode();
        editing = true;
        if (this._detachMenuClosed is null)
        {
            this.QueueEditorFocus(selectAll: true, showSuggestions);
        }
    }

    /// <summary>Discards the draft, closes suggestions, and restores the committed text.</summary>
    public void CancelEdit()
    {
        this.ResetEditor(restoreFocus: true);
    }

    /// <inheritdoc />
    [WinRT.DynamicWindowsRuntimeCast(typeof(AutoSuggestBox))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ContentPresenter))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBlock))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ButtonBase))]
    protected override void OnApplyTemplate()
    {
        this.DisconnectTemplate();
        base.OnApplyTemplate();
        this._editor = this.GetTemplateChild("PART_Editor") as AutoSuggestBox;
        this._editorHost = this.GetTemplateChild("PART_EditorHost") as FrameworkElement ?? this._editor;
        this._displayHost = this.GetTemplateChild("PART_DisplayHost") as FrameworkElement;
        this._displayPresenter = this.GetTemplateChild("PART_DisplayPresenter") as ContentPresenter;
        this._displayText = this.GetTemplateChild("PART_DisplayText") as TextBlock;
        this._editButton = this.GetTemplateChild("PART_EditButton") as ButtonBase;
        this._scopeButton = this.GetTemplateChild("PART_ScopeButton") as ButtonBase;
        this.ConnectPresentation();

        if (this._editor is { } editor)
        {
            this._defaultSuggestionTemplate = editor.ItemTemplate ?? this._presentationResources!.DefaultSuggestionTemplate;
            editor.Text = this._draft;
            editor.Loaded += this.OnEditorLoaded;
            editor.TextChanged += this.OnEditorTextChanged;
            editor.QuerySubmitted += this.OnEditorQuerySubmitted;
            editor.SuggestionChosen += this.OnSuggestionChosen;
        }

        if (this._editorHost is { } host)
        {
            host.LostFocus += this.OnEditorLostFocus;
            host.PreviewKeyDown += this.OnEditorKeyDown;
            host.PreviewKeyUp += this.OnEditorKeyUp;
        }

        if (this._displayHost is { } display)
        {
            display.Tapped += this.OnDisplayTapped;
            display.PreviewKeyDown += this.OnDisplayKeyDown;
        }

        if (this._editButton is { } editButton)
        {
            editButton.Click += this.OnEditClick;
        }

        if (this._scopeButton is { } scopeButton)
        {
            scopeButton.Click += this.OnScopeClick;
        }

        this.UpdateMode();
        this.UpdateEditorOptions();
        this.UpdateQueryIcon();
        this.UpdateDisplay();
        if (this._focusOnLoad)
        {
            this.QueueEditorFocus(selectAll: true, this.ShowSuggestionsOnOpen || this._activeScope is not null);
        }
    }

    private void DisconnectTemplate()
    {
        this._detachMenuClosed?.Invoke();
        this.ClearSuggestions();
        this.CancelSubmission();
        this.DisconnectPresentation();
        if (this._editor is { } editor)
        {
            editor.Loaded -= this.OnEditorLoaded;
            editor.TextChanged -= this.OnEditorTextChanged;
            editor.QuerySubmitted -= this.OnEditorQuerySubmitted;
            editor.SuggestionChosen -= this.OnSuggestionChosen;
        }

        if (this._editorHost is { } host)
        {
            host.LostFocus -= this.OnEditorLostFocus;
            host.PreviewKeyDown -= this.OnEditorKeyDown;
            host.PreviewKeyUp -= this.OnEditorKeyUp;
        }

        if (this._displayHost is { } display)
        {
            display.Tapped -= this.OnDisplayTapped;
            display.PreviewKeyDown -= this.OnDisplayKeyDown;
        }

        if (this._displayPresenter is { } presenter)
        {
            presenter.Content = null;
        }

        if (this._editButton is { } editButton)
        {
            editButton.Click -= this.OnEditClick;
        }

        if (this._scopeButton is { } scopeButton)
        {
            scopeButton.Click -= this.OnScopeClick;
        }
    }

    private static void OnTextChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var box = (Omnibox)sender;
        box.UpdateDisplay();
        if (!box._isEditing && !box._committing)
        {
            box.SetDraft(box.Text, null);
        }
    }

    private static void OnEditorOptionsChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((Omnibox)sender).UpdateEditorOptions();
    }

    private static void OnDisplayOptionsChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((Omnibox)sender).UpdateDisplay();
    }

    private void OnEditorLoaded(object sender, RoutedEventArgs args)
    {
        this.AttachSuggestionLayout();
    }

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        if (this._focusOnLoad)
        {
            this.UpdateMode();
            this.QueueEditorFocus(selectAll: true, this.ShowSuggestionsOnOpen || this._activeScope is not null);
        }
        else if (this._editorPopup is not null)
        {
            this.UpdateWindowedPresentation();
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        if (ElementLifetime.IsConnected(this))
        {
            return;
        }

        this.ResetEditor(restoreFocus: false);
        this.CloseEditorPopup();
    }

    private void UpdateDisplay()
    {
        var hasContent = this.DisplayContent is not null || this.DisplayContentTemplate is not null;
        if (this._displayPresenter is { } presenter)
        {
            presenter.ContentTemplate = this.DisplayContentTemplate;
            presenter.Content = hasContent ? this.DisplayContent ?? this.Text : null;
            presenter.Visibility = hasContent ? Visibility.Visible : Visibility.Collapsed;
        }

        if (this._displayText is { } text)
        {
            text.Visibility = hasContent ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    private void UpdateMode()
    {
        this.UpdateWindowedPresentation();
        if (this._displayHost is { } display)
        {
            display.Visibility = this.IsEditing ? Visibility.Collapsed : Visibility.Visible;
        }

        if (this._displayFrame is { } frame)
        {
            frame.Visibility = this.IsEditing ? Visibility.Collapsed : Visibility.Visible;
        }

        if (this._editorHost is { } host)
        {
            host.Visibility = this.IsEditing ? Visibility.Visible : Visibility.Collapsed;
        }

        if (this._editorVisible != this.IsEditing)
        {
            this._editorVisible = this.IsEditing;
            this.PropertyChanged?.Invoke(this, new(nameof(this.IsEditing)));
        }
    }

    private void UpdateEditorOptions()
    {
        var strings = this.Strings;
        if (this._editor is { } editor)
        {
            editor.PlaceholderText = this._activeScope?.PlaceholderText ?? this.PlaceholderText;
            this.UpdateEditorAutomation(editor);
        }

        if (this._editButton is { } editButton)
        {
            WinUIResourceStrings.SetDefaultAutomationName(editButton, strings.EditText);
            ToolTipService.SetToolTip(editButton, strings.EditToolTip ?? strings.EditText);
        }

        if (this._scopeButton is { } scopeButton)
        {
            scopeButton.Content = this._activeScope?.Label;
            scopeButton.Visibility = this._activeScope is null ? Visibility.Collapsed : Visibility.Visible;
            if (this._activeScope is { } scope)
            {
                NavigationVisuals.SetButtonLabel(scopeButton, strings.FormatClearScope(scope.Label));
            }
        }

        this.UpdateEditorAccessories();
        this.UpdateContextLabels();
        this.UpdateSuggestionHint();
        this.RefreshSuggestionLabels();
    }

    private void UpdateQueryIcon()
    {
        if (this._editor is { } editor)
        {
            editor.QueryIcon = this._activeScope is null && this.QueryIconSource is { } source
                ? new IconSourceElement { IconSource = source }
                : null;
        }
    }

    private void OnEditClick(object sender, RoutedEventArgs args)
    {
        this.BeginEdit();
    }

    private void OnEditAccessKeyInvoked(UIElement sender, AccessKeyInvokedEventArgs args)
    {
        if (this.IsDisplayModeEnabled && this.IsEnabled)
        {
            this.BeginEdit();
            args.Handled = true;
        }
    }

    private void OnDisplayKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.Key is not (VirtualKey.Left or VirtualKey.Right)
            || NavigationVisuals.HasNavigationModifier()
            || this.DisplayContent is not INavigationDisplayContent<UIElement, FlyoutBase> display
            || this._editButton is not { IsEnabled: true, Visibility: Visibility.Visible } edit
            || this.XamlRoot is not { } root
            || display.LastNavigationTarget is not { } last)
        {
            return;
        }

        var forward = (args.Key == VirtualKey.Right) == (this.FlowDirection == FlowDirection.LeftToRight);
        var focused = FocusManager.GetFocusedElement(root);
        if (forward && ReferenceEquals(focused, last))
        {
            args.Handled = edit.Focus(FocusState.Keyboard);
        }
        else if (!forward && ReferenceEquals(focused, edit))
        {
            args.Handled = last.Focus(FocusState.Keyboard);
        }
    }

    private void OnDisplayTapped(object sender, TappedRoutedEventArgs args)
    {
        if (IsDisplayBackground(sender, args.OriginalSource))
        {
            this.BeginEdit();
            args.Handled = true;
        }
    }

    private void OnScopeClick(object sender, RoutedEventArgs args)
    {
        this.ChangeScope(null, this._draft);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(DependencyObject))]
    private void OnEditorKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.Key == VirtualKey.Escape
            && (this.IsDisplayModeEnabled
                || this._activeScope is not null
                || this._draft != this.Text
                || this.IsResultListOpen
                || this._suggestionsRequest is not null
                || this._submission is not null))
        {
            this.CancelEdit();
            args.Handled = true;
        }
        else if (args.Key == VirtualKey.Back
                 && this._activeScope is not null
                 && this.InputText.Length == 0
                 && !NavigationVisuals.Contains(this._suggestionsList, args.OriginalSource as DependencyObject))
        {
            this.ChangeScope(null, string.Empty);
            args.Handled = true;
        }
        else
        {
            this.HandleSuggestionKeys(args);
        }
    }

    private void OnEditorLostFocus(object sender, RoutedEventArgs args)
    {
        var request = this._focusRequest;
        this.DispatcherQueue.TryEnqueue(() =>
        {
            if (request != this._focusRequest
                || this._focusOnLoad
                || !this.IsEditing
                || this.HasEditorFocus
                || !this.IsLoaded
                || this._invokingSuggestion
                || this._actionMenu is not null
                || this._submission is not null)
            {
                return;
            }

            if (this.IsDisplayModeEnabled)
            {
                this.ResetEditor(restoreFocus: false);
            }
            else
            {
                this.ClearSuggestions();
            }
        });
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(DependencyObject))]
    private bool HasFocus(FrameworkElement? element)
    {
        return this.XamlRoot is { } root && NavigationVisuals.Contains(element, FocusManager.GetFocusedElement(root) as DependencyObject);
    }

    private void QueueEditorFocus(bool selectAll, bool showSuggestions, OmniboxSuggestionReason reason = OmniboxSuggestionReason.Opened)
    {
        var request = ++this._focusRequest;
        this.DispatcherQueue.TryEnqueue(async () =>
        {
            if (request != this._focusRequest || !this.IsLoaded || !this.IsEditing || this._editor is not { } editor)
            {
                return;
            }

            this._focusOnLoad = false;
            editor.ApplyTemplate();
            this.AttachSuggestionLayout();
            if (NavigationVisuals.FindTextBox(editor) is { } textBox)
            {
                textBox.Focus(FocusState.Keyboard);
                if (selectAll)
                {
                    textBox.SelectAll();
                }
                else
                {
                    textBox.SelectionStart = textBox.Text.Length;
                }
            }
            else
            {
                editor.Focus(FocusState.Programmatic);
            }

            if (showSuggestions)
            {
                await this.RequestSuggestionsAsync(reason);
            }
        });
    }

    private void ResetEditor(bool restoreFocus)
    {
        this._detachMenuClosed?.Invoke();
        var hadEditorFocus = restoreFocus && this.HasFocus(this._editorHost);
        this.CancelSubmission();
        this.CloseSuggestionActions();
        this._focusRequest++;
        this._focusOnLoad = false;
        this._isEditing = false;
        this.SetDraft(this.Text, null);
        this.UpdateMode();
        if (hadEditorFocus && this.IsDisplayModeEnabled)
        {
            this._editButton?.Focus(FocusState.Programmatic);
        }
    }

    private void SetDraft(string text, OmniboxScope? scope)
    {
        this.ClearSuggestions();
        this.SetDraftValues(text, scope);
        if (this._editor is { } editor)
        {
            editor.Text = text;
        }

        this.UpdateEditorOptions();
        this.UpdateQueryIcon();
    }

    private void SetDraftValues(string text, OmniboxScope? scope)
    {
        var textChanged = this._draft != text;
        var scopeChanged = !ReferenceEquals(this._activeScope, scope);
        this._draft = text;
        this._activeScope = scope;
        if (textChanged)
        {
            this.PropertyChanged?.Invoke(this, new(nameof(this.QueryText)));
        }

        if (scopeChanged)
        {
            this.PropertyChanged?.Invoke(this, new(nameof(this.ActiveScope)));
        }
    }

    private void ChangeScope(OmniboxScope? scope, string text)
    {
        this.CancelSubmission();
        this.CancelSuggestionRequest();
        this._preview = null;
        this._pendingTab = null;
        this.SetDraftValues(text, scope);
        if (this._editor is { } editor)
        {
            editor.Text = text;
        }

        this.UpdateQueryIcon();
        this.UpdateEditorOptions();
        this.QueueEditorFocus(selectAll: false, showSuggestions: true, OmniboxSuggestionReason.ScopeChanged);
    }

    private async void OnEditorTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput || !this.IsEditing || !this.IsEnabled || !args.CheckCurrent())
        {
            return;
        }

        this.AttachSuggestionLayout();
        await this.ProcessInputAsync(this.InputText);
    }

    private async Task ProcessInputAsync(string text)
    {
        if (!this.IsEditing || !this.IsEnabled || text == this._draft || text == this.PreviewText)
        {
            return;
        }

        this._isEditing = true;
        this.CancelSubmission();
        this._preview = null;
        if (this._activeScope is null)
        {
            var alias = this.Scopes
                .Where(scope => scope.Alias is { Length: > 0 } prefix && text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(scope => scope.Alias!.Length).FirstOrDefault();
            if (alias is not null)
            {
                this.ChangeScope(alias, text[alias.Alias!.Length..]);
                return;
            }

            var separator = text.AsSpan().IndexOfAny(' ', '\t');
            if (separator > 0 && this.FindScope(text[..separator]) is { } scope)
            {
                this.ChangeScope(scope, text[(separator + 1)..]);
                return;
            }
        }

        this._focusRequest++;
        this.SetDraftValues(text, this._activeScope);
        this.UpdateEditorAccessories();
        await this.RequestSuggestionsAsync(OmniboxSuggestionReason.Input);
    }

    private OmniboxScope? FindScope(string keyword)
    {
        return this.Scopes.FirstOrDefault(scope => string.Equals(keyword, scope.Keyword, StringComparison.OrdinalIgnoreCase));
    }
}
