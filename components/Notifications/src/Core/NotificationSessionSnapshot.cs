// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Notifications;

/// <summary>Captures active entries and closed history at one instant.</summary>
/// <remarks>
/// The collections do not change after capture. Active content retains its action callbacks.
/// Use <see cref="NotificationSession.InvokeActionAsync"/> to invoke an action that is still available.
/// </remarks>
public sealed class NotificationSessionSnapshot
{
    /// <summary>Gets all active entries in creation order, including entries outside the visible stack.</summary>
    public IReadOnlyList<NotificationSnapshot> Active { get; }

    /// <summary>Gets retained closed entries in closure order, with callbacks removed.</summary>
    public IReadOnlyList<NotificationHistoryItem> History { get; }

    /// <summary>Gets the number of older history entries discarded since history was last cleared.</summary>
    public int OmittedCount { get; }

    internal NotificationSessionSnapshot(NotificationSnapshot[] active, NotificationHistoryItem[] history, int omittedCount)
    {
        this.Active = Array.AsReadOnly(active);
        this.History = Array.AsReadOnly(history);
        this.OmittedCount = omittedCount;
    }
}
