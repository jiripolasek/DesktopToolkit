// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using Windows.UI.Core;

namespace JPSoftworks.DesktopToolkit.Controls;

internal static class NavigationVisuals
{
    internal static bool HasNavigationModifier() =>
        IsKeyDown(VirtualKey.Menu)
        || IsKeyDown(VirtualKey.Control)
        || IsKeyDown(VirtualKey.Shift)
        || IsKeyDown(VirtualKey.LeftWindows)
        || IsKeyDown(VirtualKey.RightWindows);

    internal static bool IsKeyDown(VirtualKey key) =>
        (InputKeyboardSource.GetKeyStateForCurrentThread(key) & CoreVirtualKeyStates.Down) != 0;

    internal static void SetButtonLabel(ButtonBase button, string label)
    {
        WinUIResourceStrings.SetDefaultAutomationName(button, label);
        ToolTipService.SetToolTip(button, label);
    }

    internal static void Announce(FrameworkElement source, string? message, string activity)
    {
        if (!string.IsNullOrWhiteSpace(message))
        {
            FrameworkElementAutomationPeer.CreatePeerForElement(source)?.RaiseNotificationEvent(
                AutomationNotificationKind.Other, AutomationNotificationProcessing.ImportantMostRecent, message, activity);
        }
    }

    internal static bool Contains(DependencyObject? root, DependencyObject? element)
    {
        for (; root is not null && element is not null; element = VisualTreeHelper.GetParent(element))
        {
            if (ReferenceEquals(root, element))
            {
                return true;
            }
        }

        return false;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBox))]
    internal static TextBox? FindTextBox(DependencyObject root)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if ((child as TextBox ?? FindTextBox(child)) is { } textBox)
            {
                return textBox;
            }
        }

        return null;
    }

    internal static T? FindDescendant<T>(DependencyObject root, string name)
        where T : FrameworkElement
    {
        if (root is T element && element.Name == name)
        {
            return element;
        }

        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            if (FindDescendant<T>(VisualTreeHelper.GetChild(root, index), name) is { } child)
            {
                return child;
            }
        }

        return null;
    }
}
