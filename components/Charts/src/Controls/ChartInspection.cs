// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Controls interactive data inspection on a chart.</summary>
public static class ChartInspection
{
    /// <summary>Identifies the CrosshairPen attached property.</summary>
    public static readonly DependencyProperty CrosshairPenProperty = DependencyProperty.RegisterAttached(
        "CrosshairPen", typeof(ChartPen), typeof(ChartInspection), ChartProperty.Metadata(
            null, static target => target switch
            {
                SpiderChart => SpiderChart.CrosshairPenProperty,
                LiveAreaGraph => LiveAreaGraph.CrosshairPenProperty,
                LineChart => LineChart.CrosshairPenProperty,
                _ => null,
            }));

    /// <summary>Identifies the IsEnabled attached property. The default is true.</summary>
    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled", typeof(bool), typeof(ChartInspection), ChartProperty.Metadata(
            true, static target => target switch
            {
                ChartBase => ChartBase.IsInspectionEnabledProperty,
                ChartRangeBase => ChartRangeBase.IsInspectionEnabledProperty,
                _ => null,
            }));

    /// <summary>Identifies the HoverDelay attached property. The default is 200 milliseconds.</summary>
    public static readonly DependencyProperty HoverDelayProperty = DependencyProperty.RegisterAttached(
        "HoverDelay", typeof(TimeSpan), typeof(ChartInspection), ChartProperty.Metadata(
            TimeSpan.FromMilliseconds(200), static target => target switch
            {
                ChartBase => ChartBase.InspectionHoverDelayProperty,
                ChartRangeBase => ChartRangeBase.InspectionHoverDelayProperty,
                _ => null,
            }));

    /// <summary>Identifies the TransitionDuration attached property. The default is 90 milliseconds.</summary>
    public static readonly DependencyProperty TransitionDurationProperty = DependencyProperty.RegisterAttached(
        "TransitionDuration", typeof(TimeSpan), typeof(ChartInspection), ChartProperty.Metadata(
            TimeSpan.FromMilliseconds(90), static target => target switch
            {
                ChartBase => ChartBase.InspectorCardTransitionDurationProperty,
                ChartRangeBase => ChartRangeBase.InspectorCardTransitionDurationProperty,
                _ => null,
            }));

    /// <summary>Identifies the ContentTemplate attached property.</summary>
    public static readonly DependencyProperty ContentTemplateProperty = DependencyProperty.RegisterAttached(
        "ContentTemplate", typeof(DataTemplate), typeof(ChartInspection), ChartProperty.Metadata(
            null, static target => target switch
            {
                ChartBase => ChartBase.InspectionTemplateProperty,
                ChartRangeBase => ChartRangeBase.InspectionTemplateProperty,
                _ => null,
            }));

    internal static VirtualKey NavigationKey(FrameworkElement owner, VirtualKey key)
    {
        return owner.FlowDirection == FlowDirection.RightToLeft
            ? key switch
            {
                VirtualKey.Left => VirtualKey.Right,
                VirtualKey.Right => VirtualKey.Left,
                _ => key,
            }
            : key;
    }

    /// <summary>Gets the pen for the inspection guide.</summary>
    public static ChartPen? GetCrosshairPen(DependencyObject chart)
    {
        return (ChartPen?)chart.GetValue(CrosshairPenProperty);
    }

    /// <summary>Sets the pen for the inspection guide. Null restores the default.</summary>
    public static void SetCrosshairPen(DependencyObject chart, ChartPen? value)
    {
        chart.SetValue(CrosshairPenProperty, value);
    }

    /// <summary>Gets the inspector template. Its data is a <see cref="ChartInspectionContent"/>.</summary>
    [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
    public static DataTemplate? GetContentTemplate(DependencyObject chart)
    {
        return (DataTemplate?)chart.GetValue(ContentTemplateProperty);
    }

    /// <summary>Sets the inspector template. Null uses the built-in readout.</summary>
    public static void SetContentTemplate(DependencyObject chart, DataTemplate? template)
    {
        chart.SetValue(ContentTemplateProperty, template);
    }

    /// <summary>Gets whether data inspection is enabled for the chart.</summary>
    public static bool GetIsEnabled(DependencyObject chart)
    {
        return (bool)chart.GetValue(IsEnabledProperty);
    }

    /// <summary>Sets whether data inspection is enabled for the chart.</summary>
    public static void SetIsEnabled(DependencyObject chart, bool value)
    {
        chart.SetValue(IsEnabledProperty, value);
    }

    /// <summary>Gets the delay before a chart opens its inspector on hover.</summary>
    public static TimeSpan GetHoverDelay(DependencyObject chart)
    {
        return (TimeSpan)chart.GetValue(HoverDelayProperty);
    }

    /// <summary>Sets the initial hover delay. A nonpositive delay opens the inspector immediately.</summary>
    public static void SetHoverDelay(DependencyObject chart, TimeSpan value)
    {
        chart.SetValue(HoverDelayProperty, value);
    }

    /// <summary>Gets how quickly the inspector card moves between anchors.</summary>
    public static TimeSpan GetTransitionDuration(DependencyObject chart)
    {
        return (TimeSpan)chart.GetValue(TransitionDurationProperty);
    }

    /// <summary>Sets the inspector card animation time. A nonpositive duration moves it immediately.</summary>
    public static void SetTransitionDuration(DependencyObject chart, TimeSpan value)
    {
        chart.SetValue(TransitionDurationProperty, value);
    }
}
