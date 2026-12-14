// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Controls;

// Visibility changes on a parent do not change the child's Visibility property.
internal sealed class NotificationVisibilityObserver
{
    private readonly List<(UIElement Element, long Token)> _registrations = [];

    [WinRT.DynamicWindowsRuntimeCast(typeof(UIElement))]
    internal void Watch(UIElement start, UIElement? root, DependencyPropertyChangedCallback changed)
    {
        this.Clear();
        for (DependencyObject? current = start; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is UIElement element)
            {
                this._registrations.Add((element, element.RegisterPropertyChangedCallback(UIElement.VisibilityProperty, changed)));
            }

            if (ReferenceEquals(current, root))
            {
                break;
            }
        }
    }

    internal void Clear()
    {
        foreach (var (element, token) in this._registrations)
        {
            element.UnregisterPropertyChangedCallback(UIElement.VisibilityProperty, token);
        }

        this._registrations.Clear();
    }
}
