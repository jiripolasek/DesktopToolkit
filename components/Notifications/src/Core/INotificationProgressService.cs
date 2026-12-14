// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Notifications;

/// <summary>Extends notification publishing with progress reporting for an individual publication.</summary>
public interface INotificationProgressService : INotificationService
{
    /// <summary>Publishes a progress notification and returns its handle and reporter.</summary>
    /// <param name="notification">The initial content. Omitted progress starts indeterminate.</param>
    /// <returns>A handle whose reporter is scoped to this publication, even when an entry is reused.</returns>
    NotificationProgressHandle ShowProgress(Notification notification);
}
