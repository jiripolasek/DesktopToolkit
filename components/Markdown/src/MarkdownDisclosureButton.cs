// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownDisclosureButton : Button
{
    private readonly FontIcon _chevron = new() { FontSize = 12 };
    private readonly Action<CanvasBlock, bool> _change;
    private CanvasBlock _group;

    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    internal MarkdownDisclosureButton(CanvasBlock group, Action<CanvasBlock, bool> change, FrameworkElement? label = null)
    {
        this._group = group;
        this._change = change;
        if (Application.Current.Resources.TryGetValue("SubtleButtonStyle", out var subtle) && subtle is Style style)
        {
            this.Style = style;
        }

        this.MinWidth = this.MinHeight = 0;
        this.Padding = new(0);
        this.BorderThickness = new(0);
        if (label is null)
        {
            this.Content = this._chevron;
        }
        else
        {
            var row = new Grid { ColumnSpacing = 7 };
            row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new());
            row.Children.Add(this._chevron);
            Grid.SetColumn(label, 1);
            row.Children.Add(label);
            this.Content = row;
            this.HorizontalContentAlignment = HorizontalAlignment.Left;
        }

        this.Update(group);
        this.Click += (_, _) => this.Request(!this._group.Expanded);
    }

    internal void Update(CanvasBlock group)
    {
        this._group = group;
        this._chevron.Glyph = group.Expanded ? "\uE70D" : "\uE76C";
        AutomationProperties.SetName(this, group.SummaryLabel);
        ToolTipService.SetToolTip(
            this, WinUIResourceStrings.FormatDefault(group.Expanded ? "CollapseDetails" : "ExpandDetails", group.SummaryLabel));
    }

    private void Request(bool expanded)
    {
        if (this._group.Expanded == expanded)
        {
            return;
        }

        if (FrameworkElementAutomationPeer.FromElement(this) is Peer peer
            && AutomationPeer.ListenerExists(AutomationEvents.PropertyChanged))
        {
            peer.RaisePropertyChangedEvent(
                ExpandCollapsePatternIdentifiers.ExpandCollapseStateProperty,
                expanded ? ExpandCollapseState.Collapsed : ExpandCollapseState.Expanded,
                expanded ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed);
        }

        this._change(this._group, expanded);
    }

    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new Peer(this);
    }

    private sealed partial class Peer(MarkdownDisclosureButton button) : ButtonAutomationPeer(button), IExpandCollapseProvider
    {
        public ExpandCollapseState ExpandCollapseState =>
            button._group.Expanded ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed;

        public void Expand()
        {
            button.Request(true);
        }

        public void Collapse()
        {
            button.Request(false);
        }

        protected override object GetPatternCore(PatternInterface patternInterface)
        {
            return patternInterface == PatternInterface.ExpandCollapse ? this : base.GetPatternCore(patternInterface);
        }
    }
}
