// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Runtime.InteropServices;
using JPSoftworks.DesktopToolkit.Controls;
using JPSoftworks.DesktopToolkit.Localization;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.Windows.Globalization;
using WinRT;
using WinRT.Interop;

namespace DialogsPackageConsumer;

public partial class App : Application
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private Window _owner = null!;

    public App()
    {
        ApplicationLanguages.PrimaryLanguageOverride = "en-US";
        this.InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var open = new Button { Content = "Open report" };
        var root = new Grid { Children = { open } };
        this._owner = new Window { Content = root };
        this._owner.AppWindow.IsShownInSwitchers = false;
        root.Loaded += RunChecks;
        this._owner.Activate();

        async void RunChecks(object sender, RoutedEventArgs args)
        {
            root.Loaded -= RunChecks;
            try
            {
                await CheckDialogAsync(root);
                Console.WriteLine("PASS Default Dialog and delayed selection");
                await this.CheckModalWindowAsync(caption: false, background: false);
                await this.CheckModalWindowAsync(caption: true, background: false);
                await this.CheckModalWindowAsync(caption: false, background: true);
                await this.CheckModalWindowAsync(caption: true, background: true);
                Console.WriteLine("PASS Custom modal window activation");
                await this.CheckWindowAsync(open);
                Console.WriteLine("PASS Modal validation and owner focus");
                await CheckXamlDialogAsync(root);
                Console.WriteLine("PASS XAML dialog in-app, modal and modeless");
                CheckStyle(root);
                Console.WriteLine("PASS Optional dialog style");
                await CheckLocalizationAsync(root);
                Console.WriteLine("PASS Localization overrides");
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error);
                Environment.ExitCode = 1;
            }
            finally
            {
                this._owner.Close();
            }
        }
    }

    private async Task CheckModalWindowAsync(bool caption, bool background)
    {
        var other = new Window { Content = new Grid() };
        var field = new TextBox { Text = "Notes" };
        var editor = new Window { Content = field };
        var owner = WindowNative.GetWindowHandle(this._owner);
        var otherHandle = WindowNative.GetWindowHandle(other);
        var child = WindowNative.GetWindowHandle(editor);
        try
        {
            other.AppWindow.Show(false);
            var showing = editor.ShowModalAsync(this._owner);
            await UntilAsync(() => showing.IsCompleted || (field.IsLoaded && !IsCloaked(child)), "The editor did not appear.");
            Require(!showing.IsCompleted && GetWindow(child, 4) == owner && IsWindowEnabled(owner) == 0,
                "The editor did not open as an owned modal window.");

            // Put a competing window immediately behind the editor or leave it active.
            SetActiveWindow(otherHandle);
            Require(GetActiveWindow() == otherHandle, "The competing window did not activate.");
            if (!background)
            {
                SetActiveWindow(child);
                Require(GetActiveWindow() == child, "The editor did not reactivate.");
            }

            var wasForeground = GetForegroundWindow() == (background ? otherHandle : child);
            if (caption)
            {
                const uint WmClose = 0x0010;
                Require(PostMessage(child, WmClose, 0, 0) != 0, "Could not request a caption close.");
            }
            else
            {
                editor.Close();
            }

            await showing.WaitAsync(Timeout);
            var expected = background ? otherHandle : owner;
            var scenario = $"{(caption ? "WM_CLOSE" : "Window.Close")} with {(background ? "another window" : "the editor")} active";
            Require(this._owner.AppWindow.IsVisible && IsWindowEnabled(owner) != 0, $"{scenario} left the owner hidden or disabled.");
            Require(GetActiveWindow() == expected, $"{scenario} activated the wrong window.");
            if (wasForeground)
            {
                Require(GetForegroundWindow() == expected, $"{scenario} brought the wrong window to the foreground.");
                Console.WriteLine($"PASS Modal foreground for {scenario}");
            }
            else
            {
                Console.WriteLine($"SKIP Modal foreground for {scenario}. The app was in the background.");
            }
        }
        finally
        {
            if (IsWindow(child) != 0)
            {
                editor.Close();
            }

            other.Close();
        }
    }

    private static bool IsCloaked(nint window)
    {
        const uint DwmwaCloaked = 14;
        const uint DwmCloakedApp = 1;
        return DwmGetWindowAttribute(window, DwmwaCloaked, out var flags, sizeof(uint)) >= 0 && (flags & DwmCloakedApp) != 0;
    }

    private static async Task CheckDialogAsync(Grid root)
    {
        var body = new Grid();
        var field = new TextBox { Text = "Quarterly report" };
        var dialog = new Dialog("Rename", body, "Save") { InitialFocusElement = field, SelectAllOnOpen = true };
        var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dialog.Opened += (_, _) => opened.TrySetResult();
        var result = dialog.ShowAsync(root);
        await WaitForOpenAsync(opened.Task, result);
        try
        {
            Require(dialog.PrimaryButtonText == "Save" && dialog.CloseButtonText == "Cancel",
                "The app action or the localized Cancel label was missing.");
            Require(!field.IsLoaded && body.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => body.Children.Add(field)),
                "Could not insert the initial field after opening.");
            await UntilAsync(() => field.IsLoaded && ReferenceEquals(FocusManager.GetFocusedElement(field.XamlRoot), field)
                && field.SelectionStart == 0 && field.SelectedText == "Quarterly report",
                "The late field did not receive focus and full selection.");
            CheckPackagedStrings(dialog);
        }
        finally
        {
            dialog.Hide();
        }

        Require(await result.WaitAsync(Timeout) == ContentDialogResult.None, "Unexpected dismissal result.");
    }

    private static void CheckPackagedStrings(Dialog dialog)
    {
        try
        {
            ApplicationLanguages.PrimaryLanguageOverride = "fr-FR";
            ToolkitLocalization.InvalidateStringResources();
            Require(dialog.CloseButtonText == "Annuler", "The package did not supply the French Cancel label.");
        }
        finally
        {
            ApplicationLanguages.PrimaryLanguageOverride = "en-US";
            ToolkitLocalization.InvalidateStringResources();
        }

        Require(dialog.CloseButtonText == "Cancel", "The dialog did not restore the English Cancel label.");
    }

    [DynamicWindowsRuntimeCast(typeof(Button))]
    [DynamicWindowsRuntimeCast(typeof(TextBlock))]
    private async Task CheckWindowAsync(Button open)
    {
        Require(open.Focus(FocusState.Programmatic), "Could not focus the owner action.");
        var owner = WindowNative.GetWindowHandle(this._owner);
        var field = new TextBox { Text = "Draft" };
        var dialog = new Dialog
        {
            Title = "Export",
            Subject = "report",
            Subtitle = "Draft",
            DefaultButton = ContentDialogButton.Primary,
            DialogWidth = 460,
            MaxDialogHeight = 480,
            Content = field,
            InitialFocusElement = field,
            PrimaryButtonText = "Save"
        };
        const string error = "Choose another name.";
        var attempts = 0;
        field.TextChanged += (_, _) => dialog.ShowError(null);
        dialog.PrimaryButtonClick += async (_, args) =>
        {
            var deferral = args.GetDeferral();
            try
            {
                attempts++;
                await Task.Yield();
                if (!args.Cancel && field.Text != "Report")
                {
                    args.Cancel = true;
                    dialog.ShowError(error);
                }
            }
            finally
            {
                deferral.Complete();
            }
        };

        var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dialog.Opened += (_, _) => opened.TrySetResult();
        var result = dialog.ShowWindowAsync(open);
        await WaitForOpenAsync(opened.Task, result);
        var child = Win32Interop.GetWindowFromWindowId(dialog.XamlRoot.ContentIslandEnvironment.AppWindowId);
        var window = AppWindow.GetFromWindowId(dialog.XamlRoot.ContentIslandEnvironment.AppWindowId);
        await UntilAsync(() => window.Size.Height < 480 * dialog.XamlRoot.RasterizationScale,
            "The dialog did not fit the initial field.");
        var initialHeight = window.Size.Height;
        const uint GwOwner = 4;
        Require(GetWindow(child, GwOwner) == owner && IsWindowEnabled(owner) == 0, "Expected an owned modal window.");
        Require(dialog.ShowSmokeOverlay && VisualTreeHelper.GetOpenPopupsForXamlRoot(open.XamlRoot).Count == 1,
            "The modal dialog did not dim its owner by default.");
        Require(dialog.StretchButtons && dialog.FooterPadding == new Thickness(24), "The default button layout or footer padding changed.");
        Require(FindElement(dialog, "CloseButton") is Button { Content: "Cancel", Visibility: Visibility.Visible },
            "The default dialog did not show the localized Cancel action.");
        var save = FindElement(dialog, "PrimaryButton") as Button ?? throw new InvalidOperationException("Missing Save action.");
        Invoke(save);
        await UntilAsync(() => result.IsCompleted || (attempts == 1 && save.IsEnabled
            && FindElement(dialog, "DialogError") is TextBlock { Text: error, Visibility: Visibility.Visible, ActualHeight: > 0 }),
            "The failed validation did not show an error and re-enable Save.");
        Require(!result.IsCompleted && dialog.IsLoaded && field.Text == "Draft" && IsWindowEnabled(owner) == 0,
            "The rejected draft closed the window or released the owner.");
        await UntilAsync(() => window.Size.Height > initialHeight, "The dialog did not grow for the error.");

        field.Text = "Report";
        await UntilAsync(() => dialog.ErrorMessage is null, "Editing the name did not clear the validation error.");
        Invoke(save);
        Require(await result.WaitAsync(Timeout) == ContentDialogResult.Primary && attempts == 2,
            "The corrected name was not accepted on the second attempt.");
        await UntilAsync(() => IsWindowEnabled(owner) != 0 && GetActiveWindow() == owner
            && ReferenceEquals(FocusManager.GetFocusedElement(open.XamlRoot), open), "The owner did not regain input and focus.");
    }

    [DynamicWindowsRuntimeCast(typeof(Border))]
    [DynamicWindowsRuntimeCast(typeof(Button))]
    private static async Task CheckXamlDialogAsync(Grid owner)
    {
        foreach (var mode in new DialogWindowMode?[] { null, DialogWindowMode.Modal, DialogWindowMode.Modeless })
        {
            var dialog = new RenameDialog("Draft");
            var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            dialog.Opened += (_, _) => opened.TrySetResult();
            var result = mode.HasValue ? dialog.ShowWindowAsync(owner, mode.Value) : dialog.ShowAsync(owner);
            await WaitForOpenAsync(opened.Task, result);
            Require(ReferenceEquals(dialog.XamlRoot, owner.XamlRoot) == !mode.HasValue, "The dialog opened in the wrong host.");
            Require(ReferenceEquals(dialog.Content, dialog.NameInput), "The derived XAML did not populate Dialog.Content.");
            await UntilAsync(() => dialog.NameInput.SelectedText == "Draft", "The XAML field was not selected on open.");
            await UntilAsync(() => FindElement(dialog, "BackgroundElement") is Border surface
                && Math.Abs(surface.ActualWidth - 432) <= 1 && Math.Abs(surface.ActualHeight - 320) <= 1,
                "The visible dialog did not use its XAML size.");
            var rename = FindElement(dialog, "PrimaryButton") as Button ?? throw new InvalidOperationException("Missing Rename.");
            Require(Equals(rename.Content, "Rename"), "The dialog did not use the action label from XAML.");
            dialog.NameInput.Text = "   ";
            await UntilAsync(() => !rename.IsEnabled, "An empty name did not disable Rename.");
            dialog.NameInput.Text = " Final ";
            await UntilAsync(() => rename.IsEnabled, "A new name did not enable Rename.");
            if (mode.HasValue)
            {
                var popups = VisualTreeHelper.GetOpenPopupsForXamlRoot(owner.XamlRoot);
                var handle = Win32Interop.GetWindowFromWindowId(owner.XamlRoot.ContentIslandEnvironment.AppWindowId);
                if (mode == DialogWindowMode.Modal)
                {
                    Require(IsWindowEnabled(handle) == 0 && popups.Single().Child is Border { Background: not null },
                        "The modal dialog did not block and dim its owner.");
                }
                else
                {
                    Require(IsWindowEnabled(handle) != 0 && popups.Count == 0, "The modeless dialog blocked or dimmed its owner.");
                    var repeated = dialog.ShowWindowAsync(owner, DialogWindowMode.Modeless);
                    Require(ReferenceEquals(result, repeated) && dialog.ReportName == "Final",
                        "Reactivating the modeless dialog replaced the presentation or lost the edit.");
                }

                Invoke(rename);
            }
            else
            {
                Invoke((Button)FindElement(dialog, "CloseButton")!);
            }

            var expected = mode.HasValue ? ContentDialogResult.Primary : ContentDialogResult.None;
            Require(await result.WaitAsync(Timeout) == expected, "The XAML dialog returned the wrong result.");
            Require(dialog.DialogWidth == 432 && dialog.RequestedWidth == 432 && dialog.DialogHeight == 320,
                "The host changed the original XAML dimensions or the compiled binding source.");
            Require(dialog.ReportName == "Final", "The caller could not read the edited name after dismissal.");
        }
    }

    [DynamicWindowsRuntimeCast(typeof(Style))]
    private static void CheckStyle(Grid root)
    {
        var styles = new ResourceDictionary
        {
            Source = new Uri("ms-appx:///JPSoftworks.DesktopToolkit.Controls.Dialogs/Themes/DialogStyles.xaml")
        };
        root.Resources.MergedDictionaries.Add(styles);
        var dialog = new Dialog { Style = (Style)root.Resources["CompactDialogStyle"] };
        dialog.ApplyTemplate();
        Require(!dialog.StretchButtons && dialog.FooterPadding == new Thickness(24, 12, 24, 12),
            "The native compact style did not group the buttons and reduce vertical padding.");
        dialog.ClearValue(FrameworkElement.StyleProperty);
        Require(dialog.StretchButtons && dialog.FooterPadding == new Thickness(24), "Clearing the style did not restore the defaults.");
        root.Resources.MergedDictionaries.Remove(styles);
    }

    [DynamicWindowsRuntimeCast(typeof(Button))]
    private static async Task CheckLocalizationAsync(Grid root)
    {
        var original = ToolkitLocalization.StringResourceLoader;
        var dialog = new Dialog { Title = "Edit", CloseButtonText = "Keep editing" };
        try
        {
            var strings = new Strings();
            ToolkitLocalization.StringResourceLoader = strings;
            var defaults = new Dialog();
            var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            dialog.Opened += (_, _) => opened.TrySetResult();
            var result = dialog.ShowAsync(root);
            await WaitForOpenAsync(opened.Task, result);
            await UntilAsync(() => dialog.IsLoaded && FindElement(dialog, "CloseButton") is Button { IsLoaded: true },
                "The localized close action did not load.");
            var close = (Button)FindElement(dialog, "CloseButton")!;
            Require(defaults.CloseButtonText == "Annuler", "The custom loader was ignored.");
            strings.Cancel = "Abbrechen";
            ToolkitLocalization.InvalidateStringResources();
            Require(defaults.CloseButtonText == "Abbrechen" && Equals(close.Content, "Keep editing"),
                "The refresh missed a localized default or replaced an explicit action.");
            dialog.ClearValue(ContentDialog.CloseButtonTextProperty);
            await UntilAsync(() => Equals(close.Content, "Abbrechen"), "Clearing the override did not restore the translation.");
            dialog.Hide();
            await result.WaitAsync(Timeout);
        }
        finally
        {
            ToolkitLocalization.StringResourceLoader = original;
        }
    }

    private sealed class Strings : IStringResourceLoader
    {
        public string Cancel { get; set; } = "Annuler";

        public string? GetString(string catalog, string key) =>
            catalog == "JPSoftworks.DesktopToolkit.Dialogs" && key == "Cancel" ? this.Cancel : null;
    }

    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    private static DependencyObject? FindElement(DependencyObject root, string id)
    {
        if (AutomationProperties.GetAutomationId(root) == id || (root is FrameworkElement element && element.Name == id))
        {
            return root;
        }

        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            if (FindElement(VisualTreeHelper.GetChild(root, i), id) is { } child)
            {
                return child;
            }
        }

        return null;
    }

    private static void Invoke(Button button) =>
        ((IInvokeProvider)FrameworkElementAutomationPeer.CreatePeerForElement(button).GetPattern(PatternInterface.Invoke)).Invoke();

    private static async Task WaitForOpenAsync(Task opened, Task<ContentDialogResult> result)
    {
        if (await Task.WhenAny(opened, result).WaitAsync(Timeout) == result)
        {
            throw new InvalidOperationException($"Dialog closed before opening with result {await result}.");
        }
    }

    private static async Task UntilAsync(Func<bool> condition, string message)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        while (!condition())
        {
            Require(!timeout.IsCancellationRequested, message);
            await Task.Delay(20);
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmGetWindowAttribute(nint window, uint attribute, out uint value, uint size);

    [LibraryImport("user32.dll")]
    private static partial int IsWindow(nint window);

    [LibraryImport("user32.dll")]
    private static partial int IsWindowEnabled(nint window);

    [LibraryImport("user32.dll")]
    private static partial nint SetActiveWindow(nint window);

    [LibraryImport("user32.dll")]
    private static partial nint GetActiveWindow();

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll", EntryPoint = "PostMessageW")]
    private static partial int PostMessage(nint window, uint message, nuint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    private static partial nint GetWindow(nint window, uint command);
}
