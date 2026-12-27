// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinRT;
using WinRT.Interop;
using static JPSoftworks.DesktopToolkit.Controls.Testing.ControlTestTrace;

namespace JPSoftworks.DesktopToolkit.Controls.Dialogs.ControlTests;

public partial class App
{
    [DynamicWindowsRuntimeCast(typeof(Grid))]
    [DynamicWindowsRuntimeCast(typeof(Button))]
    [DynamicWindowsRuntimeCast(typeof(OverlappedPresenter))]
    private static async Task ReusedModalWindowClearsDialogState(Grid root)
    {
        Begin();
        var source = new Grid { RequestedTheme = ElementTheme.Dark, FlowDirection = FlowDirection.RightToLeft };
        root.Children.Add(source);
        var first = new Dialog("First", new TextBox(), "Save")
        {
            WindowTitle = "Private title",
            WindowIconSource = new SymbolIconSource { Symbol = Symbol.Document },
            HelpButtonCommand = new TestHelpCommand(),
            HelpButtonCommandParameter = new object(),
            MaxDialogWidth = 390,
            MaxDialogHeight = 310
        };
        var (window, result) = await OpenDialogWindow(source, first);
        var host = (Grid)first.XamlRoot.Content;
        var caption = first.WindowCaption;
        var help = caption?.RightHeader as Button;
        var presenter = (OverlappedPresenter)window.Presenter;
        try
        {
            Check(host.ActualTheme == ElementTheme.Dark && host.FlowDirection == FlowDirection.RightToLeft
                && window.Title == first.WindowTitle && presenter.PreferredMaximumWidth.HasValue
                && presenter.PreferredMaximumHeight.HasValue, "The first window did not apply its owner's and dialog's settings.");
            if (AppWindowTitleBar.IsCustomizationSupported())
            {
                Check(caption is { IsLoaded: true } && caption.IconSource == first.WindowIconSource
                    && help?.Command == first.HelpButtonCommand, "The first dialog lost its custom title bar.");
            }

            InvokeButton(first, "PrimaryButton");
            Check(await result.WaitAsync(TimeSpan.FromSeconds(5)) == ContentDialogResult.Primary, "The first result was lost.");
        }
        finally
        {
            if (!result.IsCompleted)
            {
                first.Hide();
                await result.WaitAsync(TimeSpan.FromSeconds(5));
            }

            root.Children.Remove(source);
        }

        Check(!window.IsVisible && first.Parent is null && !first.IsWindowed && first.WindowCaption is null
            && host.Children.Count == (caption is null ? 0 : 1), "The hidden window kept its dialog.");
        Check(host.GetBindingExpression(Panel.BackgroundProperty) is null
            && host.GetBindingExpression(FrameworkElement.FlowDirectionProperty) is null
            && host.GetBindingExpression(FrameworkElement.RequestedThemeProperty) is null, "A window binding outlived its dialog.");
        Check(window.Title.Length == 0 && caption?.RightHeader is null && caption?.IconSource is null
            && string.IsNullOrEmpty(caption?.Title) && help?.Command is null && help?.CommandParameter is null,
            "The hidden window retained a caption or Help command.");
        Check(presenter.PreferredMaximumWidth is null && presenter.PreferredMaximumHeight is null,
            "The hidden window retained its resize limits.");

        var second = new ContentDialog { Title = "Second", Width = 480, CloseButtonText = "Close" };
        var (next, dismissed) = await OpenDialogWindow(root, second);
        try
        {
            Check(next.Id.Value == window.Id.Value && second.XamlRoot.Content == host, "The modal window was replaced.");
            first.WindowTitle = "Stale title";
            source.RequestedTheme = ElementTheme.Light;
            Check(next.Title == "Second" && host.ActualTheme == root.ActualTheme && host.FlowDirection == root.FlowDirection
                && second.ActualWidth >= 479, "The second dialog inherited state from the first.");
            if (caption is not null)
            {
                Check(caption.IsLoaded && caption.Title == "Second" && caption.IconSource is null && caption.RightHeader is null,
                    "The reused custom title bar still shows the first dialog.");
                var input = InputNonClientPointerSource.GetForWindowId(next.Id);
                Check(input.GetRegionRects(NonClientRegionKind.Passthrough) is not { Length: > 0 },
                    "Help left a dead spot in the title bar.");
            }
        }
        finally
        {
            second.Hide();
            Check(await dismissed.WaitAsync(TimeSpan.FromSeconds(5)) == ContentDialogResult.None, "The second result was stale.");
        }
    }

    private static async Task ModalCloseWithPendingFocus(Grid root, bool veto)
    {
        Begin();
        var owner = Win32Interop.GetWindowFromWindowId(root.XamlRoot.ContentIslandEnvironment.AppWindowId);
        var body = new Grid { MinHeight = 80 };
        var field = new TextBox { Text = "Draft" };
        var dialog = new Dialog("Edit", body, "Save") { InitialFocusElement = field, SelectAllOnOpen = true };
        var (window, result) = await OpenDialogWindow(root, dialog);
        var handle = Win32Interop.GetWindowFromWindowId(window.Id);
        var wasForeground = GetForegroundWindow() == handle;
        var focusedWhileHidden = false;
        var loaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (veto)
        {
            dialog.Closing += VetoOnce;
        }

        try
        {
            // GotFocus can arrive after a later Hide. Check visibility during the focus change.
            field.GettingFocus += (_, _) => focusedWhileHidden |= !window.IsVisible;
            // Dismiss after the dialog queues initial focus but before the dispatcher runs it.
            field.Loaded += (_, _) =>
            {
                dialog.Hide();
                loaded.TrySetResult();
            };
            body.Children.Add(field);
            await loaded.Task.WaitAsync(TimeSpan.FromSeconds(5));
            if (veto)
            {
                await WaitForInitialSelectionAsync(field, field.Text);
                Check(!result.IsCompleted && window.IsVisible && DialogWindowNative.IsActive(handle)
                    && field.FocusState != FocusState.Unfocused, "A vetoed close lost the dialog's initial focus.");
                dialog.Hide();
            }

            Check(await result.WaitAsync(TimeSpan.FromSeconds(5)) == ContentDialogResult.None, "Hide returned the wrong result.");
            Check(!window.IsVisible, "The dismissed window remained visible.");
            Check(!focusedWhileHidden, "The initial field received a focus request while hidden.");
            Check(IsWindowEnabled(owner) != 0 && DialogWindowNative.IsActive(owner), "The hidden dialog took activation from its owner.");
            Check(!wasForeground || GetForegroundWindow() == owner, "The hidden dialog took the foreground from its owner.");
        }
        finally
        {
            dialog.Closing -= VetoOnce;
            if (!result.IsCompleted)
            {
                dialog.Hide();
                await result.WaitAsync(TimeSpan.FromSeconds(5));
            }
        }

        Check(await ParkModalWindow(root) == handle, "The dismissed modal window was not reused.");

        static void VetoOnce(ContentDialog sender, ContentDialogClosingEventArgs args)
        {
            sender.Closing -= VetoOnce;
            args.Cancel = true;
        }
    }

    [DynamicWindowsRuntimeCast(typeof(OverlappedPresenter))]
    private static async Task ModifiedModalWindowsAreDiscarded(Grid root)
    {
        Begin();
        await CheckDiscarded((_, presenter) => presenter.IsResizable = false);
        await CheckDiscarded((_, presenter) => presenter.PreferredMinimumWidth = 640);
        await CheckDiscarded((window, _) => window.IsShownInSwitchers = !window.IsShownInSwitchers);

        var dialog = new Dialog("Park", "Change the window after dismissal.");
        var (parked, result) = await OpenDialogWindow(root, dialog);
        var handle = Win32Interop.GetWindowFromWindowId(parked.Id);
        var presenter = (OverlappedPresenter)parked.Presenter;
        dialog.Hide();
        await result.WaitAsync(TimeSpan.FromSeconds(5));
        Check(IsWindow(handle) != 0 && !parked.IsVisible, "An unchanged window was discarded.");
        presenter.PreferredMinimumHeight = 500;
        var next = await ParkModalWindow(root);
        Check(next != handle && IsWindow(handle) == 0, "A change while parked reached the next dialog.");
        Check(await ParkModalWindow(root) == next, "The replacement window could not be reused.");

        [DynamicWindowsRuntimeCast(typeof(OverlappedPresenter))]
        async Task CheckDiscarded(Action<AppWindow, OverlappedPresenter> modify)
        {
            var first = new Dialog("First", "Customize this window.");
            var (window, dismissed) = await OpenDialogWindow(root, first);
            var original = Win32Interop.GetWindowFromWindowId(window.Id);
            try
            {
                modify(window, (OverlappedPresenter)window.Presenter);
            }
            finally
            {
                first.Hide();
                await dismissed.WaitAsync(TimeSpan.FromSeconds(5));
            }

            Check(IsWindow(original) == 0, "A modified modal window was parked.");
        }
    }

    private static async Task ParkedWindowReleasesPresenters(Grid root)
    {
        Begin();
        var window = await ParkModalWindow(root);
        var references = new List<WeakReference>();
        for (var index = 0; index < 6; index++)
        {
            await PresentAsync(root, window, references);
        }

        // Let the UI go idle. A new frame can release detached controls and mask a lingering handler.
        await Task.Delay(750);
        for (var attempt = 0; attempt < 15 && references.Any(reference => reference.IsAlive); attempt++)
        {
            await Task.Delay(90);
            GC.Collect();
        }

        Check(references.All(reference => !reference.IsAlive), "The parked window retained an earlier presentation.");
        Check(IsWindow(window) != 0 && !AppWindow.GetFromWindowId(Win32Interop.GetWindowIdFromWindow(window)).IsVisible,
            "The modal window did not stay parked during collection.");
        Check(await ParkModalWindow(root) == window, "Collection discarded a usable modal window.");

        static async Task PresentAsync(Grid owner, nint expectedWindow, List<WeakReference> references)
        {
            var presenter = new DialogPresenter(owner);
            var dialog = new Dialog("Details", new TextBox())
            {
                HelpButtonCommand = new TestHelpCommand(),
                HelpButtonCommandParameter = new object()
            };
            references.Add(new WeakReference(presenter));
            references.Add(new WeakReference(dialog));
            references.Add(new WeakReference(dialog.Content));
            references.Add(new WeakReference(dialog.HelpButtonCommand));
            references.Add(new WeakReference(dialog.HelpButtonCommandParameter));
            var opened = NextOpen(dialog);
            var result = presenter.ShowWindowAsync(dialog);
            await WaitForOpenAsync(opened, result);
            var handle = Win32Interop.GetWindowFromWindowId(dialog.XamlRoot.ContentIslandEnvironment.AppWindowId);
            // A second Window.AppWindow lookup can yield a different event source after collection.
            GC.Collect();
            dialog.Hide();
            await result.WaitAsync(TimeSpan.FromSeconds(5));
            Check(handle == expectedWindow, "A presentation replaced the reusable modal window.");
        }
    }

    private static async Task ParkedWindowsFollowTheirOwners(Grid root)
    {
        Begin();
        var primary = await ParkModalWindow(root);
        var otherRoot = new Grid();
        var other = new Window { Content = otherRoot };
        var ownerHandle = WindowNative.GetWindowHandle(other);
        nint secondary;
        try
        {
            other.AppWindow.Show(false);
            await UntilAsync(() => otherRoot.IsLoaded);
            secondary = await ParkModalWindow(otherRoot);
            Check(primary != secondary && IsWindow(primary) != 0, "Two owners shared a modal window.");
            other.Closed += Veto;
            other.Close();
            other.Closed -= Veto;
            Check(await ParkModalWindow(otherRoot) == secondary, "A canceled owner close discarded the parked window.");
        }
        finally
        {
            other.Closed -= Veto;
            other.Close();
        }

        await UntilAsync(() => IsWindow(secondary) == 0);
        Check(!DialogWindowNative.HasOwnedWindows(ownerHandle) && await ParkModalWindow(root) == primary,
            "Closing the second owner affected the first or left an owner watch behind.");
        Check(PostMessage(primary, 0x0010, 0, 0) != 0, "Could not close the parked window.");
        await UntilAsync(() => IsWindow(primary) == 0);
        await ParkModalWindow(root);

        static void Veto(object sender, WindowEventArgs args) => args.Handled = true;
    }

    private static async Task OwnerShutdownDuringDismissal()
    {
        Begin();
        var root = new Grid();
        var owner = new Window { Content = root };
        var ownerHandle = WindowNative.GetWindowHandle(owner);
        try
        {
            owner.AppWindow.Show(false);
            var handle = await ParkModalWindow(root);
            var dialog = new Dialog("Exit", "Close the app on dismissal.");
            var (window, result) = await OpenDialogWindow(root, dialog);
            Check(Win32Interop.GetWindowFromWindowId(window.Id) == handle, "The second dialog did not reuse the window.");
            dialog.Closed += (_, _) => owner.Close();
            dialog.Hide();
            await result.WaitAsync(TimeSpan.FromSeconds(5));
            await UntilAsync(() => IsWindow(ownerHandle) == 0 && IsWindow(handle) == 0);
            Check(!DialogWindowNative.HasOwnedWindows(ownerHandle), "A closing owner kept a parked window.");
        }
        finally
        {
            if (IsWindow(ownerHandle) != 0)
            {
                owner.Close();
            }
        }
    }

    private static async Task OwnerShutdownOverridesPendingClose(bool defer)
    {
        Begin();
        var root = new Grid();
        var owner = new Window { Content = root };
        var ownerHandle = WindowNative.GetWindowHandle(owner);
        ContentDialogClosingDeferral? pending = null;
        try
        {
            owner.AppWindow.Show(false);
            var handle = await ParkModalWindow(root);
            var dialog = new Dialog("Exit", "Wait for validation.");
            var (window, result) = await OpenDialogWindow(root, dialog);
            Check(Win32Interop.GetWindowFromWindowId(window.Id) == handle, "Expected a reused modal window.");
            var closing = false;
            dialog.Closing += (_, args) =>
            {
                closing = true;
                if (defer)
                {
                    pending ??= args.GetDeferral();
                }
                else
                {
                    args.Cancel = true;
                }
            };

            if (defer)
            {
                dialog.Hide();
                await UntilAsync(() => pending is not null);
                Check(!result.IsCompleted, "The dialog ignored its close deferral.");
            }

            owner.Close();
            Check(await result.WaitAsync(TimeSpan.FromSeconds(5)) == ContentDialogResult.None && closing,
                "Owner shutdown did not dismiss the pending dialog.");
            Check(IsWindow(handle) == 0 && !DialogWindowNative.HasOwnedWindows(ownerHandle) && dialog.Parent is null,
                "The pending dialog kept its host or owner watch after shutdown.");
        }
        finally
        {
            pending?.Complete();
            if (IsWindow(ownerHandle) != 0)
            {
                owner.Close();
            }
        }
    }

    private static async Task ModalWindowWithChildClosesInsteadOfParking(Grid root)
    {
        Begin();
        var parent = new Dialog("Parent", "Open a child.");
        var (window, result) = await OpenDialogWindow(root, parent);
        var handle = Win32Interop.GetWindowFromWindowId(window.Id);
        var child = new Dialog("Child", "This belongs to the first dialog.");
        var (childWindow, childResult) = await OpenDialogWindow(parent, child, DialogWindowMode.Modeless);
        var childHandle = Win32Interop.GetWindowFromWindowId(childWindow.Id);
        parent.Hide();
        await result.WaitAsync(TimeSpan.FromSeconds(5));
        Check(await childResult.WaitAsync(TimeSpan.FromSeconds(5)) == ContentDialogResult.None
            && IsWindow(handle) == 0 && IsWindow(childHandle) == 0, "An owned dialog survived its parent presentation.");
    }

    private static async Task ModalSetupFailureDiscardsWindow(Grid root)
    {
        Begin();
        var parked = await ParkModalWindow(root);
        var failure = new InvalidOperationException("Simulated setup failure.");
        var presenter = new DialogPresenter(root, (_, _) => throw failure);
        var dialog = new Dialog("Setup", "This dialog should never open.");
        try
        {
            await presenter.ShowWindowAsync(dialog).WaitAsync(TimeSpan.FromSeconds(5));
            throw new InvalidOperationException("The setup failure looked like a dismissal.");
        }
        catch (InvalidOperationException error) when (error == failure)
        {
            var owner = Win32Interop.GetWindowFromWindowId(root.XamlRoot.ContentIslandEnvironment.AppWindowId);
            Check(IsWindow(parked) == 0 && IsWindowEnabled(owner) != 0 && dialog.Parent is null
                && !DialogWindowNative.HasOwnedWindows(owner), "A failed setup kept the window or owner watch alive.");
        }

        await ParkModalWindow(root);
    }

    private static async Task<nint> ParkModalWindow(Grid root)
    {
        var dialog = new Dialog("Test", "Dismiss this window.");
        var (window, result) = await OpenDialogWindow(root, dialog);
        var handle = Win32Interop.GetWindowFromWindowId(window.Id);
        dialog.Hide();
        await result.WaitAsync(TimeSpan.FromSeconds(5));
        Check(IsWindow(handle) != 0 && !window.IsVisible && dialog.Parent is null, "The modal window did not park empty.");
        return handle;
    }

    private static async Task<(AppWindow Window, Task<ContentDialogResult> Result)> OpenDialogWindow(
        FrameworkElement owner, ContentDialog dialog, DialogWindowMode mode = DialogWindowMode.Modal)
    {
        await UntilAsync(() => owner.IsLoaded);
        var opened = NextOpen(dialog);
        var result = dialog.ShowWindowAsync(owner, mode);
        await WaitForOpenAsync(opened, result);
        return (AppWindow.GetFromWindowId(dialog.XamlRoot.ContentIslandEnvironment.AppWindowId), result);
    }
}
