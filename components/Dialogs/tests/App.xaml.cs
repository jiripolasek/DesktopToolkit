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
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.Windows.Globalization;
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
        ApplicationLanguages.PrimaryLanguageOverride = "en-US";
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
            if (Environment.GetEnvironmentVariable("DIALOG_EARLY_CLOSE_TEST") is { } timing)
            {
                if (timing == "Loaded")
                {
                    await ImmediateReopen(root, closeOnLoaded: true);
                }
                else
                {
                    for (var index = 0; index < 6; index++)
                    {
                        await ImmediateReopen(root, closeOnLoaded: false);
                        await NativeShowUsesDialogSize(root);
                        Console.WriteLine($"PASS Native reopen {index + 1}");
                    }
                }
                return;
            }

            DefaultLabelFollowsAppLanguage();
            Console.WriteLine("PASS DefaultLabelFollowsAppLanguage");
            await ReusedModalWindowClearsDialogState(root);
            Console.WriteLine("PASS ReusedModalWindowClearsDialogState");
            await ModalCloseWithPendingFocus(root, veto: false);
            Console.WriteLine("PASS FastDismissalCancelsInitialFocus");
            await ModalCloseWithPendingFocus(root, veto: true);
            Console.WriteLine("PASS VetoedClosePreservesInitialFocus");
            await ModifiedModalWindowsAreDiscarded(root);
            Console.WriteLine("PASS ModifiedModalWindowsAreDiscarded");
            await ParkedWindowReleasesPresenters(root);
            Console.WriteLine("PASS ParkedWindowReleasesPresenters");
            await ParkedWindowsFollowTheirOwners(root);
            Console.WriteLine("PASS ParkedWindowsFollowTheirOwners");
            await OwnerShutdownDuringDismissal();
            Console.WriteLine("PASS OwnerShutdownDuringDismissal");
            await OwnerShutdownOverridesPendingClose(defer: false);
            Console.WriteLine("PASS OwnerShutdownOverridesVeto");
            await OwnerShutdownOverridesPendingClose(defer: true);
            Console.WriteLine("PASS OwnerShutdownOverridesDeferral");
            await ModalWindowWithChildClosesInsteadOfParking(root);
            Console.WriteLine("PASS ModalWindowWithChildClosesInsteadOfParking");
            await ModalSetupFailureDiscardsWindow(root);
            Console.WriteLine("PASS ModalSetupFailureDiscardsWindow");
            await InAppDialogStaysCentered(root);
            Console.WriteLine("PASS InAppDialogStaysCentered");
            await KeyboardModifiersAreIsolated(root);
            Console.WriteLine("PASS KeyboardModifiersAreIsolated");
            foreach (var windowed in new[] { false, true })
            {
                await ShortDialogKeyboard(root, windowed);
                Console.WriteLine($"PASS ShortDialogKeyboard windowed={windowed}");
                await ScrollableBodyKeyboard(root, windowed);
                Console.WriteLine($"PASS ScrollableBodyKeyboard windowed={windowed}");
                await DialogSectionKeyboard(root, windowed);
                Console.WriteLine($"PASS DialogSectionKeyboard windowed={windowed}");
            }

            await ReopenedDialogHandlesInput(root);
            Console.WriteLine("PASS ReopenedDialogHandlesInput");
            await ModelessTitleKeyboard(root);
            Console.WriteLine("PASS ModelessTitleKeyboard");
            await WindowMinimumKeepsActionsReachable(root);
            Console.WriteLine("PASS WindowMinimumKeepsActionsReachable");
            await WindowResizeHonorsMaximums(root);
            Console.WriteLine("PASS WindowResizeHonorsMaximums");
            await FindFiltersAdaptToWidth(root);
            Console.WriteLine("PASS FindFiltersAdaptToWidth");
            await DetachedOwnersCannotPresent(root);
            Console.WriteLine("PASS DetachedOwnersCannotPresent");
            await SizeBindingsResolveOnLoading(root);
            Console.WriteLine("PASS SizeBindingsResolveOnLoading");
            await WindowIgnoresInheritedSizes(root);
            Console.WriteLine("PASS WindowIgnoresInheritedSizes");
            await WindowWidthResolvesBeforeReveal(root);
            Console.WriteLine("PASS WindowWidthResolvesBeforeReveal");
            await RootSizeForNextOpening(root);
            Console.WriteLine("PASS RootSizeForNextOpening");
            foreach (var stock in new[] { false, true })
            {
                await this.CloseDeferralSurvivesLayout(root, stock);
                Console.WriteLine($"PASS CloseDeferralSurvivesLayout stock={stock}");
            }

            await this.CompiledSizeBindings(root);
            Console.WriteLine("PASS CompiledSizeBindings");
            await OnlyDialogPopupsBlockModalRequests(root);
            Console.WriteLine("PASS OnlyDialogPopupsBlockModalRequests");
            await ShortConfirmationScrolls(root);
            Console.WriteLine("PASS ShortConfirmationScrolls");
            await this.NativePopupOwnership(root);
            Console.WriteLine("PASS NativePopupOwnership");
            DialogDefaultsAndWindowMode(root);
            Console.WriteLine("PASS DialogDefaultsAndWindowMode");
            var loader = new TestStrings();
            ToolkitLocalization.StringResourceLoader = loader;
            this.LocalizedDefaultsRefreshWithoutReplacingOverrides(root, loader);
            Console.WriteLine("PASS LocalizedDefaultsRefreshWithoutReplacingOverrides");
            this.XamlContentAndStylesApply(root);
            Console.WriteLine("PASS XamlContentAndStylesApply");
            await this.OwnedWindowSetupFailureReleasesOwner(root);
            Console.WriteLine("PASS OwnedWindowSetupFailureReleasesOwner");
            await OwnedWindowClosesAfterDismissalFailure();
            Console.WriteLine("PASS OwnedWindowClosesAfterDismissalFailure");
            await this.OwnedWindowHostsPlainContent(root, isModal: true);
            await this.OwnedWindowHostsPlainContent(root, isModal: false);
            Console.WriteLine("PASS OwnedWindowHostsPlainContent");
            await this.ModalWindowPreservesCallerContent(root);
            Console.WriteLine("PASS ModalWindowPreservesCallerContent");
            await this.CallerModalReturnsActivation(caption: false, background: false);
            await this.CallerModalReturnsActivation(caption: true, background: false);
            await this.CallerModalReturnsActivation(caption: false, background: true);
            Console.WriteLine("PASS CallerModalReturnsActivation");
            await ModalWindowClosesWithOwner();
            Console.WriteLine("PASS ModalWindowClosesWithOwner");
            await this.RenameSampleIgnoresOverlappingRequests(root);
            Console.WriteLine("PASS RenameSampleIgnoresOverlappingRequests");
            await this.RejectedWindowCanStillBeShown(root);
            Console.WriteLine("PASS RejectedWindowCanStillBeShown");
            this.UnavailableModalWindowsAreRejected();
            Console.WriteLine("PASS UnavailableModalWindowsAreRejected");
            await this.NativeWindowKeepsDialogBehavior(root);
            Console.WriteLine("PASS NativeWindowKeepsDialogBehavior");
            await CancelOnlyDialogAcceptsEscape(root);
            Console.WriteLine("PASS CancelOnlyDialogAcceptsEscape");
            await WindowedFormUsesOneSurface(root);
            Console.WriteLine("PASS WindowedFormUsesOneSurface");
            await NativeWindowVisibilityFollowsContent(root, DialogWindowMode.Modal);
            await NativeWindowVisibilityFollowsContent(root, DialogWindowMode.Modeless);
            Console.WriteLine("PASS NativeWindowVisibilityFollowsContent");
            await NativeWindowVisibilityFollowsContent(root, DialogWindowMode.Modal, skipTransitions: true);
            await NativeWindowVisibilityFollowsContent(root, DialogWindowMode.Modeless, skipTransitions: true);
            Console.WriteLine("PASS NativeWindowVisibilityWithoutTransitions");
            await this.NativeWindowCanReopenOnActivation(root);
            Console.WriteLine("PASS NativeWindowCanReopenOnActivation");
            await this.NativeRevealFailureReleasesOwner(root);
            Console.WriteLine("PASS NativeRevealFailureReleasesOwner");
            NativeWindowRejectsAttachedDialog(root);
            Console.WriteLine("PASS NativeWindowRejectsAttachedDialog");
            this.CustomDialogKeepsTemplateSpacing(root);
            Console.WriteLine("PASS CustomDialogKeepsTemplateSpacing");
            await ShortMessagesKeepHeadingAndIconTogether(root);
            Console.WriteLine("PASS ShortMessagesKeepHeadingAndIconTogether");
            await ImmediateReopen(root, closeOnLoaded: false);
            Console.WriteLine("PASS ImmediateReopen");
            await NativeShowUsesDialogSize(root);
            Console.WriteLine("PASS NativeShowUsesDialogSize");
            await this.SurfaceSizingAcrossHosts(root);
            Console.WriteLine("PASS SurfaceSizingAcrossHosts");
            await this.OverlayResizesWithOwner(root);
            Console.WriteLine("PASS OverlayResizesWithOwner");
            await WindowHeightFollowsWorkArea();
            Console.WriteLine("PASS WindowHeightFollowsWorkArea");
            await WindowHeightFollowsContent(root);
            Console.WriteLine("PASS WindowHeightFollowsContent");
            await HeaderDecorationsPreserveNativeTitle(root);
            Console.WriteLine("PASS HeaderDecorationsPreserveNativeTitle");
            await this.StretchedButtonsFollowVisibleActions(root);
            Console.WriteLine("PASS StretchedButtonsFollowVisibleActions");
            await this.ContentDialogOpensAndDisplaysValidation(root);
            Console.WriteLine("PASS ContentDialogOpensAndDisplaysValidation");
            foreach (var windowed in new[] { false, true })
            {
                await DialogFocusOrder(root, windowed);
                Console.WriteLine($"PASS DialogFocusOrder windowed={windowed}");
                await this.ContentAndHeadingTemplates(root, windowed);
                Console.WriteLine($"PASS ContentAndHeadingTemplates windowed={windowed}");
                await DeferredValidationAndRetry(root, windowed);
                Console.WriteLine($"PASS DeferredValidationAndRetry windowed={windowed}");
                await EditorViewports(root, windowed);
                Console.WriteLine($"PASS EditorViewports windowed={windowed}");
            }

            await DismissPendingSearch(root);
            Console.WriteLine("PASS DismissPendingSearch");
            await InitialFocusWaitsForField(root);
            Console.WriteLine("PASS InitialFocusWaitsForField");
            MissingWindowOwnerIsRejected();
            Console.WriteLine("PASS MissingWindowOwnerIsRejected");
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
            await this.NativeModelessWindowsKeepOwnerInteractive(root);
            Console.WriteLine("PASS NativeModelessWindowsKeepOwnerInteractive");
            await OwnerShutdownDismissesContentDialog(null);
            await OwnerShutdownDismissesContentDialog(DialogWindowMode.Modal);
            await OwnerShutdownDismissesContentDialog(DialogWindowMode.Modeless);
            Console.WriteLine("PASS OwnerShutdownDismissesContentDialog");
            DialogPositionUsesVirtualScreenCoordinates();
            Console.WriteLine("PASS DialogPositionUsesVirtualScreenCoordinates");
            await this.ImplicitDialogStyleCanHideCancel(root);
            Console.WriteLine("PASS ImplicitDialogStyleCanHideCancel");
            await ParkModalWindow(root);
            Console.WriteLine("PASS LastOwnerHasParkedWindow");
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

    [DynamicWindowsRuntimeCast(typeof(Style))]
    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [DynamicWindowsRuntimeCast(typeof(Border))]
    [DynamicWindowsRuntimeCast(typeof(Grid))]
    private async Task StretchedButtonsFollowVisibleActions(Grid root)
    {
        Begin();
        var presenter = new DialogPresenter(root);
        foreach (var windowed in new[] { false, true })
        {
            var layout = new Dialog { Title = "Export", Content = new Border { Width = 420, Height = 32 }, PrimaryButtonText = "Export", DefaultButton = ContentDialogButton.Primary };
            var opened = NextOpen(layout);
            var result = windowed ? presenter.ShowWindowAsync(layout) : presenter.ShowAsync(layout);
            await WaitForOpenAsync(opened, result);
            try
            {
                var primary = GetButton(layout, "PrimaryButton");
                var secondary = GetButton(layout, "SecondaryButton");
                var close = GetButton(layout, "CloseButton");
                var visual = (FrameworkElement)VisualTreeHelper.GetChild(layout, 0);
                var area = (FrameworkElement)visual.FindName("PART_ActionsLayout");
                Check(layout.StretchButtons && primary.Style == (Style)Application.Current.Resources["AccentButtonStyle"], "The layout lost the default action.");
                await UntilAsync(() => primary.ActualWidth > 160 && FillsRow(primary, close));
                var footer = (Grid)visual.FindName("CommandSpace");
                Check(footer.Padding == new Thickness(24), "Stretched form buttons lost the standard footer padding.");

                layout.SecondaryButtonText = "Export a copy with the original formatting";
                await UntilAsync(() => secondary.ActualWidth == area.ActualWidth && Grid.GetRow(close) == 2);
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
                layout.Style = (Style)this.Resources["CompactDialogStyle"];
                await UntilAsync(() => primary.ActualWidth <= 160 && Left(primary) > 0);
                Check(footer.Padding == new Thickness(24, 12, 24, 12), "The compact style did not reduce vertical padding.");
                layout.StretchButtons = true;
                await UntilAsync(() => FillsRow(primary, close));
                Check(footer.Padding == new Thickness(24, 12, 24, 12), "Stretching buttons changed the compact padding.");
                layout.ClearValue(Dialog.StretchButtonsProperty);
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
                InvokeButton(layout, "CloseButton");
                await result.WaitAsync(TimeSpan.FromSeconds(10));
            }
        }
    }

    private async Task OwnedWindowHostsPlainContent(Grid root, bool isModal)
    {
        Begin();
        var owner = WindowNative.GetWindowHandle(this._window);
        var editor = new TextBox { Text = "Draft" };
        var window = new Window();
        var handle = WindowNative.GetWindowHandle(window);
        var host = new OwnedWindowHost(window, this._window.AppWindow, isModal);
        var revealed = false;
        editor.Loaded += (_, _) => host.RevealAfterRender(onRevealed: () => revealed = true);
        var showing = host.ShowAsync(() =>
        {
            window.Content = editor;
            host.UpdateSmokeOverlay(root.XamlRoot, enabled: true, brush: null);
        });
        try
        {
            await UntilAsync(() => revealed || showing.IsCompleted);
            Check(revealed && !showing.IsCompleted && editor.IsLoaded && !IsCloaked(handle), "The editor did not appear.");
            Check((IsWindowEnabled(owner) == 0) == isModal, "The window changed owner input incorrectly.");
            Check(VisualTreeHelper.GetOpenPopupsForXamlRoot(root.XamlRoot).Count == (isModal ? 1 : 0),
                "The smoke overlay did not follow window modality.");

            const uint GwOwner = 4;
            Check(GetWindow(handle, GwOwner) == owner, "The window has the wrong native owner.");
            Check(PostMessage(handle, 0x0010, 0, 0) != 0, "Could not close the editor.");
            await showing.WaitAsync(TimeSpan.FromSeconds(5));
            Check(IsWindow(handle) == 0 && IsWindowEnabled(owner) != 0, "Closing the editor did not restore its owner.");
            Check(VisualTreeHelper.GetOpenPopupsForXamlRoot(root.XamlRoot).Count == 0, "Closing the editor left the owner dimmed.");
        }
        finally
        {
            if (!showing.IsCompleted)
            {
                host.Close();
                await showing.WaitAsync(TimeSpan.FromSeconds(5));
            }
        }
    }

    private async Task OwnedWindowSetupFailureReleasesOwner(Grid root)
    {
        Begin();
        var window = new Window();
        var handle = WindowNative.GetWindowHandle(window);
        var host = new OwnedWindowHost(window, this._window.AppWindow, isModal: true);
        var failure = new InvalidOperationException("Failed to initialize the editor.");
        try
        {
            await host.ShowAsync(() =>
            {
                host.UpdateSmokeOverlay(root.XamlRoot, enabled: true, brush: null);
                throw failure;
            });
            throw new InvalidOperationException("The window swallowed a setup error.");
        }
        catch (InvalidOperationException error) when (error == failure)
        {
            Check(IsWindow(handle) == 0, "The failed editor left a window behind.");
            Check(IsWindowEnabled(WindowNative.GetWindowHandle(this._window)) != 0, "The failed editor disabled its owner.");
            Check(VisualTreeHelper.GetOpenPopupsForXamlRoot(root.XamlRoot).Count == 0, "The failed editor left its overlay open.");
        }
    }

    private static async Task OwnedWindowClosesAfterDismissalFailure()
    {
        Begin();
        var owner = new Window { Content = new Grid() };
        var editor = new TextBox();
        var window = new Window();
        var handle = WindowNative.GetWindowHandle(window);
        var failure = new InvalidOperationException("Failed to dismiss the editor.");
        var host = new OwnedWindowHost(window, owner.AppWindow, isModal: true)
        {
            DismissOnOwnerClosing = () => Task.FromException(failure)
        };
        editor.Loaded += (_, _) => host.RevealAfterRender();
        Task showing;
        try
        {
            owner.AppWindow.Show(false);
            showing = host.ShowAsync(() => window.Content = editor);
            await UntilAsync(() => editor.IsLoaded && !IsCloaked(handle));
        }
        finally
        {
            owner.Close();
        }

        try
        {
            await showing.WaitAsync(TimeSpan.FromSeconds(5));
            throw new InvalidOperationException("The window swallowed a dismissal error.");
        }
        catch (InvalidOperationException error) when (error == failure)
        {
            Check(IsWindow(handle) == 0, "A failed dismissal left an orphaned window.");
        }
    }

    private async Task ModalWindowPreservesCallerContent(Grid root)
    {
        Begin();
        var owner = WindowNative.GetWindowHandle(this._window);
        var editor = new TextBox { Text = "Draft" };
        var window = new Window { Title = "Notes", Content = editor };
        var handle = WindowNative.GetWindowHandle(window);
        var presenter = OverlappedPresenter.Create();
        presenter.IsMaximizable = false;
        window.AppWindow.SetPresenter(presenter);
        var sawCloak = false;
        editor.Loaded += (_, _) => sawCloak = IsCloaked(handle);
        var showing = window.ShowModalAsync(this._window);
        var veto = true;
        var vetoed = false;
        window.AppWindow.Closing += (_, args) =>
        {
            if (veto)
            {
                args.Cancel = true;
                vetoed = true;
            }
        };
        try
        {
            await UntilAsync(() => showing.IsCompleted || (editor.IsLoaded && !IsCloaked(handle)));
            Check(!showing.IsCompleted && sawCloak && window.Content == editor && window.Title == "Notes",
                "The modal window lost the caller's content or title, or skipped first-frame cloaking.");
            Check(window.AppWindow.Presenter == presenter && !presenter.IsMaximizable, "The window presenter was replaced.");
            Check(GetWindow(handle, 4) == owner && IsWindowEnabled(owner) == 0, "The modal window did not block its owner.");
            var smoke = VisualTreeHelper.GetOpenPopupsForXamlRoot(root.XamlRoot).Single();

            var repeated = window.ShowModalAsync(this._window);
            var competing = new Dialog("Busy", "Wait").ShowAsync(root);
            Check(repeated.Exception?.InnerException is InvalidOperationException
                && competing.Exception?.InnerException is InvalidOperationException, "A second modal was allowed.");

            Check(PostMessage(handle, 0x0010, 0, 0) != 0, "Could not request a caption close.");
            await UntilAsync(() => vetoed || showing.IsCompleted);
            Check(!showing.IsCompleted && window.Visible && smoke.IsOpen && IsWindowEnabled(owner) == 0,
                "Canceling a close hid the window or released its owner.");
            editor.Text = "Updated";
            veto = false;
            window.Close();
            await showing.WaitAsync(TimeSpan.FromSeconds(5));
            Check(IsWindow(handle) == 0 && !smoke.IsOpen && IsWindowEnabled(owner) != 0 && editor.Text == "Updated",
                "The modal task completed without restoring the owner or preserving the edited text.");
        }
        finally
        {
            veto = false;
            if (IsWindow(handle) != 0)
            {
                window.Close();
            }
        }
    }

    private async Task CallerModalReturnsActivation(bool caption, bool background)
    {
        Begin();
        var owner = WindowNative.GetWindowHandle(this._window);
        var other = new Window { Content = new Grid() };
        var otherHandle = WindowNative.GetWindowHandle(other);
        var editor = new TextBox();
        var child = new Window { Content = editor };
        var handle = WindowNative.GetWindowHandle(child);
        try
        {
            other.AppWindow.Show(false);
            var showing = child.ShowModalAsync(this._window);
            await UntilAsync(() => editor.IsLoaded && !IsCloaked(handle));

            // Put a competing window immediately behind the modal.
            DialogWindowNative.Activate(otherHandle);
            Check(DialogWindowNative.IsActive(otherHandle), "The competing window did not activate.");
            if (!background)
            {
                DialogWindowNative.Activate(handle);
                Check(DialogWindowNative.IsActive(handle), "The custom modal did not reactivate.");
            }

            var wasForeground = GetForegroundWindow() == (background ? otherHandle : handle);
            if (caption)
            {
                Check(PostMessage(handle, 0x0010, 0, 0) != 0, "Could not request a caption close.");
            }
            else
            {
                child.Close();
            }

            await showing.WaitAsync(TimeSpan.FromSeconds(5));
            var expected = background ? otherHandle : owner;
            Check(this._window.AppWindow.IsVisible && IsWindowEnabled(owner) != 0, "The owner was hidden or disabled.");
            Check(DialogWindowNative.IsActive(expected), "Closing the custom modal activated the wrong window.");
            Check(!wasForeground || GetForegroundWindow() == expected, "The wrong window came to the foreground.");
        }
        finally
        {
            if (IsWindow(handle) != 0)
            {
                child.Close();
            }

            other.Close();
        }
    }

    private async Task RejectedWindowCanStillBeShown(Grid root)
    {
        Begin();
        var owner = WindowNative.GetWindowHandle(this._window);
        var content = new TextBox();
        var window = new Window { Content = content };
        var handle = WindowNative.GetWindowHandle(window);
        var first = new Dialog("Busy", "Wait");
        var active = first.ShowWindowAsync(root);
        try
        {
            await UntilAsync(() => first.IsLoaded && first.ActualHeight > 0);
            var rejected = window.ShowModalAsync(this._window);
            Check(rejected.Exception?.InnerException is InvalidOperationException && IsWindow(handle) != 0
                && !window.Visible && IsWindowEnabled(owner) == 0, "A conflicting request consumed the caller's window.");
            first.Hide();
            await active.WaitAsync(TimeSpan.FromSeconds(5));

            var next = window.ShowModalAsync(this._window);
            await UntilAsync(() => content.IsLoaded && !IsCloaked(handle));
            window.Close();
            await next.WaitAsync(TimeSpan.FromSeconds(5));
            Check(IsWindowEnabled(owner) != 0, "A retried presentation left the owner disabled.");
        }
        finally
        {
            if (!active.IsCompleted)
            {
                first.Hide();
            }

            if (IsWindow(handle) != 0)
            {
                window.Close();
            }
        }
    }

    private void UnavailableModalWindowsAreRejected()
    {
        Begin();
        var window = new Window { Content = new Grid() };
        try
        {
            var hiddenOwner = this._window.ShowModalAsync(window);
            Check(hiddenOwner.Exception?.InnerException is InvalidOperationException, "A hidden owner was accepted.");
            window.AppWindow.Show(false);
            var visible = window.ShowModalAsync(this._window);
            Check(visible.Exception?.InnerException is InvalidOperationException && window.Visible,
                "A visible window was accepted or closed.");
        }
        finally
        {
            window.Close();
        }

        var closed = window.ShowModalAsync(this._window);
        Check(closed.Exception?.InnerException is InvalidOperationException,
            $"Expected a closed window to be rejected. {closed.Exception?.InnerException}");
    }

    private static async Task ModalWindowClosesWithOwner()
    {
        Begin();
        var owner = new Window { Content = new Grid() };
        var editor = new TextBox();
        var window = new Window { Content = editor };
        var handle = WindowNative.GetWindowHandle(window);
        var ownerClosed = false;
        var veto = true;
        try
        {
            owner.AppWindow.Show(false);
            await UntilAsync(() => owner.Content.XamlRoot is not null);
            var showing = window.ShowModalAsync(owner);
            await UntilAsync(() => editor.IsLoaded && !IsCloaked(handle));
            var handled = false;
            window.Closed += (_, args) =>
            {
                if (veto)
                {
                    handled = true;
                    args.Handled = true;
                }
            };
            window.Close();
            Check(handled && !showing.IsCompleted && window.Visible && IsWindowEnabled(WindowNative.GetWindowHandle(owner)) == 0,
                "A handled close left the caller's window hidden or released the owner.");
            owner.Close();
            ownerClosed = true;
            await showing.WaitAsync(TimeSpan.FromSeconds(5));
            Check(IsWindow(handle) == 0, "A veto left an orphaned window after owner shutdown.");
        }
        finally
        {
            veto = false;
            if (IsWindow(handle) != 0)
            {
                window.Close();
            }

            if (!ownerClosed)
            {
                owner.Close();
            }
        }
    }

    private static void MissingWindowOwnerIsRejected()
    {
        Begin();
        try
        {
            OwnedWindowHost.GetWindowOwner(null);
        }
        catch (InvalidOperationException)
        {
            return;
        }

        throw new InvalidOperationException("A missing desktop owner was accepted.");
    }

    private static bool IsCloaked(nint window)
    {
        const uint cloaked = 14;
        const uint cloakedByApp = 1;
        return DwmGetWindowAttribute(window, cloaked, out var flags, sizeof(uint)) >= 0 && (flags & cloakedByApp) != 0;
    }

    [DynamicWindowsRuntimeCast(typeof(Border))]
    private async Task SmokeOverlayFollowsModalWindow(Grid root)
    {
        Begin();
        var owner = this._window.AppWindow;
        var originalSize = owner.Size;
        var originalTheme = root.RequestedTheme;
        var layout = new Dialog { Title = "Smoke" };
        var opened = NextOpen(layout);
        var result = new DialogPresenter(root).ShowWindowAsync(layout);
        await WaitForOpenAsync(opened, result);
        try
        {
            Check(layout.ShowSmokeOverlay, "The modal overlay should be enabled by default.");
            var popup = VisualTreeHelper.GetOpenPopupsForXamlRoot(root.XamlRoot).Single();
            var shade = (Border)popup.Child;
            Check(
                !shade.IsHitTestVisible
                && !popup.IsLightDismissEnabled
                && shade.Background is not null
                && layout.SmokeOverlayBrush is null, "The overlay did not use the themed brush or intercepted input.");
            await UntilAsync(CoversOwner);
            owner.Resize(new SizeInt32(originalSize.Width + 120, originalSize.Height + 80));
            await UntilAsync(() => owner.Size.Width != originalSize.Width && CoversOwner());
            root.RequestedTheme = root.ActualTheme == ElementTheme.Dark ? ElementTheme.Light : ElementTheme.Dark;
            await UntilAsync(() => layout.ActualTheme == root.ActualTheme && shade.Background is not null);
            var custom = new SolidColorBrush(Colors.Navy) { Opacity = 0.3 };
            layout.SmokeOverlayBrush = custom;
            Check(shade.Background == custom, "The overlay ignored a new brush.");
            layout.SmokeOverlayBrush = null;
            Check(shade.Background is not null && shade.Background != custom && popup.IsOpen, "Null did not restore the theme brush.");
            layout.ShowSmokeOverlay = false;
            Check(
                !popup.IsOpen && IsWindowEnabled(WindowNative.GetWindowHandle(this._window)) == 0,
                "Hiding the overlay released the modal owner or left the overlay open.");
            layout.ClearValue(Dialog.ShowSmokeOverlayProperty);
            Check(layout.ShowSmokeOverlay && VisualTreeHelper.GetOpenPopupsForXamlRoot(root.XamlRoot).Count == 1,
                "Clearing the override did not restore the default overlay.");

            bool CoversOwner()
            {
                return Math.Abs(shade.ActualWidth - root.XamlRoot.Size.Width) < 1
                       && Math.Abs(shade.ActualHeight - root.XamlRoot.Size.Height) < 1;
            }
        }
        finally
        {
            InvokeButton(layout, "CloseButton");
            await result.WaitAsync(TimeSpan.FromSeconds(10));
            root.RequestedTheme = originalTheme;
            owner.Resize(originalSize);
        }

        Check(VisualTreeHelper.GetOpenPopupsForXamlRoot(root.XamlRoot).Count == 0, "Cancel left the owner dimmed.");

        layout = new Dialog { Title = "No smoke", ShowSmokeOverlay = false };
        opened = NextOpen(layout);
        result = new DialogPresenter(root).ShowWindowAsync(layout);
        await WaitForOpenAsync(opened, result);
        Check(VisualTreeHelper.GetOpenPopupsForXamlRoot(root.XamlRoot).Count == 0, "The modal window ignored the smoke opt-out.");
        Check(IsWindowEnabled(WindowNative.GetWindowHandle(this._window)) == 0, "Opting out of smoke enabled the modal owner.");
        InvokeButton(layout, "CloseButton");
        await result.WaitAsync(TimeSpan.FromSeconds(10));
    }

    [DynamicWindowsRuntimeCast(typeof(Border))]
    [DynamicWindowsRuntimeCast(typeof(Button))]
    private async Task NativeWindowKeepsDialogBehavior(Grid root)
    {
        Begin();
        const uint closeMessage = 0x0010;
        var owner = WindowNative.GetWindowHandle(this._window);
        var field = new TextBox { Text = "Draft" };
        var dialog = new ContentDialog
        {
            Title = "Rename",
            Content = field,
            PrimaryButtonText = "Rename",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };
        var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dialog.Opened += (_, _) => opened.TrySetResult();
        var result = dialog.ShowWindowAsync(root);
        await WaitForOpenAsync(opened.Task, result);
        var id = dialog.XamlRoot.ContentIslandEnvironment.AppWindowId;
        var handle = Win32Interop.GetWindowFromWindowId(id);
        var window = AppWindow.GetFromWindowId(id);
        await UntilAsync(() => !IsCloaked(handle) && field.IsLoaded);
        CheckWindowFrame(dialog);
        Check(dialog.XamlRoot != root.XamlRoot && IsWindowEnabled(owner) == 0, "The native dialog did not open modally.");
        var smoke = VisualTreeHelper.GetOpenPopupsForXamlRoot(root.XamlRoot).Single();
        Check(smoke.Child is Border { Background: not null, IsHitTestVisible: false } && !smoke.IsHitTestVisible,
            "The native window did not dim its owner with a non-interactive overlay.");
        Check(ReferenceEquals(dialog.Content, field) && field.XamlRoot == dialog.XamlRoot, "The dialog lost its native content.");
        var second = new ContentDialog().ShowWindowAsync(root);
        Check(second.IsFaulted && second.Exception?.InnerException is InvalidOperationException, "A second modal was accepted.");

        var veto = new TaskCompletionSource<ContentDialogClosingDeferral>(TaskCreationOptions.RunContinuationsAsynchronously);
        dialog.Closing += VetoClose;
        Check(PostMessage(handle, closeMessage, 0, 0) != 0, "Could not close the native dialog window.");
        var deferral = await veto.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Check(!result.IsCompleted && IsWindowEnabled(owner) == 0 && window.IsVisible && !IsCloaked(handle),
            "The window ignored a native closing deferral.");
        deferral.Complete();
        await Task.Yield();
        Check(!result.IsCompleted && field.IsLoaded && window.IsVisible && !IsCloaked(handle),
            "Canceling native Closing dismissed the window.");
        var rename = (Button)FindVisual(dialog, element => element.Name == "PrimaryButton")!;
        dialog.PrimaryButtonClick += RejectOnce;
        InvokeButton(rename);
        await UntilAsync(() => field.Text == "Retry");
        Check(!result.IsCompleted && IsWindowEnabled(owner) == 0 && smoke.IsOpen, "Rejected validation released or undimmed the owner.");
        InvokeButton(rename);
        Check(await result.WaitAsync(TimeSpan.FromSeconds(5)) == ContentDialogResult.Primary, "The native result was lost.");
        Check(IsWindowEnabled(owner) != 0 && !window.IsVisible && dialog.Parent is null, "The window did not clean up.");
        Check(!smoke.IsOpen && smoke.Child is null, "The native window left its owner dimmed.");

        void VetoClose(ContentDialog sender, ContentDialogClosingEventArgs args)
        {
            sender.Closing -= VetoClose;
            args.Cancel = true;
            veto.SetResult(args.GetDeferral());
        }

        void RejectOnce(ContentDialog sender, ContentDialogButtonClickEventArgs args)
        {
            sender.PrimaryButtonClick -= RejectOnce;
            args.Cancel = true;
            field.Text = "Retry";
        }
    }

    [DynamicWindowsRuntimeCast(typeof(Border))]
    [DynamicWindowsRuntimeCast(typeof(Grid))]
    private static void CheckWindowFrame(ContentDialog dialog)
    {
        var frame = (Border)FindVisual(dialog, element => element.Name == "BackgroundElement")!;
        var body = (Grid)FindVisual(dialog, element => element.Name == "DialogSpace")!;
        Check(frame.BorderThickness == new Thickness(0) && frame.CornerRadius == new CornerRadius(0)
            && body.CornerRadius == new CornerRadius(0),
            $"Unexpected inner dialog frame: {frame.BorderThickness}, {frame.CornerRadius}, {body.CornerRadius}.");
    }

    [DynamicWindowsRuntimeCast(typeof(Grid))]
    [DynamicWindowsRuntimeCast(typeof(TitleBar))]
    [DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
    [DynamicWindowsRuntimeCast(typeof(Border))]
    private static async Task WindowedFormUsesOneSurface(Grid root)
    {
        Begin();
        var field = new TextBox { Header = "Report name", Text = "Quarterly report" };
        Watch(field);
        var dialog = new Dialog("Rename report", field, "Rename")
        {
            SelectAllOnOpen = true,
            ShowDismissButton = true,
            Resources = new ResourceDictionary { ["LocalValue"] = "Keep" }
        };
        var originalTheme = root.RequestedTheme;
        var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dialog.Opened += (_, _) => opened.TrySetResult();
        var result = dialog.ShowWindowAsync(root);
        try
        {
            await WaitForOpenAsync(opened.Task, result);
            var handle = Win32Interop.GetWindowFromWindowId(dialog.XamlRoot.ContentIslandEnvironment.AppWindowId);
            await UntilAsync(() => !IsCloaked(handle) && field.IsLoaded);
            CheckWindowFrame(dialog);
            var appWindow = AppWindow.GetFromWindowId(dialog.XamlRoot.ContentIslandEnvironment.AppWindowId);
            Check(appWindow.Title == "Rename report", "The window did not use the dialog title.");
            Check(FindVisual(dialog, element => AutomationProperties.GetAutomationId(element) == "DialogDismissButton")
                is not { Visibility: Visibility.Visible }, "The window has a second dismiss button.");
            Check((string)dialog.Resources["LocalValue"] == "Keep", "The dialog replaced local resources.");
            var surface = (Grid)FindVisual(dialog, element => element.Name == "DialogSpace")!;
            var header = (Border)FindVisual(dialog, element => element.Name == "PART_Header")!;
            Check(header.Padding.Top == 16 && header.BorderThickness.Bottom == 1, "The windowed form lost its heading divider.");
            Check(dialog.ActualWidth >= 399, $"The windowed form was too narrow at {dialog.ActualWidth} DIPs.");
            Check(VisualTreeHelper.GetOpenPopupsForXamlRoot(root.XamlRoot).Count == 1, "The windowed form did not dim its owner.");
            await WaitForInitialSelectionAsync(field, field.Text);
            if (AppWindowTitleBar.IsCustomizationSupported())
            {
                var caption = (TitleBar)FindVisual(dialog.XamlRoot.Content, element => element is TitleBar)!;
                Check(caption.Title == "Rename report", "The custom caption did not use the dialog title.");
                foreach (var theme in new[] { ElementTheme.Light, ElementTheme.Dark })
                {
                    root.RequestedTheme = theme;
                    await UntilAsync(() => surface.ActualTheme == theme && caption.ActualTheme == theme);
                    Check(((SolidColorBrush)caption.Background).Color == ((SolidColorBrush)surface.Background).Color,
                        "The caption and form used different surface colors.");
                }
            }
        }
        finally
        {
            dialog.Hide();
            await result.WaitAsync(TimeSpan.FromSeconds(10));
            root.RequestedTheme = originalTheme;
        }
    }

    private static async Task NativeWindowVisibilityFollowsContent(Grid root, DialogWindowMode mode, bool skipTransitions = false)
    {
        Begin();
        var field = new TextBox { Text = "Draft" };
        var dialog = new Dialog("Rename", field, "Save");
        var hiddenAtLoad = false;
        var rendered = false;
        var revealedAfterRender = false;
        (bool Loaded, Visibility Visibility, double Opacity, bool Cloaked)? atHide = null;
        nint handle = 0;
        field.Loaded += (_, _) =>
        {
            handle = Win32Interop.GetWindowFromWindowId(field.XamlRoot.ContentIslandEnvironment.AppWindowId);
            hiddenAtLoad = IsCloaked(handle);
        };
        CompositionTarget.Rendered += OnRendered;
        var presenter = new DialogPresenter(root, (window, cloak) =>
        {
            if (!cloak)
            {
                revealedAfterRender = rendered && field.IsLoaded && field.ActualHeight > 0;
            }

            return DialogWindowNative.SetCloaked(window, cloak);
        });
        var result = presenter.ShowWindowAsync(dialog, mode);
        try
        {
            await UntilAsync(() => handle != 0 && !IsCloaked(handle));
            Check(hiddenAtLoad && revealedAfterRender, $"Native dialog reveal: cloaked at load {hiddenAtLoad}, rendered {revealedAfterRender}.");
            var window = AppWindow.GetFromWindowId(Win32Interop.GetWindowIdFromWindow(handle));
            var surface = FindVisual(dialog, element => element.Name == "LayoutRoot")!;
            if (skipTransitions)
            {
                var template = FindVisual(dialog, element => element.Name == "Container")!;
                VisualStateManager.GetVisualStateGroups(template).Single(group => group.Name == "DialogShowingStates").Transitions.Clear();
            }

            window.Changed += OnVisibilityChanged;
            try
            {
                dialog.Hide();
                Check(await result.WaitAsync(TimeSpan.FromSeconds(5)) == ContentDialogResult.None, "Dismissal did not finish.");
                Check(atHide is { Loaded: true, Visibility: Visibility.Visible, Opacity: 1, Cloaked: false },
                    $"{mode} dialog at hide (loaded, visibility, opacity, cloaked): {atHide?.ToString() ?? "no visibility event"}.");
            }
            finally
            {
                window.Changed -= OnVisibilityChanged;
            }

            void OnVisibilityChanged(AppWindow sender, AppWindowChangedEventArgs args)
            {
                if (args.DidVisibilityChange && !sender.IsVisible)
                {
                    atHide ??= (field.IsLoaded, surface.Visibility, surface.Opacity, IsCloaked(handle));
                }
            }
        }
        finally
        {
            CompositionTarget.Rendered -= OnRendered;
            if (!result.IsCompleted)
            {
                dialog.Hide();
                await result.WaitAsync(TimeSpan.FromSeconds(5));
            }
        }

        void OnRendered(object? sender, RenderedEventArgs args)
        {
            if (field.IsLoaded && field.ActualHeight > 0)
            {
                rendered = true;
                CompositionTarget.Rendered -= OnRendered;
            }
        }
    }

    private async Task NativeWindowCanReopenOnActivation(Grid root)
    {
        Begin();
        var first = new Dialog("First", new TextBox(), "Save");
        var second = new Dialog("Second", new TextBox(), "Save");
        var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        second.Opened += (_, _) => opened.TrySetResult();
        Task<ContentDialogResult>? next = null;
        var result = first.ShowWindowAsync(root);
        await UntilAsync(() => first.IsLoaded && first.ActualHeight > 0);
        var handle = Win32Interop.GetWindowFromWindowId(first.XamlRoot.ContentIslandEnvironment.AppWindowId);
        await UntilAsync(() => !IsCloaked(handle));
        DialogWindowNative.Activate(handle);
        this._window.Activated += OpenNext;
        try
        {
            Check(PostMessage(handle, 0x0010, 0, 0) != 0, "Could not dismiss the first dialog from its caption.");
            await result.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally
        {
            this._window.Activated -= OpenNext;
        }

        Check(next is not null, "Closing the dialog did not reactivate the owner.");
        await WaitForOpenAsync(opened.Task, next!);
        Check(Win32Interop.GetWindowFromWindowId(second.XamlRoot.ContentIslandEnvironment.AppWindowId) == handle,
            "The queued dialog did not reuse the window after teardown.");
        Check(first.Parent is null && IsWindowEnabled(WindowNative.GetWindowHandle(this._window)) == 0,
            "The first dialog disturbed the second dialog's ownership.");
        second.Hide();
        await next!.WaitAsync(TimeSpan.FromSeconds(5));

        void OpenNext(object sender, WindowActivatedEventArgs args)
        {
            if (args.WindowActivationState != WindowActivationState.Deactivated)
            {
                next ??= second.ShowWindowAsync(root);
            }
        }
    }

    private async Task NativeRevealFailureReleasesOwner(Grid root)
    {
        Begin();
        var parked = await ParkModalWindow(root);
        const int failure = unchecked((int)0x80004005);
        var dialog = new ContentDialog { Title = "Reveal failure", CloseButtonText = "Cancel" };
        var presenter = new DialogPresenter(root, (handle, cloak) =>
        {
            Check(handle == parked, "The reveal test did not use the parked window.");
            return cloak ? DialogWindowNative.SetCloaked(handle, true) : failure;
        });
        var result = presenter.ShowWindowAsync(dialog);
        try
        {
            await result.WaitAsync(TimeSpan.FromSeconds(5));
        }
        catch (InvalidOperationException error) when (error.InnerException?.HResult == failure)
        {
            Check(dialog.Parent is null && IsWindowEnabled(WindowNative.GetWindowHandle(this._window)) != 0,
                "The failed native window kept its dialog attached or left the owner disabled.");
        }

        Check(result.IsFaulted, "A failed native window reveal looked like a dismissal.");
        Check(IsWindow(parked) == 0, "A failed reveal left a cloaked window available for reuse.");
        Check(VisualTreeHelper.GetOpenPopupsForXamlRoot(root.XamlRoot).Count == 0, "The failed native window left its owner dimmed.");
        await ParkModalWindow(root);
    }

    private static void NativeWindowRejectsAttachedDialog(Grid root)
    {
        Begin();
        var attached = new Dialog { XamlRoot = root.XamlRoot }.ShowWindowAsync(root);
        Check(attached.Exception?.InnerException is InvalidOperationException errorWithRoot
            && errorWithRoot.Message.Contains("XamlRoot", StringComparison.Ordinal), "The window error did not explain XamlRoot.");

        var dialog = new ContentDialog { Title = "Attached" };
        root.Children.Add(dialog);
        try
        {
            var result = dialog.ShowWindowAsync(root);
            Check(result.IsFaulted && result.Exception?.InnerException is InvalidOperationException,
                "The window accepted an attached content dialog.");
            Check(ReferenceEquals(dialog.Parent, root) && dialog.XamlRoot == root.XamlRoot, "The dialog left its original host.");
        }
        finally
        {
            root.Children.Remove(dialog);
        }
    }

    private async Task NativeCloseVetoLeavesModalUsable(Grid root)
    {
        Begin();
        const uint closeMessage = 0x0010;
        var layout = new Dialog { Title = "Native close", PrimaryButtonText = "Save" };
        var opened = NextOpen(layout);
        var presenter = new DialogPresenter(root);
        var result = presenter.ShowWindowAsync(layout);
        await WaitForOpenAsync(opened, result);

        var windowId = layout.XamlRoot.ContentIslandEnvironment.AppWindowId;
        var appWindow = AppWindow.GetFromWindowId(windowId);
        var dialogHandle = Win32Interop.GetWindowFromWindowId(windowId);
        DialogWindowNative.Activate(dialogHandle);
        var vetoed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        layout.Closing += VetoClose;
        try
        {
            Check(PostMessage(dialogHandle, closeMessage, 0, 0) != 0, "The close message could not be posted to the modal window.");
            await vetoed.Task.WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally
        {
            layout.Closing -= VetoClose;
        }

        var ownerHandle = WindowNative.GetWindowHandle(this._window);
        Check(!result.IsCompleted && IsWindowEnabled(ownerHandle) == 0, "A veto released the modal window or re-enabled its owner.");
        Check(VisualTreeHelper.GetOpenPopupsForXamlRoot(root.XamlRoot).Count == 1, "A veto removed the smoke overlay.");
        Check(DialogWindowNative.IsActive(dialogHandle), "A vetoed close activated a different window.");
        Check(appWindow.IsVisible && !IsCloaked(dialogHandle), "A vetoed close hid the dialog.");
        InvokeButton(layout, "PrimaryButton");
        Check(
            await result.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.Primary,
            "The footer stopped working after the native close was vetoed.");

        layout = new Dialog("Close", "Dismiss this window.");
        opened = NextOpen(layout);
        result = presenter.ShowWindowAsync(layout);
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

        void VetoClose(ContentDialog sender, ContentDialogClosingEventArgs args)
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
            var layout = new Dialog { Title = "Switch windows", PrimaryButtonText = "Save" };
            var opened = NextOpen(layout);
            var result = new DialogPresenter(root).ShowWindowAsync(layout);
            await WaitForOpenAsync(opened, result);
            var handle = Win32Interop.GetWindowFromWindowId(layout.XamlRoot.ContentIslandEnvironment.AppWindowId);
            DialogWindowNative.Activate(otherHandle);
            Check(DialogWindowNative.IsActive(otherHandle), "The other window did not activate.");
            DialogWindowNative.Activate(handle);
            Check(DialogWindowNative.IsActive(handle), "The dialog did not reactivate.");
            var wasForeground = GetForegroundWindow() == handle;

            InvokeButton(layout, "CloseButton");
            Check(await result.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.None, "Cancel returned the wrong result.");
            Check(IsWindowEnabled(ownerHandle) != 0 && this._window.AppWindow.IsVisible, "Cancel left the owner hidden or disabled.");
            Check(DialogWindowNative.IsActive(ownerHandle), "Cancel activated the other window instead of the owner.");
            Check(!wasForeground || GetForegroundWindow() == ownerHandle, "Cancel sent the owner to the background.");

            layout = new Dialog("Background", "Dismiss this window.");
            opened = NextOpen(layout);
            result = new DialogPresenter(root).ShowWindowAsync(layout);
            await WaitForOpenAsync(opened, result);
            DialogWindowNative.Activate(otherHandle);
            Check(DialogWindowNative.IsActive(otherHandle), "The other window did not reactivate.");
            InvokeButton(layout, "CloseButton");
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
        var first = new Dialog { Title = "Find in registry" };
        var opened = NextOpen(first);
        var presenter = new DialogPresenter(root);
        var warning = new Dialog
        {
            Title = "Replace report preset?",
            Severity = DialogSeverity.Warning,
            PrimaryButtonText = "Replace",
            DefaultButton = ContentDialogButton.Close
        };
        var nextOpened = NextOpen(warning);
        Task<ContentDialogResult>? next = null;
        Task<ContentDialogResult>? duplicate = null;
        if (!windowed)
        {
            first.Closed += (_, _) => ShowWarning();
        }

        var result = windowed ? presenter.ShowWindowAsync(first) : presenter.ShowAsync(first);
        await WaitForOpenAsync(opened, result);
        var overlap = new DialogPresenter(root).ShowWindowAsync(new Dialog());
        Check(
            overlap.IsFaulted && overlap.Exception?.InnerException is InvalidOperationException,
            "The presenter allowed a second modal before dismissal.");

        nint handle = 0;
        if (windowed)
        {
            handle = Win32Interop.GetWindowFromWindowId(first.XamlRoot.ContentIslandEnvironment.AppWindowId);
            DialogWindowNative.Activate(handle);
            this._window.Activated += ShowOnActivation;
        }

        try
        {
            if (useCaption)
            {
                Check(PostMessage(handle, 0x0010, 0, 0) != 0, "Could not close the first window.");
            }
            else
            {
                InvokeButton(first, "CloseButton");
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
            duplicate is { IsFaulted: true } && duplicate.Exception?.InnerException is InvalidOperationException,
            "The duplicate request did not report a conflict during cleanup.");
        Check(first.Parent is null, "The first dialog was still attached when the warning opened.");
        Check(IsWindowEnabled(WindowNative.GetWindowHandle(this._window)) == 0, "Previous cleanup enabled the new dialog's owner.");
        InvokeButton(warning, "CloseButton");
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
                next = new DialogPresenter(root).ShowWindowAsync(warning);
                duplicate = presenter.ShowAsync(new Dialog());
            }
        }
    }

    [DynamicWindowsRuntimeCast(typeof(Button))]
    private async Task NativeModelessWindowsKeepOwnerInteractive(Grid root)
    {
        Begin();
        var parked = await ParkModalWindow(root);
        var owner = WindowNative.GetWindowHandle(this._window);
        var presenter = new DialogPresenter(root);
        var filters = new Expander { Header = "More filters", Content = new Border { Height = 96 } };
        var first = new Dialog("Find", filters, "Find") { DialogWidth = 484, MaxDialogHeight = 736 };
        var second = new ContentDialog { Title = "Details", CloseButtonText = "Close" };
        var modal = new Dialog("Confirm", "Continue?");
        try
        {
            var firstResult = first.ShowWindowAsync(root, DialogWindowMode.Modeless);
            Check(ReferenceEquals(firstResult, presenter.ShowWindowAsync(first, DialogWindowMode.Modeless)),
                "A repeat call during setup started another presentation.");
            var handle = await WaitForWindowAsync(first, firstResult);
            Check(IsWindowEnabled(owner) != 0 && VisualTreeHelper.GetOpenPopupsForXamlRoot(root.XamlRoot).Count == 0,
                "The modeless dialog blocked or dimmed the owner.");
            var modalAttempt = first.ShowWindowAsync(root);
            Check(modalAttempt.IsFaulted && modalAttempt.Exception?.InnerException is InvalidOperationException,
                "A modeless dialog was accepted as a modal window.");

            var window = AppWindow.GetFromWindowId(first.XamlRoot.ContentIslandEnvironment.AppWindowId);
            var collapsed = window.Size;
            filters.IsExpanded = true;
            await UntilAsync(() => window.Size.Height > collapsed.Height && window.Size.Width == collapsed.Width);
            DialogWindowNative.Activate(owner);
            await UntilAsync(() => DialogWindowNative.IsActive(owner));
            var repeated = first.ShowWindowAsync(root, DialogWindowMode.Modeless);
            Check(ReferenceEquals(repeated, firstResult), "Reactivating a Dialog returned a different task.");
            await UntilAsync(() => DialogWindowNative.IsActive(handle));
            Check(filters.IsExpanded && window.Size.Height > collapsed.Height, "Reactivation reset the dialog.");
            filters.IsExpanded = false;
            await UntilAsync(() => window.Size.Height == collapsed.Height);

            var veto = new TaskCompletionSource<ContentDialogClosingDeferral>(TaskCreationOptions.RunContinuationsAsynchronously);
            first.Closing += VetoClose;
            const uint closeMessage = 0x0010;
            Check(PostMessage(handle, closeMessage, 0, 0) != 0, "Could not request caption dismissal.");
            var deferral = await veto.Task.WaitAsync(TimeSpan.FromSeconds(5));
            deferral.Complete();
            await Task.Yield();
            Check(window.IsVisible && !firstResult.IsCompleted && IsWindowEnabled(owner) != 0,
                "A canceled modeless dismissal hid the dialog or blocked the owner.");

            var secondResult = presenter.ShowWindowAsync(second, DialogWindowMode.Modeless);
            var secondHandle = await WaitForWindowAsync(second, secondResult);
            DialogWindowNative.Activate(owner);
            await UntilAsync(() => DialogWindowNative.IsActive(owner));
            var otherOwner = first.ShowWindowAsync(second, DialogWindowMode.Modeless);
            Check(otherOwner.IsFaulted && otherOwner.Exception?.InnerException is InvalidOperationException
                && DialogWindowNative.IsActive(owner), "A different owner took over the modeless dialog.");
            Check(ReferenceEquals(secondResult, second.ShowWindowAsync(root, DialogWindowMode.Modeless)),
                "Reactivating a ContentDialog returned a different task.");
            await UntilAsync(() => DialogWindowNative.IsActive(secondHandle));
            Check(first.XamlRoot != second.XamlRoot && !firstResult.IsCompleted && IsWindowEnabled(owner) != 0,
                "The modeless dialogs did not have independent windows.");

            var modalResult = modal.ShowWindowAsync(root);
            Check(await WaitForWindowAsync(modal, modalResult) == parked, "A modeless dialog took over the parked modal window.");
            Check(IsWindowEnabled(owner) == 0 && IsWindowEnabled(handle) != 0 && IsWindowEnabled(secondHandle) != 0,
                "The modal window also disabled an independent modeless window.");
            second.Hide();
            Check(await secondResult.WaitAsync(TimeSpan.FromSeconds(5)) == ContentDialogResult.None,
                "The second modeless dialog lost its dismissal result.");
            Check(IsWindowEnabled(owner) == 0 && !modalResult.IsCompleted
                && VisualTreeHelper.GetOpenPopupsForXamlRoot(root.XamlRoot).Count == 1,
                "Closing a modeless dialog released the modal owner's input or smoke.");
            modal.Hide();
            await modalResult.WaitAsync(TimeSpan.FromSeconds(5));
            Check(IsWindowEnabled(owner) != 0 && !firstResult.IsCompleted, "The modal window disturbed the Find dialog.");

            InvokeButton((Button)FindVisual(first, element => element.Name == "PrimaryButton")!);
            Check(await firstResult.WaitAsync(TimeSpan.FromSeconds(5)) == ContentDialogResult.Primary,
                "The primary action lost its modeless result.");
            Check(IsWindow(handle) == 0 && first.Parent is null && second.Parent is null && IsWindowEnabled(owner) != 0,
                "Closing a modeless dialog left a window, parent or input block behind.");

            void VetoClose(ContentDialog sender, ContentDialogClosingEventArgs args)
            {
                sender.Closing -= VetoClose;
                args.Cancel = true;
                veto.SetResult(args.GetDeferral());
            }
        }
        finally
        {
            foreach (var dialog in new ContentDialog[] { modal, second, first })
            {
                if (dialog.IsLoaded)
                {
                    dialog.Hide();
                }
            }
        }

        static async Task<nint> WaitForWindowAsync(ContentDialog dialog, Task<ContentDialogResult> result)
        {
            await UntilAsync(() => result.IsCompleted || dialog.IsLoaded && dialog.ActualHeight > 0);
            if (result.IsCompleted)
            {
                throw new InvalidOperationException($"Window closed before opening with result {await result}.");
            }

            var handle = Win32Interop.GetWindowFromWindowId(dialog.XamlRoot.ContentIslandEnvironment.AppWindowId);
            await UntilAsync(() => !IsCloaked(handle));
            return handle;
        }
    }

    private static void DefaultLabelFollowsAppLanguage()
    {
        Begin();
        var dialog = new Dialog();
        Check(dialog.CloseButtonText == "Cancel", "The embedded string catalog did not supply the default label.");
        try
        {
            ApplicationLanguages.PrimaryLanguageOverride = "fr-FR";
            ToolkitLocalization.InvalidateStringResources();
            Check(dialog.CloseButtonText == "Annuler", "The dialog did not use the French Cancel label.");
        }
        finally
        {
            ApplicationLanguages.PrimaryLanguageOverride = "en-US";
            ToolkitLocalization.InvalidateStringResources();
        }

        Check(dialog.CloseButtonText == "Cancel", "The dialog did not restore the English Cancel label.");
    }

    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [DynamicWindowsRuntimeCast(typeof(Button))]
    [DynamicWindowsRuntimeCast(typeof(TextBlock))]
    [DynamicWindowsRuntimeCast(typeof(Run))]
    private void LocalizedDefaultsRefreshWithoutReplacingOverrides(Grid root, TestStrings loader)
    {
        Begin();
        var dialog = new Dialog();
        var layout = new Dialog { ShowDismissButton = true, Title = "Edit", Subject = "sample", Severity = DialogSeverity.Warning };
        root.Children.Add(layout);
        layout.ApplyTemplate();
        var layoutVisual = (FrameworkElement)VisualTreeHelper.GetChild(layout, 0);
        var dismiss = (Button)layoutVisual.FindName("PART_DismissButton");
        var headerHelp = (Button)layoutVisual.FindName("PART_HeaderHelpButton");
        Check(headerHelp.Visibility == Visibility.Collapsed, "The layout showed Help without a command.");
        layout.HelpButtonCommand = new XamlUICommand();
        var heading = (TextBlock)layoutVisual.FindName("PART_Heading");
        Check(
            dialog.CloseButtonText == "First Cancel" && layout.CloseButtonText == "First Cancel",
            "The initial Cancel labels did not resolve.");

        dialog.CloseButtonText = "First Cancel";
        layout.CloseButtonText = string.Empty;
        loader.Language = "Second";
        ToolkitLocalization.InvalidateStringResources();
        Check(dialog.CloseButtonText == "First Cancel" && layout.CloseButtonText == string.Empty, "An explicit close override was lost.");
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
        Check(dialog.CloseButtonText == "Second Cancel", "Clearing a local caption did not restore the default.");
        layout.ClearValue(ContentDialog.CloseButtonTextProperty);
        // Clearing an empty label does not change the native effective value.
        ToolkitLocalization.InvalidateStringResources();
        Check(layout.CloseButtonText == "Second Cancel", "The cleared empty caption ignored the localized default.");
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
            Content = "Try reopening the file from Reports.",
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
            Title = "Edit", Content = "Ready", Padding = new Thickness(11), BorderThickness = new Thickness(7),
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

            dialog.Content = new TextBox();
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
            visual = (FrameworkElement)VisualTreeHelper.GetChild(dialog, 0);
            var footer = (Grid)visual.FindName("CommandSpace");
            var actions = (Grid)visual.FindName("PART_Actions");
            Check(
                footer.Padding == dialog.FooterPadding && actions.HorizontalAlignment == HorizontalAlignment.Right,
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
    private void XamlContentAndStylesApply(Grid root)
    {
        Begin();
        var dialog = (Dialog)((DataTemplate)this.Resources["ContentDialogMarkup"]).LoadContent();
        Check(dialog.Content is TextBlock { Text: "Body from markup" }, "Nested XAML should populate Content.");
        Check(dialog.SelectAllOnOpen && dialog.ShowDismissButton, "Dialog ignored its XAML options.");
        dialog.Style = (Style)this.Resources["TestContentDialogStyle"];
        root.Children.Add(dialog);
        dialog.ApplyTemplate();
        Check(dialog.Resources.TryGetValue("ContentDialogPadding", out var padding)
            && padding is Thickness inset && inset == new Thickness(24, 12, 24, 12), "Local XAML resources removed the dialog padding.");
        Check(
            dialog.MaxDialogWidth == 350 && dialog.CloseButtonText == "Keep native style caption",
            "The Dialog style was overridden by a local default.");
        dialog.Style = (Style)this.Resources["TestNoCloseButtonStyle"];
        Check(dialog.CloseButtonText == string.Empty, "A style could not hide the native close button.");
        root.Children.Remove(dialog);
    }

    [DynamicWindowsRuntimeCast(typeof(ScrollViewer))]
    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    private static async Task ShortMessagesKeepHeadingAndIconTogether(Grid root)
    {
        Begin();
        var presenter = new DialogPresenter(root);
        foreach (var windowed in new[] { false, true })
        {
            var layout = new Dialog
            {
                Title = "Sync paused", ShowDismissButton = true,
                Content = "Reconnect to resume.",
                HelpButtonCommand = new XamlUICommand(),
                HeaderIconSource = new SymbolIconSource { Symbol = Symbol.Sync },
                CloseButtonText = "OK",
            };
            var opened = NextOpen(layout);
            var result = windowed ? presenter.ShowWindowAsync(layout) : presenter.ShowAsync(layout);
            await WaitForOpenAsync(opened, result);
            try
            {
                var viewport = (FrameworkElement)VisualTreeHelper.GetChild(layout, 0);
                var icon = (FrameworkElement)viewport.FindName("PART_SeverityIconHost");
                var heading = (FrameworkElement)viewport.FindName("PART_Heading");
                var message = (FrameworkElement)viewport.FindName("PART_Message");
                var footer = (FrameworkElement)viewport.FindName("CommandSpace");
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
                InvokeButton(layout, "CloseButton");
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
        Check(!cancelOnly.SelectAllOnOpen && new Dialog() is { SelectAllOnOpen: false, ShowDismissButton: false, DefaultButton: ContentDialogButton.None }, "Text selection must be opt-in.");
        try
        {
            _ = cancelOnly.ShowWindowAsync(root, (DialogWindowMode)42);
            throw new InvalidOperationException("The native dialog accepted an unknown window mode.");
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
        // Adding a Loaded listener during opening can disrupt the first selection.
        Watch(field);
        var dialog = new Dialog("Edit", field, "Save") { InitialFocusElement = field, SelectAllOnOpen = true };
        var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dialog.Opened += (_, _) => opened.TrySetResult();

        var presentation = new DialogPresenter(root).ShowAsync(dialog);
        await WaitForOpenAsync(opened.Task, presentation);
        try
        {
            await WaitForInitialSelectionAsync(field, "Example");
            dialog.ShowError("Enter a different value.");
            var error = (TextBlock)FindVisual(dialog, element => AutomationProperties.GetAutomationId(element) == "DialogError")!;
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

    private static async Task InitialFocusWaitsForField(Grid root)
    {
        Begin();
        var body = new Grid();
        var field = new TextBox { Text = "Delayed" };
        Watch(field);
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

    private static async Task OwnerShutdownDismissesContentDialog(DialogWindowMode? mode)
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
        nint parked = 0;
        try
        {
            owner.AppWindow.Show(false);
            await UntilAsync(() => root.IsLoaded);
            if (mode == DialogWindowMode.Modal)
            {
                parked = await ParkModalWindow(root);
            }

            result = mode.HasValue ? dialog.ShowWindowAsync(root, mode.Value) : dialog.ShowAsync(root);
            await WaitForOpenAsync(opened.Task, result);
            Check(parked == 0 || Win32Interop.GetWindowFromWindowId(dialog.XamlRoot.ContentIslandEnvironment.AppWindowId) == parked,
                "The shutdown test did not reuse the parked window.");
        }
        finally
        {
            owner.Close();
        }

        Check(await result.WaitAsync(TimeSpan.FromSeconds(10)) == ContentDialogResult.None, "The content dialog outlived its owner.");
        Check(parked == 0 || IsWindow(parked) == 0, "The active modal window outlived its owner.");
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Check(
            dialog.GetBindingExpression(FrameworkElement.FlowDirectionProperty) is null, "The content dialog retained its owner binding.");
    }

    private static void DialogPositionUsesVirtualScreenCoordinates()
    {
        Begin();
        var workArea = new RectInt32(12, 40, 1800, 1000);
        var right = DialogPresenter.GetWindowBounds(
            new RectInt32(2280, 200, 880, 640), new RectInt32(1920, 0, 1920, 1080), workArea, 1.5, new Size(400, 300));
        Check(right.Equals(new RectInt32(2420, 295, 600, 450)), "The dialog was not centered on the positive-origin display.");

        var framed = DialogPresenter.GetWindowBounds(
            new RectInt32(2280, 200, 880, 640), new RectInt32(1920, 0, 1920, 1080), workArea, 1.5,
            new Size(401, 301), new SizeInt32(16, 8));
        Check(framed.Equals(new RectInt32(2411, 290, 618, 460)), "The frame must be added in physical pixels.");

        var upperLeft = DialogPresenter.GetWindowBounds(
            new RectInt32(-2100, -1300, 500, 500), new RectInt32(-1920, -1080, 1920, 1080), workArea, 2, new Size(3000, 700));
        Check(upperLeft.Equals(new RectInt32(-1908, -1040, 1800, 1000)), "The dialog was not clamped to the negative-origin work area.");
    }

    private static async Task NativeShowUsesDialogSize(Grid root)
    {
        Begin();
        var dialog = new Dialog("Native", "Message") { XamlRoot = root.XamlRoot, DialogWidth = 400, DialogHeight = 300 };
        var trace = new List<string>();
        dialog.Loaded += (_, _) => trace.Add("Loaded");
        dialog.Unloaded += (_, _) => trace.Add("Unloaded");
        dialog.Opened += (_, _) => trace.Add($"Opened({dialog.IsLoaded})");
        dialog.Closing += (_, _) => trace.Add("Closing");
        dialog.Closed += (_, _) => trace.Add($"Closed({dialog.IsLoaded})");
        await CheckSizeAsync(400, 300);

        var source = new Border { Width = 900 };
        dialog.SetBinding(Dialog.DialogWidthProperty, new Binding
        {
            Source = source,
            Path = new PropertyPath(nameof(FrameworkElement.Width)),
            Mode = BindingMode.TwoWay
        });
        await CheckSizeAsync(900, 300);
        Check(source.Width == 900, "The native popup wrote its width to the source.");

        source.Width = 800;
        await UntilAsync(() => dialog.DialogWidth == 800);
        dialog.MaxDialogWidth = 480;
        dialog.MaxDialogHeight = 260;
        await CheckSizeAsync(480, 260);
        Check(dialog.MaxDialogWidth == 480 && dialog.MaxDialogHeight == 260, "The native popup changed the size limits.");

        async Task CheckSizeAsync(double width, double height)
        {
            ContentDialog native = dialog;
            var requestedWidth = dialog.DialogWidth;
            var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            dialog.Opened += OnOpened;
            var result = native.ShowAsync().AsTask();
            try
            {
                await WaitForOpenAsync(opened.Task, result);
                await UntilAsync(() => dialog.IsLoaded);
                var surface = FindVisual(dialog, element => element.Name == "BackgroundElement")!;
                await UntilAsync(() => Math.Abs(surface.ActualWidth - Math.Min(width, root.XamlRoot.Size.Width - 32)) <= 1
                    && Math.Abs(surface.ActualHeight - Math.Min(height, root.XamlRoot.Size.Height - 32)) <= 1);
            }
            finally
            {
                dialog.Opened -= OnOpened;
                dialog.Hide();
                await result.WaitAsync(TimeSpan.FromSeconds(10));
            }

            Check(!dialog.IsLoaded && dialog.Parent is null,
                $"The closed popup retained the {width} DIP dialog. {string.Join(", ", trace)}");
            trace.Clear();
            Check(dialog.DialogWidth == requestedWidth && dialog.DialogHeight == 300, "The native popup changed the requested size.");

            void OnOpened(ContentDialog sender, ContentDialogOpenedEventArgs args) => opened.TrySetResult();
        }
    }

    [DynamicWindowsRuntimeCast(typeof(ContentDialog))]
    [DynamicWindowsRuntimeCast(typeof(ResourceDictionary))]
    private async Task SurfaceSizingAcrossHosts(Grid root)
    {
        Begin();
        var owner = this._window.AppWindow;
        var originalSize = owner.Size;
        var scale = root.XamlRoot.RasterizationScale;
        var presenter = new DialogPresenter(root);
        try
        {
            ResizeOwner(790, 550);
            await UntilAsync(() => root.XamlRoot.Size.Width > 740 && root.XamlRoot.Size.Height > 420);
            foreach (var windowed in new[] { false, true })
            {
                var body = new Border { Height = 50 };
                var control = new Dialog("Review", body);
                var source = new Border { Width = 600 };
                control.SetBinding(Dialog.DialogWidthProperty, new Binding
                {
                    Source = source,
                    Path = new PropertyPath(nameof(FrameworkElement.Width)),
                    Mode = BindingMode.TwoWay
                });
                control.DialogHeight = 340;
                Check(double.IsNaN(control.Width) && double.IsNaN(control.Height), "The surface size changed the outer control.");
                await CheckSizeAsync(control, windowed, 600, 340);
                Check(source.Width == 600, "The host wrote a size back to the binding source.");
                source.Width = 484;
                await UntilAsync(() => control.DialogWidth == 484);
                Check(control.DialogHeight == 340, "The original height was lost on close.");

                if (windowed)
                {
                    body = new Border();
                    control = new Dialog("Review", body);
                }
                else
                {
                    control.ClearValue(Dialog.DialogWidthProperty);
                    control.ClearValue(Dialog.DialogHeightProperty);
                }

                body.Width = 600;
                body.Height = 500;
                control.MaxDialogWidth = 420;
                control.MaxDialogHeight = 365;
                await CheckSizeAsync(control, windowed, 420, 365);
                Check(double.IsNaN(control.DialogWidth) && double.IsNaN(control.DialogHeight), "The host replaced automatic sizing.");
                Check(control.MaxDialogWidth == 420 && control.MaxDialogHeight == 365, "The host changed the requested limits.");
            }

            var small = new ContentDialog { Content = "Short", Height = 300, CloseButtonText = "OK" };
            await CheckSizeAsync(small, true, 320, 300);
            var plain = new ContentDialog { Title = "Wide", Width = 800, Height = 350, CloseButtonText = "OK" };
            await CheckSizeAsync(plain, true, 800, 350);
            var custom = new ContentDialog { Content = new Border { Width = 800 }, Height = 350, CloseButtonText = "OK" };
            custom.Resources["ContentDialogMaxWidth"] = 900d;
            await CheckSizeAsync(custom, true, 800, 350, maxWidth: 900);

            var styles = (ResourceDictionary)this.Resources["TestDialogSizes"];
            this.Resources.Remove("TestDialogSizes");
            this.Resources.MergedDictionaries.Add(styles);
            try
            {
                foreach (var windowed in new[] { false, true })
                {
                    await CheckSizeAsync(new Dialog("Styled", "Message") { DialogHeight = 350 }, windowed, 700, 350);
                }

                await CheckSizeAsync(new Dialog("Local", "Message") { DialogWidth = 450, DialogHeight = 350 }, true, 450, 350);
            }
            finally
            {
                this.Resources.MergedDictionaries.Remove(styles);
                this.Resources["TestDialogSizes"] = styles;
            }
        }
        finally
        {
            owner.Resize(originalSize);
        }

        void ResizeOwner(int width, int height) => owner.Resize(new SizeInt32((int)(width * scale), (int)(height * scale)));

        async Task CheckSizeAsync(ContentDialog control, bool windowed, double width, double height, double? maxWidth = null)
        {
            var ready = NextOpen(control);
            var result = windowed ? control.ShowWindowAsync(root) : control.ShowAsync(root);
            try
            {
                await WaitForOpenAsync(ready, result);
                await UntilAsync(() => control.IsLoaded);
                var surface = FindVisual(control, element => element.Name == "BackgroundElement")!;
                await UntilAsync(() => surface.ActualWidth >= width - 1 && surface.ActualWidth <= (maxWidth ?? width) + 1
                    && Math.Abs(surface.ActualHeight - height) <= 1);
                if (windowed)
                {
                    await UntilAsync(() => Math.Abs(surface.ActualWidth - control.XamlRoot.Size.Width) <= 1);
                }
                else
                {
                    ResizeOwner(410, 366);
                    await UntilAsync(() => surface.ActualWidth < 400 && surface.ActualHeight < 320);
                    Check(surface.ActualWidth <= root.XamlRoot.Size.Width - 31 && surface.ActualHeight <= root.XamlRoot.Size.Height - 31,
                        "The surface did not fit the smaller owner.");
                    ResizeOwner(790, 550);
                    await UntilAsync(() => Math.Abs(surface.ActualWidth - width) <= 1 && Math.Abs(surface.ActualHeight - height) <= 1);
                }
            }
            finally
            {
                control.Hide();
                await result.WaitAsync(TimeSpan.FromSeconds(10));
            }
        }
    }

    private async Task OverlayResizesWithOwner(Grid root)
    {
        Begin();
        var originalSize = this._window.AppWindow.Size;
        var dialog = new Dialog { MaxDialogWidth = 650, Content = new Border { Width = 700, Height = 20 } };
        var scale = root.XamlRoot.RasterizationScale;
        try
        {
            this._window.AppWindow.Resize(new SizeInt32((int)(450 * scale), (int)(420 * scale)));
            await UntilAsync(() => root.XamlRoot.Size.Width < 460);
            var opened = NextOpen(dialog);
            var result = dialog.ShowAsync(root);
            await WaitForOpenAsync(opened, result);
            try
            {
                var surface = FindVisual(dialog, element => element.Name == "BackgroundElement")!;
                await UntilAsync(() => surface.ActualWidth > 0);
                var narrow = surface.ActualWidth;
                Check(narrow <= root.XamlRoot.Size.Width - 31, "The initial layout exceeded the owner width.");
                this._window.AppWindow.Resize(new SizeInt32((int)(760 * scale), (int)(420 * scale)));
                await UntilAsync(() => surface.ActualWidth >= 640);
                Check(surface.ActualWidth <= 651, "The layout exceeded the requested maximum.");
                this._window.AppWindow.Resize(new SizeInt32((int)(420 * scale), (int)(420 * scale)));
                await UntilAsync(() => surface.ActualWidth < narrow && root.XamlRoot.Size.Width < 430);
                Check(surface.ActualWidth <= root.XamlRoot.Size.Width - 31, "The layout did not shrink with its owner.");
            }
            finally
            {
                dialog.Hide();
                await result.WaitAsync(TimeSpan.FromSeconds(10));
            }
        }
        finally
        {
            this._window.AppWindow.Resize(originalSize);
        }
    }

    [DynamicWindowsRuntimeCast(typeof(ScrollViewer))]
    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [DynamicWindowsRuntimeCast(typeof(Border))]
    private static async Task WindowHeightFollowsWorkArea()
    {
        Begin();
        var filters = new Expander { Header = "More filters", Content = new Border { Height = 220 } };
        var layout = new Dialog { Title = "Find", Content = filters, PrimaryButtonText = "Find" };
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
            layout.IsWindowed = true;
            var ready = NextOpen(layout);
            var result = layout.ShowAsync(ContentDialogPlacement.InPlace).AsTask();
            await WaitForOpenAsync(ready, result);
            using var surface = new DialogWindowSizing();
            var template = (FrameworkElement)VisualTreeHelper.GetChild(layout, 0);
            surface.StretchSurface((Border)template.FindName("BackgroundElement"));
            var scale = body.XamlRoot.RasterizationScale;
            var display = DisplayArea.GetFromWindowId(appWindow.Id, DisplayAreaFallback.Nearest);
            var work = display.WorkArea;
            work.Y += display.OuterBounds.Y;
            // Simulate two work areas at the same DPI, using real window move notifications.
            work.Height = (int)(600 * scale);
            using var sizing = new DialogWindowHeight(appWindow, appWindow, row, body, 0, 600, 0, _ => work);
            await UntilAsync(() => appWindow.Size.Height < 320 * scale);
            var viewport = (FrameworkElement)VisualTreeHelper.GetChild(layout, 0);
            var scroll = (ScrollViewer)viewport.FindName("ContentScrollViewer");
            var footer = (FrameworkElement)viewport.FindName("CommandSpace");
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
            layout.Hide();
            await result.WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally
        {
            window.Close();
        }
    }

    [DynamicWindowsRuntimeCast(typeof(ScrollViewer))]
    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [DynamicWindowsRuntimeCast(typeof(OverlappedPresenter))]
    private static async Task WindowHeightFollowsContent(Grid root)
    {
        Begin();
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
            var extra = new Border { Height = 96 };
            var filters = new Expander { Header = "More filters", Content = extra };
            var layout = new Dialog { Title = "Find", Content = filters, PrimaryButtonText = "Find" };
            layout.DialogWidth = 440;
            layout.MaxDialogHeight = 480;
            filters.IsExpanded = false;
            heightAtReveal = 0;
            var opened = NextOpen(layout);
            var result = presenter.ShowWindowAsync(layout, mode);
            await WaitForOpenAsync(opened, result);
            try
            {
                var window = AppWindow.GetFromWindowId(layout.XamlRoot.ContentIslandEnvironment.AppWindowId);
                var scale = layout.XamlRoot.RasterizationScale;
                Check(window.Presenter is OverlappedPresenter { IsResizable: true }, "The dialog window cannot be resized.");
                var viewport = (FrameworkElement)VisualTreeHelper.GetChild(layout, 0);
                var body = (ScrollViewer)viewport.FindName("ContentScrollViewer");
                var work = DisplayArea.GetFromWindowId(window.Id, DisplayAreaFallback.Nearest).WorkArea;
                var chrome = window.Size.Height - window.ClientSize.Height + (AppWindowTitleBar.IsCustomizationSupported() ? 32 * scale : 0);
                var limit = Math.Min((int)Math.Ceiling(480 * scale + chrome), work.Height);
                await UntilAsync(() => heightAtReveal > 0 && filters.ActualHeight > 0 && window.Size.Height < limit);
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
                InvokeButton(layout, "CloseButton");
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
                await UntilAsync(() => FindVisual(dialog, element => element.Name == "CommandSpace") is { IsLoaded: true });
                var commandSpace = (Grid)FindVisual(dialog, element => element.Name == "CommandSpace")!;
                dialog.Content = new TextBox();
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

        }
        finally
        {
            this.Resources.MergedDictionaries.Remove(styles);
        }
    }

    private static async Task CancelOnlyDialogAcceptsEscape(Grid root)
    {
        Begin();
        foreach (var windowed in new[] { true, false })
        {
            var dialog = new Dialog("Title", "Message");
            var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            dialog.Opened += (_, _) => opened.TrySetResult();
            var result = windowed ? dialog.ShowWindowAsync(root) : dialog.ShowAsync(root);
            try
            {
                await WaitForOpenAsync(opened.Task, result);
                var handle = Win32Interop.GetWindowFromWindowId(dialog.XamlRoot.ContentIslandEnvironment.AppWindowId);
                await UntilAsync(() => dialog.IsLoaded && !IsCloaked(handle));
                var close = FindVisual(dialog, element => element.Name == "CloseButton")!;
                await UntilAsync(() => close.FocusState != FocusState.Unfocused);
                if (windowed)
                {
                    var canceled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    dialog.Closing += CancelFirstClose;
                    await PressEscapeAsync(dialog, canceled.Task);
                    dialog.Closing -= CancelFirstClose;
                    Check(!result.IsCompleted, "Escape bypassed a close veto.");
                    var host = dialog.XamlRoot.Content;
                    host.IsTabStop = true;
                    Check(host.Focus(FocusState.Programmatic), "Could not move focus outside the dialog.");

                    void CancelFirstClose(ContentDialog sender, ContentDialogClosingEventArgs args)
                    {
                        args.Cancel = true;
                        canceled.TrySetResult();
                    }
                }

                await PressEscapeAsync(dialog, result);
                Check(await result == ContentDialogResult.None, "Escape did not dismiss Cancel.");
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
    }

    private static async Task WaitForInitialSelectionAsync(TextBox field, string expected)
    {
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

    private static Task NextOpen(ContentDialog dialog)
    {
        Watch(dialog);
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dialog.Opened += OnOpened;
        return ready.Task;

        async void OnOpened(ContentDialog sender, ContentDialogOpenedEventArgs args)
        {
            dialog.Opened -= OnOpened;
            try
            {
                await UntilAsync(() => dialog.IsLoaded && dialog.XamlRoot is not null);
                var handle = Win32Interop.GetWindowFromWindowId(dialog.XamlRoot.ContentIslandEnvironment.AppWindowId);
                await UntilAsync(() => !IsCloaked(handle));
                ready.TrySetResult();
            }
            catch (Exception error)
            {
                ready.TrySetException(error);
            }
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

            await opened;
            Record("opened");
        }
        catch (Exception error)
        {
            Fail(error.Message);
            throw;
        }
    }

    private static void InvokeButton(ContentDialog layout, string name)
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
    private static Button GetButton(ContentDialog layout, string name)
    {
        var visual = (FrameworkElement)VisualTreeHelper.GetChild(layout, 0);
        return (Button)visual.FindName(name);
    }

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmGetWindowAttribute(nint window, uint attribute, out uint value, uint size);

    [LibraryImport("user32.dll")]
    private static partial int IsWindow(nint window);

    [LibraryImport("user32.dll")]
    private static partial nint GetWindow(nint window, uint command);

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
