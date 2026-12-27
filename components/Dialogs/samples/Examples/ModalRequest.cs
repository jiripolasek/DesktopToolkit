// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

// Automation can invoke another sample button even while the owner is disabled.
internal sealed partial class ModalRequest : IDisposable
{
    private static readonly ConditionalWeakTable<XamlRoot, ModalRequest> Active = new();
    private readonly XamlRoot _root;

    private ModalRequest(XamlRoot root)
    {
        this._root = root;
    }

    internal static bool IsActive(XamlRoot root) => Active.TryGetValue(root, out _);

    internal static ModalRequest? TryStart(FrameworkElement owner)
    {
        if (!owner.IsLoaded || owner.XamlRoot is not { } root || IsActive(root))
        {
            return null;
        }

        var request = new ModalRequest(root);
        Active.Add(root, request);
        return request;
    }

    public void Dispose() => Active.Remove(this._root);
}
