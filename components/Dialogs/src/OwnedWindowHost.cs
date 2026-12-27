// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using WinRT.Interop;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Manages the lifetime of one owned window, independently of its content.</summary>
internal sealed class OwnedWindowHost(Window window, AppWindow owner, bool isModal, Func<nint, bool, int>? setCloaked = null)
{
    private static readonly ConcurrentDictionary<nint, byte> ActiveModalWindows = new();

    private readonly AppWindow _appWindow = window.AppWindow;
    private readonly Func<nint, bool, int> _setCloaked = setCloaked ?? DialogWindowNative.SetCloaked;
    private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private nint _handle;
    private nint _ownerHandle;
    private bool _restoreOwnerInput;
    private bool _ownerClosing;
    private bool _destroyed;
    private bool _hidden;
    private bool _revealed;
    private Func<bool>? _tryPark;
    private Exception? _failure;
    private DialogSmokeOverlay? _overlay;
    private DispatcherQueueTimer? _revealTimeout;
    private Func<bool>? _resize;
    private Action? _onRevealed;

    internal bool IsClosing { get; private set; }

    internal bool IsCallerWindow { get; init; }

    internal Action? ReleasingOwner { get; init; }

    internal Func<Task>? DismissOnOwnerClosing { get; init; }

    internal static AppWindow GetWindowOwner(WindowId? ownerId)
    {
        return ownerId is { } id && AppWindow.GetFromWindowId(id) is { } ownerWindow
            ? ownerWindow
            : throw new InvalidOperationException("The owner must be hosted in a desktop window.");
    }

    internal async Task ShowAsync(Action configure)
    {
        if (this._handle != 0 || this.IsClosing)
        {
            throw new InvalidOperationException("An owned window can only be shown once.");
        }

        var accepted = false;
        var registered = false;
        var watching = false;
        var observing = false;
        var parked = false;
        window.Closed += this.OnWindowClosed;
        try
        {
            this._ownerHandle = Win32Interop.GetWindowFromWindowId(owner.Id);
            if (this._ownerHandle == 0)
            {
                throw new InvalidOperationException("The owner must have a valid desktop window handle.");
            }

            if (isModal)
            {
                registered = ActiveModalWindows.TryAdd(this._ownerHandle, 0);
                if (!registered)
                {
                    throw new InvalidOperationException("A modal window is already open for this owner.");
                }
            }

            this._handle = WindowNative.GetWindowHandle(window);
            DialogWindowNative.WatchOwner(this._ownerHandle, this._handle, this.IsCallerWindow ? this.BeforeCallerDestroy : null);
            watching = true;
            DialogWindowNative.SetOwner(this._handle, this._ownerHandle);
            accepted = true;
            owner.Destroying += this.OnOwnerDestroying;
            observing = true;
            this._appWindow.Destroying += this.OnWindowDestroying;
            if (this._setCloaked(this._handle, true) >= 0)
            {
                // Never leave an invisible modal blocking the owner if rendering is suspended.
                this._revealTimeout = window.DispatcherQueue.CreateTimer();
                this._revealTimeout.Interval = TimeSpan.FromSeconds(1);
                this._revealTimeout.IsRepeating = false;
                this._revealTimeout.Tick += this.RevealWindow;
            }
            else
            {
                this._revealed = true;
            }

            configure();
            if (!this.IsClosing && isModal && DialogWindowNative.IsEnabled(this._ownerHandle))
            {
                this._restoreOwnerInput = true;
                DialogWindowNative.SetEnabled(this._ownerHandle, false);
            }

            if (!this.IsClosing)
            {
                this._revealTimeout?.Start();
                window.Activate();
            }

            await this._completion.Task;
            if (this._hidden && !this._destroyed && !this._ownerClosing && this._tryPark is { } park)
            {
                parked = park();
            }
        }
        finally
        {
            this.IsClosing = true;
            this.StopWaitingForFrame();
            window.Closed -= this.OnWindowClosed;
            try
            {
                this.RestoreOwnerInput();
                if (!parked && (accepted || !this.IsCallerWindow) && !this._destroyed && !this._ownerClosing)
                {
                    this.CloseWindow();
                }
            }
            finally
            {
                if (observing && !this._ownerClosing)
                {
                    owner.Destroying -= this.OnOwnerDestroying;
                }

                if (parked)
                {
                    // The parked window takes over the native owner watch.
                    this._appWindow.Destroying -= this.OnWindowDestroying;
                }
                else if (watching)
                {
                    DialogWindowNative.UnwatchOwner(this._ownerHandle, this._handle);
                }

                if (registered)
                {
                    ActiveModalWindows.TryRemove(this._ownerHandle, out _);
                }
            }
        }
    }

    internal void UpdateSmokeOverlay(XamlRoot root, bool enabled, Brush? brush)
    {
        if (isModal && enabled && !this.IsClosing && !this._hidden)
        {
            this._overlay ??= new DialogSmokeOverlay(root);
            this._overlay.Show(brush);
        }
        else
        {
            this._overlay?.Hide();
        }
    }

    internal void RevealAfterRender(Func<bool>? resize = null, Action? onRevealed = null)
    {
        if (this.IsClosing || this._hidden)
        {
            return;
        }

        if (this._revealTimeout is null)
        {
            onRevealed?.Invoke();
            return;
        }

        // Rendered is shared by the UI thread. Subscribe only once this window's content is ready.
        this._resize = resize;
        this._onRevealed = onRevealed;
        CompositionTarget.Rendered -= this.RevealWindow;
        CompositionTarget.Rendered += this.RevealWindow;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(OverlappedPresenter))]
    internal void Activate()
    {
        if (this.IsClosing || this._hidden || this._revealTimeout is not null
            || !this._appWindow.IsVisible || !DialogWindowNative.IsEnabled(this._handle))
        {
            return;
        }

        if (this._appWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
        {
            presenter.Restore();
        }

        window.Activate();
    }

    internal void Close(Exception? error = null, Func<bool>? tryPark = null)
    {
        if (this.IsClosing)
        {
            return;
        }

        this.IsClosing = true;
        this._failure = error;
        if (isModal && !this.IsCallerWindow && error is null && this._revealed && tryPark is not null)
        {
            this._tryPark = tryPark;
            this.Hide();
            if (!this._ownerClosing && !this._destroyed)
            {
                this.Complete();
            }

            return;
        }

        this.ReturnToOwner();
        if (!this._destroyed && !this._ownerClosing)
        {
            this.CloseWindow();
        }
    }

    private void CloseWindow()
    {
        if (this.IsCallerWindow)
        {
            // Only owner shutdown and failed presentation can override the caller's veto.
            window.Closed += CommitClose;
        }

        try
        {
            window.Close();
        }
        finally
        {
            window.Closed -= CommitClose;
        }

        static void CommitClose(object sender, WindowEventArgs args) => args.Handled = false;
    }

    internal void Hide(nint activeAtClose = 0)
    {
        if (this._hidden || this._destroyed)
        {
            return;
        }

        // Owner activation can reenter Activate before the window is hidden.
        this._hidden = true;
        this.StopWaitingForFrame();
        this.ReturnToOwner(activeAtClose);
        if (!this._destroyed && this._appWindow.IsVisible)
        {
            // Start the Windows transition while the last XAML frame is still intact.
            this._appWindow.Hide();
        }
    }

    private void ReturnToOwner(nint activeAtClose = 0)
    {
        var activate = !this._ownerClosing && DialogWindowNative.IsActive(this._handle);
        this.RestoreOwnerInput();
        if (activate && !this._ownerClosing)
        {
            var target = activeAtClose != 0 && activeAtClose != this._handle && DialogWindowNative.IsEnabled(activeAtClose)
                ? activeAtClose : this._ownerHandle;
            if (DialogWindowNative.IsEnabled(target))
            {
                DialogWindowNative.Activate(target);
            }
        }
    }

    private void RestoreOwnerInput()
    {
        this._overlay?.Hide();
        if (this._restoreOwnerInput && !this._ownerClosing)
        {
            this._restoreOwnerInput = false;
            this.ReleasingOwner?.Invoke();
            DialogWindowNative.SetEnabled(this._ownerHandle, true);
        }
    }

    private void OnWindowClosed(object sender, WindowEventArgs args)
    {
        // Later handlers can still cancel a caller-owned window close.
        if (this.IsCallerWindow)
        {
            return;
        }

        this.IsClosing = true;
        this.Hide();
    }

    private void BeforeCallerDestroy()
    {
        // Closed can be vetoed. By AppWindow.Destroying, Windows has already picked the next active window.
        if (!this._restoreOwnerInput || this._ownerClosing)
        {
            return;
        }

        try
        {
            this.ReturnToOwner();
        }
        catch (Exception error)
        {
            // Never propagate an exception through the native hook.
            this._failure ??= error;
        }
    }

    private void OnWindowDestroying(AppWindow sender, object args)
    {
        this._appWindow.Destroying -= this.OnWindowDestroying;
        this.IsClosing = true;
        this._destroyed = true;
        this.ReturnToOwner();
        this.Complete();
    }

    private void Complete()
    {
        if (this._failure is { } error)
        {
            this._completion.TrySetException(error);
        }
        else
        {
            this._completion.TrySetResult();
        }
    }

    private void OnOwnerDestroying(AppWindow sender, object args)
    {
        owner.Destroying -= this.OnOwnerDestroying;
        this._ownerClosing = true;
        this.IsClosing = true;
        this._overlay?.Hide();
        if (!this._destroyed && DialogWindowNative.IsAlive(this._handle) && window.DispatcherQueue.TryEnqueue(this.CloseAfterOwner))
        {
            return;
        }

        this.Complete();
    }

    private async void CloseAfterOwner()
    {
        if (this._destroyed || !DialogWindowNative.IsAlive(this._handle))
        {
            this.Complete();
            return;
        }

        if (this.DismissOnOwnerClosing is { } dismiss)
        {
            try
            {
                // A veto or deferral must not keep an orphaned window alive.
                var pending = dismiss();
                if (await Task.WhenAny(pending, Task.Delay(TimeSpan.FromSeconds(1))) == pending)
                {
                    await pending;
                }
            }
            catch (Exception error)
            {
                this._failure ??= error;
            }
        }

        if (!this._destroyed)
        {
            try
            {
                this.CloseWindow();
            }
            catch (Exception error)
            {
                this._failure ??= error;
                this.Complete();
            }
        }
    }

    private void StopWaitingForFrame()
    {
        if (this._revealTimeout is { } timer)
        {
            CompositionTarget.Rendered -= this.RevealWindow;
            timer.Stop();
            timer.Tick -= this.RevealWindow;
            this._revealTimeout = null;
            this._resize = null;
            this._onRevealed = null;
        }
    }

    private void RevealWindow(object? sender, object args)
    {
        if (this._revealTimeout is null || this.IsClosing)
        {
            return;
        }

        // Wait for the resized frame without delaying the fallback timer.
        if (!ReferenceEquals(sender, this._revealTimeout) && this._resize?.Invoke() == true)
        {
            return;
        }

        var onRevealed = this._onRevealed;
        this.StopWaitingForFrame();
        var hr = this._setCloaked(this._handle, false);
        if (hr < 0)
        {
            this.Close(new InvalidOperationException(
                $"The owned window could not be shown (HRESULT 0x{hr:X8}).", Marshal.GetExceptionForHR(hr, -1)));
            return;
        }

        this._revealed = true;
        onRevealed?.Invoke();
    }
}
