// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Charts;

// A model handler can commit another change before the chart receives the first one.
internal sealed class ChartChangeQueue<T>
    where T : EventArgs
{
    private bool _notifying;
    private Queue<(T Args, EventHandler<T>? Model, EventHandler<T>? Owner)>? _pending;

    internal void Raise(object model, object owner, T args, EventHandler<T>? modelChanged, EventHandler<T>? ownerChanged)
    {
        if (this._notifying)
        {
            (this._pending ??= new()).Enqueue((args, modelChanged, ownerChanged));
            return;
        }

        this._notifying = true;
        try
        {
            while (true)
            {
                modelChanged?.Invoke(model, args);
                ownerChanged?.Invoke(owner, args);
                if (this._pending is null || !this._pending.TryDequeue(out var next))
                {
                    return;
                }

                (args, modelChanged, ownerChanged) = next;
            }
        }
        finally
        {
            this._pending?.Clear();
            this._notifying = false;
        }
    }
}
