// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit;

internal static class ElementLifetime
{
    // Unloaded is queued and can arrive on either side of the next Loaded (microsoft-ui-xaml#1900).
    internal static bool IsConnected(FrameworkElement element) =>
        element.IsLoaded || VisualTreeHelper.GetParent(element) is not null;

    internal static void OnDetached(FrameworkElement element, Action detach)
    {
        element.Unloaded += (_, _) =>
        {
            if (!IsConnected(element))
            {
                detach();
            }
        };
    }

    // Attach once per root. Refresh parent-dependent state on every load, including the first.
    internal static void Observe(FrameworkElement element, Action attach, Action detach, Action? refresh = null)
    {
        XamlRoot? root = null;
        element.Loaded += (_, _) => Connect();
        OnDetached(element, Disconnect);
        Connect();

        void Connect()
        {
            if (!element.IsLoaded || element.XamlRoot is not { } current)
            {
                return;
            }

            if (!ReferenceEquals(root, current))
            {
                Disconnect();
                root = current;
                attach();
            }

            refresh?.Invoke();
        }

        void Disconnect()
        {
            if (root is not null)
            {
                root = null;
                detach();
            }
        }
    }
}
