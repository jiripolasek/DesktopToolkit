// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Controls.SearchableFlyouts.ControlTests;

public partial class App
{
    private async Task CheckMousePopupLifetime(bool? constrain, bool stock, bool compareStock)
    {
        Console.WriteLine("Mouse open, light-dismiss, invoke, and page removal.");
        ActivateForMouse(this._window);
        var ready = await this.AddControl(new Button { Content = "Ready", Margin = new Thickness(24) });
        await Settle();
        await ClickButton(ready, this._window);
        this._window.AppWindow.Hide();
        await Settle();
        var keeper = PopupResources.Capture();
        Log(0, "keeper", keeper);
        // Measure the SDK's cost of creating and closing one plain window.
        var plainButton = new Button { Content = "Close", HorizontalAlignment = HorizontalAlignment.Center };
        var plainWindow = new Window { Content = new Grid { Children = { plainButton } } };
        try
        {
            ActivateForMouse(plainWindow);
            await Until(() => plainButton.IsLoaded && plainButton.ActualWidth > 0);
            await Settle();
            await ClickButton(plainButton, plainWindow);
        }
        finally
        {
            plainWindow.Content = null;
            plainWindow.Close();
        }

        await Settle();
        var plainClosed = PopupResources.Capture();
        Log(0, "plain-host-closed", plainClosed);
        Check(plainClosed.WindowsFitWithin(keeper), "Closing the plain window left additional HWNDs.");
        var afterHostLimit = keeper with
        {
            CompositionHandles = plainClosed.CompositionHandles
                                 + Math.Max(0, plainClosed.CompositionHandles - keeper.CompositionHandles),
        };

        var content = new Grid();
        var remove = new Button
        {
            Content = "Remove page",
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(12),
        };
        content.Children.Add(remove);
        var host = new Window { Content = content, Title = "Mouse popup lifetime" };
        var retired = new List<(WeakReference<Page> Page, WeakReference<FlyoutBase> Flyout)>();
        string? retentionFailure = null;
        bool pointerReturnedToBaseline = false;
        const int cycles = 8;
        try
        {
            ActivateForMouse(host);
            await Until(() => remove.IsLoaded && remove.ActualWidth > 0);
            await Settle();
            await ClickButton(remove, host);
            await Settle();
            var probe = compareStock
                ? new Flyout
                {
                    Content = new Button { Content = "Probe" },
                    Placement = FlyoutPlacementMode.Top,
                    ShouldConstrainToRootBounds = false,
                    AreOpenCloseAnimationsEnabled = false
                }
                : null;
            PopupResources? probeBaseline = null;
            if (probe is not null)
            {
                probeBaseline = await SampleWithStockPointer(host, remove, probe, null);
                Log(0, "pointer-baseline", probeBaseline.Value);
                await Settle();
            }

            var baseline = PopupResources.Capture();
            Console.WriteLine("cycle,phase,popup,input,mit,composition,visible");
            Log(0, "baseline", baseline);
            // Mouse input can keep the most recent windowed popup until its host closes.
            int lastPopup = constrain == false ? 1 : 0;
            var limit = new PopupResources(
                baseline.PopupWindows + lastPopup, baseline.InputSites + lastPopup, baseline.MessageWindows + lastPopup,
                baseline.CompositionHandles);
            for (int cycle = 1; cycle <= cycles; cycle++)
            {
                retired.Add(await OpenAndRemovePageByMouse(host, remove, cycle, constrain, baseline.PopupWindows, stock, compareStock));
                bool warmup = constrain == false && cycle <= 2;
                var sample = await WaitForResources(
                    value => retentionFailure is not null
                             || (value.WindowsFitWithin(limit)
                                 && (compareStock || warmup || value.CompositionHandles <= limit.CompositionHandles)
                                 && OwnersReleased(retired.Count - 1)), requireStable: compareStock);
                Log(cycle, "collected", sample);
                if (warmup)
                {
                    limit = limit with { CompositionHandles = Math.Max(limit.CompositionHandles, sample.CompositionHandles) };
                }

                if (!(compareStock ? sample.WindowsFitWithin(limit) : sample.FitsWithin(limit)) || !OwnersReleased(retired.Count - 1))
                {
                    retentionFailure ??= $"Mouse cycle {cycle} retained an older owner or exceeded {limit}. Observed {sample}.";
                }
            }

            if (probe is not null)
            {
                var sample = await SampleWithStockPointer(host, remove, probe, probeBaseline);
                Log(cycles, "pointer-idle", sample);
                pointerReturnedToBaseline = probeBaseline is { } initial && sample.FitsWithin(initial);
            }
        }
        finally
        {
            host.Content = null;
            host.Close();
        }

        var closed = await WaitForResources(
            value => (compareStock ? value.WindowsFitWithin(afterHostLimit) : value.FitsWithin(afterHostLimit))
                     && OwnersReleased(retired.Count), requireStable: compareStock);
        // Give the surviving window one layout to drain releases queued during host shutdown.
        if (pointerReturnedToBaseline
            && closed.CompositionHandles > plainClosed.CompositionHandles
            && closed.VisiblePopupWindows == 0
            && closed.WindowsFitWithin(afterHostLimit)
            && OwnersReleased(retired.Count)
            && retentionFailure is null)
        {
            Log(cycles, "host-before-layout", closed);
            this._host.InvalidateMeasure();
            this._host.UpdateLayout();
            closed = await WaitForResources(value => value.FitsWithin(plainClosed) && OwnersReleased(retired.Count), requireStable: true);
        }

        Log(cycles, "host-closed", closed);
        Check(
            (compareStock ? closed.WindowsFitWithin(afterHostLimit) : closed.FitsWithin(afterHostLimit))
            && OwnersReleased(retired.Count)
            && retentionFailure is null,
            $"After mouse host shutdown, expected all owners released and at most {afterHostLimit}. Observed {closed}. {retentionFailure}");

        bool OwnersReleased(int flyoutsToCheck)
        {
            return retired.All(item => !item.Page.TryGetTarget(out _))
                   && retired.Take(flyoutsToCheck).All(item => !item.Flyout.TryGetTarget(out _));
        }
    }

    private static void ActivateForMouse(Window window)
    {
        if (window.AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsAlwaysOnTop = true;
        }

        window.Activate();
    }

    private static async Task<PopupResources> SampleWithStockPointer(Window host, Button anchor, Flyout probe, PopupResources? baseline)
    {
        var command = (Button)probe.Content;
        anchor.Flyout = probe;
        try
        {
            await ClickButton(anchor, host);
            await Until(() => probe.IsOpen && command.IsLoaded && command.ActualHeight > 0);
            await Settle();
            PopupResources.Capture(out var hwnd);
            Check(hwnd != 0, "The stock pointer probe has no visible native popup.");
            await ClickButton(command, host, popup: hwnd);
            var sample = await WaitForResources(IsSolePopup, requireStable: true);
            Check(IsSolePopup(sample), $"The stock pointer probe did not become the sole popup at idle. Observed {sample}.");
            return sample;
        }
        finally
        {
            probe.Hide();
            anchor.Flyout = null;
        }

        bool IsSolePopup(PopupResources value)
        {
            return value.VisiblePopupWindows == 1
                   && value.PopupWindows == 1
                   && (baseline is null || value.WindowsFitWithin(baseline.Value));
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewItem))]
    private static async Task<(WeakReference<Page>, WeakReference<FlyoutBase>)> OpenAndRemovePageByMouse(
        Window host,
        Button remove,
        int cycle,
        bool? constrain,
        int baselinePopups,
        bool stock,
        bool compareStock)
    {
        var toolkit = stock ? null : new SearchableItemsFlyout { Items = { new() { Text = "Run" } } };
        var command = stock ? new MenuFlyoutItem { Text = "Run" } : null;
        FlyoutBase menu = stock ? new MenuFlyout { Items = { command! } } : toolkit!;
        if (constrain is bool value)
        {
            menu.ShouldConstrainToRootBounds = value;
        }

        var anchor = new Button
        {
            Content = "Open menu",
            Flyout = menu,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(24),
        };
        var page = new Page { Content = anchor };
        var content = (Grid)host.Content;
        content.Children.Insert(0, page);
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var invocations = 0;
        menu.Opened += OnOpened;
        menu.Closed += OnClosed;
        if (command is not null)
        {
            command.Click += OnStockClick;
        }
        else
        {
            toolkit!.ItemInvoked += OnInvoked;
        }

        try
        {
            await Until(() => anchor.IsLoaded && anchor.ActualWidth > 0);
            await ClickButton(anchor, host);
            await opened.Task.WaitAsync(TimeSpan.FromSeconds(5));

            FrameworkElement? GetRow()
            {
                return (FrameworkElement?)command ?? GetItemsList(toolkit!).ContainerFromIndex(0) as ListViewItem;
            }

            await Until(() => menu.IsOpen && GetRow() is { IsLoaded: true, ActualHeight: > 0 }, "The mouse did not open the menu.");
            // Match the pause before the next click in the reported mouse sequence.
            await Task.Delay(450);
            var popup = CheckOpenPlacement(cycle, constrain, baselinePopups);
            bool invoke = cycle % 2 == 0;
            if (invoke)
            {
                await ClickElement(GetRow()!, host, popup);
            }
            else
            {
                await Until(() => PopupTestMouse.TryPointAt(remove, host, 0), "The mouse cannot reach the dismissal target.");
                PopupTestMouse.Click();
            }

            await Until(() => closed.Task.IsCompleted, $"The mouse did not close the menu during cycle {cycle}.");
            Check(invocations == (invoke ? 1 : 0), "The mouse did not dismiss or invoke the expected item.");
            await ClickButton(
                remove, host, () =>
                {
                    anchor.Flyout = null;
                    content.Children.Remove(page);
                });
            if (compareStock)
            {
                // Sample the closed popup while both runs still own their most recent flyout.
                var held = await WaitForResources(
                    value => value.VisiblePopupWindows == 0 && value.PopupWindows <= baselinePopups + 1, requireStable: true);
                Log(cycle, "closed-held", held);
                GC.KeepAlive(menu);
            }
        }
        finally
        {
            menu.Opened -= OnOpened;
            menu.Closed -= OnClosed;
            if (command is not null)
            {
                command.Click -= OnStockClick;
            }
            else
            {
                toolkit!.ItemInvoked -= OnInvoked;
            }
        }

        return (new(page), new(menu));

        void OnOpened(object? sender, object args)
        {
            opened.TrySetResult();
        }

        void OnClosed(object? sender, object args)
        {
            closed.TrySetResult();
        }

        void OnInvoked(SearchableItemsFlyout sender, FlyoutItemInvokedEventArgs args)
        {
            invocations++;
        }

        void OnStockClick(object sender, RoutedEventArgs args)
        {
            invocations++;
        }
    }

    private static async Task ClickButton(Button button, Window host, Action? onClick = null, nint popup = 0)
    {
        bool clicked = false;
        button.Click += OnClick;
        try
        {
            await Until(() => button.ActualWidth > 0);
            await ClickElement(button, host, popup);
            await Until(() => clicked, $"The {button.Content} button did not receive the mouse click.");
        }
        finally
        {
            button.Click -= OnClick;
        }

        void OnClick(object sender, RoutedEventArgs args)
        {
            onClick?.Invoke();
            clicked = true;
        }
    }

    private static async Task ClickElement(FrameworkElement element, Window host, nint popup = 0)
    {
        bool reached = false;
        PointerEventHandler onPointer = (_, _) => reached = true;
        element.AddHandler(UIElement.PointerMovedEvent, onPointer, true);
        element.PointerEntered += onPointer;
        try
        {
            await Until(
                () =>
                {
                    if (!reached)
                    {
                        PopupTestMouse.TryPointAt(element, host, popup);
                    }

                    return reached;
                }, $"The mouse did not reach {element.GetType().Name}.");
            PopupTestMouse.Click();
        }
        finally
        {
            element.PointerEntered -= onPointer;
            element.RemoveHandler(UIElement.PointerMovedEvent, onPointer);
        }
    }
}

internal static unsafe partial class PopupTestMouse
{
    internal static void Click()
    {
        if (GetCursorPos(out var point) == 0 || !IsTestWindow(point))
        {
            throw new InvalidOperationException("The mouse is outside the test window.");
        }

        const uint leftDown = 2, leftUp = 4;
        Input* clicks = stackalloc Input[2];
        clicks[0] = new() { Mouse = new() { Flags = leftDown } };
        clicks[1] = new() { Mouse = new() { Flags = leftUp } };
        if (SendInput(2, clicks, sizeof(Input)) != 2)
        {
            throw new InvalidOperationException("The test desktop did not accept the mouse click.");
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(FlyoutPresenter))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(MenuFlyoutPresenter))]
    internal static bool TryPointAt(FrameworkElement element, Window host, nint popup)
    {
        var hwnd = popup == 0 ? WinRT.Interop.WindowNative.GetWindowHandle(host) : popup;
        var origin = host.Content;
        if (popup != 0)
        {
            DependencyObject visual = element;
            while (visual is not (FlyoutPresenter or MenuFlyoutPresenter))
            {
                visual = VisualTreeHelper.GetParent(visual) ?? throw new InvalidOperationException("The popup row has no presenter.");
            }

            origin = (UIElement)visual;
        }

        var center = element.TransformToVisual(origin).TransformPoint(new(element.ActualWidth / 2, element.ActualHeight / 2));
        var scale = element.XamlRoot.RasterizationScale;
        var point = new Point { X = (int)(center.X * scale), Y = (int)(center.Y * scale) };
        if (ClientToScreen(hwnd, ref point) == 0)
        {
            throw new InvalidOperationException("The mouse target window has no client area.");
        }

        if (!IsTestWindow(point))
        {
            return false;
        }

        if (SetCursorPos(point.X, point.Y) == 0)
        {
            throw new InvalidOperationException($"Cannot target {element.GetType().Name} at {point.X},{point.Y} on the test desktop.");
        }

        const uint move = 1;
        Input motion = new() { Mouse = new() { X = 1, Flags = move } };
        if (SendInput(1, &motion, sizeof(Input)) != 1)
        {
            throw new InvalidOperationException("The test desktop did not accept the mouse move.");
        }

        return true;
    }

    private static bool IsTestWindow(Point point)
    {
        PopupResourceNative.GetWindowThreadProcessId(WindowFromPoint(point), out var owner);
        return owner == Environment.ProcessId;
    }

    [LibraryImport("user32.dll")]
    private static partial int GetCursorPos(out Point point);

    [LibraryImport("user32.dll")]
    private static partial nint WindowFromPoint(Point point);

    [LibraryImport("user32.dll")]
    private static partial int ClientToScreen(nint hwnd, ref Point point);

    [LibraryImport("user32.dll")]
    private static partial int SetCursorPos(int x, int y);

    [LibraryImport("user32.dll")]
    private static partial uint SendInput(uint count, Input* input, int size);

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X, Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int X, Y;
        public uint MouseData, Flags, Time;
        public nuint ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint Type;
        public MouseInput Mouse;
    }
}
