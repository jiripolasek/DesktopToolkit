// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Notifications;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Provides notification labels, accessibility text, and message formats.</summary>
/// <remarks>Blank overrides use the toolkit's localized defaults.</remarks>
public sealed partial class NotificationStrings
{
    /// <summary>Gets the shared localized strings.</summary>
    public static NotificationStrings Default { get; } = new();

    /// <summary>Gets the default text for dismissing a notification.</summary>
    public string Dismiss
    {
        get => WinUIResourceStrings.GetOverride(field, nameof(this.Dismiss));
        init;
    }

    /// <summary>Gets the accessible name of the close button.</summary>
    public string DismissNotification
    {
        get => WinUIResourceStrings.GetOverride(field, nameof(this.DismissNotification));
        init;
    }

    /// <summary>Gets the accessible description of the default action.</summary>
    public string DefaultAction
    {
        get => WinUIResourceStrings.GetOverride(field, nameof(this.DefaultAction));
        init;
    }

    /// <summary>Gets the accessible name for determinate progress.</summary>
    public string Progress
    {
        get => WinUIResourceStrings.GetOverride(field, nameof(this.Progress));
        init;
    }

    /// <summary>Gets the accessible name for indeterminate progress.</summary>
    public string Busy
    {
        get => WinUIResourceStrings.GetOverride(field, nameof(this.Busy));
        init;
    }

    /// <summary>Gets the accessible name for the backplate expansion button.</summary>
    public string ExpandStack
    {
        get => WinUIResourceStrings.GetOverride(field, nameof(this.ExpandStack));
        init;
    }

    /// <summary>Gets the accessible format for expanding the stack. Argument 0 is the active count.</summary>
    public string ExpandStackFormat
    {
        get => WinUIResourceStrings.GetOverride(field, nameof(this.ExpandStackFormat));
        init;
    }

    /// <summary>Gets the accessible format for collapsing the stack. Argument 0 is the active count.</summary>
    public string CollapseStackFormat
    {
        get => WinUIResourceStrings.GetOverride(field, nameof(this.CollapseStackFormat));
        init;
    }

    /// <summary>Gets the accessible help for the expanded stack.</summary>
    public string ExpandedStackHelp
    {
        get => WinUIResourceStrings.GetOverride(field, nameof(this.ExpandedStackHelp));
        init;
    }

    /// <summary>Gets the accessible help for the collapsed stack.</summary>
    public string CollapsedStackHelp
    {
        get => WinUIResourceStrings.GetOverride(field, nameof(this.CollapsedStackHelp));
        init;
    }

    /// <summary>Gets the text for dismissing every active notification.</summary>
    public string DismissAll
    {
        get => WinUIResourceStrings.GetOverride(field, nameof(this.DismissAll));
        init;
    }

    /// <summary>Gets the text for removing closed notifications from history.</summary>
    public string ClearHistory
    {
        get => WinUIResourceStrings.GetOverride(field, nameof(this.ClearHistory));
        init;
    }

    /// <summary>Gets the accessible history title format. Argument 0 is the history count.</summary>
    public string HistoryTitleFormat
    {
        get => WinUIResourceStrings.GetOverride(field, nameof(this.HistoryTitleFormat));
        init;
    }

    /// <summary>Gets the format for older entries removed from history. Argument 0 is the omitted count.</summary>
    public string HistoryOmittedFormat
    {
        get => WinUIResourceStrings.GetOverride(field, nameof(this.HistoryOmittedFormat));
        init;
    }

    /// <summary>Gets the status of an active history entry.</summary>
    public string HistoryActive
    {
        get => WinUIResourceStrings.GetOverride(field, nameof(this.HistoryActive));
        init;
    }

    /// <summary>Gets the status of a closed history entry.</summary>
    public string HistoryClosed
    {
        get => WinUIResourceStrings.GetOverride(field, nameof(this.HistoryClosed));
        init;
    }

    /// <summary>Gets the format for an entry in history. Arguments 0 and 1 are its status and display name.</summary>
    public string HistoryItemFormat
    {
        get => WinUIResourceStrings.GetOverride(field, nameof(this.HistoryItemFormat));
        init;
    }

    /// <summary>Gets the accessible name format. Arguments 0 and 1 are the severity label and title.</summary>
    public string NotificationNameFormat
    {
        get => WinUIResourceStrings.GetOverride(field, nameof(this.NotificationNameFormat));
        init;
    }

    /// <summary>Gets the format for progress. Argument 0 is the completion fraction.</summary>
    public string ProgressFormat
    {
        get => WinUIResourceStrings.GetOverride(field, nameof(this.ProgressFormat));
        init;
    }

    /// <summary>Gets the progress format with a message. Arguments 0 and 1 are the message and completion fraction.</summary>
    public string ProgressWithMessageFormat
    {
        get => WinUIResourceStrings.GetOverride(field, nameof(this.ProgressWithMessageFormat));
        init;
    }

    /// <summary>Gets the generic label for a notification with no severity classification.</summary>
    public string SeverityNeutral
    {
        get => WinUIResourceStrings.GetOverride(field, nameof(this.SeverityNeutral));
        init;
    }

    /// <summary>Gets the label for informational severity.</summary>
    public string SeverityInformational
    {
        get => WinUIResourceStrings.GetOverride(field, nameof(this.SeverityInformational));
        init;
    }

    /// <summary>Gets the label for success severity.</summary>
    public string SeveritySuccess
    {
        get => WinUIResourceStrings.GetOverride(field, nameof(this.SeveritySuccess));
        init;
    }

    /// <summary>Gets the label for warning severity.</summary>
    public string SeverityWarning
    {
        get => WinUIResourceStrings.GetOverride(field, nameof(this.SeverityWarning));
        init;
    }

    /// <summary>Gets the label for error severity.</summary>
    public string SeverityError
    {
        get => WinUIResourceStrings.GetOverride(field, nameof(this.SeverityError));
        init;
    }

    /// <summary>Gets the message shown when history is empty.</summary>
    public string HistoryEmpty
    {
        get => WinUIResourceStrings.GetOverride(field, nameof(this.HistoryEmpty));
        init;
    }

    /// <summary>Gets the retry message for a failed action.</summary>
    public string ActionFailedMessage
    {
        get => WinUIResourceStrings.GetOverride(field, nameof(this.ActionFailedMessage));
        init;
    }

    internal string FormatStackName(bool isExpanded, int count)
    {
        return isExpanded
            ? WinUIResourceStrings.Format(this.CollapseStackFormat, nameof(this.CollapseStackFormat), count)
            : WinUIResourceStrings.Format(this.ExpandStackFormat, nameof(this.ExpandStackFormat), count);
    }

    internal string FormatHistoryTitle(int count)
    {
        return WinUIResourceStrings.Format(this.HistoryTitleFormat, nameof(this.HistoryTitleFormat), count);
    }

    internal string FormatHistoryOmitted(int count)
    {
        return WinUIResourceStrings.Format(this.HistoryOmittedFormat, nameof(this.HistoryOmittedFormat), count);
    }

    internal string FormatHistoryItem(bool active, Notification content)
    {
        return WinUIResourceStrings.Format(
            this.HistoryItemFormat, nameof(this.HistoryItemFormat), active ? this.HistoryActive : this.HistoryClosed,
            this.GetNotificationName(content));
    }

    internal string GetHistoryMessage(Notification content, bool active, bool failed)
    {
        if (failed)
        {
            return this.ActionFailedMessage;
        }

        return content.Progress switch
        {
            { Value: { } value } => this.FormatProgress(content.Message, value),
            { Value: null } when active && content.Message.Length == 0 => this.Busy,
            _ => content.Message,
        };
    }

    internal string FormatProgress(string message, double progress)
    {
        return message.Length > 0
            ? WinUIResourceStrings.Format(this.ProgressWithMessageFormat, nameof(this.ProgressWithMessageFormat), message, progress)
            : WinUIResourceStrings.Format(this.ProgressFormat, nameof(this.ProgressFormat), progress);
    }

    internal string GetNotificationName(Notification content)
    {
        var severity = content.Severity switch
        {
            NotificationSeverity.Neutral => this.SeverityNeutral,
            NotificationSeverity.Informational => this.SeverityInformational,
            NotificationSeverity.Success => this.SeveritySuccess,
            NotificationSeverity.Warning => this.SeverityWarning,
            NotificationSeverity.Error => this.SeverityError,
            _ => throw new ArgumentOutOfRangeException(nameof(content)),
        };

        return WinUIResourceStrings.Format(this.NotificationNameFormat, nameof(this.NotificationNameFormat), severity, content.Title);
    }
}
