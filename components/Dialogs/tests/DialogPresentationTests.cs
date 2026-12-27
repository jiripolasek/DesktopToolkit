// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Controls.Samples;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Windows.UI.ViewManagement;
using WinRT;
using WinRT.Interop;
using static JPSoftworks.DesktopToolkit.Controls.Testing.ControlTestTrace;

namespace JPSoftworks.DesktopToolkit.Controls.Dialogs.ControlTests;

public partial class App
{
    [DynamicWindowsRuntimeCast(typeof(Button))]
    private async Task RenameSampleIgnoresOverlappingRequests(Grid root)
    {
        Begin();
        const uint enabledPopup = 6;
        const uint closeMessage = 0x0010;
        var owner = WindowNative.GetWindowHandle(this._window);
        var sample = new DialogRenameExample();
        var other = new DialogRenameExample();
        root.Children.Add(sample);
        root.Children.Add(other);
        try
        {
            await UntilAsync(() => sample.IsLoaded && other.IsLoaded);
            var modal = (Button)FindVisual(sample, e => AutomationProperties.GetAutomationId(e) == "ShowWindowedDialogButton")!;
            var inApp = (Button)FindVisual(other, e => AutomationProperties.GetAutomationId(e) == "ShowRenameDialogButton")!;
            for (var attempt = 0; attempt < 2; attempt++)
            {
                InvokeButton(modal);
                await UntilAsync(() => IsWindowEnabled(owner) == 0 && GetWindow(owner, enabledPopup) != owner && GetWindow(owner, enabledPopup) != 0);
                var child = GetWindow(owner, enabledPopup);
                await UntilAsync(() => IsWindow(child) != 0 && !IsCloaked(child));
                if (attempt == 0)
                {
                    // UI Automation can still invoke the disabled owner's buttons.
                    InvokeButton(modal);
                    InvokeButton(inApp);
                    await Task.Yield();
                    Check(GetWindow(owner, enabledPopup) == child && IsWindowEnabled(owner) == 0,
                        "A repeated sample request replaced the active modal.");
                }

                Check(PostMessage(child, closeMessage, 0, 0) != 0, "Could not dismiss the Rename sample.");
                var window = AppWindow.GetFromWindowId(Win32Interop.GetWindowIdFromWindow(child));
                await UntilAsync(() => !window.IsVisible && IsWindowEnabled(owner) != 0 && !ModalRequest.IsActive(root.XamlRoot));
                Check(!VisualTreeHelper.GetOpenPopupsForXamlRoot(root.XamlRoot).Any(),
                    "A repeated request opened a popup or left the owner dimmed.");
            }
        }
        finally
        {
            root.Children.Remove(other);
            root.Children.Remove(sample);
        }
    }

    private static async Task WindowResizeHonorsMaximums(Grid root)
    {
        Begin();
        foreach (var (maxWidth, maxHeight) in new[] { (480d, 300d), (480, double.PositiveInfinity), (double.PositiveInfinity, 300) })
        {
            var dialog = new Dialog("Save", new TextBox(), "Save") { MaxDialogWidth = maxWidth, MaxDialogHeight = maxHeight };
            var opened = NextOpen(dialog);
            var result = dialog.ShowWindowAsync(root);
            await WaitForOpenAsync(opened, result);
            try
            {
                var host = dialog.XamlRoot;
                var scale = host.RasterizationScale;
                var window = AppWindow.GetFromWindowId(host.ContentIslandEnvironment.AppWindowId);
                var surface = FindVisual(dialog, element => element.Name == "BackgroundElement")!;
                var caption = AppWindowTitleBar.IsCustomizationSupported() ? 32 : 0;
                var frame = window.Size.Height - window.ClientSize.Height;
                var sides = window.Size.Width - window.ClientSize.Width;
                foreach (var (width, height) in new[] { (620, 410), (320, 220), (590, 370) })
                {
                    window.Resize(new SizeInt32(sides + (int)(width * scale), frame + (int)((height + caption) * scale)));
                    await UntilAsync(() => Math.Abs(host.Size.Width - Math.Min(width, maxWidth)) <= 1
                        && Math.Abs(host.Size.Height - caption - Math.Min(height, maxHeight)) <= 1
                        && Math.Abs(surface.ActualWidth - host.Size.Width) <= 1
                        && Math.Abs(surface.ActualHeight + caption - host.Size.Height) <= 1);
                    Check(Math.Abs(surface.TransformToVisual(null).TransformPoint(default).Y - caption) <= 1,
                        "A resized dialog left a gap below its caption.");
                }
            }
            finally
            {
                dialog.Hide();
                await result.WaitAsync(TimeSpan.FromSeconds(10));
            }
        }
    }

    [DynamicWindowsRuntimeCast(typeof(ComboBox))]
    [DynamicWindowsRuntimeCast(typeof(TextBlock))]
    private static async Task FindFiltersAdaptToWidth(Grid root)
    {
        Begin();
        var dialog = new FindInRegistryDialog();
        var opened = NextOpen(dialog);
        var result = dialog.ShowWindowAsync(root, DialogWindowMode.Modeless);
        await WaitForOpenAsync(opened, result);
        try
        {
            var host = dialog.XamlRoot;
            var window = AppWindow.GetFromWindowId(host.ContentIslandEnvironment.AppWindowId);
            var original = window.Size;
            var originalWidth = host.Size.Width;
            var activity = (ComboBox)FindVisual(dialog, element => element.Name == "ActivityPicker")!;
            var modified = (ComboBox)FindVisual(dialog, element => element.Name == "ModifiedPicker")!;
            activity.SelectedIndex = activity.Items.Count - 1;
            modified.SelectedIndex = modified.Items.Count - 1;
            await UntilAsync(() => activity.ActualWidth > 0 && modified.ActualWidth > 0);
            var initialOffset = modified.TransformToVisual(activity).TransformPoint(default);
            if (new UISettings().TextScaleFactor == 1 && originalWidth >= 484)
            {
                Check(Math.Abs(initialOffset.Y) <= 1 && Math.Abs(initialOffset.X) >= activity.ActualWidth,
                    "The filters should share a row at the sample's default size.");
            }

            window.Resize(new SizeInt32(original.Width - window.ClientSize.Width + (int)(320 * host.RasterizationScale), original.Height));
            await UntilAsync(() => host.Size.Width <= 321
                && modified.TransformToVisual(activity).TransformPoint(default).Y >= activity.ActualHeight);
            foreach (var picker in new[] { activity, modified })
            {
                var text = (TextBlock)FindVisual(picker, element =>
                    element is TextBlock label && label.Text == (string)picker.SelectedItem)!;
                Check(!text.IsTextTrimmed && text.TransformToVisual(picker).TransformPoint(default).X + text.ActualWidth <= picker.ActualWidth,
                    $"The selected value of {picker.Header} overflowed its picker.");
            }

            window.Resize(new SizeInt32(original.Width, window.Size.Height));
            await UntilAsync(() => Math.Abs(host.Size.Width - originalWidth) <= 1
                && modified.TransformToVisual(activity).TransformPoint(default) == initialOffset);
            Check(activity.SelectedIndex == activity.Items.Count - 1 && modified.SelectedIndex == modified.Items.Count - 1,
                "Changing the filter layout reset the selection.");
        }
        finally
        {
            dialog.Hide();
            await result.WaitAsync(TimeSpan.FromSeconds(10));
        }
    }

    private static async Task DetachedOwnersCannotPresent(Grid root)
    {
        Begin();
        var owner = new Button();
        root.Children.Add(owner);
        await UntilAsync(() => owner.IsLoaded);
        var dialog = new Dialog("Detached", "Message");
        Task<ContentDialogResult> queued;
        using (await ModalPresentation.EnterAsync(root.XamlRoot))
        {
            ModalPresentation.BeginClose(root.XamlRoot);
            queued = dialog.ShowWindowAsync(owner);
            Check(!queued.IsCompleted, "The follow-up did not wait for the previous modal.");
            root.Children.Remove(owner);
            await UntilAsync(() => !owner.IsLoaded);
        }

        Check(await queued.WaitAsync(TimeSpan.FromSeconds(5)) == ContentDialogResult.None && dialog.XamlRoot is null,
            "The queued dialog opened after its owner unloaded.");
        Check(dialog.ShowAsync(owner).Exception?.InnerException is InvalidOperationException, "An unloaded owner opened a popup.");
        Check(dialog.ShowWindowAsync(owner).Exception?.InnerException is InvalidOperationException, "An unloaded owner opened a modal.");
        Check(dialog.ShowWindowAsync(owner, DialogWindowMode.Modeless).Exception?.InnerException is InvalidOperationException,
            "An unloaded owner opened a modeless window.");
        using var available = await ModalPresentation.EnterAsync(root.XamlRoot);
    }

    [DynamicWindowsRuntimeCast(typeof(ScrollViewer))]
    private static async Task WindowMinimumKeepsActionsReachable(Grid root)
    {
        Begin();
        var dialog = new Dialog("Save", new TextBox(), "Save") { MinDialogWidth = 610, MinDialogHeight = 375 };
        var opened = NextOpen(dialog);
        var result = dialog.ShowWindowAsync(root);
        await WaitForOpenAsync(opened, result);
        try
        {
            var host = dialog.XamlRoot;
            var scale = host.RasterizationScale;
            var window = AppWindow.GetFromWindowId(host.ContentIslandEnvironment.AppWindowId);
            var viewport = (ScrollViewer)FindVisual(dialog, element => element.Name == "PART_LayoutViewport")!;
            var close = GetButton(dialog, "CloseButton");
            await UntilAsync(() => Math.Abs(viewport.ActualWidth - 610) <= 1 && Math.Abs(viewport.ActualHeight - 375) <= 1);
            window.Resize(new SizeInt32((int)(320 * scale), (int)(235 * scale)));
            await UntilAsync(() => host.Size.Height < 300 && viewport.ActualWidth < 400);
            dialog.UpdateLayout();
            viewport.ChangeView(null, viewport.ScrollableHeight, null, true);
            await UntilAsync(() => viewport.VerticalOffset >= viewport.ScrollableHeight - 1);
            var point = close.TransformToVisual(null).TransformPoint(default);
            Check(point.Y >= 0 && point.Y + close.ActualHeight <= host.Size.Height,
                "Shrinking below MinDialogHeight made Close unreachable.");
            window.Resize(new SizeInt32((int)(720 * scale), (int)(520 * scale)));
            await UntilAsync(() => viewport.ActualHeight > 375 && viewport.ScrollableHeight == 0);
        }
        finally
        {
            dialog.Hide();
            await result.WaitAsync(TimeSpan.FromSeconds(10));
        }
    }

    private static async Task OnlyDialogPopupsBlockModalRequests(Grid root)
    {
        Begin();
        var field = new TextBox();
        var popup = new Popup { XamlRoot = root.XamlRoot, IsLightDismissEnabled = true, Child = field };
        AutomationProperties.SetIsDialog(popup, true);
        popup.IsOpen = true;
        try
        {
            await UntilAsync(() => field.IsLoaded);
            var dialog = new Dialog("Review", "Ready");
            var opened = NextOpen(dialog);
            var result = dialog.ShowWindowAsync(root);
            await WaitForOpenAsync(opened, result);
            dialog.Hide();
            await result.WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally
        {
            popup.IsOpen = false;
        }

        var inline = new ContentDialog { Title = "Inline", CloseButtonText = "Close" };
        root.Children.Add(inline);
        try
        {
            await UntilAsync(() => inline.IsLoaded);
            var ready = NextOpen(inline);
            var shown = inline.ShowAsync().AsTask();
            await WaitForOpenAsync(ready, shown);
            var blocked = new Dialog("Blocked", "Wait").ShowWindowAsync(root);
            Check(blocked.IsFaulted && blocked.Exception?.InnerException is InvalidOperationException,
                "A modal window overlapped a native popup from an inline ContentDialog.");
            inline.Hide();
            await shown.WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally
        {
            root.Children.Remove(inline);
        }
    }

    private static async Task SizeBindingsResolveOnLoading(Grid root)
    {
        Begin();
        var dialog = new Dialog("Save", new TextBox(), "Save");
        dialog.SetBinding(Dialog.DialogWidthProperty, new Binding { Path = new PropertyPath("Width"), Mode = BindingMode.TwoWay });
        dialog.SetBinding(Dialog.DialogHeightProperty, new Binding { Path = new PropertyPath("Height"), Mode = BindingMode.TwoWay });
        Border? data = null;
        dialog.Loading += (_, _) => dialog.DataContext = data;
        foreach (var (width, height) in new[] { (585, 333), (480, 290) })
        {
            data = new Border { Width = width, Height = height };
            var opened = NextOpen(dialog);
            var result = dialog.ShowAsync(root);
            await WaitForOpenAsync(opened, result);
            try
            {
                var surface = FindVisual(dialog, e => e.Name == "BackgroundElement")!;
                var expectedWidth = Math.Min(width, root.XamlRoot.Size.Width - 32);
                var expectedHeight = Math.Min(height, root.XamlRoot.Size.Height - 32);
                await UntilAsync(() => Math.Abs(surface.ActualWidth - expectedWidth) < 1
                    && Math.Abs(surface.ActualHeight - expectedHeight) < 1);
            }
            finally
            {
                dialog.Hide();
                await result.WaitAsync(TimeSpan.FromSeconds(10));
            }

            Check(data.Width == width && data.Height == height, "The dialog changed the runtime binding source.");
            data.Width = 430;
            await UntilAsync(() => dialog.DialogWidth == 430);
        }
    }

    private static async Task WindowIgnoresInheritedSizes(Grid root)
    {
        Begin();
        var source = new Border { Width = 700 };
        var dialog = new Dialog("Review", "Short", "Save") { Height = 600 };
        dialog.SetBinding(FrameworkElement.WidthProperty, new Binding
        {
            Source = source, Path = new PropertyPath(nameof(FrameworkElement.Width)), Mode = BindingMode.TwoWay
        });
        var opened = NextOpen(dialog);
        var result = dialog.ShowWindowAsync(root);
        await WaitForOpenAsync(opened, result);
        try
        {
            var handle = Win32Interop.GetWindowFromWindowId(dialog.XamlRoot.ContentIslandEnvironment.AppWindowId);
            var surface = FindVisual(dialog, element => element.Name == "BackgroundElement")!;
            var close = GetButton(dialog, "CloseButton");
            await UntilAsync(() => !IsCloaked(handle) && close.ActualWidth > 0);
            var bounds = dialog.XamlRoot.Size;
            var corner = close.TransformToVisual(dialog.XamlRoot.Content).TransformPoint(default);
            Check(corner.X + close.ActualWidth <= bounds.Width + 1 && corner.Y + close.ActualHeight <= bounds.Height + 1,
                "Inherited dimensions clipped the last button.");
            Check(Math.Abs(surface.ActualWidth - bounds.Width) <= 1 && bounds.Width <= 549 && bounds.Height < 600,
                "Inherited dimensions changed the automatic window size.");
            Check(source.Width == 700, "The window wrote its size through the inherited binding.");
        }
        finally
        {
            dialog.Hide();
            await result.WaitAsync(TimeSpan.FromSeconds(10));
        }

        Check(dialog.Width == 700 && dialog.Height == 600, "The inherited dimensions were lost on close.");
        source.Width = 680;
        await UntilAsync(() => dialog.Width == 680);
    }

    private static async Task WindowWidthResolvesBeforeReveal(Grid root)
    {
        Begin();
        const double estimate = 401;
        var owner = AppWindow.GetFromWindowId(root.XamlRoot.ContentIslandEnvironment.AppWindowId);
        foreach (var width in new[] { estimate, 473 })
        {
            var dialog = new Dialog("Save", new TextBox(), "Save") { DialogWidth = estimate };
            var initialWidth = 0;
            dialog.Loading += (_, _) =>
            {
                var window = AppWindow.GetFromWindowId(dialog.XamlRoot.ContentIslandEnvironment.AppWindowId);
                initialWidth = window.ClientSize.Width;
                dialog.DialogWidth = width;
            };

            var opened = NextOpen(dialog);
            var result = dialog.ShowWindowAsync(root);
            await WaitForOpenAsync(opened, result);
            try
            {
                var window = AppWindow.GetFromWindowId(dialog.XamlRoot.ContentIslandEnvironment.AppWindowId);
                var display = DisplayArea.GetFromWindowId(window.Id, DisplayAreaFallback.Nearest);
                var work = display.WorkArea;
                var frame = window.Size.Width - window.ClientSize.Width;
                var scale = dialog.XamlRoot.RasterizationScale;
                Check(initialWidth == Math.Min(Math.Ceiling(estimate * root.XamlRoot.RasterizationScale), work.Width - frame),
                    "The initial window width did not account for the frame.");
                Check(window.ClientSize.Width == Math.Min(Math.Ceiling(width * scale), work.Width - frame),
                    "The window ignored the width resolved during Loading.");
                var top = display.OuterBounds.Y + work.Y;
                var y = owner.Position.Y + (owner.Size.Height - window.Size.Height) / 2;
                Check(window.Position.Y == Math.Clamp(y, top, top + work.Height - window.Size.Height),
                    "The auto-height window was not centered on the owner at reveal.");
            }
            finally
            {
                dialog.Hide();
                await result.WaitAsync(TimeSpan.FromSeconds(10));
            }
        }
    }

    private static async Task RootSizeForNextOpening(Grid root)
    {
        Begin();
        foreach (var inherited in new[] { false, true })
        {
            var dialog = new BoundSizeDialog { XamlRoot = root.XamlRoot };
            ContentDialog native = dialog;
            var size = root.XamlRoot.Size;
            for (var pass = 0; pass < 2; pass++)
            {
                var opened = NextOpen(native);
                var result = inherited ? native.ShowAsync().AsTask() : native.ShowAsync(root);
                await WaitForOpenAsync(opened, result);
                try
                {
                    var surface = FindVisual(dialog, e => e.Name == "BackgroundElement")!;
                    await UntilAsync(() => surface.ActualWidth > 0 && dialog.IsLoaded);
                    if (pass == 0)
                    {
                        Check(dialog.Request.Width == 620 && dialog.Request.Height == 350,
                            "Opening changed the source before the next request.");
                        dialog.FlowDirection = FlowDirection.RightToLeft;
                        dialog.UpdateLayout();
                        Check(dialog.Request.Width == 620 && dialog.Request.Height == 350,
                            "Changing direction changed the binding source.");
                        dialog.FlowDirection = FlowDirection.LeftToRight;
                        dialog.UpdateLayout();
                        var original = surface.ActualSize;
                        dialog.Request.Width = size.Width;
                        dialog.Request.Height = size.Height;
                        dialog.UpdateLayout();
                        Check(surface.ActualSize == original, "Changing the requested size resized the open dialog.");
                        Check(dialog.Request.Width == size.Width && dialog.Request.Height == size.Height,
                            "A request matching the owner was overwritten.");
                    }
                    else
                    {
                        await UntilAsync(() => Math.Abs(surface.ActualWidth - (size.Width - 32)) < 1
                            && Math.Abs(surface.ActualHeight - (size.Height - 32)) < 1);
                    }
                }
                finally
                {
                    dialog.Hide();
                    await result.WaitAsync(TimeSpan.FromSeconds(10));
                }

                Check(dialog.Request.Width == size.Width && dialog.Request.Height == size.Height,
                    "The next opening size was lost on dismissal.");
            }
        }
    }

    private async Task NativePopupOwnership(Grid root)
    {
        Begin();
        var dialog = new Dialog("Review", "Ready", "Save")
        {
            XamlRoot = root.XamlRoot, Severity = DialogSeverity.Warning, Subject = "Report"
        };
        ContentDialog native = dialog;
        var opened = NextOpen(native);
        var result = native.ShowAsync().AsTask();
        await WaitForOpenAsync(opened, result);
        try
        {
            var popup = VisualTreeHelper.GetOpenPopupsForXamlRoot(root.XamlRoot).Single(p => p.Child == dialog);
            var original = AutomationProperties.GetName(popup);
            dialog.Subject = "Budget";
            dialog.Severity = DialogSeverity.Error;
            Check(original != AutomationProperties.GetName(popup)
                && AutomationProperties.GetName(popup) == AutomationProperties.GetName(dialog),
                "The popup kept its original accessible name.");
            AutomationProperties.SetName(dialog, "Explicit name");
            dialog.Subject = "Other";
            Check(AutomationProperties.GetName(popup) == "Explicit name", "The popup lost the explicit automation name.");
            var blocked = new Dialog("Blocked", "Wait").ShowWindowAsync(root);
            Check(blocked.IsFaulted && blocked.Exception?.InnerException is InvalidOperationException,
                "A modal window opened over an inherited popup.");
            var child = new Window { Content = new Grid() };
            try
            {
                var modal = child.ShowModalAsync(this._window);
                Check(modal.IsFaulted && modal.Exception?.InnerException is InvalidOperationException && !child.AppWindow.IsVisible,
                    "A custom window opened over an inherited popup.");
            }
            finally
            {
                child.Close();
            }
        }
        finally
        {
            native.Hide();
            await result.WaitAsync(TimeSpan.FromSeconds(10));
        }
    }

    [DynamicWindowsRuntimeCast(typeof(OverlappedPresenter))]
    private async Task CloseDeferralSurvivesLayout(Grid root, bool stock)
    {
        Begin();
        var owner = WindowNative.GetWindowHandle(this._window);
        var first = new TextBox();
        var second = new TextBox();
        ContentDialog dialog = stock ? new ContentDialog() : new Dialog();
        dialog.Title = "Save";
        dialog.CloseButtonText = "Cancel";
        dialog.PrimaryButtonText = "Save";
        dialog.Content = new StackPanel { Children = { first, second } };
        ContentDialogClosingDeferral? pending = null;
        ContentDialogClosingEventArgs? closing = null;
        dialog.Closing += (_, args) =>
        {
            closing = args;
            pending = args.GetDeferral();
            if (args.Result == ContentDialogResult.None)
            {
                second.Focus(FocusState.Programmatic);
            }
        };

        var opened = NextOpen(dialog);
        var result = dialog.ShowWindowAsync(root);
        await WaitForOpenAsync(opened, result);
        var window = AppWindow.GetFromWindowId(dialog.XamlRoot.ContentIslandEnvironment.AppWindowId);
        Check(window.Presenter is OverlappedPresenter { IsResizable: true }, "The dialog cannot be resized by hand.");
        dialog.Hide();
        await UntilAsync(() => pending is not null);
        Check(first.Focus(FocusState.Programmatic), "Could not move focus during Closing.");
        window.Resize(new SizeInt32(window.Size.Width + 40, window.Size.Height));
        await Task.Delay(350);
        Check(!result.IsCompleted && window.IsVisible && IsWindowEnabled(owner) == 0
            && VisualTreeHelper.GetOpenPopupsForXamlRoot(root.XamlRoot).Count == 1, "The window closed with a pending deferral.");
        closing!.Cancel = true;
        pending!.Complete();
        pending = null;
        Check(window.IsVisible && !result.IsCompleted, "A deferred veto was lost.");
        InvokeButton(dialog, "PrimaryButton");
        await UntilAsync(() => pending is not null);
        Check(closing!.Result == ContentDialogResult.Primary, "Retry did not start a fresh close.");
        pending!.Complete();
        Check(await result.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.Primary && IsWindowEnabled(owner) != 0,
            "The accepted retry did not close the window and release its owner.");
    }

    private async Task CompiledSizeBindings(Grid root)
    {
        Begin();
        var window = this._window.AppWindow;
        var original = window.Size;
        var scale = root.XamlRoot.RasterizationScale;
        try
        {
            window.Resize(new SizeInt32((int)(860 * scale), (int)(570 * scale)));
            await UntilAsync(() => root.XamlRoot.Size.Width > 660 && root.XamlRoot.Size.Height > 390);
            foreach (var mode in new[] { "Owner", "Inherited", "Window" })
            {
                var dialog = new BoundSizeDialog();
                ContentDialog native = dialog;
                if (mode == "Inherited")
                {
                    native.XamlRoot = root.XamlRoot;
                }

                await VerifyAsync(620, 350);
                if (mode != "Window")
                {
                    await VerifyAsync(460, 310);
                }

                async Task VerifyAsync(double width, double height)
                {
                    var ready = NextOpen(native);
                    var task = mode switch
                    {
                        "Inherited" => native.ShowAsync().AsTask(),
                        "Window" => native.ShowWindowAsync(root),
                        _ => native.ShowAsync(root)
                    };
                    await WaitForOpenAsync(ready, task);
                    try
                    {
                        var surface = FindVisual(native, e => e.Name == "BackgroundElement")!;
                        await UntilAsync(() => surface.ActualWidth > 0);
                        Check(dialog.Request.Width == width && dialog.Request.Height == height,
                            $"WinUI wrote the host size back to x:Bind ({mode}, {dialog.Request.Width}x{dialog.Request.Height}).");

                        bool MatchesOpeningSize()
                        {
                            if (mode != "Window")
                            {
                                return Math.Abs(surface.ActualWidth - width) < 1 && Math.Abs(surface.ActualHeight - height) < 1;
                            }

                            // An extended title bar can leave XAML one physical pixel shorter than the client area.
                            var host = native.XamlRoot;
                            var client = AppWindow.GetFromWindowId(host.ContentIslandEnvironment.AppWindowId).ClientSize;
                            var caption = dialog.WindowCaption?.ActualHeight ?? 0;
                            return client.Width == Math.Ceiling(width * host.RasterizationScale)
                                && client.Height == Math.Ceiling((height + caption) * host.RasterizationScale)
                                && Math.Abs(surface.ActualWidth - host.Size.Width) < 1
                                && Math.Abs(surface.ActualHeight + caption - host.Size.Height) < 1
                                && Math.Abs(surface.ActualHeight - height) <= 1;
                        }

                        await UntilAsync(MatchesOpeningSize);

                        if (mode == "Owner" && width == 620)
                        {
                            var current = root.XamlRoot.Size.Width;
                            window.Resize(new SizeInt32(window.Size.Width - (int)(40 * scale), window.Size.Height));
                            await UntilAsync(() => root.XamlRoot.Size.Width < current);
                            Check(dialog.Request.Width == width && dialog.Request.Height == height,
                                "Resizing the owner changed a two-way source.");
                        }

                        dialog.Request.Width = 460;
                        dialog.Request.Height = 310;
                        await Task.Yield();
                        native.UpdateLayout();
                        Check(MatchesOpeningSize(),
                            "The opening size changed with the binding.");
                    }
                    finally
                    {
                        native.Hide();
                        await task.WaitAsync(TimeSpan.FromSeconds(10));
                    }

                    Check(dialog.Request.Width == 460 && dialog.Request.Height == 310 && dialog.DialogWidth == 460 && dialog.DialogHeight == 310,
                        "Closing the dialog changed the requested next size.");
                }
            }

            var exact = new BoundSizeDialog();
            exact.Request.Width = root.XamlRoot.Size.Width;
            var exactOpened = NextOpen(exact);
            var exactResult = exact.ShowAsync(root);
            await WaitForOpenAsync(exactOpened, exactResult);
            try
            {
                await UntilAsync(() => exact.IsLoaded);
                Check(exact.DialogWidth == root.XamlRoot.Size.Width && exact.Request.Width == exact.DialogWidth,
                    "An initial request equal to the owner width was discarded.");
            }
            finally
            {
                exact.Hide();
                await exactResult.WaitAsync(TimeSpan.FromSeconds(10));
            }

            var large = new Dialog("Save", new TextBox(), "Save") { MinDialogWidth = 1200, MinDialogHeight = 950 };
            var opened = NextOpen(large);
            var result = large.ShowAsync(root);
            await WaitForOpenAsync(opened, result);
            var footer = GetButton(large, "CloseButton");
            await UntilAsync(() => footer.ActualWidth > 0);
            var limit = footer.TransformToVisual(null).TransformPoint(default);
            Check(limit.X >= 0 && limit.Y >= 0 && limit.X + footer.ActualWidth <= root.ActualWidth
                && limit.Y + footer.ActualHeight <= root.ActualHeight, "An oversized minimum put Cancel outside the owner.");
            large.Hide();
            await result.WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally
        {
            window.Resize(original);
        }
    }

    [DynamicWindowsRuntimeCast(typeof(ScrollViewer))]
    private static async Task ShortConfirmationScrolls(Grid root)
    {
        Begin();
        foreach (var content in new[] { null, string.Empty })
        {
            var dialog = new Dialog("Confirm", content, "Delete", "Keep")
            {
                DialogWidth = 290, DialogHeight = 115, SecondaryButtonText = "Check details"
            };
            var opened = NextOpen(dialog);
            var result = dialog.ShowAsync(root);
            await WaitForOpenAsync(opened, result);
            try
            {
                var outer = (ScrollViewer)FindVisual(dialog, e => e.Name == "PART_LayoutViewport")!;
                await UntilAsync(() => outer.ScrollableHeight > 0);
                Check(outer.IsTabStop, "The overflowing dialog cannot be reached with Tab.");
                outer.ChangeView(null, outer.ScrollableHeight, null, true);
                await UntilAsync(() => outer.VerticalOffset >= outer.ScrollableHeight - 1);
                var action = GetButton(dialog, "CloseButton");
                var y = action.TransformToVisual(outer).TransformPoint(default).Y;
                Check(y >= 0 && y + action.ActualHeight <= outer.ActualHeight, "The last action cannot be reached.");
            }
            finally
            {
                dialog.Hide();
                await result.WaitAsync(TimeSpan.FromSeconds(10));
            }
        }
    }
}
