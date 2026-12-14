// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.Specialized;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Shows a hierarchical trail with optional root and child menus and automatic ancestor overflow.</summary>
[TemplatePart(Name = "PART_Trail", Type = typeof(StackPanel))]
[TemplatePart(Name = "PART_Viewport", Type = typeof(FrameworkElement))]
[TemplatePart(Name = "PART_RootButton", Type = typeof(Button))]
[TemplatePart(Name = "PART_OverflowButton", Type = typeof(Button))]
public sealed partial class BreadcrumbsBar : Control, INavigationDisplayContent<UIElement, FlyoutBase>
{
    /// <summary>Occurs when a location is invoked. The caller owns updating the trail.</summary>
    public event EventHandler<BreadcrumbItemInvokedEventArgs>? ItemInvoked;

    /// <summary>Occurs before a menu opens. Supply a flyout synchronously to bypass the default menu and provider.</summary>
    public event EventHandler<BreadcrumbMenuOpeningEventArgs>? MenuOpening
    {
        add
        {
            var hadMenus = this.HasMenuSource;
            this._menuOpening += value;
            if (!hadMenus && this.HasMenuSource)
            {
                this.RebuildTrail();
            }
        }
        remove
        {
            var hadMenus = this.HasMenuSource;
            this._menuOpening -= value;
            if (hadMenus && !this.HasMenuSource)
            {
                this.RebuildTrail();
            }
        }
    }

    /// <summary>Occurs when the current request for menu entries fails.</summary>
    public event EventHandler<Exception>? ChildrenLoadFailed;

    /// <summary>Identifies the <see cref="ItemsSource"/> dependency property.</summary>
    public static readonly DependencyProperty ItemsSourceProperty = DependencyProperty.Register(
        nameof(ItemsSource), typeof(object), typeof(BreadcrumbsBar),
        new PropertyMetadata(null, (sender, _) => ((BreadcrumbsBar)sender).OnItemsSourceChanged()));

    /// <summary>Identifies the <see cref="ItemTemplate"/> dependency property.</summary>
    public static readonly DependencyProperty ItemTemplateProperty = DependencyProperty.Register(
        nameof(ItemTemplate), typeof(DataTemplate), typeof(BreadcrumbsBar),
        new PropertyMetadata(null, (sender, _) => ((BreadcrumbsBar)sender).RebuildTrail()));

    /// <summary>Identifies the <see cref="IsRootMenuVisible"/> dependency property.</summary>
    public static readonly DependencyProperty IsRootMenuVisibleProperty = DependencyProperty.Register(
        nameof(IsRootMenuVisible), typeof(bool), typeof(BreadcrumbsBar),
        new PropertyMetadata(false, (sender, _) => ((BreadcrumbsBar)sender).RebuildTrail()));

    /// <summary>Identifies the <see cref="AreMenusWindowed"/> dependency property.</summary>
    public static readonly DependencyProperty AreMenusWindowedProperty = DependencyProperty.Register(
        nameof(AreMenusWindowed), typeof(bool), typeof(BreadcrumbsBar),
        new PropertyMetadata(false, (sender, _) => ((BreadcrumbsBar)sender).CloseMenu()));

    /// <summary>Identifies the <see cref="ItemButtonStyle"/> dependency property.</summary>
    public static readonly DependencyProperty ItemButtonStyleProperty = DependencyProperty.Register(
        nameof(ItemButtonStyle), typeof(Style), typeof(BreadcrumbsBar),
        new PropertyMetadata(null, (sender, _) => ((BreadcrumbsBar)sender).RebuildTrail()));

    /// <summary>Identifies the <see cref="MenuButtonStyle"/> dependency property.</summary>
    public static readonly DependencyProperty MenuButtonStyleProperty = DependencyProperty.Register(
        nameof(MenuButtonStyle), typeof(Style), typeof(BreadcrumbsBar), new PropertyMetadata(null, OnMenuButtonStyleChanged));

    /// <summary>Identifies the <see cref="Strings"/> dependency property.</summary>
    public static readonly DependencyProperty StringsProperty = DependencyProperty.Register(
        nameof(Strings), typeof(BreadcrumbsBarStrings), typeof(BreadcrumbsBar),
        new PropertyMetadata(null, (sender, _) => ((BreadcrumbsBar)sender).UpdateStrings()));

    private static readonly DependencyProperty SharedMenuProperty = DependencyProperty.RegisterAttached(
        "SharedMenu", typeof(object), typeof(BreadcrumbsBar), new PropertyMetadata(null));

    private readonly List<BreadcrumbSegment> _segments = [];
    private INotifyCollectionChanged? _observedSource;
    private StackPanel? _trail;
    private FrameworkElement? _viewport;
    private Button? _rootButton;
    private Button? _overflowButton;
    private Button? _overflowFocusTarget;
    private int _firstVisible;
    private MenuSession? _menu;
    private EventHandler<BreadcrumbMenuOpeningEventArgs>? _menuOpening;
    private BreadcrumbMenuOpeningEventArgs? _openingMenu;
    private CancellationTokenSource? _childrenRequest;
    private Func<BreadcrumbItem?, CancellationToken, Task<IReadOnlyList<BreadcrumbItem>>>? _childrenProvider;

    private bool HasMenuSource => this.ChildrenProvider is not null || this._menuOpening is not null;

    /// <summary>Gets or sets the trail, ordered from root to the current location.</summary>
    public IEnumerable<BreadcrumbItem>? ItemsSource
    {
        get => (IEnumerable<BreadcrumbItem>?)this.GetValue(ItemsSourceProperty);
        set => this.SetValue(ItemsSourceProperty, value);
    }

    /// <summary>Gets or sets the template for a trail segment's <see cref="BreadcrumbItem"/> content.</summary>
    public DataTemplate? ItemTemplate
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
        get => (DataTemplate?)this.GetValue(ItemTemplateProperty);
        set => this.SetValue(ItemTemplateProperty, value);
    }

    /// <summary>Gets or sets whether to show the root menu when a children provider or menu handler is configured.</summary>
    public bool IsRootMenuVisible
    {
        get => (bool)this.GetValue(IsRootMenuVisibleProperty);
        set => this.SetValue(IsRootMenuVisibleProperty, value);
    }

    /// <summary>Gets or sets whether the default searchable menus can open outside the app window.</summary>
    public bool AreMenusWindowed
    {
        get => (bool)this.GetValue(AreMenusWindowedProperty);
        set => this.SetValue(AreMenusWindowedProperty, value);
    }

    /// <summary>Gets or sets the style applied to the buttons that invoke trail locations.</summary>
    public Style? ItemButtonStyle
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
        get => (Style?)this.GetValue(ItemButtonStyleProperty);
        set => this.SetValue(ItemButtonStyleProperty, value);
    }

    /// <summary>Gets or sets the style applied to root, child, and overflow menu buttons.</summary>
    public Style? MenuButtonStyle
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
        get => (Style?)this.GetValue(MenuButtonStyleProperty);
        set => this.SetValue(MenuButtonStyleProperty, value);
    }

    /// <summary>Gets or sets labels for this instance. Clearing the property restores toolkit resources.</summary>
    public BreadcrumbsBarStrings Strings
    {
        get => (BreadcrumbsBarStrings?)this.GetValue(StringsProperty) ?? BreadcrumbsBarStrings.Default;
        set => this.SetValue(StringsProperty, value);
    }

    /// <summary>Gets or sets the asynchronous child provider. A null parent requests root locations.</summary>
    public Func<BreadcrumbItem?, CancellationToken, Task<IReadOnlyList<BreadcrumbItem>>>? ChildrenProvider
    {
        get => this._childrenProvider;
        set
        {
            this._childrenProvider = value;
            this.RebuildTrail();
        }
    }

    /// <summary>Initializes a breadcrumb bar.</summary>
    public BreadcrumbsBar()
    {
        this.DefaultStyleKey = typeof(BreadcrumbsBar);
        this.Loaded += this.OnLoaded;
        this.Unloaded += this.OnUnloaded;
        this.PreviewKeyDown += this.OnPreviewKeyDown;
        this.RegisterPropertyChangedCallback(FlowDirectionProperty, (_, _) => this.RebuildTrail());
        this.RegisterPropertyChangedCallback(
            IsEnabledProperty, (_, _) =>
            {
                if (!this.IsEnabled)
                {
                    this.InvalidateMenu();
                }
            });
        WinUIResourceStrings.ObserveChanges(this, this.UpdateStrings);
    }

    bool INavigationDisplayContent<UIElement, FlyoutBase>.TryDismissMenu()
    {
        return this.CloseMenu();
    }

    FlyoutBase? INavigationDisplayContent<UIElement, FlyoutBase>.OpenMenu => this._menu?.Flyout;

    UIElement? INavigationDisplayContent<UIElement, FlyoutBase>.LastNavigationTarget =>
        this.GetNavigationButtons().LastOrDefault();

    /// <summary>Rereads a source that does not report collection changes.</summary>
    public void Refresh()
    {
        this.RebuildTrail();
    }

    /// <summary>Requests dismissal and cancels pending child loading. A supplied flyout can cancel dismissal.</summary>
    public void DismissMenu()
    {
        this.CloseMenu();
    }

    /// <inheritdoc />
    [WinRT.DynamicWindowsRuntimeCast(typeof(StackPanel))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Button))]
    protected override void OnApplyTemplate()
    {
        this.CloseMenu(detach: true);
        if (this._viewport is { } oldViewport)
        {
            oldViewport.SizeChanged -= this.OnViewportSizeChanged;
        }

        if (this._rootButton is { } oldRoot)
        {
            oldRoot.Click -= this.OnRootClick;
        }

        if (this._overflowButton is { } oldOverflow)
        {
            oldOverflow.Click -= this.OnOverflowClick;
            oldOverflow.LostFocus -= this.OnOverflowLostFocus;
        }

        this._trail?.Children.Clear();
        this._overflowFocusTarget = null;
        this._segments.Clear();
        this._firstVisible = 0;
        base.OnApplyTemplate();
        this._trail = this.GetTemplateChild("PART_Trail") as StackPanel;
        this._viewport = this.GetTemplateChild("PART_Viewport") as FrameworkElement;
        this._rootButton = this.GetTemplateChild("PART_RootButton") as Button;
        this._overflowButton = this.GetTemplateChild("PART_OverflowButton") as Button;

        if (this._viewport is { } viewport)
        {
            viewport.SizeChanged += this.OnViewportSizeChanged;
        }

        if (this._rootButton is { } rootButton)
        {
            rootButton.Click += this.OnRootClick;
        }

        if (this._overflowButton is { } overflowButton)
        {
            overflowButton.Click += this.OnOverflowClick;
            overflowButton.LostFocus += this.OnOverflowLostFocus;
        }

        this.RebuildTrail();
    }

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        this.OnItemsSourceChanged();
    }

    private static void OnMenuButtonStyleChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var bar = (BreadcrumbsBar)sender;
        bar.RebuildTrail();
        bar.DispatcherQueue.TryEnqueue(bar.UpdateOverflow);
    }

    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        if (ElementLifetime.IsConnected(this))
        {
            return;
        }

        this.CloseMenu(detach: true);
        this.ObserveSource(null);
    }

    private void OnItemsSourceChanged()
    {
        this.ObserveSource(this.IsLoaded ? this.ItemsSource as INotifyCollectionChanged : null);
        this.RebuildTrail();
    }

    private void ObserveSource(INotifyCollectionChanged? source)
    {
        if (ReferenceEquals(this._observedSource, source))
        {
            return;
        }

        if (this._observedSource is { } previous)
        {
            previous.CollectionChanged -= this.OnCollectionChanged;
        }

        this._observedSource = source;
        if (source is not null)
        {
            source.CollectionChanged += this.OnCollectionChanged;
        }
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        this.RebuildTrail();
    }

    private void RebuildTrail()
    {
        this.InvalidateMenu();
        if (this._trail is not { } trail)
        {
            return;
        }

        var focused = this.XamlRoot is { } root ? FocusManager.GetFocusedElement(root) : null;
        var priorIndex = this._segments.FindIndex(segment => segment.OwnsButton(focused));
        var hadRootFocus = this._rootButton is not null && ReferenceEquals(this._rootButton, focused);

        if (this._rootButton is { } rootButton)
        {
            rootButton.Visibility = this.IsRootMenuVisible && this.HasMenuSource ? Visibility.Visible : Visibility.Collapsed;
        }

        var items = this.ItemsSource?.ToArray() ?? [];
        var shared = 0;
        while (shared < this._segments.Count && shared < items.Length)
        {
            var segment = this._segments[shared];
            var item = items[shared];
            if (!ReferenceEquals(segment.Item, item) && (item.Key is null || !Equals(segment.Item.Key, item.Key)))
            {
                break;
            }

            segment.UpdateItem(item);
            shared++;
        }

        while (this._segments.Count > shared)
        {
            var index = this._segments.Count - 1;
            if (this._segments[index].OwnsButton(this._overflowFocusTarget))
            {
                this._overflowFocusTarget = null;
            }

            trail.Children.RemoveAt(index);
            this._segments.RemoveAt(index);
        }

        for (var index = shared; index < items.Length; index++)
        {
            var segment = this.CreateSegment(items[index], index);
            trail.Children.Add(segment);
            this._segments.Add(segment);
        }

        for (var index = 0; index < this._segments.Count; index++)
        {
            var segment = this._segments[index];
            var hasMenu = segment.Item.HasChildren is bool enabled ? enabled && this.HasMenuSource : this.ChildrenProvider is not null;
            segment.UpdatePresentation(
                this.ItemTemplate, this.ItemButtonStyle, this.MenuButtonStyle, hasMenu, index < this._segments.Count - 1,
                this.FlowDirection);
        }

        this.UpdateStrings();
        this.UpdateOverflow();
        if (priorIndex >= shared && this._segments.Count > 0)
        {
            var next = Math.Clamp(priorIndex, this._firstVisible, this._segments.Count - 1);
            this._segments[next].LocationButton?.Focus(FocusState.Programmatic);
        }
        else if (hadRootFocus && this._rootButton?.Visibility == Visibility.Collapsed && this._segments.Count > 0)
        {
            this._segments[this._firstVisible].LocationButton?.Focus(FocusState.Programmatic);
        }
    }

    private BreadcrumbSegment CreateSegment(BreadcrumbItem item, int index)
    {
        var segment = new BreadcrumbSegment(item, index);
        segment.LocationInvoked += (_, _) => this.RaiseItemInvoked(new(segment.Item, BreadcrumbInvocationSource.Trail, index));
        segment.ChildrenInvoked += async (_, _) =>
        {
            if (segment.ChildrenButton is { } anchor)
            {
                await this.OpenMenuAsync(anchor, BreadcrumbInvocationSource.Children, segment, index);
            }
        };
        return segment;
    }

    private void OnViewportSizeChanged(object sender, SizeChangedEventArgs args)
    {
        this.UpdateOverflow();
    }

    private void UpdateStrings()
    {
        var strings = this.Strings;
        if (this._rootButton is { } root)
        {
            NavigationVisuals.SetButtonLabel(root, strings.RootLocations);
        }

        if (this._overflowButton is { } overflow)
        {
            NavigationVisuals.SetButtonLabel(overflow, strings.HiddenAncestors);
        }

        for (var index = 0; index < this._segments.Count; index++)
        {
            this._segments[index].UpdateStrings(strings, index == this._segments.Count - 1);
        }

        if (this._menu is { } menu)
        {
            this.UpdateMenuStrings(menu);
        }
    }

    private void OnOverflowLostFocus(object sender, RoutedEventArgs args)
    {
        this._overflowFocusTarget = null;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Button))]
    private void UpdateOverflow()
    {
        if (this._overflowButton is not { } overflow || this._viewport is not { } viewport)
        {
            return;
        }

        var focused = this.XamlRoot is { } root ? FocusManager.GetFocusedElement(root) : null;
        var available = viewport.ActualWidth;
        var remaining = 0d;
        foreach (var segment in this._segments)
        {
            segment.Visibility = Visibility.Visible;
            segment.LocationButton?.ClearValue(MaxWidthProperty);
            segment.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            remaining += segment.DesiredSize.Width;
        }

        var previousFirstVisible = this._firstVisible;
        this._firstVisible = 0;
        if (available > 0 && remaining > available)
        {
            overflow.Visibility = Visibility.Visible;
            overflow.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var overflowWidth = overflow.DesiredSize.Width;
            while (this._firstVisible < this._segments.Count - 1 && remaining + overflowWidth > available)
            {
                remaining -= this._segments[this._firstVisible++].DesiredSize.Width;
            }

            var last = this._segments[^1];
            var preceding = remaining - last.DesiredSize.Width;
            var budget = available - (this._firstVisible > 0 ? overflowWidth : 0) - preceding;
            if (last.DesiredSize.Width > budget && last.LocationButton is { } label)
            {
                var margin = label.Margin;
                var labelBudget = budget - last.DesiredSize.Width + label.DesiredSize.Width - margin.Left - margin.Right;
                label.MaxWidth = Math.Clamp(labelBudget, 0, label.MaxWidth);
            }
        }

        if (this._menu?.Anchor is { } anchor
            && (anchor.Visibility == Visibility.Collapsed
                || (ReferenceEquals(anchor, overflow) && previousFirstVisible != this._firstVisible)
                || this._segments.Take(this._firstVisible).Any(segment => segment.OwnsButton(anchor)))
            && this.InvalidateMenu())
        {
            focused = anchor;
        }

        for (var index = 0; index < this._firstVisible; index++)
        {
            var segment = this._segments[index];
            if (focused is Button button && segment.OwnsButton(button) && overflow.Focus(FocusState.Programmatic))
            {
                this._overflowFocusTarget = button;
            }

            segment.Visibility = Visibility.Collapsed;
        }

        if (ReferenceEquals(overflow, focused))
        {
            if (this._overflowFocusTarget is { } target && this.GetNavigationButtons().Contains(target))
            {
                target.Focus(FocusState.Programmatic);
            }
            else if (this._firstVisible == 0)
            {
                this.GetNavigationButtons()
                    .FirstOrDefault(button => !ReferenceEquals(button, overflow) && !ReferenceEquals(button, this._rootButton))
                    ?.Focus(FocusState.Programmatic);
            }
        }

        overflow.Visibility = this._firstVisible > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OnRootClick(object sender, RoutedEventArgs args)
    {
        await this.OpenMenuAsync(this._rootButton!, BreadcrumbInvocationSource.Root);
    }

    private async void OnOverflowClick(object sender, RoutedEventArgs args)
    {
        await this.OpenMenuAsync(this._overflowButton!, BreadcrumbInvocationSource.Overflow);
    }

    private async Task OpenMenuAsync(Button anchor, BreadcrumbInvocationSource source, BreadcrumbSegment? segment = null, int? index = null)
    {
        var overflow = source == BreadcrumbInvocationSource.Overflow;
        if (!anchor.IsEnabled
            || anchor.Visibility != Visibility.Visible
            || segment?.Visibility == Visibility.Collapsed
            || (overflow ? this._firstVisible == 0 : !this.HasMenuSource)
            || !this.CloseMenu())
        {
            return;
        }

        var parent = segment?.Item;
        if (this._menuOpening is { } opening)
        {
            var args = new BreadcrumbMenuOpeningEventArgs(
                source, parent, index, overflow ? this._segments.Take(this._firstVisible).Select(s => s.Item).ToArray() : []);
            this._openingMenu = args;
            try
            {
                opening(this, args);
                if (args.Cancel || !ReferenceEquals(this._openingMenu, args))
                {
                    return;
                }
            }
            finally
            {
                this._openingMenu = null;
            }

            if (args.Flyout is { } custom)
            {
                if (!custom.IsOpen)
                {
                    var supplied = new MenuSession(custom, anchor, source, segment);
                    this.TrackMenu(supplied, customArgs: args);
                    this.ShowMenu(supplied);
                }

                return;
            }
        }

        var session = this.CreateDefaultMenu(anchor, source, segment, overflow ? MenuStatus.Ready : MenuStatus.Loading);
        var menu = session.DefaultMenu!;
        if (overflow)
        {
            menu.ItemsSource = this._segments.Take(this._firstVisible)
                .Select((item, i) => CreateMenuItem(session, new(item.Item, source, i))).ToArray();
            this.ShowMenu(session);
            return;
        }

        using var request = new CancellationTokenSource();
        this._childrenRequest = request;
        try
        {
            this.ShowMenu(session);
            if (!ReferenceEquals(this._childrenRequest, request))
            {
                return;
            }

            IReadOnlyList<BreadcrumbItem> items = this.ChildrenProvider is { } provider ? await provider(parent, request.Token) : [];
            if (ReferenceEquals(this._childrenRequest, request))
            {
                session.Status = items.Count == 0 ? MenuStatus.Empty : MenuStatus.Ready;
                this.UpdateMenuStrings(session);
                menu.ItemsSource = items.Select(item => CreateMenuItem(session, new(item, source, index, parent))).ToArray();
            }
        }
        catch (Exception exception)
        {
            if (ReferenceEquals(this._childrenRequest, request))
            {
                session.Status = MenuStatus.Failed;
                session.ErrorDetail = exception.Message;
                this.UpdateMenuStrings(session);
                this.ChildrenLoadFailed?.Invoke(this, exception);
            }
        }
        finally
        {
            if (ReferenceEquals(this._childrenRequest, request))
            {
                this._childrenRequest = null;
            }
        }
    }

    private void ShowMenu(MenuSession session)
    {
        try
        {
            // WinUI can defer opening until the previous flyout finishes closing.
            session.Flyout.ShowAt(session.Anchor);
        }
        catch
        {
            if (ReferenceEquals(this._menu, session))
            {
                this.CloseMenu();
            }

            throw;
        }
    }

    private MenuSession CreateDefaultMenu(Button anchor, BreadcrumbInvocationSource source, BreadcrumbSegment? segment, MenuStatus status)
    {
        SharedChildMenu? shared = null;
        if (source != BreadcrumbInvocationSource.Overflow && this.XamlRoot?.Content is { } content)
        {
            shared = content.GetValue(SharedMenuProperty) as SharedChildMenu;
            if (shared is null)
            {
                shared = new SharedChildMenu();
                content.SetValue(SharedMenuProperty, shared);
            }

            if (shared.Owner?.TryGetTarget(out var previous) == true)
            {
                previous.CloseMenu();
            }
        }

        var menu = shared?.Flyout ?? CreateFlyout();
        menu.ShouldConstrainToRootBounds = !this.AreMenusWindowed;
        menu.ReserveListSpaceOnOpen = status == MenuStatus.Loading;
        var session = new MenuSession(menu, anchor, source, segment) { DefaultMenu = menu, Status = status };
        this.UpdateMenuStrings(session);
        this.TrackMenu(session, shared);
        return session;
    }

    private void TrackMenu(MenuSession session, SharedChildMenu? shared = null, BreadcrumbMenuOpeningEventArgs? customArgs = null)
    {
        var menu = session.Flyout;
        var owner = new WeakReference<BreadcrumbsBar>(this);
        if (shared is not null)
        {
            shared.Owner = owner;
        }

        menu.Opened += Opened;
        menu.Closed += Closed;
        if (session.DefaultMenu is { } searchable)
        {
            searchable.ItemInvoked += Invoked;
        }

        if (customArgs is not null)
        {
            customArgs.Invoke = selection =>
            {
                if (!owner.TryGetTarget(out var bar)
                    || !bar.IsEnabled
                    || !session.CanInvoke
                    || !ReferenceEquals(bar._menu, session)
                    || !bar.CloseMenu()
                    || !session.CanInvoke)
                {
                    return false;
                }

                bar.RaiseItemInvoked(selection);
                return true;
            };
        }

        session.Detach = Detach;
        this._menu = session;

        void Opened(object? sender, object args)
        {
            if (owner.TryGetTarget(out var bar) && ReferenceEquals(bar._menu, session))
            {
                session.SetExpanded(true);
                bar.QueueMenuFocusAnnouncement(session, opened: true);
            }
        }

        void Closed(object? sender, object args)
        {
            if (!menu.IsOpen && owner.TryGetTarget(out var bar) && ReferenceEquals(bar._menu, session))
            {
                bar._menu = null;
                session.SetExpanded(false);
                bar.CancelChildrenRequest();
                bar.QueueMenuFocusAnnouncement(session, opened: false);
                bar.DispatcherQueue.TryEnqueue(() => Detach());
            }
        }

        void Invoked(object? sender, FlyoutItemInvokedEventArgs args)
        {
            if (session.CanInvoke
                && owner.TryGetTarget(out var bar)
                && bar.IsEnabled
                && args.InvokedItem.Tag is MenuSelection selection
                && ReferenceEquals(selection.Session, session))
            {
                bar.RaiseItemInvoked(selection.Invocation);
            }
        }

        void Detach()
        {
            menu.Opened -= Opened;
            menu.Closed -= Closed;
            if (customArgs is not null)
            {
                customArgs.Invoke = null;
                return;
            }

            var searchable = session.DefaultMenu!;
            searchable.ItemInvoked -= Invoked;
            if (shared is null || ReferenceEquals(shared.Owner, owner))
            {
                if (shared is not null)
                {
                    shared.Owner = null;
                }

                searchable.ItemsSource = null;
            }
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBox))]
    private void QueueMenuFocusAnnouncement(MenuSession session, bool opened)
    {
        this.DispatcherQueue.TryEnqueue(
            Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
            {
                if (this.XamlRoot is not { } root)
                {
                    return;
                }

                var focused = FocusManager.GetFocusedElement(root);
                if (opened
                    && ReferenceEquals(this._menu, session)
                    && session.DefaultMenu is { } searchable
                    && focused is TextBox filter
                    && NavigationVisuals.Contains(searchable.Content, filter))
                {
                    NavigationVisuals.Announce(filter, searchable.FilterBoxAutomationName, "BreadcrumbMenuFocus");
                }
                else if (!opened && this._menu is null && ReferenceEquals(focused, session.Anchor))
                {
                    NavigationVisuals.Announce(session.Anchor, AutomationProperties.GetName(session.Anchor), "BreadcrumbMenuFocus");
                }
            });
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    private static SearchableItemsFlyout CreateFlyout()
    {
        var menu = new SearchableItemsFlyout { Placement = FlyoutPlacementMode.Bottom };
        if (menu.Content is FrameworkElement content)
        {
            content.Loading += static (root, _) =>
            {
                if (NavigationVisuals.FindDescendant<ListView>(root, "ItemsList") is { } list)
                {
                    list.ContainerContentChanging -= UpdateMenuToolTip;
                    list.ContainerContentChanging += UpdateMenuToolTip;
                }
            };
        }

        return menu;
    }

    private static void UpdateMenuToolTip(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        ToolTipService.SetToolTip(args.ItemContainer, args.InRecycleQueue ? null : AutomationProperties.GetHelpText(args.ItemContainer));
    }

    private void UpdateMenuStrings(MenuSession session)
    {
        if (session.DefaultMenu is not { } menu)
        {
            return;
        }

        var strings = this.Strings;
        var name = session.Source switch
        {
            BreadcrumbInvocationSource.Root => strings.RootLocations,
            BreadcrumbInvocationSource.Children => strings.FormatChildrenOf(session.Segment!.Item.Label),
            _ => strings.HiddenAncestors,
        };
        AutomationProperties.SetName(menu, name);
        menu.FilterBoxAutomationName = strings.FilterLocations;
        menu.FilterPlaceholderText = strings.FilterLocations;
        menu.NoResultsText = session.Status switch
        {
            MenuStatus.Loading => strings.LoadingLocations,
            MenuStatus.Empty => strings.NoLocations,
            MenuStatus.Failed => strings.FormatLocationsUnavailable(session.ErrorDetail),
            _ => strings.NoMatchingLocations,
        };
        menu.Strings = new SearchableFlyoutStrings
        {
            CommandsName = name, CommandCountFormat = strings.MatchingLocations, MatchingCommandCountFormat = strings.MatchingLocations,
        };
    }

    private static SearchableFlyoutItem CreateMenuItem(MenuSession session, BreadcrumbItemInvokedEventArgs args)
    {
        return new()
        {
            Text = args.Item.Label,
            Keywords = args.Item.Description ?? string.Empty,
            AutomationHelpText = args.Item.Description ?? string.Empty,
            IconSource = args.Item.IconSource,
            Tag = new MenuSelection(session, args),
        };
    }

    private void RaiseItemInvoked(BreadcrumbItemInvokedEventArgs args)
    {
        this.ItemInvoked?.Invoke(this, args);
    }

    private bool InvalidateMenu()
    {
        // A veto can keep the visual open, but its original path is no longer valid.
        if (this._menu is { } menu)
        {
            menu.CanInvoke = false;
        }

        return this.CloseMenu();
    }

    private bool CloseMenu(bool detach = false)
    {
        this._openingMenu = null;
        if (this._menu is not { } menu)
        {
            return true;
        }

        menu.Flyout.Hide();
        if (!ReferenceEquals(this._menu, menu))
        {
            return this._menu is null;
        }

        // A supplied flyout can veto dismissal in Closing.
        if (!detach && menu.DefaultMenu is null && menu.Flyout.IsOpen)
        {
            return false;
        }

        this._menu = null;
        menu.SetExpanded(false);
        this.CancelChildrenRequest();
        menu.Detach?.Invoke();
        return true;
    }

    private void CancelChildrenRequest()
    {
        var request = this._childrenRequest;
        this._childrenRequest = null;
        request?.Cancel();
    }

    private IEnumerable<Button> GetNavigationButtons()
    {
        if (this._rootButton is { Visibility: Visibility.Visible, IsEnabled: true } rootButton)
        {
            yield return rootButton;
        }

        if (this._overflowButton is { Visibility: Visibility.Visible, IsEnabled: true } overflow)
        {
            yield return overflow;
        }

        foreach (var segment in this._segments.Skip(this._firstVisible))
        {
            if (segment.LocationButton is { Visibility: Visibility.Visible, IsEnabled: true } location)
            {
                yield return location;
            }

            if (segment.ChildrenButton is { Visibility: Visibility.Visible, IsEnabled: true } children)
            {
                yield return children;
            }
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Button))]
    private async void OnPreviewKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.Key is not (VirtualKey.Left or VirtualKey.Right or VirtualKey.Down or VirtualKey.Home or VirtualKey.End)
            || NavigationVisuals.HasNavigationModifier()
            || this.XamlRoot is not { } root
            || FocusManager.GetFocusedElement(root) is not Button focused)
        {
            return;
        }

        var buttons = this.GetNavigationButtons().ToList();
        var focusedIndex = buttons.IndexOf(focused);
        if (focusedIndex < 0)
        {
            return;
        }

        if (args.Key is VirtualKey.Home or VirtualKey.End)
        {
            var target = args.Key == VirtualKey.Home ? buttons[0] : buttons[^1];
            args.Handled = target.Focus(FocusState.Keyboard);
            return;
        }

        if (args.Key is VirtualKey.Left or VirtualKey.Right)
        {
            var offset = (args.Key == VirtualKey.Right) == (this.FlowDirection == FlowDirection.LeftToRight) ? 1 : -1;
            var next = focusedIndex + offset;
            if (next >= 0 && next < buttons.Count)
            {
                args.Handled = buttons[next].Focus(FocusState.Keyboard);
            }

            return;
        }

        var index = this._segments.FindIndex(segment => segment.OwnsButton(focused));
        if (index >= 0
            && this._segments[index] is { } segmentWithChildren
            && segmentWithChildren.ChildrenButton is { Visibility: Visibility.Visible, IsEnabled: true } anchor)
        {
            args.Handled = true;
            await this.OpenMenuAsync(anchor, BreadcrumbInvocationSource.Children, segmentWithChildren, index);
        }
        else if (ReferenceEquals(focused, this._overflowButton))
        {
            args.Handled = true;
            await this.OpenMenuAsync(focused, BreadcrumbInvocationSource.Overflow);
        }
        else if (ReferenceEquals(focused, this._rootButton))
        {
            args.Handled = true;
            await this.OpenMenuAsync(focused, BreadcrumbInvocationSource.Root);
        }
    }

    private enum MenuStatus
    {
        Loading,
        Ready,
        Empty,
        Failed,
    }

    private sealed record MenuSession(FlyoutBase Flyout, Button Anchor, BreadcrumbInvocationSource Source, BreadcrumbSegment? Segment)
    {
        internal SearchableItemsFlyout? DefaultMenu { get; init; }

        internal MenuStatus Status { get; set; }

        internal string? ErrorDetail { get; set; }

        internal Action? Detach { get; set; }

        internal bool CanInvoke { get; set; } = true;

        internal void SetExpanded(bool expanded)
        {
            this.Segment?.SetMenuExpanded(expanded);
            (this.Anchor as BreadcrumbMenuButton)?.SetOpenMenu(expanded ? this.Flyout : null);
        }
    }

    private sealed record MenuSelection(MenuSession Session, BreadcrumbItemInvokedEventArgs Invocation);

    private sealed class SharedChildMenu
    {
        internal SearchableItemsFlyout Flyout { get; } = CreateFlyout();

        internal WeakReference<BreadcrumbsBar>? Owner { get; set; }
    }
}
