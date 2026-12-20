// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.Specialized;
using System.Runtime.InteropServices;
using System.Windows.Input;
using JPSoftworks.DesktopToolkit.Controls.Testing;
using JPSoftworks.DesktopToolkit.Localization;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using static JPSoftworks.DesktopToolkit.Controls.Testing.ControlTestHelpers;

namespace JPSoftworks.DesktopToolkit.Controls.OmniboxTests;

public partial class App : Application
{
    private Omnibox _omnibox = null!;
    private Window _window = null!;

    public App()
    {
        this.UnhandledException += static (_, args) =>
        {
            ControlTestTrace.Fail(args.Message);
            Console.Error.WriteLine(args.Exception);
        };
        this.InitializeComponent();
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(StackPanel))]
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var host = (StackPanel)((DataTemplate)this.Resources["TestContent"]).LoadContent();
        this._omnibox = (Omnibox)host.FindName("TestOmnibox");
        host.Loaded += this.RunChecks;
        this._window = new Window { Content = host };
        ControlTestTrace.Start(this._window);
        OnStep = ControlTestTrace.Record;
        OnFailure = ControlTestTrace.Fail;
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
            if (Environment.GetCommandLineArgs().Contains("--check-escape"))
            {
                await this.VerifyEscapeAsync();
                Console.WriteLine("PASS Escape cancels pending suggestions and submission with unchanged text");
                return;
            }

            if (Environment.GetCommandLineArgs().Contains("--check-clipboard"))
            {
                await this.VerifyBusyClipboardAsync();
                Console.WriteLine("PASS Copy reports a locked clipboard without ending the application");
                return;
            }

            this.VerifyLiveLocalization();
            Console.WriteLine("PASS Live localization and per-instance overrides");
            await this.VerifyThemeAsync();
            Console.WriteLine("PASS Default omnibox resources follow the requested theme");
            await this.VerifyItemBindingsAsync(host);
            Console.WriteLine("PASS Runtime binding for suggestion templates");
            this.VerifyOmniboxTemplate();
            Console.WriteLine("PASS Omnibox template and submit icon styling");
            await this.VerifyWindowedSuggestionsAsync();
            Console.WriteLine("PASS Windowed suggestion groups and opening query");
            await this.VerifySuggestionIconsAsync(windowed: false);
            await this.VerifySuggestionIconsAsync(windowed: true);
            Console.WriteLine("PASS Auto, Always and Never suggestion icon columns in inline and windowed editors");
            await this.VerifySuggestionGroupsAsync(display: false, windowed: false);
            await this.VerifySuggestionGroupsAsync(display: true, windowed: false);
            await this.VerifySuggestionGroupsAsync(display: true, windowed: true);
            Console.WriteLine("PASS Unselected groups, accessible names, live labels and UI Automation expansion in all presentations");
            await this.VerifyCommandsAsync();
            Console.WriteLine("PASS Command availability, asynchronous validation and callback errors");
            await this.VerifyCommandAvailabilityFailureAsync();
            Console.WriteLine("PASS Command availability failure disables the row and preserves editing");
            await this.VerifyEditStateAsync();
            Console.WriteLine("PASS Observable edit state and focus after delayed rejection");
            await this.VerifyRejectedPreviewAsync();
            Console.WriteLine("PASS Rejected suggestion restores the focused draft");
            await this.VerifySuggestionIdentityAsync();
            Console.WriteLine("PASS Localized actions and submission preserve provider identity");
            await this.VerifySuggestionFocusTransferAsync();
            Console.WriteLine("PASS Invoked suggestion survives focus transfer before submission");
            await this.VerifyLargeReorderAsync();
            Console.WriteLine("PASS Large reorders use one reset and preserve equal but distinct suggestions");
            await this.VerifyPopupTransferAsync();
            Console.WriteLine("PASS Editor transfers between roots and survives reparenting");
            await this.VerifyWindowedTemplateAsync();
            Console.WriteLine("PASS Windowed template retains the native clear button");
            await this.VerifyEditDuringUnloadAsync();
            Console.WriteLine("PASS Pending edit survives reparenting during unload and closes on removal");
            await this.VerifyWindowedContextAsync(panelRoot: true);
            await this.VerifyWindowedContextAsync(panelRoot: false);
            Console.WriteLine("PASS Windowed editor and suggestions follow theme, language and flow direction");
        }
        catch (Exception error)
        {
            ControlTestTrace.Fail(error.Message);
            Console.Error.WriteLine(error);
            Environment.ExitCode = 1;
        }
        finally
        {
            ToolkitLocalization.StringResourceLoader = previousLoader;
            this._window.Close();
        }
    }

    [LibraryImport("user32.dll")]
    private static partial int OpenClipboard(nint owner);

    [LibraryImport("user32.dll")]
    private static partial int CloseClipboard();

    [WinRT.DynamicWindowsRuntimeCast(typeof(Grid))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(MenuFlyout))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(MenuFlyoutItem))]
    private async Task VerifyBusyClipboardAsync()
    {
        ControlTestTrace.Begin();
        this._window.Activate();
        var display = FindPart<Grid>(this._omnibox, "PART_DisplayHost");
        var menu = (MenuFlyout)display.ContextFlyout;
        var copy = (MenuFlyoutItem)menu.Items[0];
        Exception? failure = null;
        this._omnibox.InteractionFailed += (_, error) => failure = error;
        menu.ShowAt(display);
        await WaitUntilAsync(() => copy.IsLoaded, "Copy did not appear.");
        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(copy);
        var locked = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        var holder = Task.Run(() =>
        {
            var opened = OpenClipboard(0) != 0;
            locked.SetResult(opened);
            if (opened)
            {
                try
                {
                    release.Wait(TimeSpan.FromSeconds(10));
                }
                finally
                {
                    CloseClipboard();
                }
            }
        });
        try
        {
            Check(await locked.Task, "Could not acquire the clipboard for the test.");
            ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)).Invoke();
            await WaitUntilAsync(() => failure is not null, "Copy did not report clipboard contention.");
            Check(failure!.HResult == unchecked((int)0x800401D0), $"Unexpected clipboard failure: {failure}");
            Check(this._omnibox.Text == "Projects" && !this._omnibox.IsEditing, "Failed copy changed the address.");
        }
        finally
        {
            release.Set();
            await holder;
            menu.Hide();
        }
    }

    private async Task VerifyPopupTransferAsync()
    {
        ControlTestTrace.Begin();
        var box = new Omnibox { Text = "Home", IsDisplayModeEnabled = true, IsWindowedEditorEnabled = true };
        var first = new Grid { Children = { box } };
        this._window.Content = first;
        this._window.Activate();
        await WaitUntilAsync(() => box.IsLoaded, "No address to edit.");
        BeginEdit(box);
        await WaitUntilAsync(() => FindOpen<TextBox>(box, "OmniboxInput") is not null, "No initial editor.");
        var popup = VisualTreeHelper.GetOpenPopupsForXamlRoot(box.XamlRoot)
            .Single(p => FindElement<TextBox>(p.Child, "OmniboxInput") is not null);
        CancelEdit(box);
        first.Children.Remove(box);
        var second = new Grid { Children = { box } };
        this._window.Content = second;
        second.UpdateLayout();
        BeginEdit(box);
        await WaitForLayoutAsync(second);
        ObserveEdit(box, "before wait");
        await WaitUntilAsync(
            () => box.IsLoaded && box.IsEditing && FindOpen<TextBox>(box, "OmniboxInput") is not null,
            "The moved editor did not stay open.");
        Check(popup.Child is null && popup.PlacementTarget is null, "The old popup still owns the editor.");
        CancelEdit(box);
        BeginEdit(box);
        await WaitUntilAsync(() => FindOpen<TextBox>(box, "OmniboxInput")?.Text == "Home", "The moved editor did not reopen.");
        var secondPopup = VisualTreeHelper.GetOpenPopupsForXamlRoot(box.XamlRoot)
            .Single(p => FindElement<TextBox>(p.Child, "OmniboxInput") is not null);
        CancelEdit(box);
        second.Children.Remove(box);
        first.Children.Add(box);
        this._window.Content = first;
        await WaitForLayoutAsync(first);
        await WaitUntilAsync(
            () => box.IsLoaded && secondPopup.Child is null && secondPopup.PlacementTarget is null,
            "The previous root retained the suspended editor.");
        Check(!box.IsEditing, "Moving the suspended editor reopened it.");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ControlTemplate))]
    private async Task VerifyWindowedTemplateAsync()
    {
        ControlTestTrace.Begin();
        var box = new Omnibox
        {
            Text = "Home",
            IsDisplayModeEnabled = true,
            IsWindowedEditorEnabled = true,
            Template = (ControlTemplate)this.Resources["WindowedTemplate"],
        };
        this._window.Content = new Grid { Children = { box } };
        await WaitUntilAsync(() => box.IsLoaded, "The custom template did not load.");
        BeginEdit(box);
        await WaitUntilAsync(() => FindOpen<TextBox>(box, "OmniboxInput") is not null, "No custom windowed editor.");
        var input = FindOpen<TextBox>(box, "OmniboxInput")!;
        input.ApplyTemplate();
        var clear = FindPart<Button>(input, "DeleteButton");
        Check(clear.IsHitTestVisible && clear.Width != 0 && clear.Opacity > 0, "The native clear button was hidden without a replacement.");
        CancelEdit(box);
    }

    private async Task VerifyEditDuringUnloadAsync()
    {
        ControlTestTrace.Begin();
        var sibling = new Border();
        var box = new Omnibox { Text = "Home", IsDisplayModeEnabled = true, IsWindowedEditorEnabled = true };
        var first = new Grid { Children = { sibling, box } };
        var second = new Grid();
        this._window.Content = first;
        await WaitUntilAsync(() => sibling.IsLoaded && box.IsLoaded, "The original panel did not load.");

        // Start the next edit while WinUI is delivering the old panel's unload events.
        sibling.Unloaded += (_, _) =>
        {
            second.Children.Add(box);
            ControlTestTrace.Record("unloaded, move to new panel");
            second.UpdateLayout();
            BeginEdit(box);
        };
        first.Children.Remove(sibling);
        first.Children.Remove(box);
        ControlTestTrace.Record("replace window content");
        this._window.Content = second;
        await WaitForLayoutAsync(second);
        ObserveEdit(box, "before wait");
        await WaitUntilAsync(
            () => box.IsLoaded && box.IsEditing && FindOpen<TextBox>(box, "OmniboxInput")?.Text == "Home",
            "The previous panel's unload canceled the new edit.");

        var popup = VisualTreeHelper.GetOpenPopupsForXamlRoot(box.XamlRoot)
            .Single(p => FindElement<TextBox>(p.Child, "OmniboxInput") is not null);
        second.Children.Remove(box);
        await WaitUntilAsync(
            () => !box.IsEditing && !popup.IsOpen && popup.Child is null && popup.PlacementTarget is null,
            "Removing the editor did not release its popup.");
    }

    private async Task VerifyWindowedContextAsync(bool panelRoot)
    {
        ControlTestTrace.Begin();
        var box = new Omnibox
        {
            IsDisplayModeEnabled = true,
            IsWindowedEditorEnabled = true,
            ShowSuggestionsOnOpen = true,
            SuggestionProvider = (_, _) => Task.FromResult<IReadOnlyList<OmniboxSuggestion>>(new[] { new OmniboxSuggestion("Home") }),
        };
        var parent = new Grid
        {
            RequestedTheme = ElementTheme.Dark, FlowDirection = FlowDirection.RightToLeft, Language = "ar-SA", Children = { box },
        };
        FrameworkElement root = panelRoot ? new Grid { Children = { parent } } : new Border { Child = parent };
        root.RequestedTheme = ElementTheme.Light;
        root.Language = "en-US";
        this._window.Content = root;
        await WaitUntilAsync(() => box.IsLoaded, "The themed address did not load.");
        BeginEdit(box);
        await WaitUntilAsync(() => FindOpen<ListView>(box, "SuggestionsList")?.Items.Count == 1, "No themed results.");
        var input = FindOpen<TextBox>(box, "OmniboxInput")!;
        var list = FindOpen<ListView>(box, "SuggestionsList")!;
        await CheckContextAsync();
        parent.RequestedTheme = ElementTheme.Light;
        await CheckContextAsync();
        parent.Language = "en-GB";
        parent.FlowDirection = FlowDirection.LeftToRight;
        await CheckContextAsync();
        CancelEdit(box);

        Task CheckContextAsync()
        {
            return WaitUntilAsync(
                () => input.ActualTheme == parent.ActualTheme
                      && list.ActualTheme == parent.ActualTheme
                      && input.Language == parent.Language
                      && list.Language == parent.Language
                      && input.FlowDirection == parent.FlowDirection
                      && list.FlowDirection == parent.FlowDirection,
                $"Expected {parent.ActualTheme}/{parent.Language}/{parent.FlowDirection} with panel root {panelRoot}. "
                + $"Input: {input.ActualTheme}/{input.Language}/{input.FlowDirection}. List: {list.ActualTheme}/{list.Language}/{list.FlowDirection}.");
        }
    }

    private async Task VerifySuggestionIconsAsync(bool windowed)
    {
        ControlTestTrace.Begin();
        var host = new Omnibox
        {
            Width = 340, ShowSuggestionsOnOpen = true, IsDisplayModeEnabled = windowed, IsWindowedEditorEnabled = windowed,
        };
        var plain = new OmniboxSuggestion("Recent");
        var document = new OmniboxSuggestion("Document") { IconSource = new FontIconSource { Glyph = "\uE8A5", FontSize = 14 } };
        var requests = 0;
        host.SuggestionProvider = (query, _) =>
        {
            requests++;
            return Task.FromResult<IReadOnlyList<OmniboxSuggestion>>(query.Text == "recent" ? new[] { plain } : new[] { document, plain });
        };
        Check(host.SuggestionIconColumnMode == OmniboxSuggestionIconColumnMode.Auto, "The default icon column mode changed.");
        this._window.Content = host;
        BeginEdit(host);
        await WaitUntilAsync(() => FindOpen<ListView>(host, "SuggestionsList")?.Items.Count == 2, "No mixed results.");
        var list = FindOpen<ListView>(host, "SuggestionsList")!;
        await VerifyIconColumnAsync(list, 0, visible: true);
        await VerifyIconColumnAsync(list, 1, visible: true);
        var input = FindOpen<TextBox>(host, "OmniboxInput") ?? Find<TextBox>(host, "OmniboxInput");
        input.Text = "recent";
        await WaitUntilAsync(() => list.Items.Count == 1, "No text-only results.");
        await VerifyIconColumnAsync(list, 0, visible: false);
        input.Text = "e";
        await WaitUntilAsync(() => list.Items.Count == 2, "Filtering did not restore the icon row.");
        await VerifyIconColumnAsync(list, 0, visible: true);
        await VerifyIconColumnAsync(list, 1, visible: true);

        host.SuggestionIconColumnMode = OmniboxSuggestionIconColumnMode.Always;
        input.Text = "recent";
        await WaitUntilAsync(() => list.Items.Count == 1, "Always did not preserve filtering.");
        await VerifyIconColumnAsync(list, 0, visible: true);
        host.ClearValue(Omnibox.SuggestionIconColumnModeProperty);
        await VerifyIconColumnAsync(list, 0, visible: false);

        host.SuggestionIconColumnMode = OmniboxSuggestionIconColumnMode.Never;
        input.Text = "e";
        await WaitUntilAsync(() => list.Items.Count == 2, "Never did not preserve filtering.");
        await VerifyIconColumnAsync(list, 0, visible: false);
        await VerifyIconColumnAsync(list, 1, visible: false);
        list.SelectedIndex = 0;
        var before = requests;
        host.SuggestionIconColumnMode = OmniboxSuggestionIconColumnMode.Auto;
        await VerifyIconColumnAsync(list, 0, visible: true);
        Check(
            requests == before && list.SelectedIndex == 0 && FindOpen<ListView>(host, "SuggestionsList") == list,
            "Changing the icon column refreshed the query, lost selection or closed the list.");
        CancelEdit(host);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewItem))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Grid))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(IconSourceElement))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(BitmapIconSource))]
    private static async Task VerifyIconColumnAsync(ListView list, int index, bool visible)
    {
        await WaitUntilAsync(
            () =>
            {
                list.UpdateLayout();
                if (list.ContainerFromIndex(index) is not ListViewItem { ContentTemplateRoot: Grid row } || row.ActualWidth == 0)
                {
                    return false;
                }

                var icon = row.Children.OfType<IconSourceElement>().SingleOrDefault();
                var label = row.Children.OfType<TextBlock>().FirstOrDefault();
                if (icon is null || label is null || list.Items[index] is not OmniboxSuggestion item)
                {
                    return false;
                }

                var matches = item.IconSource is null
                    ? icon.IconSource is BitmapIconSource { UriSource: null }
                    : icon.IconSource == item.IconSource;
                var offset = label.TransformToVisual(row).TransformPoint(default).X - row.Padding.Left;
                var expected = visible ? icon.Width + icon.Margin.Right : 0;
                return matches && (icon.Visibility == Visibility.Visible) == visible && Math.Abs(offset - expected) < 1;
            }, $"Row {index} did not match the shared icon column (visible={visible}).");
    }

    private async Task VerifySuggestionGroupsAsync(bool display, bool windowed)
    {
        ControlTestTrace.Begin();
        var host = new Omnibox
        {
            Width = 340, IsDisplayModeEnabled = display, IsWindowedEditorEnabled = windowed, ShowSuggestionsOnOpen = true,
        };
        AutomationProperties.SetName(host, "Search packages");
        var group = new OmniboxSuggestionGroup("Packages", 1);
        host.SuggestionProvider = (_, _) => Task.FromResult<IReadOnlyList<OmniboxSuggestion>>(
            new OmniboxSuggestion[]
            {
                new("First") { Group = group },
                new("Second") { Group = group, IconSource = new SymbolIconSource { Symbol = Symbol.Document } },
            });
        this._window.Content = host;
        BeginEdit(host);
        await WaitUntilAsync(
            () => FindOpen<Button>(host, "OmniboxShowMore") is not null, $"No group preview (display={display}, windowed={windowed}).");
        var list = FindOpen<ListView>(host, "SuggestionsList")!;
        Check(list.SelectedIndex == -1, "Showing a grouped view selected the first row.");
        await VerifyIconColumnAsync(list, 1, visible: false);
        host.SuggestionIconColumnMode = OmniboxSuggestionIconColumnMode.Always;
        await VerifyIconColumnAsync(list, 1, visible: true);
        host.Strings = new() { QueryInput = "Query", ShowMoreFormat = "Expand {0}", ShowMore = "See all" };
        await WaitUntilAsync(
            () => FindOpen<Button>(host, "OmniboxShowMore") is { } header && AutomationProperties.GetName(header) == "Expand Packages",
            "The visible group kept its old accessible name.");
        var input = FindOpen<TextBox>(host, "OmniboxInput") ?? Find<TextBox>(host, "OmniboxInput");
        Check(AutomationProperties.GetName(input) == "Search packages", "The focused input lost the app label.");
        var label = new TextBlock { Text = "Package name" };
        AutomationProperties.SetLabeledBy(host, label);
        host.ClearValue(AutomationProperties.NameProperty);
        Check(
            AutomationProperties.GetLabeledBy(input) == label && string.IsNullOrEmpty(AutomationProperties.GetName(input)),
            "The default query name masked the app's LabeledBy relationship.");
        host.ClearValue(AutomationProperties.LabeledByProperty);
        Check(
            AutomationProperties.GetLabeledBy(input) is null && AutomationProperties.GetName(input) == "Query",
            "Clearing LabeledBy did not restore the localized name.");
        host.SuggestionIconColumnMode = OmniboxSuggestionIconColumnMode.Never;
        var more = FindOpen<Button>(host, "OmniboxShowMore")!;
        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(more);
        ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)).Invoke();
        await WaitUntilAsync(
            () => FindOpen<ListView>(host, "SuggestionsList") is { Items.Count: 2 } expanded
                  && expanded.Items[1] is OmniboxSuggestion { Label: "Second" }, "Invoking Show more did not reveal the hidden item.");
        await VerifyIconColumnAsync(list, 1, visible: false);
        host.ClearValue(Omnibox.SuggestionIconColumnModeProperty);
        await VerifyIconColumnAsync(list, 0, visible: true);
        await VerifyIconColumnAsync(list, 1, visible: true);
        CancelEdit(host);
        await Task.Yield();
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewItem))]
    private async Task VerifyCommandsAsync()
    {
        ControlTestTrace.Begin();
        var command = new TestCommand();
        var host = new Omnibox { Width = 340, Text = "Original", IsDisplayModeEnabled = true, ShowSuggestionsOnOpen = true };
        host.SuggestionProvider = (_, _) => Task.FromResult<IReadOnlyList<OmniboxSuggestion>>(
            new OmniboxSuggestion[] { new("Action") { Command = command, CommandParameter = "Expected" }, });
        var validation = new TaskCompletionSource<OmniboxSubmissionResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var submitted = false;
        host.SubmissionHandler = (_, _) =>
        {
            submitted = true;
            return validation.Task;
        };
        var failures = new List<string>();
        host.InteractionFailed += (_, error) => failures.Add(error.Message);
        this._window.Content = host;
        BeginEdit(host);
        await WaitUntilAsync(
            () => FindOpen<ListView>(host, "SuggestionsList")?.ContainerFromIndex(0) is ListViewItem, "The command row was not realized.");
        var list = FindOpen<ListView>(host, "SuggestionsList")!;
        var row = (ListViewItem)list.ContainerFromIndex(0);
        Check(!row.IsEnabled, "An unavailable command appeared enabled.");
        command.SetEnabled(true);
        Check(row.IsEnabled, "The row ignored CanExecuteChanged.");
        InvokeResult(list);
        await WaitUntilAsync(() => submitted, "The enabled command was not submitted.");
        Check(!command.IsObserved, "A removed command retained the control.");
        command.SetEnabled(false);
        var checks = command.Checks;
        validation.SetResult(new(true, "Expired"));
        await WaitUntilAsync(() => command.Checks > checks, "The command was not rechecked after validation.");
        Check(
            host.IsEditing && host.Text == "Original" && command.Executions == 0,
            "A command disabled during validation was committed or executed.");

        command.SetEnabled(true);
        host.SubmissionHandler = null;
        BeginEdit(host);
        await WaitUntilAsync(
            () => FindOpen<ListView>(host, "SuggestionsList")?.ContainerFromIndex(0) is ListViewItem, "The command row did not reopen.");
        InvokeResult(FindOpen<ListView>(host, "SuggestionsList")!);
        await WaitUntilAsync(() => failures.Contains("Execute failed"), "Command failure was not reported.");
        Check(command.Executions == 1 && !command.IsObserved, "Command execution or cleanup failed.");
        Check(!host.IsEditing, "An execution error reopened a committed edit.");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewItem))]
    private async Task VerifyCommandAvailabilityFailureAsync()
    {
        ControlTestTrace.Begin();
        var command = new TestCommand { ThrowOnCheck = true };
        var host = new Omnibox { Width = 340, IsDisplayModeEnabled = true, ShowSuggestionsOnOpen = true };
        host.SuggestionProvider = (_, _) => Task.FromResult<IReadOnlyList<OmniboxSuggestion>>(
            new OmniboxSuggestion[] { new("Action") { Command = command, CommandParameter = "Expected" }, });
        var failures = new List<string>();
        host.InteractionFailed += (_, error) => failures.Add(error.Message);
        this._window.Content = host;
        BeginEdit(host);
        await WaitUntilAsync(() => failures.Contains("CanExecute failed"), "Command availability failure was not reported.");
        var list = FindOpen<ListView>(host, "SuggestionsList");
        Check(
            list?.ContainerFromIndex(0) is ListViewItem { IsEnabled: false },
            "A command that failed its availability check appeared enabled.");
        Check(host.IsEditing && command.Executions == 0, "An availability error ended the edit or ran the command.");
        Check(command.IsObserved, "The active edit lost its command subscription.");
        CancelEdit(host);
        Check(!command.IsObserved, "Cancellation kept the command subscription.");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(AutoSuggestBox))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBox))]
    private async Task VerifyRejectedPreviewAsync()
    {
        ControlTestTrace.Begin();
        var host = new Omnibox { Text = "design", IsDisplayModeEnabled = true, ShowSuggestionsOnOpen = true };
        var suggestion = new OmniboxSuggestion("Design review");
        host.SuggestionProvider = (_, _) => Task.FromResult<IReadOnlyList<OmniboxSuggestion>>(new[] { suggestion });
        OmniboxQuerySubmittedEventArgs? submission = null;
        host.SubmissionHandler = (args, _) =>
        {
            submission = args;
            return Task.FromResult(new OmniboxSubmissionResult(false));
        };
        this._window.Content = host;
        BeginEdit(host);
        await WaitUntilAsync(() => FindOpen<ListView>(host, "SuggestionsList")?.Items.Count == 1, "Missing preview result.");
        var editor = FindPart<AutoSuggestBox>(host, "PART_Editor");
        var input = FindPart<TextBox>(editor, "TextBox");
        host.Text = "Home";
        InvokeResult(FindOpen<ListView>(host, "SuggestionsList")!);
        await WaitUntilAsync(() => submission is not null, "The preview was not submitted.");
        await WaitForLayoutAsync(host);
        Check(
            submission!.Query.Text == "design" && ReferenceEquals(submission.Suggestion, suggestion),
            "Submission lost the original query or suggestion.");
        Check(
            host.IsEditing
            && input.FocusState != FocusState.Unfocused
            && host.Text == "Home"
            && host.QueryText == "design"
            && editor.Text == "design"
            && input.Text == "design",
            $"Rejection did not restore the draft. Text='{host.Text}', query='{host.QueryText}', editor='{editor.Text}', input='{input.Text}'.");
    }

    private async Task VerifyEditStateAsync()
    {
        ControlTestTrace.Begin();
        var scope = new OmniboxScope("@projects", "Projects") { PlaceholderText = "Choose a project" };
        var host = new Omnibox { Width = 340, Text = "Home", IsDisplayModeEnabled = true };
        var after = new Button { Content = "After" };
        var changes = new List<string?>();
        host.PropertyChanged += (_, args) =>
        {
            changes.Add(args.PropertyName);
            ControlTestTrace.Record("property changed", args.PropertyName);
        };
        var validation = new TaskCompletionSource<OmniboxSubmissionResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = false;
        host.SubmissionHandler = (_, _) =>
        {
            pending = true;
            return validation.Task;
        };
        host.SuggestionProvider = (_, _) => Task.FromResult<IReadOnlyList<OmniboxSuggestion>>(new OmniboxSuggestion[] { new("Project") });
        this._window.Content = new StackPanel { Children = { host, after } };
        BeginEdit(host, scope);
        await WaitUntilAsync(() => FindOpen<ListView>(host, "SuggestionsList")?.Items.Count == 1, "Missing scoped results.");
        Check(
            !host.IsTabCompletionEnabled
            && host.IsEditing
            && host.QueryText.Length == 0
            && host.ActiveScope == scope
            && changes.Contains(nameof(Omnibox.IsEditing))
            && changes.Contains(nameof(Omnibox.ActiveScope))
            && changes.Contains(nameof(Omnibox.QueryText)), "Entering a scope did not report all changes.");
        changes.Clear();
        InvokeResult(FindOpen<ListView>(host, "SuggestionsList")!);
        await WaitUntilAsync(() => pending, "Validation did not start.");
        Check(after.Focus(FocusState.Keyboard), "Could not move focus outside the editor.");
        await Task.Yield();
        ControlTestTrace.Record("reject delayed submission");
        validation.SetResult(new(false));
        await WaitUntilAsync(() => !host.IsEditing, "The blurred display editor did not close after rejection.");
        Check(
            after.FocusState != FocusState.Unfocused
            && host.ActiveScope is null
            && host.QueryText == "Home"
            && changes.Contains(nameof(Omnibox.IsEditing))
            && changes.Contains(nameof(Omnibox.ActiveScope))
            && changes.Contains(nameof(Omnibox.QueryText)), "Rejection took focus or failed to restore the edit state.");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewItem))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Grid))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Button))]
    private async Task VerifySuggestionIdentityAsync()
    {
        ControlTestTrace.Begin();
        var host = new Omnibox { Width = 340, ShowSuggestionsOnOpen = true };
        var original = new OmniboxSuggestion("Recent") { HasActions = true };
        OmniboxSuggestion? action = null;
        OmniboxSuggestion? selected = null;
        host.SuggestionProvider = (_, _) => Task.FromResult<IReadOnlyList<OmniboxSuggestion>>(new[] { original });
        host.SuggestionActionProvider = item =>
        {
            action = item;
            return Array.Empty<OmniboxSuggestionAction>();
        };
        host.QuerySubmitted += (_, args) => selected = args.Suggestion;
        this._window.Content = host;
        BeginEdit(host);
        await WaitUntilAsync(
            () => FindOpen<ListView>(host, "SuggestionsList")?.ContainerFromIndex(0) is ListViewItem { ContentTemplateRoot: Grid },
            "No action row.");
        var list = FindOpen<ListView>(host, "SuggestionsList")!;
        list.SelectedIndex = 0;
        var row = (Grid)((ListViewItem)list.ContainerFromIndex(0)).ContentTemplateRoot;
        var button = (Button)row.FindName("PART_SuggestionActionsButton");
        host.Strings = new() { MoreActions = "Actions: {0}" };
        await WaitUntilAsync(
            () => AutomationProperties.GetName(button) == "Actions: Recent", "Changing language did not update the action name.");
        Check(
            ToolTipService.GetToolTip(button) as string == "Actions: Recent" && ReferenceEquals(list.SelectedItem, original),
            "A language change lost the original selection or its tooltip.");
        ((IInvokeProvider)FrameworkElementAutomationPeer.CreatePeerForElement(button).GetPattern(PatternInterface.Invoke)).Invoke();
        await WaitUntilAsync(() => action is not null, "The action provider did not run.");
        InvokeResult(list);
        await WaitUntilAsync(() => selected is not null, "The suggestion was not submitted.");
        Check(
            ReferenceEquals(action, original) && ReferenceEquals(selected, original), "The application received a copy of the suggestion.");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(AutoSuggestBox))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewItem))]
    private async Task VerifySuggestionFocusTransferAsync()
    {
        ControlTestTrace.Begin();
        var host = new Omnibox { Text = "design", ShowSuggestionsOnOpen = true };
        var after = new Button { Content = "Next" };
        var item = new OmniboxSuggestion("Design review") { Value = 102 };
        host.SuggestionProvider = (_, _) => Task.FromResult<IReadOnlyList<OmniboxSuggestion>>(
            new[] { new OmniboxSuggestion("Design brief"), item });
        var submissions = new List<OmniboxQuerySubmittedEventArgs>();
        host.QuerySubmitted += (_, args) => submissions.Add(args);
        this._window.Content = new StackPanel { Children = { host, after } };
        BeginEdit(host);
        await WaitUntilAsync(
            () => FindOpen<ListView>(host, "SuggestionsList")?.ContainerFromIndex(1) is ListViewItem,
            "The second suggestion did not appear.");
        var list = FindOpen<ListView>(host, "SuggestionsList")!;
        var editor = FindPart<AutoSuggestBox>(host, "PART_Editor");
        var moved = false;
        editor.SuggestionChosen += (_, _) =>
        {
            // Let the queued focus cleanup run while WinUI is closing the list.
            moved = after.Focus(FocusState.Programmatic);
            var queue = host.DispatcherQueue;
            Check(queue.TryEnqueue(() => queue.EnqueueEventLoopExit()), "Could not queue the nested loop exit.");
            queue.RunEventLoop(DispatcherRunOptions.QuitOnlyLocalLoop, null);
        };
        Check(list.SelectedIndex == -1, "The list started with a selection.");
        var row = FrameworkElementAutomationPeer.CreatePeerForElement(list).GetChildren()[1];
        ((IInvokeProvider)row.GetPattern(PatternInterface.Invoke)).Invoke();
        await WaitUntilAsync(() => submissions.Count > 0, "The invoked item was not submitted.");
        await WaitForLayoutAsync(host);
        Check(
            moved
            && submissions.Count == 1
            && ReferenceEquals(submissions[0].Suggestion, item)
            && submissions[0].Query.Text == "design"
            && host.Text == item.Label, "Focus transfer lost or duplicated the chosen suggestion.");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(AutoSuggestBox))]
    private async Task VerifyLargeReorderAsync()
    {
        ControlTestTrace.Begin();
        var host = new Omnibox { Width = 340, ShowSuggestionsOnOpen = true };
        var items = Enumerable.Range(0, 1000).Select(i => new OmniboxSuggestion($"Row {i / 2}")).ToArray();
        host.SuggestionProvider = (_, _) => Task.FromResult<IReadOnlyList<OmniboxSuggestion>>(items);
        this._window.Content = host;
        BeginEdit(host);
        await WaitUntilAsync(
            () => FindOpen<ListView>(host, "SuggestionsList")?.Items.Count == items.Length, "Large suggestion list did not load.");
        var list = FindOpen<ListView>(host, "SuggestionsList")!;
        var rows = (INotifyCollectionChanged)FindPart<AutoSuggestBox>(host, "PART_Editor").ItemsSource;
        var changes = new List<NotifyCollectionChangedAction>();
        rows.CollectionChanged += (_, args) => changes.Add(args.Action);
        Array.Reverse(items);
        BeginEdit(host);
        await WaitUntilAsync(
            () => list.Items.Count == items.Length && ReferenceEquals(list.Items[0], items[0]),
            "Reordered results did not reach the list.");
        Check(
            changes is [NotifyCollectionChangedAction.Reset]
            && items.Select((item, index) => ReferenceEquals(item, list.Items[index])).All(same => same),
            "A large reorder lost identity or raised per-item notifications.");
        changes.Clear();
        items[0] = items[0] with { };
        BeginEdit(host);
        await WaitUntilAsync(() => ReferenceEquals(list.Items[0], items[0]), "An equal replacement kept stale data.");
        Check(changes is [NotifyCollectionChangedAction.Replace], "A single replacement reset the list.");
        CancelEdit(host);
    }

    private async Task VerifyEscapeAsync()
    {
        ControlTestTrace.Begin();
        var host = new Omnibox { Text = "Original", Width = 340, ShowSuggestionsOnOpen = true };
        var status = new TextBlock();
        AutomationProperties.SetAutomationId(status, "CheckPhase");
        this._window.Content = new StackPanel { Children = { host, status } };
        this._window.Activate();
        var suggestions = new TaskCompletionSource<IReadOnlyList<OmniboxSuggestion>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var validation = new TaskCompletionSource<OmniboxSubmissionResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var canceled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.SuggestionProvider = (_, token) =>
        {
            token.Register(() => canceled.TrySetResult());
            status.Text = "Loading";
            return suggestions.Task;
        };
        BeginEdit(host);
        await canceled.Task.WaitAsync(TimeSpan.FromSeconds(45));
        suggestions.SetResult(new[] { new OmniboxSuggestion("Late") });
        await Task.Yield();
        Check(FindOpen<ListView>(host, "SuggestionsList") is null, "Escape let a stale request open the popup.");
        canceled = new(TaskCreationOptions.RunContinuationsAsynchronously);
        host.SubmissionHandler = (_, token) =>
        {
            token.Register(() => canceled.TrySetResult());
            status.Text = "Submitting";
            return validation.Task;
        };
        status.Text = "Ready";
        await canceled.Task.WaitAsync(TimeSpan.FromSeconds(45));
        validation.SetResult(new(true, "Late"));
        await Task.Yield();
        Check(host.Text == "Original" && host.QueryText == "Original", "Escape let a late submission commit.");
    }

    private static void ObserveEdit(Omnibox host, string action)
    {
        if (ControlTestTrace.Enabled)
        {
            ControlTestTrace.Record(action, $"editing={host.IsEditing} loaded={host.IsLoaded} focus={host.FocusState}");
        }
    }

    private static void BeginEdit(Omnibox host, OmniboxScope? scope = null)
    {
        ControlTestTrace.Watch(host);
        ControlTestTrace.Record("begin edit");
        host.BeginEdit(scope);
        ObserveEdit(host, "after begin edit");
    }

    private static void CancelEdit(Omnibox host)
    {
        ControlTestTrace.Record("cancel edit");
        host.CancelEdit();
    }

    private static void InvokeResult(ListView list)
    {
        ControlTestTrace.Watch(list);
        ControlTestTrace.Record("invoke suggestion");
        list.UpdateLayout();
        var row = FrameworkElementAutomationPeer.CreatePeerForElement(list).GetChildren().Single();
        ((IInvokeProvider)row.GetPattern(PatternInterface.Invoke)).Invoke();
    }

    private static T? FindOpen<T>(Omnibox host, string id)
        where T : UIElement
    {
        var result = host.XamlRoot is { } root
            ? VisualTreeHelper.GetOpenPopupsForXamlRoot(root).Select(popup => FindElement<T>(popup.Child, id))
                .FirstOrDefault(element => element is not null)
            : null;
        if (ControlTestTrace.Enabled)
        {
            ControlTestTrace.Record("popup lookup", $"{id} found={result is not null} editing={host.IsEditing}");
        }

        return result;
    }

    private async Task VerifyWindowedSuggestionsAsync()
    {
        ControlTestTrace.Begin();
        var accessory = new Button { Content = "Favorite" };
        AutomationProperties.SetAutomationId(accessory, "TrailingAccessory");
        var host = new Omnibox
        {
            Width = 320,
            Text = "Current location",
            IsDisplayModeEnabled = true,
            IsWindowedEditorEnabled = true,
            ShowSuggestionsOnOpen = true,
            TrailingContent = accessory,
        };
        AutomationProperties.SetAutomationId(host, "WindowedOmnibox");
        var opened = new TaskCompletionSource<OmniboxQuery>(TaskCreationOptions.RunContinuationsAsynchronously);
        var group = new OmniboxSuggestionGroup("Projects", 1);
        host.SuggestionProvider = (query, _) =>
        {
            opened.TrySetResult(query);
            return Task.FromResult<IReadOnlyList<OmniboxSuggestion>>(
                new OmniboxSuggestion[] { new("First project") { Group = group }, new("Second project") { Group = group }, });
        };

        this._window.Content = new StackPanel { Children = { host } };
        this._window.Activate();
        host.UpdateLayout();
        BeginEdit(host);
        var query = await opened.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Check(
            query.Reason == OmniboxSuggestionReason.Opened && query.Text == "Current location",
            "Opening suggestions lost the committed text or their trigger.");

        var deadline = DateTime.UtcNow.AddSeconds(5);
        ListView? list = null;
        Button? popupAccessory = null;
        while (DateTime.UtcNow < deadline)
        {
            foreach (var popup in VisualTreeHelper.GetOpenPopupsForXamlRoot(host.XamlRoot))
            {
                list = FindElement<ListView>(popup.Child, "SuggestionsList");
                if (list?.Items.Count == 2)
                {
                    popupAccessory = FindElement<Button>(popup.Child, "TrailingAccessory");
                    break;
                }
            }

            if (list?.Items.Count == 2)
            {
                break;
            }

            await Task.Delay(20);
        }

        Check(
            list?.Items.Count == 2
            && list.Items[0] is OmniboxSuggestion { Label: "Projects" }
            && list.Items[1] is OmniboxSuggestion { Label: "First project" },
            "The windowed editor did not display the configured group preview.");
        Check(ReferenceEquals(accessory, popupAccessory), "The trailing accessory was outside the windowed address row.");
        CancelEdit(host);
        Check(
            ReferenceEquals(Find<Button>(host, "TrailingAccessory"), accessory),
            "Closing the windowed editor did not restore the trailing accessory to the display row.");

        var window = this._window.AppWindow;
        var original = window.Position;
        var display = DisplayArea.GetFromWindowId(window.Id, DisplayAreaFallback.Nearest);
        var top = display.OuterBounds.Y + display.WorkArea.Y;
        var inset = (int)(128 * host.XamlRoot.RasterizationScale);
        try
        {
            window.Move(new PointInt32(original.X, top + display.WorkArea.Height - inset));
            await VerifyPlacementAsync(host, PopupPlacementMode.TopEdgeAlignedLeft);
            window.Move(new PointInt32(original.X, top));
            await VerifyPlacementAsync(host, PopupPlacementMode.BottomEdgeAlignedLeft);
            Console.WriteLine("PASS Windowed editor reopens below after opening above");
        }
        finally
        {
            CancelEdit(host);
            window.Move(original);
        }
    }

    private static async Task VerifyPlacementAsync(Omnibox host, PopupPlacementMode placement)
    {
        await Task.Yield();
        host.UpdateLayout();
        var editor = FindPart<AutoSuggestBox>(host, "PART_Editor");
        BeginEdit(host);
        var state = "No open editor";
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < deadline)
        {
            await Task.Delay(20);
            foreach (var popup in VisualTreeHelper.GetOpenPopupsForXamlRoot(host.XamlRoot))
            {
                var list = FindElement<ListView>(popup.Child, "SuggestionsList");
                state = $"{popup.DesiredPlacement}/{popup.ActualPlacement}, offset {popup.VerticalOffset}, "
                        + $"editor height {editor.MinHeight}, list height {list?.ActualHeight}, rows {list?.Items.Count}";
                ControlTestTrace.Record("placement", state);
                if (popup.ActualPlacement == placement
                    && list is { Items.Count: 2, ActualHeight: > 0 }
                    && popup.VerticalOffset == (placement == PopupPlacementMode.TopEdgeAlignedLeft ? editor.MinHeight : 0))
                {
                    CancelEdit(host);
                    return;
                }
            }
        }

        var message = $"Windowed suggestions did not settle at {placement}. {state}.";
        ControlTestTrace.Fail(message);
        throw new InvalidOperationException(message);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Grid))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBlock))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(IconSourceElement))]
    private async Task VerifyItemBindingsAsync(StackPanel host)
    {
        ControlTestTrace.Begin();
        Check(
            this._omnibox.SuggestionIconColumnMode == OmniboxSuggestionIconColumnMode.Always,
            "The XAML icon column setting was not applied.");
        var editor = Find<AutoSuggestBox>(this._omnibox, "OmniboxInput");
        var suggestion = (Grid)editor.ItemTemplate.LoadContent();
        var icon = new SymbolIconSource { Symbol = Symbol.Find };
        suggestion.DataContext = new OmniboxSuggestion("Suggested project") { Description = "Project description", IconSource = icon };
        host.Children.Add(suggestion);
        host.UpdateLayout();
        await Task.Yield();
        Check(
            suggestion.Children.OfType<TextBlock>().Select(text => text.Text)
                .SequenceEqual(new[] { "Suggested project", "Project description" }),
            "The default suggestion template could not read the generated text properties.");
        Check(
            suggestion.Children.OfType<IconSourceElement>().Single().IconSource == icon,
            "The default suggestion template could not read the generated icon property.");
        host.Children.Remove(suggestion);

        var scope = new OmniboxScope("@projects", "Projects");
        this._omnibox.Scopes = new[] { scope };
        Check(
            ReferenceEquals(this._omnibox.Scopes.Single(), scope),
            "The scope collection did not round-trip through the dependency property.");
        this._omnibox.ClearValue(Omnibox.ScopesProperty);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Border))]
    private async Task VerifyThemeAsync()
    {
        ControlTestTrace.Begin();
        var display = FindPart<Border>(this._omnibox, "PART_DisplayFrame");
        this._omnibox.RequestedTheme = ElementTheme.Light;
        this._omnibox.UpdateLayout();
        await Task.Yield();
        var light = ((SolidColorBrush)display.BorderBrush).Color;

        this._omnibox.RequestedTheme = ElementTheme.Dark;
        this._omnibox.UpdateLayout();
        await Task.Yield();
        var dark = ((SolidColorBrush)display.BorderBrush).Color;
        Check(light != dark, "The display border did not update its brush when the theme changed.");
        this._omnibox.RequestedTheme = ElementTheme.Default;
    }

    private void VerifyLiveLocalization()
    {
        ControlTestTrace.Begin();
        this._omnibox.Strings = new() { EditText = "App edit" };
        var loader = new TestLoader { Prefix = "First" };
        ToolkitLocalization.StringResourceLoader = loader;
        var editor = Find<AutoSuggestBox>(this._omnibox, "OmniboxInput");
        Check(editor.HorizontalContentAlignment == HorizontalAlignment.Stretch, "The editor did not retain the platform alignment.");
        var edit = Find<Button>(this._omnibox, "OmniboxEdit");
        Check(AutomationProperties.GetName(editor) == "First QueryInput", "The toolkit loader was not applied.");

        loader.Prefix = "Second";
        ToolkitLocalization.InvalidateStringResources();
        Check(AutomationProperties.GetName(editor) == "Second QueryInput", "The editor kept a stale label.");
        Check(AutomationProperties.GetName(edit) == "App edit", "Invalidation overwrote the instance label.");
        this._omnibox.ClearValue(Omnibox.StringsProperty);
        Check(AutomationProperties.GetName(edit) == "Second EditText", "Clearing the override did not restore the toolkit label.");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ControlTemplate))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(FontIconSource))]
    private void VerifyOmniboxTemplate()
    {
        ControlTestTrace.Begin();
        this._omnibox.IsDisplayModeEnabled = false;
        var editor = Find<AutoSuggestBox>(this._omnibox, "OmniboxInput");
        editor.ApplyTemplate();
        var textBox = FindPart<TextBox>(editor, "TextBox");
        Check(textBox.TextAlignment == TextAlignment.Start, "Query text did not align to the start of the field.");
        Check(
            editor.QueryIcon is not null && this._omnibox.QueryIconSource is FontIconSource { FontSize: 14 },
            "The default submit action does not use a compact icon.");
        this._omnibox.QueryIconSource = null;
        Check(editor.QueryIcon is null, "The app cannot hide the submit action.");
        this._omnibox.ClearValue(Omnibox.QueryIconSourceProperty);
        Check(editor.QueryIcon is not null, "Clearing the override did not restore the default icon.");

        this._omnibox.Template = (ControlTemplate)this.Resources["EditorOnlyTemplate"];
        this._omnibox.ApplyTemplate();
        var customEditor = FindPart<AutoSuggestBox>(this._omnibox, "PART_Editor");
        ToolkitLocalization.InvalidateStringResources();
        Check(
            customEditor.Text == "Projects" && AutomationProperties.GetName(customEditor) == "App editor",
            "An editor-only template lost its committed text or its explicit accessible name.");
    }

    private sealed partial class TestCommand : ICommand
    {
        private bool _enabled;

        internal bool IsObserved => this.CanExecuteChanged is not null;

        internal int Executions { get; private set; }

        internal int Checks { get; private set; }

        internal bool ThrowOnCheck { get; set; }

        public event EventHandler? CanExecuteChanged;

        public bool CanExecute(object? parameter)
        {
            this.Checks++;
            return this.ThrowOnCheck ? throw new InvalidOperationException("CanExecute failed") : this._enabled && parameter is "Expected";
        }

        public void Execute(object? parameter)
        {
            this.Executions++;
            throw new InvalidOperationException("Execute failed");
        }

        internal void SetEnabled(bool enabled)
        {
            this._enabled = enabled;
            this.CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private sealed class TestLoader : IStringResourceLoader
    {
        public string Prefix { get; set; } = string.Empty;

        public string? GetString(string resourceName, string key)
        {
            return resourceName == "JPSoftworks.DesktopToolkit.Omnibox" ? $"{this.Prefix} {key}" : null;
        }
    }
}
