// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Input;
using JPSoftworks.DesktopToolkit.Controls.Testing;
using JPSoftworks.DesktopToolkit.Localization;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.Graphics;
using WinRT;
using WinRT.Interop;
using static JPSoftworks.DesktopToolkit.Controls.Testing.ControlTestTrace;

namespace JPSoftworks.DesktopToolkit.Controls.Dialogs.ControlTests;

public partial class App : Application
{
    private Window _window = null!;

    public App()
    {
        this.InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var root = new Grid();
        root.Loaded += this.RunChecks;
        this._window = new Window { Content = root };
        ControlTestTrace.Start(this._window);
        this._window.AppWindow.IsShownInSwitchers = false;
        this._window.Activate();
    }

    [DynamicWindowsRuntimeCast(typeof(Grid))]
    private async void RunChecks(object sender, RoutedEventArgs args)
    {
        var root = (Grid)sender;
        root.Loaded -= this.RunChecks;
        var originalLoader = ToolkitLocalization.StringResourceLoader;
        try
        {
            Check(new Dialog().CloseButtonText == "Cancel", "The embedded string catalog did not supply the default label.");
            DialogDefaultsAndWindowMode(root);
            Console.WriteLine("PASS DialogDefaultsAndWindowMode");
            var loader = new TestStrings();
            ToolkitLocalization.StringResourceLoader = loader;
            this.LocalizedDefaultsRefreshWithoutReplacingOverrides(root, loader);
            Console.WriteLine("PASS LocalizedDefaultsRefreshWithoutReplacingOverrides");
            await this.XamlContentAndStylesApply(root);
            Console.WriteLine("PASS XamlContentAndStylesApply");
            this.CustomDialogKeepsTemplateSpacing(root);
            Console.WriteLine("PASS CustomDialogKeepsTemplateSpacing");
            await DialogSurfacesFollowTheme(root);
            Console.WriteLine("PASS DialogSurfacesFollowTheme");
            await HeaderFollowsContentAndTitle(root);
            Console.WriteLine("PASS HeaderFollowsContentAndTitle");
            this.LegacyHeaderClearsDivider(root);
            Console.WriteLine("PASS LegacyHeaderClearsDivider");
            await ShortMessagesKeepHeadingAndIconTogether(root);
            Console.WriteLine("PASS ShortMessagesKeepHeadingAndIconTogether");
            await this.LayoutWidthAcrossHosts(root);
            Console.WriteLine("PASS LayoutWidthAcrossHosts");
            await WindowHeightFollowsContent(root);
            Console.WriteLine("PASS WindowHeightFollowsContent");
            await WindowHeightFollowsWorkArea();
            Console.WriteLine("PASS WindowHeightFollowsWorkArea");
            await HeaderDecorationsPreserveNativeTitle(root);
            Console.WriteLine("PASS HeaderDecorationsPreserveNativeTitle");
            await DefaultLayoutAdaptsToNarrowWidths(root);
            Console.WriteLine("PASS DefaultLayoutAdaptsToNarrowWidths");
            await this.StretchedButtonsFollowVisibleActions(root);
            Console.WriteLine("PASS StretchedButtonsFollowVisibleActions");
            await this.ContentDialogOpensAndDisplaysValidation(root);
            Console.WriteLine("PASS ContentDialogOpensAndDisplaysValidation");
            await InitialFocusWaitsForField(root);
            Console.WriteLine("PASS InitialFocusWaitsForField");
            await LayoutFollowsContentDialogFocusOrder(root);
            Console.WriteLine("PASS LayoutFollowsContentDialogFocusOrder");
            await LayoutValidationPreservesInput(root);
            Console.WriteLine("PASS LayoutValidationPreservesInput");
            await ValidatorFaultReachesCaller(root);
            Console.WriteLine("PASS ValidatorFaultReachesCaller");
            await this.LayoutCanMoveBetweenPresentationModes(root);
            Console.WriteLine("PASS LayoutCanMoveBetweenPresentationModes");
            MissingWindowOwnerIsRejected();
            Console.WriteLine("PASS MissingWindowOwnerIsRejected");
            await WindowVisibilityFollowsContent(root, DialogWindowMode.Modal);
            await WindowVisibilityFollowsContent(root, DialogWindowMode.Modeless);
            Console.WriteLine("PASS WindowVisibilityFollowsContent");
            await this.WindowRevealFailureReleasesOwner(root, DialogWindowMode.Modal);
            await this.WindowRevealFailureReleasesOwner(root, DialogWindowMode.Modeless);
            Console.WriteLine("PASS WindowRevealFailureReleasesOwner");
            await this.SmokeOverlayFollowsModalWindow(root);
            Console.WriteLine("PASS SmokeOverlayFollowsModalWindow");
            await this.NativeCloseVetoLeavesModalUsable(root);
            Console.WriteLine("PASS NativeCloseVetoLeavesModalUsable");
            await this.CancelRestoresOwnerAfterWindowSwitch(root);
            Console.WriteLine("PASS CancelRestoresOwnerAfterWindowSwitch");
            await this.SeverityWindowCanFollowDismissal(root, windowed: true);
            await this.SeverityWindowCanFollowDismissal(root, windowed: true, useCaption: true);
            await this.SeverityWindowCanFollowDismissal(root, windowed: false);
            Console.WriteLine("PASS SeverityWindowCanFollowDismissal");
            await this.ModelessWindowsKeepOwnerInteractive(root);
            Console.WriteLine("PASS ModelessWindowsKeepOwnerInteractive");
            await this.NativeCloseWinsOverValidationOnOwnerActivation(root);
            Console.WriteLine("PASS NativeCloseWinsOverValidationOnOwnerActivation");
            await OwnerShutdownClosesDialog();
            Console.WriteLine("PASS OwnerShutdownClosesDialog");
            await OwnerShutdownDismissesContentDialog();
            Console.WriteLine("PASS OwnerShutdownDismissesContentDialog");
            await OwnerShutdownReleasesLayout(root);
            Console.WriteLine("PASS OwnerShutdownReleasesLayout");
            DialogPositionUsesVirtualScreenCoordinates();
            Console.WriteLine("PASS DialogPositionUsesVirtualScreenCoordinates");
            await this.PendingValidationIsCanceledOnDismiss(root);
            Console.WriteLine("PASS PendingValidationIsCanceledOnDismiss");
            await DismissalWinsOverLateValidationFailure(root);
            Console.WriteLine("PASS DismissalWinsOverLateValidationFailure");
            await NativeOverlayDismissalWinsOverLateValidationFailure(root);
            Console.WriteLine("PASS NativeOverlayDismissalWinsOverLateValidationFailure");
            await PrimaryCannotRunAgainDuringClose(root);
            Console.WriteLine("PASS PrimaryCannotRunAgainDuringClose");
            await DismissalBlocksPrimary(root);
            Console.WriteLine("PASS DismissalBlocksPrimary");
            await PrimaryCanRetryAfterCloseVeto(root);
            Console.WriteLine("PASS PrimaryCanRetryAfterCloseVeto");
            await CanceledValidationCanRetryAfterCloseVeto(root);
            Console.WriteLine("PASS CanceledValidationCanRetryAfterCloseVeto");
            await ProvisionalCloseVetoDoesNotRepeatValidation(root);
            Console.WriteLine("PASS ProvisionalCloseVetoDoesNotRepeatValidation");
            await RepeatedCloseVetoesLeaveSaveAvailable(root);
            Console.WriteLine("PASS RepeatedCloseVetoesLeaveSaveAvailable");
            await RejectedRetryCannotCommitPrimary(root);
            Console.WriteLine("PASS RejectedRetryCannotCommitPrimary");
            await this.OverlayResizesWithOwner(root);
            Console.WriteLine("PASS OverlayResizesWithOwner");
            await this.CompactDialogsKeepBodyAndActionsReachable(root);
            Console.WriteLine("PASS CompactDialogsKeepBodyAndActionsReachable");
            await this.ImplicitDialogStyleCanHideCancel(root);
            Console.WriteLine("PASS ImplicitDialogStyleCanHideCancel");
            await EscapeDismissesWithoutLayoutFocus(root);
            Console.WriteLine("PASS EscapeDismissesWithoutLayoutFocus");
        }
        catch (Exception error)
        {
            Fail(error.Message);
            Console.Error.WriteLine(error);
            Environment.ExitCode = 1;
        }
        finally
        {
            ToolkitLocalization.StringResourceLoader = originalLoader;
            this._window.Close();
        }
    }

    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [DynamicWindowsRuntimeCast(typeof(Grid))]
    [DynamicWindowsRuntimeCast(typeof(TextBlock))]
    private static async Task DefaultLayoutAdaptsToNarrowWidths(Grid root)
    {
        Begin();
        var field = new TextBox { Text = "Example" };
        var layout = new DialogLayout
        {
            Width = 440,
            Height = 400,
            Title = "Export",
            Content = field,
            PrimaryButtonText = "Export",
            SecondaryButtonText = "Export without annotations"
        };
        root.Children.Add(layout);
        try
        {
            layout.ApplyTemplate();
            var visual = (FrameworkElement)VisualTreeHelper.GetChild(layout, 0);
            var actions = (Grid)visual.FindName("PART_Actions");
            var heading = (TextBlock)visual.FindName("PART_Heading");
            var primary = GetButton(layout, "PART_PrimaryButton");
            var close = GetButton(layout, "PART_CloseButton");
            await UntilAsync(() => actions.ActualWidth > 0 && field.ActualHeight > 0 && primary.ActualWidth > 0);
            Check(field.ActualHeight < 48, "The default layout stretched a text field to fill the body.");
            var headingLeft = heading.TransformToVisual(layout).TransformPoint(new Point()).X;
            var fieldLeft = field.TransformToVisual(layout).TransformPoint(new Point()).X;
            Check(Math.Abs(headingLeft - fieldLeft) < 1, "The heading did not align with the body in the default layout.");
            Check(
                layout.StretchButtons
                && actions.HorizontalAlignment == HorizontalAlignment.Stretch
                && Math.Abs(close.ActualWidth - primary.ActualWidth) < 1, "The default actions did not share the row equally.");
            layout.Width = 280;
            await UntilAsync(() =>
                close.TransformToVisual(primary).TransformPoint(default).Y > primary.ActualHeight && actions.ActualWidth <= 232);
            Check(actions.HorizontalAlignment == HorizontalAlignment.Stretch, "Narrow dialogs did not stack their actions.");
            layout.HelpButtonCommand = new XamlUICommand();
            layout.Width = 380;
            await UntilAsync(() => close.TransformToVisual(primary).TransformPoint(default).X > 0);

            layout.StretchButtons = false;
            await UntilAsync(() => actions.HorizontalAlignment == HorizontalAlignment.Right && primary.ActualWidth <= 160);
            layout.Width = 280;
            await UntilAsync(() => close.TransformToVisual(primary).TransformPoint(default).Y > primary.ActualHeight
                                   && Math.Abs(close.ActualWidth - 232) < 1
                                   && Math.Abs(primary.ActualWidth - 232) < 1);
            layout.Width = 440;
            await UntilAsync(() => actions.HorizontalAlignment == HorizontalAlignment.Right
                                   && close.TransformToVisual(primary).TransformPoint(default).X > 0);
        }
        finally
        {
            root.Children.Remove(layout);
        }
    }

    [DynamicWindowsRuntimeCast(typeof(Style))]
    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [DynamicWindowsRuntimeCast(typeof(Border))]
    private async Task StretchedButtonsFollowVisibleActions(Grid root)
    {
        Begin();
        var layout = new DialogLayout { Title = "Export", Content = new Border { Width = 420, Height = 32 }, PrimaryButtonText = "Export" };
        var presenter = new DialogPresenter(root);
        foreach (var windowed in new[] { false, true })
        {
            var opened = NextOpen(layout);
            var result = windowed ? presenter.ShowWindowAsync(layout, new Size(520, 360)) : presenter.ShowAsync(layout);
            await WaitForOpenAsync(opened, result);
            try
            {
                var primary = GetButton(layout, "PART_PrimaryButton");
                var secondary = GetButton(layout, "PART_SecondaryButton");
                var close = GetButton(layout, "PART_CloseButton");
                var visual = (FrameworkElement)VisualTreeHelper.GetChild(layout, 0);
                var area = (FrameworkElement)visual.FindName("PART_ActionsLayout");
                Check(layout.StretchButtons && primary.Style == layout.DefaultButtonStyle, "The layout lost the default action.");
                await UntilAsync(() => primary.ActualWidth > 160 && FillsRow(primary, close));
                var footer = (Border)visual.FindName("PART_Footer");
                Check(footer.Padding == new Thickness(24), "Stretched form buttons lost the standard footer padding.");

                layout.SecondaryButtonText = "Export a copy";
                await UntilAsync(() => FillsRow(primary, secondary, close));
                layout.PrimaryButtonText = string.Empty;
                await UntilAsync(() => FillsRow(secondary, close));
                layout.SecondaryButtonText = string.Empty;
                await UntilAsync(() => Math.Abs(close.ActualWidth * 2 + 8 - area.ActualWidth) < 2
                                       && Math.Abs(Left(close) + close.ActualWidth - area.ActualWidth) < 1);
                layout.PrimaryButtonText = "Export";
                layout.HelpButtonCommand = new XamlUICommand();
                await UntilAsync(() => FillsRow(primary, close));
                layout.HelpButtonCommand = null;
                layout.Style = (Style)this.Resources["CompactDialogLayoutStyle"];
                await UntilAsync(() => primary.ActualWidth <= 160 && Left(primary) > 0);
                Check(footer.Padding == new Thickness(24, 12, 24, 12), "The compact style did not reduce vertical padding.");
                layout.StretchButtons = true;
                await UntilAsync(() => FillsRow(primary, close));
                Check(footer.Padding == new Thickness(24, 12, 24, 12), "Stretching buttons changed the compact padding.");
                layout.ClearValue(DialogLayout.StretchButtonsProperty);
                await UntilAsync(() => Left(primary) > 0);
                layout.ClearValue(FrameworkElement.StyleProperty);
                await UntilAsync(() => footer.Padding == new Thickness(24) && FillsRow(primary, close));

                double Left(Button button)
                {
                    return button.TransformToVisual(area).TransformPoint(default).X;
                }

                bool FillsRow(params Button[] buttons)
                {
                    var width = (area.ActualWidth - (buttons.Length - 1) * 8) / buttons.Length;
                    for (var i = 0; i < buttons.Length; i++)
                    {
                        if (Math.Abs(buttons[i].ActualWidth - width) >= 1 || Math.Abs(Left(buttons[i]) - i * (width + 8)) >= 1)
                        {
                            return false;
                        }
                    }

                    return true;
                }
            }
            finally
            {
                InvokeButton(layout, "PART_CloseButton");
                await result.WaitAsync(TimeSpan.FromSeconds(10));
            }
        }
    }

    private static void MissingWindowOwnerIsRejected()
    {
        Begin();
        try
        {
            DialogPresenter.GetWindowOwner(null);
        }
        catch (InvalidOperationException)
        {
            return;
        }

        throw new InvalidOperationException("A missing desktop owner was accepted.");
    }

    private static async Task WindowVisibilityFollowsContent(Grid root, DialogWindowMode mode)
    {
        Begin();
        var layout = new DialogLayout { Title = "First frame", Content = new TextBox { Header = "Filter" } };
        var opened = NextOpen(layout);
        nint handle = 0;
        var hiddenAtLoad = false;
        var rendered = false;
        var visibleAtOpen = false;
        layout.Loaded += OnLoaded;
        layout.Opened += OnOpened;
        var result = new DialogPresenter(root).ShowWindowAsync(layout, new Size(420, 300), mode);
        try
        {
            await WaitForOpenAsync(opened, result);
            Check(hiddenAtLoad, "The dialog frame was visible while its layout loaded.");
            Check(visibleAtOpen, "Opened must follow the first render and the window reveal.");

            var hiddenBeforeTeardown = false;
            var window = AppWindow.GetFromWindowId(Win32Interop.GetWindowIdFromWindow(handle));
            window.Changed += (sender, args) =>
            {
                if (args.DidVisibilityChange && !sender.IsVisible)
                {
                    hiddenBeforeTeardown = layout.IsLoaded && !IsCloaked(handle);
                }
            };
            if (mode == DialogWindowMode.Modal)
            {
                InvokeButton(layout, "PART_CloseButton");
            }
            else
            {
                Check(PostMessage(handle, 0x0010, 0, 0) != 0, "Could not request a native close.");
            }

            await result.WaitAsync(TimeSpan.FromSeconds(10));
            Check(hiddenBeforeTeardown, "The window did not hide with its content intact for the closing animation.");
        }
        finally
        {
            layout.Loaded -= OnLoaded;
            layout.Opened -= OnOpened;
            CompositionTarget.Rendered -= OnRendered;
            if (!result.IsCompleted)
            {
                InvokeButton(layout, "PART_CloseButton");
                await result.WaitAsync(TimeSpan.FromSeconds(10));
            }
        }

        void OnLoaded(object sender, RoutedEventArgs args)
        {
            handle = Win32Interop.GetWindowFromWindowId(layout.XamlRoot.ContentIslandEnvironment.AppWindowId);
            hiddenAtLoad = IsCloaked(handle);
            CompositionTarget.Rendered += OnRendered;
        }

        void OnRendered(object? sender, RenderedEventArgs args)
        {
            rendered = true;
            CompositionTarget.Rendered -= OnRendered;
        }

        void OnOpened(object? sender, EventArgs args)
        {
            visibleAtOpen = rendered && !IsCloaked(handle);
        }
    }

    private static bool IsCloaked(nint window)
    {
        const uint cloaked = 14;
        const uint cloakedByApp = 1;
        return DwmGetWindowAttribute(window, cloaked, out var flags, sizeof(uint)) >= 0 && (flags & cloakedByApp) != 0;
    }

    private async Task WindowRevealFailureReleasesOwner(Grid root, DialogWindowMode mode)
    {
        Begin();
        const int failure = unchecked((int)0x80004005);
        var owner = WindowNative.GetWindowHandle(this._window);
        var layout = new DialogLayout { Title = "Reveal failure", CanDismiss = false, ShowSmokeOverlay = true };
        var size = new Size(420, 300);
        var opened = NextOpen(layout);
        nint hiddenWindow = 0;
        var presenter = new DialogPresenter(
            root, (handle, cloak) =>
            {
                if (cloak)
                {
                    return DialogWindowNative.SetCloaked(handle, true);
                }

                hiddenWindow = handle;
                return failure;
            });

        var result = presenter.ShowWindowAsync(layout, size, mode);
        try
        {
            await result.WaitAsync(TimeSpan.FromSeconds(10));
        }
        catch (InvalidOperationException error) when (error.InnerException?.HResult == failure)
        {
            Check(hiddenWindow != 0 && !DialogWindowNative.IsAlive(hiddenWindow), "The failed dialog window was not closed.");
        }

        Check(result.IsFaulted && !opened.IsCompleted, "A reveal failure looked like a dismissal or raised Opened.");
        Check(
            IsWindowEnabled(owner) != 0 && VisualTreeHelper.GetOpenPopupsForXamlRoot(root.XamlRoot).Count == 0,
            "A reveal failure left the owner disabled or dimmed.");

        // An initial cloak failure must still allow the same layout to open normally.
        var fallback = new DialogPresenter(root, (_, _) => failure);
        var retry = fallback.ShowWindowAsync(layout, size, mode);
        await WaitForOpenAsync(opened, retry);
        InvokeButton(layout, "PART_CloseButton");
        Check(await retry.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.None, "The visible fallback did not close normally.");
    }

    [DynamicWindowsRuntimeCast(typeof(Border))]
    private async Task SmokeOverlayFollowsModalWindow(Grid root)
    {
        Begin();
        var owner = this._window.AppWindow;
        var originalSize = owner.Size;
        var originalTheme = root.RequestedTheme;
        var layout = new DialogLayout { Title = "Smoke" };
        var opened = NextOpen(layout);
        var result = new DialogPresenter(root).ShowWindowAsync(layout, new Size(420, 300));
        await WaitForOpenAsync(opened, result);
        try
        {
            Check(
                !layout.ShowSmokeOverlay && VisualTreeHelper.GetOpenPopupsForXamlRoot(root.XamlRoot).Count == 0,
                "A modal window dimmed the owner by default.");
            layout.ShowSmokeOverlay = true;
            var popup = VisualTreeHelper.GetOpenPopupsForXamlRoot(root.XamlRoot).Single();
            var shade = (Border)popup.Child;
            Check(
                !shade.IsHitTestVisible
                && !popup.IsLightDismissEnabled
                && shade.Background is not null
                && shade.Background == layout.SmokeOverlayBrush, "The overlay did not use the themed brush or intercepted input.");
            await UntilAsync(CoversOwner);
            owner.Resize(new SizeInt32(originalSize.Width + 120, originalSize.Height + 80));
            await UntilAsync(() => owner.Size.Width != originalSize.Width && CoversOwner());
            root.RequestedTheme = root.ActualTheme == ElementTheme.Dark ? ElementTheme.Light : ElementTheme.Dark;
            await UntilAsync(() => layout.ActualTheme == root.ActualTheme && shade.Background == layout.SmokeOverlayBrush);
            var custom = new SolidColorBrush(Colors.Navy) { Opacity = 0.3 };
            layout.SmokeOverlayBrush = custom;
            Check(shade.Background == custom, "The overlay ignored a new brush.");
            layout.ShowSmokeOverlay = false;
            Check(
                !popup.IsOpen && IsWindowEnabled(WindowNative.GetWindowHandle(this._window)) == 0,
                "Hiding the overlay released the modal owner or left the overlay open.");
            layout.ShowSmokeOverlay = true;

            bool CoversOwner()
            {
                return Math.Abs(shade.ActualWidth - root.XamlRoot.Size.Width) < 1
                       && Math.Abs(shade.ActualHeight - root.XamlRoot.Size.Height) < 1;
            }
        }
        finally
        {
            InvokeButton(layout, "PART_CloseButton");
            await result.WaitAsync(TimeSpan.FromSeconds(10));
            root.RequestedTheme = originalTheme;
            owner.Resize(originalSize);
        }

        Check(VisualTreeHelper.GetOpenPopupsForXamlRoot(root.XamlRoot).Count == 0, "Cancel left the owner dimmed.");
    }

    private async Task NativeCloseVetoLeavesModalUsable(Grid root)
    {
        Begin();
        const uint closeMessage = 0x0010;
        var layout = new DialogLayout { Title = "Native close", PrimaryButtonText = "Save", ShowSmokeOverlay = true };
        var opened = NextOpen(layout);
        var presenter = new DialogPresenter(root);
        var result = presenter.ShowWindowAsync(layout, new Size(420, 300));
        await WaitForOpenAsync(opened, result);

        var windowId = layout.XamlRoot.ContentIslandEnvironment.AppWindowId;
        var appWindow = AppWindow.GetFromWindowId(windowId);
        var dialogHandle = Win32Interop.GetWindowFromWindowId(windowId);
        DialogWindowNative.Activate(dialogHandle);
        var vetoed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        appWindow.Closing += VetoClose;
        try
        {
            Check(PostMessage(dialogHandle, closeMessage, 0, 0) != 0, "The close message could not be posted to the modal window.");
            await vetoed.Task.WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally
        {
            appWindow.Closing -= VetoClose;
        }

        var ownerHandle = WindowNative.GetWindowHandle(this._window);
        Check(!result.IsCompleted && IsWindowEnabled(ownerHandle) == 0, "A veto released the modal window or re-enabled its owner.");
        Check(VisualTreeHelper.GetOpenPopupsForXamlRoot(root.XamlRoot).Count == 1, "A veto removed the smoke overlay.");
        Check(DialogWindowNative.IsActive(dialogHandle), "A vetoed close activated a different window.");
        Check(appWindow.IsVisible && !IsCloaked(dialogHandle), "A vetoed close hid the dialog.");
        InvokeButton(layout, "PART_PrimaryButton");
        Check(
            await result.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.Primary,
            "The footer stopped working after the native close was vetoed.");

        opened = NextOpen(layout);
        result = presenter.ShowWindowAsync(layout, new Size(420, 300));
        await WaitForOpenAsync(opened, result);
        windowId = layout.XamlRoot.ContentIslandEnvironment.AppWindowId;
        dialogHandle = Win32Interop.GetWindowFromWindowId(windowId);
        DialogWindowNative.Activate(dialogHandle);
        Check(DialogWindowNative.IsActive(dialogHandle), "The modal window did not activate on its UI thread.");
        var wasForeground = GetForegroundWindow() == dialogHandle;
        Check(PostMessage(dialogHandle, closeMessage, 0, 0) != 0, "The close message could not be posted to the reopened modal window.");
        Check(
            await result.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.None,
            "A native close should dismiss the modal window.");
        Check(VisualTreeHelper.GetOpenPopupsForXamlRoot(root.XamlRoot).Count == 0, "A native close left the owner dimmed.");
        Check(IsWindowEnabled(ownerHandle) != 0, "A native close failed to restore owner input.");
        Check(DialogWindowNative.IsActive(ownerHandle), "The native close did not return activation to the owner.");
        Check(!wasForeground || GetForegroundWindow() == ownerHandle, "The native close sent the owner to the background.");

        void VetoClose(AppWindow sender, AppWindowClosingEventArgs args)
        {
            args.Cancel = true;
            vetoed.TrySetResult();
        }
    }

    private async Task CancelRestoresOwnerAfterWindowSwitch(Grid root)
    {
        Begin();
        var ownerHandle = WindowNative.GetWindowHandle(this._window);
        var other = new Window { Content = new Grid() };
        try
        {
            other.AppWindow.Show(false);
            var otherHandle = WindowNative.GetWindowHandle(other);
            var layout = new DialogLayout { Title = "Switch windows", PrimaryButtonText = "Save" };
            var opened = NextOpen(layout);
            var result = new DialogPresenter(root).ShowWindowAsync(layout, new Size(420, 300));
            await WaitForOpenAsync(opened, result);
            var handle = Win32Interop.GetWindowFromWindowId(layout.XamlRoot.ContentIslandEnvironment.AppWindowId);
            DialogWindowNative.Activate(otherHandle);
            Check(DialogWindowNative.IsActive(otherHandle), "The other window did not activate.");
            DialogWindowNative.Activate(handle);
            Check(DialogWindowNative.IsActive(handle), "The dialog did not reactivate.");
            var wasForeground = GetForegroundWindow() == handle;

            InvokeButton(layout, "PART_CloseButton");
            Check(await result.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.None, "Cancel returned the wrong result.");
            Check(IsWindowEnabled(ownerHandle) != 0 && this._window.AppWindow.IsVisible, "Cancel left the owner hidden or disabled.");
            Check(DialogWindowNative.IsActive(ownerHandle), "Cancel activated the other window instead of the owner.");
            Check(!wasForeground || GetForegroundWindow() == ownerHandle, "Cancel sent the owner to the background.");

            opened = NextOpen(layout);
            result = new DialogPresenter(root).ShowWindowAsync(layout, new Size(420, 300));
            await WaitForOpenAsync(opened, result);
            DialogWindowNative.Activate(otherHandle);
            Check(DialogWindowNative.IsActive(otherHandle), "The other window did not reactivate.");
            InvokeButton(layout, "PART_CloseButton");
            await result.WaitAsync(TimeSpan.FromSeconds(10));
            Check(DialogWindowNative.IsActive(otherHandle), "Closing a background dialog took activation from another window.");
        }
        finally
        {
            other.Close();
        }
    }

    private async Task SeverityWindowCanFollowDismissal(Grid root, bool windowed, bool useCaption = false)
    {
        Begin();
        var first = new DialogLayout { Title = "Find in registry" };
        var opened = NextOpen(first);
        var presenter = new DialogPresenter(root);
        var result = windowed ? presenter.ShowWindowAsync(first, new Size(484, 680)) : presenter.ShowAsync(first);
        await WaitForOpenAsync(opened, result);
        var overlap = new DialogPresenter(root).ShowWindowAsync(new DialogLayout(), new Size(420, 196));
        Check(
            overlap.IsFaulted && overlap.Exception?.InnerException is InvalidOperationException,
            "The presenter allowed a second modal before dismissal.");

        var warning = new DialogLayout
        {
            Title = "Replace report preset?",
            Severity = DialogSeverity.Warning,
            PrimaryButtonText = "Replace",
            DefaultButton = ContentDialogButton.Close
        };
        var nextOpened = NextOpen(warning);
        Task<ContentDialogResult>? next = null;
        Task<ContentDialogResult>? duplicate = null;
        nint handle = 0;
        if (windowed)
        {
            handle = Win32Interop.GetWindowFromWindowId(first.XamlRoot.ContentIslandEnvironment.AppWindowId);
            DialogWindowNative.Activate(handle);
            this._window.Activated += ShowOnActivation;
        }
        else
        {
            GetOverlayHost(first).Closed += (_, _) => ShowWarning();
        }

        try
        {
            if (useCaption)
            {
                Check(PostMessage(handle, 0x0010, 0, 0) != 0, "Could not close the first window.");
            }
            else
            {
                InvokeButton(first, "PART_CloseButton");
            }

            await result.WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally
        {
            this._window.Activated -= ShowOnActivation;
        }

        Check(next is not null, "Dismissal did not trigger the next request.");
        await WaitForOpenAsync(nextOpened, next!);
        Check(
            duplicate is { IsCompletedSuccessfully: true } && duplicate.Result == ContentDialogResult.None,
            "The duplicate request was not ignored during cleanup.");
        Check(first.Parent is null, "The first layout was still attached when the warning opened.");
        Check(IsWindowEnabled(WindowNative.GetWindowHandle(this._window)) == 0, "Previous cleanup enabled the new dialog's owner.");
        InvokeButton(warning, "PART_CloseButton");
        await next!.WaitAsync(TimeSpan.FromSeconds(10));
        Check(IsWindowEnabled(WindowNative.GetWindowHandle(this._window)) != 0, "The second dialog left its owner disabled.");

        void ShowOnActivation(object sender, WindowActivatedEventArgs args)
        {
            if (args.WindowActivationState != WindowActivationState.Deactivated)
            {
                ShowWarning();
            }
        }

        void ShowWarning()
        {
            if (next is null)
            {
                next = new DialogPresenter(root).ShowWindowAsync(warning, new Size(420, 196));
                duplicate = presenter.ShowAsync(new DialogLayout());
            }
        }
    }

    private async Task ModelessWindowsKeepOwnerInteractive(Grid root)
    {
        Begin();
        var ownerHandle = WindowNative.GetWindowHandle(this._window);
        var presenter = new DialogPresenter(root);
        var size = new Size(420, 300);
        var first = new DialogLayout { Title = "Find", PrimaryButtonText = "Find", ShowSmokeOverlay = true };
        var opened = NextOpen(first);
        var firstResult = presenter.ShowWindowAsync(first, size, DialogWindowMode.Modeless);
        await WaitForOpenAsync(opened, firstResult);
        DialogWindowNative.Activate(ownerHandle);
        Check(IsWindowEnabled(ownerHandle) != 0 && DialogWindowNative.IsActive(ownerHandle), "A modeless window blocked its owner.");
        Check(VisualTreeHelper.GetOpenPopupsForXamlRoot(root.XamlRoot).Count == 0, "A modeless window dimmed the owner.");

        var second = new DialogLayout { Title = "Details" };
        opened = NextOpen(second);
        var secondResult = new DialogPresenter(root).ShowWindowAsync(second, size, DialogWindowMode.Modeless);
        await WaitForOpenAsync(opened, secondResult);
        Check(!firstResult.IsCompleted && IsWindowEnabled(ownerHandle) != 0, "Opening another modeless window changed the first one.");

        var modal = new DialogLayout { Title = "Confirm" };
        opened = NextOpen(modal);
        var modalResult = presenter.ShowWindowAsync(modal, size);
        await WaitForOpenAsync(opened, modalResult);
        Check(IsWindowEnabled(ownerHandle) == 0, "The default window was not modal.");
        InvokeButton(second, "PART_CloseButton");
        Check(await secondResult.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.None, "Modeless Cancel failed.");
        Check(IsWindowEnabled(ownerHandle) == 0 && !modalResult.IsCompleted, "A modeless window released a modal owner's input.");
        InvokeButton(modal, "PART_CloseButton");
        await modalResult.WaitAsync(TimeSpan.FromSeconds(10));
        Check(IsWindowEnabled(ownerHandle) != 0 && !firstResult.IsCompleted, "The modal window disturbed the modeless window.");

        opened = NextOpen(modal);
        var overlay = presenter.ShowAsync(modal);
        await WaitForOpenAsync(opened, overlay);
        InvokeButton(modal, "PART_CloseButton");
        await overlay.WaitAsync(TimeSpan.FromSeconds(10));
        InvokeButton(first, "PART_PrimaryButton");
        Check(
            await firstResult.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.Primary,
            "The original modeless window did not return its own result.");
        Check(
            first.Parent is null && second.Parent is null && IsWindowEnabled(ownerHandle) != 0,
            "A modeless window retained its layout or disabled its owner.");
    }

    private async Task NativeCloseWinsOverValidationOnOwnerActivation(Grid root)
    {
        Begin();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var validation = new TaskCompletionSource<bool>();
        var layout = new DialogLayout
        {
            PrimaryButtonText = "Save",
            ValidatePrimaryAsync = _ =>
            {
                started.TrySetResult();
                return validation.Task;
            }
        };
        var opened = NextOpen(layout);
        var result = new DialogPresenter(root).ShowWindowAsync(layout, new Size(420, 300));
        await WaitForOpenAsync(opened, result);
        var handle = Win32Interop.GetWindowFromWindowId(layout.XamlRoot.ContentIslandEnvironment.AppWindowId);
        DialogWindowNative.Activate(handle);
        InvokeButton(layout, "PART_PrimaryButton");
        await started.Task.WaitAsync(TimeSpan.FromSeconds(10));

        this._window.Activated += FinishValidation;
        try
        {
            Check(PostMessage(handle, 0x0010, 0, 0) != 0, "The close message could not be posted to the modal window.");
            Check(
                await result.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.None,
                "Validation during owner activation changed the native close result.");
            Check(validation.Task.IsCompleted, "Owner activation did not exercise the pending validator.");
        }
        finally
        {
            this._window.Activated -= FinishValidation;
        }

        void FinishValidation(object sender, WindowActivatedEventArgs args)
        {
            if (args.WindowActivationState != WindowActivationState.Deactivated)
            {
                validation.TrySetResult(true);
            }
        }
    }

    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [DynamicWindowsRuntimeCast(typeof(Button))]
    [DynamicWindowsRuntimeCast(typeof(TextBlock))]
    [DynamicWindowsRuntimeCast(typeof(Run))]
    private void LocalizedDefaultsRefreshWithoutReplacingOverrides(Grid root, TestStrings loader)
    {
        Begin();
        var dialog = new Dialog();
        var layout = new DialogLayout { Title = "Edit", Subject = "sample", Severity = DialogSeverity.Warning };
        root.Children.Add(layout);
        layout.ApplyTemplate();
        var layoutVisual = (FrameworkElement)VisualTreeHelper.GetChild(layout, 0);
        var close = (Button)layoutVisual.FindName("PART_CloseButton");
        var dismiss = (Button)layoutVisual.FindName("PART_DismissButton");
        var headerHelp = (Button)layoutVisual.FindName("PART_HeaderHelpButton");
        var footer = (FrameworkElement)layoutVisual.FindName("PART_Footer");
        Check(headerHelp.Visibility == Visibility.Collapsed, "The layout showed Help without a command.");
        layout.HelpButtonCommand = new XamlUICommand();
        var heading = (TextBlock)layoutVisual.FindName("PART_Heading");
        Check(
            dialog.CloseButtonText == "First Cancel" && Equals(close.Content, "First Cancel"),
            "The initial Cancel labels did not resolve.");

        dialog.CloseButtonText = "First Cancel";
        layout.CloseButtonText = string.Empty;
        loader.Language = "Second";
        ToolkitLocalization.InvalidateStringResources();
        Check(dialog.CloseButtonText == "First Cancel" && close.Visibility == Visibility.Collapsed, "An explicit close override was lost.");
        Check(footer.Visibility == Visibility.Collapsed, "Header help kept an empty footer visible.");
        Check(AutomationProperties.GetName(dismiss) == "Second CloseDialog", "The dismiss label did not refresh.");
        Check(
            headerHelp is { Visibility: Visibility.Visible, Content: "?" }
            && Equals(ToolTipService.GetToolTip(headerHelp), "Second Help")
            && AutomationProperties.GetName(headerHelp) == "Second Help", "Header help did not use the localized accessible label.");
        Check(heading.Text == "sample: Edit", "The translated heading format was not applied.");
        Check(
            heading.Inlines[0] is Run { Text: "sample" } subject && subject.FontWeight.Weight < heading.FontWeight.Weight,
            "The translated subject did not keep its lighter weight.");
        Check(AutomationProperties.GetName(heading) == "Second warning: sample: Edit", "The warning needs a localized accessible heading.");
        layout.Severity = DialogSeverity.Success;
        Check(AutomationProperties.GetName(heading) == "Second success: sample: Edit", "The success heading was not localized.");
        loader.UseInvalidFormats = true;
        ToolkitLocalization.InvalidateStringResources();
        Check(
            heading.Text == "Edit sample" && AutomationProperties.GetName(heading) == "Second success, Edit sample",
            "Malformed title formats did not fall back to the catalog.");
        loader.UseInvalidFormats = false;
        ToolkitLocalization.InvalidateStringResources();

        dialog.ClearValue(ContentDialog.CloseButtonTextProperty);
        layout.ClearValue(DialogLayout.CloseButtonTextProperty);
        Check(
            dialog.CloseButtonText == "Second Cancel" && Equals(close.Content, "Second Cancel"), "The localized default was not restored.");
        root.Children.Remove(layout);
    }

    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [DynamicWindowsRuntimeCast(typeof(ContentControl))]
    [DynamicWindowsRuntimeCast(typeof(FontIcon))]
    [DynamicWindowsRuntimeCast(typeof(IconSourceElement))]
    [DynamicWindowsRuntimeCast(typeof(Button))]
    [DynamicWindowsRuntimeCast(typeof(TextBlock))]
    private static async Task HeaderDecorationsPreserveNativeTitle(Grid root)
    {
        Begin();
        var title = new TextBlock { Text = "Report unavailable" };
        var command = new XamlUICommand();
        var requests = new List<object?>();
        command.ExecuteRequested += (_, args) => requests.Add(args.Parameter);
        var dialog = new Dialog
        {
            Title = title,
            Body = "Try reopening the file from Reports.",
            Severity = DialogSeverity.Error,
            HelpButtonCommand = command,
            HelpButtonCommandParameter = "reports",
            ShowDismissButton = true,
        };
        var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dialog.Opened += (_, _) => opened.TrySetResult();
        var result = new DialogPresenter(root).ShowAsync(dialog);
        await WaitForOpenAsync(opened.Task, result);
        try
        {
            await UntilAsync(() => title.IsLoaded);
            var titleHost = FindVisual(dialog, element => element.Name == "Title") as ContentControl;
            var help = FindVisual(dialog, element => AutomationProperties.GetAutomationId(element) == "DialogHeaderHelpButton") as Button;
            var dismiss = FindVisual(dialog, element => AutomationProperties.GetAutomationId(element) == "DialogDismissButton") as Button;
            Check(titleHost is not null, "The native title host was missing.");
            Check(titleHost!.Content as TextBlock == title, "The native title content was replaced.");
            var accessibleName = AutomationProperties.GetName(dialog);
            Check(accessibleName == "Second error: Report unavailable", $"The native title reported '{accessibleName}'.");
            Check(
                help is { Visibility: Visibility.Visible, Content: "?" } && AutomationProperties.GetName(help) == "Second Help",
                "The native heading help button was not configured.");
            Check(
                dismiss is { Visibility: Visibility.Visible } && help is not null && Grid.GetColumn(help) + 1 == Grid.GetColumn(dismiss),
                "The help button was not next to the heading close button.");
            CheckHelpPlacement(help!, dismiss!, visible => dialog.ShowDismissButton = visible);
            InvokeButton(help!);
            await UntilAsync(() => requests.Count > 0);
            Check(requests is ["reports"] && !result.IsCompleted, "Native Help failed to invoke its command once or closed the dialog.");
            dialog.HelpButtonText = "Report help";
            Check(AutomationProperties.GetName(help!) == "Report help", "The native Help label did not update.");
            Check(
                FindVisual(
                    dialog, element => element is FontIcon { Glyph: "\uEA39", FontSize: 40, Visibility: Visibility.Visible }) is not null,
                "The native heading did not show the 40 DIP error icon.");
            dialog.Severity = DialogSeverity.Success;
            Check(
                FindVisual(dialog, element => element is FontIcon { Glyph: "\uE930", Visibility: Visibility.Visible }) is not null
                && AutomationProperties.GetName(dialog) == "Second success: Report unavailable",
                "The success heading did not update its icon and accessible name.");

            var icon = new SymbolIconSource { Symbol = Symbol.Clock };
            dialog.Severity = DialogSeverity.Custom;
            dialog.SeverityLabel = "Sync paused";
            dialog.HeaderIconSource = icon;
            Check(
                AutomationProperties.GetName(dialog) == "Sync paused: Report unavailable",
                "The custom severity changed the title or failed to announce its meaning.");
            Check(
                FindVisual(
                        dialog,
                        element => element is IconSourceElement { Visibility: Visibility.Visible } customIcon
                                   && customIcon.IconSource == icon)
                    is not null, "The custom heading icon was not displayed.");
            var peer = FrameworkElementAutomationPeer.CreatePeerForElement(dialog);
            title.Text = "Waiting for connection";
            Check(
                peer.GetName() == "Sync paused: Waiting for connection" && AutomationProperties.GetName(titleHost) == peer.GetName(),
                "The accessible title did not track the TextBlock.");
            var replacement = new TextBlock { Text = "Offline" };
            dialog.Title = replacement;
            title.Text = "Old title";
            Check(peer.GetName() == "Sync paused: Offline", "The old title is still active.");
            AutomationProperties.SetName(dialog, "Custom name");
            replacement.Text = "Retrying";
            Check(
                peer.GetName() == "Custom name" && AutomationProperties.GetName(titleHost) == "Sync paused: Retrying",
                "Updating the title replaced an explicit accessible name or left the native title stale.");
            dialog.HelpButtonCommand = null;
            Check(
                help is { Visibility: Visibility.Collapsed, Command: null, CommandParameter: null },
                "Clearing native Help left the button visible or attached to the command.");
            var close = (IInvokeProvider)FrameworkElementAutomationPeer.CreatePeerForElement(dismiss!).GetPattern(PatternInterface.Invoke);
            close.Invoke();
            Check(
                await result.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.None,
                "The heading close button returned the wrong result.");
        }
        finally
        {
            if (!result.IsCompleted)
            {
                dialog.Hide();
                await result.WaitAsync(TimeSpan.FromSeconds(10));
            }
        }
    }

    [DynamicWindowsRuntimeCast(typeof(Grid))]
    private static void CheckHelpPlacement(FrameworkElement help, FrameworkElement dismiss, Action<bool> showClose)
    {
        var row = (Grid)VisualTreeHelper.GetParent(help);
        row.UpdateLayout();
        var corner = dismiss.TransformToVisual(row).TransformPoint(default);
        showClose(false);
        row.UpdateLayout();
        var alone = help.TransformToVisual(row).TransformPoint(default);
        var gap = row.ActualWidth - row.Padding.Right - row.BorderThickness.Right - alone.X - help.ActualWidth;
        Check(
            dismiss.Visibility == Visibility.Collapsed && Math.Abs(gap) < 1 && Math.Abs(alone.Y - corner.Y) < 1,
            $"Help left a gap of {gap} at the edge when Close was hidden.");
        showClose(true);
        row.UpdateLayout();
        var paired = help.TransformToVisual(row).TransformPoint(default);
        var restored = dismiss.TransformToVisual(row).TransformPoint(default);
        Check(
            dismiss.Visibility == Visibility.Visible && paired.X + help.ActualWidth <= restored.X,
            "Help overlapped Close when it was restored.");
    }

    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    private static FrameworkElement? FindVisual(DependencyObject node, Func<FrameworkElement, bool> match)
    {
        if (node is FrameworkElement element && match(element))
        {
            return element;
        }

        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(node); index++)
        {
            var found = FindVisual(VisualTreeHelper.GetChild(node, index), match);
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }

    [DynamicWindowsRuntimeCast(typeof(ControlTemplate))]
    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [DynamicWindowsRuntimeCast(typeof(Grid))]
    private void CustomDialogKeepsTemplateSpacing(Grid root)
    {
        Begin();
        var dialog = new Dialog
        {
            Title = "Edit", Body = "Ready", Padding = new Thickness(11), BorderThickness = new Thickness(7),
        };
        root.Children.Add(dialog);
        try
        {
            dialog.ApplyTemplate();
            var stock = dialog.Template;
            var custom = (ControlTemplate)this.Resources["CustomDialogTemplate"];
            dialog.Template = custom;
            dialog.ApplyTemplate();
            var visual = (FrameworkElement)VisualTreeHelper.GetChild(dialog, 0);
            var surface = (Grid)visual.FindName("Surface");
            var commands = (Grid)visual.FindName("CommandSpace");
            Check(
                surface.Padding == dialog.Padding
                && commands.Padding == dialog.BorderThickness
                && commands.HorizontalAlignment == HorizontalAlignment.Center, "Dialog overwrote the custom template spacing.");

            dialog.Body = new TextBox();
            dialog.FooterPadding = new Thickness(12);
            dialog.StretchButtons = false;
            dialog.Padding = new Thickness(15);
            dialog.BorderThickness = new Thickness(9);
            Check(
                surface.Padding == dialog.Padding
                && commands.Padding == dialog.BorderThickness
                && commands.HorizontalAlignment == HorizontalAlignment.Center, "The custom template lost its bindings or alignment.");

            dialog.Template = stock;
            dialog.ApplyTemplate();
            var footer = (Grid)FindVisual(dialog, element => element.Name == "CommandSpace")!;
            Check(
                footer.Padding == dialog.FooterPadding && footer.HorizontalAlignment == HorizontalAlignment.Right,
                "Restoring the stock template did not restore the dialog footer settings.");
        }
        finally
        {
            root.Children.Remove(dialog);
        }
    }

    [DynamicWindowsRuntimeCast(typeof(DataTemplate))]
    [DynamicWindowsRuntimeCast(typeof(ControlTemplate))]
    [DynamicWindowsRuntimeCast(typeof(TextBlock))]
    [DynamicWindowsRuntimeCast(typeof(Style))]
    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [DynamicWindowsRuntimeCast(typeof(Button))]
    [DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
    private async Task XamlContentAndStylesApply(Grid root)
    {
        Begin();
        var dialog = (Dialog)((DataTemplate)this.Resources["ContentDialogMarkup"]).LoadContent();
        Check(dialog.Body is TextBlock { Text: "Body from markup" }, "Nested XAML should populate Body.");
        Check(dialog.SelectAllOnOpen && dialog.ShowDismissButton, "Dialog ignored its XAML options.");
        dialog.Style = (Style)this.Resources["TestContentDialogStyle"];
        root.Children.Add(dialog);
        dialog.ApplyTemplate();
        Check(
            dialog.MaxBodyWidth == 350 && dialog.CloseButtonText == "Keep native style caption",
            "The Dialog style was overridden by a local default.");
        dialog.Style = (Style)this.Resources["TestNoCloseButtonStyle"];
        Check(dialog.CloseButtonText == string.Empty, "A style could not hide the native close button.");
        root.Children.Remove(dialog);

        root.RequestedTheme = ElementTheme.Light;
        var layout = new DialogLayout { Title = "Styled", Style = (Style)this.Resources["TestLayoutStyle"] };
        root.Children.Add(layout);
        layout.ApplyTemplate();
        var visual = (FrameworkElement)VisualTreeHelper.GetChild(layout, 0);
        Check(
            layout.HeaderBackground is not null
            && layout.BodyPadding.Left == 36
            && ((Button)visual.FindName("PART_CloseButton")).Content is "Keep style caption",
            "The style setters did not reach the default layout template.");
        var error = (TextBlock)visual.FindName("PART_ErrorText");
        Check(
            layout.SelectAllOnOpen
            && GetButton(layout, "PART_DismissButton").Visibility == Visibility.Collapsed
            && error is { Text: "Review the values.", Visibility: Visibility.Visible }
            && error.Foreground == layout.ErrorForeground, "The layout did not apply focus, dismiss and validation styles.");
        var light = ((SolidColorBrush)layout.SeparatorBrush!).Color;
        var lightForeground = ((SolidColorBrush)layout.Foreground).Color;
        root.RequestedTheme = ElementTheme.Dark;
        await Task.Yield();
        Check(((SolidColorBrush)layout.SeparatorBrush!).Color != light, "The style brush retained the previous theme.");
        Check(((SolidColorBrush)layout.Foreground).Color != lightForeground, "The body text retained the previous theme.");
        var source = new TextBlock { Text = "Bound error" };
        layout.SetBinding(
            DialogLayout.ErrorMessageProperty,
            new Microsoft.UI.Xaml.Data.Binding
            {
                Source = source, Path = new PropertyPath(nameof(TextBlock.Text)), Mode = Microsoft.UI.Xaml.Data.BindingMode.OneWay
            });
        await UntilAsync(() => error.Text == "Bound error");
        layout.Template = (ControlTemplate)this.Resources["ErrorOnlyTemplate"];
        layout.ApplyTemplate();
        var replacement = (TextBlock)VisualTreeHelper.GetChild(layout, 0);
        Check(replacement.Text == "Bound error", "The new template lost a bound error.");
        source.Text = "Updated error";
        await UntilAsync(() => replacement.Text == "Updated error");
        Check(error.Text == "Bound error", "The detached error part still received updates.");
        layout.ClearValue(Control.TemplateProperty);
        layout.Style = (Style)this.Resources["TestHiddenCancelLayoutStyle"];
        layout.ApplyTemplate();
        Check(GetButton(layout, "PART_CloseButton").Visibility == Visibility.Collapsed, "The layout style did not hide Cancel.");
        layout.ClearValue(FrameworkElement.StyleProperty);
        Check(GetButton(layout, "PART_CloseButton").Content is "Second Cancel", "Clearing the style did not restore localized Cancel.");
        root.Children.Remove(layout);
        root.RequestedTheme = ElementTheme.Default;
    }

    [DynamicWindowsRuntimeCast(typeof(Grid))]
    [DynamicWindowsRuntimeCast(typeof(Style))]
    [DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
    private static async Task DialogSurfacesFollowTheme(Grid root)
    {
        Begin();
        var originalTheme = root.RequestedTheme;
        var layout = new DialogLayout { Title = "Edit", Content = new TextBox() };
        var dialog = new Dialog("Edit", new TextBox(), "Save");
        root.Children.Add(layout);
        var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dialog.Opened += (_, _) => opened.TrySetResult();
        var result = new DialogPresenter(root).ShowAsync(dialog);
        try
        {
            await WaitForOpenAsync(opened.Task, result);
            await UntilAsync(() => FindVisual(dialog, element => element.Name == "Title") is { IsLoaded: true });
            var title = FindVisual(dialog, element => element.Name == "Title");
            var surface = (Grid)VisualTreeHelper.GetParent(title!);
            var commandSpace = (Grid)FindVisual(dialog, element => element.Name == "CommandSpace")!;
            Check(
                surface.Padding == new Thickness(24, 32, 24, 24),
                $"Unexpected native form padding {surface.Padding}, commands {commandSpace.Padding}.");
            Check(
                commandSpace.Padding == new Thickness(24) && commandSpace.HorizontalAlignment == HorizontalAlignment.Stretch,
                "The native form footer did not use the standard layout.");
            dialog.StretchButtons = false;
            Check(
                commandSpace.HorizontalAlignment == HorizontalAlignment.Right && commandSpace.Padding == new Thickness(24),
                "Moving the native actions to the trailing edge changed the padding.");
            dialog.ClearValue(Dialog.StretchButtonsProperty);
            dialog.Body = "Ready";
            Check(
                commandSpace.Padding == new Thickness(24) && commandSpace.HorizontalAlignment == HorizontalAlignment.Stretch,
                "The native message footer did not use the standard layout.");
            dialog.Style = (Style)Current.Resources["CompactDialogStyle"];
            Check(
                commandSpace.Padding == new Thickness(24, 12, 24, 12) && commandSpace.HorizontalAlignment == HorizontalAlignment.Right,
                "The compact style did not apply to the native message.");
            dialog.BodyTemplate = new DataTemplate();
            Check(
                commandSpace.Padding == new Thickness(24, 12, 24, 12) && surface.Padding == new Thickness(24, 32, 24, 24),
                "The native form did not keep its independent body and footer padding.");
            dialog.ClearValue(FrameworkElement.StyleProperty);
            Check(
                commandSpace.Padding == new Thickness(24) && commandSpace.HorizontalAlignment == HorizontalAlignment.Stretch,
                "Clearing the native style did not restore the defaults.");
            dialog.BodyTemplate = null;
            Check(
                commandSpace.Padding == new Thickness(24) && surface.Padding == new Thickness(24, 12, 24, 12),
                "Clearing the body template did not restore the message padding.");
            foreach (var theme in new[] { ElementTheme.Light, ElementTheme.Dark })
            {
                root.RequestedTheme = theme;
                await UntilAsync(() => layout.ActualTheme == theme && surface.ActualTheme == theme);
                var content = ((SolidColorBrush)layout.Background).Color;
                var commands = ((SolidColorBrush)layout.FooterBackground!).Color;
                Check(((SolidColorBrush)surface.Background).Color == content, "The dialog content surfaces diverged.");
                Check(((SolidColorBrush)dialog.Background).Color == commands, "The dialog command surfaces diverged.");
                if (!new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast)
                {
                    Check(
                        content.R > commands.R && content.G > commands.G && content.B > commands.B,
                        "The dialog content must be lighter than the footer.");
                    Check(
                        theme != ElementTheme.Light || content != Colors.White,
                        "White input fields must stand out against the light dialog content.");
                }
            }
        }
        finally
        {
            dialog.Hide();
            await result.WaitAsync(TimeSpan.FromSeconds(10));
            root.Children.Remove(layout);
            root.RequestedTheme = originalTheme;
        }
    }

    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [DynamicWindowsRuntimeCast(typeof(Border))]
    private static async Task HeaderFollowsContentAndTitle(Grid root)
    {
        Begin();
        var layout = new DialogLayout { Title = "Edit", Content = new TextBox(), Width = 420 };
        root.Children.Add(layout);
        try
        {
            layout.ApplyTemplate();
            var visual = (FrameworkElement)VisualTreeHelper.GetChild(layout, 0);
            var header = (Border)visual.FindName("PART_Header");
            var footer = (Border)visual.FindName("PART_Footer");
            await UntilAsync(() => header.ActualHeight > 0);
            Check(
                header.BorderThickness.Bottom == 1 && header.BorderBrush == layout.SeparatorBrush,
                "A form needs a divider below its heading.");
            Check(header.Padding == new Thickness(24, 16, 24, 12), "The form heading lost its outer padding.");
            layout.Title = null;
            Check(header.BorderThickness.Bottom == 0, "A missing heading left an orphaned divider.");
            Check(footer.Padding == new Thickness(24), "An untitled form used compact footer padding.");
            layout.Subtitle = "Edit settings";
            Check(header.BorderThickness.Bottom == 1, "The subtitle did not restore the divider.");
            layout.Content = "Ready";
            Check(header.BorderThickness.Bottom == 0, "A plain message retained the form divider.");
            Check(footer.Padding == new Thickness(24), "A plain message lost standard footer padding.");
            layout.FooterPadding = new Thickness(24, 12, 24, 12);
            Check(
                footer.Padding == layout.FooterPadding && layout.StretchButtons && header.BorderThickness.Bottom == 0,
                "A custom footer changed the message heading or button alignment.");
            layout.ContentTemplate = new DataTemplate();
            Check(header.BorderThickness.Bottom == 1, "Templated content was treated as a plain message.");
            Check(footer.Padding == new Thickness(24, 12, 24, 12), "Templated content lost the custom padding.");
            layout.ClearValue(DialogLayout.FooterPaddingProperty);
            Check(footer.Padding == new Thickness(24), "Clearing footer padding did not restore the default.");
            layout.Content = null;
            Check(header.BorderThickness.Bottom == 0, "An empty body retained the divider.");
        }
        finally
        {
            root.Children.Remove(layout);
        }
    }

    [DynamicWindowsRuntimeCast(typeof(ControlTemplate))]
    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [DynamicWindowsRuntimeCast(typeof(Border))]
    private void LegacyHeaderClearsDivider(Grid root)
    {
        Begin();
        var layout = new DialogLayout
        {
            Template = (ControlTemplate)this.Resources["LegacyHeaderTemplate"], Title = "Edit", Content = new TextBox()
        };
        root.Children.Add(layout);
        try
        {
            layout.ApplyTemplate();
            var visual = (FrameworkElement)VisualTreeHelper.GetChild(layout, 0);
            var header = (Border)visual.FindName("PART_Header");
            Check(header.BorderThickness.Bottom == 1, "The legacy form never entered SeparatedHeader.");
            layout.Title = null;
            Check(header.BorderThickness.Bottom == 0, "A two-state template kept its divider after the title was cleared.");
            layout.Title = "Edit again";
            Check(header.BorderThickness.Bottom == 1, "The legacy divider did not return with the title.");
        }
        finally
        {
            root.Children.Remove(layout);
        }
    }

    [DynamicWindowsRuntimeCast(typeof(ScrollViewer))]
    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    private static async Task ShortMessagesKeepHeadingAndIconTogether(Grid root)
    {
        Begin();
        var layout = new DialogLayout
        {
            Title = "Sync paused",
            Content = "Reconnect to resume.",
            HelpButtonCommand = new XamlUICommand(),
            HeaderIconSource = new SymbolIconSource { Symbol = Symbol.Sync },
            CloseButtonText = "OK",
        };
        var presenter = new DialogPresenter(root);
        foreach (var windowed in new[] { false, true })
        {
            var opened = NextOpen(layout);
            var result = windowed ? presenter.ShowWindowAsync(layout, new Size(420, 196)) : presenter.ShowAsync(layout);
            await WaitForOpenAsync(opened, result);
            try
            {
                var viewport = (ScrollViewer)VisualTreeHelper.GetChild(layout, 0);
                var icon = (FrameworkElement)viewport.FindName("PART_SeverityIconHost");
                var heading = (FrameworkElement)viewport.FindName("PART_Heading");
                var message = (FrameworkElement)viewport.FindName("PART_Message");
                var footer = (FrameworkElement)viewport.FindName("PART_Footer");
                await UntilAsync(() => icon.ActualHeight > 0 && message.ActualHeight > 0);
                var iconView = (FrameworkElement)VisualTreeHelper.GetChild(icon, 0);
                Check(iconView.ActualWidth == 40 && iconView.ActualHeight == 40, "The custom icon lost its 40 DIP size.");
                var iconTop = iconView.TransformToVisual(heading).TransformPoint(default).Y;
                Check(iconTop is >= 0 and <= 8, "The icon did not align with the title above the message.");
                var position = message.TransformToVisual(heading).TransformPoint(default);
                Check(Math.Abs(position.X) < 1, "The message did not line up with the heading.");
                var gap = position.Y - heading.ActualHeight;
                Check(gap is >= 0 and <= 16, "The heading and its message were separated.");
                var remaining = footer.TransformToVisual(message).TransformPoint(default).Y - message.ActualHeight;
                Check(remaining <= 32, "A short message left an empty band above the commands.");
                layout.Content = string.Empty;
                await UntilAsync(() => Math.Abs(iconView.TransformToVisual(heading).TransformPoint(new Point(0, 20)).Y - 16) < 1);
                layout.Content = "Reconnect to resume.";
                if (!windowed)
                {
                    var help = (FrameworkElement)viewport.FindName("PART_HeaderHelpButton");
                    CheckHelpPlacement(help, GetButton(layout, "PART_DismissButton"), visible => layout.ShowDismissButton = visible);
                }

                var previous = root.RequestedTheme;
                try
                {
                    var theme = root.ActualTheme == ElementTheme.Light ? ElementTheme.Dark : ElementTheme.Light;
                    root.RequestedTheme = theme;
                    await UntilAsync(() => layout.ActualTheme == theme);
                }
                finally
                {
                    root.RequestedTheme = previous;
                }
            }
            finally
            {
                InvokeButton(layout, "PART_CloseButton");
                await result.WaitAsync(TimeSpan.FromSeconds(10));
            }
        }
    }

    private static void DialogDefaultsAndWindowMode(Grid root)
    {
        Begin();
        var cancelOnly = new Dialog("Preview", "Message");
        Check(
            cancelOnly.DefaultButton == ContentDialogButton.Close && cancelOnly.CloseButtonText == "Cancel",
            "A dialog without a primary action must default to the visible close button.");
        Check(
            new Dialog("Edit", null, "Save").DefaultButton == ContentDialogButton.Primary
            && new Dialog("Preview", null, "", "").DefaultButton == ContentDialogButton.None
            && new Dialog("Edit", null, "Save", null, ContentDialogButton.Close).DefaultButton == ContentDialogButton.Close,
            "A dialog constructor chose the wrong default action.");
        Check(!cancelOnly.SelectAllOnOpen && !new DialogLayout().SelectAllOnOpen, "Text selection must be opt-in.");
        try
        {
            _ = new DialogPresenter(root).ShowWindowAsync(new DialogLayout(), new Size(420, 300), (DialogWindowMode)42);
            throw new InvalidOperationException("The presenter accepted an unknown window mode.");
        }
        catch (ArgumentOutOfRangeException error) when (error.ParamName == "mode")
        {
        }
    }

    [DynamicWindowsRuntimeCast(typeof(TextBlock))]
    private async Task ContentDialogOpensAndDisplaysValidation(Grid root)
    {
        Begin();
        var field = new TextBox { Text = "Example" };
        var dialog = new Dialog("Edit", field, "Save") { InitialFocusElement = field, SelectAllOnOpen = true };
        var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dialog.Opened += (_, _) => opened.TrySetResult();

        var presentation = new DialogPresenter(root).ShowAsync(dialog);
        await WaitForOpenAsync(opened.Task, presentation);
        try
        {
            var error = (TextBlock)dialog.FindName("ErrorText");
            await WaitForInitialSelectionAsync(field, "Example");
            dialog.ShowError("Enter a different value.");
            Check(error is { Text: "Enter a different value.", Visibility: Visibility.Visible }, "The validation message was not shown.");
            dialog.ShowError(null);
            Check(error.Visibility == Visibility.Collapsed, "Clearing the validation message left the error visible.");
        }
        finally
        {
            dialog.Hide();
        }

        Check(
            await presentation.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.None,
            "Dismissing Dialog returned the wrong result.");
    }

    private static async Task LayoutFollowsContentDialogFocusOrder(Grid root)
    {
        Begin();
        var presenter = new DialogPresenter(root);
        foreach (var windowed in new[] { false, true })
        {
            var first = new TextBox { Header = "First" };
            var second = new TextBox { Header = "Second", Text = "Selected" };
            var layout = new DialogLayout
            {
                Title = "Edit",
                Content = new StackPanel { Children = { new Button { IsEnabled = false }, first, second } },
                PrimaryButtonText = "Save",
                SecondaryButtonText = "More",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Secondary,
                ShowDismissButton = true,
                HelpButtonCommand = new XamlUICommand(),
            };

            await VerifyFocusAsync(() => first);
            layout.InitialFocusElement = second;
            layout.SelectAllOnOpen = true;
            await VerifyFocusAsync(() => second);
            layout.InitialFocusElement = null;
            layout.Content = new Border();
            await VerifyFocusAsync(() => GetButton(layout, "PART_SecondaryButton"));
            layout.IsSecondaryButtonEnabled = false;
            await VerifyFocusAsync(() => GetButton(layout, "PART_PrimaryButton"));
            layout.DefaultButton = ContentDialogButton.None;
            layout.IsPrimaryButtonEnabled = false;
            await VerifyFocusAsync(() => GetButton(layout, "PART_CloseButton"));

            async Task VerifyFocusAsync(Func<Control> expected)
            {
                var ready = NextOpen(layout);
                var result = windowed ? presenter.ShowWindowAsync(layout, new Size(420, 400)) : presenter.ShowAsync(layout);
                await WaitForOpenAsync(ready, result);
                try
                {
                    var target = expected();
                    Check(
                        target.FocusState != FocusState.Unfocused,
                        $"Expected initial focus on {target.Name} {target} (windowed: {windowed}).");
                    if (target == second)
                    {
                        Check(second.SelectedText == second.Text, "The explicit field lost its initial selection.");
                    }
                }
                finally
                {
                    InvokeButton(layout, "PART_CloseButton");
                    await result.WaitAsync(TimeSpan.FromSeconds(10));
                }
            }
        }
    }

    private static async Task InitialFocusWaitsForField(Grid root)
    {
        Begin();
        var body = new Grid();
        var field = new TextBox { Text = "Delayed" };
        var dialog = new Dialog("Edit", body, "Save") { InitialFocusElement = field, SelectAllOnOpen = true };
        var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dialog.Opened += (_, _) => opened.TrySetResult();
        var result = new DialogPresenter(root).ShowAsync(dialog);
        await WaitForOpenAsync(opened.Task, result);
        try
        {
            // Load the field after any focus work queued by Opened.
            Check(
                root.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => body.Children.Add(field)),
                "Could not schedule the initial field.");
            await WaitForInitialSelectionAsync(field, "Delayed");
            Check(field.FocusState != FocusState.Unfocused, "The late-loading initial field did not receive focus.");
        }
        finally
        {
            dialog.Hide();
        }

        await result.WaitAsync(TimeSpan.FromSeconds(10));
    }

    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [DynamicWindowsRuntimeCast(typeof(TextBlock))]
    [DynamicWindowsRuntimeCast(typeof(ScrollViewer))]
    private static async Task LayoutValidationPreservesInput(Grid root)
    {
        Begin();
        var presenter = new DialogPresenter(root);
        foreach (var windowed in new[] { false, true })
        {
            var field = new TextBox { Text = "Draft" };
            var notes = new CheckBox { Content = "Notes", FocusVisualMargin = new Thickness(-3) };
            var layout = new DialogLayout
            {
                Title = "Edit",
                Content = new StackPanel { Children = { field, new Border { Height = 1600 }, notes } },
                InitialFocusElement = field,
                SelectAllOnOpen = true,
                PrimaryButtonText = "Save"
            };
            field.TextChanged += (_, _) => layout.ShowError(null);
            layout.ValidatePrimaryAsync = async token =>
            {
                await Task.Yield();
                token.ThrowIfCancellationRequested();
                if (field.Text == "Draft")
                {
                    layout.ShowError("Choose another name.");
                    return false;
                }

                return true;
            };
            var opened = NextOpen(layout);
            var result = windowed ? presenter.ShowWindowAsync(layout, new Size(420, 340)) : presenter.ShowAsync(layout);
            await WaitForOpenAsync(opened, result);
            await WaitForInitialSelectionAsync(field, "Draft");
            var visual = (FrameworkElement)VisualTreeHelper.GetChild(layout, 0);
            var error = (TextBlock)visual.FindName("PART_ErrorText");
            var body = (ScrollViewer)visual.FindName("PART_Body");
            var primary = GetButton(layout, "PART_PrimaryButton");
            InvokeButton(primary);
            await UntilAsync(() => error.Visibility == Visibility.Visible && error.ActualHeight > 0 && primary.IsEnabled);
            Check(
                !result.IsCompleted
                && field.Text == "Draft"
                && error.Text == "Choose another name."
                && AutomationProperties.GetLiveSetting(error) == AutomationLiveSetting.Polite,
                "Validation did not preserve the draft and display a live error.");
            Check(
                body.ScrollableHeight > 0
                && error.TransformToVisual(body).TransformPoint(default).Y >= body.ActualHeight - 1
                && error.TransformToVisual(primary).TransformPoint(default).Y + error.ActualHeight <= 0,
                "The error must remain between the scrolling form and the actions.");
            var focusRect = new TaskCompletionSource<Rect>(TaskCreationOptions.RunContinuationsAsynchronously);
            var content = (FrameworkElement)visual.FindName("PART_Content");
            content.BringIntoViewRequested += (_, args) =>
            {
                if (args.TargetElement == notes)
                {
                    focusRect.TrySetResult(args.TargetRect);
                }
            };
            Check(notes.Focus(FocusState.Keyboard), "Could not move keyboard focus to the last field.");
            notes.StartBringIntoView();
            var rect = await focusRect.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Check(
                rect.Top <= -3 && rect.Bottom >= notes.ActualHeight + 3,
                $"The scroll request {rect} did not include the focus outline for a {notes.ActualHeight} field ({notes.FocusState}).");
            field.Text = "Updated";
            await UntilAsync(() => error.Visibility == Visibility.Collapsed);
            InvokeButton(primary);
            Check(
                await result.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.Primary,
                "Correcting the field did not allow the user to retry.");
        }
    }

    private static async Task ValidatorFaultReachesCaller(Grid root)
    {
        Begin();
        var presenter = new DialogPresenter(root);
        foreach (var windowed in new[] { false, true })
        {
            var failure = new InvalidOperationException("Unexpected validation failure.");
            var layout = new DialogLayout
            {
                Title = "Validate", PrimaryButtonText = "Save", ValidatePrimaryAsync = _ => Task.FromException<bool>(failure)
            };
            var opened = NextOpen(layout);
            var result = windowed ? presenter.ShowWindowAsync(layout, new Size(420, 300)) : presenter.ShowAsync(layout);
            await WaitForOpenAsync(opened, result);
            InvokeButton(layout, "PART_PrimaryButton");
            try
            {
                await result.WaitAsync(TimeSpan.FromSeconds(10));
                throw new InvalidOperationException("A validator fault was lost.");
            }
            catch (InvalidOperationException error) when (error == failure)
            {
                Check(!layout.IsLoaded && layout.ErrorMessage is null, "An unexpected failure leaked into the dialog.");
            }
        }
    }

    [DynamicWindowsRuntimeCast(typeof(TitleBar))]
    [DynamicWindowsRuntimeCast(typeof(Button))]
    [DynamicWindowsRuntimeCast(typeof(TextBlock))]
    private async Task LayoutCanMoveBetweenPresentationModes(Grid root)
    {
        Begin();
        root.FlowDirection = FlowDirection.RightToLeft;
        var command = new TestHelpCommand();
        var layout = new DialogLayout
        {
            Title = "Reuse",
            SecondaryButtonText = "Alternate",
            Severity = DialogSeverity.Informational,
            HelpButtonCommand = command,
            HelpButtonCommandParameter = "overlay"
        };
        var opened = NextOpen(layout);
        var presenter = new DialogPresenter(root);
        var result = presenter.ShowAsync(layout);
        await WaitForOpenAsync(opened, result);
        Check(layout.FlowDirection == FlowDirection.RightToLeft, "The overlay did not inherit the owner's reading direction.");
        var help = FindVisual(layout, element => AutomationProperties.GetAutomationId(element) == "DialogHeaderHelpButton") as Button;
        var dismiss = FindVisual(layout, element => AutomationProperties.GetAutomationId(element) == "DialogDismissButton");
        Check(
            help is { Visibility: Visibility.Visible } && dismiss is not null && Grid.GetColumn(help) + 1 == Grid.GetColumn(dismiss),
            "The layout help button was not next to the heading close button.");
        command.SetEnabled(false);
        await UntilAsync(() => !help!.IsEnabled);
        command.SetEnabled(true);
        await UntilAsync(() => help!.IsEnabled);
        InvokeButton(help!);
        await UntilAsync(() => command.Requests.Count > 0);
        Check(command.Requests is ["overlay"] && !result.IsCompleted, "In-app Help did not run once and leave the layout open.");
        InvokeButton(layout, "PART_SecondaryButton");
        Check(
            await result.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.Secondary,
            "The secondary action returned the wrong result.");

        opened = NextOpen(layout);
        layout.CanDismiss = false;
        var ownerHandle = WindowNative.GetWindowHandle(this._window);
        result = presenter.ShowWindowAsync(layout, new Size(420, 300));
        await WaitForOpenAsync(opened, result);
        Check(layout.FlowDirection == FlowDirection.RightToLeft, "The modal window did not inherit the owner's reading direction.");
        if (AppWindowTitleBar.IsCustomizationSupported())
        {
            var caption = FindVisual(layout.XamlRoot.Content, element => element is TitleBar) as TitleBar;
            var captionHelp = caption?.RightHeader as Button;
            Check(
                captionHelp is { Visibility: Visibility.Visible, Content: "?" },
                "The modal layout did not put help next to the native caption buttons.");
            var dialogRoot = layout.XamlRoot;
            var titleBar = AppWindow.GetFromWindowId(dialogRoot.ContentIslandEnvironment.AppWindowId).TitleBar;
            var bounds = captionHelp!.TransformToVisual(caption).TransformBounds(
                new Rect(0, 0, captionHelp.ActualWidth, captionHelp.ActualHeight));
            var closeLeft = caption!.ActualWidth - titleBar.RightInset / dialogRoot.RasterizationScale;
            Check(Math.Abs(closeLeft - bounds.Right) < 1, "The caption help did not sit immediately to the left of close.");
            Check(Math.Abs(bounds.Top + bounds.Height / 2 - 16) < 1, "The caption help did not align vertically with close.");
            Check(caption.IconSource is null, "The severity icon appeared in the window caption.");
            var appIcon = new SymbolIconSource { Symbol = Symbol.Home };
            layout.WindowIconSource = appIcon;
            Check(caption.IconSource == appIcon, "The caption did not pick up the app icon.");
            layout.WindowTitle = "A long document title that should be trimmed before the Help and Close caption buttons "
                                 + "even when it contains a long localized application name";
            caption.UpdateLayout();
            var title = FindVisual(caption, element => element.Name == "PART_TitleText") as TextBlock;
            Check(title is { IsTextTrimmed: true, ActualWidth: > 0 }, "A long caption was not trimmed.");
            var helpRight = captionHelp.TransformToVisual(caption).TransformPoint(new Point(captionHelp.ActualWidth, 0)).X;
            Check(Math.Abs(closeLeft - helpRight) < 1, "A long title pushed Help away from Close.");
            layout.WindowIconSource = null;
            Check(caption.IconSource is null, "The caption kept the previous app icon.");
            var clientPoint = captionHelp.TransformToVisual(null).TransformPoint(
                new Point(captionHelp.ActualWidth / 2, captionHelp.ActualHeight / 2));
            var x = (int)Math.Round(clientPoint.X * dialogRoot.RasterizationScale);
            var y = (int)Math.Round(clientPoint.Y * dialogRoot.RasterizationScale);
            var input = InputNonClientPointerSource.GetForWindowId(dialogRoot.ContentIslandEnvironment.AppWindowId);
            Check(
                input.GetRegionRects(NonClientRegionKind.Passthrough).Any(region =>
                    x >= region.X && x < region.X + region.Width && y >= region.Y && y < region.Y + region.Height),
                "The help button was inside the non-interactive caption drag region.");
            Check(
                help?.Visibility == Visibility.Collapsed
                || FindVisual(layout, element => AutomationProperties.GetAutomationId(element) == "DialogHeaderHelpButton") is
                    { Visibility: Visibility.Collapsed }, "The modal layout showed a second help button below the caption.");
            layout.HelpButtonCommand = null;
            Check(caption.RightHeader is null && captionHelp.Command is null, "Clearing Help left a caption command attached.");
            layout.HelpButtonCommand = command;
            await UntilAsync(() => caption.RightHeader is Button { IsLoaded: true });
        }

        layout.HelpButtonCommandParameter = "window";
        var windowHelp = FindVisual(
            layout.XamlRoot.Content,
            element => element.Visibility == Visibility.Visible
                       && AutomationProperties.GetAutomationId(element) == "DialogHeaderHelpButton") as Button;
        Check(windowHelp is not null, "The window did not show a Help button.");
        InvokeButton(windowHelp!);
        await UntilAsync(() => command.Requests.Count > 1);
        Check(command.Requests is ["overlay", "window"] && !result.IsCompleted, "Window Help used a stale parameter or closed the dialog.");
        Check(IsWindowEnabled(ownerHandle) == 0, "The modal window did not block input to its owner.");
        InvokeButton(layout, "PART_CloseButton");
        Check(await result.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.None, "The window did not return the close result.");
        Check(IsWindowEnabled(ownerHandle) != 0, "The owner was still disabled after the modal window closed.");

        EnableWindow(ownerHandle, 0);
        try
        {
            opened = NextOpen(layout);
            result = presenter.ShowWindowAsync(layout, new Size(420, 300));
            await WaitForOpenAsync(opened, result);
            InvokeButton(layout, "PART_CloseButton");
            await result.WaitAsync(TimeSpan.FromSeconds(10));
            Check(IsWindowEnabled(ownerHandle) == 0, "The dialog enabled an owner it did not disable.");
        }
        finally
        {
            EnableWindow(ownerHandle, 1);
        }

        opened = NextOpen(layout);
        result = presenter.ShowAsync(layout);
        await WaitForOpenAsync(opened, result);
        InvokeButton(layout, "PART_CloseButton");
        Check(
            await result.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.None,
            "The layout could not be reused after a window closed.");
    }

    private static async Task OwnerShutdownClosesDialog()
    {
        Begin();
        var loaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ownerRoot = new Grid();
        ownerRoot.Loaded += (_, _) => loaded.TrySetResult();
        var owner = new Window { Content = ownerRoot };
        var ownerClosed = false;
        try
        {
            owner.AppWindow.Show(false);
            await loaded.Task.WaitAsync(TimeSpan.FromSeconds(10));

            var presenter = new DialogPresenter(ownerRoot);
            var windows = new List<(DialogLayout Layout, nint Handle, Task<ContentDialogResult> Result)>();
            foreach (var mode in new[] { DialogWindowMode.Modeless, DialogWindowMode.Modeless, DialogWindowMode.Modal })
            {
                var layout = new DialogLayout { Title = "Owner shutdown", CanDismiss = false, ShowSmokeOverlay = true };
                var opened = NextOpen(layout);
                var result = presenter.ShowWindowAsync(layout, new Size(420, 300), mode);
                await WaitForOpenAsync(opened, result);
                var handle = Win32Interop.GetWindowFromWindowId(layout.XamlRoot.ContentIslandEnvironment.AppWindowId);
                Check(handle != 0 && IsWindow(handle) != 0, "An owned window was not created.");
                windows.Add((layout, handle, result));
            }

            var pending = new DialogLayout { Title = "Closing before first frame" };
            var pendingOpened = NextOpen(pending);
            var pendingResult = presenter.ShowWindowAsync(pending, new Size(420, 300), DialogWindowMode.Modeless);
            owner.Close();
            ownerClosed = true;
            Check(
                await pendingResult.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.None
                && !pendingOpened.IsCompleted
                && pending.Parent is null, "A pending window opened after owner shutdown.");
            foreach (var (layout, handle, result) in windows)
            {
                Check(
                    await result.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.None,
                    "Closing the owner did not dismiss an owned window.");
                Check(IsWindow(handle) == 0 && layout.Parent is null, "An owned window or layout outlived its owner.");
            }
        }
        finally
        {
            if (!ownerClosed)
            {
                owner.Close();
            }
        }
    }

    private static async Task OwnerShutdownDismissesContentDialog()
    {
        Begin();
        var root = new Grid();
        var owner = new Window { Content = root };
        var dialog = new Dialog("Owner shutdown", "Closing this window dismisses the dialog.");
        var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dialog.Opened += (_, _) => opened.TrySetResult();
        dialog.Closed += (_, _) => closed.TrySetResult();
        Task<ContentDialogResult> result;
        try
        {
            owner.AppWindow.Show(false);
            await UntilAsync(() => root.IsLoaded);
            result = new DialogPresenter(root).ShowAsync(dialog);
            await WaitForOpenAsync(opened.Task, result);
        }
        finally
        {
            owner.Close();
        }

        Check(await result.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.None, "The content dialog outlived its owner.");
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Check(
            dialog.GetBindingExpression(FrameworkElement.FlowDirectionProperty) is null, "The content dialog retained its owner binding.");
    }

    private static async Task OwnerShutdownReleasesLayout(Grid nextRoot)
    {
        Begin();
        var root = new Grid();
        var owner = new Window { Content = root };
        var started = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var validation = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var layout = new DialogLayout
        {
            CanDismiss = false,
            PrimaryButtonText = "Save",
            ValidatePrimaryAsync = token =>
            {
                started.TrySetResult(token);
                return validation.Task;
            }
        };
        var opened = NextOpen(layout);
        Task<ContentDialogResult> result;
        CancellationToken token;
        try
        {
            owner.AppWindow.Show(false);
            await UntilAsync(() => root.IsLoaded);
            result = new DialogPresenter(root).ShowAsync(layout);
            await WaitForOpenAsync(opened, result);
            InvokeButton(layout, "PART_PrimaryButton");
            token = await started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally
        {
            owner.Close();
        }

        Check(
            await result.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.None && token.IsCancellationRequested,
            "Owner shutdown did not dismiss the overlay and cancel validation.");
        Check(layout.Parent is null, "The overlay retained the layout after owner shutdown.");
        layout.ValidatePrimaryAsync = null;
        opened = NextOpen(layout);
        result = new DialogPresenter(nextRoot).ShowAsync(layout);
        await WaitForOpenAsync(opened, result);
        validation.SetResult(true);
        await Task.Yield();
        Check(!result.IsCompleted && GetButton(layout, "PART_PrimaryButton").IsEnabled, "Late validation affected the next presentation.");
        InvokeButton(layout, "PART_CloseButton");
        Check(
            await result.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.None,
            "The reused layout returned the previous Save result.");
    }

    private static void DialogPositionUsesVirtualScreenCoordinates()
    {
        Begin();
        var workArea = new RectInt32(12, 40, 1800, 1000);
        var right = DialogPresenter.GetWindowBounds(
            new RectInt32(2280, 200, 880, 640), new RectInt32(1920, 0, 1920, 1080), workArea, 1.5, new Size(400, 300));
        Check(right.Equals(new RectInt32(2420, 295, 600, 450)), "The dialog was not centered on the positive-origin display.");

        var upperLeft = DialogPresenter.GetWindowBounds(
            new RectInt32(-2100, -1300, 500, 500), new RectInt32(-1920, -1080, 1920, 1080), workArea, 2, new Size(3000, 700));
        Check(upperLeft.Equals(new RectInt32(-1908, -1040, 1800, 1000)), "The dialog was not clamped to the negative-origin work area.");
    }

    private async Task PendingValidationIsCanceledOnDismiss(Grid root)
    {
        Begin();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var canceled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var layout = new DialogLayout
        {
            Title = "Validate",
            PrimaryButtonText = "Save",
            ValidatePrimaryAsync = async cancellationToken =>
            {
                started.TrySetResult();
                try
                {
                    await Task.Delay(Timeout.Infinite, cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    canceled.TrySetResult();
                    throw;
                }

                return true;
            }
        };
        var opened = NextOpen(layout);
        var result = new DialogPresenter(root).ShowAsync(layout);
        await WaitForOpenAsync(opened, result);
        InvokeButton(layout, "PART_PrimaryButton");
        await started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        InvokeButton(layout, "PART_CloseButton");
        Check(await result.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.None, "Dismissal returned the primary result.");
        await canceled.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }

    private static async Task DismissalWinsOverLateValidationFailure(Grid root)
    {
        Begin();
        var started = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var validation = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var layout = new DialogLayout
        {
            PrimaryButtonText = "Save",
            ValidatePrimaryAsync = token =>
            {
                started.TrySetResult(token);
                return validation.Task;
            }
        };
        var opened = NextOpen(layout);
        var result = new DialogPresenter(root).ShowAsync(layout);
        await WaitForOpenAsync(opened, result);
        InvokeButton(layout, "PART_PrimaryButton");
        var token = await started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var closeObserved = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        GetButton(layout, "PART_CloseButton").Click += (_, _) =>
        {
            closeObserved.TrySetResult(token.IsCancellationRequested);
            validation.TrySetException(new InvalidOperationException("Late validation failure"));
        };
        InvokeButton(layout, "PART_CloseButton");
        Check(await closeObserved.Task.WaitAsync(TimeSpan.FromSeconds(10)), "Dismissal did not immediately cancel validation.");
        Check(
            await result.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.None,
            "The validator overwrote the result of an accepted dismissal.");
    }

    private static async Task NativeOverlayDismissalWinsOverLateValidationFailure(Grid root)
    {
        Begin();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var validation = new TaskCompletionSource<bool>();
        var layout = new DialogLayout
        {
            CanDismiss = false,
            PrimaryButtonText = "Save",
            ValidatePrimaryAsync = _ =>
            {
                started.TrySetResult();
                return validation.Task;
            }
        };
        var opened = NextOpen(layout);
        var result = new DialogPresenter(root).ShowAsync(layout);
        await WaitForOpenAsync(opened, result);
        var dialog = GetOverlayHost(layout);
        dialog.Hide();
        await Task.Yield();
        Check(!result.IsCompleted, "The overlay allowed native dismissal with CanDismiss disabled.");
        layout.CanDismiss = true;
        InvokeButton(layout, "PART_PrimaryButton");
        await started.Task.WaitAsync(TimeSpan.FromSeconds(10));

        ContentDialogClosingDeferral? close = null;
        dialog.Closing += (_, args) => close = args.GetDeferral();
        dialog.Hide();
        try
        {
            Check(close is not null, "The native close did not start.");
            validation.SetException(new InvalidOperationException("Late validation failure"));
            await Task.Yield();
        }
        finally
        {
            close?.Complete();
        }

        Check(
            await result.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.None,
            "The validator overwrote the result of a native overlay dismissal.");
    }

    private static async Task PrimaryCannotRunAgainDuringClose(Grid root)
    {
        Begin();
        var validationCount = 0;
        var layout = new DialogLayout
        {
            PrimaryButtonText = "Save",
            ValidatePrimaryAsync = _ =>
            {
                validationCount++;
                return Task.FromResult(validationCount != 1);
            }
        };
        var opened = NextOpen(layout);
        var result = new DialogPresenter(root).ShowAsync(layout);
        await WaitForOpenAsync(opened, result);
        InvokeButton(layout, "PART_PrimaryButton");
        await UntilAsync(() => validationCount == 1 && GetButton(layout, "PART_PrimaryButton").IsEnabled);
        var dialog = GetOverlayHost(layout);
        var closing = new TaskCompletionSource<ContentDialogClosingDeferral>(TaskCreationOptions.RunContinuationsAsynchronously);
        dialog.Closing += (_, args) => closing.TrySetResult(args.GetDeferral());
        InvokeButton(layout, "PART_PrimaryButton");
        var deferral = await closing.Task.WaitAsync(TimeSpan.FromSeconds(10));
        try
        {
            Check(!GetButton(layout, "PART_PrimaryButton").IsEnabled, "Save became available during the closing transition.");
            Check(validationCount == 2, "The validator ran again after accepting Save.");
        }
        finally
        {
            deferral.Complete();
        }

        Check(await result.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.Primary, "Save returned the wrong result.");
        opened = NextOpen(layout);
        result = new DialogPresenter(root).ShowAsync(layout);
        await WaitForOpenAsync(opened, result);
        Check(GetButton(layout, "PART_PrimaryButton").IsEnabled, "The reused layout retained its previous Save state.");
        InvokeButton(layout, "PART_PrimaryButton");
        Check(
            await result.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.Primary && validationCount == 3,
            "The reused layout could not save.");
    }

    private static async Task DismissalBlocksPrimary(Grid root)
    {
        Begin();
        foreach (var action in new[] { "PART_CloseButton", "PART_SecondaryButton", "PART_DismissButton", null })
        {
            var validationCount = 0;
            var layout = new DialogLayout
            {
                PrimaryButtonText = "Save",
                SecondaryButtonText = "Discard",
                ShowDismissButton = true,
                ValidatePrimaryAsync = _ =>
                {
                    validationCount++;
                    return Task.FromResult(true);
                }
            };
            var opened = NextOpen(layout);
            var result = new DialogPresenter(root).ShowAsync(layout);
            await WaitForOpenAsync(opened, result);
            var dialog = GetOverlayHost(layout);
            var closing = new TaskCompletionSource<ContentDialogClosingDeferral>(TaskCreationOptions.RunContinuationsAsynchronously);
            dialog.Closing += (_, args) => closing.TrySetResult(args.GetDeferral());
            if (action is null)
            {
                dialog.Hide();
            }
            else
            {
                InvokeButton(layout, action);
            }

            var deferral = await closing.Task.WaitAsync(TimeSpan.FromSeconds(10));
            try
            {
                layout.Title = "Closing";
                Check(!GetButton(layout, "PART_PrimaryButton").IsEnabled, $"Save was enabled during {action ?? "native dismissal"}.");
            }
            finally
            {
                deferral.Complete();
            }

            var expected = action == "PART_SecondaryButton" ? ContentDialogResult.Secondary : ContentDialogResult.None;
            Check(await result.WaitAsync(TimeSpan.FromSeconds(10)) == expected && validationCount == 0, "Save interfered with dismissal.");
        }
    }

    private static async Task PrimaryCanRetryAfterCloseVeto(Grid root)
    {
        Begin();
        foreach (var nativeDismissal in new[] { false, true })
        {
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var validation = new TaskCompletionSource<bool>();
            var validationCount = 0;
            var layout = new DialogLayout
            {
                CanDismiss = nativeDismissal,
                CloseButtonText = string.Empty,
                PrimaryButtonText = "Save",
                ValidatePrimaryAsync = _ =>
                {
                    validationCount++;
                    started.TrySetResult();
                    return validationCount switch
                    {
                        1 => validation.Task,
                        2 => Task.FromResult(false),
                        _ => Task.FromResult(true)
                    };
                }
            };
            var opened = NextOpen(layout);
            var result = new DialogPresenter(root).ShowAsync(layout);
            await WaitForOpenAsync(opened, result);
            var dialog = GetOverlayHost(layout);
            var closing = new TaskCompletionSource<(ContentDialogClosingEventArgs Args, ContentDialogClosingDeferral Deferral)>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            dialog.Closing += HoldFirstClose;
            InvokeButton(layout, "PART_PrimaryButton");
            await started.Task.WaitAsync(TimeSpan.FromSeconds(10));
            if (nativeDismissal)
            {
                dialog.Hide();
            }

            validation.SetResult(true);
            var pending = await closing.Task.WaitAsync(TimeSpan.FromSeconds(10));
            try
            {
                Check(!GetButton(layout, "PART_PrimaryButton").IsEnabled, "Save became available during the pending close.");
                pending.Args.Cancel = true;
            }
            finally
            {
                pending.Deferral.Complete();
            }

            await UntilAsync(() => GetButton(layout, "PART_PrimaryButton").IsEnabled);
            Check(!result.IsCompleted, "The veto closed the overlay.");
            InvokeButton(layout, "PART_PrimaryButton");
            await UntilAsync(() => validationCount == 2 && GetButton(layout, "PART_PrimaryButton").IsEnabled);
            Check(!result.IsCompleted, "A rejected retry closed the overlay.");

            if (nativeDismissal)
            {
                var retryStarted = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
                var neverCompletes = new TaskCompletionSource<bool>();
                layout.CloseButtonText = "Cancel";
                layout.ValidatePrimaryAsync = token =>
                {
                    retryStarted.TrySetResult(token);
                    return neverCompletes.Task;
                };
                InvokeButton(layout, "PART_PrimaryButton");
                var retryToken = await retryStarted.Task.WaitAsync(TimeSpan.FromSeconds(10));
                InvokeButton(layout, "PART_CloseButton");
                Check(
                    await result.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.None && retryToken.IsCancellationRequested,
                    "Dismissing a retry did not release its close deferral and cancel validation.");
                neverCompletes.TrySetResult(true);
                continue;
            }

            InvokeButton(layout, "PART_PrimaryButton");
            Check(
                await result.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.Primary && validationCount == 3,
                "Save could not validate again after the veto.");

            void HoldFirstClose(ContentDialog sender, ContentDialogClosingEventArgs args)
            {
                dialog.Closing -= HoldFirstClose;
                closing.TrySetResult((args, args.GetDeferral()));
            }
        }
    }

    private static async Task CanceledValidationCanRetryAfterCloseVeto(Grid root)
    {
        Begin();
        var started = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var validation = new TaskCompletionSource<bool>();
        var validationCount = 0;
        var layout = new DialogLayout
        {
            CanDismiss = false,
            CloseButtonText = string.Empty,
            SecondaryButtonText = "Back",
            PrimaryButtonText = "Save",
            ValidatePrimaryAsync = token =>
            {
                validationCount++;
                started.TrySetResult(token);
                return validation.Task;
            }
        };
        var opened = NextOpen(layout);
        var result = new DialogPresenter(root).ShowAsync(layout);
        await WaitForOpenAsync(opened, result);
        var dialog = GetOverlayHost(layout);
        var vetoed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        InvokeButton(layout, "PART_PrimaryButton");
        var validationToken = await started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        dialog.Closing += VetoClose;
        InvokeButton(layout, "PART_SecondaryButton");
        Check(await vetoed.Task.WaitAsync(TimeSpan.FromSeconds(10)), "The alternate action did not cancel its pending validator.");
        await UntilAsync(() => GetButton(layout, "PART_PrimaryButton").IsEnabled);
        Check(!result.IsCompleted, "The veto closed the overlay.");
        InvokeButton(layout, "PART_PrimaryButton");
        Check(
            await result.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.Primary && validationCount == 2,
            "The canceled validation prevented a new Save after the veto.");

        void VetoClose(ContentDialog sender, ContentDialogClosingEventArgs args)
        {
            dialog.Closing -= VetoClose;
            args.Cancel = true;
            validation.SetResult(true);
            vetoed.TrySetResult(validationToken.IsCancellationRequested);
        }
    }

    private static async Task ProvisionalCloseVetoDoesNotRepeatValidation(Grid root)
    {
        Begin();
        var validationCount = 0;
        var layout = new DialogLayout
        {
            CanDismiss = false,
            CloseButtonText = string.Empty,
            PrimaryButtonText = "Save",
            ValidatePrimaryAsync = _ =>
            {
                validationCount++;
                return Task.FromResult(true);
            }
        };
        var opened = NextOpen(layout);
        var result = new DialogPresenter(root).ShowAsync(layout);
        await WaitForOpenAsync(opened, result);
        var dialog = GetOverlayHost(layout);
        var closing = new TaskCompletionSource<(ContentDialogClosingEventArgs Args, ContentDialogClosingDeferral Deferral)>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        dialog.Closing += HoldFirstClose;
        InvokeButton(layout, "PART_PrimaryButton");
        var pending = await closing.Task.WaitAsync(TimeSpan.FromSeconds(10));
        try
        {
            var primary = GetButton(layout, "PART_PrimaryButton");
            await UntilAsync(() => primary.IsEnabled);
            var clicked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            primary.Click += (_, _) => clicked.TrySetResult();
            InvokeButton(layout, "PART_PrimaryButton");
            await clicked.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Check(validationCount == 1, "Save ran again while WinUI still held its first close.");
            pending.Args.Cancel = false;
        }
        finally
        {
            pending.Deferral.Complete();
        }

        Check(
            await result.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.Primary,
            "The original deferred close did not return Save.");

        void HoldFirstClose(ContentDialog sender, ContentDialogClosingEventArgs args)
        {
            dialog.Closing -= HoldFirstClose;
            args.Cancel = true;
            closing.TrySetResult((args, args.GetDeferral()));
        }
    }

    private static async Task RepeatedCloseVetoesLeaveSaveAvailable(Grid root)
    {
        Begin();
        var validationCount = 0;
        var closeCount = 0;
        var layout = new DialogLayout
        {
            CanDismiss = false,
            CloseButtonText = string.Empty,
            PrimaryButtonText = "Save",
            ValidatePrimaryAsync = _ =>
            {
                validationCount++;
                return Task.FromResult(true);
            }
        };
        var opened = NextOpen(layout);
        var result = new DialogPresenter(root).ShowAsync(layout);
        await WaitForOpenAsync(opened, result);
        var dialog = GetOverlayHost(layout);
        dialog.Closing += (_, args) => args.Cancel = ++closeCount < 3;
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            InvokeButton(layout, "PART_PrimaryButton");
            await UntilAsync(() => validationCount == attempt && GetButton(layout, "PART_PrimaryButton").IsEnabled);
            Check(!result.IsCompleted, "A veto closed the overlay.");
        }

        InvokeButton(layout, "PART_PrimaryButton");
        Check(
            await result.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.Primary && validationCount == 3,
            "The third Save failed after two consecutive vetoes.");
    }

    private static async Task RejectedRetryCannotCommitPrimary(Grid root)
    {
        Begin();
        var validationCount = 0;
        var layout = new DialogLayout
        {
            CanDismiss = false,
            CloseButtonText = string.Empty,
            PrimaryButtonText = "Save",
            ValidatePrimaryAsync = _ => Task.FromResult(++validationCount != 2)
        };
        var opened = NextOpen(layout);
        var result = new DialogPresenter(root).ShowAsync(layout);
        await WaitForOpenAsync(opened, result);
        var dialog = GetOverlayHost(layout);
        var retryClosing = new TaskCompletionSource<(ContentDialogClosingEventArgs Args, ContentDialogClosingDeferral Deferral)>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var reopened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var closeCount = 0;
        dialog.Opened += (_, _) => reopened.TrySetResult();
        dialog.Closing += OnClosing;
        InvokeButton(layout, "PART_PrimaryButton");
        await UntilAsync(() => closeCount == 1 && GetButton(layout, "PART_PrimaryButton").IsEnabled);
        InvokeButton(layout, "PART_PrimaryButton");
        var retry = await retryClosing.Task.WaitAsync(TimeSpan.FromSeconds(10));
        try
        {
            await UntilAsync(() => retry.Args.Cancel);
            retry.Args.Cancel = false;
        }
        finally
        {
            retry.Deferral.Complete();
        }

        await WaitForOpenAsync(reopened.Task, result);
        InvokeButton(layout, "PART_PrimaryButton");
        Check(
            await result.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.Primary && validationCount == 3,
            "The rejected retry completed the presentation or lost the next Save.");

        void OnClosing(ContentDialog sender, ContentDialogClosingEventArgs args)
        {
            switch (++closeCount)
            {
                case 1:
                    args.Cancel = true;
                    break;
                case 2:
                    args.Cancel = false;
                    retryClosing.TrySetResult((args, args.GetDeferral()));
                    break;
            }
        }
    }

    private async Task LayoutWidthAcrossHosts(Grid root)
    {
        Begin();
        var presenter = new DialogPresenter(root);
        var originalSize = this._window.AppWindow.Size;
        var scale = root.XamlRoot.RasterizationScale;
        var form = new DialogLayout { Title = "Find", Content = new TextBox(), PreferredWidth = 484, AutoSizeWindowHeight = true };
        var message = new DialogLayout { Title = "Saved", Content = "Done.", AutoSizeWindowWidth = true, AutoSizeWindowHeight = true };
        try
        {
            this._window.AppWindow.Resize(new SizeInt32((int)(640 * scale), (int)(480 * scale)));
            await UntilAsync(() => root.XamlRoot.Size.Width > 540);
            foreach (var mode in new DialogWindowMode?[] { null, DialogWindowMode.Modal, DialogWindowMode.Modeless })
            {
                var width = await MeasureWidthAsync(form, mode);
                Check(Math.Abs(width - 484) <= 1, $"Expected a 484 DIP form, got {width} in {mode?.ToString() ?? "overlay"}.");
                var compact = await MeasureWidthAsync(message, mode);
                Check(Math.Abs(compact - 320) <= 1, $"A short message used {compact} DIPs in {mode?.ToString() ?? "overlay"}.");
            }
        }
        finally
        {
            this._window.AppWindow.Resize(originalSize);
        }

        async Task<double> MeasureWidthAsync(DialogLayout layout, DialogWindowMode? mode)
        {
            var opened = NextOpen(layout);
            var result = mode.HasValue
                ? presenter.ShowWindowAsync(layout, new Size(520, 400), mode.Value)
                : presenter.ShowAsync(layout, maxWidth: 520);
            await WaitForOpenAsync(opened, result);
            var width = layout.ActualWidth;
            InvokeButton(layout, "PART_CloseButton");
            await result.WaitAsync(TimeSpan.FromSeconds(10));
            return width;
        }
    }

    private async Task OverlayResizesWithOwner(Grid root)
    {
        Begin();
        var originalSize = this._window.AppWindow.Size;
        var layout = new DialogLayout { Content = new Border { Width = 700, Height = 20 } };
        var scale = root.XamlRoot.RasterizationScale;
        try
        {
            this._window.AppWindow.Resize(new SizeInt32((int)(450 * scale), (int)(420 * scale)));
            await UntilAsync(() => root.XamlRoot.Size.Width < 460);
            var opened = NextOpen(layout);
            var result = new DialogPresenter(root).ShowAsync(layout, maxWidth: 650);
            await WaitForOpenAsync(opened, result);
            try
            {
                var narrow = layout.ActualWidth;
                Check(narrow <= root.XamlRoot.Size.Width - 31, "The initial layout exceeded the owner width.");
                this._window.AppWindow.Resize(new SizeInt32((int)(760 * scale), (int)(420 * scale)));
                await UntilAsync(() => layout.ActualWidth >= 640);
                Check(layout.ActualWidth <= 651, "The layout exceeded the requested maximum.");
                this._window.AppWindow.Resize(new SizeInt32((int)(420 * scale), (int)(420 * scale)));
                await UntilAsync(() => layout.ActualWidth < narrow && root.XamlRoot.Size.Width < 430);
                Check(layout.ActualWidth <= root.XamlRoot.Size.Width - 31, "The layout did not shrink with its owner.");
            }
            finally
            {
                GetOverlayHost(layout).Hide();
                await result.WaitAsync(TimeSpan.FromSeconds(10));
            }
        }
        finally
        {
            this._window.AppWindow.Resize(originalSize);
        }
    }

    [DynamicWindowsRuntimeCast(typeof(ScrollViewer))]
    private async Task CompactDialogsKeepBodyAndActionsReachable(Grid root)
    {
        Begin();
        const string message = "Continuing will overwrite the last saved copy of your document.";
        var layout = new DialogLayout
        {
            Title = "Choose how to handle these changes",
            Subtitle = "Your changes to the report template have not been saved.",
            PrimaryButtonText = "Save changes",
            SecondaryButtonText = "Discard changes",
            CloseButtonText = "Continue editing",
            CanDismiss = false,
        };
        var originalSize = this._window.AppWindow.Size;
        var presenter = new DialogPresenter(root);
        try
        {
            var ownerScale = root.XamlRoot.RasterizationScale;
            this._window.AppWindow.Resize(new SizeInt32((int)(320 * ownerScale), (int)(320 * ownerScale)));
            await UntilAsync(() => root.XamlRoot.Size.Width <= 320);
            foreach (var windowed in new[] { false, true })
            {
                layout.Content = message;
                var opened = NextOpen(layout);
                var result = windowed ? presenter.ShowWindowAsync(layout, new Size(320, 320)) : presenter.ShowAsync(layout);
                await WaitForOpenAsync(opened, result);
                try
                {
                    var window = AppWindow.GetFromWindowId(layout.XamlRoot.ContentIslandEnvironment.AppWindowId);
                    var scale = layout.XamlRoot.RasterizationScale;
                    var viewport = (ScrollViewer)VisualTreeHelper.GetChild(layout, 0);
                    var body = (ScrollViewer)viewport.FindName("PART_Body");
                    var close = GetButton(layout, "PART_CloseButton");
                    var primary = GetButton(layout, "PART_PrimaryButton");
                    await UntilAsync(() =>
                        viewport.ScrollableHeight > 0
                        && primary.FocusState != FocusState.Unfocused
                        && primary.TransformToVisual(viewport).TransformPoint(default).Y >= -1
                        && primary.TransformToVisual(viewport).TransformPoint(new Point(0, primary.ActualHeight)).Y
                        <= viewport.ActualHeight + 1);
                    foreach (var (width, height) in new[] { (320, 320), (300, 280) })
                    {
                        window.Resize(new SizeInt32((int)(width * scale), (int)(height * scale)));
                        await UntilAsync(() => layout.XamlRoot.Size.Width <= width && viewport.ScrollableHeight > 0);
                        Check(body.ActualHeight > 0 && body.ScrollableHeight == 0, "The compact body was clipped.");
                        viewport.ChangeView(null, 0, null, true);
                        await UntilAsync(() => viewport.VerticalOffset == 0);
                        Check(
                            body.TransformToVisual(viewport).TransformPoint(new Point()).Y < viewport.ActualHeight,
                            "The compact body was not visible at the top.");
                        viewport.ChangeView(null, viewport.ScrollableHeight, null, true);
                        await UntilAsync(() => close.TransformToVisual(viewport).TransformPoint(new Point(0, close.ActualHeight)).Y
                                               <= viewport.ActualHeight + 1);
                    }

                    layout.IsBodyScrollEnabled = false;
                    layout.Content = new Border { Height = 800 };
                    layout.UpdateLayout();
                    Check(
                        body.ActualHeight > 0 && body.ActualHeight <= viewport.ActualHeight && body.ScrollableHeight == 0,
                        "A self-scrolling control was given an unbounded viewport.");
                    layout.IsBodyScrollEnabled = true;
                    window.Resize(new SizeInt32((int)(640 * scale), (int)(540 * scale)));
                    await UntilAsync(() => viewport.ScrollableHeight == 0 && body.ScrollableHeight > 0);
                    Check(
                        close.TransformToVisual(viewport).TransformPoint(new Point(0, close.ActualHeight)).Y <= viewport.ActualHeight + 1,
                        "The footer did not return to its fixed position.");
                    if (!windowed)
                    {
                        // Reopen the same layout in a window after scrolling to the last action.
                        layout.Content = message;
                        window.Resize(new SizeInt32((int)(320 * scale), (int)(280 * scale)));
                        await UntilAsync(() => viewport.ScrollableHeight > 0);
                        viewport.ChangeView(null, viewport.ScrollableHeight, null, true);
                        await UntilAsync(() => viewport.VerticalOffset > 0);
                    }
                }
                finally
                {
                    InvokeButton(layout, "PART_CloseButton");
                    await result.WaitAsync(TimeSpan.FromSeconds(10));
                }
            }
        }
        finally
        {
            this._window.AppWindow.Resize(originalSize);
        }
    }

    [DynamicWindowsRuntimeCast(typeof(ScrollViewer))]
    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    private static async Task WindowHeightFollowsWorkArea()
    {
        Begin();
        var filters = new Expander { Header = "More filters", Content = new Border { Height = 220 } };
        var layout = new DialogLayout { Title = "Find", Content = filters, PrimaryButtonText = "Find" };
        var body = new Border { Child = layout };
        var row = new RowDefinition();
        var host = new Grid { RowDefinitions = { row }, Children = { body } };
        var window = new Window { Content = host };
        var appWindow = window.AppWindow;
        appWindow.IsShownInSwitchers = false;
        try
        {
            window.Activate();
            await UntilAsync(() => body.IsLoaded && body.ActualHeight > 0);
            var scale = body.XamlRoot.RasterizationScale;
            var display = DisplayArea.GetFromWindowId(appWindow.Id, DisplayAreaFallback.Nearest);
            var work = display.WorkArea;
            work.Y += display.OuterBounds.Y;
            // Simulate two work areas at the same DPI, using real window move notifications.
            work.Height = (int)(600 * scale);
            using var sizing = new DialogWindowHeight(appWindow, row, body, 600, 0, _ => work);
            await UntilAsync(() => appWindow.Size.Height < 320 * scale);
            var viewport = (FrameworkElement)VisualTreeHelper.GetChild(layout, 0);
            var scroll = (ScrollViewer)viewport.FindName("PART_Body");
            var footer = (FrameworkElement)viewport.FindName("PART_Footer");
            var position = appWindow.Position;
            work.Height = (int)(340 * scale);
            appWindow.Move(new PointInt32(position.X + 8, position.Y));
            await UntilAsync(() => body.MaxHeight < 340);
            filters.IsExpanded = true;
            await UntilAsync(() => appWindow.Size.Height == work.Height && scroll.ScrollableHeight > 0);
            var bottom = footer.TransformToVisual(host).TransformPoint(new Point(0, footer.ActualHeight)).Y;
            Check(footer.ActualHeight > 0 && bottom <= host.ActualHeight + 1, "The footer was clipped on a shorter display.");

            work.Height = (int)(600 * scale);
            appWindow.Move(position);
            await UntilAsync(() => appWindow.Size.Height > 340 * scale && scroll.ScrollableHeight == 0);
            Check(body.XamlRoot.RasterizationScale == scale, "The test relied on a DPI change.");
        }
        finally
        {
            window.Close();
        }
    }

    [DynamicWindowsRuntimeCast(typeof(ScrollViewer))]
    private static async Task WindowHeightFollowsContent(Grid root)
    {
        Begin();
        var extra = new Border { Height = 96 };
        var filters = new Expander { Header = "More filters", Content = extra };
        var layout = new DialogLayout { Title = "Find", Content = filters, PrimaryButtonText = "Find" };
        Check(!layout.AutoSizeWindowHeight, "An owned window must keep its requested height by default.");
        layout.AutoSizeWindowHeight = true;
        var heightAtReveal = 0;
        var presenter = new DialogPresenter(
            root, (handle, cloak) =>
            {
                if (!cloak)
                {
                    heightAtReveal = AppWindow.GetFromWindowId(Win32Interop.GetWindowIdFromWindow(handle)).Size.Height;
                }

                return DialogWindowNative.SetCloaked(handle, cloak);
            });
        foreach (var mode in new[] { DialogWindowMode.Modal, DialogWindowMode.Modeless })
        {
            filters.IsExpanded = false;
            heightAtReveal = 0;
            var opened = NextOpen(layout);
            var result = presenter.ShowWindowAsync(layout, new Size(440, 480), mode);
            await WaitForOpenAsync(opened, result);
            try
            {
                var window = AppWindow.GetFromWindowId(layout.XamlRoot.ContentIslandEnvironment.AppWindowId);
                var scale = layout.XamlRoot.RasterizationScale;
                var viewport = (ScrollViewer)VisualTreeHelper.GetChild(layout, 0);
                var body = (ScrollViewer)viewport.FindName("PART_Body");
                var work = DisplayArea.GetFromWindowId(window.Id, DisplayAreaFallback.Nearest).WorkArea;
                var limit = Math.Min((int)Math.Ceiling(480 * scale), work.Height);
                await UntilAsync(() => filters.ActualHeight > 0 && window.Size.Height < limit);
                var collapsed = window.Size;
                Check(
                    heightAtReveal == collapsed.Height,
                    $"The collapsed window appeared at {heightAtReveal} pixels before settling at {collapsed.Height}.");
                filters.IsExpanded = true;
                await UntilAsync(() => window.Size.Height >= collapsed.Height + 90 * scale && body.ScrollableHeight == 0);
                var expanded = window.Size;
                filters.IsExpanded = false;
                await UntilAsync(() => window.Size.Height == collapsed.Height);
                Check(window.Size.Width == expanded.Width, "Collapsing filters changed the window width.");
                filters.IsExpanded = true;
                await UntilAsync(() => window.Size.Height == expanded.Height && body.ScrollableHeight == 0);

                // The native sizing loop retains its original height across width changes.
                var handle = Win32Interop.GetWindowFromWindowId(window.Id);
                const uint enterSizeMove = 0x0231;
                const uint exitSizeMove = 0x0232;
                SendMessage(handle, enterSizeMove, 0, 0);
                var narrower = expanded.Width - (int)(32 * scale);
                window.Resize(new SizeInt32(narrower, expanded.Height));
                extra.Height = 140;
                await UntilAsync(() => extra.ActualHeight == 140 && window.Size.Width == narrower);
                Check(window.Size.Height == expanded.Height, "The dialog resized during a width drag.");
                window.Resize(new SizeInt32(narrower - 1, expanded.Height));
                SendMessage(handle, exitSizeMove, 0, 0);
                await UntilAsync(() => window.Size.Height > expanded.Height);
                extra.Height = 96;
                window.Resize(new SizeInt32(expanded.Width, window.Size.Height));
                await UntilAsync(() => window.Size.Height == expanded.Height);

                extra.Height = 1000;
                await UntilAsync(() => window.Size.Height == limit && body.ScrollableHeight > 0);
                extra.Height = 96;
                await UntilAsync(() => window.Size.Height == expanded.Height && body.ScrollableHeight == 0);
                var previous = layout.ActualHeight;
                var manual = expanded.Height + (int)(24 * scale);
                window.Resize(new SizeInt32(expanded.Width, manual));
                await UntilAsync(() => layout.ActualHeight > previous + 20);
                filters.IsExpanded = false;
                await UntilAsync(() => filters.ActualHeight < 90);
                Check(
                    window.Size.Height == manual && layout.ActualHeight > previous + 20,
                    "Content changes overrode a manual height adjustment.");
            }
            finally
            {
                InvokeButton(layout, "PART_CloseButton");
                await result.WaitAsync(TimeSpan.FromSeconds(10));
            }
        }
    }

    [DynamicWindowsRuntimeCast(typeof(ResourceDictionary))]
    [DynamicWindowsRuntimeCast(typeof(Grid))]
    private async Task ImplicitDialogStyleCanHideCancel(Grid root)
    {
        Begin();
        const string styleResource = "TestImplicitDialogResources";
        var styles = (ResourceDictionary)this.Resources[styleResource];
        this.Resources.Remove(styleResource);
        this.Resources.MergedDictionaries.Add(styles);
        try
        {
            var dialog = new Dialog("Styled", "Message", "OK");
            dialog.Resources["ContentDialogPadding"] = new Thickness(18);
            var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            dialog.Opened += (_, _) => opened.TrySetResult();
            var result = new DialogPresenter(root).ShowAsync(dialog);
            await WaitForOpenAsync(opened.Task, result);
            try
            {
                Check(dialog.CloseButtonText == string.Empty, "Cancel overrode the implicit application style.");
                var commandSpace = (Grid)FindVisual(dialog, element => element.Name == "CommandSpace")!;
                dialog.Body = new TextBox();
                Check(commandSpace.Padding == new Thickness(18), "Switching to a form replaced the app's custom padding.");
                dialog.FooterPadding = new Thickness(24, 12, 24, 12);
                Check(commandSpace.Padding == dialog.FooterPadding, "Explicit button padding did not take precedence.");
                dialog.ClearValue(Dialog.FooterPaddingProperty);
                Check(commandSpace.Padding == new Thickness(18), "Clearing the override lost the app's custom padding.");
                dialog.CloseButtonText = "Back";
                Check(dialog.CloseButtonText == "Back", "The implicit style overrode an explicit label.");
                dialog.ClearValue(ContentDialog.CloseButtonTextProperty);
                ToolkitLocalization.InvalidateStringResources();
                Check(dialog.CloseButtonText == string.Empty, "Localization restored Cancel over the implicit style.");
            }
            finally
            {
                dialog.Hide();
                await result.WaitAsync(TimeSpan.FromSeconds(10));
            }

            var layout = new DialogLayout { PrimaryButtonText = "OK" };
            var ready = NextOpen(layout);
            result = new DialogPresenter(root).ShowAsync(layout);
            await WaitForOpenAsync(ready, result);
            var close = GetButton(layout, "PART_CloseButton");
            Check(close.Visibility == Visibility.Collapsed, "Localized Cancel overrode the implicit layout style.");
            layout.CloseButtonText = "Back";
            Check(close is { Visibility: Visibility.Visible, Content: "Back" }, "A style overrode the explicit label.");
            layout.ClearValue(DialogLayout.CloseButtonTextProperty);
            ToolkitLocalization.InvalidateStringResources();
            Check(close.Visibility == Visibility.Collapsed, "Clearing the label did not restore the implicit layout style.");
            InvokeButton(layout, "PART_PrimaryButton");
            await result.WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally
        {
            this.Resources.MergedDictionaries.Remove(styles);
        }
    }

    [DynamicWindowsRuntimeCast(typeof(DependencyObject))]
    private static async Task EscapeDismissesWithoutLayoutFocus(Grid root)
    {
        Begin();
        var layout = new DialogLayout { CloseButtonText = string.Empty };
        var opened = NextOpen(layout);
        var result = new DialogPresenter(root).ShowWindowAsync(layout, new Size(420, 300));
        await WaitForOpenAsync(opened, result);
        var focus = FocusManager.GetFocusedElement(layout.XamlRoot) as DependencyObject;
        for (var element = focus; element is not null; element = VisualTreeHelper.GetParent(element))
        {
            Check(element != layout, "The layout acquired initial focus.");
        }

        var handle = Win32Interop.GetWindowFromWindowId(layout.XamlRoot.ContentIslandEnvironment.AppWindowId);
        DialogWindowNative.Activate(handle);
        var focusHandle = GetFocus();
        Check(
            PostMessage(focusHandle == 0 ? handle : focusHandle, 0x0100, 0x1B, 0x00010001) != 0,
            "Escape could not be posted to the modal window.");
        try
        {
            Check(await result.WaitAsync(TimeSpan.FromSeconds(5)) == ContentDialogResult.None, "Escape did not dismiss the modal window.");
        }
        finally
        {
            if (!result.IsCompleted)
            {
                PostMessage(handle, 0x0010, 0, 0);
                await result.WaitAsync(TimeSpan.FromSeconds(10));
            }
        }
    }

    [DynamicWindowsRuntimeCast(typeof(ContentDialog))]
    private static ContentDialog GetOverlayHost(DialogLayout layout)
    {
        DependencyObject? ancestor = layout;
        while (ancestor is not null && ancestor is not ContentDialog)
        {
            ancestor = VisualTreeHelper.GetParent(ancestor);
        }

        return (ContentDialog?)ancestor ?? throw new InvalidOperationException("The overlay host was not found.");
    }

    private static async Task WaitForInitialSelectionAsync(TextBox field, string expected)
    {
        Watch(field);
        if (Enabled)
        {
            Record("await selection", Selection(field));
        }

        try
        {
            await UntilAsync(() => field.SelectedText == expected);
            if (Enabled)
            {
                Record("selection ready", Selection(field));
            }
        }
        catch (OperationCanceledException error)
        {
            throw new InvalidOperationException(
                $"Initial selection was {field.SelectionStart}+{field.SelectionLength} of {expected.Length} characters. "
                + $"Loaded: {field.IsLoaded}, focus: {field.FocusState}.", error);
        }
    }

    private static async Task UntilAsync(Func<bool> condition, [CallerArgumentExpression(nameof(condition))] string? expression = null)
    {
        Record("wait", expression);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try
        {
            while (!condition())
            {
                await Task.Delay(20, timeout.Token);
            }

            Record("ready");
        }
        catch (Exception error)
        {
            Fail(error.Message);
            throw;
        }
    }

    private static Task NextOpen(DialogLayout layout)
    {
        Watch(layout);
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        layout.Opened += OnOpened;
        return ready.Task;

        void OnOpened(object? sender, EventArgs args)
        {
            layout.Opened -= OnOpened;
            Record("layout opened");
            ready.TrySetResult();
        }
    }

    private static async Task WaitForOpenAsync(Task opened, Task<ContentDialogResult> presentation)
    {
        Record("waiting for open");
        try
        {
            if (await Task.WhenAny(opened, presentation).WaitAsync(TimeSpan.FromSeconds(10)) == presentation)
            {
                var result = await presentation;
                throw new InvalidOperationException($"The dialog closed before opening with result {result}.");
            }

            Record("opened");
        }
        catch (Exception error)
        {
            Fail(error.Message);
            throw;
        }
    }

    private static void InvokeButton(DialogLayout layout, string name)
    {
        InvokeButton(GetButton(layout, name));
    }

    private static void InvokeButton(Button button)
    {
        if (Enabled)
        {
            Record("invoke", button.Name);
        }

        var provider = (IInvokeProvider)FrameworkElementAutomationPeer.CreatePeerForElement(button).GetPattern(PatternInterface.Invoke);
        provider.Invoke();
    }

    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [DynamicWindowsRuntimeCast(typeof(Button))]
    private static Button GetButton(DialogLayout layout, string name)
    {
        var visual = (FrameworkElement)VisualTreeHelper.GetChild(layout, 0);
        return (Button)visual.FindName(name);
    }

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmGetWindowAttribute(nint window, uint attribute, out uint value, uint size);

    [LibraryImport("user32.dll")]
    private static partial int IsWindow(nint window);

    [LibraryImport("user32.dll")]
    private static partial int IsWindowEnabled(nint window);

    [LibraryImport("user32.dll")]
    private static partial int EnableWindow(nint window, int enabled);

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    private static partial nint GetFocus();

    [LibraryImport("user32.dll", EntryPoint = "PostMessageW")]
    private static partial int PostMessage(nint window, uint message, nuint wParam, nint lParam);

    [LibraryImport("user32.dll", EntryPoint = "SendMessageW")]
    private static partial nint SendMessage(nint window, uint message, nuint wParam, nint lParam);

    private sealed partial class TestHelpCommand : ICommand
    {
        private bool _enabled = true;

        public List<object?> Requests { get; } = [];

        public event EventHandler? CanExecuteChanged;

        public bool CanExecute(object? parameter)
        {
            return this._enabled;
        }

        public void Execute(object? parameter)
        {
            this.Requests.Add(parameter);
        }

        public void SetEnabled(bool enabled)
        {
            this._enabled = enabled;
            this.CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private sealed class TestStrings : IStringResourceLoader
    {
        public string Language { get; set; } = "First";

        public bool UseInvalidFormats { get; set; }

        public string? GetString(string catalog, string key)
        {
            if (catalog != "JPSoftworks.DesktopToolkit.Dialogs")
            {
                return null;
            }

            return key switch
            {
                "TitleWithSubjectFormat" or "SeverityTitleFormat" when this.UseInvalidFormats => "{",
                "TitleWithSubjectFormat" => "{1}: {0}",
                "WarningSeverityLabel" => $"{this.Language} warning",
                "SuccessSeverityLabel" => $"{this.Language} success",
                "ErrorSeverityLabel" => $"{this.Language} error",
                "SeverityTitleFormat" => "{0}: {1}",
                _ => $"{this.Language} {key}"
            };
        }
    }
}
