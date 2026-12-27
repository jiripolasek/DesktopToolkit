// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Input;
using WinRT;

namespace JPSoftworks.DesktopToolkit.Controls;

internal static class DialogBody
{
    internal static bool TryFocusFirst(FrameworkElement? scope, bool selectAll = false, FocusState state = FocusState.Programmatic)
    {
        return scope is { Visibility: Visibility.Visible } && TryFocus(FocusManager.FindFirstFocusableElement(scope), selectAll, state);
    }

    [DynamicWindowsRuntimeCast(typeof(UIElement))]
    [DynamicWindowsRuntimeCast(typeof(Hyperlink))]
    [DynamicWindowsRuntimeCast(typeof(TextBox))]
    [DynamicWindowsRuntimeCast(typeof(PasswordBox))]
    internal static bool TryFocus(DependencyObject? target, bool selectAll = false, FocusState state = FocusState.Programmatic)
    {
        if (target is Hyperlink link)
        {
            return link.Focus(state);
        }

        if (target is not UIElement field || (field.FocusState == FocusState.Unfocused && !field.Focus(state)))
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

    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    internal static void IncludeFocusVisual(UIElement sender, BringIntoViewRequestedEventArgs args)
    {
        if (args.Handled || args.TargetElement is not FrameworkElement { FocusState: FocusState.Keyboard } field)
        {
            return;
        }

        // WinUI can include extra space on just one side of the focused control.
        var rect = args.TargetRect;
        if (rect.Top > 0 || rect.Bottom < field.ActualHeight || rect.Left > 0 || rect.Right < field.ActualWidth)
        {
            return;
        }

        var margin = field.FocusVisualMargin;
        var top = Math.Min(rect.Top, margin.Top);
        var bottom = Math.Max(rect.Bottom, field.ActualHeight - margin.Bottom);
        if (top < rect.Top || bottom > rect.Bottom)
        {
            args.TargetRect = new Windows.Foundation.Rect(rect.X, top, rect.Width, bottom - top);
        }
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
            // Announce after the validator returns focus to the invalid field.
            text.DispatcherQueue.TryEnqueue(
                DispatcherQueuePriority.Low, () =>
                {
                    if (text.IsLoaded && text.Visibility == Visibility.Visible && text.Text == message)
                    {
                        FrameworkElementAutomationPeer.CreatePeerForElement(text)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
                    }
                });
        }
    }
}
