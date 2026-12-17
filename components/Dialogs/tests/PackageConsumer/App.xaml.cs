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
using Windows.Foundation;
using WinRT;
using WinRT.Interop;

namespace DialogsPackageConsumer;

public partial class App : Application
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private Window _owner = null!;

    public App() => this.InitializeComponent();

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
                var presenter = new DialogPresenter(root);
                await CheckDialogAsync(presenter);
                Console.WriteLine("PASS Default Dialog and delayed selection");
                await this.CheckWindowAsync(presenter, open);
                Console.WriteLine("PASS Modal validation and owner focus");
                CheckStyle(root);
                Console.WriteLine("PASS Optional layout style");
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

    private static async Task CheckDialogAsync(DialogPresenter presenter)
    {
        var body = new Grid();
        var field = new TextBox { Text = "Quarterly report" };
        var dialog = new Dialog("Rename", body, "Save") { InitialFocusElement = field, SelectAllOnOpen = true };
        var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dialog.Opened += (_, _) => opened.TrySetResult();
        var result = presenter.ShowAsync(dialog);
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
        }
        finally
        {
            dialog.Hide();
        }

        Require(await result.WaitAsync(Timeout) == ContentDialogResult.None, "Unexpected dismissal result.");
    }

    [DynamicWindowsRuntimeCast(typeof(Button))]
    [DynamicWindowsRuntimeCast(typeof(TextBlock))]
    private async Task CheckWindowAsync(DialogPresenter presenter, Button open)
    {
        Require(open.Focus(FocusState.Programmatic), "Could not focus the owner action.");
        var owner = WindowNative.GetWindowHandle(this._owner);
        var field = new TextBox { Text = "Draft" };
        var layout = new DialogLayout
        {
            Title = "Export",
            AutoSizeWindowHeight = true,
            Content = field,
            InitialFocusElement = field,
            PrimaryButtonText = "Save"
        };
        const string error = "Choose another name.";
        var attempts = 0;
        layout.ValidatePrimaryAsync = async token =>
        {
            attempts++;
            await Task.Yield();
            token.ThrowIfCancellationRequested();
            var valid = field.Text == "Report";
            layout.ShowError(valid ? null : error);
            return valid;
        };

        var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        layout.Opened += (_, _) => opened.TrySetResult();
        var result = presenter.ShowWindowAsync(layout, new Size(460, 480));
        await WaitForOpenAsync(opened.Task, result);
        var child = Win32Interop.GetWindowFromWindowId(layout.XamlRoot.ContentIslandEnvironment.AppWindowId);
        var window = AppWindow.GetFromWindowId(layout.XamlRoot.ContentIslandEnvironment.AppWindowId);
        await UntilAsync(() => window.Size.Height < 480 * layout.XamlRoot.RasterizationScale,
            "The dialog did not fit the initial field.");
        var initialHeight = window.Size.Height;
        const uint GwOwner = 4;
        Require(GetWindow(child, GwOwner) == owner && IsWindowEnabled(owner) == 0, "Expected an owned modal window.");
        Require(layout.StretchButtons && layout.FooterPadding == new Thickness(24), "The default footer layout changed.");
        Require(FindElement(layout, "CloseButton") is Button { Content: "Cancel", Visibility: Visibility.Visible },
            "The default layout did not show the localized Cancel action.");
        var save = FindElement(layout, "PrimaryButton") as Button ?? throw new InvalidOperationException("Missing Save action.");
        Invoke(save);
        await UntilAsync(() => result.IsCompleted || (attempts == 1 && save.IsEnabled
            && FindElement(layout, "DialogError") is TextBlock { Text: error, Visibility: Visibility.Visible, ActualHeight: > 0 }),
            "The failed validation did not show an error and re-enable Save.");
        Require(!result.IsCompleted && layout.IsLoaded && field.Text == "Draft" && IsWindowEnabled(owner) == 0,
            "The rejected draft closed the window or released the owner.");
        await UntilAsync(() => window.Size.Height > initialHeight, "The dialog did not grow for the error.");

        field.Text = "Report";
        Invoke(save);
        Require(await result.WaitAsync(Timeout) == ContentDialogResult.Primary && attempts == 2,
            "The corrected name was not accepted on the second attempt.");
        await UntilAsync(() => IsWindowEnabled(owner) != 0 && GetActiveWindow() == owner
            && ReferenceEquals(FocusManager.GetFocusedElement(open.XamlRoot), open), "The owner did not regain input and focus.");
    }

    [DynamicWindowsRuntimeCast(typeof(Style))]
    private static void CheckStyle(Grid root)
    {
        var styles = new ResourceDictionary
        {
            Source = new Uri("ms-appx:///JPSoftworks.DesktopToolkit.Controls.Dialogs/Themes/DialogLayoutStyles.xaml")
        };
        root.Resources.MergedDictionaries.Add(styles);
        var dialog = new Dialog { Style = (Style)root.Resources["CompactDialogStyle"] };
        dialog.ApplyTemplate();
        Require(!dialog.StretchButtons && dialog.FooterPadding == new Thickness(24, 12, 24, 12),
            "The native compact style did not group the buttons and reduce vertical padding.");
        var layout = new DialogLayout { Style = (Style)root.Resources["CompactDialogLayoutStyle"] };
        root.Children.Add(layout);
        layout.ApplyTemplate();
        Require(!layout.StretchButtons && layout.FooterPadding == new Thickness(24, 12, 24, 12),
            "The compact layout style did not group the buttons and reduce vertical padding.");
        layout.Style = (Style)root.Resources["StretchedButtonsDialogLayoutStyle"];
        Require(layout.StretchButtons && layout.FooterPadding == new Thickness(24), "The stretched layout style did not restore the defaults.");
        root.Children.Remove(layout);
        root.Resources.MergedDictionaries.Remove(styles);
    }

    [DynamicWindowsRuntimeCast(typeof(Button))]
    private static async Task CheckLocalizationAsync(Grid root)
    {
        var original = ToolkitLocalization.StringResourceLoader;
        var layout = new DialogLayout { Title = "Edit", CloseButtonText = "Keep editing" };
        try
        {
            var strings = new Strings();
            ToolkitLocalization.StringResourceLoader = strings;
            var dialog = new Dialog();
            root.Children.Add(layout);
            await UntilAsync(() => layout.IsLoaded && FindElement(layout, "CloseButton") is Button { IsLoaded: true },
                "The localized close action did not load.");
            var close = (Button)FindElement(layout, "CloseButton")!;
            Require(dialog.CloseButtonText == "Annuler", "The custom loader was ignored.");
            strings.Cancel = "Abbrechen";
            ToolkitLocalization.InvalidateStringResources();
            Require(dialog.CloseButtonText == "Abbrechen" && Equals(close.Content, "Keep editing"),
                "The refresh missed a localized default or replaced an explicit action.");
            layout.ClearValue(DialogLayout.CloseButtonTextProperty);
            Require(Equals(close.Content, "Abbrechen"), "Clearing the override did not restore the translation.");
        }
        finally
        {
            root.Children.Remove(layout);
            ToolkitLocalization.StringResourceLoader = original;
        }
    }

    private sealed class Strings : IStringResourceLoader
    {
        public string Cancel { get; set; } = "Annuler";

        public string? GetString(string catalog, string key) =>
            catalog == "JPSoftworks.DesktopToolkit.Dialogs" && key == "Cancel" ? this.Cancel : null;
    }

    private static DependencyObject? FindElement(DependencyObject root, string id)
    {
        if (AutomationProperties.GetAutomationId(root) == id)
        {
            return root;
        }

        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            if (FindElement(VisualTreeHelper.GetChild(root, i), id) is { } element)
            {
                return element;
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

    [LibraryImport("user32.dll")]
    private static partial int IsWindowEnabled(nint window);

    [LibraryImport("user32.dll")]
    private static partial nint GetActiveWindow();

    [LibraryImport("user32.dll")]
    private static partial nint GetWindow(nint window, uint command);
}
