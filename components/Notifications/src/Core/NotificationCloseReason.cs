// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Notifications;

/// <summary>Identifies how an active notification entered history.</summary>
public enum NotificationCloseReason
{
    /// <summary>The creator of the history item did not specify a reason.</summary>
    Unknown,

    /// <summary>The user or application dismissed one or all notifications.</summary>
    Dismissed,

    /// <summary>The notification consumed its visible lifetime.</summary>
    Expired,

    /// <summary>An action completed successfully and requested dismissal.</summary>
    ActionSucceeded,

    /// <summary>The session needed room for another active notification.</summary>
    Evicted
}
