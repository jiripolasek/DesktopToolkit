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
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using WinRT;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Provides a native content dialog with selectable message text and inline validation feedback.</summary>
[ContentProperty(Name = nameof(Body))]
[TemplatePart(Name = "PART_SeverityIconHost", Type = typeof(Border))]
[TemplatePart(Name = "PART_HeaderHelpButton", Type = typeof(ButtonBase))]
[TemplatePart(Name = "PART_DismissButton", Type = typeof(ButtonBase))]
public sealed partial class Dialog : ContentDialog
{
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

    /// <summary>Identifies the <see cref="Body"/> dependency property.</summary>
    public static readonly DependencyProperty BodyProperty = DependencyProperty.Register(
        nameof(Body), typeof(object), typeof(Dialog), new PropertyMetadata(null, OnBodyChanged));

    /// <summary>Identifies the <see cref="BodyTemplate"/> dependency property.</summary>
    public static readonly DependencyProperty BodyTemplateProperty = DependencyProperty.Register(
        nameof(BodyTemplate), typeof(DataTemplate), typeof(Dialog), new PropertyMetadata(null, OnBodyChanged));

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

    /// <summary>Identifies the <see cref="MaxBodyWidth"/> dependency property.</summary>
    public static readonly DependencyProperty MaxBodyWidthProperty = DependencyProperty.Register(
        nameof(MaxBodyWidth), typeof(double), typeof(Dialog), new PropertyMetadata(480d));

    /// <summary>Identifies the <see cref="MaxBodyHeight"/> dependency property.</summary>
    public static readonly DependencyProperty MaxBodyHeightProperty = DependencyProperty.Register(
        nameof(MaxBodyHeight), typeof(double), typeof(Dialog), new PropertyMetadata(520d));

    /// <summary>Identifies the <see cref="StretchButtons"/> dependency property.</summary>
    public static readonly DependencyProperty StretchButtonsProperty = DependencyProperty.Register(
        nameof(StretchButtons), typeof(bool), typeof(Dialog), new PropertyMetadata(true, OnStretchButtonsChanged));

    /// <summary>Identifies the <see cref="FooterPadding"/> dependency property.</summary>
    public static readonly DependencyProperty FooterPaddingProperty = DependencyProperty.Register(
        nameof(FooterPadding), typeof(Thickness), typeof(Dialog), new PropertyMetadata(new Thickness(24), OnFooterPaddingChanged));

    private static readonly Thickness CompactPadding = new(24, 12, 24, 12);

    private Binding? _defaultCloseBinding;
    private bool _updatingCloseButton;
    private ContentControl? _nativeTitle;
    private TextBlock? _observedTitle;
    private long _titleTextToken;
    private ContentPresenter? _nativeContent;
    private Grid? _nativeHeadingGrid;
    private Grid? _nativeCommands;
    private Border? _severityIconHost;
    private DialogSeverityIcon? _severityIcon;
    private ButtonBase? _headerHelp;
    private ButtonBase? _headerDismiss;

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

    /// <summary>Gets or sets whether to show a dismiss button in the heading.</summary>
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

    /// <summary>Gets or sets the dialog body. Use a string for selectable, wrapping message text.</summary>
    public object? Body
    {
        get => this.GetValue(BodyProperty);
        set => this.SetValue(BodyProperty, value);
    }

    /// <summary>Gets or sets the template used to display the dialog body.</summary>
    public DataTemplate? BodyTemplate
    {
        [DynamicWindowsRuntimeCast(typeof(DataTemplate))]
        get => (DataTemplate?)this.GetValue(BodyTemplateProperty);
        set => this.SetValue(BodyTemplateProperty, value);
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

    /// <summary>Gets or sets the maximum width of the scrollable body in DIPs.</summary>
    public double MaxBodyWidth
    {
        get => (double)this.GetValue(MaxBodyWidthProperty);
        set => this.SetValue(MaxBodyWidthProperty, value);
    }

    /// <summary>Gets or sets the maximum height of the scrollable body in DIPs.</summary>
    public double MaxBodyHeight
    {
        get => (double)this.GetValue(MaxBodyHeightProperty);
        set => this.SetValue(MaxBodyHeightProperty, value);
    }

    private string? Message => this.BodyTemplate is null ? this.Body as string : null;

    /// <summary>Initializes a dialog with a localized Cancel button.</summary>
    public Dialog()
    {
        this.DefaultStyleKey = typeof(Dialog);
        this.InitializeComponent();
        this.BodyHost.BringIntoViewRequested += DialogBody.IncludeFocusVisual;
        this.Loaded += (_, _) =>
        {
            this.RefreshHeader();
            this.UpdatePadding();
        };
        ElementLifetime.OnDetached(this, () => this.ObserveTitle(null));
        this.Opened += this.OnOpened;
        this.RegisterPropertyChangedCallback(CloseButtonTextProperty, (_, _) => this.RefreshCloseButton());
        this.RegisterPropertyChangedCallback(StyleProperty, (_, _) => this.RefreshCloseButton(recheckStyle: true));
        this.RegisterPropertyChangedCallback(TitleProperty, (_, _) => this.RefreshHeader());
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
        this.Body = body;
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
    [DynamicWindowsRuntimeCast(typeof(ContentControl))]
    [DynamicWindowsRuntimeCast(typeof(Grid))]
    [DynamicWindowsRuntimeCast(typeof(Border))]
    [DynamicWindowsRuntimeCast(typeof(ButtonBase))]
    [DynamicWindowsRuntimeCast(typeof(Style))]
    protected override void OnApplyTemplate()
    {
        if (this._headerDismiss is not null)
        {
            this._headerDismiss.Click -= this.OnHeaderDismissClick;
        }

        DialogHeader.ClearHelp(this._headerHelp);
        this.DetachNativeHeader();
        this._severityIcon = null;
        base.OnApplyTemplate();
        this._nativeTitle = this.GetTemplateChild("Title") as ContentControl;
        // A custom template can reuse WinUI part names while owning its spacing and bindings.
        var stockTemplate = Application.Current.Resources.TryGetValue("DefaultContentDialogStyle", out var resource)
                            && resource is Style style
                            && ReferenceEquals(this.Template, DialogStyles.FindSetter(style, TemplateProperty)?.Value);
        this._nativeCommands = stockTemplate ? this.GetTemplateChild("CommandSpace") as Grid : null;
        this.UpdatePadding();
        this.UpdateButtonAlignment();
        this._nativeContent = null;
        this._severityIconHost = this.GetTemplateChild("PART_SeverityIconHost") as Border;
        this._headerHelp = this.GetTemplateChild("PART_HeaderHelpButton") as ButtonBase;
        this._headerDismiss = this.GetTemplateChild("PART_DismissButton") as ButtonBase;
        if (this._headerDismiss is not null)
        {
            this._headerDismiss.Click += this.OnHeaderDismissClick;
        }

        this.RefreshHeader();
    }

    private static void OnHeaderChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((Dialog)sender).RefreshHeader();
    }

    [DynamicWindowsRuntimeCast(typeof(TextBlock))]
    private void RefreshAccessibleTitle()
    {
        var severityName = DialogHeader.GetSeverityName(this.Severity, this.SeverityLabel);
        var titleBlock = this.Title as TextBlock;
        this.ObserveTitle(this.IsLoaded && severityName is not null ? titleBlock : null);
        var title = titleBlock?.Text ?? this.Title as string;
        var name = severityName is null ? null : DialogHeader.FormatAccessibleName(title, severityName);
        WinUIResourceStrings.SetDefaultAutomationName(this, name);
        if (this._nativeTitle is { } nativeTitle)
        {
            WinUIResourceStrings.SetDefaultAutomationName(nativeTitle, name);
        }
    }

    private void RefreshHeader()
    {
        this.RefreshAccessibleTitle();
        var showIcon = DialogSeverityIcon.HasIcon(this.Severity, this.HeaderIconSource);
        if ((showIcon || this.HelpButtonCommand is not null || this.ShowDismissButton)
            && this._severityIconHost is null
            && this._headerHelp is null
            && this._headerDismiss is null)
        {
            this.AttachNativeHeader();
        }

        if (this._severityIconHost is { } iconHost)
        {
            if (showIcon && this._severityIcon is null)
            {
                this._severityIcon = new DialogSeverityIcon();
                iconHost.Child = this._severityIcon.View;
            }

            this._severityIcon?.Update(this.Severity, this.HeaderIconSource, this.SeverityForeground);
            iconHost.Visibility = showIcon ? Visibility.Visible : Visibility.Collapsed;
            this.MessageText.Margin = showIcon ? DialogSeverityIcon.MessageIndent : default;
        }

        if (this._headerHelp is { } help)
        {
            DialogHeader.UpdateHelp(help, this.HelpButtonCommand, this.HelpButtonCommandParameter, this.HelpButtonText);
        }

        if (this._headerDismiss is { } dismiss)
        {
            dismiss.Visibility = this.ShowDismissButton ? Visibility.Visible : Visibility.Collapsed;
            var label = WinUIResourceStrings.Get("CloseDialog");
            WinUIResourceStrings.SetDefaultAutomationName(dismiss, label);
            ToolTipService.SetToolTip(dismiss, label);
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
            this._titleTextToken = title.RegisterPropertyChangedCallback(TextBlock.TextProperty, (_, _) => this.RefreshAccessibleTitle());
        }
    }

    private void OnHeaderDismissClick(object sender, RoutedEventArgs args)
    {
        this.Hide();
    }

    [DynamicWindowsRuntimeCast(typeof(Grid))]
    [DynamicWindowsRuntimeCast(typeof(ContentPresenter))]
    [DynamicWindowsRuntimeCast(typeof(Style))]
    private void AttachNativeHeader()
    {
        // The stock template places its title and content in the same two-row grid.
        if (this._nativeTitle is not { } title
            || VisualTreeHelper.GetParent(title) is not Grid grid
            || grid.ColumnDefinitions.Count != 0
            || grid.Children.Count != 2
            || Grid.GetRow(title) != 0
            || grid.Children[1] is not ContentPresenter { Name: "Content" } content
            || Grid.GetRow(content) != 1)
        {
            return;
        }

        var iconHost = new Border { VerticalAlignment = VerticalAlignment.Top };
        var help = DialogHeader.CreateHelpButton();
        help.Margin = new Thickness(8, 0, 0, 4);
        help.VerticalAlignment = VerticalAlignment.Top;
        var dismiss = new Button
        {
            Content = new FontIcon { Glyph = "\uE711", FontSize = 12 },
            Width = 32,
            Height = 32,
            Margin = new Thickness(4, 0, 0, 4),
            Padding = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Top,
        };
        if (Application.Current.Resources.TryGetValue("SubtleButtonStyle", out var resource) && resource is Style style)
        {
            dismiss.Style = style;
        }

        AutomationProperties.SetAutomationId(dismiss, "DialogDismissButton");
        dismiss.Click += this.OnHeaderDismissClick;
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(title, 1);
        Grid.SetColumnSpan(content, 4);
        Grid.SetColumn(help, 2);
        Grid.SetColumn(dismiss, 3);
        grid.Children.Add(iconHost);
        grid.Children.Add(help);
        grid.Children.Add(dismiss);
        this._nativeContent = content;
        this._nativeHeadingGrid = grid;
        this._severityIconHost = iconHost;
        this._headerHelp = help;
        this._headerDismiss = dismiss;
    }

    private void DetachNativeHeader()
    {
        if (this._nativeHeadingGrid is { } grid)
        {
            grid.Children.Remove(this._severityIconHost!);
            grid.Children.Remove(this._headerHelp!);
            grid.Children.Remove(this._headerDismiss!);
            this._nativeTitle!.ClearValue(Grid.ColumnProperty);
            this._nativeContent!.ClearValue(Grid.ColumnSpanProperty);
            grid.ColumnDefinitions.Clear();
            this._nativeHeadingGrid = null;
        }
    }

    private static void OnStretchButtonsChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((Dialog)sender).UpdateButtonAlignment();
    }

    private void UpdateButtonAlignment()
    {
        if (this._nativeCommands is { } commands)
        {
            commands.HorizontalAlignment = this.StretchButtons ? HorizontalAlignment.Stretch : HorizontalAlignment.Right;
        }
    }

    private static void OnFooterPaddingChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((Dialog)sender).UpdatePadding();
    }

    [DynamicWindowsRuntimeCast(typeof(Grid))]
    private void UpdatePadding()
    {
        if (this._nativeCommands is not { } commands)
        {
            return;
        }

        // Preserve an app's native padding override unless it specifies footer padding separately.
        if (this.Resources.TryGetValue("ContentDialogPadding", out var value) && value is Thickness padding && padding != CompactPadding)
        {
            commands.Padding = this.ReadLocalValue(FooterPaddingProperty) == DependencyProperty.UnsetValue
                               && DialogStyles.FindSetter(this, FooterPaddingProperty) is null
                ? padding
                : this.FooterPadding;
            return;
        }

        commands.Padding = this.FooterPadding;
        var form = this.Message is null && this.Body is not null;
        if (this._nativeTitle is { } title && VisualTreeHelper.GetParent(title) is Grid surface)
        {
            surface.Padding = form ? new Thickness(24, 32, 24, 24) : CompactPadding;
        }
    }

    private static void OnBodyChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var dialog = (Dialog)sender;
        var message = dialog.Message;
        var content = message is null ? dialog.Body : null;
        dialog.MessageText.Text = message ?? string.Empty;
        dialog.MessageText.Visibility = string.IsNullOrEmpty(message) ? Visibility.Collapsed : Visibility.Visible;
        dialog.BodyHost.Content = content;
        dialog.BodyHost.Visibility = content is null ? Visibility.Collapsed : Visibility.Visible;
        dialog.UpdatePadding();
    }

    private static void OnErrorChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        DialogBody.UpdateError(((Dialog)sender).ErrorText, (string?)args.NewValue);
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
            if (ownsBinding && recheckStyle)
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

    private void OnOpened(ContentDialog sender, ContentDialogOpenedEventArgs args)
    {
        this.RefreshCloseButton(recheckStyle: true);
        this.RefreshHeader();
        this.UpdatePadding();
        if (this.InitialFocusElement is not { } field)
        {
            return;
        }

        // ContentDialog.Opened can precede the first layout pass of the body.
        var pending = true;
        this.Closed += OnClosed;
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

        void OnClosed(ContentDialog sender, ContentDialogClosedEventArgs args)
        {
            StopWaiting();
        }

        void StopWaiting()
        {
            pending = false;
            field.Loaded -= OnLoaded;
            this.Closed -= OnClosed;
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
                    if (field == this.InitialFocusElement && field.XamlRoot == this.XamlRoot)
                    {
                        DialogBody.TryFocus(field, this.SelectAllOnOpen);
                    }
                });
        }
    }
}
