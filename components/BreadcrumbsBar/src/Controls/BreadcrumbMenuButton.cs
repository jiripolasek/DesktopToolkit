// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Exposes menu expansion to UI Automation for menu buttons in a <see cref="BreadcrumbsBar"/> template.</summary>
public sealed partial class BreadcrumbMenuButton : Button
{
    private FlyoutBase? _openMenu;

    /// <summary>Initializes a menu button for a breadcrumb bar.</summary>
    public BreadcrumbMenuButton()
    {
    }

    internal void SetOpenMenu(FlyoutBase? menu)
    {
        var wasOpen = this._openMenu is not null;
        this._openMenu = menu;
        if (wasOpen != (menu is not null) && FrameworkElementAutomationPeer.FromElement(this) is Peer peer)
        {
            peer.RaisePropertyChangedEvent(
                ExpandCollapsePatternIdentifiers.ExpandCollapseStateProperty,
                wasOpen ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed, peer.ExpandCollapseState);
        }
    }

    /// <inheritdoc />
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new Peer(this);
    }

    private sealed partial class Peer(BreadcrumbMenuButton button) : ButtonAutomationPeer(button), IExpandCollapseProvider
    {
        public ExpandCollapseState ExpandCollapseState =>
            button._openMenu is null ? ExpandCollapseState.Collapsed : ExpandCollapseState.Expanded;

        public void Expand()
        {
            if (button._openMenu is null && button.IsEnabled)
            {
                this.Invoke();
            }
        }

        public void Collapse()
        {
            button._openMenu?.Hide();
        }

        protected override object GetPatternCore(PatternInterface patternInterface)
        {
            return patternInterface == PatternInterface.ExpandCollapse ? this : base.GetPatternCore(patternInterface);
        }
    }
}
