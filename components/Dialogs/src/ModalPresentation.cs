// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Serializes modal presentations while the previous content detaches from its root.</summary>
internal sealed partial class ModalPresentation : IDisposable
{
    private static readonly ConditionalWeakTable<XamlRoot, ModalPresentation> Active = new();

    private readonly XamlRoot _root;
    private bool _closing;
    private TaskCompletionSource? _next;

    private ModalPresentation(XamlRoot root)
    {
        this._root = root;
    }

    internal static async ValueTask<ModalPresentation> EnterAsync(XamlRoot root)
    {
        if (!Active.TryGetValue(root, out var current))
        {
            // Inherited ContentDialog.ShowAsync does not enter the toolkit's modal queue.
            if (VisualTreeHelper.GetOpenPopupsForXamlRoot(root).Any(IsContentDialogPopup))
            {
                throw new InvalidOperationException("A modal dialog is already open for this XAML root.");
            }

            var presentation = new ModalPresentation(root);
            Active.Add(root, presentation);
            return presentation;
        }

        if (!current._closing || current._next is not null)
        {
            throw new InvalidOperationException("A modal presentation is already active or pending for this XAML root.");
        }

        // Releasing the owner can synchronously launch the next window.
        current._next = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await current._next.Task;
        current._next = null;
        current._closing = false;
        return current;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ContentDialog))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Border))]
    private static bool IsContentDialogPopup(Popup popup)
    {
        // An inline ContentDialog moves only LayoutRoot into a popup in its template.
        return popup.Child is ContentDialog
            || (popup.Parent is Border container && VisualTreeHelper.GetParent(container) is ContentDialog);
    }

    internal static void BeginClose(XamlRoot root)
    {
        if (Active.TryGetValue(root, out var current))
        {
            current._closing = true;
        }
    }

    public void Dispose()
    {
        if (this._next is { } next)
        {
            next.SetResult();
        }
        else
        {
            Active.Remove(this._root);
        }
    }
}
