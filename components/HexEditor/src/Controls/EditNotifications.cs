// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Runtime.ExceptionServices;

namespace JPSoftworks.DesktopToolkit.Controls;

internal struct EditNotifications
{
    private List<Exception>? _errors;

    internal void Invoke(Action action)
    {
        this.Invoke(action, static handler => handler());
    }

    internal void Invoke<T>(T? handlers, Action<T> invoke)
        where T : Delegate
    {
        if (handlers is null)
        {
            return;
        }

        foreach (T handler in handlers.GetInvocationList())
        {
            try
            {
                invoke(handler);
            }
            catch (Exception error)
            {
                (this._errors ??= []).Add(error);
            }
        }
    }

    internal readonly void ThrowIfFailed()
    {
        if (this._errors is [var error])
        {
            ExceptionDispatchInfo.Throw(error);
        }

        if (this._errors is not null)
        {
            throw new AggregateException(this._errors);
        }
    }
}
