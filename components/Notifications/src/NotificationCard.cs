// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using JPSoftworks.DesktopToolkit.Notifications;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Presents a host-owned notification through an application-replaceable template.</summary>
/// <remarks>
/// Use <see cref="NotificationHost"/> to supply notification models. Bind to <see cref="TemplateSettings"/> for content and
/// progress. Use visual states for visibility and styles for appearance. Use this control on its UI thread.
/// PART_ActionsPresenter hosts generated actions; PART_CloseButton and PART_DismissAction request dismissal.
/// PART_CustomIcon hosts a resolved icon, PART_NativeNotice supports native InfoBar presentation, and PART_Surface receives shadows.
/// PART_HeaderTitle supplies the first-line metrics for PART_HeaderIndicator and PART_HeaderClose.
/// The card sets the vertical padding of PART_HeaderInset around a wrapping title.
/// Templates may omit parts for features they do not present. Input events request actions or dismissal; this card does not execute
/// them. Middle-clicking anywhere on the card requests dismissal, including over action controls.
/// </remarks>
[WinRT.GeneratedBindableCustomProperty(new[] { nameof(TemplateSettings) }, new Type[0])]
[TemplatePart(Name = "PART_ActionsPresenter", Type = typeof(ContentPresenter))]
[TemplatePart(Name = "PART_CloseButton", Type = typeof(ButtonBase))]
[TemplatePart(Name = "PART_DismissAction", Type = typeof(ButtonBase))]
[TemplatePart(Name = "PART_CustomIcon", Type = typeof(ContentPresenter))]
[TemplatePart(Name = "PART_NativeNotice", Type = typeof(InfoBar))]
[TemplatePart(Name = "PART_Surface", Type = typeof(UIElement))]
[TemplatePart(Name = "PART_HeaderTitle", Type = typeof(TextBlock))]
[TemplatePart(Name = "PART_HeaderInset", Type = typeof(Border))]
[TemplatePart(Name = "PART_HeaderIndicator", Type = typeof(FrameworkElement))]
[TemplatePart(Name = "PART_HeaderClose", Type = typeof(FrameworkElement))]
public sealed partial class NotificationCard : Control
{
    /// <summary>Occurs when a dismissal control or a middle-click anywhere on the card requests closure.</summary>
    /// <remarks>
    /// Raised on the UI thread. The host dismisses the entry; dismissal does not cancel a running action.
    /// </remarks>
    internal event Action? DismissRequested;

    /// <summary>Occurs when the user invokes a current notification action.</summary>
    /// <remarks>
    /// The argument is the action instance supplied by the notification. Raised on the UI thread for action controls
    /// and Enter on a focused card with a default action. The host executes the action through the session; the card itself does not
    /// run it.
    /// </remarks>
    internal event Action<NotificationAction>? ActionRequested;

    /// <summary>Identifies the <see cref="Strings"/> dependency property.</summary>
    public static readonly DependencyProperty StringsProperty = DependencyProperty.Register(
        nameof(Strings), typeof(NotificationStrings), typeof(NotificationCard), new PropertyMetadata(null, Presentation_Changed));

    /// <summary>Identifies the <see cref="IconForeground"/> dependency property.</summary>
    public static readonly DependencyProperty IconForegroundProperty = DependencyProperty.Register(
        nameof(IconForeground), typeof(Brush), typeof(NotificationCard), new PropertyMetadata(null, Presentation_Changed));

    /// <summary>Identifies the <see cref="DetailSpacing"/> dependency property.</summary>
    public static readonly DependencyProperty DetailSpacingProperty = DependencyProperty.Register(
        nameof(DetailSpacing), typeof(double), typeof(NotificationCard), new PropertyMetadata(8d, Presentation_Changed));

    /// <summary>Identifies the <see cref="ShadowDepth"/> dependency property.</summary>
    public static readonly DependencyProperty ShadowDepthProperty = DependencyProperty.Register(
        nameof(ShadowDepth), typeof(double), typeof(NotificationCard), new PropertyMetadata(0d, Presentation_Changed));

    /// <summary>Identifies the <see cref="ActionSpacing"/> dependency property.</summary>
    public static readonly DependencyProperty ActionSpacingProperty = DependencyProperty.Register(
        nameof(ActionSpacing), typeof(double), typeof(NotificationCard), new PropertyMetadata(12d, Presentation_Changed));

    /// <summary>Identifies the <see cref="ActionPanelStyle"/> dependency property.</summary>
    public static readonly DependencyProperty ActionPanelStyleProperty = DependencyProperty.Register(
        nameof(ActionPanelStyle), typeof(Style), typeof(NotificationCard), new PropertyMetadata(null, Presentation_Changed));

    /// <summary>Identifies the <see cref="ActionTemplate"/> dependency property.</summary>
    public static readonly DependencyProperty ActionTemplateProperty = DependencyProperty.Register(
        nameof(ActionTemplate), typeof(DataTemplate), typeof(NotificationCard), new PropertyMetadata(null, Presentation_Changed));

    /// <summary>Identifies the <see cref="DefaultActionTemplate"/> dependency property.</summary>
    public static readonly DependencyProperty DefaultActionTemplateProperty = DependencyProperty.Register(
        nameof(DefaultActionTemplate), typeof(DataTemplate), typeof(NotificationCard), new PropertyMetadata(null, Presentation_Changed));

    /// <summary>Identifies the <see cref="SeverityIndicatorStyle"/> dependency property.</summary>
    public static readonly DependencyProperty SeverityIndicatorStyleProperty = DependencyProperty.Register(
        nameof(SeverityIndicatorStyle), typeof(Style), typeof(NotificationCard), new PropertyMetadata(null, Presentation_Changed));

    private static readonly Notification EmptyNotification = new() { Title = string.Empty };

    private readonly ThemeShadow _shadow = new();
    private readonly StackPanel _actionButtons = new();
    private readonly ContentControl _actionGroup = new() { IsTabStop = false, HorizontalContentAlignment = HorizontalAlignment.Stretch };
    private readonly List<DataTemplate?> _actionTemplates = [];
    private readonly NotificationVisibilityObserver _defaultVisibility = new();
    private ContentPresenter? _actionsPresenter;
    private ButtonBase? _defaultButton;
    private TextBlock? _headerTitle;
    private Border? _headerInset;
    private TextBlock? _headerLine;
    private FrameworkElement? _headerIndicator;
    private FrameworkElement? _headerClose;
    private ContentPresenter? _customIconPresenter;
    private ButtonBase? _closeButton;
    private ButtonBase? _dismissAction;
    private InfoBar? _nativeNotice;
    private UIElement? _surface;
    private UIElement? _shadowReceiver;
    private Func<string, IconSource?>? _iconFactory;
    private IconSource? _customIcon;
    private Brush? _iconTint;
    private ElementTheme _iconTheme;
    private Guid _id = Guid.NewGuid();
    private bool _actionFailed;
    private Control? _pendingFocus;
    private object? _focusFallback;

    /// <summary>Gets or sets localized card text and automation labels.</summary>
    /// <remarks>
    /// A null value uses the toolkit's localized strings. An explicit <see cref="NotificationHost.Strings"/> value
    /// overrides a card-style value.
    /// </remarks>
    [AllowNull]
    public NotificationStrings Strings
    {
        get => (NotificationStrings?)this.GetValue(StringsProperty) ?? NotificationStrings.Default;
        set => this.SetValue(StringsProperty, value);
    }

    /// <summary>Gets the per-card content and computed values for templates.</summary>
    public NotificationCardTemplateSettings TemplateSettings { get; } = new();

    /// <summary>Gets or sets the style applied to the generated action StackPanel.</summary>
    public Style? ActionPanelStyle
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
        get => (Style?)this.GetValue(ActionPanelStyleProperty);
        set => this.SetValue(ActionPanelStyleProperty, value);
    }

    /// <summary>Gets or sets the fallback foreground for custom icons.</summary>
    /// <remarks>
    /// It applies only when a resolved icon source has no explicit foreground. Default styles use a neutral theme brush, independent of
    /// severity.
    /// </remarks>
    public Brush? IconForeground
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        get => (Brush?)this.GetValue(IconForegroundProperty);
        set => this.SetValue(IconForegroundProperty, value);
    }

    /// <summary>Gets or sets the gap between title and detail content, in effective pixels.</summary>
    /// <remarks>
    /// The dependency-property default is 8.
    /// </remarks>
    public double DetailSpacing
    {
        get => (double)this.GetValue(DetailSpacingProperty);
        set => this.SetValue(DetailSpacingProperty, value);
    }

    /// <summary>Gets or sets the surface's translation depth when a shadow receiver is supplied.</summary>
    /// <remarks>
    /// The dependency-property default is zero; default appearance styles supply their own depth.
    /// </remarks>
    public double ShadowDepth
    {
        get => (double)this.GetValue(ShadowDepthProperty);
        set => this.SetValue(ShadowDepthProperty, value);
    }

    /// <summary>Gets or sets the gap between generated actions, in effective pixels.</summary>
    /// <remarks>
    /// The dependency-property default is 12.
    /// </remarks>
    public double ActionSpacing
    {
        get => (double)this.GetValue(ActionSpacingProperty);
        set => this.SetValue(ActionSpacingProperty, value);
    }

    /// <summary>Gets or sets the template used for notification actions.</summary>
    /// <remarks>
    /// The data context is the action label. Use a ButtonBase root to supply the entire control.
    /// Other visuals become the content of a standard button. The card handles invocation and running state.
    /// </remarks>
    public DataTemplate? ActionTemplate
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
        get => (DataTemplate?)this.GetValue(ActionTemplateProperty);
        set => this.SetValue(ActionTemplateProperty, value);
    }

    /// <summary>Gets or sets the default action template. Null uses <see cref="ActionTemplate"/>.</summary>
    public DataTemplate? DefaultActionTemplate
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
        get => (DataTemplate?)this.GetValue(DefaultActionTemplateProperty);
        set => this.SetValue(DefaultActionTemplateProperty, value);
    }

    /// <summary>Gets or sets the Border style for the severity rail in the standard card template.</summary>
    public Style? SeverityIndicatorStyle
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
        get => (Style?)this.GetValue(SeverityIndicatorStyleProperty);
        set => this.SetValue(SeverityIndicatorStyleProperty, value);
    }

    internal Notification? ContentModel { get; private set; }

    /// <summary>Initializes a notification card on the current UI thread.</summary>
    public NotificationCard()
    {
        this.DefaultStyleKey = typeof(NotificationCard);
        this._actionGroup.Content = this._actionButtons;
        this.KeyDown += this.Card_KeyDown;
        this.AddHandler(PointerPressedEvent, new PointerEventHandler(this.Card_PointerPressed), true);
        this.ActualThemeChanged += (_, _) => this.UpdatePresentation(forceIcon: true);
        ElementLifetime.OnDetached(this, this.ClearPendingFocus);
    }

    /// <inheritdoc/>
    [WinRT.DynamicWindowsRuntimeCast(typeof(ContentPresenter))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ButtonBase))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(InfoBar))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(UIElement))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBlock))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Border))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    protected override void OnApplyTemplate()
    {
        this.UnhookTemplate();
        base.OnApplyTemplate();
        this._headerTitle = this.GetTemplateChild("PART_HeaderTitle") as TextBlock;
        this._headerInset = this.GetTemplateChild("PART_HeaderInset") as Border;
        this._headerIndicator = this.GetTemplateChild("PART_HeaderIndicator") as FrameworkElement;
        this._headerClose = this.GetTemplateChild("PART_HeaderClose") as FrameworkElement;
        this._actionsPresenter = this.GetTemplateChild("PART_ActionsPresenter") as ContentPresenter;
        this._customIconPresenter = this.GetTemplateChild("PART_CustomIcon") as ContentPresenter;
        this._closeButton = this.GetTemplateChild("PART_CloseButton") as ButtonBase;
        this._dismissAction = this.GetTemplateChild("PART_DismissAction") as ButtonBase;
        this._nativeNotice = this.GetTemplateChild("PART_NativeNotice") as InfoBar;
        this._surface = this.GetTemplateChild("PART_Surface") as UIElement;
        foreach (var button in this.DismissButtons())
        {
            button.Click += this.Dismiss_Click;
        }

        if (this._nativeNotice is not null)
        {
            this._nativeNotice.Closed += this.NativeNotice_Closed;
        }

        this._actionsPresenter?.Content = this._actionGroup;
        this.UpdatePresentation(forceIcon: true);
    }

    /// <inheritdoc/>
    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    protected override Size MeasureOverride(Size availableSize)
    {
        if (this._headerTitle is { } title && this._headerIndicator is { } indicator && this._headerClose is { } close)
        {
            // Measure one line without changing the wrapped title's layout.
            var line = this._headerLine ??= new TextBlock { MaxLines = 1 };
            line.FontFamily = title.FontFamily;
            line.FontSize = title.FontSize;
            line.FontWeight = title.FontWeight;
            line.IsTextScaleFactorEnabled = title.IsTextScaleFactorEnabled;
            line.LineHeight = title.LineHeight;
            line.LineStackingStrategy = title.LineStackingStrategy;
            line.TextLineBounds = title.TextLineBounds;
            line.Padding = title.Padding;
            line.Margin = title.Margin;
            line.Text = title.Text;
            line.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var height = Math.Max(line.DesiredSize.Height, (title.Parent as FrameworkElement)?.MinHeight ?? 0);
            if (this._closeButton is { Visibility: Visibility.Visible } button)
            {
                height = Math.Max(height, button.MinHeight);
            }

            if (this._headerInset is { } wrapper)
            {
                var inset = (height - line.DesiredSize.Height) / 2;
                wrapper.Padding = new Thickness(0, inset, 0, inset);
            }

            indicator.MinHeight = height;
            close.MinHeight = height;
        }

        return base.MeasureOverride(availableSize);
    }

    private IEnumerable<ButtonBase> DismissButtons()
    {
        return new[] { this._closeButton, this._dismissAction }.OfType<ButtonBase>();
    }

    private void UnhookTemplate()
    {
        this.SetDefaultButton(null);
        // A button moved between presenters may not receive another Loaded event.
        while (this._actionButtons.Children.Count > 0)
        {
            this.RemoveAction(this._actionButtons.Children.Count - 1);
        }

        foreach (var button in this.DismissButtons())
        {
            button.Click -= this.Dismiss_Click;
        }

        if (this._nativeNotice is not null)
        {
            this._nativeNotice.Closed -= this.NativeNotice_Closed;
        }

        this._actionsPresenter?.Content = null;
        this._surface?.Shadow = null;
    }

    private void NativeNotice_Closed(InfoBar sender, InfoBarClosedEventArgs args)
    {
        this.DismissRequested?.Invoke();
    }

    private static void Presentation_Changed(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var card = (NotificationCard)sender;
        card.UpdatePresentation(forceIcon: args.Property == IconForegroundProperty);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Control))]
    internal void ApplyCardStyle(Style? style)
    {
        if (style is null ? this.ReadLocalValue(StyleProperty) == DependencyProperty.UnsetValue : ReferenceEquals(this.Style, style))
        {
            return;
        }

        var focused = this.FocusedControl();
        var actionIndex = focused is null ? -1 : this._actionButtons.Children.IndexOf(focused);
        var dismissFocused = focused is not null && ReferenceEquals(focused, this.DismissTarget());
        this.ClearPendingFocus();
        if (style is null)
        {
            this.ClearValue(StyleProperty);
        }
        else
        {
            this.Style = style;
        }

        this.ApplyTemplate();
        if (dismissFocused)
        {
            this.RestoreFocus(this.DismissTarget());
        }
        else if (actionIndex >= 0 && actionIndex < this._actionButtons.Children.Count)
        {
            this.RestoreFocus((Control)this._actionButtons.Children[actionIndex]);
        }
    }

    private ButtonBase? DismissTarget()
    {
        return this.TemplateSettings.IsClosable
            ? this._closeButton ?? (this._nativeNotice as Themes.NotificationInfoBar)?.GetCloseButton()
            : this._dismissAction;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Control))]
    private Control? FocusedControl()
    {
        var current = this.XamlRoot is null ? null : FocusManager.GetFocusedElement(this.XamlRoot);
        return this._pendingFocus is not null && ReferenceEquals(current, this._focusFallback) ? this._pendingFocus : current as Control;
    }

    private void RestoreFocus(Control? target)
    {
        this.ClearPendingFocus();
        if (target is null || this.XamlRoot is null)
        {
            return;
        }

        this._pendingFocus = target;
        this._focusFallback = FocusManager.GetFocusedElement(this.XamlRoot);
        if (target.IsLoaded)
        {
            this.DispatcherQueue.TryEnqueue(this.RestorePendingFocus);
        }
        else
        {
            target.Loaded += this.FocusTarget_Loaded;
        }
    }

    private void FocusTarget_Loaded(object sender, RoutedEventArgs args)
    {
        this.DispatcherQueue.TryEnqueue(this.RestorePendingFocus);
    }

    private void RestorePendingFocus()
    {
        var target = this._pendingFocus;
        if (target is not { IsLoaded: true })
        {
            return;
        }

        var restore = this.IsLoaded && ReferenceEquals(FocusManager.GetFocusedElement(this.XamlRoot), this._focusFallback);
        this.ClearPendingFocus();
        if (restore)
        {
            target.Focus(FocusState.Programmatic);
        }
    }

    private void ClearPendingFocus()
    {
        if (this._pendingFocus is not null)
        {
            this._pendingFocus.Loaded -= this.FocusTarget_Loaded;
        }

        this._pendingFocus = null;
        this._focusFallback = null;
    }

    internal void Update(NotificationSnapshot snapshot, UIElement? shadowReceiver, Func<string, IconSource?>? iconFactory)
    {
        var previous = this.ContentModel;
        this._actionFailed = snapshot.ActionFailed;
        this.ContentModel = snapshot.Content;
        this._id = snapshot.Id;
        this.TemplateSettings.IsActionRunning = snapshot.IsActionRunning;
        var factoryChanged = !ReferenceEquals(this._iconFactory, iconFactory);
        this._iconFactory = iconFactory;
        if (!ReferenceEquals(this._shadowReceiver, shadowReceiver))
        {
            this._shadow.Receivers.Clear();
            if (shadowReceiver is not null)
            {
                this._shadow.Receivers.Add(shadowReceiver);
            }

            this._shadowReceiver = shadowReceiver;
        }

        this.UpdatePresentation(factoryChanged || previous?.IconKey != snapshot.Content.IconKey);
    }

    internal void AnnounceContent(Notification content)
    {
        var detail = content.Progress is null ? this.TemplateSettings.Message :
            this.TemplateSettings.ProgressLabel.Length > 0 ? this.TemplateSettings.ProgressLabel : this.TemplateSettings.BusyText;
        var peer = FrameworkElementAutomationPeer.FromElement(this) ?? FrameworkElementAutomationPeer.CreatePeerForElement(this);
        peer?.RaiseNotificationEvent(
            AutomationNotificationKind.Other,
            content.Severity is NotificationSeverity.Error or NotificationSeverity.Warning
                ? AutomationNotificationProcessing.ImportantMostRecent
                : AutomationNotificationProcessing.CurrentThenMostRecent,
            detail.Length == 0 ? content.Title : content.Title + Environment.NewLine + detail, "InAppNotification");
    }

    private void UpdatePresentation(bool forceIcon = false)
    {
        var settings = this.TemplateSettings;
        var content = this.ContentModel ?? EmptyNotification;
        settings.Title = content.Title;
        settings.Message = this._actionFailed ? this.Strings.ActionFailedMessage : content.Message;
        settings.Severity = content.Severity;
        settings.DismissLabel = content.DismissLabel ?? this.Strings.Dismiss;
        settings.DismissNotificationText = this.Strings.DismissNotification;
        settings.ProgressText = this.Strings.Progress;
        settings.BusyText = this.Strings.Busy;
        settings.ProgressValue = content.Progress?.Value ?? 0;
        settings.ProgressLabel = content.Progress?.Value is { } value
            ? this.Strings.FormatProgress(content.Message, value)
            : content.Message;
        if (forceIcon || this._iconTheme != this.ActualTheme || !ReferenceEquals(this._iconTint, this.IconForeground))
        {
            this._iconTheme = this.ActualTheme;
            this._iconTint = this.IconForeground;
            this._customIcon = content.IconKey is { } key ? this._iconFactory?.Invoke(key) : null;
            if (this._customIcon is { Foreground: null } source)
            {
                BindingOperations.SetBinding(
                    source, IconSource.ForegroundProperty,
                    new Binding { Source = this, Path = new PropertyPath(nameof(this.IconForeground)), Mode = BindingMode.OneWay });
            }

            settings.IconSource = this._customIcon;
            // Replace the element because clearing a retained IconSourceElement can fail in WinUI.
            IconSourceElement? icon = this._customIcon is null ? null : new IconSourceElement { IconSource = this._customIcon };
            if (icon is not null)
            {
                AutomationProperties.SetAccessibilityView(icon, AccessibilityView.Raw);
            }

            this._customIconPresenter?.Content = icon;
        }

        var custom = this._customIcon is not null;
        var dismissLink = this._dismissAction is not null
                          && (content.DismissLabel is not null || this._closeButton is null && this._nativeNotice is null);
        var useCloseButton = !dismissLink;
        var restoreDismiss = settings.IsClosable != useCloseButton
                             && this.DismissTarget() is { } currentDismiss
                             && ReferenceEquals(this.FocusedControl(), currentDismiss);
        settings.IsIndeterminate = content.Progress is { Value: null };
        settings.HasIcon = custom || content.Severity != NotificationSeverity.Neutral;
        settings.IsClosable = useCloseButton;
        var hasActions = content.Actions.Count > 0;
        var hasDetails = settings.Message.Length > 0 || content.Progress?.Value is not null || hasActions || dismissLink;
        settings.ContentSpacing = hasDetails ? this.DetailSpacing : 0;
        var iconState = settings.IsIndeterminate ? "Busy" : custom ? "CustomIcon" : settings.HasIcon ? "SeverityIcon" : "NoIcon";
        var progressState = content.Progress is null ? "NoProgress" : settings.IsIndeterminate ? "Indeterminate" : "Determinate";
        var showLabel = content.Progress is not null && (content.Message.Length > 0 || !settings.IsIndeterminate);
        var showIndicator = this.SeverityIndicatorStyle is not null && content.Severity != NotificationSeverity.Neutral;
        VisualStateManager.GoToState(this, iconState, false);
        VisualStateManager.GoToState(this, progressState, false);
        VisualStateManager.GoToState(this, showLabel ? "ProgressLabelVisible" : "ProgressLabelHidden", false);
        VisualStateManager.GoToState(this, showIndicator ? "IndicatorVisible" : "IndicatorHidden", false);
        VisualStateManager.GoToState(this, hasDetails ? "DetailsVisible" : "DetailsHidden", false);
        VisualStateManager.GoToState(this, content.Progress is null && settings.Message.Length > 0 ? "BodyVisible" : "BodyHidden", false);
        VisualStateManager.GoToState(this, hasActions ? "ActionsVisible" : "ActionsHidden", false);
        VisualStateManager.GoToState(this, hasActions || dismissLink ? "CommandsVisible" : "CommandsHidden", false);
        VisualStateManager.GoToState(this, dismissLink ? "DismissLink" : "DismissIcon", false);
        if (restoreDismiss)
        {
            this.RestoreFocus(this.DismissTarget());
        }

        var suffix = this._id.ToString("N");
        AutomationProperties.SetAutomationId(this, "Notification_" + suffix);
        if (this._closeButton is not null)
        {
            AutomationProperties.SetAutomationId(this._closeButton, "DismissNotification_" + suffix);
        }

        if (this._dismissAction is not null)
        {
            AutomationProperties.SetAutomationId(this._dismissAction, "DismissNotificationLink_" + suffix);
        }

        if (this._nativeNotice is Themes.NotificationInfoBar nativeNotice)
        {
            nativeNotice.UpdateCloseButton(settings);
        }

        this.UpdateActions(content, suffix);
        VisualStateManager.GoToState(this, "Severity" + content.Severity, false);
        VisualStateManager.GoToState(this, this._actionFailed ? "ActionFailed" : "ActionReady", false);
        this._surface?.Shadow = this._shadowReceiver is null ? null : this._shadow;
        this._surface?.Translation = this._shadowReceiver is null ? Vector3.Zero : new Vector3(0, 0, (float)this.ShadowDepth);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ButtonBase))]
    private void UpdateActions(Notification content, string suffix)
    {
        this._actionGroup.IsEnabled = !this.TemplateSettings.IsActionRunning;
        this._actionButtons.Style = this.ActionPanelStyle;
        this._actionButtons.Spacing = this.ActionSpacing;
        var children = this._actionButtons.Children;
        var count = this._actionsPresenter is null ? 0 : content.Actions.Count;
        ButtonBase? defaultButton = null;
        for (var index = 0; index < count; index++)
        {
            var action = content.Actions[index];
            var template = action.IsDefault ? this.DefaultActionTemplate ?? this.ActionTemplate : this.ActionTemplate;
            if (index == children.Count || !ReferenceEquals(template, this._actionTemplates[index]))
            {
                var replaceFocus = index < children.Count && ReferenceEquals(this.FocusedControl(), children[index]);
                if (index < children.Count)
                {
                    this.RemoveAction(index);
                }

                var visual = template?.LoadContent();
                var control = visual as ButtonBase ?? new Button { Content = visual };
                if (control.Name == "PART_InheritCardFontSize" && control.ReadLocalValue(FontSizeProperty) == DependencyProperty.UnsetValue)
                {
                    control.SetBinding(FontSizeProperty, new Binding { Source = this, Path = new PropertyPath(nameof(this.FontSize)) });
                }

                if (visual is null)
                {
                    control.SetBinding(ContentControl.ContentProperty, new Binding());
                }

                control.Click += this.Action_Click;
                this._actionTemplates.Insert(index, template);
                children.Insert(index, control);
                if (replaceFocus)
                {
                    this.RestoreFocus(control);
                }
            }

            var button = (ButtonBase)children[index];
            if (action.IsDefault)
            {
                defaultButton = button;
            }

            button.DataContext = action.Label;
            WinUIResourceStrings.SetDefaultAutomationName(button, action.Label);
            AutomationProperties.SetAutomationId(button, $"NotificationAction_{suffix}_{index}");
            AutomationProperties.SetHelpText(button, action.IsDefault ? this.Strings.DefaultAction : string.Empty);
        }

        while (children.Count > count)
        {
            this.RemoveAction(children.Count - 1);
        }

        this.SetDefaultButton(defaultButton);
    }

    private void SetDefaultButton(ButtonBase? button)
    {
        if (!ReferenceEquals(button, this._defaultButton))
        {
            if (this._defaultButton is { } previous)
            {
                previous.Loaded -= this.DefaultButton_Loaded;
                previous.Unloaded -= this.DefaultButton_Unloaded;
                previous.IsEnabledChanged -= this.DefaultButton_IsEnabledChanged;
                this._defaultVisibility.Clear();
            }

            this._defaultButton = button;
            if (button is not null)
            {
                button.Loaded += this.DefaultButton_Loaded;
                button.Unloaded += this.DefaultButton_Unloaded;
                button.IsEnabledChanged += this.DefaultButton_IsEnabledChanged;
                if (button.IsLoaded)
                {
                    this.WatchDefaultButton(button);
                }
            }
        }

        this.UpdateTabStop();
    }

    private void DefaultButton_Loaded(object sender, RoutedEventArgs args)
    {
        if (this._defaultButton is { } button)
        {
            this.WatchDefaultButton(button);
            this.UpdateTabStop();
        }
    }

    private void DefaultButton_Unloaded(object sender, RoutedEventArgs args)
    {
        if (this._defaultButton is { } button && ReferenceEquals(sender, button) && !ElementLifetime.IsConnected(button))
        {
            this._defaultVisibility.Clear();
            this.IsTabStop = false;
        }
    }

    private void WatchDefaultButton(ButtonBase button)
    {
        this._defaultVisibility.Watch(button, this, (_, _) => this.UpdateTabStop());
    }

    private void DefaultButton_IsEnabledChanged(object sender, DependencyPropertyChangedEventArgs args)
    {
        this.UpdateTabStop();
    }

    private void UpdateTabStop()
    {
        this.IsTabStop = this._defaultButton is { } button && this.IsActionAvailable(button);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(UIElement))]
    private bool IsActionAvailable(ButtonBase button)
    {
        if (this._actionsPresenter is null || this.TemplateSettings.IsActionRunning || !button.IsLoaded || !button.IsEnabled)
        {
            return false;
        }

        for (DependencyObject? element = button; element is not null; element = VisualTreeHelper.GetParent(element))
        {
            if (element is UIElement { Visibility: Visibility.Collapsed })
            {
                return false;
            }

            if (ReferenceEquals(element, this))
            {
                return true;
            }
        }

        return false;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ButtonBase))]
    private void RemoveAction(int index)
    {
        var button = (ButtonBase)this._actionButtons.Children[index];
        if (ReferenceEquals(button, this._pendingFocus))
        {
            this.ClearPendingFocus();
        }

        button.Click -= this.Action_Click;
        this._actionButtons.Children.RemoveAt(index);
        this._actionTemplates.RemoveAt(index);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ButtonBase))]
    private void Action_Click(object sender, RoutedEventArgs args)
    {
        this.TryInvokeAction(this._actionButtons.Children.IndexOf((ButtonBase)sender));
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ButtonBase))]
    private bool TryInvokeAction(int index)
    {
        if (this.ContentModel is not { } content
            || index < 0
            || index >= content.Actions.Count
            || index >= this._actionButtons.Children.Count
            || this._actionButtons.Children[index] is not ButtonBase button
            || !this.IsActionAvailable(button))
        {
            return false;
        }

        this.ActionRequested?.Invoke(content.Actions[index]);
        return true;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(DependencyObject))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ButtonBase))]
    private void Card_KeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.Key != VirtualKey.Enter || this.ContentModel is not { } content)
        {
            return;
        }

        for (var source = args.OriginalSource as DependencyObject;
             source is not null && !ReferenceEquals(source, this);
             source = VisualTreeHelper.GetParent(source))
        {
            if (source is ButtonBase)
            {
                return;
            }
        }

        for (var index = 0; index < content.Actions.Count; index++)
        {
            if (content.Actions[index].IsDefault)
            {
                args.Handled = this.TryInvokeAction(index);
                return;
            }
        }
    }

    private void Card_PointerPressed(object sender, PointerRoutedEventArgs args)
    {
        if (args.GetCurrentPoint(this).Properties.PointerUpdateKind != PointerUpdateKind.MiddleButtonPressed)
        {
            return;
        }

        args.Handled = true;
        this.DismissRequested?.Invoke();
    }

    private void Dismiss_Click(object sender, RoutedEventArgs args)
    {
        this.DismissRequested?.Invoke();
    }

    /// <inheritdoc/>
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new NotificationCardAutomationPeer(this);
    }

    private sealed partial class NotificationCardAutomationPeer : FrameworkElementAutomationPeer
    {
        private readonly NotificationCard _owner;

        internal NotificationCardAutomationPeer(NotificationCard owner)
            : base(owner)
        {
            this._owner = owner;
        }

        protected override string GetClassNameCore()
        {
            return nameof(NotificationCard);
        }

        protected override AutomationControlType GetAutomationControlTypeCore()
        {
            return AutomationControlType.Group;
        }

        protected override string GetNameCore()
        {
            var name = base.GetNameCore();
            if (!string.IsNullOrWhiteSpace(name))
            {
                return name;
            }

            return this._owner.ContentModel is { } content ? this._owner.Strings.GetNotificationName(content) : string.Empty;
        }
    }
}
