// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Shows WinUI windows with an owner.</summary>
public static class WindowExtensions
{
    private static readonly ConditionalWeakTable<Window, Window> ActiveWindows = new();

    /// <summary>Shows a new window modally and completes when the window closes.</summary>
    /// <param name="window">A window configured by the caller, before activation.</param>
    /// <param name="owner">The visible window whose input is blocked during the presentation.</param>
    /// <remarks>
    /// Call on the shared UI thread. The window keeps its content, presenter, title bar and size.
    /// The owner's XAML content is dimmed while the window is open. A canceled close keeps the task pending.
    /// If the owner exits, the child closes even if it would normally cancel the close.
    /// Close the window to finish and read any result from its own properties.
    /// A windowed dialog does not expose its host window. Wait for a modal dialog to close before
    /// using its blocked owner to show a custom window.
    /// If <c>owner.Content?.XamlRoot</c> is null, await this task before opening another modal window.
    /// Opening it from the owner's <c>Activated</c> handler during dismissal can throw <see cref="InvalidOperationException"/>.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="window"/> or <paramref name="owner"/> is null.</exception>
    /// <exception cref="ArgumentException">The window is its own owner.</exception>
    /// <exception cref="InvalidOperationException">
    /// The windows are unavailable or on different UI threads, the child is already visible or in use,
    /// another modal presentation conflicts with this one, or the window cannot be revealed.
    /// </exception>
    /// <exception cref="System.ComponentModel.Win32Exception">Windows could not set the owner or monitor its shutdown.</exception>
    public static Task ShowModalAsync(this Window window, Window owner)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(owner);
        if (ReferenceEquals(window, owner))
        {
            throw new ArgumentException("A window cannot own itself.", nameof(owner));
        }

        return ShowCoreAsync(window, owner);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    private static async Task ShowCoreAsync(Window window, Window owner)
    {
        if (window.DispatcherQueue is not { HasThreadAccess: true } || owner.DispatcherQueue is not { HasThreadAccess: true })
        {
            throw new InvalidOperationException("Show the window on the UI thread shared with its owner.");
        }

        if (ActiveWindows.TryGetValue(window, out _))
        {
            throw new InvalidOperationException("The window already has a pending or active modal presentation.");
        }

        ActiveWindows.Add(window, owner);
        try
        {
            var root = owner.Content?.XamlRoot;
            using var modal = root is null ? null : await ModalPresentation.EnterAsync(root);
            if (owner.AppWindow is not { IsVisible: true } parent || root != owner.Content?.XamlRoot
                || window.AppWindow is not { IsVisible: false })
            {
                throw new InvalidOperationException("Use a new window and a visible owner.");
            }

            var host = new OwnedWindowHost(window, parent, isModal: true)
            {
                IsCallerWindow = true,
                ReleasingOwner = root is null ? null : () => ModalPresentation.BeginClose(root)
            };

            var content = window.Content as FrameworkElement;
            try
            {
                await host.ShowAsync(() =>
                {
                    if (root is not null)
                    {
                        host.UpdateSmokeOverlay(root, enabled: true, brush: null);
                    }

                    if (content is { IsLoaded: false })
                    {
                        content.Loaded += OnLoaded;
                    }
                    else
                    {
                        host.RevealAfterRender();
                    }
                });
            }
            finally
            {
                if (content is not null)
                {
                    content.Loaded -= OnLoaded;
                }
            }

            void OnLoaded(object sender, RoutedEventArgs args)
            {
                content!.Loaded -= OnLoaded;
                host.RevealAfterRender();
            }
        }
        finally
        {
            ActiveWindows.Remove(window);
        }
    }
}
