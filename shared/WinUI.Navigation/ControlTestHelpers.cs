// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Controls.Testing;

internal static class ControlTestHelpers
{
    internal static async Task WaitForLayoutAsync(FrameworkElement element)
    {
        element.UpdateLayout();
        var idle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Check(element.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => idle.SetResult()),
            "Could not wait for queued layout events.");
        await idle.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    internal static async Task WaitUntilAsync(Func<bool> ready, string failure)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!ready())
        {
            if (DateTime.UtcNow >= deadline)
            {
                throw new InvalidOperationException(failure);
            }

            await Task.Delay(20);
        }
    }

    internal static T Find<T>(DependencyObject root, string id) where T : UIElement =>
        FindElement<T>(root, id) ?? throw new InvalidOperationException($"Missing automation element {id}.");

    internal static T? FindElement<T>(DependencyObject root, string id) where T : UIElement
    {
        if (root is T element && AutomationProperties.GetAutomationId(element) == id)
        {
            return element;
        }

        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            if (FindElement<T>(VisualTreeHelper.GetChild(root, index), id) is { } child)
            {
                return child;
            }
        }

        return null;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    internal static T FindPart<T>(Control control, string name) where T : FrameworkElement
    {
        var root = (FrameworkElement)VisualTreeHelper.GetChild(control, 0);
        return (root.Name == name ? root as T : root.FindName(name) as T)
            ?? throw new InvalidOperationException($"Missing template part {name}.");
    }

    internal static void Check(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
