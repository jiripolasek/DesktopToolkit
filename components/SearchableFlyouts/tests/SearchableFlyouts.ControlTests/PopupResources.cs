// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;
using System.Runtime.InteropServices;

namespace JPSoftworks.DesktopToolkit.Controls.SearchableFlyouts.ControlTests;

internal enum PopupWindowKind
{
    Popup,
    InputSite,
    Message
}

internal readonly record struct PopupWindow(nint Handle, PopupWindowKind Kind);

internal readonly record struct PopupResources(int PopupWindows, int InputSites, int MessageWindows, int CompositionHandles)
{
    internal int VisiblePopupWindows { get; private init; }

    internal static PopupResources Capture()
    {
        return Capture(out _);
    }

    internal static HashSet<PopupWindow> CaptureWindows()
    {
        var windows = new HashSet<PopupWindow>();
        Capture(out _, windows);
        return windows;
    }

    internal static PopupResources Capture(out nint visiblePopup, HashSet<PopupWindow>? windows = null)
    {
        windows?.Clear();
        var seen = new HashSet<nint>();
        var popups = 0;
        var inputSites = 0;
        var messageWindows = 0;
        var visibleCount = 0;
        nint visible = 0;
        CountChildren(0);
        CountChildren(-3); // HWND_MESSAGE includes message-only input windows.
        visiblePopup = visible;
        var compositionHandles = PopupResourceNative.CountCompositionHandles();
        if (compositionHandles == 0)
        {
            throw new InvalidOperationException("The test window has no observable Composition handles.");
        }

        return new(popups, inputSites, messageWindows, compositionHandles) { VisiblePopupWindows = visibleCount };

        unsafe void CountChildren(nint parent)
        {
            char* name = stackalloc char[256];
            nint hwnd = 0;
            while ((hwnd = PopupResourceNative.FindWindowExW(parent, hwnd, 0, 0)) != 0)
            {
                PopupResourceNative.GetWindowThreadProcessId(hwnd, out var owner);
                if (owner != Environment.ProcessId || !seen.Add(hwnd))
                {
                    continue;
                }

                var length = PopupResourceNative.GetClassNameW(hwnd, name, 256);
                var className = new ReadOnlySpan<char>(name, length);
                if (className.EndsWith("PopupWindowSiteBridge", StringComparison.Ordinal))
                {
                    popups++;
                    windows?.Add(new(hwnd, PopupWindowKind.Popup));
                    if (PopupResourceNative.IsWindowVisible(hwnd) != 0)
                    {
                        visible = hwnd;
                        visibleCount++;
                    }
                }
                else if (className.EndsWith("InputSiteWindowClass", StringComparison.Ordinal))
                {
                    inputSites++;
                    windows?.Add(new(hwnd, PopupWindowKind.InputSite));
                }
                else if (className.EndsWith("MITMessageOnlyWindowClass", StringComparison.Ordinal))
                {
                    messageWindows++;
                    windows?.Add(new(hwnd, PopupWindowKind.Message));
                }

                CountChildren(hwnd);
            }
        }
    }

    internal bool WindowsFitWithin(PopupResources limit)
    {
        return this.PopupWindows <= limit.PopupWindows
               && this.InputSites <= limit.InputSites
               && this.MessageWindows <= limit.MessageWindows;
    }

    internal bool FitsWithin(PopupResources limit)
    {
        return this.WindowsFitWithin(limit) && this.CompositionHandles <= limit.CompositionHandles;
    }
}

internal static unsafe partial class PopupResourceNative
{
    internal static int CountCompositionHandles()
    {
        const uint captureHandles = 4;
        const uint walkHandles = 2;
        const int noMoreItems = 259;
        nint currentProcess = -1;
        Check(PssCaptureSnapshot(currentProcess, captureHandles, 0, out var snapshot));
        try
        {
            Check(PssWalkMarkerCreate(0, out var marker));
            try
            {
                var count = 0;
                int status;
                while ((status = PssWalkSnapshot(snapshot, walkHandles, marker, out var entry, (uint)sizeof(HandleEntry))) == 0)
                {
                    var name = new ReadOnlySpan<char>(entry.TypeName, entry.TypeNameLength / sizeof(char));
                    if (name.TrimEnd('\0').SequenceEqual("Composition"))
                    {
                        count++;
                    }
                }

                if (status != noMoreItems)
                {
                    Check(status);
                }

                return count;
            }
            finally
            {
                Check(PssWalkMarkerFree(marker));
            }
        }
        finally
        {
            Check(PssFreeSnapshot(currentProcess, snapshot));
        }
    }

    private static void Check(int status)
    {
        if (status != 0)
        {
            throw new Win32Exception(status);
        }
    }

    [LibraryImport("user32.dll")]
    internal static partial nint FindWindowExW(nint parent, nint after, nint className, nint title);

    [LibraryImport("user32.dll")]
    internal static partial uint GetWindowThreadProcessId(nint hwnd, out uint processId);

    [LibraryImport("user32.dll")]
    internal static partial int IsWindowVisible(nint hwnd);

    [LibraryImport("user32.dll")]
    internal static partial int GetClassNameW(nint hwnd, char* name, int capacity);

    [LibraryImport("kernel32.dll")]
    private static partial int PssCaptureSnapshot(nint process, uint flags, uint contextFlags, out nint snapshot);

    [LibraryImport("kernel32.dll")]
    private static partial int PssWalkMarkerCreate(nint allocator, out nint marker);

    [LibraryImport("kernel32.dll")]
    private static partial int PssWalkSnapshot(nint snapshot, uint kind, nint marker, out HandleEntry entry, uint size);

    [LibraryImport("kernel32.dll")]
    private static partial int PssWalkMarkerFree(nint marker);

    [LibraryImport("kernel32.dll")]
    private static partial int PssFreeSnapshot(nint process, nint snapshot);

    // PSS_HANDLE_ENTRY layout from processsnapshot.h for the x64 and ARM64 test hosts.
    [StructLayout(LayoutKind.Explicit, Size = 136)]
    private struct HandleEntry
    {
        [FieldOffset(56)] public ushort TypeNameLength;
        [FieldOffset(64)] public char* TypeName;
    }
}
