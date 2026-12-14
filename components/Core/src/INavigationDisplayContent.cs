// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

// Keep the shared assembly independent of WinUI.
internal interface INavigationDisplayContent<TElement, TFlyout>
    where TElement : class
    where TFlyout : class
{
    TElement? LastNavigationTarget { get; }

    TFlyout? OpenMenu { get; }

    bool TryDismissMenu();
}
