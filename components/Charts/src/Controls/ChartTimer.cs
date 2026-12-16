// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Dispatching;

namespace JPSoftworks.DesktopToolkit.Charts;

internal static class ChartTimer
{
    // A native dispatcher timer retains its Tick delegate even when stopped.
    internal static DispatcherQueueTimer Create<T>(DispatcherQueue queue, T owner, Action<T, DispatcherQueueTimer, object> tick)
        where T : class
    {
        var target = new WeakReference<T>(owner);
        var timer = queue.CreateTimer();
        timer.Tick += (sender, args) =>
        {
            if (target.TryGetTarget(out var current))
            {
                tick(current, sender, args);
            }
            else
            {
                sender.Stop();
            }
        };
        return timer;
    }
}
