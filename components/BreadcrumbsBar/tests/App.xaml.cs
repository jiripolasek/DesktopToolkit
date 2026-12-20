// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;
using JPSoftworks.DesktopToolkit.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using static JPSoftworks.DesktopToolkit.Controls.Testing.ControlTestHelpers;

namespace JPSoftworks.DesktopToolkit.Controls.BreadcrumbsBarTests;

public partial class App : Application
{
    private BreadcrumbsBar _trail = null!;
    private Window _window = null!;

    public App()
    {
        this.UnhandledException += static (_, args) => Console.Error.WriteLine(args.Exception);
        this.InitializeComponent();
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(StackPanel))]
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var host = (StackPanel)((DataTemplate)this.Resources["TestContent"]).LoadContent();
        this._trail = (BreadcrumbsBar)host.FindName("TestBreadcrumbs");
        this._trail.ItemsSource = new BreadcrumbItem[]
        {
            new BreadcrumbItem("First breadcrumb with a long label"), new BreadcrumbItem("Second breadcrumb with a long label"),
            new BreadcrumbItem("Current breadcrumb with a long label"),
        };
        this._trail.ChildrenProvider = (_, _) => Task.FromResult<IReadOnlyList<BreadcrumbItem>>(Array.Empty<BreadcrumbItem>());
        host.Loaded += this.RunChecks;
        this._window = new Window { Content = host };
        this._window.AppWindow.IsShownInSwitchers = false;
        this._window.AppWindow.Show(false);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(StackPanel))]
    private async void RunChecks(object sender, RoutedEventArgs args)
    {
        var host = (StackPanel)sender;
        host.Loaded -= this.RunChecks;
        var previousLoader = ToolkitLocalization.StringResourceLoader;
        try
        {
            await Task.Yield();
            this.VerifyLiveLocalization();
            Console.WriteLine("PASS Live localization and per-instance overrides");
            await this.VerifyItemBindingsAsync();
            Console.WriteLine("PASS Runtime binding for breadcrumb item templates");
            await this.VerifyStyledOverflowAsync();
            Console.WriteLine("PASS Styled breadcrumb overflow and width constraints");
            await this.VerifyOverflowFocusAsync();
            Console.WriteLine("PASS Overflow restores the focused button without stealing focus");
            await this.VerifyMenuAsync(this._trail.ItemsSource!.First());
            await this.VerifyMenuAsync(parent: null);
            Console.WriteLine("PASS Async breadcrumb menu navigation and chevron state");
            await this.VerifyChildMenuErrorAsync();
            Console.WriteLine("PASS App-provided breadcrumb failure detail");
            await this.VerifyStandardMenuAsync();
            Console.WriteLine("PASS Standard child menu selection and searchable fallback");
            await this.VerifyMenuCancellationAsync();
            Console.WriteLine("PASS Child menu opt-in, canceled opening and canceled dismissal");
            await this.VerifyCustomRootAsync();
            Console.WriteLine("PASS Custom root flyout without a provider, dismissal and reuse");
            await this.VerifyCustomOverflowAsync();
            Console.WriteLine("PASS Custom overflow menu routes hidden ancestors by trail index");
            await this.VerifyRetemplatedMenusAsync();
            Console.WriteLine("PASS Retemplated root and overflow expose ExpandCollapse and reject invalidated selections");
            await this.VerifyReparentingAsync();
            Console.WriteLine("PASS Observable trail stays live after reparenting");
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            Environment.ExitCode = 1;
        }
        finally
        {
            ToolkitLocalization.StringResourceLoader = previousLoader;
            this._window.Close();
        }
    }

    private async Task VerifyReparentingAsync()
    {
        var path = new ObservableCollection<BreadcrumbItem> { new("Home") };
        var bar = new BreadcrumbsBar { ItemsSource = path };
        var first = new Grid { Children = { bar } };
        var second = new Grid();
        this._window.Content = new Grid { Children = { first, second } };
        await WaitUntilAsync(() => FindElement<Button>(bar, "Breadcrumb0") is { IsLoaded: true }, "No initial trail.");

        first.Children.Remove(bar);
        second.Children.Add(bar);
        await WaitForLayoutAsync(second);
        await WaitUntilAsync(() => bar.IsLoaded, "The moved trail did not reload.");
        path.Add(new BreadcrumbItem("Projects"));
        await WaitUntilAsync(
            () => FindElement<Button>(bar, "Breadcrumb1") is { } item && AutomationProperties.GetName(item) == "Projects",
            "The moved trail stopped observing its source.");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
    private async Task VerifyItemBindingsAsync()
    {
        var path = this._trail.ItemsSource;
        var locations = new ObservableCollection<BreadcrumbItem> { new("Workspace", "/workspace") };
        this._trail.ItemsSource = locations;
        this._trail.ItemTemplate = (DataTemplate)this.Resources["BoundBreadcrumb"];
        locations.Add(new BreadcrumbItem("Projects", "/workspace/projects"));
        this._trail.UpdateLayout();
        await Task.Yield();
        var added = Find<Button>(this._trail, "Breadcrumb1");
        var bound = Find<TextBlock>(added, "BoundBreadcrumb");
        // Exercise the runtime property lookup on the template's inherited data context.
        bound.SetBinding(TextBlock.TextProperty, new Binding { Path = new PropertyPath(nameof(BreadcrumbItem.Value)) });
        await Task.Yield();
        Check(
            bound.Text == "/workspace/projects",
            "The breadcrumb template lost a collection update or could not bind to the generated Value property.");
        this._trail.ClearValue(BreadcrumbsBar.ItemTemplateProperty);
        this._trail.ItemsSource = path;
    }

    private void VerifyLiveLocalization()
    {
        this._trail.Strings = new() { HiddenAncestors = "App ancestors" };
        var loader = new TestLoader { Prefix = "First" };
        ToolkitLocalization.StringResourceLoader = loader;
        var child = Find<Button>(this._trail, "BreadcrumbChildren2");
        var overflow = Find<Button>(this._trail, "BreadcrumbOverflow");
        var current = Find<Button>(this._trail, "Breadcrumb2");
        Check(
            AutomationProperties.GetItemStatus(current) == "First CurrentLocation"
            && AutomationProperties.GetName(child) == "First child of Current breadcrumb with a long label",
            "The toolkit loader was not applied to the trail.");

        loader.Prefix = "Second";
        ToolkitLocalization.InvalidateStringResources();
        Check(
            AutomationProperties.GetItemStatus(current) == "Second CurrentLocation"
            && AutomationProperties.GetName(child) == "Second child of Current breadcrumb with a long label",
            "The trail kept stale labels.");
        Check(AutomationProperties.GetName(overflow) == "App ancestors", "Invalidation overwrote the instance label.");
        this._trail.ClearValue(BreadcrumbsBar.StringsProperty);
        Check(
            AutomationProperties.GetName(overflow) == "Second HiddenAncestors", "Clearing the override did not restore the toolkit label.");
    }

    private async Task VerifyOverflowFocusAsync()
    {
        var middle = Find<Button>(this._trail, "Breadcrumb1");
        var overflow = Find<Button>(this._trail, "BreadcrumbOverflow");
        var current = Find<Button>(this._trail, "Breadcrumb2");
        Check(middle.Focus(FocusState.Keyboard), "Could not focus the middle segment.");
        await ResizeAsync(156);
        Check(HasFocus(overflow), "Hiding the focused ancestor lost keyboard focus.");
        await ResizeAsync(420);
        Check(HasFocus(middle), "The original segment did not regain focus.");
        await ResizeAsync(156);
        Check(current.Focus(FocusState.Keyboard), "Could not move away from overflow.");
        await ResizeAsync(420);
        Check(HasFocus(current), "Restoring the trail stole focus from the user's new target.");

        bool HasFocus(Button button)
        {
            return ReferenceEquals(FocusManager.GetFocusedElement(this._trail.XamlRoot), button);
        }

        async Task ResizeAsync(double width)
        {
            this._trail.Width = width;
            this._trail.UpdateLayout();
            await Task.Yield();
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    private async Task VerifyStyledOverflowAsync()
    {
        this._trail.ItemButtonStyle = (Style)this.Resources["TrailItemStyle"];
        this._trail.MenuButtonStyle = (Style)this.Resources["TrailMenuStyle"];
        this._trail.ChildrenProvider = null;
        this._trail.Width = 156;
        this._trail.UpdateLayout();
        await Task.Yield();

        var current = Find<Button>(this._trail, "Breadcrumb2");
        var first = Find<Button>(this._trail, "Breadcrumb0");
        var overflow = Find<Button>(this._trail, "BreadcrumbOverflow");
        Check(
            double.IsNaN(overflow.Width)
            && overflow.Visibility == Visibility.Visible
            && !IsVisible(first)
            && current.ActualWidth > 0
            && current.ActualWidth <= 72, "An auto-sized overflow button broke the visible trail or bypassed the item style width.");

        this._trail.Width = 420;
        this._trail.UpdateLayout();
        await Task.Yield();
        Check(
            overflow.Visibility == Visibility.Collapsed && current.MaxWidth == 72 && IsVisible(first),
            "Widening the trail did not restore the styled width and hidden ancestors.");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(FontIcon))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(StackPanel))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Control))]
    private async Task VerifyMenuAsync(BreadcrumbItem? parent)
    {
        var target = new BreadcrumbItem("Project library", "/projects");
        var children = new[] { target }.Concat(Enumerable.Range(1, 20).Select(index => new BreadcrumbItem($"Child {index}"))).ToArray();
        var requested = new TaskCompletionSource<BreadcrumbItem?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var invoked = new TaskCompletionSource<BreadcrumbItemInvokedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
        this._trail.ChildrenProvider = async (requestedParent, cancellationToken) =>
        {
            requested.TrySetResult(requestedParent);
            await Task.Yield();
            cancellationToken.ThrowIfCancellationRequested();
            return children;
        };
        this._trail.IsRootMenuVisible = parent is null;
        this._trail.ItemInvoked += OnInvoked;
        this._trail.ChildrenLoadFailed += OnLoadFailed;
        this._trail.UpdateLayout();
        FontIcon? chevron = null;
        try
        {
            var button = Find<Button>(this._trail, parent is null ? "BreadcrumbRoots" : "BreadcrumbChildren0");
            if (parent is not null)
            {
                chevron = (FontIcon)button.Content;
                var layout = (StackPanel)VisualTreeHelper.GetParent(button);
                if (VisualTreeHelper.GetParent(layout) is not Control { Template: not null } segment)
                {
                    throw new InvalidOperationException("The breadcrumb segment did not load its template.");
                }

                var separator = FindPart<FontIcon>(segment, "PART_Separator");
                Check(
                    chevron.Glyph == "\uE76C" && separator.Visibility == Visibility.Collapsed,
                    "A menu chevron must replace the plain separator and point along the collapsed trail.");
                this._trail.FlowDirection = FlowDirection.RightToLeft;
                Check(chevron.Glyph == "\uE76B", "A right-to-left trail must point left when collapsed.");
                this._trail.FlowDirection = FlowDirection.LeftToRight;
                this._trail.UpdateLayout();
                await Task.Yield();
            }

            Check(IsVisible(button) && button.ActualWidth > 0, "The breadcrumb menu button must be visible to open its menu.");
            var peer = FrameworkElementAutomationPeer.CreatePeerForElement(button);
            var expand = (IExpandCollapseProvider)peer.GetPattern(PatternInterface.ExpandCollapse);
            Check(expand.ExpandCollapseState == ExpandCollapseState.Collapsed, "The unopened menu reported expanded.");
            expand.Expand();
            Check(
                ReferenceEquals(await requested.Task.WaitAsync(TimeSpan.FromSeconds(5)), parent),
                "The breadcrumb menu requested locations for the wrong parent.");

            var deadline = DateTime.UtcNow.AddSeconds(5);
            IInvokeProvider? row = null;
            while (row is null && DateTime.UtcNow < deadline)
            {
                foreach (var popup in VisualTreeHelper.GetOpenPopupsForXamlRoot(this._trail.XamlRoot))
                {
                    if (FindElement<ListView>(popup.Child, "FilteredMenuItems") is { ActualHeight: >= 160 } list)
                    {
                        row = FrameworkElementAutomationPeer.CreatePeerForElement(list).GetChildren()
                            ?.FirstOrDefault(child => child.GetName() == target.Label)
                            ?.GetPattern(PatternInterface.Invoke) as IInvokeProvider;
                    }
                }

                if (row is null)
                {
                    await Task.Delay(20);
                }
            }

            Check(chevron is null || chevron.Glyph == "\uE70D", "The open menu chevron must point down.");
            Check(expand.ExpandCollapseState == ExpandCollapseState.Expanded, "The open menu reported collapsed.");
            (row ?? throw new InvalidOperationException("The async menu did not expand or make its location invokable.")).Invoke();
            var selection = await invoked.Task.WaitAsync(TimeSpan.FromSeconds(5));
            var source = parent is null ? BreadcrumbInvocationSource.Root : BreadcrumbInvocationSource.Children;
            int? index = parent is null ? null : 0;
            Check(
                ReferenceEquals(selection.Item, target)
                && selection.Source == source
                && selection.TrailIndex == index
                && ReferenceEquals(selection.Parent, parent),
                "The menu lost the original breadcrumb location or reported the wrong source.");

            await this.WaitForBreadcrumbMenuToCloseAsync();
            await WaitUntilAsync(() => expand.ExpandCollapseState == ExpandCollapseState.Collapsed, "The closed menu reported expanded.");
            Check(chevron is null || chevron.Glyph == "\uE76C", "The chevron did not reset after the menu closed.");
        }
        finally
        {
            this._trail.ItemInvoked -= OnInvoked;
            this._trail.ChildrenLoadFailed -= OnLoadFailed;
            this._trail.IsRootMenuVisible = false;
        }

        void OnInvoked(object? sender, BreadcrumbItemInvokedEventArgs args)
        {
            invoked.TrySetResult(args);
        }

        void OnLoadFailed(object? sender, Exception error)
        {
            requested.TrySetException(error);
        }
    }

    private async Task VerifyChildMenuErrorAsync()
    {
        const string error = "The fixture no longer exists.";
        var strings = this._trail.Strings;
        var provider = this._trail.ChildrenProvider;
        var failed = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        this._trail.Strings = new() { LocationsUnavailableFormat = "Could not load locations: {0}" };
        this._trail.ChildrenProvider = async (_, token) =>
        {
            await Task.Yield();
            token.ThrowIfCancellationRequested();
            throw new InvalidOperationException(error);
        };
        this._trail.ChildrenLoadFailed += OnFailed;
        try
        {
            this._trail.UpdateLayout();
            await Task.Yield();
            var button = Find<Button>(this._trail, "BreadcrumbChildren0");
            Check(IsVisible(button) && button.ActualWidth > 0, "The breadcrumb menu button must be visible to open its menu.");
            var peer = FrameworkElementAutomationPeer.CreatePeerForElement(button);
            ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)).Invoke();
            Check(
                (await failed.Task.WaitAsync(TimeSpan.FromSeconds(5))).Message == error,
                "The breadcrumb provider reported the wrong error.");
            var deadline = DateTime.UtcNow.AddSeconds(5);
            do
            {
                foreach (var popup in VisualTreeHelper.GetOpenPopupsForXamlRoot(this._trail.XamlRoot))
                {
                    if (FindElement<TextBlock>(popup.Child, "MenuEmptyMessage") is { } message
                        && message.Text == "Could not load locations: " + error
                        && IsVisible(message))
                    {
                        return;
                    }
                }

                await Task.Delay(20);
            } while (DateTime.UtcNow < deadline);

            throw new InvalidOperationException("The child menu did not show the app-provided failure detail.");
        }
        finally
        {
            this._trail.DismissMenu();
            this._trail.Strings = strings;
            this._trail.ChildrenLoadFailed -= OnFailed;
            this._trail.ChildrenProvider = provider;
            await this.WaitForBreadcrumbMenuToCloseAsync();
        }

        void OnFailed(object? sender, Exception exception)
        {
            failed.TrySetResult(exception);
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(FontIcon))]
    private async Task VerifyStandardMenuAsync()
    {
        var parent = this._trail.ItemsSource!.First();
        var target = new BreadcrumbItem("Library");
        var entry = new MenuFlyoutItem { Text = target.Label };
        var menu = new MenuFlyout { Items = { entry } };
        BreadcrumbMenuOpeningEventArgs? request = null;
        BreadcrumbItemInvokedEventArgs? result = null;
        var providerCalls = 0;
        var useStandard = true;
        this._trail.ChildrenProvider = (_, _) =>
        {
            providerCalls++;
            return Task.FromResult<IReadOnlyList<BreadcrumbItem>>(new[] { target });
        };
        this._trail.MenuOpening += OnOpening;
        this._trail.ItemInvoked += OnInvoked;
        try
        {
            this._trail.UpdateLayout();
            var anchor = Find<Button>(this._trail, "BreadcrumbChildren0");
            var chevron = (FontIcon)anchor.Content;
            var expand = GetExpansion(anchor);
            expand.Expand();
            await WaitUntilAsync(
                () => menu.IsOpen && expand.ExpandCollapseState == ExpandCollapseState.Expanded, "The standard menu did not expand.");
            Check(
                request is { Source: BreadcrumbInvocationSource.Children, TrailIndex: 0, OverflowItems.Count: 0 }
                && ReferenceEquals(request.Parent, parent)
                && ReferenceEquals(menu.Target, anchor)
                && chevron.Glyph == "\uE70D"
                && providerCalls == 0, "The replacement menu lost its context, chevron or bypass of the default provider.");
            var first = request!;
            var peer = FrameworkElementAutomationPeer.CreatePeerForElement(entry);
            ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)).Invoke();
            await WaitUntilAsync(
                () => result is not null && !menu.IsOpen && expand.ExpandCollapseState == ExpandCollapseState.Collapsed,
                "The menu selection did not complete.");
            Check(
                result is { Source: BreadcrumbInvocationSource.Children, TrailIndex: 0 }
                && ReferenceEquals(result.Item, target)
                && ReferenceEquals(result.Parent, parent)
                && chevron.Glyph == "\uE76C"
                && !first.TryInvokeItem(target), "A standard menu selection lost its source or remained active after closing.");

            useStandard = false;
            expand.Expand();
            await WaitUntilAsync(
                () => providerCalls == 1
                      && expand.ExpandCollapseState == ExpandCollapseState.Expanded
                      && VisualTreeHelper.GetOpenPopupsForXamlRoot(this._trail.XamlRoot).Any(popup =>
                          popup.Child is { } child && FindElement<Control>(child, "MenuFilterBox") is not null),
                "Leaving Flyout unset did not use the searchable provider.");
            Check(
                request is { Flyout: null } && !ReferenceEquals(first, request) && !request.TryInvokeItem(target),
                "The fallback retained a previous flyout or an app selection callback.");
        }
        finally
        {
            this._trail.DismissMenu();
            this._trail.MenuOpening -= OnOpening;
            this._trail.ItemInvoked -= OnInvoked;
            this._trail.ChildrenProvider = null;
            await this.WaitForBreadcrumbMenuToCloseAsync();
        }

        void OnOpening(object? sender, BreadcrumbMenuOpeningEventArgs args)
        {
            request = args;
            if (useStandard)
            {
                entry.Click += (_, _) => args.TryInvokeItem(target);
                args.Flyout = menu;
            }
        }

        void OnInvoked(object? sender, BreadcrumbItemInvokedEventArgs args)
        {
            result = args;
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(FontIcon))]
    private async Task VerifyMenuCancellationAsync()
    {
        var items = this._trail.ItemsSource;
        var parent = new BreadcrumbItem("Parent") { HasChildren = true };
        var leaf = new BreadcrumbItem("Leaf") { HasChildren = false };
        this._trail.ItemsSource = new[] { parent, leaf, new BreadcrumbItem("Automatic") };
        var flyout = new Flyout { Content = new Button { Content = "Select" } };
        var cancelOpening = true;
        var cancelClosing = true;
        var calls = 0;
        var selections = 0;
        BreadcrumbMenuOpeningEventArgs? request = null;
        flyout.Closing += (_, args) => args.Cancel = cancelClosing;
        this._trail.MenuOpening += OnOpening;
        this._trail.ItemInvoked += OnInvoked;
        try
        {
            this._trail.UpdateLayout();
            var anchor = Find<Button>(this._trail, "BreadcrumbChildren0");
            var chevron = (FontIcon)anchor.Content;
            var expand = GetExpansion(anchor);
            Check(
                IsVisible(anchor)
                && !IsVisible(Find<Button>(this._trail, "BreadcrumbChildren1"))
                && !IsVisible(Find<Button>(this._trail, "BreadcrumbChildren2")), "Handler-only children need explicit opt-in.");
            expand.Expand();
            await WaitUntilAsync(() => request is not null, "MenuOpening did not run.");
            Check(!flyout.IsOpen && !request!.TryInvokeItem(leaf), "A canceled custom opening was still active.");

            this._trail.ChildrenProvider = (_, _) =>
            {
                calls++;
                return Task.FromResult<IReadOnlyList<BreadcrumbItem>>(new[] { leaf });
            };
            this._trail.UpdateLayout();
            Check(
                !IsVisible(Find<Button>(this._trail, "BreadcrumbChildren1")) && IsVisible(Find<Button>(this._trail, "BreadcrumbChildren2")),
                "Provider defaults ignored the leaf override.");
            request = null;
            expand.Expand();
            await WaitUntilAsync(() => request is not null, "The provider opening was not raised.");
            Check(calls == 0 && expand.ExpandCollapseState == ExpandCollapseState.Collapsed, "A canceled opening reached the provider.");

            cancelOpening = false;
            expand.Expand();
            await WaitUntilAsync(
                () => flyout.IsOpen && expand.ExpandCollapseState == ExpandCollapseState.Expanded,
                "The child flyout did not open after cancellation.");
            this._trail.DismissMenu();
            Check(
                !request!.TryInvokeItem(leaf)
                && selections == 0
                && flyout.IsOpen
                && expand.ExpandCollapseState == ExpandCollapseState.Expanded
                && chevron.Glyph == "\uE70D", "A canceled close lost the selection, expanded chevron or UI Automation state.");
            cancelClosing = false;
            Check(request.TryInvokeItem(leaf), "The current selection did not survive a canceled close.");
            await WaitUntilAsync(
                () => !flyout.IsOpen && expand.ExpandCollapseState == ExpandCollapseState.Collapsed,
                "The custom menu could not be dismissed after canceling.");
            Check(
                selections == 1 && !request.TryInvokeItem(leaf) && chevron.Glyph == "\uE76C",
                "A successful close did not retire the request.");
        }
        finally
        {
            cancelClosing = false;
            this._trail.DismissMenu();
            this._trail.MenuOpening -= OnOpening;
            this._trail.ItemInvoked -= OnInvoked;
            this._trail.ChildrenProvider = null;
            this._trail.ItemsSource = items;
        }

        void OnOpening(object? sender, BreadcrumbMenuOpeningEventArgs args)
        {
            request = args;
            args.Cancel = cancelOpening;
            args.Flyout = this._trail.ChildrenProvider is null || !cancelOpening ? flyout : null;
        }

        void OnInvoked(object? sender, BreadcrumbItemInvokedEventArgs args)
        {
            selections++;
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ControlTemplate))]
    private async Task VerifyRetemplatedMenusAsync()
    {
        var root = new BreadcrumbItem("Original ancestor with a long label");
        var bar = new BreadcrumbsBar
        {
            Width = 260,
            IsRootMenuVisible = true,
            ItemsSource = new[] { root, new BreadcrumbItem("Current location with a long label") },
        };
        var veto = true;
        var selections = 0;
        var flyout = new Flyout { Content = new Button { Content = "Navigate" } };
        var closed = false;
        flyout.Closed += (_, _) => closed = true;
        flyout.Closing += (_, args) => args.Cancel = veto;
        BreadcrumbMenuOpeningEventArgs? request = null;
        bar.MenuOpening += (_, args) =>
        {
            request = args;
            args.Flyout = flyout;
        };
        bar.ItemInvoked += (_, _) => selections++;
        this._window.Content = bar;
        await WaitUntilAsync(() => bar.IsLoaded, "The original template did not load.");
        bar.Template = (ControlTemplate)this.Resources["AlternateTrail"];
        await WaitUntilAsync(
            () => FindElement<Button>(bar, "AlternateOverflow") is { ActualWidth: > 0 }, "The replacement overflow button did not appear.");
        var overflow = GetExpansion(Find<Button>(bar, "AlternateOverflow"));
        overflow.Expand();
        await WaitUntilAsync(
            () => overflow.ExpandCollapseState == ExpandCollapseState.Expanded, "The replacement overflow button did not expand.");
        Check(request?.OverflowItems.FirstOrDefault() == root, "The menu did not capture the original path.");
        bar.ItemsSource = new[] { new BreadcrumbItem("Different location") };
        veto = false;
        Check(!request!.TryInvokeItem(root) && selections == 0, "A removed ancestor was invoked.");
        bar.DismissMenu();
        await WaitUntilAsync(
            () => closed && overflow.ExpandCollapseState == ExpandCollapseState.Collapsed,
            "The replacement overflow button remained expanded.");

        bar.UpdateLayout();
        request = null;
        var roots = GetExpansion(Find<Button>(bar, "AlternateRoot"));
        roots.Expand();
        await WaitUntilAsync(
            () => request?.Source == BreadcrumbInvocationSource.Root, "The replacement root button did not request its menu.");
        await WaitUntilAsync(
            () => roots.ExpandCollapseState == ExpandCollapseState.Expanded, "The replacement root button did not expand.");
        veto = true;
        bar.IsEnabled = false;
        bar.IsEnabled = true;
        veto = false;
        Check(!request!.TryInvokeItem(root) && selections == 0, "Re-enabling restored an invalid selection.");
        roots.Collapse();
        await WaitUntilAsync(
            () => !flyout.IsOpen && roots.ExpandCollapseState == ExpandCollapseState.Collapsed,
            "UI Automation Collapse failed on the replacement template.");
    }

    private async Task VerifyCustomRootAsync()
    {
        var choice = new Button { Content = "Other workspace" };
        var flyout = new Flyout { Content = choice };
        var target = new BreadcrumbItem("Other workspace");
        AutomationProperties.SetName(flyout, "Choose workspace");
        BreadcrumbMenuOpeningEventArgs? request = null;
        BreadcrumbItemInvokedEventArgs? result = null;
        this._trail.IsRootMenuVisible = true;
        this._trail.MenuOpening += OnOpening;
        this._trail.ItemInvoked += OnInvoked;
        try
        {
            this._trail.UpdateLayout();
            var root = Find<Button>(this._trail, "BreadcrumbRoots");
            var child = Find<Button>(this._trail, "BreadcrumbChildren0");
            Check(IsVisible(root) && !IsVisible(child), "A root menu handler introduced an unwanted child button.");
            var expand = GetExpansion(root);
            expand.Expand();
            await WaitUntilAsync(
                () => flyout.IsOpen && expand.ExpandCollapseState == ExpandCollapseState.Expanded, "The custom root flyout did not open.");
            var first = request!;
            ToolkitLocalization.InvalidateStringResources();
            Check(
                first is { Source: BreadcrumbInvocationSource.Root, Parent: null, TrailIndex: null, OverflowItems.Count: 0 }
                && ReferenceEquals(flyout.Target, root)
                && ReferenceEquals(flyout.Content, choice)
                && AutomationProperties.GetName(flyout) == "Choose workspace",
                "The custom root flyout lost its context or app-owned content.");
            expand.Collapse();
            await WaitUntilAsync(
                () => !flyout.IsOpen && expand.ExpandCollapseState == ExpandCollapseState.Collapsed,
                "Automation collapse did not dismiss the custom flyout.");
            expand.Expand();
            await WaitUntilAsync(
                () => flyout.IsOpen && expand.ExpandCollapseState == ExpandCollapseState.Expanded,
                "The same custom flyout could not be reused.");
            Check(!first.TryInvokeItem(target) && flyout.IsOpen, "An old selection dismissed a newer menu.");
            choice.Click += (_, _) => request!.TryInvokeItem(target);
            var peer = FrameworkElementAutomationPeer.CreatePeerForElement(choice);
            ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)).Invoke();
            await WaitUntilAsync(() => !flyout.IsOpen && result is not null, "The root choice did not navigate.");
            Check(
                result is { Source: BreadcrumbInvocationSource.Root, Parent: null, TrailIndex: null }
                && ReferenceEquals(result.Item, target), "The root selection used the wrong context.");
        }
        finally
        {
            this._trail.DismissMenu();
            this._trail.MenuOpening -= OnOpening;
            this._trail.ItemInvoked -= OnInvoked;
            this._trail.IsRootMenuVisible = false;
        }

        Check(!IsVisible(Find<Button>(this._trail, "BreadcrumbChildren0")), "Removing the last handler left a dead chevron.");

        void OnOpening(object? sender, BreadcrumbMenuOpeningEventArgs args)
        {
            request = args;
            args.Flyout = flyout;
        }

        void OnInvoked(object? sender, BreadcrumbItemInvokedEventArgs args)
        {
            result = args;
        }
    }

    private async Task VerifyCustomOverflowAsync()
    {
        var menu = new MenuFlyout();
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        menu.Closed += (_, _) => closed.TrySetResult();
        BreadcrumbMenuOpeningEventArgs? request = null;
        BreadcrumbItemInvokedEventArgs? result = null;
        this._trail.MenuOpening += OnOpening;
        this._trail.ItemInvoked += OnInvoked;
        try
        {
            this._trail.Width = 156;
            this._trail.UpdateLayout();
            await Task.Yield();
            var expand = GetExpansion(Find<Button>(this._trail, "BreadcrumbOverflow"));
            expand.Expand();
            await WaitUntilAsync(
                () => menu.IsOpen && expand.ExpandCollapseState == ExpandCollapseState.Expanded, "The overflow menu did not open.");
            var items = this._trail.ItemsSource!.ToArray();
            Check(
                request is { Source: BreadcrumbInvocationSource.Overflow, TrailIndex: null, Parent: null }
                && request.OverflowItems.SequenceEqual(items.Take(2))
                && !request.TryInvokeItem(items[2]), "Overflow included a visible location or lost a hidden one.");
            Check(
                request!.TryInvokeItem(items[1])
                && result is { Source: BreadcrumbInvocationSource.Overflow, TrailIndex: 1 }
                && ReferenceEquals(result.Item, items[1]), "Overflow lost its original trail index.");
            await closed.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Check(!menu.IsOpen, "The selected overflow menu was left open.");
            expand.Expand();
            await WaitUntilAsync(
                () => menu.IsOpen && expand.ExpandCollapseState == ExpandCollapseState.Expanded, "The overflow menu did not reopen.");
            this._trail.Width = 420;
            this._trail.UpdateLayout();
            await WaitUntilAsync(
                () => !menu.IsOpen && expand.ExpandCollapseState == ExpandCollapseState.Collapsed,
                "Widening the trail did not dismiss the obsolete overflow menu.");
        }
        finally
        {
            this._trail.DismissMenu();
            this._trail.MenuOpening -= OnOpening;
            this._trail.ItemInvoked -= OnInvoked;
            this._trail.Width = 420;
        }

        void OnOpening(object? sender, BreadcrumbMenuOpeningEventArgs args)
        {
            request = args;
            menu.Items.Clear();
            foreach (var item in args.OverflowItems)
            {
                menu.Items.Add(new MenuFlyoutItem { Text = item.Label });
            }

            args.Flyout = menu;
        }

        void OnInvoked(object? sender, BreadcrumbItemInvokedEventArgs args)
        {
            result = args;
        }
    }

    private static IExpandCollapseProvider GetExpansion(Button anchor)
    {
        return (IExpandCollapseProvider)FrameworkElementAutomationPeer.CreatePeerForElement(anchor)
            .GetPattern(PatternInterface.ExpandCollapse);
    }

    private async Task WaitForBreadcrumbMenuToCloseAsync()
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        do
        {
            await Task.Delay(20);
            if (!VisualTreeHelper.GetOpenPopupsForXamlRoot(this._trail.XamlRoot).Any(popup =>
                    popup.Child is { } child && FindElement<Control>(child, "MenuFilterBox") is not null))
            {
                return;
            }
        } while (DateTime.UtcNow < deadline);

        throw new InvalidOperationException("The breadcrumb menu did not close.");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(UIElement))]
    private static bool IsVisible(UIElement element)
    {
        for (DependencyObject? current = element; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is UIElement { Visibility: Visibility.Collapsed })
            {
                return false;
            }
        }

        return true;
    }

    private sealed class TestLoader : IStringResourceLoader
    {
        public string Prefix { get; set; } = string.Empty;

        public string? GetString(string resourceName, string key)
        {
            return resourceName == "JPSoftworks.DesktopToolkit.BreadcrumbsBar"
                ? key switch
                {
                    "ChildrenOf" => $"{this.Prefix} child of {{0}}",
                    "MatchingLocations" => $"{this.Prefix} matches: {{0}}",
                    _ => $"{this.Prefix} {key}",
                }
                : null;
        }
    }
}
