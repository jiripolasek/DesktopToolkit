// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinRT;

namespace JPSoftworks.DesktopToolkit.Controls;

internal static class DialogStyles
{
    internal static ResourceDictionary CreateSurfaceResources() => new()
    {
        Source = new Uri("ms-appx:///JPSoftworks.DesktopToolkit.Controls.Dialogs/Themes/DialogResources.xaml")
    };

    [DynamicWindowsRuntimeCast(typeof(Style))]
    internal static Setter? FindSetter(Control control, DependencyProperty property)
    {
        var appliedStyle = control.Style;
        if (appliedStyle is null && Application.Current.Resources.TryGetValue(control.GetType(), out var resource))
        {
            appliedStyle = resource as Style;
        }

        return FindSetter(appliedStyle, property);
    }

    [DynamicWindowsRuntimeCast(typeof(Setter))]
    internal static Setter? FindSetter(Style? appliedStyle, DependencyProperty property)
    {
        for (var style = appliedStyle; style is not null; style = style.BasedOn)
        {
            foreach (var setter in style.Setters)
            {
                if (setter is Setter value && value.Property == property)
                {
                    return value;
                }
            }
        }

        return null;
    }
}
