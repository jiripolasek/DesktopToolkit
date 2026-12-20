// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Runtime.CompilerServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Controls.Testing;

internal static class ControlTestHelpers
{
    internal static Action<string, string?>? OnStep { get; set; }

    internal static Action<string>? OnFailure { get; set; }

    internal static async Task WaitForLayoutAsync(FrameworkElement element)
    {
        element.UpdateLayout();
        var idle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Check(
            element.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => idle.SetResult()),
            "Could not wait for queued layout events.");
        await idle.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    internal static async Task WaitUntilAsync(
        Func<bool> ready,
        string failure,
        [CallerArgumentExpression(nameof(ready))] string? expression = null)
    {
        OnStep?.Invoke("wait", expression);
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!ready())
        {
            if (DateTime.UtcNow >= deadline)
            {
                throw Failure(failure);
            }

            await Task.Delay(20);
        }

        OnStep?.Invoke("ready", null);
    }

    internal static T Find<T>(DependencyObject root, string id)
        where T : UIElement =>
        FindElement<T>(root, id) ?? throw Failure($"Missing automation element {id}.");

    internal static T? FindElement<T>(DependencyObject root, string id)
        where T : UIElement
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
    internal static T FindPart<T>(Control control, string name)
        where T : FrameworkElement
    {
        var root = (FrameworkElement)VisualTreeHelper.GetChild(control, 0);
        return (root.Name == name ? root as T : root.FindName(name) as T) ?? throw Failure($"Missing template part {name}.");
    }

    private static InvalidOperationException Failure(string message)
    {
        OnFailure?.Invoke(message);
        return new InvalidOperationException(message);
    }

    internal static void Check(bool condition, string message, [CallerArgumentExpression(nameof(condition))] string? expression = null)
    {
        if (!condition)
        {
            throw Failure(message);
        }

        OnStep?.Invoke("checked", expression);
    }
}
