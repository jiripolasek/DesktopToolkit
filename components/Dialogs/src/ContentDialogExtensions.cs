// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Shows WinUI content dialogs in an owner's XAML root or a separate owned window.</summary>
public static class ContentDialogExtensions
{
    /// <summary>Shows the dialog in the loaded owner's XAML root.</summary>
    /// <remarks>
    /// You can reopen a dialog declared in the owner's XAML after the previous call completes.
    /// For a toolkit Dialog, this overload applies the requested size to the visible surface.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="dialog"/> or <paramref name="owner"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    /// The owner is not loaded in a XamlRoot, the call is on the wrong UI thread, or another presentation conflicts with this one.
    /// </exception>
    public static Task<ContentDialogResult> ShowAsync(this ContentDialog dialog, FrameworkElement owner)
    {
        return new DialogPresenter(owner).ShowAsync(dialog);
    }

    /// <summary>Shows a new dialog in a modal window and dims the owner.</summary>
    /// <remarks>
    /// Leave <see cref="UIElement.XamlRoot"/> unset. The toolkit may reuse the window and its XAML root
    /// for the next modal dialog on this owner. Use the dialog's Closed event for per-dialog cleanup.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="dialog"/> or <paramref name="owner"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    /// The dialog has a parent or a XamlRoot, the owner is not loaded or cannot host the window on this thread,
    /// another presentation conflicts with this one, or the window cannot be revealed.
    /// </exception>
    /// <exception cref="System.ComponentModel.Win32Exception">Windows could not set the owner or monitor its shutdown.</exception>
    public static Task<ContentDialogResult> ShowWindowAsync(this ContentDialog dialog, FrameworkElement owner)
    {
        return dialog.ShowWindowAsync(owner, DialogWindowMode.Modal);
    }

    /// <summary>Shows a dialog in a modal or modeless window owned by the caller.</summary>
    /// <remarks>
    /// A repeat modeless call with the same dialog and owner root activates the window and returns the original task.
    /// A modal window and its XAML root may be reused after the dialog closes.
    /// To open another window, create a new dialog and leave <see cref="UIElement.XamlRoot"/> unset.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="dialog"/> or <paramref name="owner"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined window mode.</exception>
    /// <exception cref="InvalidOperationException">
    /// A new window was requested for a dialog with a parent or a XamlRoot, the owner is not loaded or cannot host the window
    /// on this thread, another presentation conflicts with this one, or the window cannot be revealed.
    /// </exception>
    /// <exception cref="System.ComponentModel.Win32Exception">Windows could not set the owner or monitor its shutdown.</exception>
    public static Task<ContentDialogResult> ShowWindowAsync(
        this ContentDialog dialog, FrameworkElement owner, DialogWindowMode mode)
    {
        return new DialogPresenter(owner).ShowWindowAsync(dialog, mode);
    }
}
