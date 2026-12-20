// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Notifications;

/// <summary>Pairs an entry handle with a reporter scoped to one publication.</summary>
/// <remarks>
/// Pass <see cref="Progress"/> to the worker. Use <see cref="Update"/> to replace the content or
/// <see cref="Dismiss"/> to close the entry. A replacement retires the reporter but preserves the entry handle.
/// </remarks>
public sealed class NotificationProgressHandle : NotificationHandle
{
    private readonly NotificationHandle _handle;

    /// <summary>Gets the reporter for this publication.</summary>
    public IProgress<NotificationProgress> Progress { get; }

    /// <summary>Combines a publisher's entry handle and progress reporter.</summary>
    /// <param name="handle">The entry that receives updates and dismissal requests.</param>
    /// <param name="progress">The reporter owned by the publisher for this publication.</param>
    /// <exception cref="ArgumentNullException">Either argument is null.</exception>
    public NotificationProgressHandle(NotificationHandle handle, IProgress<NotificationProgress> progress)
        : base((handle ?? throw new ArgumentNullException(nameof(handle))).Id)
    {
        ArgumentNullException.ThrowIfNull(progress);
        this._handle = handle;
        this.Progress = progress;
    }

    /// <inheritdoc/>
    public override void Update(Notification notification)
    {
        this._handle.Update(notification);
    }

    /// <inheritdoc/>
    public override void Dismiss()
    {
        this._handle.Dismiss();
    }
}
