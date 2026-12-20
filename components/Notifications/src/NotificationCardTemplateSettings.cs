// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;
using System.Runtime.CompilerServices;
using JPSoftworks.DesktopToolkit.Notifications;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Provides live values for a <see cref="NotificationCard"/> template.</summary>
[WinRT.GeneratedBindableCustomProperty]
public sealed partial class NotificationCardTemplateSettings : INotifyPropertyChanged
{
    /// <summary>Gets the current notification title for template bindings.</summary>
    public string Title
    {
        get;
        internal set => this.Set(ref field, value);
    } = string.Empty;

    /// <summary>Gets the current notification body for template bindings.</summary>
    public string Message
    {
        get;
        internal set => this.Set(ref field, value);
    } = string.Empty;

    /// <summary>Gets the current notification's semantic severity.</summary>
    public NotificationSeverity Severity
    {
        get;
        internal set => this.Set(ref field, value);
    }

    /// <summary>Gets the resolved custom icon source, or null when the severity default is used.</summary>
    public IconSource? IconSource
    {
        get;
        internal set => this.Set(ref field, value);
    }

    /// <summary>Gets whether a custom or non-neutral severity icon is available.</summary>
    public bool HasIcon
    {
        get;
        internal set => this.Set(ref field, value);
    }

    /// <summary>Gets whether the template should offer an icon close button.</summary>
    public bool IsClosable
    {
        get;
        internal set => this.Set(ref field, value);
    }

    /// <summary>Gets the instance dismissal label, or the localized default when none is supplied.</summary>
    public string DismissLabel
    {
        get;
        internal set => this.Set(ref field, value);
    } = string.Empty;

    /// <summary>Gets the localized accessible name for icon dismissal.</summary>
    public string DismissNotificationText
    {
        get;
        internal set => this.Set(ref field, value);
    } = string.Empty;

    /// <summary>Gets whether a notification action is running.</summary>
    public bool IsActionRunning
    {
        get;
        internal set => this.Set(ref field, value);
    }

    /// <summary>Gets the completion fraction from zero to one, or zero when no fraction is available.</summary>
    public double ProgressValue
    {
        get;
        internal set => this.Set(ref field, value);
    }

    /// <summary>Gets the localized progress text or indeterminate-progress message.</summary>
    public string ProgressLabel
    {
        get;
        internal set => this.Set(ref field, value);
    } = string.Empty;

    /// <summary>Gets the localized accessible name for determinate progress.</summary>
    public string ProgressText
    {
        get;
        internal set => this.Set(ref field, value);
    } = string.Empty;

    /// <summary>Gets whether the notification has progress without a completion fraction.</summary>
    public bool IsIndeterminate
    {
        get;
        internal set => this.Set(ref field, value);
    }

    /// <summary>Gets the localized accessible name for indeterminate progress.</summary>
    public string BusyText
    {
        get;
        internal set => this.Set(ref field, value);
    } = string.Empty;

    /// <summary>Gets the effective detail spacing, or zero when the detail region is empty.</summary>
    public double ContentSpacing
    {
        get;
        internal set => this.Set(ref field, value);
    }

    internal NotificationCardTemplateSettings()
    {
    }

    /// <summary>Occurs when a template value changes.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (!EqualityComparer<T>.Default.Equals(field, value))
        {
            field = value;
            this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }
}
