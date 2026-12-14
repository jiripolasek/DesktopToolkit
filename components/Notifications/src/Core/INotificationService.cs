// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Notifications;

/// <summary>Publishes notifications on behalf of an application or view model.</summary>
public interface INotificationService
{
    /// <summary>Publishes a notification or replaces an active notification with the same key.</summary>
    /// <remarks>
    /// Each implementation owns its entries and handles. See <see cref="NotificationSession"/> for the built-in
    /// publisher's lifetime and threading rules.
    /// </remarks>
    /// <param name="notification">The notification to publish.</param>
    /// <returns>A handle identifying the new or replaced active entry.</returns>
    NotificationHandle Show(Notification notification);
}
