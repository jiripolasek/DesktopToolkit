// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Runtime.CompilerServices;
using JPSoftworks.DesktopToolkit.Controls;
using JPSoftworks.DesktopToolkit.Controls.Testing;
using JPSoftworks.DesktopToolkit.Localization;
using JPSoftworks.DesktopToolkit.Notifications;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls.NotificationsControlTests;

public sealed partial class App : Application
{
    private static readonly string[] Presets = ["Fluent2", "Compact", "AccentRail", "Minimal", "Native", "Acrylic"];
    private readonly Grid _surface = new();

    private readonly Button _history = new()
    {
        Content = "History", HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
    };

    private Window _window = null!;

    public App()
    {
        this.UnhandledException += (_, args) =>
        {
            ControlTestTrace.Fail(args.Message);
            Console.Error.WriteLine($"FAIL Unhandled exception: {args.Message} {args.Exception}");
        };
        this.InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        this._surface.Children.Add(this._history);
        this._window = new Window { Content = this._surface, Title = "Notification control tests" };
        ControlTestTrace.Start(this._window);
        this._surface.Loaded += this.RunTests;
        this._window.AppWindow.Show(false);
    }

    private async void RunTests(object sender, RoutedEventArgs args)
    {
        this._surface.Loaded -= this.RunTests;
        Func<NotificationHost, Task>[] tests =
        [
            this.RefreshesOpenHistoryAndKeepsExplicitOverrides,
            this.ReloadRefreshesLocalizedTemplateSettings,
            this.HistoryRowsBindToLiveEntries,
            this.BoundPresentationInputsAndTemplateSettings,
            ExpansionPreservesBindings,
            this.CompiledExpansionPreservesRequest,
            ExpansionOverrideEndsWithBinding,
            this.CardAutomationNamesRespectHostOverrides,
            this.NativeDismissalTracksLocalizedOverrides,
            this.AppliesCustomStylesAndPreservesTemplateAutomationName,
            this.PresetDictionariesStyleOnlyTheirScope,
            this.SelectsCardStyleAndUpdatesTemplatedAction,
            KeepsFocusWhenDefaultActionChanges,
            this.KeepsDismissFocusAcrossTemplates,
            this.DefaultActionRequiresVisiblePresenter,
            this.DefaultActionTracksPresenterVisibility,
            this.RespectsDisabledActionTemplates,
            this.AlignsCardHeadingsAndInlineActions,
            this.LongActionsAndDismissalFitTheCard,
            this.MinimalCardShowsLocalizedFailure,
            ProgressIsScopedToThePublication,
            ProgressIgnoresClosedAndReplacedEntries,
            RejectsInvalidProgressReports,
            ProgressPreservesActionSemantics,
            CancelIsOwnedByTheApplication,
            this.ProgressIsAccessibleAcrossPresets,
            this.HistoryShowsProgressAndClearsOnlyClosedEntries,
            ClearingHistoryPreservesActiveHandlesAndRunningActions,
            IndependentPublisherCanSupplyHandles,
            SnapshotSeparatesActiveAndClosedEntries,
            SnapshotTracksEvictionAndHistoryLimits,
            RepeatableActionResumesVisibleTimeAndProgress,
            RetryClearsFailureBeforeDismissalOrExpiry,
            ReplacingDuringAnActionProtectsTheNewRevision,
            this.RepeatableActionWorksOnCardAndInHistory,
            TimedNoticesAdvanceBesidePersistentAlerts,
            MixedStackFitsWithoutOverlappingCards,
            ExpandedStackPreservesReadingPosition,
            ExpandedStackAnnouncesArrivalsAndFailures,
            InitialBacklogAnnouncesChangesOnExpansion,
            this.HiddenHostDefersAnnouncements,
            RestoringCollapsedCardsDoesNotRepeatAnnouncements,
            ArrivingNoticeKeepsFocusedActionAtItsAnchor,
            StackToggleKeepsInnerActionVisible,
            ExpandingMixedStackKeepsActionFocus,
            DeferredScrollRespectsNewFocus,
            FocusedStackKeepsItsCards,
            ReplacingOrClearingSessionUpdatesOverlay,
            this.FailedActionUsesLocalizedFeedbackAndReportsException,
            HostReportsFailuresAfterReplacementOrDismissal,
            CapacityEvictsTimedEntriesBeforeProgress,
            this.TimedNotificationWaitsForAncestorViewport,
            this.MovingHostKeepsPresenting,
            this.ElementLifetimeFollowsTheRoot,
            this.DetachedHostCanBeRetemplatedAndReattached,
            this.DetachingUnloadedHostReleasesCards,
            this.DetachingBeforeUnloadingReleasesCards,
            this.TimedNotificationWaitsWhileHistoryIsOpen,
            this.TimedNotificationResumesAfterReloadAtSameBounds,
            this.DismissingLastNotificationRestoresPreviousFocus,
            this.RemovingFocusedStackItemsTransfersFocusDirectly,
        ];

        foreach (var test in tests)
        {
            ControlTestTrace.Begin(test.Method.Name);
            NotificationHost host;
            try
            {
                host = new NotificationHost();
            }
            catch (Exception error)
            {
                ControlTestTrace.Fail(error.Message);
                Console.Error.WriteLine($"FAIL NotificationHost constructor: {error}");
                Environment.ExitCode = 1;
                break;
            }

            var previousLoader = ToolkitLocalization.StringResourceLoader;
            try
            {
                ControlTestTrace.Watch(host);
                ControlTestTrace.Record("attach host");
                this._surface.Children.Add(host);
                await WaitFor(() => host.IsLoaded, "The host did not load");
                await test(host);
                Console.WriteLine($"PASS {test.Method.Name}");
            }
            catch (Exception error)
            {
                ControlTestTrace.Fail(error.Message);
                Console.Error.WriteLine($"FAIL {test.Method.Name}: {error}");
                Environment.ExitCode = 1;
            }
            finally
            {
                this._surface.Children.Remove(host);
                ToolkitLocalization.StringResourceLoader = previousLoader;
                host.Session = null;
            }
        }

        if (Environment.ExitCode == 0)
        {
            Console.WriteLine($"PASS All {tests.Length} notification tests");
        }

        this._window.Close();
    }

    private async Task PresetDictionariesStyleOnlyTheirScope(NotificationHost host)
    {
        foreach (var preset in Presets)
        {
            var resources = new ResourceDictionary
            {
                Source = new Uri($"ms-appx:///JPSoftworks.DesktopToolkit.Controls.Notifications/Themes/Presets/{preset}.xaml"),
            };
            var scope = new Grid();
            scope.Resources.MergedDictionaries.Add(resources);
            using var session = new NotificationSession();
            var scopedHost = new NotificationHost { Session = session };
            scope.Children.Add(scopedHost);
            this._surface.Children.Add(scope);
            try
            {
                session.Show(new Notification { Title = preset, Duration = null });
                await WaitFor(() => FindChild<NotificationCard>(scopedHost) is { IsLoaded: true }, $"The {preset} dictionary did not load");
                var card = FindChild<NotificationCard>(scopedHost)!;
                Check(
                    ReferenceEquals(card.Style, resources[$"{preset}NotificationCardStyle"]),
                    $"The {preset} dictionary did not set the host's card style");
                Check(host.CardStyle is null, $"The {preset} dictionary changed an unrelated host");
            }
            finally
            {
                this._surface.Children.Remove(scope);
            }
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBlock))]
    private async Task SelectsCardStyleAndUpdatesTemplatedAction(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.Session = session;
        host.CardStyle = (Style)this.Resources["Fluent2NotificationCardStyle"];
        var warningStyle = (Style)this.Resources["TestWarningCardStyle"];
        host.CardStyleSelector = new WarningStyleSelector(warningStyle);
        var notice = new Notification
        {
            Title = "Sync",
            Severity = NotificationSeverity.Neutral,
            Duration = null,
            Actions = new[] { new NotificationAction("Continue", _ => Task.CompletedTask) { IsDefault = true } },
        };
        var handle = session.Show(notice);
        await WaitFor(
            () => Descendants<HyperlinkButton>(host).Any(button => button.Content is "Continue" && button.IsLoaded),
            "The selector did not fall back to CardStyle");
        var card = FindChild<NotificationCard>(host)!;
        Check(ReferenceEquals(card.Style, host.CardStyle), "The selector ignored the fallback style");
        var link = Descendants<HyperlinkButton>(card).Single(button => button.Content is "Continue");
        Check(link.Focus(FocusState.Programmatic), "Could not focus the original action");
        var warning = notice with { Severity = NotificationSeverity.Warning };
        handle.Update(warning);
        await WaitFor(
            () => ReferenceEquals(card.Style, warningStyle)
                  && FocusManager.GetFocusedElement(host.XamlRoot) is Button { Content: TextBlock { Text: "Continue" } },
            "The selector did not update the existing card and preserve action focus");
        Check(FindChild<Border>(card, "Rail")?.Visibility == Visibility.Visible, "The combined style lost its severity indicator");
        var invoked = 0;
        var retry = new NotificationAction(
            "Retry", _ =>
            {
                invoked++;
                return Task.CompletedTask;
            }) { IsDefault = true };
        var button = Descendants<Button>(card).Single(item => item.Content is TextBlock { Text: "Continue" });
        handle.Update(warning with { Actions = new[] { retry } });
        await WaitFor(
            () => button.Content is TextBlock { Text: "Retry" } && AutomationProperties.GetName(button) == "Retry",
            "The action label and automation name did not follow the updated notification");
        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(button);
        ((IInvokeProvider)peer!.GetPattern(PatternInterface.Invoke)).Invoke();
        await WaitFor(
            () => invoked == 1 && host.TemplateSettings.ActiveCount == 0, "The custom action did not invoke the current callback");
    }

    private static async Task KeepsFocusWhenDefaultActionChanges(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.Session = session;
        var action = new NotificationAction("Resume", _ => Task.CompletedTask);
        var notice = new Notification { Title = "Paused", Actions = new[] { action }, Duration = null };
        var handle = session.Show(notice);
        await WaitFor(
            () => Descendants<HyperlinkButton>(host).Any(button => button.Content is "Resume" && button.IsLoaded),
            "The original action did not load");
        var link = Descendants<HyperlinkButton>(host).Single(button => button.Content is "Resume");
        Check(link.Focus(FocusState.Programmatic), "Could not focus the original action");
        handle.Update(notice with { Actions = new[] { action with { IsDefault = true } } });
        await WaitFor(
            () => FocusManager.GetFocusedElement(host.XamlRoot) is HyperlinkButton { Content: "Resume" } current
                  && !ReferenceEquals(current, link), "Changing the default action lost keyboard focus");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    private async Task KeepsDismissFocusAcrossTemplates(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.Session = session;
        host.CardStyleSelector = new WarningStyleSelector((Style)this.Resources["NativeNotificationCardStyle"]);
        foreach (var label in new string?[] { null, "Later" })
        {
            var notice = new Notification { Title = "Sync", DismissLabel = label, Duration = null };
            var handle = session.Show(notice);
            var part = label is null ? "PART_CloseButton" : "PART_DismissAction";
            await WaitFor(
                () => FindChild<ButtonBase>(host, part) is { IsLoaded: true, Visibility: Visibility.Visible },
                "The dismissal button did not load");
            var original = FindChild<ButtonBase>(host, part)!;
            Check(original.Focus(FocusState.Programmatic), "Could not focus dismissal");
            handle.Update(notice with { Severity = NotificationSeverity.Warning });
            var nativePart = label is null ? "CloseButton" : part;
            await WaitFor(
                () => FindChild<InfoBar>(host) is { } bar
                      && FindChild<ButtonBase>(bar, nativePart) is { } target
                      && ReferenceEquals(FocusManager.GetFocusedElement(host.XamlRoot), target),
                $"The native template lost focus on {nativePart}");
            handle.Update(notice);
            await WaitFor(
                () => FindChild<InfoBar>(host) is null
                      && FindChild<ButtonBase>(host, part) is { } target
                      && ReferenceEquals(FocusManager.GetFocusedElement(host.XamlRoot), target),
                $"The default template lost focus on {part}");
            var switched = notice with { DismissLabel = label is null ? "Hide progress" : null };
            var otherPart = label is null ? "PART_DismissAction" : "PART_CloseButton";
            handle.Update(switched);
            await WaitFor(
                () => FindChild<ButtonBase>(host, otherPart) is { Visibility: Visibility.Visible } target
                      && ReferenceEquals(FocusManager.GetFocusedElement(host.XamlRoot), target),
                $"Changing the dismissal label lost focus on {otherPart}");
            handle.Update(notice with { Severity = NotificationSeverity.Warning });
            await WaitFor(
                () => FindChild<InfoBar>(host) is { } updated
                      && FindChild<ButtonBase>(updated, nativePart) is { } target
                      && ReferenceEquals(FocusManager.GetFocusedElement(host.XamlRoot), target),
                $"Changing both the label and template lost focus on {nativePart}");
            handle.Dismiss();
            await WaitFor(() => host.TemplateSettings.ActiveCount == 0, "The test notification did not close");
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    private async Task DefaultActionRequiresVisiblePresenter(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.Session = session;
        host.CardStyle = (Style)this.Resources["TestMessageOnlyStyle"];
        var calls = 0;
        var action = new NotificationAction(
            "Publish", _ =>
            {
                calls++;
                return Task.CompletedTask;
            }) { IsDefault = true };
        session.Show(new Notification { Title = "Draft", Actions = new[] { action }, Duration = null });
        await WaitFor(() => FindChild<TextBlock>(host, "MessageOnlyTitle")?.Text == "Draft", "The message-only template did not load");
        var card = FindChild<NotificationCard>(host)!;
        Check(!card.IsTabStop, "An invisible default action made the card a tab stop");

        host.CardStyle = (Style)this.Resources["TestCardStyle"];
        await WaitFor(
            () => card.IsTabStop && Descendants<Button>(card).Any(button => button.Content is "Publish" && button.IsLoaded),
            "The visible default action did not restore keyboard activation");
        var button = Descendants<Button>(card).Single(button => button.Content is "Publish");
        button.Visibility = Visibility.Collapsed;
        Check(!card.IsTabStop, "A collapsed default action left a tab stop");
        button.Visibility = Visibility.Visible;
        button.IsEnabled = false;
        await WaitFor(() => !card.IsTabStop, "A disabled default action left a tab stop");
        button.IsEnabled = true;
        await WaitFor(() => card.IsTabStop, "Enabling the default action did not restore the tab stop");
        host.CardStyle = (Style)this.Resources["TestMessageOnlyStyle"];
        await WaitFor(
            () => FindChild<TextBlock>(host, "MessageOnlyTitle") is not null && !card.IsTabStop,
            "Removing the presenter kept the old default action");
        Check(calls == 0, "Changing the template invoked an action");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    private async Task DefaultActionTracksPresenterVisibility(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.CardStyle = (Style)this.Resources["TestToggleActionsStyle"];
        host.Session = session;
        var send = new NotificationAction("Send", _ => Task.CompletedTask) { IsDefault = true };
        session.Show(new Notification { Title = "Draft", Duration = null, Actions = new[] { send } });
        await WaitForCardRender(host, () => FindChild<NotificationCard>(host) is { IsTabStop: true }, "No initial tab stop");
        var card = FindChild<NotificationCard>(host)!;
        var presenter = FindChild<ContentPresenter>(card, "PART_ActionsPresenter")!;
        var section = FindChild<Border>(card, "ActionSection")!;
        presenter.Visibility = Visibility.Collapsed;
        Check(!card.IsTabStop, "Hiding the action presenter left an empty tab stop");
        presenter.Visibility = Visibility.Visible;
        await WaitFor(() => card.IsTabStop, "Showing the presenter did not restore the tab stop");
        section.Visibility = Visibility.Collapsed;
        Check(!card.IsTabStop, "Hiding the action section left an empty tab stop");
        host.CardStyle = (Style)this.Resources["TestCardStyle"];
        await WaitFor(
            () => card.IsTabStop
                  && FindChild<ContentPresenter>(card, "PART_ActionsPresenter") is { IsLoaded: true } current
                  && !ReferenceEquals(current, presenter), "The old template blocked the new default action");
        section.Visibility = Visibility.Visible;
        presenter.Visibility = Visibility.Collapsed;
        Check(card.IsTabStop, "The detached action presenter affected the replacement template");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    private async Task RespectsDisabledActionTemplates(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.Session = session;
        host.CardStyle = (Style)this.Resources["TestDisabledActionStyle"];
        var completion = new TaskCompletionSource();
        var retry = new NotificationAction("Retry", _ => completion.Task);
        var notice = new Notification
        {
            Title = "Paused",
            Duration = null,
            Actions = new[] { new NotificationAction("Resume", _ => Task.CompletedTask) { IsDefault = true }, retry },
        };
        var handle = session.Show(notice);
        await WaitFor(
            () => Descendants<Button>(host).Any(button => button.Content is "Resume" && button.IsLoaded), "The custom action did not load");
        var disabled = Descendants<Button>(host).Single(button => button.Content is "Resume");
        var enabled = Descendants<HyperlinkButton>(host).Single(button => button.Content is "Retry");
        Check(
            !disabled.IsEnabled && enabled.IsEnabled && !FindChild<NotificationCard>(host)!.IsTabStop,
            "The card overrode a template's disabled state");
        var running = session.InvokeActionAsync(handle.Id, retry);
        await WaitFor(() => !enabled.IsEnabled, "The running action did not disable the group");
        handle.Update(notice with { Title = "Still paused" });
        completion.SetResult();
        await running;
        await WaitFor(() => enabled.IsEnabled, "The group did not recover when the action finished");
        Check(!disabled.IsEnabled && disabled.IsLoaded, "Ending an action enabled a disabled template button");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    private async Task AlignsCardHeadingsAndInlineActions(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.Session = session;
        host.Width = 450;
        var notice = new Notification
        {
            Title = "Done", Message = "6 sample reports exported.", Severity = NotificationSeverity.Success, Duration = null,
        };
        var handle = session.Show(notice);
        await WaitFor(() => FindChild<TextBlock>(host, "PART_HeaderTitle") is { ActualHeight: > 0 }, "The export heading did not load");
        var firstLineHeight = CheckHeading().ActualHeight;
        handle.Update(notice with { Title = "Done\nSix reports" });
        await WaitFor(
            () => FindChild<TextBlock>(host, "PART_HeaderTitle")!.ActualHeight > firstLineHeight, "The explicit second line did not load");
        CheckHeading(lineHeight: firstLineHeight);

        var richCard = FindChild<NotificationCard>(host)!;
        richCard.FontSize = 32;
        handle.Update(
            notice with { Actions = new[] { new NotificationAction("Retry", _ => Task.CompletedTask) }, DismissLabel = "Later", });
        await WaitFor(
            () => Descendants<HyperlinkButton>(richCard).Count(link => link.Visibility == Visibility.Visible && link.FontSize == 32) == 2,
            "The action and dismissal links did not follow the card font size");
        richCard.ClearValue(Control.FontSizeProperty);
        host.Style = (Style)this.Resources["MinimalNotificationHostStyle"];
        handle.Update(
            notice with { Title = "Go", Actions = new[] { new NotificationAction("OK", _ => Task.CompletedTask) { IsDefault = true } }, });
        await WaitFor(
            () => FindChild<TextBlock>(host, "PART_HeaderTitle") is { Text: "Go", ActualHeight: > 0 }
                  && Descendants<TextBlock>(host).Any(text => text.Text == "OK" && text.ActualHeight > 0),
            "The inline action did not load");
        var heading = CheckHeading();
        var label = Descendants<TextBlock>(host).Single(text => text.Text == "OK");
        CheckInlineAction();

        var card = FindChild<NotificationCard>(host)!;
        card.FontSize = 32;
        await WaitFor(() => heading.FontSize == 32 && label.FontSize == 32, "The inline action did not follow the heading size");
        CheckHeading();
        CheckInlineAction();

        handle.Update(notice with { Title = "Go", Progress = NotificationProgress.Indeterminate });
        await WaitFor(
            () => FindChild<ProgressRing>(host, "BusyRing") is { IsActive: true, ActualHeight: > 0 },
            "The large heading did not show a busy indicator");
        CheckHeading("BusyRing");

        card.ClearValue(Control.FontSizeProperty);
        host.Width = 240;
        handle.Update(
            notice with
            {
                Actions = new[] { new NotificationAction("Review this report before submitting it", _ => Task.CompletedTask) },
            });
        await WaitFor(
            () => Descendants<TextBlock>(host).Any(text => text.Text.StartsWith("Review this", StringComparison.Ordinal)),
            "The long action did not load");
        label = Descendants<TextBlock>(host).Single(text => text.Text.StartsWith("Review this", StringComparison.Ordinal));
        await WaitFor(() => Top(label) >= Top(heading) + heading.ActualHeight, "The narrow card did not stack its action");
        CheckHeading();

        double Top(FrameworkElement element)
        {
            return element.TransformToVisual(host).TransformPoint(default).Y;
        }

        void CheckInlineAction()
        {
            Check(Top(label) < Top(heading) + heading.ActualHeight, "The short action should fit beside the heading");
            Check(
                Math.Abs(Top(heading) + heading.BaselineOffset - Top(label) - label.BaselineOffset) <= 1,
                "The inline action and heading have different baselines");
        }

        TextBlock CheckHeading(string indicator = "StatusIcon", double? lineHeight = null)
        {
            host.UpdateLayout();
            var title = FindChild<TextBlock>(host, "PART_HeaderTitle")!;
            var icon = FindChild<FrameworkElement>(host, indicator)!;
            var close = FindChild<Button>(host, "PART_CloseButton")!;
            var center = Top(icon) + (icon.ActualHeight / 2);
            Check(Math.Abs(center - Top(close) - (close.ActualHeight / 2)) <= 1, "The status and close icons are misaligned");
            Check(
                Math.Abs(center - Top(title) - ((lineHeight ?? title.ActualHeight) / 2)) <= 2,
                "The indicator drifted away from the heading");
            return title;
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Button))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(HyperlinkButton))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    private async Task LongActionsAndDismissalFitTheCard(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.Session = session;
        host.Width = 320;
        host.Height = 320;
        const string label = "Retry upload with the current connection";
        session.Show(
            new Notification
            {
                Title = "Sync paused",
                Severity = NotificationSeverity.Warning,
                Duration = null,
                DismissLabel = "Remind me later",
                Actions = new[] { new NotificationAction(label, _ => Task.CompletedTask) },
            });

        foreach (var preset in Presets)
        {
            var style = (Style)this.Resources[$"{preset}NotificationHostStyle"];
            host.Style = style;
            await WaitFor(
                () => FindChild<NotificationCard>(host) is { } current
                      && ReferenceEquals(current.Style, host.CardStyle)
                      && ReferenceEquals(current.Style, this.Resources[$"{preset}NotificationCardStyle"])
                      && FindChild<HyperlinkButton>(current, "PART_DismissAction") is { IsLoaded: true, ActualWidth: > 0 },
                $"The {preset} layout did not load");
            host.UpdateLayout();
            var card = FindChild<NotificationCard>(host)!;
            var action = Descendants<ButtonBase>(card).Single(button => Equals(button.Content, label));
            Check(preset == "Acrylic" ? action is Button : action is HyperlinkButton, $"{preset} used the wrong action template");
            var rail = FindChild<Border>(card, "Rail");
            Check(
                (rail is { Visibility: Visibility.Visible, ActualWidth: 3 }) == (preset == "AccentRail"),
                $"{preset} rendered the wrong severity indicator");
            var dismiss = FindChild<HyperlinkButton>(card, "PART_DismissAction")!;
            var actionBounds = Bounds(action);
            var dismissBounds = Bounds(dismiss);
            Check(
                actionBounds.Right <= card.ActualWidth && dismissBounds.Right <= card.ActualWidth,
                $"{preset} placed an action or dismissal outside the card");
            Check(
                actionBounds.Bottom <= dismissBounds.Top || actionBounds.Right <= dismissBounds.Left,
                $"{preset} overlapped the action and dismissal");

            Rect Bounds(FrameworkElement element)
            {
                return element.TransformToVisual(card).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));
            }
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    private async Task MinimalCardShowsLocalizedFailure(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.Style = (Style)this.Resources["MinimalNotificationHostStyle"];
        host.Session = session;
        host.Strings = new NotificationStrings { ActionFailedMessage = "Try publishing again" };
        var notice = new Notification
        {
            Title = "Draft",
            Message = "Draft is ready",
            Duration = null,
            Actions = new[] { new NotificationAction("Publish", _ => Task.FromException(new IOException("Operation failed"))) },
        };
        var handle = session.Show(notice);
        await WaitFor(
            () => FindChild<TextBlock>(host, "ActionFailureText")?.Visibility == Visibility.Collapsed,
            "The minimal preset should initially show only the title and actions");
        try
        {
            await session.InvokeActionAsync(handle.Id);
        }
        catch (IOException)
        {
        }

        await WaitFor(
            () => FindChild<TextBlock>(host, "ActionFailureText") is
                { Text: "Try publishing again", Visibility: Visibility.Visible, ActualHeight: > 0 },
            "The minimal preset did not display the localized failure");
        handle.Update(notice);
        await WaitFor(
            () => FindChild<TextBlock>(host, "ActionFailureText")?.Visibility == Visibility.Collapsed,
            "The minimal preset kept showing a stale error after an update");
    }

    private async Task HistoryShowsProgressAndClearsOnlyClosedEntries(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.Session = session;
        host.Strings = new NotificationStrings
        {
            ClearHistory = "Forget closed messages", Dismiss = "Hide", ProgressFormat = "Completed {0:P0}", Busy = "Working",
        };
        var notice = new Notification { Title = "Export", Progress = new NotificationProgress(0.6), DismissLabel = "Hide progress", };
        var handle = session.Show(notice);
        host.ShowHistory(this._history);
        await WaitFor(
            () => FindPopupChild<Button>(host, "PART_HistoryDismiss")?.Content is "Hide progress"
                  && FindPopupChild<TextBlock>(host, "PART_HistoryMessage")?.Text == $"Completed {0.6:P0}",
            "History did not reflect the card's progress or dismissal label");
        handle.Update(notice with { Progress = NotificationProgress.Indeterminate, DismissLabel = null });
        await WaitFor(
            () => FindPopupChild<Button>(host, "PART_HistoryDismiss")?.Content is "Hide"
                  && FindPopupChild<TextBlock>(host, "PART_HistoryMessage")?.Text == "Working",
            "History did not refresh the localized defaults");
        session.Show(new Notification { Title = "Previous export" }).Dismiss();
        await WaitFor(
            () => FindPopupChild<Button>(host, "PART_HistoryClear") is
                      { IsLoaded: true, IsEnabled: true, ActualHeight: > 0, Content: "Forget closed messages" }
                  && FindPopupChild<ListView>(host, "PART_HistoryList")?.Items.Count == 2,
            "The active and closed rows or the clear command did not load");
        var clear = FindPopupChild<Button>(host, "PART_HistoryClear")!;
        Check(clear.Focus(FocusState.Programmatic), "The clear command could not receive focus");
        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(clear);
        ((IInvokeProvider)peer!.GetPattern(PatternInterface.Invoke)).Invoke();
        await WaitFor(() => session.GetHistory().Length == 0, "Invoking the clear command did not clear the session");
        await WaitFor(
            () => !clear.IsEnabled && FindPopupChild<ListView>(host, "PART_HistoryList")?.Items.Count == 1,
            "Clearing history did not refresh the open flyout");
        Check(session.GetActive().Single().Id == handle.Id, "Clearing history affected the active export");
        handle.Dismiss();
        await WaitFor(
            () => clear.IsEnabled && FindPopupChild<TextBlock>(host, "PART_HistoryMessage")?.Text == string.Empty,
            "The archived export still indicated that work was in progress");
        await Task.Run(session.ClearHistory);
        await WaitFor(
            () => FindPopupChild<TextBlock>(host, "PART_HistoryEmpty")?.Visibility == Visibility.Visible,
            "The flyout did not show the empty state after clearing history");
    }

    private static async Task ClearingHistoryPreservesActiveHandlesAndRunningActions(NotificationHost host)
    {
        using var session = new NotificationSession();
        for (var index = 0; index <= NotificationSession.Capacity; index++)
        {
            session.Show(new Notification { Title = "Archived" }).Dismiss();
        }

        var completion = new TaskCompletionSource();
        var handle = session.Show(
            new Notification { Title = "Active", Actions = new[] { new NotificationAction("Finish", _ => completion.Task) }, });
        var running = session.InvokeActionAsync(handle.Id);
        Check(session.OmittedCount == 1, "The history should contain an omitted entry");
        var changes = 0;
        session.Changed += (_, _) => changes++;
        session.ClearHistory();
        session.ClearHistory();
        Check(
            changes == 1 && session.OmittedCount == 0 && session.GetHistory().Length == 0,
            "Clearing history did not reset the count or sent redundant changes");
        Check(session.GetActive().Single().IsActionRunning, "Clearing history interrupted an action");
        handle.Update(new Notification { Title = "Replacement" });
        completion.SetResult();
        await running;
        handle.Dismiss();
        Check(session.GetHistory().Single().Content.Title == "Replacement", "The active handle stopped working");
        session.Dispose();
        session.ClearHistory();
    }

    private static Task IndependentPublisherCanSupplyHandles(NotificationHost host)
    {
        INotificationService service = new TestPublisher();
        var handle = service.Show(new Notification { Title = "Pending" });
        handle.Update(new Notification { Title = "Done" });
        Check(handle is TestHandle { Current.Title: "Done" }, "The publisher could not receive updates");
        handle.Dismiss();
        Check(handle is TestHandle { Current: null }, "The publisher could not receive dismissals");
        return Task.CompletedTask;
    }

    private static async Task TimedNoticesAdvanceBesidePersistentAlerts(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.IsHitTestVisible = false;
        host.IsWindowActive = false;
        host.Session = session;
        host.Height = 200;
        host.Width = 320;
        var alert = session.Show(
            new Notification
            {
                Title = "Offline",
                Message = string.Join(Environment.NewLine, Enumerable.Repeat("Waiting for a connection.", 12)),
                Severity = NotificationSeverity.Warning,
                Duration = null,
            });
        var saved = session.Show(new Notification { Title = "Saved", Duration = TimeSpan.FromMilliseconds(300) });
        var exported = session.Show(new Notification { Title = "Exported", Duration = TimeSpan.FromMilliseconds(300) });
        await WaitFor(
            () => host.TemplateSettings.ActiveCount == 3
                  && Descendants<NotificationCard>(host).Select(card => card.TemplateSettings.Title)
                      .SequenceEqual(new[] { "Offline", "Exported" }), "A persistent warning blocked the newer timed notice");
        var warning = FindChild<NotificationCard>(host);
        host.IsExpanded = true;
        await WaitFor(() => Descendants<NotificationCard>(host).Count() == 3, "The mixed stack did not expand");
        host.IsExpanded = false;
        host.Position = NotificationPosition.TopLeft;
        await WaitFor(
            () => Descendants<NotificationCard>(host).Select(card => card.TemplateSettings.Title)
                .SequenceEqual(new[] { "Exported", "Offline" }), "The timed notice was hidden behind an oversized alert at the top edge");
        host.IsWindowActive = true;
        await WaitFor(
            () => host.TemplateSettings.ActiveCount == 2 && FindChild<NotificationCard>(host)?.TemplateSettings.Title == "Saved",
            "The next timed notice did not surface");
        host.Position = NotificationPosition.BottomRight;
        await WaitFor(() => host.TemplateSettings.ActiveCount == 1, "The timed notice at the bottom edge did not expire");
        Check(
            ReferenceEquals(warning, FindChild<NotificationCard>(host)) && session.GetActive().Single().Id == alert.Id,
            "The persistent warning lost its identity");
        Check(
            session.GetHistory().Select(item => item.Id).SequenceEqual(new[] { exported.Id, saved.Id }),
            "The notices did not expire in presentation order");
    }

    private static async Task MixedStackFitsWithoutOverlappingCards(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.Width = 432;
        host.Height = 280;
        host.IsWindowActive = false;
        host.IsHitTestVisible = false;
        host.Session = session;
        session.Show(
            new Notification
            {
                Title = "Sync paused",
                Message = "Retry to sync your draft.",
                Severity = NotificationSeverity.Warning,
                Duration = null,
                DismissLabel = "Later",
                Actions = new[] { new NotificationAction("Retry", _ => Task.CompletedTask) { IsDefault = true } },
            });
        session.Show(
            new Notification
            {
                Title = "Exporting files",
                Message = "1 of 4 files exported.",
                DismissLabel = "Hide progress",
                Progress = new NotificationProgress(0.25),
            });
        var saved = session.Show(
            new Notification
            {
                Title = "Draft saved", Message = "Your changes were saved locally.", Severity = NotificationSeverity.Success,
            });

        var viewport = FindChild<ScrollViewer>(host, "PART_CardsViewport")!;
        var toggle = FindChild<ToggleButton>(host, "PART_StackToggle")!;
        var near = FindChild<Border>(host, "PART_PeekNear")!;
        var far = FindChild<Border>(host, "PART_PeekFar")!;
        foreach (var position in new[] { NotificationPosition.BottomRight, NotificationPosition.TopLeft })
        {
            host.Position = position;
            await WaitFor(
                () => host.TemplateSettings.ActiveCount == 3
                      && toggle.ActualHeight > 0
                      && Descendants<NotificationCard>(host).Count(card => card.ActualHeight > 0) == 2
                      && Grid.GetRow(FindChild<Grid>(host, "PART_StackDeck")!) == (position == NotificationPosition.TopLeft ? 0 : 1),
                "The two front cards and the stack toggle did not load");
            // Let the footer report its measured height and the host apply the final scroll limit.
            await Task.Delay(TimeSpan.FromMilliseconds(100));
            host.UpdateLayout();
            var cards = Descendants<NotificationCard>(host).Select(Bounds).OrderBy(rect => rect.Y).ToArray();
            Check(
                viewport.ScrollableHeight == 0,
                $"Unexpected scroll at {position}: {viewport.ScrollableHeight}, cards {cards[0].Height} and {cards[1].Height}");
            Check(
                near.Visibility == Visibility.Collapsed && far.Visibility == Visibility.Collapsed,
                "Decorative cards filled the gap between the two real cards");
            Check(
                cards[0].Top >= host.Padding.Top - 1
                && cards[1].Bottom <= host.ActualHeight - host.Padding.Bottom + 1
                && cards[1].Top - cards[0].Bottom >= host.CardSpacing - 1
                && (Bounds(toggle).Bottom < cards[0].Top || Bounds(toggle).Top > cards[1].Bottom),
                "The stack clipped a card or overlapped the toggle");
        }

        host.IsExpanded = true;
        await WaitFor(
            () => Descendants<NotificationCard>(host).Count() == 3 && viewport.ScrollableHeight > 0,
            "The expanded stack did not allow scrolling to the hidden item");
        host.Height = 500;
        await WaitFor(
            () => viewport.ScrollableHeight == 0 && viewport.ActualHeight > 280, "The expanded stack stayed clipped after the host grew");
        host.IsExpanded = false;
        host.Height = 280;
        saved.Dismiss();
        await WaitFor(
            () => host.ActualHeight == 280
                  && host.TemplateSettings.ActiveCount == 2
                  && viewport.ScrollableHeight == 0
                  && Descendants<NotificationCard>(host)
                      .Any(card => card.TemplateSettings.Title == "Exporting files" && card.ActualHeight > 0),
            "The remaining alert and progress cards did not fit after the success closed");
        session.Show(new Notification { Title = "Waiting", Duration = null });
        await WaitFor(
            () => near.Visibility == Visibility.Visible
                  && far.Visibility == Visibility.Visible
                  && Descendants<NotificationCard>(host).Count() == 1
                  && viewport.ScrollableHeight == 0, "The single front card lost its stack preview");

        Rect Bounds(FrameworkElement element)
        {
            return element.TransformToVisual(host).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));
        }
    }

    private static async Task ExpandedStackPreservesReadingPosition(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.Width = 432;
        host.Height = 300;
        host.Position = NotificationPosition.TopLeft;
        host.IsWindowActive = false;
        host.Session = session;
        session.Show(
            new Notification
            {
                Title = "Offline",
                Message = "Retry to sync your draft.",
                Severity = NotificationSeverity.Warning,
                Duration = null,
                Actions = new[] { new NotificationAction("Retry", _ => Task.CompletedTask) },
            });
        var export = new Notification { Title = "Exporting files", Progress = new NotificationProgress(0.25) };
        var progress = session.Show(export);
        session.Show(new Notification { Title = "Saved" });
        await WaitFor(() => host.TemplateSettings.ActiveCount == 3, "The stack did not load");
        host.IsExpanded = true;
        var viewport = FindChild<ScrollViewer>(host, "PART_CardsViewport")!;
        await WaitFor(() => Descendants<NotificationCard>(host).Count() == 3 && viewport.ActualHeight > 160, "The stack did not expand");
        var retry = Descendants<HyperlinkButton>(host).Single(button => button.Content is "Retry");
        Check(retry.Focus(FocusState.Programmatic), "Retry did not take focus");

        host.Height = 120;
        await WaitFor(() => viewport.ActualHeight < 90 && RetryIsVisible(), "Shrinking the expanded stack clipped the focused action");
        viewport.ChangeView(null, viewport.ScrollableHeight, null, true);
        await WaitFor(
            () => viewport.VerticalOffset >= viewport.ScrollableHeight - 1 && !RetryIsVisible(),
            "The expanded stack did not scroll away from Retry");
        progress.Update(export with { Title = "Exporting reports", Progress = new NotificationProgress(0.5) });
        await WaitFor(
            () => Descendants<NotificationCard>(host).Any(card => card.TemplateSettings.Title == "Exporting reports"),
            "The progress update did not render");
        await Task.Delay(TimeSpan.FromMilliseconds(100));
        Check(
            ReferenceEquals(FocusManager.GetFocusedElement(host.XamlRoot), retry)
            && viewport.VerticalOffset >= viewport.ScrollableHeight - 1, "A progress update moved the reader back to the focused action");

        bool RetryIsVisible()
        {
            var top = retry.TransformToVisual(viewport).TransformPoint(default).Y;
            return top >= -1 && top + retry.ActualHeight <= viewport.ActualHeight + 1;
        }
    }

    private static async Task ArrivingNoticeKeepsFocusedActionAtItsAnchor(NotificationHost host)
    {
        host.Width = 320;
        foreach (var position in new[] { NotificationPosition.TopLeft, NotificationPosition.BottomRight })
        {
            host.Height = 155;
            using var session = new NotificationSession();
            host.Position = position;
            host.Session = session;
            session.Show(
                new Notification
                {
                    Title = "Offline",
                    Duration = null,
                    Severity = NotificationSeverity.Warning,
                    Actions = new[] { new NotificationAction("Retry", _ => Task.CompletedTask) },
                });
            HyperlinkButton? retry = null;
            await WaitFor(
                () => (retry = Descendants<HyperlinkButton>(host).FirstOrDefault(button => button.Content is "Retry")) is
                    { IsLoaded: true, ActualHeight: > 0 }, "The warning action did not load");
            Check(retry!.Focus(FocusState.Programmatic), "The warning action did not take focus");
            var before = retry.TransformToVisual(host).TransformPoint(default);
            var incoming = session.Show(
                new Notification
                {
                    Title = "Saved", Message = string.Join(Environment.NewLine, Enumerable.Repeat("Details", 12)), Duration = null,
                });
            await WaitFor(
                () => Descendants<NotificationCard>(host).Any(card => card.TemplateSettings.Title == "Saved" && card.ActualHeight > 0),
                "The second notification did not load");
            await CheckPosition("The second notification");

            host.Height = 320;
            incoming.Update(new Notification { Title = "Short notice", Duration = null });
            await WaitFor(
                () => FindChild<ScrollViewer>(host, "PART_CardsViewport")?.ScrollableHeight == 0, "The two short cards did not fit");
            before = retry.TransformToVisual(host).TransformPoint(default);
            var third = session.Show(new Notification { Title = "Third" });
            await WaitFor(() => host.TemplateSettings.ActiveCount == 3, "The stack did not form");
            await CheckPosition("Showing the toggle");
            third.Dismiss();
            await WaitFor(() => host.TemplateSettings.ActiveCount == 2, "The stack did not shrink");
            await CheckPosition("Hiding the toggle");

            async Task CheckPosition(string transition)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(100));
                var after = retry.TransformToVisual(host).TransformPoint(default);
                Check(
                    ReferenceEquals(FocusManager.GetFocusedElement(host.XamlRoot), retry)
                    && Math.Abs(before.X - after.X) < 1
                    && Math.Abs(before.Y - after.Y) < 1, $"{transition} moved the focused action at {position} from {before} to {after}");
            }
        }
    }

    private static async Task StackToggleKeepsInnerActionVisible(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.Session = session;
        host.Position = NotificationPosition.TopLeft;
        host.Width = 320;
        host.Height = 180;
        host.IsWindowActive = false;
        session.Show(
            new Notification
            {
                Title = "Offline",
                Severity = NotificationSeverity.Warning,
                Duration = null,
                Actions = new[] { new NotificationAction("Retry", _ => Task.CompletedTask) },
            });
        session.Show(new Notification { Title = "Saved" });
        var viewport = FindChild<ScrollViewer>(host, "PART_CardsViewport")!;
        await WaitFor(() => viewport.ScrollableHeight > 0, "The cards did not overflow");
        var retry = Descendants<HyperlinkButton>(host).Single(button => button.Content is "Retry");
        Check(retry.Focus(FocusState.Programmatic), "Retry did not take focus");
        viewport.ChangeView(null, viewport.ScrollableHeight, null, true);
        await WaitFor(() => viewport.VerticalOffset >= viewport.ScrollableHeight - 1, "The inner edge was not visible");
        session.Show(new Notification { Title = "Third" });
        await WaitFor(() => host.TemplateSettings.ActiveCount == 3, "The third message was not processed");
        await Task.Delay(TimeSpan.FromMilliseconds(150));
        var top = retry.TransformToVisual(viewport).TransformPoint(default).Y;
        Check(
            top >= 0 && top + retry.ActualHeight <= viewport.ActualHeight + 1,
            "The stack toggle clipped the focused action at the inner edge");
    }

    private static async Task ExpandingMixedStackKeepsActionFocus(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.Session = session;
        host.Position = NotificationPosition.TopLeft;
        host.IsWindowActive = false;
        session.Show(
            new Notification
            {
                Title = "Offline",
                Severity = NotificationSeverity.Warning,
                Duration = null,
                Actions = new[] { new NotificationAction("Retry", _ => Task.CompletedTask) },
            });
        session.Show(new Notification { Title = "Saved" });
        session.Show(new Notification { Title = "Exported" });
        await WaitFor(
            () => Descendants<HyperlinkButton>(host).Any(button => button.Content is "Retry" && button.IsLoaded),
            "The mixed stack did not show Retry");
        var retry = Descendants<HyperlinkButton>(host).Single(button => button.Content is "Retry");
        Check(retry.Focus(FocusState.Programmatic), "Retry did not take focus");
        host.IsExpanded = true;
        await WaitFor(() => Descendants<NotificationCard>(host).Count() == 3, "The mixed stack did not expand");
        Check(ReferenceEquals(FocusManager.GetFocusedElement(host.XamlRoot), retry), "Expanding the stack dropped focus");
        host.IsExpanded = false;
        await WaitFor(() => Descendants<NotificationCard>(host).Count() == 2, "The mixed stack did not collapse");
        Check(ReferenceEquals(FocusManager.GetFocusedElement(host.XamlRoot), retry), "Collapsing the stack dropped focus");
    }

    private static async Task DeferredScrollRespectsNewFocus(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.Height = 140;
        host.Width = 320;
        host.Session = session;
        session.Show(new Notification { Title = "Offline", Severity = NotificationSeverity.Warning, Duration = null });
        await WaitFor(() => FindChild<Button>(host, "PART_CloseButton")?.IsLoaded == true, "The warning did not load");
        var viewport = FindChild<ScrollViewer>(host, "PART_CardsViewport")!;
        var close = FindChild<Button>(host, "PART_CloseButton")!;

        void OnCountChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
        {
            if (args.PropertyName != nameof(NotificationHostTemplateSettings.ActiveCount))
            {
                return;
            }

            host.DispatcherQueue.TryEnqueue(() =>
            {
                host.UpdateLayout();
                viewport.ChangeView(null, 0, null, true);
                close.Focus(FocusState.Programmatic);
            });
        }

        host.TemplateSettings.PropertyChanged += OnCountChanged;
        try
        {
            session.Show(
                new Notification { Title = "Saved", Message = string.Join(Environment.NewLine, Enumerable.Repeat("Details", 12)), });
            await WaitFor(
                () => viewport.ScrollableHeight > 120 && ReferenceEquals(FocusManager.GetFocusedElement(host.XamlRoot), close),
                "The focused warning did not share a viewport with the tall notice");
            await Task.Delay(TimeSpan.FromMilliseconds(200));
            var point = close.TransformToVisual(viewport).TransformPoint(default);
            Check(
                point.Y >= 0 && point.Y + close.ActualHeight <= viewport.ActualHeight,
                $"The queued scroll moved the focused control to {point.Y}..{point.Y + close.ActualHeight} "
                + $"in a {viewport.ActualHeight} viewport at offset {viewport.VerticalOffset} of {viewport.ScrollableHeight}");
        }
        finally
        {
            host.TemplateSettings.PropertyChanged -= OnCountChanged;
        }
    }

    private static async Task FocusedStackKeepsItsCards(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.Session = session;
        session.Show(new Notification { Title = "Offline", Duration = null, Severity = NotificationSeverity.Error });
        session.Show(new Notification { Title = "First" });
        session.Show(new Notification { Title = "Second" });
        await WaitFor(
            () => Descendants<NotificationCard>(host).Count() == 2 && FindChild<Button>(host, "PART_CloseButton")?.IsLoaded == true,
            "The stack did not load");
        var close = FindChild<Button>(host, "PART_CloseButton")!;
        close.Focus(FocusState.Programmatic);
        session.Show(new Notification { Title = "Third" });
        await WaitFor(() => host.TemplateSettings.ActiveCount == 4, "The stack did not update");
        Check(
            ReferenceEquals(FocusManager.GetFocusedElement(host.XamlRoot), close)
            && Descendants<NotificationCard>(host).Any(card => card.TemplateSettings.Title == "Second"),
            "The new arrival displaced a card during keyboard interaction");
        FindChild<ToggleButton>(host, "PART_StackToggle")!.Focus(FocusState.Programmatic);
        await WaitFor(
            () => Descendants<NotificationCard>(host).Any(card => card.TemplateSettings.Title == "Third"),
            "The latest timed notice did not surface after focus left the card");
    }

    private async Task RefreshesOpenHistoryAndKeepsExplicitOverrides(NotificationHost host)
    {
        using var session = new NotificationSession();
        var loader = new TestStrings();
        ToolkitLocalization.StringResourceLoader = loader;
        host.Session = session;
        host.Strings = new NotificationStrings { Dismiss = "Keep explicit dismiss", ProgressFormat = "{" };

        host.ShowHistory(this._history);
        await WaitFor(
            () => FindPopupChild<TextBlock>(host, "PART_HistoryEmpty")?.Text == "First HistoryEmpty",
            "The open flyout did not use the initial localized empty state");
        Check(
            FindPopupChild<Button>(host, "PART_HistoryDismissAll")?.Content is "Clear active test notifications",
            "The app's RESW override was not used");

        var message = new Notification { Title = "Localized progress", Progress = new NotificationProgress(0.5), };
        session.Show(message);
        await WaitFor(() => FindChild<NotificationCard>(host) is not null, "The progress card did not render");
        var card = FindChild<NotificationCard>(host)!;
        Check(
            card.TemplateSettings.ProgressLabel.Contains("complete", StringComparison.Ordinal),
            "Invalid formats did not fall back to embedded English");

        loader.Language = "Second";
        await Task.Run(ToolkitLocalization.InvalidateStringResources);
        await WaitFor(
            () => card.TemplateSettings.ProgressText == "Second Progress"
                  && FindPopupChild<TextBlock>(host, "PART_HistoryTitle")?.Text.Contains("Second HistoryActive", StringComparison.Ordinal)
                  == true, "The existing card or open history did not refresh after a background invalidation");
        Check(card.TemplateSettings.DismissLabel == "Keep explicit dismiss", "The host override was replaced by the locale change");
    }

    private async Task ReloadRefreshesLocalizedTemplateSettings(NotificationHost host)
    {
        using var session = new NotificationSession();
        var loader = new TestStrings();
        ToolkitLocalization.StringResourceLoader = loader;
        host.Session = session;
        session.ShowProgress(new Notification { Title = "Export" });
        await WaitFor(
            () => host.TemplateSettings.ExpandStackText == "First ExpandStack"
                  && FindChild<NotificationCard>(host)?.TemplateSettings.ProgressText == "First Progress",
            "The host or card did not use the initial language");
        var card = FindChild<NotificationCard>(host)!;
        var unloaded = false;
        host.Unloaded += (_, _) => unloaded = true;
        this._surface.Children.Remove(host);
        await WaitFor(() => unloaded, "The host did not unload");

        loader.Language = "Second";
        ToolkitLocalization.InvalidateStringResources();
        Check(
            host.TemplateSettings.ExpandStackText == "First ExpandStack" && card.TemplateSettings.ProgressText == "First Progress",
            "Detached templates processed a language change");

        this._surface.Children.Add(host);
        await WaitFor(
            () => host.TemplateSettings.ExpandStackText == "Second ExpandStack"
                  && card.IsLoaded
                  && card.TemplateSettings.ProgressText == "Second Progress", "The reloaded host or its retained card kept stale strings");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    private async Task NativeDismissalTracksLocalizedOverrides(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.Session = session;
        host.CardStyle = (Style)this.Resources["NativeNotificationCardStyle"];
        host.Strings = new NotificationStrings { DismissNotification = "Hide this alert", Dismiss = "Hide" };
        session.Show(new Notification { Title = "Status", Duration = null });
        await WaitFor(
            () => FindChild<Button>(host, "CloseButton") is { IsLoaded: true } button
                  && AutomationProperties.GetName(button) == "Hide this alert"
                  && ToolTipService.GetToolTip(button) is "Hide", "The native close button ignored host strings");
        var loader = new TestStrings();
        ToolkitLocalization.StringResourceLoader = loader;
        host.Strings = null;
        await WaitFor(
            () => AutomationProperties.GetName(FindChild<Button>(host, "CloseButton")!) == "First DismissNotification",
            "Clearing the override did not restore localized native dismissal");
        loader.Language = "Second";
        ToolkitLocalization.InvalidateStringResources();
        await WaitFor(
            () => AutomationProperties.GetName(FindChild<Button>(host, "CloseButton")!) == "Second DismissNotification",
            "The native close button kept a stale language");
        host.CardStyle = (Style)this.Resources["Fluent2NotificationCardStyle"];
        await WaitFor(
            () => FindChild<Button>(host, "PART_CloseButton") is { } button
                  && AutomationProperties.GetName(button) == "Second DismissNotification", "Changing styles lost localized dismissal");
        host.CardStyle = (Style)this.Resources["NativeNotificationCardStyle"];
        await WaitFor(
            () => FindChild<Button>(host, "CloseButton") is { } button
                  && AutomationProperties.GetName(button) == "Second DismissNotification", "Returning to Native lost localized dismissal");
    }

    private async Task CardAutomationNamesRespectHostOverrides(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.Session = session;
        session.Show(new Notification { Title = "Draft", Severity = NotificationSeverity.Neutral, Duration = null });
        await WaitFor(() => FindChild<NotificationCard>(host)?.IsLoaded == true, "The neutral card did not load");
        var card = FindChild<NotificationCard>(host)!;
        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(card)!;
        var initialName = peer.GetName();
        AutomationProperties.SetName(card, "Review draft");
        Check(peer.GetName() == "Review draft", "The card ignored an explicit automation name");
        host.Strings = new NotificationStrings { SeverityNeutral = "Notice" };
        Check(peer.GetName() == "Review draft", "Changing strings replaced the explicit automation name");
        card.ClearValue(AutomationProperties.NameProperty);
        await WaitFor(() => peer.GetName() == "Notice: Draft", "Clearing the name did not restore the localized fallback");
        Check(initialName == "Notification: Draft", "The neutral card did not use the English label");
        AutomationProperties.SetLabeledBy(card, this._history);
        Check(peer.GetName() == "History", "The card ignored an external automation label");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    private async Task AppliesCustomStylesAndPreservesTemplateAutomationName(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.Style = (Style)this.Resources["TestHostStyle"];
        host.Session = session;
        for (var index = 0; index < 3; index++)
        {
            session.Show(
                new Notification
                {
                    Title = "Styled notification",
                    Duration = null,
                    Actions = new[] { new NotificationAction("Retry the operation with a long label", _ => Task.CompletedTask) },
                });
        }

        await WaitFor(
            () => FindChild<NotificationCard>(host)?.Padding == new Thickness(28),
            "An explicit card style did not reach the generated card");
        var card = FindChild<NotificationCard>(host)!;
        Check(
            Descendants<Button>(card).Any(button => Equals(button.Content, "Retry the operation with a long label")),
            "The action template override was ignored");
        await WaitFor(
            () => Descendants<TextBlock>(card).Any(block => block.Text == "Retry the operation with a long label"
                                                            && block.TextWrapping == TextWrapping.Wrap),
            "The bundled action style did not wrap long labels");
        var toggle = FindChild<ToggleButton>(host, "PART_StackToggle")!;
        Check(AutomationProperties.GetName(toggle) == "Activity stack", "The host overwrote a template's automation name");

        host.ShowHistory(this._history);
        await WaitFor(() => FindPopupChild<FlyoutPresenter>(host)?.Padding == new Thickness(24), "The history presenter style was ignored");
    }

    private static async Task ReplacingOrClearingSessionUpdatesOverlay(NotificationHost host)
    {
        using var first = new NotificationSession();
        using var second = new NotificationSession();
        first.Show(new Notification { Title = "First notification", Duration = null });
        host.Session = first;
        await WaitFor(
            () => FindChild<NotificationCard>(host)?.TemplateSettings.Title == "First notification", "The first session did not render");

        second.Show(new Notification { Title = "Second notification", Duration = null });
        host.Session = second;
        await WaitFor(
            () => FindChild<NotificationCard>(host)?.TemplateSettings.Title == "Second notification",
            "The replacement session did not render");
        host.Session = null;
        await WaitFor(
            () => host.TemplateSettings.ActiveCount == 0 && FindChild<NotificationCard>(host) is null,
            "Clearing the session left a stale overlay");
        Check(first.GetActive().Length == 1 && second.GetActive().Length == 1, "The host changed an externally owned session");

        host.Session = second;
        await WaitFor(() => host.TemplateSettings.ActiveCount == 1, "Reattaching a session did not restore its notification");
        second.Dispose();
        await WaitFor(
            () => host.TemplateSettings.ActiveCount == 0 && FindChild<NotificationCard>(host) is null,
            "Disposing an attached session left a stale overlay");
    }

    private async Task FailedActionUsesLocalizedFeedbackAndReportsException(NotificationHost host)
    {
        using var session = new NotificationSession();
        session.Changed += (_, _) => throw new InvalidOperationException("Failing observer");
        host.Session = session;
        host.Strings = new NotificationStrings { ActionFailedMessage = "Try your action again" };
        var error = new IOException("Private operation details");
        var action = new NotificationAction("Retry failed operation", _ => Task.FromException(error));
        var reported = new TaskCompletionSource<NotificationActionFailedEventArgs>();
        host.ActionFailed += (_, args) => reported.TrySetResult(args);
        var handle = session.Show(
            new Notification
            {
                Title = "Test operation", Message = "Application-supplied context", Duration = null, Actions = new[] { action },
            });

        var button = await WaitForCardAction(host, handle.Id, action.Label);
        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(button);
        Check(peer?.GetPattern(PatternInterface.Invoke) is IInvokeProvider, "The action is not invokable by automation");
        ((IInvokeProvider)peer!.GetPattern(PatternInterface.Invoke)).Invoke();
        var failure = await reported.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Check(
            failure.NotificationId == handle.Id && ReferenceEquals(failure.Action, action) && ReferenceEquals(failure.Exception, error),
            "The action failure event lost its context");

        await WaitFor(
            () => FindChild<NotificationCard>(host)?.TemplateSettings.Message == "Try your action again",
            "The card did not display the localized retry message");
        var active = session.GetActive().Single();
        Check(
            active.ActionFailed && !active.IsActionRunning && active.Content.Message == "Application-supplied context",
            "The session lost its original message or left the action running");

        handle.Dismiss();
        host.ShowHistory(this._history);
        await WaitFor(
            () => FindPopupChild<TextBlock>(host, "PART_HistoryMessage")?.Text == "Try your action again",
            "History did not preserve the localized failure state");
        Check(session.GetHistory().Single().Content.Actions.Count == 0, "Closed history retained the action callback");
    }

    private static Task CapacityEvictsTimedEntriesBeforeProgress(NotificationHost host)
    {
        using var session = new NotificationSession();
        var progress = session.Show(new Notification { Title = "Operation in progress", Progress = NotificationProgress.Indeterminate });
        var timed = session.Show(new Notification { Title = "Timed notification" });
        for (var index = 0; index < NotificationSession.Capacity - 1; index++)
        {
            session.Show(new Notification { Title = "Persistent notification", Duration = null });
        }

        Check(
            session.GetHistory().Single().Id == timed.Id && session.GetActive().Any(item => item.Id == progress.Id),
            "Capacity pressure evicted the in-progress operation ahead of a timed notice");
        return Task.CompletedTask;
    }

    private async Task TimedNotificationWaitsForAncestorViewport(NotificationHost _)
    {
        var host = new NotificationHost();
        var region = new Grid { Height = 200, Children = { host } };
        var scroll = new ScrollViewer
        {
            Width = 480,
            Height = 220,
            IsHitTestVisible = false,
            Content = new StackPanel { Children = { new Border { Height = 600 }, region }, },
        };
        this._surface.Children.Add(scroll);
        try
        {
            using var session = new NotificationSession();
            await WaitFor(() => scroll.ScrollableHeight > 200, "The outer scroll viewer did not lay out its content");
            scroll.ChangeView(null, scroll.ScrollableHeight, null, disableAnimation: true);
            await WaitFor(() => host.IsLoaded && scroll.VerticalOffset > 200, "The host did not load when brought into view");

            host.Session = session;
            var handle = session.Show(new Notification { Title = "Visible notification", Duration = null });
            await WaitFor(
                () => FindChild<NotificationCard>(host)?.TemplateSettings.Title == "Visible notification",
                "The host did not present its notification");
            scroll.ChangeView(null, 0, null, disableAnimation: true);
            await WaitFor(() => scroll.VerticalOffset < 1, "The outer scroll viewer did not move the host out of view");

            handle.Update(new Notification { Title = "Offscreen notification", Duration = TimeSpan.FromMilliseconds(300) });
            await WaitFor(
                () => FindChild<NotificationCard>(host)?.TemplateSettings.Title == "Offscreen notification",
                "The host did not update the offscreen card");
            await Task.Delay(TimeSpan.FromMilliseconds(800));
            Check(session.GetActive().Length == 1, "The notification expired outside the outer scroll viewer");

            scroll.ChangeView(null, scroll.ScrollableHeight, null, disableAnimation: true);
            await WaitFor(() => scroll.VerticalOffset > 200, "The outer scroll viewer did not reveal the host");
            await WaitFor(() => session.GetActive().Length == 0, "The notification did not expire after it became visible");
        }
        finally
        {
            this._surface.Children.Remove(scroll);
            region.Children.Remove(host);
        }
    }

    private async Task MovingHostKeepsPresenting(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.Session = session;
        session.Show(new Notification { Title = "First", Duration = null });
        await WaitFor(() => host.TemplateSettings.ActiveCount == 1, "The first notification did not appear");

        var destination = new Grid();
        this._surface.Children.Add(destination);
        try
        {
            this._surface.Children.Remove(host);
            destination.Children.Add(host);
            await ControlTestHelpers.WaitForLayoutAsync(destination);
            await WaitFor(() => host.IsLoaded, "The host did not finish moving");

            session.Show(new Notification { Title = "Second", Duration = null });
            await WaitFor(() => host.TemplateSettings.ActiveCount == 2, "Moving the host stopped session updates");
        }
        finally
        {
            destination.Children.Remove(host);
            this._surface.Children.Remove(destination);
        }
    }

    private async Task ElementLifetimeFollowsTheRoot(NotificationHost host)
    {
        var attached = 0;
        var detached = 0;
        var refreshed = 0;
        ElementLifetime.Observe(host, () => attached++, () => detached++, () => refreshed++);
        Check((attached, detached, refreshed) == (1, 0, 1), "An already loaded element was not observed immediately");

        var target = new Grid();
        var other = new Window { Content = target };
        other.AppWindow.IsShownInSwitchers = false;
        other.AppWindow.Show(false);
        try
        {
            await WaitFor(() => target.IsLoaded, "The second window did not load");
            for (var move = 1; move <= 2; move++)
            {
                this._surface.Children.Remove(host);
                this._surface.Children.Add(host);
                Check(ElementLifetime.IsConnected(host), "A pending load was mistaken for a detach");
                if (move == 1)
                {
                    this._surface.UpdateLayout();
                }

                await WaitFor(() => host.IsLoaded, "The host did not reload");
                await ControlTestHelpers.WaitForLayoutAsync(this._surface);
                Check((attached, detached, refreshed) == (1, 0, move + 1), "A same-root move restarted subscriptions");
            }

            this._surface.Children.Remove(host);
            target.Children.Add(host);
            await WaitFor(() => host.IsLoaded, "The host did not move to the other window");
            await ControlTestHelpers.WaitForLayoutAsync(target);
            Check((attached, detached, refreshed) == (2, 1, 4), "Changing roots did not replace subscriptions once");

            target.Children.Remove(host);
            await WaitFor(() => detached == 2, "Removing the host did not release subscriptions");
            this._surface.Children.Add(host);
            await WaitFor(() => host.IsLoaded, "The host did not load after removal");
            Check((attached, detached, refreshed) == (3, 2, 5), "Reattachment did not restart subscriptions once");

            // Two removals can queue two Unloaded events before the intervening load completes.
            this._surface.Children.Remove(host);
            this._surface.Children.Add(host);
            this._surface.Children.Remove(host);
            await ControlTestHelpers.WaitForLayoutAsync(this._surface);
            Check((attached, detached, refreshed) == (3, 3, 5), "Repeated removal did not release subscriptions once");
        }
        finally
        {
            other.Close();
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    private async Task DetachedHostCanBeRetemplatedAndReattached(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.Session = session;
        for (var index = 0; index < 3; index++)
        {
            session.Show(new Notification { Title = "Stacked notification", Duration = null });
        }

        await WaitFor(
            () => FindChild<ToggleButton>(host, "PART_StackToggle")?.Visibility == Visibility.Visible,
            "The stacked notifications did not show a toggle");
        var oldStack = FindChild<Grid>(host, "PART_HostStack")!;
        host.Session = null;
        Check(oldStack.Visibility == Visibility.Collapsed, "The detached host left its previous stack visible");

        host.Style = (Style)this.Resources["TestHostStyle"];
        host.ApplyTemplate();
        await WaitFor(
            () => FindChild<Grid>(host, "PART_HostStack") is { } stack && !ReferenceEquals(stack, oldStack),
            "The replacement template did not apply");
        Check(
            FindChild<Grid>(host, "PART_HostStack")!.Visibility == Visibility.Collapsed,
            "The detached host showed a stack after its template changed");
        host.Session = session;
        await WaitFor(
            () => host.TemplateSettings.ActiveCount == 3
                  && FindChild<NotificationCard>(host) is not null
                  && FindChild<TextBlock>(host, "TestActiveCount")?.Text == host.TemplateSettings.CountText,
            "The replacement template did not show the count after reattachment");
    }

    private async Task DetachingUnloadedHostReleasesCards(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.Session = session;
        session.Show(
            new Notification
            {
                Title = "Notification on a cached page",
                Duration = null,
                Actions = new[] { new NotificationAction("Retry", _ => Task.CompletedTask) },
            });
        await WaitFor(
            () => host.TemplateSettings.ActiveCount == 1 && FindChild<NotificationCard>(host) is not null,
            "The host did not present its notification");

        this._surface.Children.Remove(host);
        await WaitFor(() => !host.IsLoaded, "The host did not unload");
        host.Session = null;

        Check(
            host.TemplateSettings.ActiveCount == 0 && FindChild<NotificationCard>(host) is null,
            "The unloaded host retained its old session's cards after detaching");
        Check(session.GetActive().Length == 1, "Detaching the host affected the externally owned session");
    }

    private async Task DetachingBeforeUnloadingReleasesCards(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.Session = session;
        session.Show(new Notification { Title = "Notification before navigation", Duration = null });
        await WaitFor(
            () => host.TemplateSettings.ActiveCount == 1 && FindChild<NotificationCard>(host) is not null,
            "The host did not present its notification");

        host.Session = null;
        this._surface.Children.Remove(host);

        Check(
            host.TemplateSettings.ActiveCount == 0 && FindChild<NotificationCard>(host) is null,
            "Detaching just before unloading retained the old session's cards");
        Check(session.GetActive().Length == 1, "Detaching the host affected the externally owned session");
    }

    private async Task TimedNotificationWaitsWhileHistoryIsOpen(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.Session = session;
        var handle = session.Show(
            new Notification
            {
                Title = "Timed notification with an action",
                Duration = TimeSpan.FromMilliseconds(400),
                Actions = new[] { new NotificationAction("Retry in history", _ => Task.CompletedTask) },
            });

        host.ShowHistory(this._history);
        var actionId = $"HistoryAction_{handle.Id:N}_0";
        Button? action = null;
        await WaitFor(
            () => FindPopupChild<ListView>(host, "PART_HistoryList") is { } history
                  && (action = Descendants<Button>(history)
                      .FirstOrDefault(button => AutomationProperties.GetAutomationId(button) == actionId)) is
                  { IsLoaded: true, IsEnabled: true }, "The history action did not become interactive");
        Check(action!.Focus(FocusState.Programmatic), "The history action did not take focus");

        await Task.Delay(TimeSpan.FromMilliseconds(1000));
        Check(FindPopupChild<ListView>(host, "PART_HistoryList") is not null, "The history flyout closed during review");
        Check(session.GetActive().Single().Id == handle.Id, "The timed notification expired during history review");
        Check(action.IsLoaded && action.IsEnabled, "The history action became unavailable during review");

        host.Position = NotificationPosition.TopLeft;
        await WaitFor(() => FindPopupChild<ListView>(host, "PART_HistoryList") is null, "The history flyout did not close");
        await WaitFor(() => session.GetActive().Length == 0, "The notification did not expire after history closed");
    }

    private async Task TimedNotificationResumesAfterReloadAtSameBounds(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.IsHitTestVisible = false;
        host.Session = session;
        session.Show(new Notification { Title = "Notification on a cached page", Duration = TimeSpan.FromSeconds(1) });
        NotificationCard? card = null;
        await WaitFor(
            () => (card = FindChild<NotificationCard>(host)) is { IsLoaded: true, ActualHeight: > 0 },
            "The host did not present its timed notification");

        this._surface.Children.Remove(host);
        await WaitFor(() => !host.IsLoaded, "The host did not unload");
        await Task.Delay(TimeSpan.FromMilliseconds(1100));
        Check(session.GetActive().Length == 1, "The notification expired while the host was unloaded");

        this._surface.Children.Add(host);
        await WaitFor(
            () => host.IsLoaded && ReferenceEquals(FindChild<NotificationCard>(host), card),
            "The host did not reuse the notification card at the same bounds");
        await WaitFor(() => session.GetActive().Length == 0, "The notification did not resume expiry after reloading");
    }

    private async Task DismissingLastNotificationRestoresPreviousFocus(NotificationHost host)
    {
        using var session = new NotificationSession();
        var editor = new TextBox
        {
            Header = "Editor", Width = 180, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
        };
        this._surface.Children.Insert(1, editor);
        try
        {
            host.Session = session;
            session.Show(new Notification { Title = "Dismiss with the keyboard", Duration = null });
            Button? dismiss = null;
            await WaitFor(
                () => (dismiss = FindChild<Button>(host, "PART_CloseButton")) is { IsLoaded: true } && editor.IsLoaded,
                "The editor or notification dismissal control did not load");
            editor.Focus(FocusState.Programmatic);
            Check(ReferenceEquals(FocusManager.GetFocusedElement(host.XamlRoot), editor), "The editor did not take focus");
            dismiss!.Focus(FocusState.Programmatic);
            Check(ReferenceEquals(FocusManager.GetFocusedElement(host.XamlRoot), dismiss), "The dismissal button did not take focus");

            var peer = FrameworkElementAutomationPeer.CreatePeerForElement(dismiss);
            Check(peer?.GetPattern(PatternInterface.Invoke) is IInvokeProvider, "The dismissal button is not invokable by automation");
            var invoke = (IInvokeProvider)peer!.GetPattern(PatternInterface.Invoke);
            await this.CheckDirectFocusTransfer(host, editor, invoke.Invoke);
            Check(host.TemplateSettings.ActiveCount == 0, "The notification did not close");
        }
        finally
        {
            this._surface.Children.Remove(editor);
        }
    }

    private async Task RemovingFocusedStackItemsTransfersFocusDirectly(NotificationHost host)
    {
        using var session = new NotificationSession();
        var editor = new TextBox { Header = "Editor", Width = 180, HorizontalAlignment = HorizontalAlignment.Left };
        this._surface.Children.Insert(1, editor);
        try
        {
            host.Session = session;
            host.IsExpanded = true;
            var items = Enumerable.Range(1, 4).Select(index => session.Show(new Notification { Title = $"Draft {index}", Duration = null }))
                .ToArray();
            await WaitForCardRender(
                host, () => editor.IsLoaded && Descendants<NotificationCard>(host).Count(card => card.IsLoaded) == 4,
                "The expanded stack did not load");
            var toggle = FindChild<ToggleButton>(host, "PART_StackToggle")!;
            Check(editor.Focus(FocusState.Programmatic), "The editor did not take focus");
            FocusDismiss("Draft 4");
            await this.CheckDirectFocusTransfer(host, toggle, items[3].Dismiss);
            await this.CheckDirectFocusTransfer(host, editor, items[2].Dismiss);
            FocusDismiss("Draft 2");
            await this.CheckDirectFocusTransfer(host, editor, items[1].Dismiss);
            FocusDismiss("Draft 1");
            await this.CheckDirectFocusTransfer(host, editor, () => host.Session = null);
        }
        finally
        {
            this._surface.Children.Remove(editor);
        }

        void FocusDismiss(string title)
        {
            var card = Descendants<NotificationCard>(host).Single(item => item.TemplateSettings.Title == title);
            Check(FindChild<Button>(card, "PART_CloseButton")!.Focus(FocusState.Programmatic), $"Could not focus {title}");
        }
    }

    private async Task CheckDirectFocusTransfer(NotificationHost host, Control target, Action change)
    {
        var diverted = false;
        this._surface.GettingFocus += TrackFocus;
        try
        {
            ControlTestTrace.Watch(target);
            ControlTestTrace.Record("change focused action");
            change();
            await WaitForCardRender(
                host, () => ReferenceEquals(FocusManager.GetFocusedElement(host.XamlRoot), target),
                "Focus did not reach the expected control");
            Check(!diverted, "Focus visited an unrelated control before reaching its target");
        }
        finally
        {
            this._surface.GettingFocus -= TrackFocus;
        }

        void TrackFocus(UIElement sender, GettingFocusEventArgs args)
        {
            ControlTestTrace.Record("focus transfer", ReferenceEquals(args.NewFocusedElement, target) ? "target" : "other");
            diverted |= !ReferenceEquals(args.NewFocusedElement, target);
        }
    }

    private static void Check(bool condition, string message, [CallerArgumentExpression(nameof(condition))] string? expression = null)
    {
        ControlTestTrace.Check(condition, message, expression);
    }

    private static async Task<HyperlinkButton> WaitForCardAction(NotificationHost host, Guid id, string label)
    {
        var actionId = $"NotificationAction_{id:N}_0";
        HyperlinkButton? button = null;
        await WaitFor(
            () => (button = Descendants<HyperlinkButton>(host)
                      .SingleOrDefault(candidate => AutomationProperties.GetAutomationId(candidate) == actionId)) is
                  { IsLoaded: true, IsEnabled: true, ActualHeight: > 0 }
                  && Equals(button.Content, label), $"The '{label}' action did not become interactive");
        return button!;
    }

    private static async Task WaitFor(Func<bool> ready, string message, [CallerArgumentExpression(nameof(ready))] string? expression = null)
    {
        ControlTestTrace.Record("wait", expression);
        try
        {
            for (var attempt = 0; attempt < 100; attempt++)
            {
                if (ready())
                {
                    ControlTestTrace.Record("ready");
                    return;
                }

                await Task.Delay(TimeSpan.FromMilliseconds(20));
            }

            throw new TimeoutException(message);
        }
        catch (Exception error)
        {
            ControlTestTrace.Fail(error.Message);
            throw;
        }
    }

    private static T? FindPopupChild<T>(NotificationHost host, string? name = null)
        where T : FrameworkElement
    {
        return VisualTreeHelper.GetOpenPopupsForXamlRoot(host.XamlRoot)
            .SelectMany(popup => popup.Child is { } child ? Descendants<T>(child).Prepend(child as T).OfType<T>() : [])
            .FirstOrDefault(element => name is null || element.Name == name);
    }

    private static T? FindChild<T>(DependencyObject root, string? name = null)
        where T : FrameworkElement
    {
        return Descendants<T>(root).FirstOrDefault(element => name is null || element.Name == name);
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject root)
        where T : FrameworkElement
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is T match)
            {
                yield return match;
            }

            foreach (var descendant in Descendants<T>(child))
            {
                yield return descendant;
            }
        }
    }

    private sealed partial class WarningStyleSelector(Style warningStyle) : StyleSelector
    {
        protected override Style SelectStyleCore(object item, DependencyObject container)
        {
            return item is Notification { Severity: NotificationSeverity.Warning } && container is NotificationCard ? warningStyle : null!;
        }
    }

    private sealed class TestPublisher : INotificationService
    {
        public NotificationHandle Show(Notification notification)
        {
            return new TestHandle(notification);
        }
    }

    private sealed class TestHandle(Notification notification) : NotificationHandle(Guid.NewGuid())
    {
        public Notification? Current { get; private set; } = notification;

        public override void Update(Notification value)
        {
            this.Current = value;
        }

        public override void Dismiss()
        {
            this.Current = null;
        }
    }

    private sealed class TestStrings : IStringResourceLoader
    {
        public string Language { get; set; } = "First";

        public string? GetString(string catalogName, string key)
        {
            return catalogName == "JPSoftworks.DesktopToolkit.Notifications"
                   && key is "HistoryEmpty" or "HistoryActive" or "Progress" or "ExpandStack" or "DismissNotification"
                ? $"{this.Language} {key}"
                : null;
        }
    }
}
