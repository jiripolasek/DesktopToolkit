// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Diagnostics;

namespace JPSoftworks.DesktopToolkit.Notifications;

/// <summary>Manages active notifications and bounded history for an owner.</summary>
/// <remarks>
/// Session state is thread-safe and contains no UI dependencies. A renderer supplies visible elapsed time through
/// <see cref="Advance"/>; the session has no expiry timer of its own. Active entries and closed history are each bounded
/// by <see cref="Capacity"/>. Change events run on the mutating thread outside the state lock.
/// </remarks>
public sealed partial class NotificationSession : INotificationProgressService, IDisposable
{
    /// <summary>Occurs when active notifications or retained history change.</summary>
    /// <remarks>
    /// Raised synchronously on the thread making the change, outside the session lock. Asynchronous action completion
    /// may raise it on a background thread. No UI context is captured, and concurrent callers may raise concurrently.
    /// Failing observers are traced so they do not interrupt notification operations.
    /// Treat this as a request to refresh, not an ordered log. UI observers should call <see cref="GetSnapshot"/>
    /// on their dispatcher and unsubscribe when detached.
    /// </remarks>
    public event EventHandler? Changed;

    private readonly object _gate = new();
    private readonly List<Entry> _active = [];
    private readonly Queue<NotificationHistoryItem> _history = new();
    private readonly CancellationTokenSource _lifetime = new();
    private readonly TimeSpan _minimumDuration;
    private bool _disposed;
    private int _omittedCount;

    /// <summary>Gets the separate limits for active entries and retained history entries.</summary>
    /// <remarks>
    /// Each limit is 50. Eviction prefers the oldest timed entry without progress or a running action,
    /// then the oldest active entry. Eviction archives content without cancelling its action.
    /// </remarks>
    public static int Capacity => 50;

    /// <summary>Gets the number of closed history entries discarded because the history limit was exceeded.</summary>
    public int OmittedCount
    {
        get
        {
            lock (this._gate)
            {
                return this._omittedCount;
            }
        }
    }

    /// <summary>Initializes an empty notification session.</summary>
    /// <param name="minimumDuration">A nonnegative minimum visible lifetime for notifications with a finite duration.</param>
    /// <exception cref="ArgumentOutOfRangeException">The minimum duration is negative.</exception>
    public NotificationSession(TimeSpan minimumDuration = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(minimumDuration, TimeSpan.Zero);
        this._minimumDuration = minimumDuration;
    }

    /// <summary>Clears session content and cancels the session's action token.</summary>
    /// <remarks>
    /// Disposal is idempotent. It clears active entries and retained history, then notifies and releases existing observers.
    /// The caller still owns any UI hosts.
    /// Subsequent publication throws; valid updates and dismissals through existing handles are harmless.
    /// Cancellation callbacks run on the disposing thread.
    /// </remarks>
    /// <exception cref="AggregateException">One or more registered cancellation callbacks throw during cancellation.</exception>
    public void Dispose()
    {
        EventHandler? handlers;
        lock (this._gate)
        {
            if (this._disposed)
            {
                return;
            }

            this._disposed = true;
            this._active.Clear();
            this._history.Clear();
            this._omittedCount = 0;
            handlers = this.Changed;
            this.Changed = null;
        }

        try
        {
            this._lifetime.Cancel();
        }
        finally
        {
            this._lifetime.Dispose();
            this.NotifyChanged(handlers);
        }
    }

    /// <summary>Publishes a notification or replaces an active entry with the same key.</summary>
    /// <remarks>
    /// A matching non-null key preserves the entry's identity and position while resetting visible elapsed time.
    /// The action collection is copied. Replacement and capacity eviction do not cancel running actions;
    /// completion of an older revision cannot dismiss its replacement.
    /// </remarks>
    /// <param name="notification">The notification to validate and publish.</param>
    /// <returns>A handle to the new or replaced active entry.</returns>
    /// <exception cref="ObjectDisposedException">The session has been disposed.</exception>
    /// <exception cref="ArgumentNullException">The request or a required reference in it is null.</exception>
    /// <exception cref="ArgumentException">A required label is blank, a key or severity is invalid, duration is not positive, or
    /// multiple actions are default.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Progress is not a finite fraction between zero and one.</exception>
    public NotificationHandle Show(Notification notification)
    {
        return this.Publish(notification, out _);
    }

    /// <summary>Shows progress and creates a reporter scoped to this publication.</summary>
    /// <remarks>
    /// Reports change only the progress value. They can come from any thread and do not complete the notification at 100%.
    /// A full update, keyed replacement, action failure, dismissal, eviction, or session disposal retires the reporter.
    /// Subsequent valid reports are ignored, even when the replacement also shows progress.
    /// </remarks>
    /// <param name="notification">The initial content. Omitted progress starts indeterminate.</param>
    /// <returns>A handle for full content updates and dismissal, with the same lifetime as a handle from <see cref="Show"/>.</returns>
    /// <exception cref="ObjectDisposedException">The session has been disposed.</exception>
    /// <exception cref="ArgumentNullException">The request or a required reference in it is null.</exception>
    /// <exception cref="ArgumentException">The request is invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Progress is not a finite fraction between zero and one.</exception>
    public NotificationProgressHandle ShowProgress(Notification notification)
    {
        ArgumentNullException.ThrowIfNull(notification);
        var initial = notification.Progress is null ? notification with { Progress = NotificationProgress.Indeterminate } : notification;
        var handle = this.Publish(initial, out var revision);
        return new NotificationProgressHandle(handle, new ProgressReporter(this, handle.Id, revision));
    }

    private NotificationHandle Publish(Notification notification, out long revision)
    {
        notification = Validate(notification);
        Guid id;
        lock (this._gate)
        {
            ObjectDisposedException.ThrowIf(this._disposed, this);
            var existing = notification.Key is null ? null : this._active.Find(entry => entry.Content.Key == notification.Key);
            if (existing is not null)
            {
                existing.Replace(notification);
                id = existing.Id;
                revision = existing.Revision;
            }
            else
            {
                if (this._active.Count == Capacity)
                {
                    var oldest = this._active.Find(entry =>
                                     entry.Content.Duration is not null && entry.Content.Progress is null && !entry.IsActionRunning)
                                 ?? this._active[0];
                    this.Archive(oldest, NotificationCloseReason.Evicted);
                }

                id = Guid.NewGuid();
                var entry = new Entry(id, notification);
                this._active.Add(entry);
                revision = entry.Revision;
            }
        }

        this.NotifyChanged(this.Changed);
        return new SessionHandle(this, id);
    }

    private void ReportProgress(Guid id, long revision, NotificationProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);
        ValidateProgress(progress, nameof(progress));
        lock (this._gate)
        {
            var entry = this._active.Find(item => item.Id == id);
            if (entry is null || entry.Revision != revision || entry.Content.Progress == progress)
            {
                return;
            }

            entry.SetProgress(progress);
        }

        this.NotifyChanged(this.Changed);
    }

    /// <summary>Captures all active entries, retained history, and the omitted count together.</summary>
    /// <remarks>
    /// Observing a session does not advance expiry. An entry cannot be both active and closed in the same snapshot.
    /// After disposal the snapshot is empty.
    /// </remarks>
    /// <returns>A read-only view of the session at the time of the call.</returns>
    public NotificationSessionSnapshot GetSnapshot()
    {
        lock (this._gate)
        {
            return new NotificationSessionSnapshot(this.CaptureActive(), this._history.ToArray(), this._omittedCount);
        }
    }

    /// <summary>Captures the current active entries.</summary>
    /// <returns>An independent array in entry-creation order, oldest first; keyed replacement preserves that order.</returns>
    public NotificationSnapshot[] GetActive()
    {
        lock (this._gate)
        {
            return this.CaptureActive();
        }
    }

    private NotificationSnapshot[] CaptureActive()
    {
        return this._active.Select(entry =>
            new NotificationSnapshot(entry.Id, entry.Content, entry.IsActionRunning) { ActionFailed = entry.ActionFailed, }).ToArray();
    }

    /// <summary>Captures the retained closed history.</summary>
    /// <returns>An independent array in closure order, oldest first, with action callbacks removed.</returns>
    public NotificationHistoryItem[] GetHistory()
    {
        lock (this._gate)
        {
            return this._history.ToArray();
        }
    }

    /// <summary>Removes all closed entries and resets <see cref="OmittedCount"/>.</summary>
    /// <remarks>
    /// Active entries, their handles, and running actions are preserved. Clearing an empty or disposed session is harmless.
    /// </remarks>
    public void ClearHistory()
    {
        lock (this._gate)
        {
            if (this._history.Count == 0 && this._omittedCount == 0)
            {
                return;
            }

            this._history.Clear();
            this._omittedCount = 0;
        }

        this.NotifyChanged(this.Changed);
    }

    private void Update(Guid id, Notification notification)
    {
        notification = Validate(notification);
        lock (this._gate)
        {
            var entry = this._active.Find(item => item.Id == id);
            if (entry is null)
            {
                return;
            }

            if (notification.Key is not null && this._active.Any(item => item.Id != id && item.Content.Key == notification.Key))
            {
                throw new ArgumentException("The notification key already belongs to another active message.", nameof(notification));
            }

            entry.Replace(notification);
        }

        this.NotifyChanged(this.Changed);
    }

    /// <summary>Closes and archives an active entry.</summary>
    /// <remarks>
    /// An unknown or already closed identity is ignored, including after disposal. Dismissal does not cancel a running action.
    /// </remarks>
    /// <param name="id">The entry to dismiss.</param>
    public void Dismiss(Guid id)
    {
        lock (this._gate)
        {
            var entry = this._active.Find(item => item.Id == id);
            if (entry is null)
            {
                return;
            }

            this.Archive(entry, NotificationCloseReason.Dismissed);
        }

        this.NotifyChanged(this.Changed);
    }

    /// <summary>Closes and archives every active entry.</summary>
    /// <remarks>
    /// Running actions are not cancelled. Calling this on an empty or disposed session is harmless.
    /// </remarks>
    public void DismissAll()
    {
        lock (this._gate)
        {
            if (this._active.Count == 0)
            {
                return;
            }

            foreach (var entry in this._active.ToArray())
            {
                this.Archive(entry, NotificationCloseReason.Dismissed);
            }
        }

        this.NotifyChanged(this.Changed);
    }

    /// <summary>Advances the visible lifetimes of the specified presented entries.</summary>
    /// <remarks>
    /// The renderer excludes hidden or interacting entries. Progress entries, entries with running actions, and entries
    /// without a finite duration do not advance. Reaching the effective duration archives an entry. Unknown identities are ignored.
    /// Only one renderer should advance the session. A NotificationHost already does this for its attached session.
    /// </remarks>
    /// <param name="elapsed">The nonnegative visible interval since the renderer's previous advance.</param>
    /// <param name="presented">The entry identities actually presented and eligible to consume visible lifetime.</param>
    /// <exception cref="ArgumentOutOfRangeException">The elapsed interval is negative.</exception>
    /// <exception cref="ArgumentNullException">The presented collection is null.</exception>
    public void Advance(TimeSpan elapsed, IReadOnlyCollection<Guid> presented)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(elapsed, TimeSpan.Zero);
        ArgumentNullException.ThrowIfNull(presented);
        // Enumerate caller-owned collections outside the session lock.
        var ids = presented.ToHashSet();
        this.AdvanceCore(entry => ids.Contains(entry.Id) ? elapsed : null);
    }

    internal void AdvancePresented(IReadOnlyDictionary<Guid, (Notification Content, TimeSpan Elapsed)> presented)
    {
        this.AdvanceCore(entry => presented.TryGetValue(entry.Id, out var sample) && ReferenceEquals(sample.Content, entry.Content)
            ? sample.Elapsed
            : null);
    }

    private void AdvanceCore(Func<Entry, TimeSpan?> getElapsed)
    {
        var changed = false;
        lock (this._gate)
        {
            foreach (var entry in this._active.ToArray())
            {
                if (entry.IsActionRunning
                    || entry.Content.Progress is not null
                    || entry.Content.Duration is not { } duration
                    || getElapsed(entry) is not { } elapsed)
                {
                    continue;
                }

                var effectiveDuration = duration < this._minimumDuration ? this._minimumDuration : duration;
                var remaining = effectiveDuration - entry.VisibleFor;
                if (elapsed >= remaining)
                {
                    this.Archive(entry, NotificationCloseReason.Expired);
                    changed = true;
                }
                else
                {
                    entry.VisibleFor += elapsed;
                }
            }
        }

        if (changed)
        {
            this.NotifyChanged(this.Changed);
        }
    }

    /// <summary>Executes an action offered by an active notification.</summary>
    /// <remarks>
    /// Only one action runs per entry at a time, including across keyed replacement. The callback begins on the invoking
    /// thread and receives the session token; only session disposal cancels that token. A replacement survives older action completion.
    /// Success dismisses the matching revision unless <see cref="NotificationAction.DismissOnSuccess"/> is false.
    /// A successful retry restores the original severity and remaining lifetime. It does not restart failed progress reporting.
    /// Callback exceptions propagate through the returned task. Unless the session token is cancelled, a matching active revision
    /// is retained with error severity, no expiry, and its actions available for retry. The exception is returned to the caller
    /// and kept out of notification content. Renderers can use <see cref="NotificationSnapshot.ActionFailed"/> for retry feedback.
    /// </remarks>
    /// <param name="id">The active entry whose action should run.</param>
    /// <param name="expected">The exact action instance currently offered by the entry. A <see langword="null"/> value selects the
    /// default action, or the first action if none is default.</param>
    /// <returns>A task representing the callback, or a completed task when the entry is inactive, already running an action, or no
    /// matching action is current.</returns>
    public async Task InvokeActionAsync(Guid id, NotificationAction? expected = null)
    {
        Entry entry;
        NotificationAction action;
        long revision;
        CancellationToken token;
        lock (this._gate)
        {
            var current = this._active.Find(item => item.Id == id);
            if (current is null || current.IsActionRunning)
            {
                return;
            }

            var currentAction = expected is null
                ? current.Content.Actions.FirstOrDefault(item => item.IsDefault) ?? current.Content.Actions.FirstOrDefault()
                : current.Content.Actions.FirstOrDefault(item => ReferenceEquals(item, expected));
            if (currentAction is null)
            {
                return;
            }

            entry = current;
            action = currentAction;
            revision = entry.Revision;
            token = this._lifetime.Token;
            entry.IsActionRunning = true;
        }

        this.NotifyChanged(this.Changed);
        var succeeded = false;
        try
        {
            await action.ExecuteAsync(token).ConfigureAwait(false);
            succeeded = true;
        }
        finally
        {
            bool active;
            lock (this._gate)
            {
                active = this._active.Contains(entry);
                entry.IsActionRunning = false;
                if (active && entry.Revision == revision)
                {
                    entry.ApplyActionResult(action, succeeded);
                    if (succeeded && action.DismissOnSuccess)
                    {
                        this.Archive(entry, NotificationCloseReason.ActionSucceeded);
                    }
                }
            }

            if (active)
            {
                this.NotifyChanged(this.Changed);
            }
        }
    }

    private void NotifyChanged(EventHandler? handlers)
    {
        if (handlers is null)
        {
            return;
        }

        foreach (EventHandler handler in handlers.GetInvocationList())
        {
            try
            {
                handler(this, EventArgs.Empty);
            }
            catch (Exception error)
            {
                Trace.TraceError("Notification session observer failed: {0}", error);
            }
        }
    }

    private void Archive(Entry entry, NotificationCloseReason reason)
    {
        this._active.Remove(entry);
        this._history.Enqueue(
            new NotificationHistoryItem(entry.Id, entry.Content with { Actions = [] })
            {
                CloseReason = reason, ActionFailed = entry.ActionFailed,
            });
        if (this._history.Count > Capacity)
        {
            this._history.Dequeue();
            this._omittedCount++;
        }
    }

    private static Notification Validate(Notification notification)
    {
        ArgumentNullException.ThrowIfNull(notification);
        ArgumentException.ThrowIfNullOrWhiteSpace(notification.Title);
        ArgumentNullException.ThrowIfNull(notification.Message);
        if (notification.IconKey is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(notification.IconKey);
        }

        if (notification.DismissLabel is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(notification.DismissLabel);
        }

        if (!Enum.IsDefined(notification.Severity)
            || notification.Duration <= TimeSpan.Zero
            || notification.Key is not null && string.IsNullOrWhiteSpace(notification.Key))
        {
            throw new ArgumentException("The notification has an invalid severity, duration, or key.", nameof(notification));
        }

        ValidateProgress(notification.Progress, nameof(notification));

        ArgumentNullException.ThrowIfNull(notification.Actions);
        var actions = notification.Actions.ToArray();
        foreach (var action in actions)
        {
            ArgumentNullException.ThrowIfNull(action);
            ArgumentException.ThrowIfNullOrWhiteSpace(action.Label);
            ArgumentNullException.ThrowIfNull(action.ExecuteAsync);
        }

        if (actions.Count(action => action.IsDefault) > 1)
        {
            throw new ArgumentException("A notification can have only one default action.", nameof(notification));
        }

        return notification with { Actions = Array.AsReadOnly(actions) };
    }

    private static void ValidateProgress(NotificationProgress? progress, string parameterName)
    {
        if (progress?.Value is { } value && (!double.IsFinite(value) || value < 0 || value > 1))
        {
            throw new ArgumentOutOfRangeException(parameterName, "Progress must be a finite fraction between zero and one.");
        }
    }

    private sealed class ProgressReporter(NotificationSession session, Guid id, long revision) : IProgress<NotificationProgress>
    {
        public void Report(NotificationProgress value)
        {
            session.ReportProgress(id, revision, value);
        }
    }

    private sealed class SessionHandle(NotificationSession session, Guid id) : NotificationHandle(id)
    {
        public override void Update(Notification notification)
        {
            session.Update(this.Id, notification);
        }

        public override void Dismiss()
        {
            session.Dismiss(this.Id);
        }
    }

    private sealed class Entry
    {
        private (NotificationAction Action, Notification Content)? _failure;

        internal Guid Id { get; }

        internal Notification Content { get; private set; }

        internal TimeSpan VisibleFor { get; set; }

        internal long Revision { get; private set; }

        internal bool IsActionRunning { get; set; }

        internal bool ActionFailed => this._failure.HasValue;

        internal Entry(Guid id, Notification content)
        {
            this.Id = id;
            this.Content = content;
        }

        internal void SetProgress(NotificationProgress progress)
        {
            // Progress belongs to the same revision as its reporter and any running action.
            this.Content = this.Content with { Progress = progress };
        }

        internal void Replace(Notification content)
        {
            this.Content = content;
            this.VisibleFor = TimeSpan.Zero;
            this._failure = null;
            this.Revision++;
        }

        internal void ApplyActionResult(NotificationAction action, bool succeeded)
        {
            if (!succeeded)
            {
                var original = this._failure?.Content ?? this.Content with { Progress = null };
                this._failure = (action, original);
                this.Content = original with { Severity = NotificationSeverity.Error, Duration = null };
                this.Revision++;
            }
            else if (this._failure is { } failure && (action.DismissOnSuccess || ReferenceEquals(failure.Action, action)))
            {
                this.Content = failure.Content;
                this._failure = null;
            }
        }
    }
}
