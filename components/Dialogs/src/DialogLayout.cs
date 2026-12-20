// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Diagnostics;
using System.Windows.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.System;
using WinRT;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Provides a common heading, body, and command area for in-app and windowed dialogs.</summary>
[TemplatePart(Name = "PART_LayoutViewport", Type = typeof(ScrollViewer))]
[TemplatePart(Name = "PART_Header", Type = typeof(FrameworkElement))]
[TemplatePart(Name = "PART_Heading", Type = typeof(TextBlock))]
[TemplatePart(Name = "PART_Subtitle", Type = typeof(TextBlock))]
[TemplatePart(Name = "PART_SeverityIconHost", Type = typeof(Border))]
[TemplatePart(Name = "PART_HeaderHelpButton", Type = typeof(ButtonBase))]
[TemplatePart(Name = "PART_Body", Type = typeof(ScrollViewer))]
[TemplatePart(Name = "PART_Message", Type = typeof(TextBlock))]
[TemplatePart(Name = "PART_Content", Type = typeof(ContentPresenter))]
[TemplatePart(Name = "PART_ErrorText", Type = typeof(TextBlock))]
[TemplatePart(Name = "PART_Footer", Type = typeof(FrameworkElement))]
[TemplatePart(Name = "PART_PrimaryButton", Type = typeof(Button))]
[TemplatePart(Name = "PART_SecondaryButton", Type = typeof(Button))]
[TemplatePart(Name = "PART_CloseButton", Type = typeof(Button))]
[TemplatePart(Name = "PART_DismissButton", Type = typeof(ButtonBase))]
[TemplatePart(Name = "PART_BodyContent", Type = typeof(FrameworkElement))]
[TemplatePart(Name = "PART_LayoutRoot", Type = typeof(Grid))]
[TemplatePart(Name = "PART_ActionsLayout", Type = typeof(Grid))]
[TemplatePart(Name = "PART_Actions", Type = typeof(Grid))]
[TemplateVisualState(Name = "CompactHeader", GroupName = "HeaderStates")]
[TemplateVisualState(Name = "SeparatedHeader", GroupName = "HeaderStates")]
[TemplateVisualState(Name = "UntitledForm", GroupName = "HeaderStates")]
public sealed partial class DialogLayout : ContentControl
{
    /// <summary>Occurs after the host opens the layout and applies initial focus.</summary>
    public event EventHandler? Opened;

    internal event Action? PresentationChanged;

    internal event Action<ContentDialogResult>? Completed;

    internal event Action<Exception>? PresentationFailed;

    /// <summary>Identifies the <see cref="Title"/> dependency property.</summary>
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(DialogLayout), new PropertyMetadata(null, OnPresentationChanged));

    /// <summary>Identifies the <see cref="Subject"/> dependency property.</summary>
    public static readonly DependencyProperty SubjectProperty = DependencyProperty.Register(
        nameof(Subject), typeof(string), typeof(DialogLayout), new PropertyMetadata(null, OnPresentationChanged));

    /// <summary>Identifies the <see cref="Subtitle"/> dependency property.</summary>
    public static readonly DependencyProperty SubtitleProperty = DependencyProperty.Register(
        nameof(Subtitle), typeof(string), typeof(DialogLayout), new PropertyMetadata(null, OnPresentationChanged));

    /// <summary>Identifies the <see cref="PrimaryButtonText"/> dependency property.</summary>
    public static readonly DependencyProperty PrimaryButtonTextProperty = DependencyProperty.Register(
        nameof(PrimaryButtonText), typeof(string), typeof(DialogLayout), new PropertyMetadata(null, OnPresentationChanged));

    /// <summary>Identifies the <see cref="SecondaryButtonText"/> dependency property.</summary>
    public static readonly DependencyProperty SecondaryButtonTextProperty = DependencyProperty.Register(
        nameof(SecondaryButtonText), typeof(string), typeof(DialogLayout), new PropertyMetadata(null, OnPresentationChanged));

    /// <summary>Identifies the <see cref="CloseButtonText"/> dependency property.</summary>
    public static readonly DependencyProperty CloseButtonTextProperty = DependencyProperty.Register(
        nameof(CloseButtonText), typeof(string), typeof(DialogLayout), new PropertyMetadata(null, OnPresentationChanged));

    /// <summary>Identifies the <see cref="DismissButtonText"/> dependency property.</summary>
    public static readonly DependencyProperty DismissButtonTextProperty = DependencyProperty.Register(
        nameof(DismissButtonText), typeof(string), typeof(DialogLayout), new PropertyMetadata(null, OnPresentationChanged));

    /// <summary>Identifies the <see cref="DefaultButton"/> dependency property.</summary>
    public static readonly DependencyProperty DefaultButtonProperty = DependencyProperty.Register(
        nameof(DefaultButton), typeof(ContentDialogButton), typeof(DialogLayout),
        new PropertyMetadata(ContentDialogButton.Primary, OnPresentationChanged));

    /// <summary>Identifies the <see cref="IsPrimaryButtonEnabled"/> dependency property.</summary>
    public static readonly DependencyProperty IsPrimaryButtonEnabledProperty = DependencyProperty.Register(
        nameof(IsPrimaryButtonEnabled), typeof(bool), typeof(DialogLayout), new PropertyMetadata(true, OnPresentationChanged));

    /// <summary>Identifies the <see cref="IsSecondaryButtonEnabled"/> dependency property.</summary>
    public static readonly DependencyProperty IsSecondaryButtonEnabledProperty = DependencyProperty.Register(
        nameof(IsSecondaryButtonEnabled), typeof(bool), typeof(DialogLayout), new PropertyMetadata(true, OnPresentationChanged));

    /// <summary>Identifies the <see cref="CanDismiss"/> dependency property.</summary>
    public static readonly DependencyProperty CanDismissProperty = DependencyProperty.Register(
        nameof(CanDismiss), typeof(bool), typeof(DialogLayout), new PropertyMetadata(true, OnPresentationChanged));

    /// <summary>Identifies the <see cref="ShowDismissButton"/> dependency property.</summary>
    public static readonly DependencyProperty ShowDismissButtonProperty = DependencyProperty.Register(
        nameof(ShowDismissButton), typeof(bool), typeof(DialogLayout), new PropertyMetadata(true, OnPresentationChanged));

    /// <summary>Identifies the <see cref="Severity"/> dependency property.</summary>
    public static readonly DependencyProperty SeverityProperty = DependencyProperty.Register(
        nameof(Severity), typeof(DialogSeverity), typeof(DialogLayout), new PropertyMetadata(DialogSeverity.None, OnPresentationChanged));

    /// <summary>Identifies the <see cref="HeaderIconSource"/> dependency property.</summary>
    public static readonly DependencyProperty HeaderIconSourceProperty = DependencyProperty.Register(
        nameof(HeaderIconSource), typeof(IconSource), typeof(DialogLayout), new PropertyMetadata(null, OnPresentationChanged));

    /// <summary>Identifies the <see cref="SeverityForeground"/> dependency property.</summary>
    public static readonly DependencyProperty SeverityForegroundProperty = DependencyProperty.Register(
        nameof(SeverityForeground), typeof(Brush), typeof(DialogLayout), new PropertyMetadata(null, OnPresentationChanged));

    /// <summary>Identifies the <see cref="SeverityLabel"/> dependency property.</summary>
    public static readonly DependencyProperty SeverityLabelProperty = DependencyProperty.Register(
        nameof(SeverityLabel), typeof(string), typeof(DialogLayout), new PropertyMetadata(null, OnPresentationChanged));

    /// <summary>Identifies the <see cref="HelpButtonCommand"/> dependency property.</summary>
    public static readonly DependencyProperty HelpButtonCommandProperty = DependencyProperty.Register(
        nameof(HelpButtonCommand), typeof(ICommand), typeof(DialogLayout), new PropertyMetadata(null, OnPresentationChanged));

    /// <summary>Identifies the <see cref="HelpButtonCommandParameter"/> dependency property.</summary>
    public static readonly DependencyProperty HelpButtonCommandParameterProperty = DependencyProperty.Register(
        nameof(HelpButtonCommandParameter), typeof(object), typeof(DialogLayout), new PropertyMetadata(null, OnPresentationChanged));

    /// <summary>Identifies the <see cref="HelpButtonText"/> dependency property.</summary>
    public static readonly DependencyProperty HelpButtonTextProperty = DependencyProperty.Register(
        nameof(HelpButtonText), typeof(string), typeof(DialogLayout), new PropertyMetadata(null, OnPresentationChanged));

    /// <summary>Identifies the <see cref="IsBodyScrollEnabled"/> dependency property.</summary>
    public static readonly DependencyProperty IsBodyScrollEnabledProperty = DependencyProperty.Register(
        nameof(IsBodyScrollEnabled), typeof(bool), typeof(DialogLayout), new PropertyMetadata(true, OnPresentationChanged));

    /// <summary>Identifies the <see cref="IsHorizontalScrollEnabled"/> dependency property.</summary>
    public static readonly DependencyProperty IsHorizontalScrollEnabledProperty = DependencyProperty.Register(
        nameof(IsHorizontalScrollEnabled), typeof(bool), typeof(DialogLayout), new PropertyMetadata(false, OnPresentationChanged));

    /// <summary>Identifies the <see cref="InitialFocusElement"/> dependency property.</summary>
    public static readonly DependencyProperty InitialFocusElementProperty = DependencyProperty.Register(
        nameof(InitialFocusElement), typeof(Control), typeof(DialogLayout), new PropertyMetadata(null));

    /// <summary>Identifies the <see cref="SelectAllOnOpen"/> dependency property.</summary>
    public static readonly DependencyProperty SelectAllOnOpenProperty = DependencyProperty.Register(
        nameof(SelectAllOnOpen), typeof(bool), typeof(DialogLayout), new PropertyMetadata(false));

    /// <summary>Identifies the <see cref="ErrorMessage"/> dependency property.</summary>
    public static readonly DependencyProperty ErrorMessageProperty = DependencyProperty.Register(
        nameof(ErrorMessage), typeof(string), typeof(DialogLayout), new PropertyMetadata(null, OnErrorChanged));

    /// <summary>Identifies the <see cref="ErrorForeground"/> dependency property.</summary>
    public static readonly DependencyProperty ErrorForegroundProperty = DependencyProperty.Register(
        nameof(ErrorForeground), typeof(Brush), typeof(DialogLayout), new PropertyMetadata(null));

    /// <summary>Identifies the <see cref="AutoSizeWindowHeight"/> dependency property.</summary>
    public static readonly DependencyProperty AutoSizeWindowHeightProperty = DependencyProperty.Register(
        nameof(AutoSizeWindowHeight), typeof(bool), typeof(DialogLayout), new PropertyMetadata(false, OnPresentationChanged));

    /// <summary>Identifies the <see cref="AutoSizeWindowWidth"/> dependency property.</summary>
    public static readonly DependencyProperty AutoSizeWindowWidthProperty = DependencyProperty.Register(
        nameof(AutoSizeWindowWidth), typeof(bool), typeof(DialogLayout), new PropertyMetadata(false));

    /// <summary>Identifies the <see cref="PreferredWidth"/> dependency property.</summary>
    public static readonly DependencyProperty PreferredWidthProperty = DependencyProperty.Register(
        nameof(PreferredWidth), typeof(double), typeof(DialogLayout), new PropertyMetadata(double.NaN));

    /// <summary>Identifies the <see cref="WindowTitle"/> dependency property.</summary>
    public static readonly DependencyProperty WindowTitleProperty = DependencyProperty.Register(
        nameof(WindowTitle), typeof(string), typeof(DialogLayout), new PropertyMetadata(null, OnPresentationChanged));

    /// <summary>Identifies the <see cref="WindowIconSource"/> dependency property.</summary>
    public static readonly DependencyProperty WindowIconSourceProperty = DependencyProperty.Register(
        nameof(WindowIconSource), typeof(IconSource), typeof(DialogLayout), new PropertyMetadata(null, OnPresentationChanged));

    /// <summary>Identifies the <see cref="ShowSmokeOverlay"/> dependency property.</summary>
    public static readonly DependencyProperty ShowSmokeOverlayProperty = DependencyProperty.Register(
        nameof(ShowSmokeOverlay), typeof(bool), typeof(DialogLayout), new PropertyMetadata(false, OnPresentationChanged));

    /// <summary>Identifies the <see cref="SmokeOverlayBrush"/> dependency property.</summary>
    public static readonly DependencyProperty SmokeOverlayBrushProperty = DependencyProperty.Register(
        nameof(SmokeOverlayBrush), typeof(Brush), typeof(DialogLayout), new PropertyMetadata(null, OnPresentationChanged));

    /// <summary>Identifies the <see cref="HeaderBackground"/> dependency property.</summary>
    public static readonly DependencyProperty HeaderBackgroundProperty = DependencyProperty.Register(
        nameof(HeaderBackground), typeof(Brush), typeof(DialogLayout), new PropertyMetadata(null, OnPresentationChanged));

    /// <summary>Identifies the <see cref="FooterBackground"/> dependency property.</summary>
    public static readonly DependencyProperty FooterBackgroundProperty = DependencyProperty.Register(
        nameof(FooterBackground), typeof(Brush), typeof(DialogLayout), new PropertyMetadata(null));

    /// <summary>Identifies the <see cref="SeparatorBrush"/> dependency property.</summary>
    public static readonly DependencyProperty SeparatorBrushProperty = DependencyProperty.Register(
        nameof(SeparatorBrush), typeof(Brush), typeof(DialogLayout), new PropertyMetadata(null));

    /// <summary>Identifies the <see cref="BodyPadding"/> dependency property.</summary>
    public static readonly DependencyProperty BodyPaddingProperty = DependencyProperty.Register(
        nameof(BodyPadding), typeof(Thickness), typeof(DialogLayout), new PropertyMetadata(new Thickness(24, 4, 24, 20)));

    /// <summary>Identifies the <see cref="StretchButtons"/> dependency property.</summary>
    public static readonly DependencyProperty StretchButtonsProperty = DependencyProperty.Register(
        nameof(StretchButtons), typeof(bool), typeof(DialogLayout), new PropertyMetadata(true, OnButtonLayoutChanged));

    /// <summary>Identifies the <see cref="FooterPadding"/> dependency property.</summary>
    public static readonly DependencyProperty FooterPaddingProperty = DependencyProperty.Register(
        nameof(FooterPadding), typeof(Thickness), typeof(DialogLayout), new PropertyMetadata(new Thickness(24)));

    /// <summary>Identifies the <see cref="DefaultButtonStyle"/> dependency property.</summary>
    public static readonly DependencyProperty DefaultButtonStyleProperty = DependencyProperty.Register(
        nameof(DefaultButtonStyle), typeof(Style), typeof(DialogLayout), new PropertyMetadata(null, OnPresentationChanged));

    private TextBlock? _heading;
    private TextBlock? _subtitle;
    private Border? _severityIconHost;
    private DialogSeverityIcon? _severityIcon;
    private ButtonBase? _headerHelp;
    private FrameworkElement? _header;
    private ScrollViewer? _layoutViewport;
    private FrameworkElement? _bodyContent;
    private ScrollViewer? _body;
    private TextBlock? _message;
    private TextBlock? _errorText;
    private ContentPresenter? _content;
    private Grid? _layoutRoot;
    private FrameworkElement? _footer;
    private Grid? _actionsLayout;
    private Grid? _actions;
    private Button? _primary;
    private Button? _secondary;
    private Button? _close;
    private ButtonBase? _dismiss;
    private Button? _styledDefaultButton;
    private Style? _originalButtonStyle;
    private bool _windowed;
    private bool _headerHelpInCaption;
    private bool _validating;
    private bool _closing;
    private object? _presentation;
    private Action? _retryPrimary;

    /// <summary>Gets or sets the dialog heading.</summary>
    public string? Title
    {
        get => (string?)this.GetValue(TitleProperty);
        set => this.SetValue(TitleProperty, value);
    }

    /// <summary>Gets or sets the optional subject combined with the heading.</summary>
    /// <remarks>TitleWithSubjectFormat receives the title as {0} and the subject as {1}.</remarks>
    public string? Subject
    {
        get => (string?)this.GetValue(SubjectProperty);
        set => this.SetValue(SubjectProperty, value);
    }

    /// <summary>Gets or sets the supporting text below the heading.</summary>
    public string? Subtitle
    {
        get => (string?)this.GetValue(SubtitleProperty);
        set => this.SetValue(SubtitleProperty, value);
    }

    /// <summary>Gets or sets the primary action label.</summary>
    public string? PrimaryButtonText
    {
        get => (string?)this.GetValue(PrimaryButtonTextProperty);
        set => this.SetValue(PrimaryButtonTextProperty, value);
    }

    /// <summary>Gets or sets the secondary action label.</summary>
    public string? SecondaryButtonText
    {
        get => (string?)this.GetValue(SecondaryButtonTextProperty);
        set => this.SetValue(SecondaryButtonTextProperty, value);
    }

    /// <summary>Gets or sets the close action label. Null uses localized Cancel and an empty string hides the action.</summary>
    public string? CloseButtonText
    {
        get
        {
            var text = (string?)this.GetValue(CloseButtonTextProperty);

            // WinUI can expose an empty style setter as the null metadata default.
            if (text is null
                && this.ReadLocalValue(CloseButtonTextProperty) == DependencyProperty.UnsetValue
                && DialogStyles.FindSetter(this, CloseButtonTextProperty) is { Value: null or "" })
            {
                return string.Empty;
            }

            return text;
        }
        set => this.SetValue(CloseButtonTextProperty, value);
    }

    /// <summary>Gets or sets the heading dismiss button's accessible name and tooltip.</summary>
    public string? DismissButtonText
    {
        get => (string?)this.GetValue(DismissButtonTextProperty);
        set => this.SetValue(DismissButtonTextProperty, value);
    }

    /// <summary>Gets or sets the action invoked by Enter from a non-interactive field.</summary>
    public ContentDialogButton DefaultButton
    {
        [DynamicWindowsRuntimeCast(typeof(ContentDialogButton))]
        get => (ContentDialogButton)this.GetValue(DefaultButtonProperty);
        set => this.SetValue(DefaultButtonProperty, value);
    }

    /// <summary>Gets or sets whether the primary action is enabled.</summary>
    public bool IsPrimaryButtonEnabled
    {
        get => (bool)this.GetValue(IsPrimaryButtonEnabledProperty);
        set => this.SetValue(IsPrimaryButtonEnabledProperty, value);
    }

    /// <summary>Gets or sets whether the secondary action is enabled.</summary>
    public bool IsSecondaryButtonEnabled
    {
        get => (bool)this.GetValue(IsSecondaryButtonEnabledProperty);
        set => this.SetValue(IsSecondaryButtonEnabledProperty, value);
    }

    /// <summary>Gets or sets whether Escape and window chrome can dismiss the dialog.</summary>
    public bool CanDismiss
    {
        get => (bool)this.GetValue(CanDismissProperty);
        set => this.SetValue(CanDismissProperty, value);
    }

    /// <summary>Gets or sets whether the in-app heading includes a dismiss button.</summary>
    public bool ShowDismissButton
    {
        get => (bool)this.GetValue(ShowDismissButtonProperty);
        set => this.SetValue(ShowDismissButtonProperty, value);
    }

    /// <summary>Gets or sets the meaning conveyed by the dialog heading.</summary>
    /// <remarks>SeverityTitleFormat receives the severity label as {0} and the formatted heading as {1}.</remarks>
    public DialogSeverity Severity
    {
        get => (DialogSeverity)this.GetValue(SeverityProperty);
        set => this.SetValue(SeverityProperty, value);
    }

    /// <summary>Gets or sets an icon to show in the heading, overriding the severity icon.</summary>
    public IconSource? HeaderIconSource
    {
        [DynamicWindowsRuntimeCast(typeof(IconSource))]
        get => (IconSource?)this.GetValue(HeaderIconSourceProperty);
        set => this.SetValue(HeaderIconSourceProperty, value);
    }

    /// <summary>Gets or sets the brush used by the heading icon.</summary>
    public Brush? SeverityForeground
    {
        [DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(SeverityForegroundProperty);
        set => this.SetValue(SeverityForegroundProperty, value);
    }

    /// <summary>Gets or sets a localized accessible description for custom severity.</summary>
    public string? SeverityLabel
    {
        get => (string?)this.GetValue(SeverityLabelProperty);
        set => this.SetValue(SeverityLabelProperty, value);
    }

    /// <summary>Gets or sets the command for the header's question-mark button. Null hides the button.</summary>
    public ICommand? HelpButtonCommand
    {
        get => (ICommand?)this.GetValue(HelpButtonCommandProperty);
        set => this.SetValue(HelpButtonCommandProperty, value);
    }

    /// <summary>Gets or sets the parameter passed to <see cref="HelpButtonCommand"/>.</summary>
    public object? HelpButtonCommandParameter
    {
        get => this.GetValue(HelpButtonCommandParameterProperty);
        set => this.SetValue(HelpButtonCommandParameterProperty, value);
    }

    /// <summary>Gets or sets the Help button's tooltip and accessible name. Null uses the localized default.</summary>
    public string? HelpButtonText
    {
        get => (string?)this.GetValue(HelpButtonTextProperty);
        set => this.SetValue(HelpButtonTextProperty, value);
    }

    /// <summary>Gets or sets whether the body scrolls vertically. Disable this for content that manages its own scrolling.</summary>
    public bool IsBodyScrollEnabled
    {
        get => (bool)this.GetValue(IsBodyScrollEnabledProperty);
        set => this.SetValue(IsBodyScrollEnabledProperty, value);
    }

    /// <summary>Gets or sets whether the layout scrolls horizontally.</summary>
    public bool IsHorizontalScrollEnabled
    {
        get => (bool)this.GetValue(IsHorizontalScrollEnabledProperty);
        set => this.SetValue(IsHorizontalScrollEnabledProperty, value);
    }

    /// <summary>Gets or sets the control to focus when the dialog opens.</summary>
    /// <remarks>By default, focus goes to the first focusable content, the default button, or the first available action, in that order.</remarks>
    public Control? InitialFocusElement
    {
        [DynamicWindowsRuntimeCast(typeof(Control))]
        get => (Control?)this.GetValue(InitialFocusElementProperty);
        set => this.SetValue(InitialFocusElementProperty, value);
    }

    /// <summary>Gets or sets whether to select all text in the initial TextBox or PasswordBox on open.</summary>
    public bool SelectAllOnOpen
    {
        get => (bool)this.GetValue(SelectAllOnOpenProperty);
        set => this.SetValue(SelectAllOnOpenProperty, value);
    }

    /// <summary>Gets or sets the inline validation message. An empty or null message hides it.</summary>
    public string? ErrorMessage
    {
        get => (string?)this.GetValue(ErrorMessageProperty);
        set => this.SetValue(ErrorMessageProperty, value);
    }

    /// <summary>Gets or sets the brush used for inline validation text.</summary>
    public Brush? ErrorForeground
    {
        [DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(ErrorForegroundProperty);
        set => this.SetValue(ErrorForegroundProperty, value);
    }

    /// <summary>Gets or sets whether an owned window fits its height to the dialog content. Defaults to false.</summary>
    /// <remarks>The requested height is the maximum. Manually changing the height stops automatic sizing for this opening.</remarks>
    public bool AutoSizeWindowHeight
    {
        get => (bool)this.GetValue(AutoSizeWindowHeightProperty);
        set => this.SetValue(AutoSizeWindowHeightProperty, value);
    }

    /// <summary>Gets or sets whether to fit an owned window to its content width when it opens.</summary>
    /// <remarks>The requested width is the maximum. A positive <see cref="PreferredWidth"/> takes precedence.</remarks>
    public bool AutoSizeWindowWidth
    {
        get => (bool)this.GetValue(AutoSizeWindowWidthProperty);
        set => this.SetValue(AutoSizeWindowWidthProperty, value);
    }

    /// <summary>Gets or sets the preferred layout width in DIPs for both presentations.</summary>
    /// <remarks>Set before showing the dialog. The presenter limits the width to the available space and requested maximum. Defaults to NaN.</remarks>
    public double PreferredWidth
    {
        get => (double)this.GetValue(PreferredWidthProperty);
        set => this.SetValue(PreferredWidthProperty, value);
    }

    /// <summary>Gets or sets the native window caption. Null uses the formatted heading.</summary>
    public string? WindowTitle
    {
        get => (string?)this.GetValue(WindowTitleProperty);
        set => this.SetValue(WindowTitleProperty, value);
    }

    /// <summary>Gets or sets the icon for the window's custom title bar.</summary>
    public IconSource? WindowIconSource
    {
        [DynamicWindowsRuntimeCast(typeof(IconSource))]
        get => (IconSource?)this.GetValue(WindowIconSourceProperty);
        set => this.SetValue(WindowIconSourceProperty, value);
    }

    /// <summary>Gets or sets whether to dim the owner's XAML content behind a modal window. Defaults to false.</summary>
    public bool ShowSmokeOverlay
    {
        get => (bool)this.GetValue(ShowSmokeOverlayProperty);
        set => this.SetValue(ShowSmokeOverlayProperty, value);
    }

    /// <summary>Gets or sets the brush used to dim the owner when <see cref="ShowSmokeOverlay"/> is enabled.</summary>
    public Brush? SmokeOverlayBrush
    {
        [DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(SmokeOverlayBrushProperty);
        set => this.SetValue(SmokeOverlayBrushProperty, value);
    }

    /// <summary>Gets or sets the heading and caption brush. Null lets the content background show through.</summary>
    public Brush? HeaderBackground
    {
        [DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(HeaderBackgroundProperty);
        set => this.SetValue(HeaderBackgroundProperty, value);
    }

    /// <summary>Gets or sets the command area background brush.</summary>
    public Brush? FooterBackground
    {
        [DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(FooterBackgroundProperty);
        set => this.SetValue(FooterBackgroundProperty, value);
    }

    /// <summary>Gets or sets the brush for the heading and command separators.</summary>
    public Brush? SeparatorBrush
    {
        [DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(SeparatorBrushProperty);
        set => this.SetValue(SeparatorBrushProperty, value);
    }

    /// <summary>Gets or sets the space around the body.</summary>
    public Thickness BodyPadding
    {
        get => (Thickness)this.GetValue(BodyPaddingProperty);
        set => this.SetValue(BodyPaddingProperty, value);
    }

    /// <summary>Gets or sets whether footer buttons use equal-width columns. Defaults to true.</summary>
    /// <remarks>A single button occupies the trailing half. Narrow layouts stack the buttons.</remarks>
    public bool StretchButtons
    {
        get => (bool)this.GetValue(StretchButtonsProperty);
        set => this.SetValue(StretchButtonsProperty, value);
    }

    /// <summary>Gets or sets the space around the button row. Defaults to 24 DIPs on all sides.</summary>
    public Thickness FooterPadding
    {
        get => (Thickness)this.GetValue(FooterPaddingProperty);
        set => this.SetValue(FooterPaddingProperty, value);
    }

    /// <summary>Gets or sets the style applied to the default action.</summary>
    public Style? DefaultButtonStyle
    {
        [DynamicWindowsRuntimeCast(typeof(Style))]
        get => (Style?)this.GetValue(DefaultButtonStyleProperty);
        set => this.SetValue(DefaultButtonStyleProperty, value);
    }

    /// <summary>Gets or sets an optional validator that returns false to keep the dialog open.</summary>
    /// <remarks>
    /// The callback runs on the UI thread. Call <see cref="ShowError"/> and return false for a recoverable failure.
    /// An unhandled exception closes the dialog and faults the presentation task. Closing cancels the token.
    /// </remarks>
    public Func<CancellationToken, Task<bool>>? ValidatePrimaryAsync { get; set; }

    internal string FormattedTitle => string.IsNullOrEmpty(this.Subject) ? this.Title ?? string.Empty :
        string.IsNullOrEmpty(this.Title) ? this.Subject :
        WinUIResourceStrings.FormatDefault("TitleWithSubjectFormat", this.Title, this.Subject);

    internal string AccessibleTitle => this.GetAccessibleTitle(this.FormattedTitle);

    private CancellationTokenSource? ValidationCancellation { get; set; }

    private bool CanAcceptPrimary => this.IsPrimaryButtonEnabled && !this._validating && !this._closing;

    /// <summary>Initializes a dialog layout.</summary>
    public DialogLayout()
    {
        this.DefaultStyleKey = typeof(DialogLayout);
        this.Loaded += (_, _) => this.RefreshPresentation();
        this.RegisterPropertyChangedCallback(StyleProperty, (_, _) => this.RefreshPresentation());
        this.RegisterPropertyChangedCallback(ContentTemplateProperty, (_, _) => this.UpdateBody());
        this.RegisterPropertyChangedCallback(ContentTemplateSelectorProperty, (_, _) => this.UpdateBody());
        WinUIResourceStrings.ObserveChanges(this, this.RefreshPresentation);
    }

    /// <summary>Shows an inline validation message. Pass an empty or null message to clear it.</summary>
    public void ShowError(string? message)
    {
        this.ErrorMessage = message;
    }

    /// <inheritdoc/>
    [DynamicWindowsRuntimeCast(typeof(TextBlock))]
    [DynamicWindowsRuntimeCast(typeof(Border))]
    [DynamicWindowsRuntimeCast(typeof(ScrollViewer))]
    [DynamicWindowsRuntimeCast(typeof(ContentPresenter))]
    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [DynamicWindowsRuntimeCast(typeof(Grid))]
    [DynamicWindowsRuntimeCast(typeof(Button))]
    [DynamicWindowsRuntimeCast(typeof(ButtonBase))]
    protected override void OnApplyTemplate()
    {
        if (this._actionsLayout is not null)
        {
            this._actionsLayout.SizeChanged -= this.OnActionsLayoutSizeChanged;
        }

        if (this._content is not null)
        {
            this._content.BringIntoViewRequested -= DialogBody.IncludeFocusVisual;
        }

        DialogHeader.ClearHelp(this._headerHelp);
        this.RestoreDefaultButtonStyle();
        this.UnhookButtons();
        base.OnApplyTemplate();
        this._heading = this.GetTemplateChild("PART_Heading") as TextBlock;
        this._subtitle = this.GetTemplateChild("PART_Subtitle") as TextBlock;
        this._severityIconHost = this.GetTemplateChild("PART_SeverityIconHost") as Border;
        this._severityIcon = null;
        this._headerHelp = this.GetTemplateChild("PART_HeaderHelpButton") as ButtonBase;
        this._header = this.GetTemplateChild("PART_Header") as FrameworkElement;
        this._layoutViewport = this.GetTemplateChild("PART_LayoutViewport") as ScrollViewer;
        this._bodyContent = this.GetTemplateChild("PART_BodyContent") as FrameworkElement;
        this._body = this.GetTemplateChild("PART_Body") as ScrollViewer;
        this._message = this.GetTemplateChild("PART_Message") as TextBlock;
        this._errorText = this.GetTemplateChild("PART_ErrorText") as TextBlock;
        DialogBody.UpdateError(this._errorText, this.ErrorMessage);
        this._content = this.GetTemplateChild("PART_Content") as ContentPresenter;
        if (this._content is not null)
        {
            this._content.BringIntoViewRequested += DialogBody.IncludeFocusVisual;
        }

        this._footer = this.GetTemplateChild("PART_Footer") as FrameworkElement;
        this._layoutRoot = this.GetTemplateChild("PART_LayoutRoot") as Grid;
        this._actionsLayout = this.GetTemplateChild("PART_ActionsLayout") as Grid;
        this._actions = this.GetTemplateChild("PART_Actions") as Grid;
        if (this._actionsLayout is not null)
        {
            this._actionsLayout.SizeChanged += this.OnActionsLayoutSizeChanged;
        }

        this._primary = this.GetTemplateChild("PART_PrimaryButton") as Button;
        this._secondary = this.GetTemplateChild("PART_SecondaryButton") as Button;
        this._close = this.GetTemplateChild("PART_CloseButton") as Button;
        this._dismiss = this.GetTemplateChild("PART_DismissButton") as ButtonBase;
        if (this._primary is not null)
        {
            this._primary.Click += this.OnPrimaryClick;
        }

        if (this._secondary is not null)
        {
            this._secondary.Click += this.OnSecondaryClick;
        }

        if (this._close is not null)
        {
            this._close.Click += this.OnCloseClick;
        }

        if (this._dismiss is not null)
        {
            this._dismiss.Click += this.OnCloseClick;
        }

        this.RefreshPresentation();
    }

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        var arranged = base.ArrangeOverride(finalSize);
        this._severityIcon?.Align(this._heading, this._subtitle, this._message);
        this.UpdateVerticalScrolling();
        return arranged;
    }

    /// <inheritdoc/>
    protected override void OnContentChanged(object oldContent, object newContent)
    {
        base.OnContentChanged(oldContent, newContent);
        this.UpdateBody();
    }

    internal void BeginPresentation(bool windowed, bool headerHelpInCaption)
    {
        if (this._presentation is not null)
        {
            throw new InvalidOperationException("The dialog layout is already being presented.");
        }

        this._presentation = new object();
        this._windowed = windowed;
        this._headerHelpInCaption = headerHelpInCaption;
        this.RefreshPresentation();
    }

    internal void EndPresentation()
    {
        this._presentation = null;
        this._windowed = false;
        this._headerHelpInCaption = false;
        this._validating = false;
        this._closing = false;
        this._retryPrimary = null;
        this.CancelPendingValidation();
        this.RefreshPresentation();
    }

    internal void CancelPendingValidation()
    {
        var cancellation = this.ValidationCancellation;
        this.ValidationCancellation = null;
        try
        {
            cancellation?.Cancel();
        }
        catch (AggregateException error)
        {
            Trace.TraceError("Dialog validation cancellation failed: {0}", error);
        }
    }

    internal void SetClosing(bool closing, Action? retryPrimary = null)
    {
        this._closing = closing;
        this._retryPrimary = retryPrimary;
        if (this._primary is not null)
        {
            this._primary.IsEnabled = this.CanAcceptPrimary;
        }
    }

    [DynamicWindowsRuntimeCast(typeof(UIElement))]
    internal void NotifyOpened()
    {
        // Follow ContentDialog's focus order after any explicit override.
        var focused = DialogBody.TryFocus(this.InitialFocusElement, this.SelectAllOnOpen)
                      || DialogBody.TryFocusFirst(this._bodyContent ?? this._content, this.SelectAllOnOpen)
                      || DialogBody.TryFocus(this.GetDefaultButton())
                      || DialogBody.TryFocusFirst(this._actions ?? this._footer);
        if (this._layoutViewport is { ScrollableHeight: > 0 } viewport)
        {
            if (!focused)
            {
                viewport.Focus(FocusState.Programmatic);
                viewport.ChangeView(null, 0, null, true);
            }
            else if (FocusManager.GetFocusedElement(this.XamlRoot) is UIElement target)
            {
                target.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false });
            }
        }

        this.Opened?.Invoke(this, EventArgs.Empty);
    }

    private static void OnPresentationChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((DialogLayout)sender).RefreshPresentation();
    }

    private static void OnErrorChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        DialogBody.UpdateError(((DialogLayout)sender)._errorText, (string?)args.NewValue);
    }

    private void RefreshPresentation()
    {
        var heading = this.FormattedTitle;
        var severityName = DialogHeader.GetSeverityName(this.Severity, this.SeverityLabel);
        var accessibleTitle = DialogHeader.FormatAccessibleName(heading, severityName);
        WinUIResourceStrings.SetDefaultAutomationName(this, accessibleTitle);
        if (this._heading is { } headingBlock)
        {
            this.SetHeading(headingBlock, heading);
            WinUIResourceStrings.SetDefaultAutomationName(headingBlock, severityName is not null ? accessibleTitle : null);
        }

        SetText(this._subtitle, this.Subtitle);
        if (this._severityIconHost is { } iconHost)
        {
            var showIcon = DialogSeverityIcon.HasIcon(this.Severity, this.HeaderIconSource);
            if (showIcon && this._severityIcon is null)
            {
                this._severityIcon = new DialogSeverityIcon();
                iconHost.Child = this._severityIcon.View;
            }

            this._severityIcon?.Update(this.Severity, this.HeaderIconSource, this.SeverityForeground);
            SetVisibility(iconHost, showIcon);
            if (this._message is { } message)
            {
                message.Margin = showIcon ? DialogSeverityIcon.MessageIndent : default;
            }
        }

        if (this._headerHelp is { } headerHelp)
        {
            DialogHeader.UpdateHelp(
                headerHelp, this._headerHelpInCaption ? null : this.HelpButtonCommand, this.HelpButtonCommandParameter,
                this.HelpButtonText);
        }

        if (this._layoutRoot is { } layoutRoot)
        {
            layoutRoot.TabFocusNavigation = this._headerHelpInCaption && this.HelpButtonCommand is not null
                ? KeyboardNavigationMode.Local
                : KeyboardNavigationMode.Cycle;
        }

        SetButton(this._primary, this.PrimaryButtonText, this.CanAcceptPrimary);
        SetButton(this._secondary, this.SecondaryButtonText, this.IsSecondaryButtonEnabled);
        var closeText = this.CloseButtonText ?? WinUIResourceStrings.Get("Cancel");
        SetButton(this._close, closeText, true);

        SetVisibility(this._dismiss, !this._windowed && this.CanDismiss && this.ShowDismissButton);
        if (this._dismiss is { } dismiss)
        {
            var label = WinUIResourceStrings.GetOverride(this.DismissButtonText, "CloseDialog");
            WinUIResourceStrings.SetDefaultAutomationName(dismiss, label);
            ToolTipService.SetToolTip(dismiss, label);
        }

        SetVisibility(
            this._footer,
            !string.IsNullOrEmpty(this.PrimaryButtonText)
            || !string.IsNullOrEmpty(this.SecondaryButtonText)
            || !string.IsNullOrEmpty(closeText));
        this.UpdateBody();
        this.UpdateDefaultButtonStyle();
        this.UpdateActionsLayout();
        this.PresentationChanged?.Invoke();
    }

    private static void OnButtonLayoutChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((DialogLayout)sender).UpdateActionsLayout();
    }

    private void OnActionsLayoutSizeChanged(object sender, SizeChangedEventArgs args)
    {
        this.UpdateActionsLayout();
    }

    private void UpdateActionsLayout()
    {
        if (this._actions is not { } actions || this._actionsLayout is not { } layout)
        {
            return;
        }

        const double minimumButtonWidth = 88;
        var count = (this._primary?.Visibility == Visibility.Visible ? 1 : 0)
                    + (this._secondary?.Visibility == Visibility.Visible ? 1 : 0)
                    + (this._close?.Visibility == Visibility.Visible ? 1 : 0);
        SetVisibility(actions, count > 0);
        if (count == 0)
        {
            return;
        }

        var stretch = this.StretchButtons;
        // WinUI keeps the leading column empty for a single action.
        var columns = stretch ? Math.Max(2, count) : count;
        var available = layout.ActualWidth - actions.ColumnSpacing * (columns - 1);
        var stack = layout.ActualWidth > 0 && available < minimumButtonWidth * columns;
        actions.HorizontalAlignment = stack || stretch ? HorizontalAlignment.Stretch : HorizontalAlignment.Right;
        SetActionGrid(actions, stack ? 1 : columns, stack ? count : 1, stack || stretch);

        var index = stack ? 0 : columns - count;
        Arrange(this._primary);
        Arrange(this._secondary);
        Arrange(this._close);

        void Arrange(Button? button)
        {
            if (button is not { Visibility: Visibility.Visible })
            {
                return;
            }

            Grid.SetRow(button, stack ? index : 0);
            Grid.SetColumn(button, stack ? 0 : index);
            button.MinWidth = stack ? Math.Min(minimumButtonWidth, layout.ActualWidth) : minimumButtonWidth;
            button.MaxWidth = stack || stretch ? double.PositiveInfinity : layout.ActualWidth > 0 ? Math.Min(160, available / count) : 160;
            index++;
        }
    }

    private static void SetActionGrid(Grid actions, int columns, int rows, bool stretch)
    {
        var width = stretch ? new GridLength(1, GridUnitType.Star) : GridLength.Auto;
        if (actions.ColumnDefinitions.Count != columns || actions.ColumnDefinitions[0].Width != width)
        {
            actions.ColumnDefinitions.Clear();
            for (var i = 0; i < columns; i++)
            {
                actions.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
            }
        }

        if (actions.RowDefinitions.Count != rows)
        {
            actions.RowDefinitions.Clear();
            for (var i = 0; i < rows; i++)
            {
                actions.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }
        }
    }

    private string GetAccessibleTitle(string heading)
    {
        return DialogHeader.FormatAccessibleName(heading, DialogHeader.GetSeverityName(this.Severity, this.SeverityLabel)) ?? string.Empty;
    }

    private void UpdateVerticalScrolling()
    {
        if (this._body is not { } body)
        {
            return;
        }

        var scrollLayout = false;
        if (this._layoutViewport is { ActualHeight: > 0 } viewport && this._header is { } header && this._footer is { } footer)
        {
            // Unpin the heading and actions if they leave less than one field visible.
            var minimumBodyHeight = this.BodyPadding.Top + 40 + this.BodyPadding.Bottom;
            var available = viewport.ActualHeight
                            - header.DesiredSize.Height
                            - footer.DesiredSize.Height
                            - (this._errorText?.DesiredSize.Height ?? 0);
            scrollLayout = available < minimumBodyHeight;
            var visibility = scrollLayout ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
            if (viewport.VerticalScrollBarVisibility != visibility)
            {
                viewport.VerticalScrollBarVisibility = visibility;
                viewport.IsTabStop = scrollLayout;
            }

            // A virtualizing list needs a finite viewport even when the entire layout scrolls.
            var limit = scrollLayout && !this.IsBodyScrollEnabled ? viewport.ActualHeight : double.PositiveInfinity;
            if (this._bodyContent is { } content && content.MaxHeight != limit)
            {
                content.MaxHeight = limit;
            }
        }

        var scrollBody = this.IsBodyScrollEnabled && !scrollLayout;
        var mode = scrollBody ? ScrollMode.Auto : ScrollMode.Disabled;
        var bar = scrollBody ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
        if (body.VerticalScrollMode != mode || body.VerticalScrollBarVisibility != bar)
        {
            body.VerticalScrollMode = mode;
            body.VerticalScrollBarVisibility = bar;
        }
    }

    private void UpdateBody()
    {
        this.UpdateVerticalScrolling();
        if (this._body is { } body)
        {
            body.HorizontalScrollMode = this.IsHorizontalScrollEnabled ? ScrollMode.Enabled : ScrollMode.Disabled;
            body.HorizontalScrollBarVisibility = this.IsHorizontalScrollEnabled ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
        }

        var message = this.ContentTemplate is null && this.ContentTemplateSelector is null && this._message is not null
            ? this.Content as string
            : null;
        if (this._message is { } messageBlock)
        {
            messageBlock.Text = message ?? string.Empty;
            SetVisibility(messageBlock, !string.IsNullOrEmpty(message));
        }

        var showContent = message is null && this.Content is not null;
        SetVisibility(this._content, showContent);
        if (this._header is not null)
        {
            var hasHeading = this._heading?.Visibility == Visibility.Visible || this._subtitle?.Visibility == Visibility.Visible;
            var state = !showContent ? "CompactHeader" : hasHeading ? "SeparatedHeader" : "UntitledForm";
            if (!VisualStateManager.GoToState(this, state, false) && state == "UntitledForm")
            {
                // Older templates only define CompactHeader and SeparatedHeader.
                VisualStateManager.GoToState(this, "CompactHeader", false);
            }
        }
    }

    private void SetHeading(TextBlock block, string heading)
    {
        SetText(block, heading);
        if (string.IsNullOrEmpty(this.Title) || string.IsNullOrEmpty(this.Subject))
        {
            return;
        }

        // Locate the subject in the translated format even when the title contains the same text.
        var format = WinUIResourceStrings.FormatDefault("TitleWithSubjectFormat", this.Title, "\uFFFC");
        var start = format.IndexOf('\uFFFC');
        var subject = this.Subject;
        if (start < 0 || start > heading.Length - subject.Length || !heading.AsSpan(start).StartsWith(subject, StringComparison.Ordinal))
        {
            return;
        }

        block.Inlines.Clear();
        if (start > 0)
        {
            block.Inlines.Add(new Run { Text = heading[..start] });
        }

        block.Inlines.Add(new Run { Text = subject, FontWeight = Microsoft.UI.Text.FontWeights.Normal });
        var end = start + subject.Length;
        if (end < heading.Length)
        {
            block.Inlines.Add(new Run { Text = heading[end..] });
        }
    }

    private static void SetVisibility(UIElement? element, bool visible)
    {
        if (element is not null)
        {
            element.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private static void SetText(TextBlock? textBlock, string? text)
    {
        if (textBlock is not null)
        {
            textBlock.Text = text ?? string.Empty;
            ToolTipService.SetToolTip(textBlock, text);
            SetVisibility(textBlock, !string.IsNullOrEmpty(text));
        }
    }

    private static void SetButton(Button? button, string? text, bool enabled)
    {
        if (button is not null)
        {
            button.Content = text;
            button.IsEnabled = enabled;
            SetVisibility(button, !string.IsNullOrEmpty(text));
        }
    }

    private Button? GetDefaultButton()
    {
        var button = this.DefaultButton switch
        {
            ContentDialogButton.Primary => this._primary is { Visibility: Visibility.Visible } ? this._primary : this._close,
            ContentDialogButton.Secondary => this._secondary,
            ContentDialogButton.Close => this._close,
            _ => null
        };
        return button is { Visibility: Visibility.Visible } ? button : null;
    }

    private void UpdateDefaultButtonStyle()
    {
        var button = this.GetDefaultButton();
        if (button == this._styledDefaultButton && button?.Style == this.DefaultButtonStyle)
        {
            return;
        }

        this.RestoreDefaultButtonStyle();
        if (button is not null && this.DefaultButtonStyle is { } style)
        {
            this._styledDefaultButton = button;
            this._originalButtonStyle = button.Style;
            button.Style = style;
        }
    }

    private void RestoreDefaultButtonStyle()
    {
        if (this._styledDefaultButton is { } button)
        {
            if (this._originalButtonStyle is { } style)
            {
                button.Style = style;
            }
            else
            {
                button.ClearValue(StyleProperty);
            }

            this._styledDefaultButton = null;
            this._originalButtonStyle = null;
        }
    }

    private void UnhookButtons()
    {
        if (this._primary is not null)
        {
            this._primary.Click -= this.OnPrimaryClick;
        }

        if (this._secondary is not null)
        {
            this._secondary.Click -= this.OnSecondaryClick;
        }

        if (this._close is not null)
        {
            this._close.Click -= this.OnCloseClick;
        }

        if (this._dismiss is not null)
        {
            this._dismiss.Click -= this.OnCloseClick;
        }
    }

    private async void OnPrimaryClick(object sender, RoutedEventArgs args)
    {
        await this.AcceptPrimaryAsync();
    }

    private async Task AcceptPrimaryAsync()
    {
        if (this._presentation is not { } presentation || !this.CanAcceptPrimary)
        {
            return;
        }

        if (this._retryPrimary is { } retry)
        {
            retry();
            return;
        }

        try
        {
            if (await this.ValidatePrimaryActionAsync() && this._presentation == presentation)
            {
                this.Completed?.Invoke(ContentDialogResult.Primary);
            }
        }
        catch (Exception error)
        {
            if (this._presentation == presentation)
            {
                this.PresentationFailed?.Invoke(error);
            }
        }
    }

    internal async Task<bool> ValidatePrimaryActionAsync()
    {
        var presentation = this._presentation;
        if (this.ValidatePrimaryAsync is not { } validate)
        {
            this.SetClosing(true);
            return true;
        }

        using var cancellation = new CancellationTokenSource();
        this.ValidationCancellation = cancellation;
        this._validating = true;
        this.RefreshPresentation();
        try
        {
            if (await validate(cancellation.Token) && !cancellation.IsCancellationRequested && this._presentation == presentation)
            {
                this._closing = true;
                return true;
            }

            return false;
        }
        catch (Exception) when (cancellation.IsCancellationRequested || this._presentation != presentation)
        {
            return false;
        }
        finally
        {
            if (this._presentation == presentation)
            {
                this.ValidationCancellation = null;
                this._validating = false;
                this.RefreshPresentation();
            }
        }
    }

    private void OnSecondaryClick(object sender, RoutedEventArgs args)
    {
        this.Completed?.Invoke(ContentDialogResult.Secondary);
    }

    private void OnCloseClick(object sender, RoutedEventArgs args)
    {
        this.Completed?.Invoke(ContentDialogResult.None);
    }

    /// <inheritdoc/>
    [DynamicWindowsRuntimeCast(typeof(ButtonBase))]
    [DynamicWindowsRuntimeCast(typeof(TextBox))]
    [DynamicWindowsRuntimeCast(typeof(RichEditBox))]
    protected override async void OnKeyDown(KeyRoutedEventArgs args)
    {
        base.OnKeyDown(args);
        if (args.Handled)
        {
            return;
        }

        if (args.Key == VirtualKey.Escape)
        {
            args.Handled = true;
            if (this.CanDismiss)
            {
                this.OnCloseClick(this, args);
            }
        }
        else if (args.Key == VirtualKey.Enter
                 && this.GetDefaultButton() is { IsEnabled: true } button
                 && FocusManager.GetFocusedElement(this.XamlRoot) is not (ButtonBase or TextBox { AcceptsReturn: true } or RichEditBox))
        {
            args.Handled = true;
            if (button == this._primary)
            {
                await this.AcceptPrimaryAsync();
            }
            else if (button == this._secondary)
            {
                this.OnSecondaryClick(button, args);
            }
            else
            {
                this.OnCloseClick(button, args);
            }
        }
    }
}
