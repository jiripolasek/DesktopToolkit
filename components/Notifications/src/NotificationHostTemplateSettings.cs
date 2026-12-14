// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Provides live values for a <see cref="NotificationHost"/> template.</summary>
[WinRT.GeneratedBindableCustomProperty]
public sealed partial class NotificationHostTemplateSettings : INotifyPropertyChanged
{
    internal NotificationHostTemplateSettings()
    {
    }

    /// <summary>Occurs when a template value changes.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Gets the localized dismissal label for template bindings.</summary>
    public string DismissText
    {
        get;
        internal set => this.Set(ref field, value);
    } = string.Empty;

    /// <summary>Gets the localized dismiss-all label for history template bindings.</summary>
    public string DismissAllText
    {
        get;
        internal set => this.Set(ref field, value);
    } = string.Empty;

    /// <summary>Gets the localized label for clearing closed notifications in the history template.</summary>
    public string ClearHistoryText
    {
        get;
        internal set => this.Set(ref field, value);
    } = string.Empty;

    /// <summary>Gets the localized expansion label for template bindings.</summary>
    public string ExpandStackText
    {
        get;
        internal set => this.Set(ref field, value);
    } = string.Empty;

    /// <summary>Gets the active count formatted for stack template bindings.</summary>
    public string CountText
    {
        get;
        internal set => this.Set(ref field, value);
    } = string.Empty;

    /// <summary>Gets the attached session's total active count, including entries hidden by a collapsed stack.</summary>
    public int ActiveCount
    {
        get;
        internal set => this.Set(ref field, value);
    }

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (!EqualityComparer<T>.Default.Equals(field, value))
        {
            field = value;
            this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }
}
