// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Windows.UI.ViewManagement;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Specifies when the chart may animate data and inspection changes.</summary>
public enum ChartAnimationMode
{
    /// <summary>Follow the Windows animation preference.</summary>
    System,

    /// <summary>Allow transitions even when Windows animations are off. Zero durations still snap.</summary>
    Always,

    /// <summary>Apply changes immediately.</summary>
    Never,
}

/// <summary>Configures transitions on a chart.</summary>
public static class ChartMotion
{
    /// <summary>Identifies the Mode attached property.</summary>
    public static readonly DependencyProperty ModeProperty = DependencyProperty.RegisterAttached(
        "Mode", typeof(ChartAnimationMode), typeof(ChartMotion), ChartProperty.Metadata(
            ChartAnimationMode.System, static target => target switch
            {
                ChartBase => ChartBase.AnimationModeProperty,
                ChartRangeBase => ChartRangeBase.AnimationModeProperty,
                _ => null,
            }));

    /// <summary>Gets the chart animation policy. The default is System.</summary>
    public static ChartAnimationMode GetMode(DependencyObject chart)
    {
        return (ChartAnimationMode)chart.GetValue(ModeProperty);
    }

    /// <summary>Sets the chart animation policy.</summary>
    public static void SetMode(DependencyObject chart, ChartAnimationMode mode)
    {
        chart.SetValue(ModeProperty, mode);
    }

    internal static bool AllowsAnimations(DependencyObject chart, bool systemEnabled)
    {
        return GetMode(chart) switch
        {
            ChartAnimationMode.Always => true,
            ChartAnimationMode.Never => false,
            _ => systemEnabled,
        };
    }
}

internal sealed class ChartMotionPreference
{
    private readonly FrameworkElement _owner;
    private readonly Action _finish;
    private readonly UISettings _settings = new();

    private volatile bool _animationsEnabled;

    public bool AnimationsEnabled => this._animationsEnabled;

    public ChartMotionPreference(FrameworkElement owner, Action finish)
    {
        this._owner = owner;
        this._finish = finish;
        this._animationsEnabled = ChartMotion.AllowsAnimations(owner, this._settings.AnimationsEnabled);
        owner.RegisterPropertyChangedCallback(ChartMotion.ModeProperty, (_, _) => this.Refresh());
        ElementLifetime.Observe(owner, this.OnLoaded, this.OnUnloaded);
    }

    private void Refresh()
    {
        this._animationsEnabled = ChartMotion.AllowsAnimations(this._owner, this._settings.AnimationsEnabled);
        if (!this._animationsEnabled)
        {
            this._finish();
        }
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
