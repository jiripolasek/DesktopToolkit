// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using JPSoftworks.DesktopToolkit.Notifications;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI.ViewManagement;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Presents an attached notification session as an overlay within a bounded region.</summary>
/// <remarks>
/// Set Session on the UI thread. The host suspends presentation on unload. The owner disposes the session.
/// Place the host last in a bounded grid cell; it reports zero desired size so notifications do not resize underlying content.
/// The host pauses expiry while inactive, expanded, or interacting, and marshals session changes to its dispatcher.
/// Templates require PART_HostStack, PART_StackDeck, PART_Footer, PART_CardsPanel, PART_CardsViewport, and PART_StackToggle
/// with the declared types. Other declared parts support optional clipping, scroll-edge masking, and stack backplates.
/// </remarks>
[WinRT.GeneratedBindableCustomProperty(new[] { nameof(TemplateSettings) }, new Type[0])]
[TemplatePart(Name = "PART_HostStack", Type = typeof(Grid))]
[TemplatePart(Name = "PART_StackDeck", Type = typeof(FrameworkElement))]
[TemplatePart(Name = "PART_Footer", Type = typeof(FrameworkElement))]
[TemplatePart(Name = "PART_CardsPanel", Type = typeof(StackPanel))]
[TemplatePart(Name = "PART_CardsViewport", Type = typeof(ScrollViewer))]
[TemplatePart(Name = "PART_StackToggle", Type = typeof(ToggleButton))]
[TemplatePart(Name = "PART_HostClip", Type = typeof(RectangleGeometry))]
[TemplatePart(Name = "PART_ScrollSurface", Type = typeof(FrameworkElement))]
[TemplatePart(Name = "PART_ScrollFadeMask", Type = typeof(FrameworkElement))]
[TemplatePart(Name = "PART_BackplateDirection", Type = typeof(ScaleTransform))]
[TemplatePart(Name = "PART_PeekNear", Type = typeof(UIElement))]
[TemplatePart(Name = "PART_PeekFar", Type = typeof(UIElement))]
[TemplatePart(Name = "PART_PeekExpand", Type = typeof(ButtonBase))]
public sealed partial class NotificationHost : Control
{
    /// <summary>Occurs when the host observes a notification action failure.</summary>
    /// <remarks>
    /// Raised on the UI thread while the original session is still attached, even if the entry was replaced
    /// or closed during the callback. Only a failure on the current active revision produces retry feedback.
    /// Use <see cref="NotificationSnapshot.ActionFailed"/> on a fresh snapshot to decide what to display.
    /// </remarks>
    public event EventHandler<NotificationActionFailedEventArgs>? ActionFailed;

    /// <summary>Identifies the <see cref="Session"/> dependency property.</summary>
    public static readonly DependencyProperty SessionProperty = DependencyProperty.Register(
        nameof(Session), typeof(NotificationSession), typeof(NotificationHost), new PropertyMetadata(null, SessionProperty_Changed));

    /// <summary>Identifies the <see cref="Strings"/> dependency property.</summary>
    public static readonly DependencyProperty StringsProperty = DependencyProperty.Register(
        nameof(Strings), typeof(NotificationStrings), typeof(NotificationHost), new PropertyMetadata(null, Strings_Changed));

    /// <summary>Identifies the <see cref="IsWindowActive"/> dependency property.</summary>
    public static readonly DependencyProperty IsWindowActiveProperty = DependencyProperty.Register(
        nameof(IsWindowActive), typeof(bool), typeof(NotificationHost), new PropertyMetadata(true, WindowActive_Changed));

    /// <summary>Identifies the <see cref="ShadowReceiver"/> dependency property.</summary>
    public static readonly DependencyProperty ShadowReceiverProperty = DependencyProperty.Register(
        nameof(ShadowReceiver), typeof(UIElement), typeof(NotificationHost), new PropertyMetadata(null, Presentation_Changed));

    /// <summary>Identifies the <see cref="Position"/> dependency property.</summary>
    public static readonly DependencyProperty PositionProperty = DependencyProperty.Register(
        nameof(Position), typeof(NotificationPosition), typeof(NotificationHost),
        new PropertyMetadata(NotificationPosition.BottomRight, Position_Changed));

    /// <summary>Identifies the <see cref="CardSpacing"/> dependency property.</summary>
    public static readonly DependencyProperty CardSpacingProperty = DependencyProperty.Register(
        nameof(CardSpacing), typeof(double), typeof(NotificationHost), new PropertyMetadata(12d, Presentation_Changed));

    /// <summary>Identifies the <see cref="CardStyle"/> dependency property.</summary>
    public static readonly DependencyProperty CardStyleProperty = DependencyProperty.Register(
        nameof(CardStyle), typeof(Style), typeof(NotificationHost), new PropertyMetadata(null, Presentation_Changed));

    /// <summary>Identifies the <see cref="CardStyleSelector"/> dependency property.</summary>
    public static readonly DependencyProperty CardStyleSelectorProperty = DependencyProperty.Register(
        nameof(CardStyleSelector), typeof(StyleSelector), typeof(NotificationHost), new PropertyMetadata(null, Presentation_Changed));

    /// <summary>Identifies the <see cref="IsExpanded"/> dependency property.</summary>
    public static readonly DependencyProperty IsExpandedProperty = DependencyProperty.Register(
        nameof(IsExpanded), typeof(bool), typeof(NotificationHost), new PropertyMetadata(false, Expanded_Changed));

    /// <summary>Identifies the <see cref="HistoryTemplate"/> dependency property.</summary>
    public static readonly DependencyProperty HistoryTemplateProperty = DependencyProperty.Register(
        nameof(HistoryTemplate), typeof(DataTemplate), typeof(NotificationHost), new PropertyMetadata(null));

    /// <summary>Identifies the <see cref="HistoryItemTemplate"/> dependency property.</summary>
    public static readonly DependencyProperty HistoryItemTemplateProperty = DependencyProperty.Register(
        nameof(HistoryItemTemplate), typeof(DataTemplate), typeof(NotificationHost), new PropertyMetadata(null));

    /// <summary>Identifies the <see cref="HistoryFlyoutPresenterStyle"/> dependency property.</summary>
    public static readonly DependencyProperty HistoryFlyoutPresenterStyleProperty = DependencyProperty.Register(
        nameof(HistoryFlyoutPresenterStyle), typeof(Style), typeof(NotificationHost), new PropertyMetadata(null));

    private readonly Flyout _history = new();
    private readonly DispatcherQueue _dispatcherQueue;
    private readonly Dictionary<Guid, Card> _cards = [];
    private readonly Dictionary<Guid, Announcement> _announcements = [];
    private readonly NotificationVisibilityObserver _visibility = new();
    private readonly Dictionary<Guid, HistoryEntry> _historyRows = [];
    private readonly DispatcherQueueTimer _timer;
    private readonly Stopwatch _peekHover = new();
    private readonly UISettings _uiSettings = new();
    private ListView? _historyList;
    private ButtonBase? _historyDismissAll;
    private ButtonBase? _historyClear;
    private TextBlock? _historyEmpty;
    private TextBlock? _historyOmitted;
    private NotificationSession? _session;
    private Func<string, IconSource?>? _iconFactory;
    private int _renderQueued;
    private bool _isPresenting;
    private bool _initialSessionRenderPending;
    private (Binding? Binding, bool Expanded)? _userExpansion;
    private bool _scrollToFront;
    private bool _templateReady;
    private bool _isStackHovered;
    private WeakReference<Control>? _returnFocus;

    private RectangleGeometry? _hostClip;
    private ScaleTransform? _backplateDirection;
    private UIElement? _peekNear;
    private UIElement? _peekFar;
    private ButtonBase? _peekExpand;
    private Grid _hostStack = null!;
    private FrameworkElement _stackDeck = null!;
    private FrameworkElement _footer = null!;
    private StackPanel _cardsPanel = null!;
    private ScrollViewer _cardsViewport = null!;
    private ToggleButton _stackToggle = null!;

    /// <summary>Gets or sets the externally owned session presented by this host.</summary>
    /// <remarks>
    /// Set on the UI thread. Set to null to detach and clear the overlay. Replacing the session preserves its entries
    /// and running actions. Use one host per session so each notification has one presentation clock.
    /// </remarks>
    public NotificationSession? Session
    {
        get => (NotificationSession?)this.GetValue(SessionProperty);
        set => this.SetValue(SessionProperty, value);
    }

    /// <summary>Gets or sets localized notification text forwarded to generated cards.</summary>
    /// <remarks>An explicit value overrides card styles. Set to null to restore card styles and localized defaults.</remarks>
    [AllowNull]
    public NotificationStrings Strings
    {
        get => (NotificationStrings?)this.GetValue(StringsProperty) ?? NotificationStrings.Default;
        set => this.SetValue(StringsProperty, value);
    }

    /// <summary>Gets the per-host localized labels and counts for templates.</summary>
    public NotificationHostTemplateSettings TemplateSettings { get; } = new();

    /// <summary>Gets or sets the stack's anchor within the host bounds.</summary>
    /// <remarks>
    /// Defaults to <see cref="NotificationPosition.BottomRight"/>. Position is relative to the host, not the screen.
    /// </remarks>
    public NotificationPosition Position
    {
        get => (NotificationPosition)this.GetValue(PositionProperty);
        set => this.SetValue(PositionProperty, value);
    }

    private bool IsTop => this.Position is NotificationPosition.TopLeft or NotificationPosition.TopCenter or NotificationPosition.TopRight;

    /// <summary>Gets or sets the factory that resolves notification icon keys.</summary>
    /// <remarks>
    /// Assign this callback in code. The factory runs on the UI thread, including after theme changes. Return a fresh renderer-owned source per call,
    /// or null to use the severity default. Sources without an explicit foreground receive the card's neutral theme brush.
    /// </remarks>
    public Func<string, IconSource?>? IconFactory
    {
        get => this._iconFactory;
        set
        {
            this._iconFactory = value;
            this.RequestRender();
        }
    }

    /// <summary>Gets or sets the gap between generated cards, in effective pixels.</summary>
    /// <remarks>
    /// Defaults to 12 device-independent pixels. Application styles can override it.
    /// </remarks>
    public double CardSpacing
    {
        get => (double)this.GetValue(CardSpacingProperty);
        set => this.SetValue(CardSpacingProperty, value);
    }

    /// <summary>Gets or sets an optional explicit style for generated cards.</summary>
    /// <remarks>
    /// A <see langword="null"/> value leaves cards to normal implicit-style lookup. The host preserves existing cards
    /// when styles or templates change. Set the card background and action templates in this style.
    /// </remarks>
    public Style? CardStyle
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
        get => (Style?)this.GetValue(CardStyleProperty);
        set => this.SetValue(CardStyleProperty, value);
    }

    /// <summary>Gets or sets a selector that chooses the style for each notification.</summary>
    /// <remarks>
    /// The selector receives the current <see cref="Notification"/> and its <see cref="NotificationCard"/> container.
    /// Return a shared style or null to fall back to <see cref="CardStyle"/>. Selection runs on the UI thread.
    /// </remarks>
    public StyleSelector? CardStyleSelector
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(StyleSelector))]
        get => (StyleSelector?)this.GetValue(CardStyleSelectorProperty);
        set => this.SetValue(CardStyleSelectorProperty, value);
    }

    /// <summary>Gets or sets whether to expand the notification stack when more than two entries are active.</summary>
    /// <remarks>
    /// With fewer than three entries, an expansion request does not pause expiry.
    /// An explicit request, including a one-way x:Bind, survives a short stack.
    /// Attaching a session or returning to two or fewer entries resets user expansion and two-way Binding values.
    /// </remarks>
    public bool IsExpanded
    {
        get => (bool)this.GetValue(IsExpandedProperty);
        set => this.SetValue(IsExpandedProperty, value);
    }

    private bool IsStackExpanded => this.TemplateSettings.ActiveCount > 2 && (this._userExpansion?.Expanded ?? this.IsExpanded);

    private Binding? ExpansionBinding => this.GetBindingExpression(IsExpandedProperty)?.ParentBinding;

    /// <summary>Gets or sets the template for the optional history flyout.</summary>
    /// <remarks>
    /// Its root must be a FrameworkElement containing PART_HistoryList as a ListView. Optional ButtonBase parts
    /// PART_HistoryDismissAll and PART_HistoryClear dismiss active entries and clear closed entries respectively.
    /// PART_HistoryEmpty and PART_HistoryOmitted are optional TextBlock parts for empty and truncated history.
    /// The root data context is this host. The application supplies a command that calls <see cref="ShowHistory"/>.
    /// Template changes take effect when history is next opened.
    /// </remarks>
    public DataTemplate? HistoryTemplate
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
        get => (DataTemplate?)this.GetValue(HistoryTemplateProperty);
        set => this.SetValue(HistoryTemplateProperty, value);
    }

    /// <summary>Gets or sets the template for each history entry.</summary>
    /// <remarks>
    /// The root must be a FrameworkElement. Its data context is a <see cref="NotificationHistoryEntry"/>.
    /// Bind to its properties for custom content. Optional PART_HistoryTitle and PART_HistoryMessage text blocks
    /// receive localized text. PART_HistoryDismiss (ButtonBase) and PART_HistoryActions (Panel) opt into built-in commands.
    /// Generated buttons follow existing panel children. The host manages only the buttons it creates.
    /// Leave the dismissal button's content unset to use the entry's dismissal label or the localized default.
    /// Existing rows retain their template until history is reopened.
    /// </remarks>
    public DataTemplate? HistoryItemTemplate
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
        get => (DataTemplate?)this.GetValue(HistoryItemTemplateProperty);
        set => this.SetValue(HistoryItemTemplateProperty, value);
    }

    /// <summary>Gets or sets the style applied to the history flyout presenter the next time it opens.</summary>
    public Style? HistoryFlyoutPresenterStyle
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
        get => (Style?)this.GetValue(HistoryFlyoutPresenterStyleProperty);
        set => this.SetValue(HistoryFlyoutPresenterStyleProperty, value);
    }

    /// <summary>Gets or sets an optional element receiving shadows from card surfaces.</summary>
    /// <remarks>
    /// A <see langword="null"/> value disables those card shadows. The receiver must belong to the same XAML visual tree.
    /// </remarks>
    public UIElement? ShadowReceiver
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(UIElement))]
        get => (UIElement?)this.GetValue(ShadowReceiverProperty);
        set => this.SetValue(ShadowReceiverProperty, value);
    }

    /// <summary>Gets or sets whether the owning window is active.</summary>
    /// <remarks>
    /// Defaults to <see langword="true"/>. Update this from window activation events so expiry and stack-hover behavior
    /// are paused while the window is inactive.
    /// </remarks>
    public bool IsWindowActive
    {
        get => (bool)this.GetValue(IsWindowActiveProperty);
        set => this.SetValue(IsWindowActiveProperty, value);
    }

    /// <summary>Initializes an unattached notification host on the current UI thread.</summary>
    public NotificationHost()
    {
        this.DefaultStyleKey = typeof(NotificationHost);
        this._dispatcherQueue = this.DispatcherQueue;
        this.ActualThemeChanged += (_, _) => this.RequestRender();
        this.RegisterPropertyChangedCallback(PaddingProperty, (_, _) => this.UpdateBounds());
        this.GettingFocus += this.OnGettingFocus;
        WinUIResourceStrings.ObserveChanges(
            this, () =>
            {
                // Avoid querying WinUI on a detached host. Reload refreshes its retained cards.
                if (this._isPresenting)
                {
                    this.RefreshStrings();
                }
            });
        this._history.Closed += (_, _) =>
        {
            this.ResetPresentationSamples();
            this.ReleaseHistoryContent();
        };
        this.SizeChanged += (_, _) => this.UpdateBounds();
        this._timer = this._dispatcherQueue.CreateTimer();
        this._timer.Interval = TimeSpan.FromMilliseconds(200);
        ElementLifetime.Observe(this, this.StartWatching, this.OnUnloaded, this.OnLoaded);
        this.RefreshStrings();
    }

    private static void WindowActive_Changed(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var host = (NotificationHost)sender;
        if (!(bool)args.NewValue)
        {
            host._isStackHovered = false;
            host._peekHover.Reset();
        }

        host.UpdateStackFan();
        host.ResetPresentationSamples();
        host.RequestRender();
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Control))]
    private void OnGettingFocus(UIElement sender, GettingFocusEventArgs args)
    {
        if (args.OldFocusedElement is Control previous && !this.Contains(previous))
        {
            this._returnFocus = new WeakReference<Control>(previous);
        }
    }

    private void StartWatching()
    {
        this._isPresenting = true;
        this._timer.Tick += this.Tick;
        this._uiSettings.AnimationsEnabledChanged += this.AnimationsEnabled_Changed;
    }

    private void OnLoaded()
    {
        this._visibility.Watch(
            this, null, (_, _) =>
            {
                this.ResetPresentationSamples();
                this.RequestRender();
            });
        this.RefreshStrings();
        if (this._templateReady && this._scrollFadeResources.Count == 0)
        {
            this.InitializeScrollFade();
        }

        this.StartPresentation();
    }

    private void OnUnloaded()
    {
        this._isPresenting = false;
        this._visibility.Clear();
        this._timer.Tick -= this.Tick;
        this._uiSettings.AnimationsEnabledChanged -= this.AnimationsEnabled_Changed;
        this.StopPresentation();
        this._history.Hide();
        this.ClearScrollFade();
        this._isStackHovered = false;
    }

    /// <inheritdoc/>
    [WinRT.DynamicWindowsRuntimeCast(typeof(UIElement))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ButtonBase))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Grid))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(RectangleGeometry))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ScaleTransform))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ScrollViewer))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(StackPanel))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ToggleButton))]
    protected override void OnApplyTemplate()
    {
        var ordered = this._cards.Values.OrderBy(card => this._cardsPanel?.Children.IndexOf(card.View) ?? -1).ToArray();
        this._templateReady = false;
        this.UnhookTemplate();
        base.OnApplyTemplate();
        this._hostClip = this.GetTemplateChild("PART_HostClip") as RectangleGeometry;
        this._backplateDirection = this.GetTemplateChild("PART_BackplateDirection") as ScaleTransform;
        this._peekNear = this.GetTemplateChild("PART_PeekNear") as UIElement;
        this._peekFar = this.GetTemplateChild("PART_PeekFar") as UIElement;
        this._peekExpand = this.GetTemplateChild("PART_PeekExpand") as ButtonBase;
        this._hostStack = (this.GetTemplateChild("PART_HostStack") as Grid)!;
        this._stackDeck = (this.GetTemplateChild("PART_StackDeck") as FrameworkElement)!;
        this._footer = (this.GetTemplateChild("PART_Footer") as FrameworkElement)!;
        this._cardsPanel = (this.GetTemplateChild("PART_CardsPanel") as StackPanel)!;
        this._cardsViewport = (this.GetTemplateChild("PART_CardsViewport") as ScrollViewer)!;
        this._stackToggle = (this.GetTemplateChild("PART_StackToggle") as ToggleButton)!;
        if (this._hostStack is null
            || this._stackDeck is null
            || this._footer is null
            || this._cardsPanel is null
            || this._cardsViewport is null
            || this._stackToggle is null)
        {
            return;
        }

        this._templateReady = true;
        this._hostStack.Visibility = this.TemplateSettings.ActiveCount > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (this.IsLoaded)
        {
            this.InitializeScrollFade();
        }

        this._cardsViewport.SizeChanged += this.CardsViewport_SizeChanged;
        this._stackDeck.PointerEntered += this.StackDeck_PointerEntered;
        this._stackDeck.PointerExited += this.StackDeck_PointerExited;
        if (this._peekExpand is not null)
        {
            this._peekExpand.Click += this.PeekExpand_Click;
            this._peekExpand.PointerEntered += this.PeekExpand_PointerEntered;
            this._peekExpand.PointerExited += this.PeekExpand_PointerExited;
        }

        this._stackToggle.Click += this.StackToggle_Click;
        this._footer.SizeChanged += this.Footer_SizeChanged;
        foreach (var card in ordered)
        {
            this._cardsPanel.Children.Add(card.View);
        }

        this._stackToggle.IsChecked = this.IsStackExpanded;
        this._isStackHovered = false;
        this._peekHover.Reset();
        this.ResetPresentationSamples();
        this.UpdateBounds();
        this.RequestRender();
    }

    private void UnhookTemplate()
    {
        this.ClearScrollFade();
        if (this._cardsViewport is not null)
        {
            this._cardsViewport.SizeChanged -= this.CardsViewport_SizeChanged;
        }

        if (this._stackDeck is not null)
        {
            this._stackDeck.PointerEntered -= this.StackDeck_PointerEntered;
            this._stackDeck.PointerExited -= this.StackDeck_PointerExited;
        }

        if (this._peekExpand is not null)
        {
            this._peekExpand.Click -= this.PeekExpand_Click;
            this._peekExpand.PointerEntered -= this.PeekExpand_PointerEntered;
            this._peekExpand.PointerExited -= this.PeekExpand_PointerExited;
        }

        if (this._stackToggle is not null)
        {
            this._stackToggle.Click -= this.StackToggle_Click;
        }

        if (this._footer is not null)
        {
            this._footer.SizeChanged -= this.Footer_SizeChanged;
        }

        this._cardsPanel?.Children.Clear();
    }

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        // Replacing a template can arrange new parts without changing the host size.
        var arranged = base.ArrangeOverride(finalSize);
        this.UpdateBounds(finalSize);
        return arranged;
    }

    private void UpdateBounds()
    {
        this.UpdateBounds(new Size(this.ActualWidth, this.ActualHeight));
    }

    private void UpdateBounds(Size size)
    {
        if (!this._templateReady)
        {
            return;
        }

        this._hostStack.Width = Math.Max(0, Math.Min(this._hostStack.MaxWidth, size.Width - this.Padding.Left - this.Padding.Right));
        this._hostClip?.Rect = new Rect(0, 0, size.Width, size.Height);
        this.RequestRender();
    }

    private void StackDeck_PointerEntered(object sender, PointerRoutedEventArgs args)
    {
        this._isStackHovered = true;
        if (this.TemplateSettings.ActiveCount > 2)
        {
            this.ResetPresentationSamples();
        }

        this.UpdateStackFan();
    }

    private void StackDeck_PointerExited(object sender, PointerRoutedEventArgs args)
    {
        this._isStackHovered = false;
        this._peekHover.Reset();
        this.UpdateStackFan();
        this.RequestRender();
    }

    private void PeekExpand_Click(object sender, RoutedEventArgs args)
    {
        this.SetExpanded(true);
    }

    private void PeekExpand_PointerEntered(object sender, PointerRoutedEventArgs args)
    {
        // Layout changes after a manual collapse must not reopen the stack.
        if (!args.IsGenerated && this.IsWindowActive)
        {
            this._peekHover.Restart();
        }
    }

    private void PeekExpand_PointerExited(object sender, PointerRoutedEventArgs args)
    {
        this._peekHover.Reset();
    }

    private void StackToggle_Click(object sender, RoutedEventArgs args)
    {
        this.SetExpanded(this._stackToggle.IsChecked == true);
    }

    private void Footer_SizeChanged(object sender, SizeChangedEventArgs args)
    {
        this.RequestRender();
    }

    private void CardsViewport_SizeChanged(object sender, SizeChangedEventArgs args)
    {
        if (this.IsStackExpanded && args.NewSize.Height < args.PreviousSize.Height && HasFocus(this._cardsPanel))
        {
            KeepFocusVisible(this._cardsViewport, args.PreviousSize.Height);
        }
    }

    private static void Presentation_Changed(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((NotificationHost)sender).RequestRender();
    }

    private static void Expanded_Changed(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var host = (NotificationHost)sender;
        host._userExpansion = null;
        host._peekHover.Reset();
        host._scrollToFront = (bool)args.NewValue;
        host.ResetPresentationSamples();
        host.RequestRender();
    }

    /// <summary>Opens recent messages from an application-owned command.</summary>
    /// <remarks>
    /// Call on the UI thread with a loaded anchor in the host's window. The flyout may extend outside the host bounds.
    /// History requires a loaded host, an attached session, and a template with the required parts.
    /// </remarks>
    /// <param name="anchor">The element anchoring the history flyout.</param>
    /// <exception cref="ArgumentNullException">The anchor is null.</exception>
    /// <exception cref="ArgumentException">The anchor is unloaded or belongs to a different XAML root.</exception>
    public void ShowHistory(FrameworkElement anchor)
    {
        ArgumentNullException.ThrowIfNull(anchor);
        if (!this.IsLoaded || this._session is not { } session || this._history.IsOpen)
        {
            return;
        }

        if (!anchor.IsLoaded || anchor.XamlRoot != this.XamlRoot)
        {
            throw new ArgumentException("The history anchor must be loaded in the host's XAML root.", nameof(anchor));
        }

        if (this.BuildHistory(session))
        {
            this.ResetPresentationSamples();
            this._history.FlyoutPresenterStyle = this.HistoryFlyoutPresenterStyle;
            this._history.ShowAt(anchor);
        }
    }

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        // An overlay must not influence the size of the content beneath it.
        base.MeasureOverride(availableSize);
        return new Size(0, 0);
    }

    private static void Position_Changed(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var host = (NotificationHost)sender;
        if (!Enum.IsDefined((NotificationPosition)args.NewValue))
        {
            host.SetValue(PositionProperty, args.OldValue);
            throw new ArgumentOutOfRangeException(nameof(Position));
        }

        host._peekHover.Reset();
        host._isStackHovered = false;
        host.ResetPresentationSamples();
        host._scrollToFront = host.IsStackExpanded;
        host._history.Hide();
        host.RequestRender();
    }

    private static void SessionProperty_Changed(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var host = (NotificationHost)sender;
        var restoreFocus = host.IsLoaded
                           && (host._cards.Values.Any(card => HasFocus(card.View)) || host._stackToggle is { } toggle && HasFocus(toggle));
        host.StopPresentation();
        host._history.Hide();
        host.ReleaseHistoryContent();
        host._session = (NotificationSession?)args.NewValue;
        host._initialSessionRenderPending = host._session is not null;
        host.ResetExpansion();
        host._isStackHovered = false;
        if (restoreFocus)
        {
            host.RestorePreviousFocus();
        }

        host.ClearCards();
        if (host.IsLoaded)
        {
            host.StartPresentation();
        }
    }

    private void StartPresentation()
    {
        if (this._session is not null)
        {
            this._session.Changed -= this.Session_Changed;
            this._session.Changed += this.Session_Changed;
        }

        this.RequestRender();
    }

    private static void Strings_Changed(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((NotificationHost)sender).RefreshStrings();
    }

    private void RefreshStrings()
    {
        this.TemplateSettings.DismissText = this.Strings.Dismiss;
        this.TemplateSettings.DismissAllText = this.Strings.DismissAll;
        this.TemplateSettings.ClearHistoryText = this.Strings.ClearHistory;
        this.TemplateSettings.ExpandStackText = this.Strings.ExpandStack;
        this.RequestRender();
    }

    private void Session_Changed(object? sender, EventArgs args)
    {
        this.RequestRender();
    }

    private void RequestRender()
    {
        if (Interlocked.Exchange(ref this._renderQueued, 1) != 0)
        {
            return;
        }

        if (!this._dispatcherQueue.TryEnqueue(() =>
            {
                Interlocked.Exchange(ref this._renderQueued, 0);
                if (this._isPresenting && this.IsLoaded)
                {
                    var session = this._session;
                    var snapshot = this._history.IsOpen ? session?.GetSnapshot() : null;
                    this.Render(snapshot?.Active ?? session?.GetActive() ?? []);
                    if (snapshot is not null && this._history.IsOpen && ReferenceEquals(this._session, session))
                    {
                        this.UpdateHistory(snapshot);
                    }
                }
            }))
        {
            Interlocked.Exchange(ref this._renderQueued, 0);
        }
    }

    private void Render(IReadOnlyList<NotificationSnapshot> active)
    {
        var session = this._session;
        this.DiscardStaleExpansion();
        var wasExpanded = this.IsStackExpanded;
        this.TemplateSettings.ActiveCount = active.Count;
        this.TemplateSettings.CountText = active.Count.ToString(CultureInfo.CurrentCulture);
        if (!this._templateReady || active.Count == 0)
        {
            this._timer.Stop();
        }
        else if (!this._timer.IsRunning)
        {
            this._timer.Start();
        }

        if (!this._templateReady)
        {
            return;
        }

        var many = active.Count > 2;
        var focusedCard = this._cards.Values.FirstOrDefault(card => HasFocus(card.View));
        var removingFocusedCard = focusedCard is not null && !active.Any(item => item.Id == focusedCard.Id);
        // Move focus before WinUI picks a fallback when a focused element disappears.
        if (!many && (removingFocusedCard || HasFocus(this._stackToggle)))
        {
            this.RestorePreviousFocus();
        }

        this._hostStack.Visibility = active.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (!many)
        {
            this.ResetExpansion();
        }

        var expanded = this.IsStackExpanded;
        this._stackToggle.IsChecked = expanded;
        this._scrollToFront |= expanded && !wasExpanded;
        // Defer a resize under the pointer until keyboard navigation needs the toggle.
        var pointerOnly = this._isStackHovered && focusedCard is null;
        var showToggle = many && (expanded || this._footer.Visibility == Visibility.Visible || !pointerOnly);
        this._footer.Visibility = showToggle ? Visibility.Visible : Visibility.Collapsed;
        this._hostStack.RowSpacing = showToggle ? 4 : 0;
        var candidates = Enumerable.Reverse(active).OrderByDescending(item =>
            item.Content.Severity is NotificationSeverity.Error or NotificationSeverity.Warning).ToArray();
        var existing = this._cards.Values.OrderBy(card => this._cardsPanel.Children.IndexOf(card.View))
            .Select(card => active.FirstOrDefault(item => item.Id == card.Id)).OfType<NotificationSnapshot>().ToArray();
        NotificationSnapshot[] visible;
        if (expanded)
        {
            var ordered = this.IsTop ? candidates : Enumerable.Reverse(candidates);
            visible = this._scrollToFront ? ordered.ToArray() : existing.Concat(ordered).DistinctBy(item => item.Id).ToArray();
        }
        else
        {
            visible = this.SelectFrontCards(candidates, existing);
        }

        this._hostStack.HorizontalAlignment = this.Position switch
        {
            NotificationPosition.TopLeft or NotificationPosition.BottomLeft => HorizontalAlignment.Left,
            NotificationPosition.TopCenter or NotificationPosition.BottomCenter => HorizontalAlignment.Center,
            _ => HorizontalAlignment.Right
        };
        this._hostStack.VerticalAlignment = this.IsTop ? VerticalAlignment.Top : VerticalAlignment.Bottom;

        // Grow the stack and its toggle away from the anchored card.
        Grid.SetRow(this._stackDeck, this.IsTop ? 0 : 1);
        Grid.SetRow(this._footer, this.IsTop ? 1 : 0);
        this._cardsViewport.VerticalAnchorRatio = this.IsTop || expanded ? 0 : 1;
        this._backplateDirection?.ScaleY = this.IsTop ? -1 : 1;
        this._backplateDirection?.ScaleX = this._hostStack.HorizontalAlignment == HorizontalAlignment.Left ? -1 : 1;

        // Backplates represent a single stack and must never span the gap between two cards.
        var showPreview = showToggle && !expanded && visible.Length == 1;
        this._cardsPanel.Margin = new Thickness(8, showPreview && !this.IsTop ? 24 : 8, 8, showPreview && this.IsTop ? 24 : 8);
        this._peekNear?.Visibility = showPreview ? Visibility.Visible : Visibility.Collapsed;
        this._peekFar?.Visibility = showPreview ? Visibility.Visible : Visibility.Collapsed;
        this._peekExpand?.Visibility = showPreview ? Visibility.Visible : Visibility.Collapsed;
        if (!showPreview)
        {
            this._peekHover.Reset();
        }

        this.UpdateStackFan();
        this._stackToggle.Visibility = showToggle ? Visibility.Visible : Visibility.Collapsed;
        VisualStateManager.GoToState(this, (this.IsTop ? "Top" : "Bottom") + (expanded ? "Expanded" : "Collapsed"), false);
        WinUIResourceStrings.SetDefaultAutomationName(this._stackToggle, this.Strings.FormatStackName(expanded, active.Count));
        AutomationProperties.SetHelpText(this._stackToggle, expanded ? this.Strings.ExpandedStackHelp : this.Strings.CollapsedStackHelp);
        var availableHeight = this.ActualHeight
                              - this.Padding.Top
                              - this.Padding.Bottom
                              - (showToggle ? this._footer.ActualHeight + this._hostStack.RowSpacing : 0);

        // The scroll surface extends into the host padding to accommodate card shadows.
        var margin = this._scrollSurface?.Margin ?? default;
        var limit = expanded ? Math.Min(availableHeight, 480) : availableHeight;
        this._cardsViewport.MaxHeight = Math.Max(0, limit - margin.Top - margin.Bottom);
        this._cardsViewport.VerticalScrollMode = ScrollMode.Enabled;
        this._cardsViewport.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        if (showToggle && removingFocusedCard)
        {
            this._stackToggle.Focus(FocusState.Programmatic);
        }

        foreach (var id in this._cards.Keys.Except(visible.Select(item => item.Id)).ToArray())
        {
            this._cardsPanel.Children.Remove(this._cards[id].View);
            this._cards.Remove(id);
        }

        for (var index = 0; index < visible.Length; index++)
        {
            var item = visible[index];
            if (!this._cards.TryGetValue(item.Id, out var card))
            {
                card = this.CreateCard(item);
                this._cards.Add(item.Id, card);
            }

            var currentIndex = this._cardsPanel.Children.IndexOf(card.View);
            if (currentIndex > index && HasFocus(card.View))
            {
                // Reinsert preceding siblings later instead of detaching the focused card.
                for (var sibling = currentIndex - 1; sibling >= index; sibling--)
                {
                    this._cardsPanel.Children.RemoveAt(sibling);
                }
            }
            else if (currentIndex != index)
            {
                if (currentIndex >= 0)
                {
                    this._cardsPanel.Children.RemoveAt(currentIndex);
                }

                this._cardsPanel.Children.Insert(index, card.View);
            }

            card.View.ApplyCardStyle(this.CardStyleSelector?.SelectStyle(item.Content, card.View) ?? this.CardStyle);
            if (this.GetValue(StringsProperty) is NotificationStrings strings)
            {
                card.View.Strings = strings;
            }
            else
            {
                card.View.ClearValue(NotificationCard.StringsProperty);
            }

            if (!ReferenceEquals(card.View.ContentModel, item.Content)
                || card.View.TemplateSettings.IsActionRunning != item.IsActionRunning)
            {
                card.LastPresentationSample = null;
            }

            card.View.Update(item, this.ShadowReceiver, this._iconFactory);
            this.UpdateAnnouncement(card.View, item, expanded);
        }

        foreach (var id in this._announcements.Keys.Except(active.Select(item => item.Id)).ToArray())
        {
            this._announcements.Remove(id);
        }

        if (this._initialSessionRenderPending)
        {
            // Only unchanged entries in the initial backlog stay quiet on expansion.
            this._initialSessionRenderPending = false;
            foreach (var item in active)
            {
                if (!this._cards.ContainsKey(item.Id))
                {
                    this._announcements[item.Id] = new Announcement(item) { IsBacklog = true };
                }
            }
        }

        if (visible.Length > 0 && (this._scrollToFront || !expanded && !pointerOnly))
        {
            this._scrollToFront = false;
            var viewport = this._cardsViewport;
            this.DispatcherQueue.TryEnqueue(() =>
            {
                if (!this.IsLoaded
                    || !this._templateReady
                    || expanded != this.IsStackExpanded
                    || !ReferenceEquals(this._session, session)
                    || !ReferenceEquals(this._cardsViewport, viewport))
                {
                    return;
                }

                viewport.UpdateLayout();
                if (this._cards.Values.Any(card => HasFocus(card.View)))
                {
                    KeepFocusVisible(viewport);
                    return;
                }

                if ((!expanded && this._isStackHovered) || this._cards.Values.Any(card => card.IsPointerOver))
                {
                    return;
                }

                viewport.ChangeView(null, this.IsTop ? 0 : viewport.ScrollableHeight, null, true);
            });
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    private static void KeepFocusVisible(ScrollViewer viewport, double? previousHeight = null)
    {
        if (FocusManager.GetFocusedElement(viewport.XamlRoot) is not FrameworkElement focused
            || focused.ActualHeight > viewport.ActualHeight)
        {
            return;
        }

        var top = focused.TransformToVisual(viewport).TransformPoint(default).Y;
        // A user reviewing the stack may already have scrolled away from the focused control.
        if (previousHeight is { } height && (top < 0 || top + focused.ActualHeight > height))
        {
            return;
        }

        var offset = top - Math.Clamp(top, 0, viewport.ActualHeight - focused.ActualHeight);
        if (Math.Abs(offset) >= 1)
        {
            viewport.ChangeView(null, viewport.VerticalOffset + offset, null, true);
        }
    }

    private NotificationSnapshot[] SelectFrontCards(NotificationSnapshot[] ranked, NotificationSnapshot[] existing)
    {
        if (ranked.Length < 2)
        {
            return ranked;
        }

        var collapsed = ranked.Length > 2;
        var held = existing.FirstOrDefault(item => HasFocus(this._cards[item.Id].View))
                   ?? existing.FirstOrDefault(item => this._cards[item.Id].IsPointerOver);
        if (!collapsed && existing.Length == 1 && held is not null)
        {
            var incoming = ranked[0].Id == held.Id ? ranked[1] : ranked[0];
            return this.IsTop ? [held, incoming] : [incoming, held];
        }

        if (existing.Length is 1 or 2 && (held is not null || collapsed && this._isStackHovered))
        {
            // Moving a focused control between panel slots would remove it from the visual tree.
            return existing;
        }

        var primary = held ?? ranked[0];
        if (!CanExpire(primary) && Array.Find(ranked, CanExpire) is { } timed)
        {
            // Keep the timed card at the visible edge even if the persistent card fills the viewport.
            return this.IsTop ? [timed, primary] : [primary, timed];
        }

        if (collapsed)
        {
            return [primary];
        }

        return this.IsTop ? ranked : [ranked[1], ranked[0]];

        static bool CanExpire(NotificationSnapshot item)
        {
            return item is { IsActionRunning: false, Content: { Duration: not null, Progress: null } };
        }
    }

    private void RestorePreviousFocus()
    {
        if (this._returnFocus is { } reference
            && reference.TryGetTarget(out var target)
            && target.IsLoaded
            && target.XamlRoot == this.XamlRoot)
        {
            target.Focus(FocusState.Programmatic);
        }
    }

    private void UpdateStackFan()
    {
        if (!this._templateReady)
        {
            return;
        }

        var motionEnabled = this._uiSettings.AnimationsEnabled;
        var collapsed = this._peekNear?.Visibility == Visibility.Visible;
        var fanned = collapsed && this.IsWindowActive && this._isStackHovered;
        this._peekExpand?.Height = fanned ? 48 : 16;
        this._peekExpand?.VerticalAlignment = this.IsTop ? VerticalAlignment.Bottom : VerticalAlignment.Top;
        this._peekExpand?.Margin = new Thickness(0, fanned && !this.IsTop ? -32 : 0, 0, fanned && this.IsTop ? -32 : 0);
        VisualStateManager.GoToState(this, fanned ? "StackFanned" : collapsed ? "StackRest" : "StackInactive", motionEnabled);
    }

    private void ResetExpansion()
    {
        var userExpanded = this._userExpansion is { Binding: null, Expanded: true };
        this._userExpansion = null;
        this._scrollToFront = false;
        if (!this.IsExpanded)
        {
            return;
        }

        // Compiled bindings write through the setter and have no BindingExpression.
        var binding = this.ExpansionBinding;
        if (binding?.Mode == BindingMode.TwoWay || userExpanded && binding is null)
        {
            this.IsExpanded = false;
        }
    }

    private bool DiscardStaleExpansion()
    {
        // Removing or replacing a binding with the same value does not raise Expanded_Changed.
        if (this._userExpansion is not { } choice || ReferenceEquals(choice.Binding, this.ExpansionBinding))
        {
            return false;
        }

        this._userExpansion = null;
        this._scrollToFront = this.IsExpanded;
        this.ResetPresentationSamples();
        return true;
    }

    private void SetExpanded(bool expanded)
    {
        this._peekHover.Reset();
        var binding = this.ExpansionBinding;
        if (binding is null or { Mode: BindingMode.TwoWay })
        {
            this.IsExpanded = expanded;
            this._userExpansion = binding is null && expanded ? (null, true) : null;
        }
        else
        {
            // SetValue would detach a one-way binding.
            this._userExpansion = (binding, expanded);
            this.ResetPresentationSamples();
        }

        this._scrollToFront = expanded;
        this.RequestRender();
    }

    private void AnimationsEnabled_Changed(UISettings sender, UISettingsAnimationsEnabledChangedEventArgs args)
    {
        this.DispatcherQueue.TryEnqueue(() =>
        {
            if (this.IsLoaded)
            {
                this.UpdateStackFan();
            }
        });
    }

    private void UpdateAnnouncement(NotificationCard card, NotificationSnapshot item, bool expanded)
    {
        var previous = this._announcements.GetValueOrDefault(item.Id);
        if (previous is { IsBacklog: false } && previous.Matches(item))
        {
            return;
        }

        if (!this.IsVisibleInTree(card))
        {
            return;
        }

        if (expanded && previous is { IsBacklog: true } && previous.Matches(item))
        {
            previous.IsBacklog = false;
            return;
        }

        card.AnnounceContent(item.Content);
        this._announcements[item.Id] = new Announcement(item);
    }

    private Card CreateCard(NotificationSnapshot item)
    {
        var card = new Card(item.Id);
        card.View.DismissRequested += () => this._session?.Dismiss(card.Id);
        card.View.Loaded += (_, _) => this.RequestRender();
        card.View.EffectiveViewportChanged += (_, args) =>
        {
            card.Viewport = args.EffectiveViewport;
            if (!card.IntersectsViewport)
            {
                card.LastPresentationSample = null;
            }
        };
        ElementLifetime.OnDetached(
            card.View, () =>
            {
                // WinUI can reuse the same effective viewport after reload.
                card.IsPointerOver = false;
                card.LastPresentationSample = null;
            });
        card.View.PointerEntered += (_, _) =>
        {
            card.IsPointerOver = true;
            card.LastPresentationSample = null;
        };
        card.View.PointerExited += (_, _) =>
        {
            card.IsPointerOver = false;
            this.RequestRender();
        };
        card.View.GotFocus += (_, _) =>
        {
            card.LastPresentationSample = null;
            this.RequestRender();
        };
        card.View.LostFocus += (_, _) => this.RequestRender();
        card.View.ActionRequested += async action => await this.InvokeActionAsync(card.Id, action);
        return card;
    }

    private async Task InvokeActionAsync(Guid id, NotificationAction? expected)
    {
        if (this._session is not { } session || expected is null)
        {
            return;
        }

        try
        {
            await session.InvokeActionAsync(id, expected);
        }
        catch (Exception error)
        {
            Debug.WriteLine(error);
            if (ReferenceEquals(this._session, session))
            {
                this.ActionFailed?.Invoke(this, new NotificationActionFailedEventArgs(id, expected, error));
            }
        }
    }

    private void Tick(DispatcherQueueTimer sender, object args)
    {
        if (!this._templateReady)
        {
            this.ResetPresentationSamples();
            return;
        }

        if (this.DiscardStaleExpansion())
        {
            this.RequestRender();
            return;
        }

        if (this.IsWindowActive
            && this._peekExpand?.Visibility == Visibility.Visible
            && this._peekHover.IsRunning
            && this._peekHover.Elapsed >= TimeSpan.FromSeconds(1))
        {
            this.SetExpanded(true);
            return;
        }

        if (!this.IsWindowActive
            || this.IsStackExpanded
            || this._history.IsOpen
            || this._isStackHovered && this.TemplateSettings.ActiveCount > 2)
        {
            this.ResetPresentationSamples();
            return;
        }

        var now = Stopwatch.GetTimestamp();
        var presented = new Dictionary<Guid, (Notification Content, TimeSpan Elapsed)>();
        foreach (var card in this._cards.Values)
        {
            if (card.View.ContentModel is not { Duration: not null, Progress: null } content
                || card.View.TemplateSettings.IsActionRunning
                || card.IsPointerOver
                || HasFocus(card.View)
                || !card.IntersectsViewport
                || !this.IsVisibleInTree(card.View))
            {
                card.LastPresentationSample = null;
                continue;
            }

            if (card.LastPresentationSample is { } previous)
            {
                presented.Add(card.Id, (content, Stopwatch.GetElapsedTime(previous, now)));
            }

            card.LastPresentationSample = now;
        }

        if (presented.Count > 0)
        {
            this._session?.AdvancePresented(presented);
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(UIElement))]
    private bool IsVisibleInTree(NotificationCard card)
    {
        if (!card.IsLoaded || card.XamlRoot != this.XamlRoot)
        {
            return false;
        }

        for (DependencyObject? element = card; element is not null; element = VisualTreeHelper.GetParent(element))
        {
            if (element is UIElement { Visibility: Visibility.Collapsed })
            {
                return false;
            }
        }

        return true;
    }

    private void ResetPresentationSamples()
    {
        foreach (var card in this._cards.Values)
        {
            card.LastPresentationSample = null;
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(DependencyObject))]
    private static bool HasFocus(FrameworkElement element)
    {
        var focused = element.XamlRoot is null ? null : FocusManager.GetFocusedElement(element.XamlRoot) as DependencyObject;
        while (focused is not null)
        {
            if (ReferenceEquals(focused, element))
            {
                return true;
            }

            focused = VisualTreeHelper.GetParent(focused);
        }

        return false;
    }

    private bool Contains(DependencyObject element)
    {
        for (DependencyObject? current = element; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (ReferenceEquals(current, this))
            {
                return true;
            }
        }

        return false;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ButtonBase))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ListView))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBlock))]
    private bool BuildHistory(NotificationSession session)
    {
        this.ReleaseHistoryContent();
        if (this.HistoryTemplate?.LoadContent() is not FrameworkElement content
            || content.FindName("PART_HistoryList") is not ListView list)
        {
            return false;
        }

        content.DataContext = this;
        this._historyDismissAll = content.FindName("PART_HistoryDismissAll") as ButtonBase;
        if (this._historyDismissAll is { } dismissAll)
        {
            dismissAll.Click += (_, _) => this._session?.DismissAll();
        }

        this._historyClear = content.FindName("PART_HistoryClear") as ButtonBase;
        if (this._historyClear is { } clear)
        {
            clear.Click += (_, _) => this._session?.ClearHistory();
        }

        this._historyList = list;
        this._historyEmpty = content.FindName("PART_HistoryEmpty") as TextBlock;
        this._historyOmitted = content.FindName("PART_HistoryOmitted") as TextBlock;
        this._history.Content = content;
        this.UpdateHistory(session.GetSnapshot());
        return true;
    }

    private void UpdateHistory(NotificationSessionSnapshot snapshot)
    {
        if (this._historyList is not { } list)
        {
            return;
        }

        var retained = new HashSet<Guid>();
        foreach (var item in snapshot.Active.Reverse())
        {
            retained.Add(item.Id);
            this.UpdateHistoryEntry(item.Id, item.Content, null, item.IsActionRunning, item.ActionFailed);
        }

        foreach (var item in snapshot.History.Reverse())
        {
            retained.Add(item.Id);
            this.UpdateHistoryEntry(item.Id, item.Content, item.CloseReason, false, item.ActionFailed);
        }

        foreach (var id in this._historyRows.Keys.Except(retained).ToArray())
        {
            var entry = this._historyRows[id];
            var restoreFocus = HasFocus(entry.View);
            list.Items.Remove(entry.View);
            this._historyRows.Remove(id);
            if (restoreFocus)
            {
                list.Focus(FocusState.Programmatic);
            }
        }

        WinUIResourceStrings.SetDefaultAutomationName(list, this.Strings.FormatHistoryTitle(retained.Count));
        if (this._historyDismissAll is { } dismissAll)
        {
            if (snapshot.Active.Count == 0 && HasFocus(dismissAll))
            {
                list.Focus(FocusState.Programmatic);
            }

            dismissAll.IsEnabled = snapshot.Active.Count > 0;
        }

        if (this._historyClear is { } clear)
        {
            if (snapshot.History.Count == 0 && HasFocus(clear))
            {
                list.Focus(FocusState.Programmatic);
            }

            clear.IsEnabled = snapshot.History.Count > 0;
        }

        if (this._historyEmpty is { } empty)
        {
            empty.Text = this.Strings.HistoryEmpty;
            empty.Visibility = retained.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        if (this._historyOmitted is not null)
        {
            this._historyOmitted.Text = this.Strings.FormatHistoryOmitted(snapshot.OmittedCount);
            this._historyOmitted.Visibility = snapshot.OmittedCount > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Button))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ButtonBase))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Control))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Panel))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBlock))]
    private void UpdateHistoryEntry(Guid id, Notification notification, NotificationCloseReason? reason, bool running, bool failed)
    {
        var list = this._historyList!;
        if (!this._historyRows.TryGetValue(id, out var entry))
        {
            if (this.HistoryItemTemplate?.LoadContent() is not FrameworkElement row)
            {
                return;
            }

            var model = new NotificationHistoryEntry(id);
            model.Update(notification, reason, running, failed, this.Strings);
            row.DataContext = model;
            AutomationProperties.SetAutomationId(row, $"HistoryNotification_{id:N}");
            var dismiss = row.FindName("PART_HistoryDismiss") as ButtonBase;
            if (dismiss is not null)
            {
                AutomationProperties.SetAutomationId(dismiss, "DismissNotification_" + id.ToString("N"));
                dismiss.Click += (_, _) => this._session?.Dismiss(id);
            }

            entry = new HistoryEntry(
                row, model, row.FindName("PART_HistoryTitle") as TextBlock, row.FindName("PART_HistoryMessage") as TextBlock, dismiss,
                row.FindName("PART_HistoryActions") as Panel,
                dismiss is not null
                && dismiss.ReadLocalValue(ContentControl.ContentProperty) == DependencyProperty.UnsetValue
                && dismiss.Content is null);
            this._historyRows.Add(id, entry);
            // Keep existing rows in place while reading. New arrivals append until the next opening.
            list.Items.Add(row);
        }
        else
        {
            entry.Model.Update(notification, reason, running, failed, this.Strings);
        }

        if (entry.Title is { } title)
        {
            title.Text = entry.Model.DisplayTitle;
        }

        if (entry.Message is { } message)
        {
            message.Text = entry.Model.DisplayMessage;
        }

        var active = entry.Model.IsActive;
        var restoreFocus = false;
        if (entry.Dismiss is { } dismissButton)
        {
            restoreFocus = !active && HasFocus(dismissButton);
            if (entry.UseDismissLabel)
            {
                dismissButton.Content = notification.DismissLabel ?? this.TemplateSettings.DismissText;
            }

            dismissButton.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
        }

        if (entry.Actions is not { } actions)
        {
            if (restoreFocus)
            {
                FocusHistoryItem(list, entry.View);
            }

            return;
        }

        var buttons = entry.ActionButtons;
        var count = active ? notification.Actions.Count : 0;
        for (var index = 0; index < count; index++)
        {
            if (index == buttons.Count)
            {
                var button = new Button();
                button.Click += async (_, _) =>
                {
                    var action = (NotificationAction)button.Tag;
                    if (action.DismissOnSuccess)
                    {
                        this._history.Hide();
                    }

                    await this.InvokeActionAsync(id, action);
                };
                buttons.Add(button);
                actions.Children.Add(button);
            }

            var invoke = buttons[index];
            restoreFocus |= running && HasFocus(invoke);
            invoke.Content = notification.Actions[index].Label;
            invoke.Tag = notification.Actions[index];
            invoke.IsEnabled = !running;
            AutomationProperties.SetAutomationId(invoke, $"HistoryAction_{id:N}_{index}");
        }

        while (buttons.Count > count)
        {
            var button = buttons[^1];
            restoreFocus |= HasFocus(button);
            actions.Children.Remove(button);
            buttons.RemoveAt(buttons.Count - 1);
        }

        if (restoreFocus)
        {
            if (!active || entry.Dismiss?.Focus(FocusState.Programmatic) != true)
            {
                FocusHistoryItem(list, entry.View);
            }
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Control))]
    private static void FocusHistoryItem(ListView list, FrameworkElement row)
    {
        var target = list.ContainerFromItem(row) as Control ?? list;
        target.Focus(FocusState.Programmatic);
    }

    private void ClearCards()
    {
        this._cardsPanel?.Children.Clear();
        this._cards.Clear();
        this._announcements.Clear();
        this._hostStack?.Visibility = Visibility.Collapsed;
        this.TemplateSettings.ActiveCount = 0;
        this.TemplateSettings.CountText = string.Empty;
    }

    private void ReleaseHistoryContent()
    {
        this._history.Content = null;
        this._historyList = null;
        this._historyDismissAll = null;
        this._historyClear = null;
        this._historyEmpty = null;
        this._historyOmitted = null;
        this._historyRows.Clear();
    }

    private void StopPresentation()
    {
        this._timer.Stop();
        this.ResetPresentationSamples();
        this._peekHover.Reset();
        if (this._session is not null)
        {
            this._session.Changed -= this.Session_Changed;
        }
    }

    private sealed record HistoryEntry(
        FrameworkElement View,
        NotificationHistoryEntry Model,
        TextBlock? Title,
        TextBlock? Message,
        ButtonBase? Dismiss,
        Panel? Actions,
        bool UseDismissLabel)
    {
        public List<Button> ActionButtons { get; } = [];
    }

    private sealed class Announcement(NotificationSnapshot item)
    {
        private readonly string _title = item.Content.Title;
        private readonly NotificationSeverity _severity = item.Content.Severity;
        private readonly string? _message = item.Content.Progress is null ? item.Content.Message : null;

        // Each failed attempt creates new content. Avoid retaining its action callbacks after replacement.
        private readonly WeakReference<Notification>? _failure = item.ActionFailed ? new(item.Content) : null;

        internal bool IsBacklog { get; set; }

        internal bool Matches(NotificationSnapshot current)
        {
            return this._title == current.Content.Title
                   && this._severity == current.Content.Severity
                   && this._message == (current.Content.Progress is null ? current.Content.Message : null)
                   && (current.ActionFailed
                       ? this._failure is not null && this._failure.TryGetTarget(out var failed) && ReferenceEquals(failed, current.Content)
                       : this._failure is null);
        }
    }

    private sealed class Card
    {
        internal Guid Id { get; }

        internal NotificationCard View { get; } = new();

        internal bool IsPointerOver { get; set; }

        internal Rect Viewport { get; set; }

        internal long? LastPresentationSample { get; set; }

        internal bool IntersectsViewport =>
            this.Viewport.Width > 0
            && this.Viewport.Height > 0
            && this.View.ActualWidth > 0
            && this.View.ActualHeight > 0
            && this.Viewport.Right > 0
            && this.Viewport.Bottom > 0
            && this.Viewport.Left < this.View.ActualWidth
            && this.Viewport.Top < this.View.ActualHeight;

        internal Card(Guid id)
        {
            this.Id = id;
        }
    }
}
