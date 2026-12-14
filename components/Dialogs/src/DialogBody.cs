// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using WinRT;

namespace JPSoftworks.DesktopToolkit.Controls;

internal static class DialogBody
{
    [DynamicWindowsRuntimeCast(typeof(TextBox))]
    [DynamicWindowsRuntimeCast(typeof(PasswordBox))]
    internal static bool TryFocus(Control? field, bool selectAll)
    {
        if (field?.Focus(FocusState.Programmatic) != true)
        {
            return false;
        }

        if (selectAll)
        {
            switch (field)
            {
                case TextBox text:
                    text.SelectAll();
                    break;
                case PasswordBox password:
                    password.SelectAll();
                    break;
            }
        }

        return true;
    }

    internal static void UpdateError(TextBlock? text, string? message)
    {
        if (text is null)
        {
            return;
        }

        text.Text = message ?? string.Empty;
        text.Visibility = string.IsNullOrEmpty(message) ? Visibility.Collapsed : Visibility.Visible;
        if (text.Visibility == Visibility.Visible && text.IsLoaded)
        {
            FrameworkElementAutomationPeer.CreatePeerForElement(text)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }
    }
}
