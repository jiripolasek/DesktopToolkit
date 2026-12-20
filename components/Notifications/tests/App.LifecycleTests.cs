// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Notifications;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;

namespace JPSoftworks.DesktopToolkit.Controls.NotificationsControlTests;

public sealed partial class App
{
    [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(StackPanel))]
    private async Task HistoryRowsBindToLiveEntries(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.Session = session;
        host.HistoryItemTemplate = (DataTemplate)this.Resources["TestHistoryRow"];
        var handle = session.Show(
            new Notification
            {
                Title = "Uploading",
                IconKey = "Cloud",
                Duration = null,
                Actions = new[] { new NotificationAction("Retry", _ => Task.CompletedTask) },
            });
        host.ShowHistory(this._history);
        await WaitFor(
            () => FindPopupChild<TextBlock>(host, "RowTitle")?.Text == "Uploading"
                  && FindPopupChild<TextBlock>(host, "RowIcon")?.Text == "Cloud",
            "The history template needed named parts or did not receive its entry");
        var actions = FindPopupChild<StackPanel>(host, "PART_HistoryActions")!;
        var label = FindPopupChild<TextBlock>(host, "CustomActionLabel")!;
        Check(actions.Children.Count == 2 && ReferenceEquals(actions.Children[0], label), "Generated actions displaced template content");
        var title = FindPopupChild<TextBlock>(host, "RowTitle")!;
        var status = FindPopupChild<TextBlock>(host, "RowStatus")!;
        var entry = (NotificationHistoryEntry)title.DataContext;
        Check(
            entry.Id == handle.Id && entry.IsActive && entry.CloseReason is null && entry.Severity == NotificationSeverity.Informational,
            "Unexpected active row data");
        handle.Update(new Notification { Title = "Failed", IconKey = "Offline", Severity = NotificationSeverity.Error, Duration = null });
        await WaitFor(
            () => title.Text == "Failed"
                  && FindPopupChild<TextBlock>(host, "RowIcon")?.Text == "Offline"
                  && entry.Severity == NotificationSeverity.Error, "The history row did not track a replacement");
        Check(
            actions.Children.Count == 1 && ReferenceEquals(actions.Children[0], label),
            "Updating history removed template content or retained an obsolete action");
        var activeStatus = status.Text;
        handle.Dismiss();
        await WaitFor(
            () => !entry.IsActive
                  && entry.CloseReason == NotificationCloseReason.Dismissed
                  && status.Text == entry.DisplayTitle
                  && status.Text != activeStatus, "The open history row did not reflect closure");
        Check(ReferenceEquals(title.DataContext, entry), "The host replaced the row data context");
    }

    private async Task BoundPresentationInputsAndTemplateSettings(NotificationHost host)
    {
        using var session = new NotificationSession();
        var source = new Button { IsEnabled = false, Tag = this._history };
        host.SetBinding(
            NotificationHost.IsWindowActiveProperty,
            new Binding { Source = source, Path = new PropertyPath(nameof(Button.IsEnabled)), Mode = BindingMode.OneWay, });
        host.SetBinding(
            NotificationHost.ShadowReceiverProperty,
            new Binding { Source = source, Path = new PropertyPath(nameof(Button.Tag)), Mode = BindingMode.OneWay, });
        await WaitFor(
            () => !host.IsWindowActive && ReferenceEquals(host.ShadowReceiver, this._history), "Bindings did not set the host inputs");
        Check(ReferenceEquals(host.Strings, NotificationStrings.Default), "The default strings were null");
        host.Session = session;
        host.IsHitTestVisible = false;
        var handle = session.Show(new Notification { Title = "Draft", Duration = TimeSpan.FromMilliseconds(200) });
        await WaitFor(
            () => host.TemplateSettings.ActiveCount == 1 && FindChild<NotificationCard>(host) is { IsLoaded: true },
            "The inactive host did not present a card");
        var card = FindChild<NotificationCard>(host)!;
        var settings = card.TemplateSettings;
        Check(settings.Severity == NotificationSeverity.Informational && settings.Title == "Draft", "Wrong initial template values");
        handle.Update(new Notification { Title = "Saved", Message = "Copy", Duration = TimeSpan.FromMilliseconds(200) });
        await WaitFor(
            () => settings.Title == "Saved"
                  && FindChild<TextBlock>(card, "PART_HeaderTitle")?.Text == "Saved"
                  && FindChild<TextBlock>(card, "BodyText")?.Visibility == Visibility.Visible,
            "An existing template did not refresh its title and body");
        await Task.Delay(600);
        Check(session.GetActive().Length == 1, "The inactive window let the notification expire");
        source.Tag = null;
        source.IsEnabled = true;
        await WaitFor(
            () => host.IsWindowActive && host.ShadowReceiver is null && host.TemplateSettings.ActiveCount == 0,
            "Reactivating the bound host did not resume expiry");
    }

    private static async Task ExpansionPreservesBindings(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.IsHitTestVisible = false;
        var source = new Button { IsEnabled = false };
        host.SetBinding(
            NotificationHost.IsExpandedProperty,
            new Binding { Source = source, Path = new PropertyPath(nameof(Button.IsEnabled)), Mode = BindingMode.OneWay, });
        host.Session = session;
        session.Show(new Notification { Title = "First", Duration = null });
        session.Show(new Notification { Title = "Second", Duration = null });
        await WaitFor(() => Descendants<NotificationCard>(host).Count() == 2, "Two messages did not load");
        Check(
            host.GetBindingExpression(NotificationHost.IsExpandedProperty) is not null,
            "Attaching or showing two entries removed the binding");
        var third = session.Show(new Notification { Title = "Third", Duration = null });
        await WaitFor(() => Descendants<NotificationCard>(host).Count() == 1, "The stack did not collapse");
        var peek = FindChild<Button>(host, "PART_PeekExpand")!;
        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(peek)!;
        ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)).Invoke();
        await WaitFor(() => Descendants<NotificationCard>(host).Count() == 3, "The user could not expand a one-way bound stack");
        Check(
            !source.IsEnabled && host.GetBindingExpression(NotificationHost.IsExpandedProperty) is not null,
            "Expanding the stack overwrote its one-way binding");
        source.IsEnabled = true;
        source.IsEnabled = false;
        await WaitFor(() => Descendants<NotificationCard>(host).Count() == 1, "The binding did not regain control after user expansion");
        source.IsEnabled = true;
        await WaitFor(() => Descendants<NotificationCard>(host).Count() == 3, "Bound expansion did not show all cards");
        third.Dismiss();
        await WaitFor(() => Descendants<NotificationCard>(host).Count() == 2, "The third card did not close");
        session.DismissAll();
        session.Show(new Notification { Title = "Transient", Duration = TimeSpan.FromMilliseconds(200) });
        await WaitFor(() => session.GetActive().Length == 0, "A bound expansion request paused expiry without a stack");
        Check(
            host.IsExpanded && host.GetBindingExpression(NotificationHost.IsExpandedProperty) is not null,
            "Collapsing a short stack removed the expansion request");

        host.SetBinding(
            NotificationHost.IsExpandedProperty,
            new Binding { Source = source, Path = new PropertyPath(nameof(Button.IsEnabled)), Mode = BindingMode.TwoWay, });
        host.Session = null;
        await WaitFor(() => !source.IsEnabled && !host.IsExpanded, "Detaching did not reset a two-way expansion binding");
        Check(host.GetBindingExpression(NotificationHost.IsExpandedProperty) is not null, "Detaching removed a two-way binding");
    }

    private async Task CompiledExpansionPreservesRequest(NotificationHost unused)
    {
        using var session = new NotificationSession();
        var page = new ExpansionBindingPage();
        var host = page.Host;
        this._surface.Children.Add(page);
        try
        {
            await WaitFor(() => host.IsLoaded, "The compiled binding page did not load");
            host.Session = session;
            session.Show(new Notification { Title = "First", Duration = null });
            await WaitForCardRender(host, () => host.TemplateSettings.ActiveCount == 1, "The first item did not load");
            Check(page.Source.IsOn && host.IsExpanded, "A short stack discarded the compiled expansion request");
            session.Show(new Notification { Title = "Second", Duration = null });
            var third = session.Show(new Notification { Title = "Third", Duration = null });
            await WaitFor(() => Descendants<NotificationCard>(host).Count() == 3, "The compiled request did not expand the stack");
            third.Dismiss();
            await WaitFor(() => Descendants<NotificationCard>(host).Count() == 2, "The short stack did not return");
            session.Show(new Notification { Title = "Fourth", Duration = null });
            await WaitFor(
                () => Descendants<NotificationCard>(host).Count() == 3, "The compiled request did not survive automatic collapse");
            page.Source.IsOn = false;
            await WaitFor(() => Descendants<NotificationCard>(host).Count() == 1, "The compiled source could not collapse the stack");
            page.Source.IsOn = true;
            await WaitFor(() => Descendants<NotificationCard>(host).Count() == 3, "The compiled source could not expand the stack");
            host.Session = null;
            host.Session = session;
            await WaitForCardRender(
                host, () => host.IsExpanded && Descendants<NotificationCard>(host).Count() == 3,
                "Reattaching the session discarded the compiled request");
        }
        finally
        {
            host.Session = null;
            this._surface.Children.Remove(page);
        }
    }

    private static async Task ExpansionOverrideEndsWithBinding(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.IsHitTestVisible = false;
        host.Session = session;
        BindCollapsed();
        for (var index = 0; index < 3; index++)
        {
            session.Show(new Notification { Title = $"Draft {index}", Duration = null });
        }

        await WaitForCardRender(host, () => Descendants<NotificationCard>(host).Count() == 1, "The stack did not collapse");
        var peek = FindChild<Button>(host, "PART_PeekExpand")!;
        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(peek)!;
        var invoke = (IInvokeProvider)peer.GetPattern(PatternInterface.Invoke);
        invoke.Invoke();
        await WaitFor(() => Descendants<NotificationCard>(host).Count() == 3, "Local expansion failed");
        BindCollapsed();
        await WaitFor(() => Descendants<NotificationCard>(host).Count() == 1, "A replacement binding inherited a local override");
        invoke.Invoke();
        await WaitFor(() => Descendants<NotificationCard>(host).Count() == 3, "The new binding prevented local expansion");
        host.ClearValue(NotificationHost.IsExpandedProperty);
        await WaitFor(
            () => !host.IsExpanded && Descendants<NotificationCard>(host).Count() == 1, "Clearing a binding left the stack expanded");
        var timed = session.Show(new Notification { Title = "Timed", Duration = TimeSpan.FromMilliseconds(200) });
        await WaitFor(
            () => session.GetHistory().Any(item => item.Id == timed.Id && item.CloseReason == NotificationCloseReason.Expired),
            "The stale override paused expiry");
        invoke.Invoke();
        await WaitFor(() => host.IsExpanded && Descendants<NotificationCard>(host).Count() == 3, "Unbound expansion failed");
        session.Dismiss(session.GetActive()[0].Id);
        await WaitFor(() => !host.IsExpanded && host.TemplateSettings.ActiveCount == 2, "Unbound user expansion did not reset");

        void BindCollapsed()
        {
            host.SetBinding(
                NotificationHost.IsExpandedProperty,
                new Binding
                {
                    Source = new Button { IsEnabled = false },
                    Path = new PropertyPath(nameof(Button.IsEnabled)),
                    Mode = BindingMode.OneWay,
                });
        }
    }

    private static async Task ExpandedStackAnnouncesArrivalsAndFailures(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.Session = session;
        host.Strings = new NotificationStrings { ActionFailedMessage = "Try the upload again" };
        var retryResult = new TaskCompletionSource();
        var retry = new NotificationAction("Retry", _ => retryResult.Task);
        var upload = session.Show(new Notification { Title = "Queued upload", Duration = null, Actions = new[] { retry } });
        session.Show(new Notification { Title = "Earlier draft", Duration = null });
        session.Show(new Notification { Title = "Latest draft", Duration = null });
        await WaitForCardRender(
            host,
            () => FindChild<NotificationCard>(host) is { IsLoaded: true, TemplateSettings.Title: "Latest draft" }
                  && FindChild<Button>(host, "PART_CloseButton") is { IsLoaded: true, ActualHeight: > 0 },
            "The collapsed stack did not load");

        Check(FindChild<Button>(host, "PART_CloseButton")!.Focus(FocusState.Programmatic), "The front card did not take focus");
        session.Show(new Notification { Title = "Upload failed", Severity = NotificationSeverity.Error, Duration = null });
        await WaitFor(() => host.TemplateSettings.ActiveCount == 4, "The new error did not reach the collapsed stack");
        Check(
            Descendants<NotificationCard>(host).Single().TemplateSettings.Title == "Latest draft",
            "The new error displaced the focused front card");

        host.IsExpanded = true;
        await WaitForCardRender(
            host,
            () => Descendants<NotificationCard>(host).Count(card => card.IsLoaded) == 4
                  && Descendants<NotificationCard>(host).Any(card => card.TemplateSettings.Title == "Upload failed"
                                                                     && FrameworkElementAutomationPeer.FromElement(card) is not null),
            "The deferred error did not reach its notification peer on expansion");
        var original = Descendants<NotificationCard>(host).Single(card => card.TemplateSettings.Title == "Queued upload");
        session.Show(new Notification { Title = "Sync interrupted", Severity = NotificationSeverity.Error, Duration = null });
        await WaitForCardRender(
            host,
            () => Descendants<NotificationCard>(host).Any(card =>
                card is { IsLoaded: true, TemplateSettings.Title: "Sync interrupted" }
                && FrameworkElementAutomationPeer.FromElement(card) is not null),
            "The expanded arrival did not create its notification peer");

        for (var attempt = 0; attempt < 2; attempt++)
        {
            retryResult = new TaskCompletionSource();
            var running = session.InvokeActionAsync(upload.Id, retry);
            await WaitFor(() => original.TemplateSettings.IsActionRunning, "The retry did not start");
            retryResult.SetException(new IOException("Offline"));
            try
            {
                await running;
            }
            catch (IOException)
            {
            }

            await WaitFor(
                () => !original.TemplateSettings.IsActionRunning
                      && original.TemplateSettings.Message == "Try the upload again"
                      && FrameworkElementAutomationPeer.FromElement(original) is not null,
                "The expanded action failure did not reach its notification peer");
        }

        Check(
            host.IsExpanded && original.TemplateSettings.Severity == NotificationSeverity.Error,
            "An announcement collapsed the stack or lost its error state");
        host.IsExpanded = false;
        await WaitFor(() => Descendants<NotificationCard>(host).Count() == 1, "The stack did not collapse");
        host.IsExpanded = true;
        await WaitForCardRender(
            host, () => Descendants<NotificationCard>(host).Count(card => card.IsLoaded) == 5, "The unchanged stack did not reopen");
    }

    private static async Task InitialBacklogAnnouncesChangesOnExpansion(NotificationHost host)
    {
        using var session = new NotificationSession();
        var job = session.ShowProgress(new Notification { Title = "Pending transfer" });
        session.Show(new Notification { Title = "Initial notes", Duration = null });
        session.Show(new Notification { Title = "Pinned draft", Duration = null });
        host.Session = session;
        await WaitForCardRender(
            host, () => FindChild<Button>(host, "PART_CloseButton") is { IsLoaded: true, ActualHeight: > 0 },
            "The initial stack did not load");
        Check(FindChild<Button>(host, "PART_CloseButton")!.Focus(FocusState.Programmatic), "Could not hold the initial stack");
        job.Update(new Notification { Title = "Transfer failed", Severity = NotificationSeverity.Error, Duration = null });
        await WaitForCardRender(host, () => host.TemplateSettings.ActiveCount == 3, "The replacement changed the active count");
        Check(
            Descendants<NotificationCard>(host).Single().TemplateSettings.Title == "Pinned draft",
            "The replacement displaced the focused card");
        host.IsExpanded = true;
        await WaitForCardRender(
            host,
            () => Descendants<NotificationCard>(host).Any(card => card is { IsLoaded: true, TemplateSettings.Title: "Transfer failed" }),
            "The updated backlog did not appear");
        host.IsExpanded = false;
        await WaitFor(() => Descendants<NotificationCard>(host).Count() == 1, "The initial stack did not collapse");
        host.IsExpanded = true;
        await WaitForCardRender(
            host, () => Descendants<NotificationCard>(host).Count(card => card.IsLoaded) == 3, "The updated backlog did not reappear");
    }

    private async Task HiddenHostDefersAnnouncements(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.Session = session;
        var item = session.Show(new Notification { Title = "Visible draft", Duration = null });
        await WaitForCardRender(host, () => FindChild<NotificationCard>(host) is { IsLoaded: true }, "The visible draft did not load");
        var card = FindChild<NotificationCard>(host)!;
        host.Visibility = Visibility.Collapsed;
        await ReplaceWhileHidden("Superseded while hidden");
        await ReplaceWhileHidden("Visible after restore");
        host.Visibility = Visibility.Visible;
        await WaitForCardRender(host, () => card.ActualHeight > 0, "Restoring the host did not show the card");
        this._surface.Visibility = Visibility.Collapsed;
        try
        {
            await ReplaceWhileHidden("Superseded under parent");
            await ReplaceWhileHidden("Visible after parent restore");
        }
        finally
        {
            this._surface.Visibility = Visibility.Visible;
        }

        await WaitForCardRender(host, () => card.ActualHeight > 0, "Restoring the parent did not show the card");

        async Task ReplaceWhileHidden(string title)
        {
            item.Update(new Notification { Title = title, Severity = NotificationSeverity.Error, Duration = null });
            await WaitForCardRender(host, () => card.TemplateSettings.Title == title, "The hidden card did not receive the update");
        }
    }

    private static async Task RestoringCollapsedCardsDoesNotRepeatAnnouncements(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.IsHitTestVisible = false;
        host.Session = session;
        session.Show(new Notification { Title = "Retained draft A", Duration = null });
        session.Show(new Notification { Title = "Retained draft B", Duration = null });
        await WaitForCardRender(
            host,
            () => Descendants<NotificationCard>(host)
                      .Count(card => card.IsLoaded && FrameworkElementAutomationPeer.FromElement(card) is not null)
                  == 2, "The initial cards did not load");
        var third = session.Show(new Notification { Title = "Covering draft", Duration = null });
        await WaitForCardRender(
            host,
            () => FindChild<NotificationCard>(host) is { IsLoaded: true, TemplateSettings.Title: "Covering draft" } card
                  && FrameworkElementAutomationPeer.FromElement(card) is not null, "The third card did not cover the stack");
        third.Dismiss();
        await WaitForCardRender(
            host, () => Descendants<NotificationCard>(host).Count(card => card.IsLoaded) == 2, "The original cards did not return");
        session.Show(new Notification { Title = "Next draft", Duration = null });
        await WaitForCardRender(
            host,
            () => FindChild<NotificationCard>(host) is { IsLoaded: true, TemplateSettings.Title: "Next draft" } card
                  && FrameworkElementAutomationPeer.FromElement(card) is not null, "The host stopped announcing arrivals");
    }

    private static async Task WaitForCardRender(NotificationHost host, Func<bool> ready, string message)
    {
        await WaitFor(ready, message);
        // A peer can exist before the render queued by Loaded raises the notification.
        var rendered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Check(
            host.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => rendered.SetResult()), "Could not wait for the card render");
        await rendered.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    private static async Task HostReportsFailuresAfterReplacementOrDismissal(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.Session = session;
        foreach (var replace in new[] { true, false })
        {
            var pending = new TaskCompletionSource();
            var action = new NotificationAction("Stop export", _ => pending.Task);
            var reported = new TaskCompletionSource<NotificationActionFailedEventArgs>();
            var handle = session.Show(new Notification { Title = "Running", Duration = null, Actions = new[] { action } });
            host.ActionFailed += OnFailed;
            try
            {
                var button = await WaitForCardAction(host, handle.Id, action.Label);
                var peer = FrameworkElementAutomationPeer.CreatePeerForElement(button);
                ((IInvokeProvider)peer!.GetPattern(PatternInterface.Invoke)).Invoke();
                await WaitFor(() => session.GetActive().Single().IsActionRunning, "The host did not start the action");
                if (replace)
                {
                    handle.Update(new Notification { Title = "Stopped", Duration = null });
                }
                else
                {
                    handle.Dismiss();
                }

                var error = new IOException("Late failure");
                pending.SetException(error);
                var failure = await reported.Task.WaitAsync(TimeSpan.FromSeconds(5));
                Check(
                    failure.NotificationId == handle.Id
                    && ReferenceEquals(failure.Action, action)
                    && ReferenceEquals(failure.Exception, error), "The host lost the original callback failure");
                var snapshot = session.GetSnapshot();
                Check(
                    replace
                        ? snapshot.Active.Single() is { Content.Title: "Stopped", ActionFailed: false, IsActionRunning: false }
                        : snapshot.Active.Count == 0 && !snapshot.History.Last().ActionFailed,
                    "A stale failure marked the replacement or closed entry as failed");
            }
            finally
            {
                host.ActionFailed -= OnFailed;
                handle.Dismiss();
            }

            void OnFailed(object? sender, NotificationActionFailedEventArgs args)
            {
                reported.TrySetResult(args);
            }
        }
    }

    private static async Task SnapshotSeparatesActiveAndClosedEntries(NotificationHost host)
    {
        using var session = new NotificationSession();
        var action = new NotificationAction("Retry", _ => Task.CompletedTask);
        var notice = new Notification { Title = "Sync", Actions = new[] { action } };
        var first = session.Show(notice);
        var second = session.Show(notice);
        var before = session.GetSnapshot();
        var (id, content, running) = before.Active.First();
        var (label, callback) = content.Actions.Single();
        Check(
            id == first.Id && !running && label == "Retry" && callback == action.ExecuteAsync && action.DismissOnSuccess,
            "The original snapshot or action contract changed");

        var changes = new List<NotificationSessionSnapshot>();
        session.Changed += (_, _) => changes.Add(session.GetSnapshot());
        await session.InvokeActionAsync(second.Id);
        Check(
            changes.Count == 2 && changes[0].Active.Last().IsActionRunning && changes[0].History.Count == 0,
            "An observer missed the running action");
        var after = changes[1];
        var (closedId, archived) = after.History.Single();
        Check(
            after.Active.Single().Id == first.Id
            && closedId == second.Id
            && archived.Actions.Count == 0
            && after.History.Single().CloseReason == NotificationCloseReason.ActionSucceeded,
            "The session did not move the completed action to history in one change");
        Check(
            before.Active.Count == 2 && before.History.Count == 0 && !before.Active.Last().IsActionRunning,
            "The previous snapshot changed after the action ran");
        Check(
            before.Active is IList<NotificationSnapshot> { IsReadOnly: true }
            && after.History is IList<NotificationHistoryItem> { IsReadOnly: true }, "A caller can overwrite the captured entries");

        session.DismissAll();
        first.Dismiss();
        session.DismissAll();
        Check(
            changes.Count == 3 && changes[2].History.Last().CloseReason == NotificationCloseReason.Dismissed,
            "Repeated dismissal changed history or emitted a spurious change");
        session.Dispose();
        Check(
            changes.Last() is { Active.Count: 0, History.Count: 0, OmittedCount: 0 } && after.History.Count == 1,
            "Disposal did not publish an empty state or invalidated an existing snapshot");
    }

    private static Task SnapshotTracksEvictionAndHistoryLimits(NotificationHost host)
    {
        using var session = new NotificationSession();
        var notice = new Notification { Title = "Export", Key = "export" };
        var first = session.Show(notice);
        var replacement = session.Show(notice with { Title = "Exported" });
        Check(first.Id == replacement.Id && session.GetSnapshot().History.Count == 0, "A replacement was treated as closure");
        for (var index = 0; index < NotificationSession.Capacity; index++)
        {
            session.Show(new Notification { Title = "Report" });
        }

        var evicted = session.GetSnapshot();
        Check(
            evicted.History.Single() is { CloseReason: NotificationCloseReason.Evicted, Content.Title: "Exported" }
            && evicted.Active.All(item => item.Id != first.Id), "Eviction lost the latest revision or its reason");
        session.DismissAll();
        var full = session.GetSnapshot();
        session.ClearHistory();
        Check(
            full.History.Count == NotificationSession.Capacity
            && full.OmittedCount == 1
            && full.History.All(item => item.CloseReason == NotificationCloseReason.Dismissed)
            && session.GetSnapshot() is { History.Count: 0, OmittedCount: 0 },
            "Clearing history changed the captured entries or their omitted count");
        return Task.CompletedTask;
    }

    private static async Task RepeatableActionResumesVisibleTimeAndProgress(NotificationHost host)
    {
        using var session = new NotificationSession();
        var completion = new TaskCompletionSource();
        var calls = 0;
        var action = new NotificationAction(
            "Copy", _ =>
            {
                calls++;
                return completion.Task;
            }) { DismissOnSuccess = false };
        var notice = new Notification { Title = "Report", Duration = TimeSpan.FromSeconds(5), Actions = new[] { action } };
        var handle = session.Show(notice);
        session.Advance(TimeSpan.FromSeconds(3), new[] { handle.Id });
        var running = session.InvokeActionAsync(handle.Id);
        await session.InvokeActionAsync(handle.Id);
        session.Advance(TimeSpan.FromDays(1), new[] { handle.Id });
        Check(calls == 1 && session.GetActive().Single().IsActionRunning, "The running action reentered or expired");
        completion.SetResult();
        await running;
        await session.InvokeActionAsync(handle.Id);
        session.Advance(TimeSpan.FromSeconds(1), new[] { handle.Id });
        Check(
            calls == 2 && session.GetSnapshot() is { Active.Count: 1, History.Count: 0 },
            "An action could not be repeated or used up its remaining lifetime");
        session.Advance(TimeSpan.FromSeconds(1), new[] { handle.Id });
        Check(session.GetHistory().Single().CloseReason == NotificationCloseReason.Expired, "The action reset expiry");

        completion = new TaskCompletionSource();
        var progressHandle = session.ShowProgress(notice);
        var reporter = progressHandle.Progress;
        running = session.InvokeActionAsync(progressHandle.Id);
        reporter.Report(new(0.4));
        completion.SetResult();
        await running;
        Check(session.GetActive().Single().Content.Progress?.Value == 0.4, "Success undid a concurrent report");
        reporter.Report(new(0.9));
        Check(session.GetActive().Single() is { IsActionRunning: false, Content.Progress.Value: 0.9 }, "Success retired the reporter");
    }

    private static async Task RetryClearsFailureBeforeDismissalOrExpiry(NotificationHost host)
    {
        foreach (var dismiss in new[] { false, true })
        {
            using var session = new NotificationSession();
            var attempts = 0;
            var action = new NotificationAction("Retry", _ => ++attempts < 3 ? throw new IOException() : Task.CompletedTask)
            {
                DismissOnSuccess = dismiss,
            };
            var details = new NotificationAction("Details", _ => Task.CompletedTask) { DismissOnSuccess = false };
            var duration = TimeSpan.FromSeconds(5);
            var handle = session.Show(
                new Notification
                {
                    Title = "Sync",
                    Message = "Draft",
                    Severity = NotificationSeverity.Warning,
                    Duration = duration,
                    Actions = new[] { action, details },
                });
            session.Advance(TimeSpan.FromSeconds(4), new[] { handle.Id });
            for (var index = 0; index < 2; index++)
            {
                try
                {
                    await session.InvokeActionAsync(handle.Id);
                    throw new InvalidOperationException("The failing action did not propagate its exception");
                }
                catch (IOException)
                {
                }

                session.Advance(duration, new[] { handle.Id });
                Check(
                    session.GetActive().Single() is { ActionFailed: true, Content.Duration: null, IsActionRunning: false },
                    "The failure was not available for retry");
            }

            await session.InvokeActionAsync(handle.Id, details);
            Check(
                session.GetActive().Single() is { ActionFailed: true, Content.Severity: NotificationSeverity.Error },
                "Opening details cleared an unrelated action failure");
            await session.InvokeActionAsync(handle.Id, action);
            if (!dismiss)
            {
                Check(
                    session.GetActive().Single() is { ActionFailed: false, Content.Severity: NotificationSeverity.Warning },
                    "The successful action kept the failure state");
                session.Advance(TimeSpan.FromSeconds(1), new[] { handle.Id });
            }

            var item = session.GetHistory().Single();
            Check(
                !item.ActionFailed
                && item.Content.Severity == NotificationSeverity.Warning
                && item.Content.Message == "Draft"
                && item.Content.Duration == duration
                && item.Content.Actions.Count == 0
                && item.CloseReason == (dismiss ? NotificationCloseReason.ActionSucceeded : NotificationCloseReason.Expired),
                "A successful retry archived stale failure feedback or lost its original lifetime");
        }
    }

    private static async Task ReplacingDuringAnActionProtectsTheNewRevision(NotificationHost host)
    {
        foreach (var fail in new[] { false, true })
        {
            using var session = new NotificationSession();
            var completion = new TaskCompletionSource();
            var action = new NotificationAction("Retry", _ => completion.Task);
            var handle = session.Show(new Notification { Title = "Old", Key = "sync", Actions = new[] { action } });
            var running = session.InvokeActionAsync(handle.Id);
            var reporter = session.ShowProgress(new Notification { Title = "New", Key = "sync" }).Progress;
            Check(session.GetActive().Single().IsActionRunning, "Replacement unlocked the running action");
            if (fail)
            {
                completion.SetException(new IOException());
            }
            else
            {
                completion.SetResult();
            }

            try
            {
                await running;
            }
            catch (IOException) when (fail)
            {
            }

            reporter.Report(new(0.8));
            var current = session.GetSnapshot();
            Check(
                current.History.Count == 0
                && current.Active.Single() is
                    { Content.Title: "New", Content.Progress.Value: 0.8, IsActionRunning: false, ActionFailed: false },
                "An earlier action changed the replacement or retired its reporter");
        }
    }

    private async Task RepeatableActionWorksOnCardAndInHistory(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.Session = session;
        var calls = 0;
        var action = new NotificationAction(
            "Copy", _ =>
            {
                calls++;
                return Task.CompletedTask;
            }) { DismissOnSuccess = false };
        var handle = session.Show(new Notification { Title = "Draft", Duration = null, Actions = new[] { action } });
        Invoke(await WaitForCardAction(host, handle.Id, action.Label));
        await WaitFor(() => calls == 1 && host.TemplateSettings.ActiveCount == 1, "The card action did not run");
        host.ShowHistory(this._history);
        Button? button = null;
        await WaitFor(
            () => FindPopupChild<ListView>(host, "PART_HistoryList") is { } history
                  && (button = Descendants<Button>(history).FirstOrDefault(candidate =>
                      AutomationProperties.GetAutomationId(candidate) == $"HistoryAction_{handle.Id:N}_0")) is
                  { IsLoaded: true, IsEnabled: true }, "The repeated action was unavailable in history");
        Invoke(button!);
        await WaitFor(() => calls == 2, "The history action did not run");
        handle.Dismiss();
        await WaitFor(
            () => FindPopupChild<Button>(host, "PART_HistoryClear") is { IsEnabled: true }
                  && !button!.IsLoaded
                  && host.TemplateSettings.ActiveCount == 0, "History closed on a repeatable action or kept its button after dismissal");
        Check(session.GetHistory().Single().CloseReason == NotificationCloseReason.Dismissed, "The history action dismissed the card");

        static void Invoke(ButtonBase button)
        {
            var peer = FrameworkElementAutomationPeer.CreatePeerForElement(button);
            ((IInvokeProvider)peer!.GetPattern(PatternInterface.Invoke)).Invoke();
        }
    }
}
