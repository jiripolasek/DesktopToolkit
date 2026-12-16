// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Windows.UI.ViewManagement;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Controls chart motion without overriding Windows reduced-motion preferences.</summary>
public static class ChartMotion
{
    /// <summary>Identifies the chart-wide animation switch.</summary>
    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled", typeof(bool), typeof(ChartMotion), new PropertyMetadata(true));

    /// <summary>Gets whether animations are allowed when enabled by Windows.</summary>
    public static bool GetIsEnabled(DependencyObject chart) => (bool)chart.GetValue(IsEnabledProperty);

    /// <summary>Enables or disables data and inspection transitions.</summary>
    public static void SetIsEnabled(DependencyObject chart, bool enabled) => chart.SetValue(IsEnabledProperty, enabled);
}

internal sealed class ChartMotionPreference
{
    private readonly FrameworkElement _owner;
    private readonly Action _finish;
    private readonly UISettings _settings = new();

    private volatile bool _animationsEnabled;

    public bool AnimationsEnabled => this._animationsEnabled;

    private void Refresh()
    {
        this._animationsEnabled = this._settings.AnimationsEnabled && ChartMotion.GetIsEnabled(this._owner);
        if (!this._animationsEnabled)
        {
            this._finish();
        }
    }

    public ChartMotionPreference(FrameworkElement owner, Action finish)
    {
        this._owner = owner;
        this._finish = finish;
        this._animationsEnabled = this._settings.AnimationsEnabled && ChartMotion.GetIsEnabled(owner);
        owner.RegisterPropertyChangedCallback(ChartMotion.IsEnabledProperty, (_, _) => this.Refresh());
        ElementLifetime.Observe(owner, this.OnLoaded, this.OnUnloaded);
    }

    private void OnLoaded()
    {
        this.Refresh();
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
        {
            this._settings.AnimationsEnabledChanged += this.OnChanged;
        }
    }

    private void OnUnloaded()
    {
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
        {
            this._settings.AnimationsEnabledChanged -= this.OnChanged;
        }
    }

    private void OnChanged(UISettings sender, UISettingsAnimationsEnabledChangedEventArgs args)
    {
        this._owner.DispatcherQueue.TryEnqueue(() =>
        {
            if (this._owner.IsLoaded)
            {
                this.Refresh();
            }
        });
    }
}
