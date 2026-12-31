// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Specifies how a chart balances rendering speed and memory use.</summary>
public enum ChartRenderingPreference
{
    /// <summary>Let the chart decide when to cache rendered content. This is the default.</summary>
    Auto,

    /// <summary>Favor faster interaction by retaining rendered content where supported.</summary>
    PreferPerformance,

    /// <summary>Favor lower memory use by drawing without optional navigation caches.</summary>
    PreferMemory,
}

/// <summary>Configures rendering preferences on individual charts.</summary>
public static class ChartRendering
{
    /// <summary>Identifies the Preference attached property.</summary>
    public static readonly DependencyProperty PreferenceProperty = DependencyProperty.RegisterAttached(
        "Preference", typeof(ChartRenderingPreference), typeof(ChartRendering),
        new PropertyMetadata(ChartRenderingPreference.Auto, OnPreferenceChanged));

    /// <summary>Gets the chart's requested rendering preference. The default is Auto.</summary>
    public static ChartRenderingPreference GetPreference(DependencyObject chart)
    {
        return (ChartRenderingPreference)chart.GetValue(PreferenceProperty);
    }

    /// <summary>Sets the rendering preference. Charts without optional caches keep their normal rendering path.</summary>
    public static void SetPreference(DependencyObject chart, ChartRenderingPreference value)
    {
        chart.SetValue(PreferenceProperty, value);
    }

    private static void OnPreferenceChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (sender is ScatterChart scatter)
        {
            scatter.OnRenderingPreferenceChanged();
        }
        else if (sender is LineChart line)
        {
            line.OnRenderingPreferenceChanged();
        }
    }
}
