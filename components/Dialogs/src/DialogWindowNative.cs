// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace JPSoftworks.DesktopToolkit.Controls;

internal static partial class DialogWindowNative
{
    private const int WindowOwnerIndex = -8;
    private const uint CloseCommand = 0xF060;
    private const uint GrayedByCommand = 0x0001;
    private const int CbtHook = 5;
    private const int DestroyWindowNotification = 4;
    private const uint EnterSizeMove = 0x0231;
    private const uint ExitSizeMove = 0x0232;
    private const uint DestroyNonClient = 0x0082;

    [ThreadStatic]
    private static Dictionary<nint, Action<bool>>? _moveSizeHandlers;

    [ThreadStatic]
    private static Dictionary<nint, HashSet<nint>>? _ownedDialogs;

    [ThreadStatic]
    private static nint _ownerDestroyHook;

    internal static unsafe void WatchMoveSize(nint window, Action<bool> handler)
    {
        if (SetWindowSubclass(window, &OnWindowMessage, 0, 0) != 0)
        {
            (_moveSizeHandlers ??= new())[window] = handler;
        }
    }

    internal static unsafe void UnwatchMoveSize(nint window)
    {
        if (_moveSizeHandlers?.Remove(window) == true)
        {
            _ = RemoveWindowSubclass(window, &OnWindowMessage, 0);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint OnWindowMessage(nint window, uint message, nuint wParam, nint lParam, nuint id, nuint data)
    {
        if (message is EnterSizeMove or ExitSizeMove && _moveSizeHandlers?.TryGetValue(window, out var handler) == true)
        {
            handler(message == EnterSizeMove);
        }
        else if (message == DestroyNonClient)
        {
            UnwatchMoveSize(window);
        }

        return DefSubclassProc(window, message, wParam, lParam);
    }

    internal static void SetOwner(nint window, nint owner)
    {
        if (owner == 0)
        {
            throw new ArgumentException("The owner window handle is invalid.", nameof(owner));
        }

        var previous = SetNativeOwner(window, owner);
        var error = Marshal.GetLastPInvokeError();
        if (previous == 0 && error != 0)
        {
            throw new Win32Exception(error);
        }
    }

    internal static unsafe void WatchOwner(nint owner, nint dialog)
    {
        var thread = GetCurrentThreadId();
        if (GetWindowThreadProcessId(owner, 0) != thread)
        {
            throw new InvalidOperationException("The dialog and its owner window must share a UI thread.");
        }

        if (_ownerDestroyHook == 0)
        {
            _ownerDestroyHook = SetWindowsHookEx(CbtHook, &OnCbtNotification, 0, thread);
            if (_ownerDestroyHook == 0)
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError(), "The dialog could not monitor its owner's shutdown.");
            }
        }

        _ownedDialogs ??= new();
        if (!_ownedDialogs.TryGetValue(owner, out var dialogs))
        {
            dialogs = [];
            _ownedDialogs.Add(owner, dialogs);
        }

        dialogs.Add(dialog);
    }

    internal static void UnwatchOwner(nint owner, nint dialog)
    {
        if (_ownedDialogs?.TryGetValue(owner, out var dialogs) == true && dialogs.Remove(dialog) && dialogs.Count == 0)
        {
            _ownedDialogs.Remove(owner);
        }

        if (_ownedDialogs?.Count == 0 && _ownerDestroyHook != 0 && UnhookWindowsHookEx(_ownerDestroyHook) != 0)
        {
            _ownerDestroyHook = 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint OnCbtNotification(int code, nuint wParam, nint lParam)
    {
        var result = CallNextHookEx(0, code, wParam, lParam);
        if (result == 0 && code == DestroyWindowNotification && _ownedDialogs?.Remove((nint)wParam, out var dialogs) == true)
        {
            // Keep each WinUI window alive until it can close on its dispatcher.
            foreach (var dialog in dialogs)
            {
                SetNativeOwner(dialog, 0);
            }
        }

        return result;
    }

    private static nint SetNativeOwner(nint window, nint owner)
    {
        return IntPtr.Size == 8 ? SetWindowLongPtr(window, WindowOwnerIndex, owner) : SetWindowLong(window, WindowOwnerIndex, (int)owner);
    }

    internal static void SetCloseEnabled(nint window, bool enabled)
    {
        var menu = GetSystemMenu(window, 0);
        if (menu != 0)
        {
            EnableMenuItem(menu, CloseCommand, enabled ? 0 : GrayedByCommand);
        }
    }

    internal static bool IsEnabled(nint window)
    {
        return IsWindowEnabled(window) != 0;
    }

    internal static int SetCloaked(nint window, bool cloaked)
    {
        const uint cloak = 13;
        return DwmSetWindowAttribute(window, cloak, cloaked ? 1 : 0, sizeof(int));
    }

    internal static void SetEnabled(nint window, bool enabled)
    {
        EnableWindow(window, enabled ? 1 : 0);
    }

    internal static bool IsAlive(nint window)
    {
        return IsWindow(window) != 0;
    }

    internal static bool IsActive(nint window)
    {
        return GetActiveWindow() == window;
    }

    internal static void Activate(nint window)
    {
        SetActiveWindow(window);
    }

    [LibraryImport("comctl32.dll")]
    private static unsafe partial int SetWindowSubclass(
        nint window,
        delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nuint, nuint, nint> procedure,
        nuint id,
        nuint data);

    [LibraryImport("comctl32.dll")]
    private static unsafe partial int RemoveWindowSubclass(
        nint window,
        delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nuint, nuint, nint> procedure,
        nuint id);

    [LibraryImport("comctl32.dll")]
    private static partial nint DefSubclassProc(nint window, uint message, nuint wParam, nint lParam);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(nint window, uint attribute, in int value, uint size);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    private static partial nint SetWindowLongPtr(nint window, int index, nint value);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
    private static partial int SetWindowLong(nint window, int index, int value);

    [LibraryImport("user32.dll")]
    private static partial nint GetSystemMenu(nint window, int revert);

    [LibraryImport("user32.dll")]
    private static partial int EnableMenuItem(nint menu, uint item, uint flags);

    [LibraryImport("user32.dll")]
    private static partial int IsWindowEnabled(nint window);

    [LibraryImport("user32.dll")]
    private static partial int EnableWindow(nint window, int enabled);

    [LibraryImport("user32.dll")]
    private static partial int IsWindow(nint window);

    [LibraryImport("user32.dll")]
    private static partial nint GetActiveWindow();

    [LibraryImport("user32.dll")]
    private static partial nint SetActiveWindow(nint window);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowsHookExW", SetLastError = true)]
    private static unsafe partial nint SetWindowsHookEx(
        int hook,
        delegate* unmanaged[Stdcall]<int, nuint, nint, nint> procedure,
        nint module,
        uint threadId);

    [LibraryImport("user32.dll")]
    private static partial int UnhookWindowsHookEx(nint hook);

    [LibraryImport("user32.dll")]
    private static partial nint CallNextHookEx(nint hook, int code, nuint wParam, nint lParam);

    [LibraryImport("kernel32.dll")]
    private static partial uint GetCurrentThreadId();

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(nint window, nint processId);
}
