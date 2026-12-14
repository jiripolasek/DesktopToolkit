// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Notifications;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Describes a failed action invoked from a notification host.</summary>
/// <remarks>The failure describes the callback. Its entry may have changed or closed before the event is raised.</remarks>
public sealed class NotificationActionFailedEventArgs : EventArgs
{
    internal NotificationActionFailedEventArgs(Guid notificationId, NotificationAction action, Exception exception)
    {
        this.NotificationId = notificationId;
        this.Action = action;
        this.Exception = exception;
    }

    /// <summary>Gets the entry identity, which is preserved across content replacements.</summary>
    public Guid NotificationId { get; }

    /// <summary>Gets the action that failed.</summary>
    public NotificationAction Action { get; }

    /// <summary>Gets the exception thrown by the action.</summary>
    public Exception Exception { get; }
}
