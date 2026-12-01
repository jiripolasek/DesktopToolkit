// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class FlyoutItemsListView : ListView
{
    internal WeakReference<SearchableItemsFlyout>? Menu { get; set; }

    protected override AutomationPeer OnCreateAutomationPeer()
    {
        if (this.Menu is { } menu && menu.TryGetTarget(out var flyout) && !flyout.IsSelectionOnly)
        {
            return new FlyoutItemsListAutomationPeer(this, menu);
        }

        return base.OnCreateAutomationPeer();
    }
}
