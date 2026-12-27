// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Windows.Input;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using WinRT;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Provides a native content dialog with selectable message text and inline validation feedback.</summary>
/// <remarks>
/// Use as the root of a XAML dialog. Its XAML content sets <see cref="ContentControl.Content"/>.
/// Use <see cref="DialogWidth"/> and <see cref="DialogHeight"/> to size the visible surface
/// for both the inherited <c>ShowAsync()</c> and the owner-based extensions.
/// Sizes are read when opening. Wait for <c>Opened</c> before calling <c>Hide()</c>.
/// </remarks>
[ContentProperty(Name = nameof(Content))]
[TemplatePart(Name = "PART_Header", Type = typeof(Border))]
[TemplatePart(Name = "PART_Heading", Type = typeof(TextBlock))]
[TemplatePart(Name = "PART_Subtitle", Type = typeof(TextBlock))]
[TemplatePart(Name = "PART_CustomTitle", Type = typeof(Grid))]
[TemplatePart(Name = "PART_LayoutViewport", Type = typeof(ScrollViewer))]
[TemplatePart(Name = "PART_BodyContent", Type = typeof(Grid))]
[TemplatePart(Name = "PART_Message", Type = typeof(TextBlock))]
[TemplatePart(Name = "PART_ErrorText", Type = typeof(TextBlock))]
[TemplatePart(Name = "PART_ActionsLayout", Type = typeof(Grid))]
[TemplatePart(Name = "PART_Actions", Type = typeof(Grid))]
[TemplatePart(Name = "PART_SeverityIconHost", Type = typeof(Border))]
[TemplatePart(Name = "PART_HeaderHelpButton", Type = typeof(ButtonBase))]
[TemplatePart(Name = "PART_DismissButton", Type = typeof(ButtonBase))]
public partial class Dialog : ContentDialog
{
    /// <summary>Identifies the <see cref="DialogWidth"/> dependency property.</summary>
    public static readonly DependencyProperty DialogWidthProperty = DependencyProperty.Register(
        nameof(DialogWidth), typeof(double), typeof(Dialog), new PropertyMetadata(double.NaN));

    /// <summary>Identifies the <see cref="DialogHeight"/> dependency property.</summary>
    public static readonly DependencyProperty DialogHeightProperty = DependencyProperty.Register(
        nameof(DialogHeight), typeof(double), typeof(Dialog), new PropertyMetadata(double.NaN));

    /// <summary>Identifies the <see cref="MinDialogWidth"/> dependency property.</summary>
    public static readonly DependencyProperty MinDialogWidthProperty = DependencyProperty.Register(
        nameof(MinDialogWidth), typeof(double), typeof(Dialog), new PropertyMetadata(0d));

    /// <summary>Identifies the <see cref="MinDialogHeight"/> dependency property.</summary>
    public static readonly DependencyProperty MinDialogHeightProperty = DependencyProperty.Register(
        nameof(MinDialogHeight), typeof(double), typeof(Dialog), new PropertyMetadata(0d));

    /// <summary>Identifies the <see cref="MaxDialogWidth"/> dependency property.</summary>
    public static readonly DependencyProperty MaxDialogWidthProperty = DependencyProperty.Register(
        nameof(MaxDialogWidth), typeof(double), typeof(Dialog), new PropertyMetadata(double.PositiveInfinity));

    /// <summary>Identifies the <see cref="MaxDialogHeight"/> dependency property.</summary>
    public static readonly DependencyProperty MaxDialogHeightProperty = DependencyProperty.Register(
        nameof(MaxDialogHeight), typeof(double), typeof(Dialog), new PropertyMetadata(double.PositiveInfinity));

    /// <summary>Identifies the <see cref="Severity"/> dependency property.</summary>
    public static readonly DependencyProperty SeverityProperty = DependencyProperty.Register(
        nameof(Severity), typeof(DialogSeverity), typeof(Dialog), new PropertyMetadata(DialogSeverity.None, OnHeaderChanged));

    /// <summary>Identifies the <see cref="HeaderIconSource"/> dependency property.</summary>
    public static readonly DependencyProperty HeaderIconSourceProperty = DependencyProperty.Register(
        nameof(HeaderIconSource), typeof(IconSource), typeof(Dialog), new PropertyMetadata(null, OnHeaderChanged));

    /// <summary>Identifies the <see cref="SeverityForeground"/> dependency property.</summary>
    public static readonly DependencyProperty SeverityForegroundProperty = DependencyProperty.Register(
        nameof(SeverityForeground), typeof(Brush), typeof(Dialog), new PropertyMetadata(null, OnHeaderChanged));

    /// <summary>Identifies the <see cref="SeverityLabel"/> dependency property.</summary>
    public static readonly DependencyProperty SeverityLabelProperty = DependencyProperty.Register(
        nameof(SeverityLabel), typeof(string), typeof(Dialog), new PropertyMetadata(null, OnHeaderChanged));

    /// <summary>Identifies the <see cref="HelpButtonCommand"/> dependency property.</summary>
    public static readonly DependencyProperty HelpButtonCommandProperty = DependencyProperty.Register(
        nameof(HelpButtonCommand), typeof(ICommand), typeof(Dialog), new PropertyMetadata(null, OnHeaderChanged));

    /// <summary>Identifies the <see cref="HelpButtonCommandParameter"/> dependency property.</summary>
    public static readonly DependencyProperty HelpButtonCommandParameterProperty = DependencyProperty.Register(
        nameof(HelpButtonCommandParameter), typeof(object), typeof(Dialog), new PropertyMetadata(null, OnHeaderChanged));

    /// <summary>Identifies the <see cref="HelpButtonText"/> dependency property.</summary>
    public static readonly DependencyProperty HelpButtonTextProperty = DependencyProperty.Register(
        nameof(HelpButtonText), typeof(string), typeof(Dialog), new PropertyMetadata(null, OnHeaderChanged));

    /// <summary>Identifies the <see cref="ShowDismissButton"/> dependency property.</summary>
    public static readonly DependencyProperty ShowDismissButtonProperty = DependencyProperty.Register(
        nameof(ShowDismissButton), typeof(bool), typeof(Dialog), new PropertyMetadata(false, OnHeaderChanged));

    /// <summary>Identifies the <see cref="Subject"/> dependency property.</summary>
    public static readonly DependencyProperty SubjectProperty = DependencyProperty.Register(
        nameof(Subject), typeof(string), typeof(Dialog), new PropertyMetadata(null, OnHeaderChanged));

    /// <summary>Identifies the <see cref="Subtitle"/> dependency property.</summary>
    public static readonly DependencyProperty SubtitleProperty = DependencyProperty.Register(
        nameof(Subtitle), typeof(string), typeof(Dialog), new PropertyMetadata(null, OnHeaderChanged));

    /// <summary>Identifies the <see cref="WindowTitle"/> dependency property.</summary>
    public static readonly DependencyProperty WindowTitleProperty = DependencyProperty.Register(
        nameof(WindowTitle), typeof(string), typeof(Dialog), new PropertyMetadata(null, OnWindowChanged));

    /// <summary>Identifies the <see cref="WindowIconSource"/> dependency property.</summary>
    public static readonly DependencyProperty WindowIconSourceProperty = DependencyProperty.Register(
        nameof(WindowIconSource), typeof(IconSource), typeof(Dialog), new PropertyMetadata(null, OnWindowChanged));

    /// <summary>Identifies the <see cref="ShowSmokeOverlay"/> dependency property.</summary>
    public static readonly DependencyProperty ShowSmokeOverlayProperty = DependencyProperty.Register(
        nameof(ShowSmokeOverlay), typeof(bool), typeof(Dialog), new PropertyMetadata(true, OnWindowChanged));

    /// <summary>Identifies the <see cref="SmokeOverlayBrush"/> dependency property.</summary>
    public static readonly DependencyProperty SmokeOverlayBrushProperty = DependencyProperty.Register(
        nameof(SmokeOverlayBrush), typeof(Brush), typeof(Dialog), new PropertyMetadata(null, OnWindowChanged));

    /// <summary>Identifies the <see cref="InitialFocusElement"/> dependency property.</summary>
    public static readonly DependencyProperty InitialFocusElementProperty = DependencyProperty.Register(
        nameof(InitialFocusElement), typeof(Control), typeof(Dialog), new PropertyMetadata(null));

    /// <summary>Identifies the <see cref="SelectAllOnOpen"/> dependency property.</summary>
    public static readonly DependencyProperty SelectAllOnOpenProperty = DependencyProperty.Register(
        nameof(SelectAllOnOpen), typeof(bool), typeof(Dialog), new PropertyMetadata(false));

    /// <summary>Identifies the <see cref="ErrorMessage"/> dependency property.</summary>
    public static readonly DependencyProperty ErrorMessageProperty = DependencyProperty.Register(
        nameof(ErrorMessage), typeof(string), typeof(Dialog), new PropertyMetadata(null, OnErrorChanged));

    /// <summary>Identifies the <see cref="ErrorForeground"/> dependency property.</summary>
    public static readonly DependencyProperty ErrorForegroundProperty = DependencyProperty.Register(
        nameof(ErrorForeground), typeof(Brush), typeof(Dialog), new PropertyMetadata(null));

    /// <summary>Identifies the <see cref="StretchButtons"/> dependency property.</summary>
    public static readonly DependencyProperty StretchButtonsProperty = DependencyProperty.Register(
        nameof(StretchButtons), typeof(bool), typeof(Dialog), new PropertyMetadata(true, OnStretchButtonsChanged));

    /// <summary>Identifies the <see cref="FooterPadding"/> dependency property.</summary>
    public static readonly DependencyProperty FooterPaddingProperty = DependencyProperty.Register(
        nameof(FooterPadding), typeof(Thickness), typeof(Dialog), new PropertyMetadata(new Thickness(24), OnFooterPaddingChanged));

    private static readonly Thickness CompactPadding = new(24, 12, 24, 12);

    private ResourceDictionary? _styledResources;
    private DialogSizing? _popupSizing;
    private Task? _popupReady;
    private Action? _cancelInitialFocus;
    private Popup? _popup;
    private Grid? _layoutRoot;
    private Border? _backgroundElement;
    private Binding? _defaultCloseBinding;
    private bool _updatingCloseButton;
    private ContentControl? _nativeTitle;
    private TextBlock? _observedTitle;
    private long _titleTextToken;
    private Border? _severityIconHost;
    private DialogSeverityIcon? _severityIcon;
    private ButtonBase? _headerHelp;
    private ButtonBase? _headerDismiss;
    private Border? _header;
    private TextBlock? _heading;
    private TextBlock? _subtitle;
    private Grid? _customTitle;
    private ScrollViewer? _layoutViewport;
    private Grid? _bodyContent;
    private TextBlock? _message;
    private TextBlock? _errorText;
    private Grid? _actionsLayout;
    private Grid? _actions;
    private ContentPresenter? _content;
    private Grid? _footer;
    private Button? _primary;
    private Button? _secondary;
    private Button? _close;
    private TextBlock? _labelMeasure;
    private bool _scrollSurface;
    private bool _observingTemplateParts;

    internal event Action? WindowChanged;

    internal TitleBar? WindowCaption { get; set; }

    /// <summary>Gets or sets the opening width of the dialog surface in DIPs. NaN uses the content width.</summary>
    public double DialogWidth
    {
        get => (double)this.GetValue(DialogWidthProperty);
        set => this.SetValue(DialogWidthProperty, value);
    }

    /// <summary>Gets or sets the opening height of the dialog surface in DIPs. NaN follows the content height.</summary>
    public double DialogHeight
    {
        get => (double)this.GetValue(DialogHeightProperty);
        set => this.SetValue(DialogHeightProperty, value);
    }

    /// <summary>Gets or sets the minimum opening width of the dialog surface in DIPs, subject to available space.</summary>
    public double MinDialogWidth
    {
        get => (double)this.GetValue(MinDialogWidthProperty);
        set => this.SetValue(MinDialogWidthProperty, value);
    }

    /// <summary>Gets or sets the minimum opening height of the dialog surface in DIPs, subject to available space.</summary>
    public double MinDialogHeight
    {
        get => (double)this.GetValue(MinDialogHeightProperty);
        set => this.SetValue(MinDialogHeightProperty, value);
    }

    /// <summary>Gets or sets the maximum surface width in DIPs, including when resizing a dialog window.</summary>
    public double MaxDialogWidth
    {
        get => (double)this.GetValue(MaxDialogWidthProperty);
        set => this.SetValue(MaxDialogWidthProperty, value);
    }

    /// <summary>Gets or sets the maximum surface height in DIPs, including when resizing a dialog window.</summary>
    public double MaxDialogHeight
    {
        get => (double)this.GetValue(MaxDialogHeightProperty);
        set => this.SetValue(MaxDialogHeightProperty, value);
    }

    /// <summary>Gets or sets the meaning conveyed by the dialog heading.</summary>
    /// <remarks>SeverityTitleFormat receives the severity label as {0} and the heading as {1}.</remarks>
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

    /// <summary>Gets or sets whether to show a dismiss button in the in-app heading. Windows use the caption button.</summary>
    public bool ShowDismissButton
    {
        get => (bool)this.GetValue(ShowDismissButtonProperty);
        set => this.SetValue(ShowDismissButtonProperty, value);
    }

    /// <summary>Gets or sets whether to stretch the native buttons across the footer. Defaults to true.</summary>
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

    /// <summary>Gets or sets the secondary text beside a plain text title.</summary>
    public string? Subject
    {
        get => (string?)this.GetValue(SubjectProperty);
        set => this.SetValue(SubjectProperty, value);
    }

    /// <summary>Gets or sets the line below a plain text title.</summary>
    public string? Subtitle
    {
        get => (string?)this.GetValue(SubtitleProperty);
        set => this.SetValue(SubtitleProperty, value);
    }

    /// <summary>Gets or sets the window caption. A blank value uses the heading or the owner title.</summary>
    public string? WindowTitle
    {
        get => (string?)this.GetValue(WindowTitleProperty);
        set => this.SetValue(WindowTitleProperty, value);
    }

    /// <summary>Gets or sets the custom caption icon independently of severity.</summary>
    public IconSource? WindowIconSource
    {
        [DynamicWindowsRuntimeCast(typeof(IconSource))]
        get => (IconSource?)this.GetValue(WindowIconSourceProperty);
        set => this.SetValue(WindowIconSourceProperty, value);
    }

    /// <summary>Gets or sets whether a modal window dims its owner. Defaults to true.</summary>
    public bool ShowSmokeOverlay
    {
        get => (bool)this.GetValue(ShowSmokeOverlayProperty);
        set => this.SetValue(ShowSmokeOverlayProperty, value);
    }

    /// <summary>Gets or sets the modal overlay brush. A null value selects the theme brush.</summary>
    public Brush? SmokeOverlayBrush
    {
        [DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(SmokeOverlayBrushProperty);
        set => this.SetValue(SmokeOverlayBrushProperty, value);
    }

    /// <summary>Gets or sets the field to focus when the dialog opens.</summary>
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

    private string? Message => this.ContentTemplate is null && this.ContentTemplateSelector is null ? this.Content as string : null;

    internal bool IsForm => this.Content is not null && this.Message is null;

    private bool HasTextTitle => this.TitleTemplate is null && this.Title is null or string;

    internal string? ReadableTitle
    {
        [DynamicWindowsRuntimeCast(typeof(TextBlock))]
        get => this.HasTextTitle ? this.FormattedTitle : (this.Title as TextBlock)?.Text ?? this.Title as string;
    }

    private string FormattedTitle => string.IsNullOrWhiteSpace(this.Subject) ? this.Title as string ?? string.Empty :
        this.Title is not string { Length: > 0 } title ? this.Subject :
        WinUIResourceStrings.FormatDefault("TitleWithSubjectFormat", title, this.Subject);

    internal bool IsWindowed { get; set; }

    private void EnsureSurfaceResources()
    {
        // XAML can replace Resources after construction. Keep local overrides ahead of the defaults.
        var resources = this.Resources;
        if (resources == this._styledResources)
        {
            return;
        }

        this._styledResources = resources;
        resources.MergedDictionaries.Insert(0, new ResourceDictionary
        {
            MergedDictionaries = { DialogStyles.CreateSurfaceResources() },
            ["ContentDialogMinHeight"] = 0d,
            ["ContentDialogPadding"] = CompactPadding
        });
    }

    /// <summary>Initializes a dialog with a localized Cancel button.</summary>
    public Dialog()
    {
        this.DefaultStyleKey = typeof(Dialog);
        this.EnsureSurfaceResources();
        this.Loaded += (_, _) => this.RefreshHeader();
        ElementLifetime.OnDetached(this, () =>
        {
            // WinUI can keep detached parts alive until the next render tick.
            DialogHeader.ClearHelp(this._headerHelp);
            this.ObserveTitle(null);
            this.ObserveTemplateParts(false);
        });
        this.Opened += this.OnOpened;
        this.Closing += this.OnClosing;
        this.Closed += (_, _) =>
        {
            this.CancelInitialFocus();
            this._popup = null;
            this._popupReady = null;
            this._popupSizing = null;
        };
        this.RegisterPropertyChangedCallback(CloseButtonTextProperty, (_, _) => this.RefreshCloseButton());
        this.RegisterPropertyChangedCallback(StyleProperty, (_, _) => this.RefreshCloseButton(recheckStyle: true));
        this.RegisterPropertyChangedCallback(AutomationProperties.NameProperty, (_, _) => this.UpdatePopupName());
        this.RegisterPropertyChangedCallback(TitleProperty, (_, _) => this.RefreshHeader());
        this.RegisterPropertyChangedCallback(TitleTemplateProperty, (_, _) => this.RefreshHeader());
        this.RegisterPropertyChangedCallback(ContentProperty, (_, _) => this.UpdateBody());
        this.RegisterPropertyChangedCallback(ContentTemplateProperty, (_, _) => this.UpdateBody());
        this.RegisterPropertyChangedCallback(ContentTemplateSelectorProperty, (_, _) => this.UpdateBody());
        this.RegisterPropertyChangedCallback(PrimaryButtonTextProperty, (_, _) => this.UpdateActionsLayout());
        this.RegisterPropertyChangedCallback(SecondaryButtonTextProperty, (_, _) => this.UpdateActionsLayout());
        this.RegisterPropertyChangedCallback(CloseButtonTextProperty, (_, _) => this.UpdateActionsLayout());
        WinUIResourceStrings.ObserveChanges(this, this.RefreshStrings);
        this.RefreshCloseButton();
    }

    /// <summary>Initializes a dialog with a title, body, and localized Cancel button.</summary>
    public Dialog(string title, object? body)
        : this(title, body, string.Empty)
    {
    }

    /// <summary>Initializes a dialog with a primary action and localized Cancel button.</summary>
    public Dialog(string title, object? body, string primary)
        : this(title, body, primary, null)
    {
    }

    /// <summary>Initializes a dialog with the given title, body, and buttons.</summary>
    /// <remarks>Empty labels hide buttons. A null close label uses the localized default.</remarks>
    public Dialog(string title, object? body, string primary, string? close)
        : this()
    {
        this.Title = title;
        this.Content = body;
        this.PrimaryButtonText = primary;
        if (close is not null)
        {
            this.CloseButtonText = close;
        }

        if (!string.IsNullOrEmpty(primary))
        {
            this.DefaultButton = ContentDialogButton.Primary;
        }
        else if (!string.IsNullOrEmpty(this.CloseButtonText))
        {
            this.DefaultButton = ContentDialogButton.Close;
        }
    }

    /// <summary>Initializes a dialog with an explicit default button.</summary>
    public Dialog(string title, object? body, string primary, string? close, ContentDialogButton defaultButton)
        : this(title, body, primary, close)
    {
        this.DefaultButton = defaultButton;
    }

    /// <summary>Shows an inline validation message. Pass an empty or null message to clear it.</summary>
    public void ShowError(string? message)
    {
        this.ErrorMessage = message;
    }

    /// <inheritdoc/>
    [DynamicWindowsRuntimeCast(typeof(Border))]
    [DynamicWindowsRuntimeCast(typeof(TextBlock))]
    [DynamicWindowsRuntimeCast(typeof(Grid))]
    [DynamicWindowsRuntimeCast(typeof(ScrollViewer))]
    [DynamicWindowsRuntimeCast(typeof(ContentPresenter))]
    [DynamicWindowsRuntimeCast(typeof(Button))]
    [DynamicWindowsRuntimeCast(typeof(ButtonBase))]
    [DynamicWindowsRuntimeCast(typeof(ContentControl))]
    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    protected override void OnApplyTemplate()
    {
        DialogHeader.ClearHelp(this._headerHelp);
        if (this._content is not null)
        {
            this._content.BringIntoViewRequested -= DialogBody.IncludeFocusVisual;
        }

        this.ObserveTemplateParts(false);
        this._scrollSurface = false;
        this._severityIcon = null;
        this.EnsureSurfaceResources();
        if (this._layoutRoot is not null)
        {
            this._layoutRoot.Loading -= this.OnLayoutRootLoading;
            this._layoutRoot.SizeChanged -= this.OnPopupSizeChanged;
        }

        base.OnApplyTemplate();
        this._layoutRoot = this.GetTemplateChild("LayoutRoot") as Grid;
        this._backgroundElement = this.GetTemplateChild("BackgroundElement") as Border;
        if (this._layoutRoot is not null)
        {
            this._layoutRoot.Loading += this.OnLayoutRootLoading;
            this._layoutRoot.SizeChanged += this.OnPopupSizeChanged;
        }

        this._nativeTitle = this.GetTemplateChild("Title") as ContentControl;
        this._header = this.GetTemplateChild("PART_Header") as Border;
        this._heading = this.GetTemplateChild("PART_Heading") as TextBlock;
        this._subtitle = this.GetTemplateChild("PART_Subtitle") as TextBlock;
        this._customTitle = this.GetTemplateChild("PART_CustomTitle") as Grid;
        this._layoutViewport = this.GetTemplateChild("PART_LayoutViewport") as ScrollViewer;
        this._bodyViewport = this.GetTemplateChild("ContentScrollViewer") as ScrollViewer;
        this._bodyContent = this.GetTemplateChild("PART_BodyContent") as Grid;
        this._message = this.GetTemplateChild("PART_Message") as TextBlock;
        this._errorText = this.GetTemplateChild("PART_ErrorText") as TextBlock;
        this._actionsLayout = this.GetTemplateChild("PART_ActionsLayout") as Grid;
        this._actions = this.GetTemplateChild("PART_Actions") as Grid;
        this._content = this.GetTemplateChild("Content") as ContentPresenter;
        this._footer = this.GetTemplateChild("CommandSpace") as Grid;
        this._primary = this.GetTemplateChild("PrimaryButton") as Button;
        this._secondary = this.GetTemplateChild("SecondaryButton") as Button;
        this._close = this.GetTemplateChild("CloseButton") as Button;
        if (this._content is not null)
        {
            this._content.BringIntoViewRequested += DialogBody.IncludeFocusVisual;
        }

        this._severityIconHost = this.GetTemplateChild("PART_SeverityIconHost") as Border;
        this._headerHelp = this.GetTemplateChild("PART_HeaderHelpButton") as ButtonBase;
        this._headerDismiss = this.GetTemplateChild("PART_DismissButton") as ButtonBase;
        this.ObserveTemplateParts(true);
        this.UpdateFooterPadding();
        DialogBody.UpdateError(this._errorText, this.ErrorMessage);
        this.RefreshHeader();
        this.UpdateActionsLayout();
    }

    private static void OnWindowChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((Dialog)sender).WindowChanged?.Invoke();
    }

    private static void OnHeaderChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((Dialog)sender).RefreshHeader();
    }

    [DynamicWindowsRuntimeCast(typeof(TextBlock))]
    private void RefreshHeader()
    {
        var heading = this.ReadableTitle;
        var severityName = DialogHeader.GetSeverityName(this.Severity, this.SeverityLabel);
        var name = DialogHeader.FormatAccessibleName(heading, severityName);
        this.ObserveTitle(this.IsLoaded ? this.Title as TextBlock : null);
        WinUIResourceStrings.SetDefaultAutomationName(this, name);
        this.UpdatePopupName();
        if (this._nativeTitle is { } nativeTitle)
        {
            WinUIResourceStrings.SetDefaultAutomationName(nativeTitle, severityName is null ? null : name);
        }

        if (this._heading is { } text)
        {
            if (this.HasTextTitle)
            {
                this.SetHeading(text, this.FormattedTitle);
            }
            else
            {
                SetText(text, null);
            }

            WinUIResourceStrings.SetDefaultAutomationName(text, this.HasTextTitle && severityName is not null ? name : null);
        }

        SetVisibility(this._customTitle, !this.HasTextTitle);
        SetText(this._subtitle, this.HasTextTitle ? this.Subtitle : null);
        var showIcon = DialogSeverityIcon.HasIcon(this.Severity, this.HeaderIconSource);
        var showDismiss = this.ShowDismissButton && !this.IsWindowed;
        if (this._severityIconHost is { } iconHost)
        {
            if (showIcon && this._severityIcon is null)
            {
                this._severityIcon = new DialogSeverityIcon();
                iconHost.Child = this._severityIcon.View;
            }

            this._severityIcon?.Update(this.Severity, this.HeaderIconSource, this.SeverityForeground);
            iconHost.Visibility = showIcon ? Visibility.Visible : Visibility.Collapsed;
        }

        if (this._headerHelp is { } help)
        {
            DialogHeader.UpdateHelp(help, this.WindowCaption is null ? this.HelpButtonCommand : null, this.HelpButtonCommandParameter, this.HelpButtonText);
        }

        if (this.WindowCaption is not null && this._backgroundElement is { } surface)
        {
            // The owned window cycles focus around both the caption and the dialog.
            surface.TabFocusNavigation = this.HelpButtonCommand is null ? KeyboardNavigationMode.Cycle : KeyboardNavigationMode.Local;
        }

        if (this._headerDismiss is { } dismiss)
        {
            dismiss.Visibility = showDismiss ? Visibility.Visible : Visibility.Collapsed;
            var label = WinUIResourceStrings.Get("CloseDialog");
            WinUIResourceStrings.SetDefaultAutomationName(dismiss, label);
            ToolTipService.SetToolTip(dismiss, label);
        }

        this.UpdateBody();
        this.WindowChanged?.Invoke();
    }

    private void UpdatePopupName()
    {
        if (this._popup is { } popup)
        {
            AutomationProperties.SetName(popup, AutomationProperties.GetName(this));
        }
    }

    private void ObserveTitle(TextBlock? title)
    {
        if (this._observedTitle == title)
        {
            return;
        }

        this._observedTitle?.UnregisterPropertyChangedCallback(TextBlock.TextProperty, this._titleTextToken);
        this._observedTitle = title;
        if (title is not null)
        {
            this._titleTextToken = title.RegisterPropertyChangedCallback(TextBlock.TextProperty, (_, _) => this.RefreshHeader());
        }
    }

    private void OnHeaderDismissClick(object sender, RoutedEventArgs args)
    {
        this.Hide();
    }

    private void SetHeading(TextBlock block, string heading)
    {
        SetText(block, heading);
        if (this.Title is not string { Length: > 0 } title || string.IsNullOrWhiteSpace(this.Subject))
        {
            return;
        }

        // Locate the subject in the translated format even when the title contains the same text.
        var format = WinUIResourceStrings.FormatDefault("TitleWithSubjectFormat", title, "\uFFFC");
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
            SetVisibility(textBlock, !string.IsNullOrWhiteSpace(text));
        }
    }

    private void UpdateBody()
    {
        var message = this.Message;
        var icon = this._severityIconHost?.Visibility == Visibility.Visible;
        if (this._message is { } text)
        {
            text.Text = message ?? string.Empty;
            text.Margin = icon ? DialogSeverityIcon.MessageIndent : default;
            SetVisibility(text, !string.IsNullOrEmpty(message));
            SetVisibility(this._content, message is null && this.Content is not null);
        }

        if (this._header is { } header)
        {
            var heading = this._heading?.Visibility == Visibility.Visible || this._subtitle?.Visibility == Visibility.Visible
                          || this._customTitle?.Visibility == Visibility.Visible;
            var separated = this.IsForm && heading;
            header.BorderThickness = separated ? new Thickness(0, 0, 0, 1) : default;
            header.Padding = separated ? new Thickness(24, this.IsWindowed ? 16 : 32, 24, 12) : new Thickness(24, 14, 16, 2);
            SetVisibility(header, heading || icon || this._headerHelp?.Visibility == Visibility.Visible
                || this._headerDismiss?.Visibility == Visibility.Visible);
        }

        if (this._bodyContent is { } body)
        {
            body.Padding = this.IsForm ? new Thickness(24, 16, 24, 20) : new Thickness(24, 8, 24, 20);
        }

        this.UpdateVerticalScrolling();
    }

    private void ObserveTemplateParts(bool subscribe)
    {
        if (this._observingTemplateParts == subscribe)
        {
            return;
        }

        this._observingTemplateParts = subscribe;
        if (this._headerDismiss is { } dismiss)
        {
            if (subscribe)
            {
                dismiss.Click += this.OnHeaderDismissClick;
            }
            else
            {
                dismiss.Click -= this.OnHeaderDismissClick;
            }
        }

        ObserveRange(this._bodyViewport, subscribe, ref this._bodyRangeTokens);
        ObserveRange(this._layoutViewport, subscribe, ref this._layoutRangeTokens);

        // Handle section keys after child controls and before ContentDialog handles F6.
        Observe(this._layoutViewport, section: true);
        Observe(this._header, section: true);
        Observe(this._footer, section: true);
        Observe(this._errorText);
        Observe(this._message);
        Observe(this._actionsLayout);

        void Observe(FrameworkElement? element, bool section = false)
        {
            if (element is null)
            {
                return;
            }

            if (subscribe)
            {
                element.SizeChanged += this.OnPartSizeChanged;
                if (section)
                {
                    element.KeyDown += this.OnSectionKeyDown;
                }
            }
            else
            {
                element.SizeChanged -= this.OnPartSizeChanged;
                if (section)
                {
                    element.KeyDown -= this.OnSectionKeyDown;
                }
            }
        }
    }

    private void OnLayoutRootLoading(FrameworkElement sender, object args)
    {
        this.ObserveTemplateParts(true);
        if (!this.IsWindowed && this._backgroundElement is { } surface)
        {
            this._popupSizing = new DialogSizing(this);
            this._popupSizing.Value.FitPopup(surface, sender.XamlRoot.Size);
        }
    }

    private void OnPopupSizeChanged(object sender, SizeChangedEventArgs args)
    {
        if (this._backgroundElement is { } surface)
        {
            this._popupSizing?.FitPopup(surface, args.NewSize);
        }
    }

    private void OnPartSizeChanged(object sender, SizeChangedEventArgs args)
    {
        if (ReferenceEquals(sender, this._actionsLayout))
        {
            this.UpdateActionsLayout();
        }

        this._severityIcon?.Align(this._heading, this._subtitle, this._message);
        this.UpdateVerticalScrolling();
    }

    private void UpdateVerticalScrolling()
    {
        if (this._layoutViewport is not { ActualHeight: > 0 } viewport || this._header is null || this._footer is null)
        {
            return;
        }

        var available = viewport.ActualHeight - this._header.DesiredSize.Height - this._footer.DesiredSize.Height
            - (this._errorText?.DesiredSize.Height ?? 0);
        // A disabled viewport reports no overflow even if the commands are clipped.
        var scroll = available < 80;
        if (this._scrollSurface != scroll)
        {
            this._scrollSurface = scroll;
            VisualStateManager.GoToState(this, scroll ? "ScrollSurface" : "ScrollBody", false);
        }

        // A virtualizing list needs a finite viewport when the entire surface scrolls.
        if (this._bodyContent is { } body)
        {
            body.MaxHeight = scroll && ScrollViewer.GetVerticalScrollMode(this) == ScrollMode.Disabled
                ? viewport.ActualHeight : double.PositiveInfinity;
        }
    }

    private static void OnFooterPaddingChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((Dialog)sender).UpdateFooterPadding();
    }

    private void UpdateFooterPadding()
    {
        if (this._actions is not null && this._footer is { } footer)
        {
            footer.Padding = this.ReadLocalValue(FooterPaddingProperty) == DependencyProperty.UnsetValue
                && DialogStyles.FindSetter(this, FooterPaddingProperty) is null
                && this.Resources.TryGetValue("ContentDialogPadding", out var value) && value is Thickness padding && padding != CompactPadding
                ? padding : this.FooterPadding;
        }
    }

    private static void OnStretchButtonsChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((Dialog)sender).UpdateActionsLayout();
    }

    private void UpdateActionsLayout()
    {
        if (this._actions is not { } actions || this._actionsLayout is not { } layout)
        {
            return;
        }

        const double minimumButtonWidth = 88;
        var count = (string.IsNullOrEmpty(this.PrimaryButtonText) ? 0 : 1)
                    + (string.IsNullOrEmpty(this.SecondaryButtonText) ? 0 : 1)
                    + (string.IsNullOrEmpty(this.CloseButtonText) ? 0 : 1);
        if (count == 0)
        {
            return;
        }

        var stretch = this.StretchButtons;
        // WinUI keeps the leading column empty for a single action.
        var columns = stretch ? Math.Max(2, count) : count;
        var available = layout.ActualWidth - actions.ColumnSpacing * (columns - 1);
        var slot = stretch ? available / columns : Math.Min(160, available / columns);
        var stack = layout.ActualWidth > 0 && (slot < minimumButtonWidth
            || NeedsMoreSpace(this._primary, this.PrimaryButtonText)
            || NeedsMoreSpace(this._secondary, this.SecondaryButtonText)
            || NeedsMoreSpace(this._close, this.CloseButtonText));
        actions.HorizontalAlignment = stack || stretch ? HorizontalAlignment.Stretch : HorizontalAlignment.Right;
        SetActionGrid(actions, stack ? 1 : columns, stack ? count : 1, stack || stretch);

        var index = stack ? 0 : columns - count;
        Arrange(this._primary, this.PrimaryButtonText);
        Arrange(this._secondary, this.SecondaryButtonText);
        Arrange(this._close, this.CloseButtonText);

        bool NeedsMoreSpace(Button? button, string? label)
        {
            if (button is null || string.IsNullOrEmpty(label))
            {
                return false;
            }

            // Measure the label independently so stacking cannot change its own threshold.
            var text = this._labelMeasure ??= new TextBlock();
            text.Text = label;
            text.FontFamily = button.FontFamily;
            text.FontWeight = button.FontWeight;
            text.FontSize = button.FontSize;
            text.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            return text.DesiredSize.Width + button.Padding.Left + button.Padding.Right
                + button.BorderThickness.Left + button.BorderThickness.Right > slot;
        }

        void Arrange(Button? button, string? label)
        {
            if (button is null || string.IsNullOrEmpty(label))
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

    private static void OnErrorChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        DialogBody.UpdateError(((Dialog)sender)._errorText, (string?)args.NewValue);
    }

    private void RefreshStrings()
    {
        this.RefreshCloseButton();
        this.RefreshHeader();
    }

    private void RefreshCloseButton(bool recheckStyle = false)
    {
        if (this._updatingCloseButton)
        {
            return;
        }

        var currentBinding = this.GetBindingExpression(CloseButtonTextProperty)?.ParentBinding;
        var ownsBinding = this._defaultCloseBinding is not null && currentBinding == this._defaultCloseBinding;
        this._updatingCloseButton = true;
        try
        {
            // Clearing a visible close button during Opened can move focus out of the dialog.
            if (ownsBinding && recheckStyle && DialogStyles.FindSetter(this, CloseButtonTextProperty) is not null)
            {
                this.ClearValue(CloseButtonTextProperty);
                ownsBinding = false;
            }

            var fallback = WinUIResourceStrings.Get("Cancel");
            if (ownsBinding && Equals(this._defaultCloseBinding?.Source, fallback))
            {
                return;
            }

            if (ownsBinding
                || (this.ReadLocalValue(CloseButtonTextProperty) == DependencyProperty.UnsetValue
                    && string.IsNullOrEmpty(this.CloseButtonText)
                    && DialogStyles.FindSetter(this, CloseButtonTextProperty) is null))
            {
                this._defaultCloseBinding = new Binding { Source = fallback };
                this.SetBinding(CloseButtonTextProperty, this._defaultCloseBinding);
            }
        }
        finally
        {
            this._updatingCloseButton = false;
        }
    }

    private async Task WaitForPopupAsync()
    {
        // WinUI can complete Hide before detaching a popup during its entrance transition.
        var rendered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        CompositionTarget.Rendered += OnRendered;
        try
        {
            // Match WinUI's ControlNormalAnimationDuration. Only early dismissal needs to wait.
            var entrance = Task.Delay(TimeSpan.FromMilliseconds(250));
            await Task.WhenAny(Task.WhenAll(entrance, rendered.Task), Task.Delay(TimeSpan.FromSeconds(1)));
        }
        finally
        {
            CompositionTarget.Rendered -= OnRendered;
        }

        void OnRendered(object? sender, object args)
        {
            if (this.IsLoaded)
            {
                rendered.TrySetResult();
            }
        }
    }

    private async void OnClosing(ContentDialog sender, ContentDialogClosingEventArgs args)
    {
        if (this._popupReady is not { IsCompleted: false } ready)
        {
            return;
        }

        var deferral = args.GetDeferral();
        try
        {
            await ready;
        }
        finally
        {
            deferral.Complete();
        }
    }

    internal void CancelInitialFocus() => this._cancelInitialFocus?.Invoke();

    private void OnOpened(ContentDialog sender, ContentDialogOpenedEventArgs args)
    {
        if (!this.IsWindowed)
        {
            this._popup = VisualTreeHelper.GetOpenPopupsForXamlRoot(this.XamlRoot)
                .FirstOrDefault(popup => popup.Child == this || (this._layoutRoot is not null && popup.Child == this._layoutRoot));
            this._popupReady = this.WaitForPopupAsync();
        }

        this.RefreshCloseButton(recheckStyle: true);
        this.RefreshHeader();
        var target = this.InitialFocusElement;
        if (target is null && !this.SelectAllOnOpen)
        {
            return;
        }

        // ContentDialog.Opened can precede the first layout pass of the body.
        var field = (FrameworkElement?)target ?? this._content ?? (FrameworkElement)this;
        var pending = true;
        this._cancelInitialFocus = StopWaiting;
        if (field.IsLoaded)
        {
            QueueFocus();
        }
        else
        {
            field.Loaded += OnLoaded;
        }

        void OnLoaded(object sender, RoutedEventArgs args)
        {
            QueueFocus();
        }

        void StopWaiting()
        {
            pending = false;
            this._cancelInitialFocus = null;
            field.Loaded -= OnLoaded;
        }

        void QueueFocus()
        {
            // Let WinUI finish setting its default focus before selecting text.
            this.DispatcherQueue.TryEnqueue(
                DispatcherQueuePriority.Low, () =>
                {
                    if (!pending || !field.IsLoaded)
                    {
                        return;
                    }

                    StopWaiting();
                    if (target != this.InitialFocusElement || field.XamlRoot != this.XamlRoot)
                    {
                        return;
                    }

                    if (target is not null)
                    {
                        DialogBody.TryFocus(target, this.SelectAllOnOpen);
                    }
                    else if (this.SelectAllOnOpen)
                    {
                        DialogBody.TryFocusFirst(field, selectAll: true);
                    }
                });
        }
    }
}
