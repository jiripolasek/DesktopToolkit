// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Controls.SearchableFlyouts.ControlTests;

public partial class App
{
    // The control creates the child internally. Observe its public Closing and Closed events.
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_submenu")]
    private static extern ref SearchableItemsFlyout? GetOpenSubmenu(SearchableItemsFlyout menu);

    private async Task SubmenuCloseIsRaisedOnceAfterCancellation()
    {
        var root = new SearchableItemsFlyout { Items = { new() { Text = "First", Items = { new() { Text = "Run" } } } } };
        var anchor = await this.AddControl(new Button { Flyout = root });
        try
        {
            await ShowFlyout(root, anchor);
            await ExpandOnlyGroup(() => GetItemsList(root));
            await Until(() => SubmenuList(anchor)?.ContainerFromIndex(0) is not null);
            var child = GetOpenSubmenu(root)!;
            var row = FrameworkElementAutomationPeer.CreatePeerForElement(GetItemsList(root)).GetChildren()[0];
            var group = (IExpandCollapseProvider)row.GetPattern(PatternInterface.ExpandCollapse);
            int closing = 0;
            int closed = 0;
            child.Closing += OnClosing;
            child.Closed += OnClosed;
            try
            {
                group.Collapse();
                Check(child.IsOpen && closing == 1 && closed == 0, "Canceling the close should keep the submenu open.");
                child.Hide();
                Check(!child.IsOpen, "The second close should be accepted.");
                group.Collapse();
                await Until(() => closed == 1);
                Check(closing == 2, $"Expected two close requests including the cancellation, observed {closing}.");
                group.Expand();
                await Until(() => SubmenuList(anchor)?.ContainerFromIndex(0) is not null);
            }
            finally
            {
                child.Closing -= OnClosing;
                child.Closed -= OnClosed;
            }

            void OnClosing(FlyoutBase sender, FlyoutBaseClosingEventArgs args)
            {
                args.Cancel = ++closing == 1;
            }

            void OnClosed(object? sender, object args)
            {
                closed++;
            }
        }
        finally
        {
            if (root.IsOpen)
            {
                await DismissFlyout(root);
            }

            anchor.Flyout = null;
            this._host.Children.Remove(anchor);
        }
    }

    private async Task WindowedSiblingSubmenusReusePopup()
    {
        var home = await this.AddControl(new Button { Content = "Home" });
        home.Focus(FocusState.Programmatic);
        var before = await WaitForResources(_ => true, requireStable: true);
        var (owner, model, provider) = await this.SwitchWindowedSiblings();
        home.Focus(FocusState.Programmatic);
        var idle = await WaitForResources(value =>
            value.WindowsFitWithin(before) && !owner.TryGetTarget(out _) && !model.TryGetTarget(out _));
        Check(
            idle.WindowsFitWithin(before) && !owner.TryGetTarget(out _) && !model.TryGetTarget(out _),
            $"Discarded menu alive={owner.TryGetTarget(out _)}, baseline={before}, idle={idle}.");
        GC.KeepAlive(provider);
    }

    private async Task ReplacingWindowContentReleasesWindowedSubmenu()
    {
        await this.CheckWindowContentReplacement(stockFirst: true);
        await this.CheckWindowContentReplacement(stockFirst: false);
    }

    private async Task CheckWindowContentReplacement(bool stockFirst)
    {
        var originalWindows = new HashSet<PopupWindow>();
        var baseline = await WaitForResources(_ => true, requireStable: true, windows: originalWindows);
        var replacement = new Button { Content = "Home" };
        var observedWindows = new HashSet<PopupWindow>();
        var liveWindows = new HashSet<PopupWindow>();
        try
        {
            var (stock, toolkit) = await ReplaceHost();
            observedWindows.UnionWith(stock.Windows);
            observedWindows.UnionWith(toolkit.Windows);
            await Until(() => replacement.IsLoaded);
            replacement.Focus(FocusState.Programmatic);
            var idle = await WaitForResources(value => Released(value) && !stock.IsAlive && !toolkit.IsAlive, windows: liveWindows);
            stock.CheckClosedAndCollected("MenuFlyout");
            toolkit.CheckClosedAndCollected("Toolkit");
            Check(idle.VisiblePopupWindows == baseline.VisiblePopupWindows, $"A discarded popup is still visible. {idle}");

            var remaining = liveWindows.Except(originalWindows).ToArray();
            Check(remaining.All(observedWindows.Contains), $"Window replacement left an unaccounted HWND. {idle}");
            foreach (var kind in Enum.GetValues<PopupWindowKind>())
            {
                var stockCount = remaining.Count(w => w.Kind == kind && stock.Windows.Contains(w));
                var toolkitCount = remaining.Count(w => w.Kind == kind && toolkit.Windows.Contains(w));
                Check(
                    toolkitCount <= stockCount,
                    $"Window replacement retained extra {kind} HWNDs at idle. Stock={stockCount}, Toolkit={toolkitCount}. {idle}");
            }
        }
        finally
        {
            this._window.Content = this._host;
            await Until(() => this._host.IsLoaded);
        }

        var restored = await WaitForResources(Released, windows: liveWindows);
        Check(Released(restored), $"Restoring window content left popup HWNDs. Baseline={baseline}, restored={restored}.");

        bool Released(PopupResources sample)
        {
            return sample.WindowsFitWithin(baseline) && !observedWindows.Overlaps(liveWindows);
        }

        async Task<(DiscardedSubmenu Stock, DiscardedSubmenu Toolkit)> ReplaceHost()
        {
            // Both roots stay constrained. Only each explicit windowed child creates a bridge.
            var command = new MenuFlyoutItem { Text = "Run" };
            var stockChild = new MenuFlyout
            {
                ShouldConstrainToRootBounds = false, AreOpenCloseAnimationsEnabled = false, Items = { command }
            };
            var row = new Button { Content = "More", Flyout = stockChild };
            var stockRoot = new Flyout { Content = row, ShouldConstrainToRootBounds = true, AreOpenCloseAnimationsEnabled = false };
            var stockAnchor = await this.AddControl(new Button { Flyout = stockRoot });
            var menu = new SearchableItemsFlyout
            {
                Items = { new() { Text = "More", ShouldConstrainToRootBounds = false, Items = { new() { Text = "Run" } } } }
            };
            var anchor = await this.AddControl(new Button { Flyout = menu });
            var stock = new DiscardedSubmenu(stockRoot);
            var toolkit = new DiscardedSubmenu(menu);
            if (stockFirst)
            {
                await ExerciseStock();
                await ExerciseToolkit();
            }
            else
            {
                await ExerciseToolkit();
                await ExerciseStock();
            }

            Check(!stock.Windows.Overlaps(toolkit.Windows), "The two menus must own distinct HWNDs before window replacement.");
            stockAnchor.Flyout = null;
            anchor.Flyout = null;
            this._window.Content = replacement;
            GC.KeepAlive(stockRoot);
            GC.KeepAlive(menu);
            return (stock, toolkit);

            async Task ExerciseStock()
            {
                var before = PopupResources.CaptureWindows();
                for (var visit = 1; visit <= 2; visit++)
                {
                    await ShowFlyout(stockRoot, stockAnchor);
                    await Until(
                        () => row.IsLoaded && row.ActualWidth > 0 && row.ActualHeight > 0,
                        $"The stock submenu anchor was not laid out on visit {visit}.");
                    stockChild.ShowAt(row);
                    await Until(
                        () => stockChild.IsOpen && command.IsLoaded && command.ActualHeight > 0,
                        $"The stock submenu did not show its command on visit {visit}.");
                    stock.ObserveOpen(stockChild, before);

                    // WinUI can deliver the anchor's Unloaded event after the root's Closed event.
                    var unloaded = false;
                    row.Unloaded += OnUnloaded;
                    try
                    {
                        await DismissFlyout(stockRoot);
                        await Until(
                            () => unloaded && !stockChild.IsOpen && !command.IsLoaded,
                            $"The stock submenu did not finish unloading after visit {visit}.");
                    }
                    finally
                    {
                        row.Unloaded -= OnUnloaded;
                    }

                    void OnUnloaded(object sender, RoutedEventArgs args)
                    {
                        unloaded = true;
                    }
                }
            }

            async Task ExerciseToolkit()
            {
                var before = PopupResources.CaptureWindows();
                await ReopenOnlySubmenu(menu, anchor, () => toolkit.ObserveOpen(GetOpenSubmenu(menu)!, before));
            }
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBox))]
    private async Task<(WeakReference<SearchableItemsFlyout>, WeakReference<SearchableFlyoutItem>, IInvokeProvider)>
        SwitchWindowedSiblings()
    {
        var first = new SearchableFlyoutItem
        {
            Text = "First", ShouldConstrainToRootBounds = false, Items = { new() { Text = "First command" } }
        };
        var second = new SearchableFlyoutItem
        {
            Text = "Second", ShouldConstrainToRootBounds = false, Items = { new() { Text = "Second command" } }
        };
        var menu = new SearchableItemsFlyout { Items = { first, second } };
        var anchor = new Button { Content = "Menu", Flyout = menu };
        var page = await this.AddControl(new Page { Content = anchor });
        this._window.Activate();
        await ShowFlyout(menu, anchor);
        var handles = new HashSet<nint>();
        await Settle();
        IInvokeProvider? retiredCommand = null;
        var invocations = new List<SearchableFlyoutItem>();
        menu.ItemInvoked += OnInvoked;
        var dismissed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        menu.Closed += OnClosed;
        try
        {
            var peers = FrameworkElementAutomationPeer.CreatePeerForElement(GetItemsList(menu)).GetChildren();
            var groups = peers.Select(peer => (IExpandCollapseProvider)peer.GetPattern(PatternInterface.ExpandCollapse)).ToArray();
            for (var i = 0; i < 8; i++)
            {
                var name = i % 2 == 0 ? first.Text : second.Text;
                groups[i % 2].Expand();
                await Until(
                    () => SubmenuList(anchor) is { } list
                          && list.ContainerFromIndex(0) is not null
                          && FrameworkElementAutomationPeer.CreatePeerForElement(list).GetChildren().SingleOrDefault()?.GetName()
                          == name + " command", $"The sibling submenu did not display {name}.");
                var filter = (TextBox)FindNamedElement(SubmenuPopup(anchor, 1)!.Child, "FilterBox")!;
                Check(
                    filter.Text == string.Empty && AutomationProperties.GetName(filter).Contains(name),
                    $"The sibling submenu kept the previous filter or accessible name for {name}.");
                var leaf = FrameworkElementAutomationPeer.CreatePeerForElement(SubmenuList(anchor)!).GetChildren().Single();
                if (i == 0)
                {
                    retiredCommand = (IInvokeProvider)leaf.GetPattern(PatternInterface.Invoke);
                }
                else if (i == 1)
                {
                    try
                    {
                        retiredCommand!.Invoke();
                        throw new InvalidOperationException("The retired command provider accepted an invocation.");
                    }
                    catch (Exception error) when (error.HResult == unchecked((int)0x80040201))
                    {
                    }

                    Check(invocations.Count == 0 && menu.IsOpen, "The retired command changed the active menu.");
                }

                filter.Text = name;
                var opened = PopupResources.Capture(out var hwnd);
                Check(hwnd != 0 && opened.VisiblePopupWindows == 1, "The sibling submenu did not open windowed.");
                handles.Add(hwnd);
            }

            var active = FrameworkElementAutomationPeer.CreatePeerForElement(SubmenuList(anchor)!).GetChildren().Single();
            ((IInvokeProvider)active.GetPattern(PatternInterface.Invoke)).Invoke();
            await dismissed.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await Until(() => SubmenuPopup(anchor, 1) is null);
            Check(invocations.Count == 1 && invocations[0] == second.Items[0], "The rebound submenu invoked the wrong command.");
        }
        finally
        {
            menu.ItemInvoked -= OnInvoked;
            menu.Closed -= OnClosed;
            if (menu.IsOpen)
            {
                await DismissFlyout(menu);
            }

            anchor.Flyout = null;
            this._host.Children.Remove(page);
        }

        Console.WriteLine($"Eight sibling submenu opens used {handles.Count} distinct popup HWNDs.");
        Check(handles.Count == 1, "Switching sibling groups created another native popup.");
        return (new(menu), new(first.Items[0]), retiredCommand!);

        void OnInvoked(SearchableItemsFlyout sender, FlyoutItemInvokedEventArgs args)
        {
            invocations.Add(args.InvokedItem);
        }

        void OnClosed(object? sender, object args)
        {
            dismissed.TrySetResult();
        }
    }

    private async Task SubmenuHandoffHonorsCurrentRequest()
    {
        var first = new SearchableFlyoutItem { Text = "A", ShouldConstrainToRootBounds = true, Items = { new() { Text = "A1" } } };
        var second = new SearchableFlyoutItem { Text = "B", ShouldConstrainToRootBounds = false, Items = { new() { Text = "B1" } } };
        var third = new SearchableFlyoutItem { Text = "C", ShouldConstrainToRootBounds = true, Items = { new() { Text = "C1" } } };
        var menu = new SearchableItemsFlyout { ShouldConstrainToRootBounds = false, Items = { first, second, third } };
        var anchor = await this.AddControl(new Button { Flyout = menu });
        await ShowFlyout(menu, anchor);
        try
        {
            var peers = FrameworkElementAutomationPeer.CreatePeerForElement(GetItemsList(menu)).GetChildren();
            var groups = peers.Select(peer => (IExpandCollapseProvider)peer.GetPattern(PatternInterface.ExpandCollapse)).ToArray();
            groups[0].Expand();
            await WaitForGroup("A1", true);
            groups[1].Expand();
            groups[2].Expand();
            await WaitForGroup("C1", true);
            groups[1].Expand();
            await WaitForGroup("B1", false);
            groups[2].Expand();
            await WaitForGroup("C1", true);
            groups[1].Expand();
            await WaitForGroup("B1", false);
            this._host.LayoutUpdated += ExpandThirdGroup;
            try
            {
                groups[0].Expand();
                this._host.InvalidateMeasure();
                this._host.UpdateLayout();
                await WaitForGroup("C1", true);
            }
            finally
            {
                this._host.LayoutUpdated -= ExpandThirdGroup;
            }

            groups[1].Expand();
            await WaitForGroup("B1", false);
            groups[0].Expand();
            groups[0].Collapse();
            await Until(() => SubmenuPopup(anchor, 1) is null && menu.IsOpen);
            groups[1].Expand();
            await WaitForGroup("B1", false);
            groups[0].Expand();
            await DismissFlyout(menu);
            await Until(() => SubmenuPopup(anchor, 1) is null);
            await ShowFlyout(menu, anchor);
            await Until(() => GetItemsList(menu).ContainerFromIndex(1) is not null);
            var reopened = FrameworkElementAutomationPeer.CreatePeerForElement(GetItemsList(menu)).GetChildren()[1];
            ((IExpandCollapseProvider)reopened.GetPattern(PatternInterface.ExpandCollapse)).Expand();
            await WaitForGroup("B1", false);
            int attempts = 0;
            this._host.LayoutUpdated += TryHide;
            menu.Closing += Cancel;
            try
            {
                this._host.InvalidateMeasure();
                this._host.UpdateLayout();
                Check(menu.IsOpen && attempts is > 0 and < 5, "A canceled close kept invalidating layout.");
            }
            finally
            {
                this._host.LayoutUpdated -= TryHide;
                menu.Closing -= Cancel;
            }

            void ExpandThirdGroup(object? sender, object args)
            {
                this._host.LayoutUpdated -= ExpandThirdGroup;
                groups[2].Expand();
            }

            void TryHide(object? sender, object args)
            {
                if (++attempts < 5)
                {
                    menu.Hide();
                }
            }

            static void Cancel(FlyoutBase sender, FlyoutBaseClosingEventArgs args)
            {
                args.Cancel = true;
                var queue = sender.DispatcherQueue;
                Check(queue.TryEnqueue(() => queue.EnqueueEventLoopExit()), "Unable to exit the nested dispatcher loop.");
                queue.RunEventLoop(DispatcherRunOptions.QuitOnlyLocalLoop, null);
            }
        }
        finally
        {
            if (menu.IsOpen)
            {
                await DismissFlyout(menu);
            }
        }

        Task WaitForGroup(string name, bool constrained)
        {
            return Until(
                () => SubmenuPopup(anchor, 1)?.IsConstrainedToRootBounds == constrained
                      && SubmenuList(anchor) is { } list
                      && list.ContainerFromIndex(0) is not null
                      && FrameworkElementAutomationPeer.CreatePeerForElement(list).GetChildren().SingleOrDefault()?.GetName() == name,
                $"The handoff did not show {name} with constrained={constrained}.");
        }
    }

    private async Task RemovedWindowedGroupIsCollectible()
    {
        var menu = new SearchableItemsFlyout();
        var anchor = await this.AddControl(new Button { Flyout = menu });
        var baseline = await WaitForResources(_ => true, requireStable: true);
        var retired = await OpenAndRemoveGroup();
        var idle = await WaitForResources(value => value.WindowsFitWithin(baseline) && !retired.TryGetTarget(out _));
        Check(
            idle.WindowsFitWithin(baseline) && !retired.TryGetTarget(out _),
            $"A removed group or its popup survived while the root menu was still alive. Baseline={baseline}, idle={idle}.");
        GC.KeepAlive(menu);

        async Task<WeakReference<SearchableFlyoutItem>> OpenAndRemoveGroup()
        {
            var group = new SearchableFlyoutItem
            {
                Text = "Remove", ShouldConstrainToRootBounds = false, Items = { new() { Text = "Run" } }
            };
            menu.Items.Add(group);
            await ReopenOnlySubmenu(menu, anchor);
            menu.Items.Remove(group);
            return new(group);
        }
    }

    private async Task RemovingRetainedModelReleasesCachedSubmenu()
    {
        var group = new SearchableFlyoutItem { Text = "More", ShouldConstrainToRootBounds = false, Items = { new() { Text = "Run" } } };
        var menu = new SearchableItemsFlyout { Items = { group } };
        var anchor = await this.AddControl(new Button { Flyout = menu });
        await CheckRetirement(() => menu.Items.Remove(group), "removing the group");

        var source = new ObservableCollection<SearchableFlyoutItem> { group };
        menu.ItemsSource = source;
        await CheckRetirement(source.Clear, "resetting the source");
        source.Add(group);
        await CheckRetirement(() => source[0] = new() { Text = "Other" }, "replacing the group");
        source[0] = group;
        await CheckRetirement(() => menu.ItemsSource = null, "replacing the source");

        var list = new List<SearchableFlyoutItem> { group };
        menu.ItemsSource = list;
        await CheckRetirement(list.Clear, "removing from a non-observable source");
        menu.ItemsSource = null;
        menu.Items.Add(group);
        await CheckRetirement(() => group.ShouldConstrainToRootBounds = true, "constraining the group");
        group.ShouldConstrainToRootBounds = false;
        await CheckRetirement(group.ClearRootBoundsOverride, "restoring inherited placement");
        group.ShouldConstrainToRootBounds = false;
        await CheckRetirement(group.Items.Clear, "removing the group's last child");
        GC.KeepAlive(group);
        GC.KeepAlive(source);
        GC.KeepAlive(menu);

        async Task CheckRetirement(Action retire, string action)
        {
            await ShowFlyout(menu, anchor);
            await ExpandOnlyGroup(() => GetItemsList(menu));
            await Until(() => SubmenuList(anchor)?.ContainerFromIndex(0) is not null);
            var child = new WeakReference<SearchableItemsFlyout>(GetOpenSubmenu(menu)!);
            await DismissFlyout(menu);
            retire();
            await WaitForResources(sample => !child.TryGetTarget(out _));
            Check(!child.TryGetTarget(out _), $"The cached submenu survived {action} while its model and parent were retained.");
        }
    }

    private async Task ResetDuringFinalizationReleasesWindowedBranch()
    {
        var source = new ObservableCollection<SearchableFlyoutItem>();
        var menu = new SearchableItemsFlyout { ItemsSource = source };
        var anchor = await this.AddControl(new Button { Flyout = menu });
        FinalizationRoot? holder = null;
        source.CollectionChanged += CollectDuringReset;
        source.Add(
            new()
            {
                Text = "Outer",
                ShouldConstrainToRootBounds = false,
                Items = { new() { Text = "Inner", Items = { new() { Text = "Run" } } } },
            });
        var group = new WeakReference<SearchableFlyoutItem>(source[0]);
        var child = await OpenBranch();
        await Settle();
        holder = new(source[0]);
        await Task.Run(source.Clear);
        Check(!group.TryGetTarget(out _) && !child.TryGetTarget(out _), "The reset did not exercise a finalizing branch.");
        GC.KeepAlive(menu);

        void CollectDuringReset(object? sender, NotifyCollectionChangedEventArgs args)
        {
            if (args.Action == NotifyCollectionChangedAction.Reset)
            {
                GC.KeepAlive(holder);
                holder = null;
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
        }

        async Task<WeakReference<SearchableItemsFlyout>> OpenBranch()
        {
            await ShowFlyout(menu, anchor);
            await ExpandOnlyGroup(() => GetItemsList(menu));
            await Until(() => SubmenuList(anchor)?.ContainerFromIndex(0) is not null);
            await ExpandOnlyGroup(() => SubmenuList(anchor));
            await Until(() => SubmenuList(anchor, 2)?.ContainerFromIndex(0) is not null);
            var result = new WeakReference<SearchableItemsFlyout>(GetOpenSubmenu(menu)!);
            await DismissFlyout(menu);
            return result;
        }
    }

    private async Task NestedWindowedSubmenuReusesPopupAfterReopen()
    {
        var nested = new SearchableFlyoutItem { Text = "Nested", Items = { new() { Text = "Run" } } };
        var removed = new SearchableFlyoutItem { Text = "More", ShouldConstrainToRootBounds = false, Items = { nested } };
        var kept = new SearchableFlyoutItem
        {
            Text = "Keep", ShouldConstrainToRootBounds = false, Items = { new() { Text = "Keep command" } }
        };
        var menu = new SearchableItemsFlyout { Items = { kept, removed } };
        var anchor = await this.AddControl(new Button { Flyout = menu });
        try
        {
            await ShowFlyout(menu, anchor);
            await ExpandRootGroup(0, "Keep command");
            var shared = new WeakReference<SearchableItemsFlyout>(GetOpenSubmenu(menu)!);
            await ExpandNestedBranch();
            var grandchild = new WeakReference<SearchableItemsFlyout>(GetOpenSubmenu(GetOpenSubmenu(menu)!)!);
            await DismissFlyout(menu);
            await Settle();

            await ShowFlyout(menu, anchor);
            await ExpandNestedBranch();
            Check(
                IsCurrent(grandchild, GetOpenSubmenu(GetOpenSubmenu(menu)!)),
                "Reopening the same branch created a second windowed grandchild.");
            await DismissFlyout(menu);
            menu.Items.Remove(removed);
            await WaitForResources(sample => !grandchild.TryGetTarget(out _));
            Check(!grandchild.TryGetTarget(out _), "The retained sibling kept the removed branch's grandchild alive.");

            await ShowFlyout(menu, anchor);
            await ExpandRootGroup(0, "Keep command");
            Check(IsCurrent(shared, GetOpenSubmenu(menu)), "Removing a sibling discarded the surviving group's shared popup.");
            GC.KeepAlive(removed);
        }
        finally
        {
            if (menu.IsOpen)
            {
                await DismissFlyout(menu);
            }
        }

        async Task ExpandNestedBranch()
        {
            await ExpandRootGroup(1, "Nested");
            await ExpandOnlyGroup(() => SubmenuList(anchor));
            await Until(() => SubmenuList(anchor, 2)?.ContainerFromIndex(0) is not null);
        }

        async Task ExpandRootGroup(int index, string expectedChild)
        {
            await Until(() => GetItemsList(menu).ContainerFromIndex(index) is not null);
            var row = FrameworkElementAutomationPeer.CreatePeerForElement(GetItemsList(menu)).GetChildren()[index];
            ((IExpandCollapseProvider)row.GetPattern(PatternInterface.ExpandCollapse)).Expand();
            await Until(() =>
                SubmenuList(anchor) is { } list
                && list.ContainerFromIndex(0) is not null
                && FrameworkElementAutomationPeer.CreatePeerForElement(list).GetChildren().SingleOrDefault()?.GetName() == expectedChild);
        }

        static bool IsCurrent(WeakReference<SearchableItemsFlyout> expected, SearchableItemsFlyout? current)
        {
            return expected.TryGetTarget(out var previous) && ReferenceEquals(previous, current);
        }
    }

    private static async Task ReopenOnlySubmenu(SearchableItemsFlyout menu, Button anchor, Action? observeOpen = null)
    {
        for (int visit = 0; visit < 2; visit++)
        {
            await ShowFlyout(menu, anchor);
            await ExpandOnlyGroup(() => GetItemsList(menu));
            await Until(() => SubmenuList(anchor)?.ContainerFromIndex(0) is not null);
            observeOpen?.Invoke();
            await DismissFlyout(menu);
        }
    }

    private async Task CheckPopupLifetime()
    {
        var args = Environment.GetCommandLineArgs();
        bool? constrain = args.Contains("--constrained") ? true : args.Contains("--windowed") ? false : null;
        bool stock = args.Contains("--stock");
        bool compareStock = stock || args.Contains("--compare-stock");
        Check(!compareStock || constrain == false, "The stock comparison requires explicit windowed placement.");
        var placement = constrain switch { true => "constrained", false => "windowed", null => "library default" };
        Console.WriteLine(
            $"Native AOT={!RuntimeFeature.IsDynamicCodeSupported}, placement={placement}, control={(stock ? "WinUI MenuFlyout" : "Toolkit")}");
        Check(!args.Contains("--require-native-aot") || !RuntimeFeature.IsDynamicCodeSupported, "The release check requires Native AOT.");
        if (compareStock)
        {
            using var process = Process.GetCurrentProcess();
            var modules = process.Modules;
            var xaml = GetModuleIdentity(modules, "Microsoft.UI.Xaml.dll");
            var input = GetModuleIdentity(modules, "Microsoft.UI.Input.dll");
            Console.WriteLine($"Runtime WinUI={xaml}, Input={input}, OS={Environment.OSVersion.Version}");
        }

        if (args.Contains("--mouse"))
        {
            await this.CheckMousePopupLifetime(constrain, stock, compareStock);
            return;
        }

        this._window.Activate();
        var home = await this.AddControl(new Button { Content = "Home" });
        home.Focus(FocusState.Programmatic);
        if (args.Contains("--siblings"))
        {
            Check(compareStock, "The sibling check requires a windowed comparison.");
            int menus = args.Contains("--repeat-siblings") ? 5 : 1;
            Console.WriteLine("cycle,phase,popup,input,mit,composition,visible");
            for (int menu = 0; menu < menus; menu++)
            {
                Console.WriteLine($"Sibling menu {menu + 1} of {menus}.");
                await this.CheckSiblingLifetime(home, stock, menu * 8);
            }

            return;
        }

        var baseline = PopupResources.Capture();
        var retired = new List<(WeakReference<Page> Page, WeakReference<FlyoutBase> Flyout)>();
        const int cycles = 8;
        Console.WriteLine("cycle,phase,popup,input,mit,composition,visible");
        Log(0, "baseline", baseline);
        for (var cycle = 1; cycle <= cycles; cycle++)
        {
            retired.Add(
                stock
                    ? await this.OpenAndRemoveStockMenuPage(cycle, baseline.PopupWindows)
                    : await this.OpenAndRemoveMenuPage(cycle, constrain, baseline.PopupWindows));
            home.Focus(FocusState.Programmatic);
            var sample = await WaitForResources(IsReleased, requireStable: compareStock);
            Log(cycle, "collected", sample);
            Check(IsReleased(sample), $"Cycle {cycle} retained a popup owner or native resources. Observed {sample}.");
        }

        var idle = await WaitForResources(IsReleased, requireStable: compareStock);
        Log(cycles, "idle", idle);
        var livePages = retired.Count(item => item.Page.TryGetTarget(out _));
        var liveFlyouts = retired.Count(item => item.Flyout.TryGetTarget(out _));
        Console.WriteLine($"Retained at idle: {livePages} pages, {liveFlyouts} root flyouts.");
        Check(
            compareStock ? idle.WindowsFitWithin(baseline) : idle.FitsWithin(baseline),
            $"Native resources exceeded the pre-open baseline. Baseline {baseline}. Observed {idle}.");
        Check(livePages == 0 && liveFlyouts == 0, "A discarded page or flyout survived teardown.");

        bool IsReleased(PopupResources value)
        {
            return (compareStock ? value.WindowsFitWithin(baseline) : value.FitsWithin(baseline))
                   && retired.All(item => !item.Page.TryGetTarget(out _) && !item.Flyout.TryGetTarget(out _));
        }
    }

    private static string GetModuleIdentity(ProcessModuleCollection modules, string name)
    {
        var module = modules.Cast<ProcessModule>().Single(candidate =>
            string.Equals(candidate.ModuleName, name, StringComparison.OrdinalIgnoreCase));
        using var file = File.OpenRead(module.FileName);
        return $"{module.FileVersionInfo.FileVersion} (SHA256 {Convert.ToHexString(SHA256.HashData(file))})";
    }

    private static async Task Settle()
    {
        for (var i = 0; i < 6; i++)
        {
            await Task.Run(() =>
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            });
            await Task.Delay(60);
        }
    }

    private static async Task<PopupResources> WaitForResources(
        Func<PopupResources, bool> settled,
        bool requireStable = false,
        HashSet<PopupWindow>? windows = null)
    {
        var elapsed = Stopwatch.StartNew();
        PopupResources? previous = null;
        while (true)
        {
            await Settle();
            var sample = PopupResources.Capture(out _, windows);
            bool stable = !requireStable || sample == previous;
            if (settled(sample) && stable)
            {
                return sample;
            }

            if (elapsed.Elapsed >= TimeSpan.FromSeconds(15))
            {
                Check(stable, $"Native resource counts did not settle. Last samples were {previous} and {sample}.");
                return sample;
            }

            previous = sample;
        }
    }

    private async Task<(WeakReference<Page>, WeakReference<FlyoutBase>)> OpenAndRemoveMenuPage(
        int cycle,
        bool? constrain,
        int baselinePopups)
    {
        var leaf = new SearchableFlyoutItem { Text = "Run" };
        var group = new SearchableFlyoutItem { Text = "More", Items = { leaf } };
        var menu = new SearchableItemsFlyout { Items = { new() { Text = "Commands", Items = { group } } } };
        if (constrain is bool value)
        {
            menu.ShouldConstrainToRootBounds = value;
        }

        var anchor = new Button { Content = "Open", Flyout = menu };
        var page = await this.AddControl(new Page { Content = anchor });
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var invocations = 0;
        menu.Closed += OnClosed;
        menu.ItemInvoked += OnInvoked;
        try
        {
            menu.ShowAt(anchor);
            await ExpandOnlyGroup(() => GetItemsList(menu));
            await ExpandOnlyGroup(() => SubmenuList(anchor));
            await Until(() => SubmenuList(anchor, 2)?.ContainerFromIndex(0) is not null);
            CheckOpenPlacement(cycle, constrain, baselinePopups);
            bool invoke = cycle % 2 == 0;
            if (invoke)
            {
                var list = FrameworkElementAutomationPeer.CreatePeerForElement(SubmenuList(anchor, 2)!);
                var command = (IInvokeProvider)list.GetChildren().Single().GetPattern(PatternInterface.Invoke);
                command.Invoke();
            }
            else
            {
                menu.Hide();
            }

            await closed.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Check(invocations == (invoke ? 1 : 0), "Unexpected number of root ItemInvoked events.");
        }
        finally
        {
            menu.Closed -= OnClosed;
            menu.ItemInvoked -= OnInvoked;
            if (menu.IsOpen)
            {
                menu.Hide();
            }

            anchor.Flyout = null;
            this._host.Children.Remove(page);
        }

        return (new(page), new(menu));

        void OnClosed(object? sender, object args)
        {
            closed.TrySetResult();
        }

        void OnInvoked(SearchableItemsFlyout sender, FlyoutItemInvokedEventArgs args)
        {
            Check(ReferenceEquals(menu, sender) && ReferenceEquals(leaf, args.InvokedItem), "The wrong nested item reached the root menu.");
            invocations++;
        }
    }

    private async Task<(WeakReference<Page>, WeakReference<FlyoutBase>)> OpenAndRemoveStockMenuPage(int cycle, int baselinePopups)
    {
        var command = new MenuFlyoutItem { Text = "Run" };
        var more = new MenuFlyoutSubItem { Text = "More", Items = { command } };
        var commands = new MenuFlyoutSubItem { Text = "Commands", Items = { more } };
        var root = new MenuFlyout { ShouldConstrainToRootBounds = false, Items = { commands } };
        var anchor = new Button { Content = "Open", Flyout = root };
        var page = await this.AddControl(new Page { Content = anchor });
        var invocations = 0;
        command.Click += OnClick;
        try
        {
            root.ShowAt(anchor);
            await Until(() => root.IsOpen && commands.IsLoaded);
            ExpandStockGroup(commands);
            await Until(() => more.IsLoaded);
            ExpandStockGroup(more);
            await Until(() => command.IsLoaded && command.ActualHeight > 0);
            CheckOpenPlacement(cycle, false, baselinePopups);
            bool invoke = cycle % 2 == 0;
            if (invoke)
            {
                ((IInvokeProvider)FrameworkElementAutomationPeer.CreatePeerForElement(command).GetPattern(PatternInterface.Invoke))
                    .Invoke();
            }
            else
            {
                root.Hide();
            }

            await Until(() => !root.IsOpen && !command.IsLoaded && !more.IsLoaded && !commands.IsLoaded);
            Check(invocations == (invoke ? 1 : 0), "Unexpected number of stock command invocations.");
        }
        finally
        {
            command.Click -= OnClick;
            root.Hide();
            anchor.Flyout = null;
            this._host.Children.Remove(page);
        }

        return (new(page), new(root));

        void OnClick(object sender, RoutedEventArgs args)
        {
            invocations++;
        }
    }

    private static void ExpandStockGroup(MenuFlyoutSubItem group)
    {
        ((IExpandCollapseProvider)FrameworkElementAutomationPeer.CreatePeerForElement(group).GetPattern(PatternInterface.ExpandCollapse))
            .Expand();
    }

    private async Task CheckSiblingLifetime(Button home, bool stock, int firstCycle)
    {
        var baseline = await WaitForResources(_ => true, requireStable: true);
        Log(firstCycle, "baseline", baseline);
        var owner = await this.ExerciseSiblingMenu(home, stock, firstCycle);
        home.Focus(FocusState.Programmatic);
        var idle = await WaitForResources(value => value.WindowsFitWithin(baseline) && !owner.TryGetTarget(out _), requireStable: true);
        Log(firstCycle + 8, "idle", idle);
        // WinUI can defer destruction of hidden popup windows until the next layout.
        if (idle.PopupWindows > baseline.PopupWindows && idle.VisiblePopupWindows == 0 && !owner.TryGetTarget(out _))
        {
            this._host.InvalidateMeasure();
            this._host.UpdateLayout();
            idle = await WaitForResources(_ => true, requireStable: true);
            Log(firstCycle + 8, "after-layout", idle);
        }

        Check(
            idle.VisiblePopupWindows == 0 && idle.WindowsFitWithin(baseline) && !owner.TryGetTarget(out _),
            $"Discarded sibling menu alive={owner.TryGetTarget(out _)}, baseline={baseline}, idle={idle}.");
    }

    private async Task<WeakReference<FlyoutBase>> ExerciseSiblingMenu(Button home, bool stock, int firstCycle)
    {
        var names = new[] { "First", "Second" };
        MenuFlyoutSubItem[] groups = stock
            ? names.Select(name => new MenuFlyoutSubItem { Text = name, Items = { new MenuFlyoutItem { Text = name + " command" } }, })
                .ToArray()
            : [];
        var toolkit = stock ? null : new SearchableItemsFlyout();
        FlyoutBase menu = stock ? new MenuFlyout { Items = { groups[0], groups[1] } } : toolkit!;
        if (toolkit is not null)
        {
            foreach (var name in names)
            {
                toolkit.Items.Add(new() { Text = name, Items = { new() { Text = name + " command" } } });
            }
        }

        menu.ShouldConstrainToRootBounds = false;
        var anchor = new Button { Content = "Open", Flyout = menu };
        var page = await this.AddControl(new Page { Content = anchor });
        try
        {
            for (int cycle = 1; cycle <= 8; cycle++)
            {
                int index = (cycle - 1) % 2;
                if (!menu.IsOpen)
                {
                    menu.ShowAt(anchor);
                    await Until(() =>
                        menu.IsOpen && (stock ? groups[index].IsLoaded : GetItemsList(toolkit!)?.ContainerFromIndex(index) is not null));
                }

                var peer = stock
                    ? FrameworkElementAutomationPeer.CreatePeerForElement(groups[index])
                    : FrameworkElementAutomationPeer.CreatePeerForElement(GetItemsList(toolkit!)).GetChildren()[index];
                var group = (IExpandCollapseProvider)peer.GetPattern(PatternInterface.ExpandCollapse);
                group.Expand();
                await Until(
                    () => stock
                        ? groups[index].Items[0].IsLoaded && !groups[1 - index].Items[0].IsLoaded
                        : SubmenuList(anchor) is { } list
                          && list.ContainerFromIndex(0) is not null
                          && FrameworkElementAutomationPeer.CreatePeerForElement(list).GetChildren().SingleOrDefault()?.GetName()
                          == names[index] + " command", $"The active sibling was not {names[index]} at cycle {cycle}.");
                var open = await WaitForResources(value => value.VisiblePopupWindows == 2, requireStable: true);
                Log(firstCycle + cycle, "open", open);
                Check(open.VisiblePopupWindows == 2, "Expected a visible root and one sibling submenu.");

                if (cycle is 3 or 7)
                {
                    group.Collapse();
                    await Until(() => VisualTreeHelper.GetOpenPopupsForXamlRoot(anchor.XamlRoot).Count == 1 && menu.IsOpen);
                }
                else if (cycle is 4 or 8)
                {
                    if (cycle == 8)
                    {
                        await this.DismissDuringLayout(menu);
                    }
                    else
                    {
                        await DismissFlyout(menu);
                    }

                    await Until(() => !menu.IsOpen && VisualTreeHelper.GetOpenPopupsForXamlRoot(anchor.XamlRoot).Count == 0);
                    home.Focus(FocusState.Programmatic);
                }
                else
                {
                    continue;
                }

                bool collapsed = cycle is 3 or 7;
                int expectedVisible = collapsed ? 1 : 0;
                var sample = await WaitForResources(value => value.VisiblePopupWindows == expectedVisible, requireStable: true);
                Log(firstCycle + cycle, collapsed ? "collapsed" : "closed-held", sample);
                Check(
                    menu.IsOpen == collapsed && sample.VisiblePopupWindows == expectedVisible,
                    $"Expected {expectedVisible} visible popups after sibling switch {cycle}, observed {sample.VisiblePopupWindows}.");
            }
        }
        finally
        {
            if (menu.IsOpen)
            {
                await DismissFlyout(menu);
            }

            anchor.Flyout = null;
            this._host.Children.Remove(page);
        }

        return new(menu);
    }

    private async Task DismissDuringLayout(FlyoutBase menu)
    {
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        menu.Closed += OnClosed;
        this._host.LayoutUpdated += OnLayoutUpdated;
        try
        {
            this._host.InvalidateMeasure();
            this._host.UpdateLayout();
            await closed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally
        {
            this._host.LayoutUpdated -= OnLayoutUpdated;
            menu.Closed -= OnClosed;
        }

        void OnLayoutUpdated(object? sender, object args)
        {
            this._host.LayoutUpdated -= OnLayoutUpdated;
            menu.Hide();
        }

        void OnClosed(object? sender, object args)
        {
            closed.TrySetResult();
        }
    }

    private static nint CheckOpenPlacement(int cycle, bool? constrain, int baselinePopups)
    {
        var open = PopupResources.Capture(out var visiblePopup);
        Log(cycle, "open", open);
        Check(
            constrain == false ? visiblePopup != 0 : visiblePopup == 0 && open.PopupWindows == baselinePopups,
            $"The open menu did not exercise the requested popup placement. Baseline {baselinePopups}, open {open.PopupWindows} HWNDs.");
        return visiblePopup;
    }

    private static void Log(int cycle, string phase, PopupResources sample)
    {
        Console.WriteLine(
            $"{cycle},{phase},{sample.PopupWindows},{sample.InputSites},{sample.MessageWindows},{sample.CompositionHandles},{sample.VisiblePopupWindows}");
    }

    private sealed class DiscardedSubmenu(FlyoutBase root)
    {
        private readonly WeakReference<FlyoutBase> _root = new(root);
        private WeakReference<FlyoutBase>? _child;
        private int _closes;

        internal HashSet<PopupWindow> Windows { get; } = [];

        internal bool IsAlive => this._root.TryGetTarget(out _) || this._child?.TryGetTarget(out _) == true;

        internal void ObserveOpen(FlyoutBase child, HashSet<PopupWindow> before)
        {
            var openWindows = new HashSet<PopupWindow>();
            var resources = PopupResources.Capture(out var hwnd, openWindows);
            Check(resources.VisiblePopupWindows == 1 && hwnd != 0, "Expected exactly one windowed submenu.");
            this.Windows.UnionWith(openWindows.Except(before));
            Check(this.Windows.Contains(new(hwnd, PopupWindowKind.Popup)), "The visible HWND did not belong to this submenu.");
            if (this._child is null)
            {
                this._child = new(child);
                child.Closed += this.OnClosed;
            }
            else
            {
                Check(
                    this._child.TryGetTarget(out var previous) && ReferenceEquals(previous, child), "The submenu changed between visits.");
            }
        }

        internal void CheckClosedAndCollected(string control)
        {
            bool rootAlive = this._root.TryGetTarget(out _);
            bool childAlive = this._child?.TryGetTarget(out _) == true;
            Check(
                this._closes == 2 && !rootAlive && !childAlive,
                $"{control} after window replacement: child Closed={this._closes}/2, root alive={rootAlive}, child alive={childAlive}.");
        }

        private void OnClosed(object? sender, object args)
        {
            this._closes++;
        }
    }

    private sealed class FinalizationRoot(SearchableFlyoutItem group)
    {
        ~FinalizationRoot() => GC.KeepAlive(group);
    }
}
