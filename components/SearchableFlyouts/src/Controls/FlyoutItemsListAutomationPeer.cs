// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class FlyoutItemsListAutomationPeer(FlyoutItemsListView owner, WeakReference<SearchableItemsFlyout> menu)
    : ListViewAutomationPeer(owner)
{
    private readonly ConditionalWeakTable<FlyoutItemEntry, FlyoutItemEntryAutomationPeer> _peers = new();

    internal void NotifyItemChanged(SearchableFlyoutItem item)
    {
        foreach (var entry in owner.Items.OfType<FlyoutItemEntry>().Where(entry => ReferenceEquals(entry.Item, item)))
        {
            if (this._peers.TryGetValue(entry, out var peer))
            {
                peer.NotifyStateChanged();
            }
        }
    }

    protected override AutomationControlType GetAutomationControlTypeCore()
    {
        return AutomationControlType.Menu;
    }

    protected override string GetClassNameCore()
    {
        return nameof(SearchableItemsFlyout);
    }

    protected override object GetPatternCore(PatternInterface patternInterface)
    {
        return patternInterface == PatternInterface.Selection ? null! : base.GetPatternCore(patternInterface);
    }

    protected override ItemAutomationPeer OnCreateItemAutomationPeer(object item)
    {
        return this._peers.GetValue((FlyoutItemEntry)item, entry => new FlyoutItemEntryAutomationPeer(entry, this, menu));
    }
}

internal sealed partial class FlyoutItemEntryAutomationPeer(
    FlyoutItemEntry entry,
    ListViewBaseAutomationPeer parent,
    WeakReference<SearchableItemsFlyout> menu)
    : ListViewItemDataAutomationPeer(entry, parent), IInvokeProvider, IToggleProvider, IExpandCollapseProvider
{
    private ToggleState _lastToggleState = entry.Item.IsChecked ? ToggleState.On : ToggleState.Off;

    private ExpandCollapseState _lastExpandState = menu.TryGetTarget(out var flyout) && flyout.IsSubmenuOpen(entry.Item)
        ? ExpandCollapseState.Expanded
        : ExpandCollapseState.Collapsed;

    private SearchableFlyoutItem MenuItem => entry.Item;

    public ExpandCollapseState ExpandCollapseState =>
        menu.TryGetTarget(out var active) && active.IsSubmenuOpen(this.MenuItem)
            ? ExpandCollapseState.Expanded
            : ExpandCollapseState.Collapsed;

    public void Expand()
    {
        this.GetAvailableMenu(requireEnabled: true).OpenSubmenu(this.MenuItem);
    }

    public void Collapse()
    {
        this.GetAvailableMenu(requireEnabled: false).CollapseSubmenu(this.MenuItem);
    }

    public void Invoke()
    {
        this.GetAvailableMenu(requireEnabled: true).InvokeItem(this.MenuItem);
    }

    public ToggleState ToggleState => this.MenuItem.IsChecked ? ToggleState.On : ToggleState.Off;

    public void Toggle()
    {
        this.Invoke();
    }

    protected override AutomationControlType GetAutomationControlTypeCore()
    {
        return this.MenuItem.IsSeparator ? AutomationControlType.Separator : AutomationControlType.MenuItem;
    }

    protected override string GetClassNameCore()
    {
        return nameof(SearchableFlyoutItem);
    }

    protected override string GetNameCore()
    {
        return string.IsNullOrEmpty(this.MenuItem.AutomationName) ? this.MenuItem.Text : this.MenuItem.AutomationName;
    }

    protected override string GetHelpTextCore()
    {
        return this.MenuItem.AutomationHelpText;
    }

    protected override string GetAutomationIdCore()
    {
        return string.IsNullOrEmpty(this.MenuItem.AutomationId) ? base.GetAutomationIdCore() : this.MenuItem.AutomationId;
    }

    protected override int GetPositionInSetCore()
    {
        return entry.PositionInSet;
    }

    protected override int GetSizeOfSetCore()
    {
        return entry.SizeOfSet;
    }

    protected override string GetAcceleratorKeyCore()
    {
        return this.MenuItem.KeyboardAcceleratorText;
    }

    protected override bool IsEnabledCore()
    {
        return this.MenuItem.CanInvoke;
    }

    protected override object GetPatternCore(PatternInterface patternInterface)
    {
        return patternInterface switch
        {
            PatternInterface.Invoke when !this.MenuItem.IsSeparator && !this.MenuItem.IsCheckable && !this.MenuItem.HasChildren => this,
            PatternInterface.Toggle when this.MenuItem.IsCheckable && !this.MenuItem.HasChildren => this,
            PatternInterface.ExpandCollapse when this.MenuItem.HasChildren => this,
            PatternInterface.Invoke or PatternInterface.Toggle or PatternInterface.ExpandCollapse
                or PatternInterface.SelectionItem => null!,
            _ => base.GetPatternCore(patternInterface),
        };
    }

    internal void NotifyStateChanged()
    {
        var toggle = this.ToggleState;
        if (this.MenuItem.IsCheckable && toggle != this._lastToggleState)
        {
            this.RaisePropertyChangedEvent(TogglePatternIdentifiers.ToggleStateProperty, this._lastToggleState, toggle);
            this._lastToggleState = toggle;
        }

        var expanded = this.ExpandCollapseState;
        if (this.MenuItem.HasChildren && expanded != this._lastExpandState)
        {
            this.RaisePropertyChangedEvent(ExpandCollapsePatternIdentifiers.ExpandCollapseStateProperty, this._lastExpandState, expanded);
            this._lastExpandState = expanded;
        }
    }

    private SearchableItemsFlyout GetAvailableMenu(bool requireEnabled)
    {
        if (entry.IsRetired || !menu.TryGetTarget(out var active) || !active.IsOpen)
        {
            const int elementNotAvailable = unchecked((int)0x80040201); // UIA_E_ELEMENTNOTAVAILABLE
            throw new COMException("The menu item is no longer available.", elementNotAvailable);
        }

        if (requireEnabled && !this.MenuItem.CanInvoke)
        {
            throw new ElementNotEnabledException();
        }

        return active;
    }
}
