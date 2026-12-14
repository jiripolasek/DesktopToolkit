// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Notifications;

/// <summary>Defines a labelled asynchronous action owned by the consuming application.</summary>
/// <remarks>
/// The callback begins on the invoking thread. Its token is cancelled only when the session is disposed;
/// dismissal, replacement, and eviction do not cancel it. Completion affects only the original revision.
/// Failures propagate to the caller and retain the matching revision for retry.
/// </remarks>
/// <param name="Label">The nonblank, application-provided action label.</param>
/// <param name="ExecuteAsync">The non-null callback receiving the owning session's cancellation token.</param>
public sealed record NotificationAction(string Label, Func<CancellationToken, Task> ExecuteAsync)
{
    /// <summary>Gets whether this is the notification's default action.</summary>
    /// <remarks>
    /// Defaults to <see langword="false"/>. At most one action per notification may be the default.
    /// The session prefers it when <see cref="NotificationSession.InvokeActionAsync"/> is called without a specific action.
    /// Presentation and keyboard activation belong to the consuming renderer.
    /// </remarks>
    public bool IsDefault { get; init; }

    /// <summary>Gets whether success closes the notification.</summary>
    /// <remarks>
    /// Defaults to <see langword="true"/>. Set to <see langword="false"/> for repeatable actions such as copying details.
    /// The remaining visible lifetime resumes after success. An action never closes a replacement.
    /// </remarks>
    public bool DismissOnSuccess { get; init; } = true;
}
