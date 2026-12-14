// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Notifications;

/// <summary>Identifies an entry that can be updated or dismissed through its publisher.</summary>
/// <remarks>
/// Derive from this type to implement an independent <see cref="INotificationService"/>.
/// Session handles remain valid across keyed replacements of the same active entry. Once an entry is dismissed,
/// expired, or evicted, its handle cannot reopen it, even if the same key is later published again.
/// </remarks>
public abstract class NotificationHandle
{
    /// <summary>Gets the identity of the notification entry.</summary>
    public Guid Id { get; }

    /// <summary>Initializes a handle for an entry managed by the publisher.</summary>
    /// <param name="id">The stable identity of the entry.</param>
    protected NotificationHandle(Guid id)
    {
        this.Id = id;
    }

    /// <summary>Replaces the active entry's content and resets its visible lifetime.</summary>
    /// <remarks>
    /// Validation still runs for inactive entries. A valid update is ignored after dismissal, expiry, eviction, or session disposal.
    /// Updating preserves the entry's identity and does not cancel a running action.
    /// A full update retires any reporter from <see cref="NotificationSession.ShowProgress"/> for that entry.
    /// </remarks>
    /// <param name="notification">The replacement notification.</param>
    /// <exception cref="ArgumentNullException">The request or a required reference in it is null.</exception>
    /// <exception cref="ArgumentException">The request is invalid, or its key belongs to another active entry.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Progress is not a finite fraction between zero and one.</exception>
    public abstract void Update(Notification notification);

    /// <summary>Closes the active entry and archives its content.</summary>
    /// <remarks>
    /// This is harmless after the entry closes or the session is disposed. It does not cancel a running action.
    /// </remarks>
    public abstract void Dismiss();
}
