// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;
using JPSoftworks.DesktopToolkit.Notifications;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Provides the live data context of one <see cref="NotificationHost.HistoryItemTemplate"/> row.</summary>
/// <remarks>The same row follows the entry from active notifications into closed history.</remarks>
[WinRT.GeneratedBindableCustomProperty]
public sealed partial class NotificationHistoryEntry : INotifyPropertyChanged
{
    private static readonly PropertyChangedEventArgs AllPropertiesChanged = new(null);

    /// <summary>Gets the identity of the entry.</summary>
    public Guid Id { get; }

    /// <summary>Gets the application-supplied title.</summary>
    public string Title { get; private set; } = string.Empty;

    /// <summary>Gets the application-supplied message.</summary>
    public string Message { get; private set; } = string.Empty;

    /// <summary>Gets the current severity.</summary>
    public NotificationSeverity Severity { get; private set; }

    /// <summary>Gets the application's optional icon key.</summary>
    public string? IconKey { get; private set; }

    /// <summary>Gets whether the entry is active.</summary>
    public bool IsActive => this.CloseReason is null;

    /// <summary>Gets the reason the notification closed, or null while active.</summary>
    public NotificationCloseReason? CloseReason { get; private set; }

    /// <summary>Gets whether an action is in progress.</summary>
    public bool IsActionRunning { get; private set; }

    /// <summary>Gets whether the current entry records an action failure.</summary>
    public bool ActionFailed { get; private set; }

    /// <summary>Gets the localized title including the entry's status.</summary>
    public string DisplayTitle { get; private set; } = string.Empty;

    /// <summary>Gets the message with localized progress or failure feedback.</summary>
    public string DisplayMessage { get; private set; } = string.Empty;

    internal NotificationHistoryEntry(Guid id)
    {
        this.Id = id;
    }

    /// <summary>Occurs when the notification, status, or localized text changes.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    internal void Update(Notification content, NotificationCloseReason? reason, bool running, bool failed, NotificationStrings strings)
    {
        var title = strings.FormatHistoryItem(reason is null, content);
        var message = strings.GetHistoryMessage(content, reason is null, failed);
        if (this.Title == content.Title
            && this.Message == content.Message
            && this.Severity == content.Severity
            && this.IconKey == content.IconKey
            && this.CloseReason == reason
            && this.IsActionRunning == running
            && this.ActionFailed == failed
            && this.DisplayTitle == title
            && this.DisplayMessage == message)
        {
            return;
        }

        this.Title = content.Title;
        this.Message = content.Message;
        this.Severity = content.Severity;
        this.IconKey = content.IconKey;
        this.CloseReason = reason;
        this.IsActionRunning = running;
        this.ActionFailed = failed;
        this.DisplayTitle = title;
        this.DisplayMessage = message;
        this.PropertyChanged?.Invoke(this, AllPropertiesChanged);
    }
}
