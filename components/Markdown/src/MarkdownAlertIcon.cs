// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Controls;

internal static class MarkdownAlertIcon
{
    [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(IconElement))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(PathIcon))]
    internal static FrameworkElement? Create(
        object? template,
        ResourceDictionary defaults,
        string key,
        double size,
        Brush foreground,
        bool scaleDefaultPath = false)
    {
        if (size <= 0)
        {
            return null;
        }

        var useDefault = template is null;
        if (useDefault)
        {
            defaults.TryGetValue($"MarkdownAlert{key}Template", out template);
        }

        if (template is not DataTemplate data || data.LoadContent() is not FrameworkElement icon)
        {
            return null;
        }

        if (icon is IconElement symbol)
        {
            symbol.Foreground = foreground;
        }

        AutomationProperties.SetAccessibilityView(icon, AccessibilityView.Raw);

        const double defaultPathSize = 16;
        if (scaleDefaultPath && useDefault && icon is PathIcon && size != defaultPathSize)
        {
            icon.Width = icon.Height = defaultPathSize;
            icon = new Viewbox { Child = icon };
            AutomationProperties.SetAccessibilityView(icon, AccessibilityView.Raw);
        }

        icon.Width = icon.Height = size;
        return icon;
    }
}
