// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Notifications;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.NotificationsControlTests;

public sealed partial class App
{
    private static async Task ProgressIsScopedToThePublication(NotificationHost host)
    {
        using var session = new NotificationSession();
        var action = new NotificationAction("Retry", _ => Task.CompletedTask);
        var notice = new Notification { Title = "Export", Key = "export", Message = "Reports", Actions = new[] { action } };
        INotificationProgressService publisher = session;
        var first = publisher.ShowProgress(notice);
        var reporter = first.Progress;
        Check(session.GetActive().Single().Content.Progress == NotificationProgress.Indeterminate, "Missing initial progress");
        var changes = 0;
        session.Changed += (_, _) => Interlocked.Increment(ref changes);
        await Task.Run(() => reporter.Report(new(0.5)));
        reporter.Report(new(0.5));
        var active = session.GetActive().Single();
        Check(
            active.Id == first.Id
            && active.Content.Progress?.Value == 0.5
            && active.Content.Message == "Reports"
            && ReferenceEquals(active.Content.Actions.Single(), action)
            && changes == 1, "A report replaced content or raised a duplicate event");

        var done = notice with { Title = "Exported", Actions = [] };
        session.Show(done);
        await Task.Run(() => reporter.Report(new(0.9)));
        Check(
            session.GetActive().Single().Content is { Title: "Exported", Progress: null } && changes == 2,
            "An old reporter overwrote the result");
        var next = session.ShowProgress(notice with { Progress = new(0.1) });
        var current = next.Progress;
        reporter.Report(new(1));
        Check(
            next.Id == first.Id && session.GetActive().Single().Content.Progress?.Value == 0.1, "Reusing the key revived an old reporter");
        current.Report(new(1));
        session.Advance(TimeSpan.FromMinutes(1), new[] { next.Id });
        Check(session.GetActive().Single().Content.Progress?.Value == 1, "A full progress bar completed or expired the notification");
        first.Update(done);
        current.Report(NotificationProgress.Indeterminate);
        Check(session.GetActive().Single().Content.Progress is null, "A full update left a reporter active");
    }

    private static Task ProgressIgnoresClosedAndReplacedEntries(NotificationHost host)
    {
        using var session = new NotificationSession();
        var notice = new Notification { Title = "Copy", Key = "copy" };
        var first = session.ShowProgress(notice);
        var dismissed = first.Progress;
        first.Dismiss();
        var next = session.ShowProgress(notice);
        var evicted = next.Progress;
        dismissed.Report(new(0.3));
        Check(
            first.Id != next.Id && session.GetActive().Single().Content.Progress?.Value is null,
            "A dismissed reporter reached another entry");
        for (var index = 0; index < NotificationSession.Capacity; index++)
        {
            session.Show(new Notification { Title = "Alert", Duration = null });
        }

        Check(session.GetActive().All(snapshot => snapshot.Id != next.Id), "The original progress entry was not evicted");
        var changes = 0;
        session.Changed += (_, _) => changes++;
        evicted.Report(new(0.2));
        Check(changes == 0, "A report after eviction changed the session");
        session.Changed += ReplaceDuringPublication;
        var replaced = session.ShowProgress(notice).Progress;
        replaced.Report(new(0.4));
        Check(
            session.GetActive().Single(item => item.Content.Key == "copy").Content.Progress?.Value == 0.8,
            "A reentrant publication gave its revision to an old reporter");
        var disposed = session.ShowProgress(notice).Progress;
        session.Dispose();
        disposed.Report(new(0.5));
        Check(session.GetActive().Length == 0, "A reporter revived a disposed session");
        return Task.CompletedTask;

        void ReplaceDuringPublication(object? sender, EventArgs args)
        {
            session.Changed -= ReplaceDuringPublication;
            session.ShowProgress(notice with { Progress = new(0.8) });
        }
    }

    private static Task RejectsInvalidProgressReports(NotificationHost host)
    {
        using var session = new NotificationSession();
        var progress = session.ShowProgress(new Notification { Title = "Copy" }).Progress;
        foreach (var value in new[] { -0.01, 1.01, double.PositiveInfinity, double.NegativeInfinity, double.NaN })
        {
            try
            {
                progress.Report(new(value));
                throw new InvalidOperationException($"Accepted invalid progress {value}");
            }
            catch (ArgumentOutOfRangeException)
            {
            }
        }

        try
        {
            progress.Report(null!);
            throw new InvalidOperationException("Accepted null progress");
        }
        catch (ArgumentNullException)
        {
        }

        Check(session.GetActive().Single().Content.Progress == NotificationProgress.Indeterminate, "An invalid report changed the value");
        return Task.CompletedTask;
    }

    private static async Task ProgressPreservesActionSemantics(NotificationHost host)
    {
        using var session = new NotificationSession();
        var completion = new TaskCompletionSource();
        var notice = new Notification { Title = "Working", Actions = new[] { new NotificationAction("Stop", _ => completion.Task) }, };
        var handle = session.ShowProgress(notice);
        var progress = handle.Progress;
        var running = session.InvokeActionAsync(handle.Id);
        progress.Report(new(0.7));
        Check(session.GetActive().Single().IsActionRunning, "Reporting interrupted an action");
        completion.SetResult();
        await running;
        Check(session.GetActive().Length == 0, "A progress tick prevented the successful action from dismissing its entry");

        completion = new TaskCompletionSource();
        handle = session.ShowProgress(notice);
        progress = handle.Progress;
        running = session.InvokeActionAsync(handle.Id);
        progress.Report(new(0.8));
        completion.SetException(new IOException("Failed"));
        try
        {
            await running;
        }
        catch (IOException)
        {
        }

        progress.Report(new(0.9));
        Check(
            session.GetActive().Single() is { ActionFailed: true, Content.Progress: null, Content.Severity: NotificationSeverity.Error },
            "Late progress obscured action failure feedback");
    }

    private static async Task CancelIsOwnedByTheApplication(NotificationHost host)
    {
        using var session = new NotificationSession();
        using var cancellation = new CancellationTokenSource();
        var pending = new Notification { Title = "Canceling", Progress = NotificationProgress.Indeterminate };
        NotificationProgressHandle? handle = null;
        var cancel = new NotificationAction(
            "Cancel", _ =>
            {
                handle!.Update(pending);
                cancellation.Cancel();
                return Task.CompletedTask;
            });
        var notice = new Notification { Title = "Export", Actions = new[] { cancel }, DismissLabel = "Hide progress" };
        handle = session.ShowProgress(notice);
        var progress = handle.Progress;
        handle.Dismiss();
        progress.Report(new(0.6));
        Check(!cancellation.IsCancellationRequested && session.GetActive().Length == 0, "Hiding progress cancelled or revived it");
        handle = session.ShowProgress(notice);
        progress = handle.Progress;
        await session.InvokeActionAsync(handle.Id, cancel);
        progress.Report(new(0.7));
        Check(
            cancellation.IsCancellationRequested
            && session.GetActive().Single().Content is { Title: "Canceling", Progress.Value: null, Actions.Count: 0 },
            "A progress report replaced the cancellation request");
        handle.Update(new Notification { Title = "Canceled" });
        Check(session.GetActive().Single().Content is { Title: "Canceled", Progress: null }, "The final result was lost");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    private async Task ProgressIsAccessibleAcrossPresets(NotificationHost host)
    {
        using var session = new NotificationSession();
        host.Session = session;
        host.Width = 320;
        host.Strings = new NotificationStrings { Busy = "Preparing", Progress = "Report progress", ProgressFormat = "Done {0:P0}" };
        foreach (var preset in Presets)
        {
            host.Style = (Style)this.Resources[$"{preset}NotificationHostStyle"];
            var notice = new Notification { Title = "Export", Severity = NotificationSeverity.Neutral };
            var handle = session.ShowProgress(notice);
            var reporter = handle.Progress;
            await WaitFor(
                () => FindChild<NotificationCard>(host) is { IsLoaded: true, TemplateSettings.IsIndeterminate: true } card
                      && ReferenceEquals(card.Style, host.CardStyle)
                      && HasBusyIndicator(card), $"{preset} did not expose indeterminate progress");
            var card = FindChild<NotificationCard>(host)!;
            foreach (var value in new[] { 0d, 0.5, 1d })
            {
                reporter.Report(new(value));
                await WaitFor(
                    () => !card.TemplateSettings.IsIndeterminate
                          && FindChild<ProgressBar>(card) is
                              { Visibility: Visibility.Visible, IsIndeterminate: false, ActualWidth: > 0, ActualHeight: > 0 } current
                          && current.Value == value, $"{preset} did not show progress {value}");
                var bar = FindChild<ProgressBar>(card)!;
                var peer = FrameworkElementAutomationPeer.CreatePeerForElement(bar);
                Check(
                    peer?.GetName() == "Report progress" && peer.GetAutomationControlType() == AutomationControlType.ProgressBar,
                    $"{preset} has an unlabeled progress bar");
                Check(
                    bar.Minimum == 0 && bar.Maximum == 1 && card.TemplateSettings.ProgressLabel == $"Done {value:P0}",
                    $"{preset} lost the localized progress value");
                Check(FindChild<ProgressRing>(card, "BusyRing") is not { IsActive: true }, $"{preset} kept the busy indicator active");
            }

            reporter.Report(NotificationProgress.Indeterminate);
            await WaitFor(
                () => card.TemplateSettings.IsIndeterminate && HasBusyIndicator(card), $"{preset} did not resume indeterminate progress");
            handle.Update(notice with { Title = "Done", Severity = NotificationSeverity.Success });
            await WaitFor(
                () => card.TemplateSettings.Title == "Done"
                      && !HasBusyIndicator(card)
                      && FindChild<ProgressBar>(card)?.Visibility == Visibility.Collapsed,
                $"{preset} kept a progress indicator after completion");
            handle.Dismiss();
            await WaitFor(() => host.TemplateSettings.ActiveCount == 0, "The progress card did not close");
        }

        static bool HasBusyIndicator(NotificationCard card)
        {
            return FindChild<ProgressRing>(card, "BusyRing") is { IsActive: true, Visibility: Visibility.Visible, ActualHeight: > 0 } ring
                   && AutomationProperties.GetName(ring) == "Preparing"
                   || FindChild<ProgressBar>(card) is { IsIndeterminate: true, Visibility: Visibility.Visible, ActualHeight: > 0 } bar
                   && AutomationProperties.GetName(bar) == "Report progress";
        }
    }
}
