// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Numerics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls;

[TemplatePart(Name = "PART_LocationButton", Type = typeof(Button))]
[TemplatePart(Name = "PART_ChildrenButton", Type = typeof(Button))]
[TemplatePart(Name = "PART_Chevron", Type = typeof(FontIcon))]
[TemplatePart(Name = "PART_Separator", Type = typeof(FontIcon))]
internal sealed partial class BreadcrumbSegment : Control
{
    internal event RoutedEventHandler? LocationInvoked;

    internal event RoutedEventHandler? ChildrenInvoked;

    private const string ChevronRight = "\uE76C";
    private const string ChevronLeft = "\uE76B";
    private const string ChevronDown = "\uE70D";

    private readonly int _index;
    private FontIcon? _chevron;
    private FontIcon? _separator;
    private DataTemplate? _itemTemplate;
    private Style? _itemStyle;
    private Style? _menuStyle;
    private BreadcrumbsBarStrings _strings = BreadcrumbsBarStrings.Default;
    private string _closedGlyph = ChevronRight;
    private bool _labelChanged = true;
    private bool _hasMenu;
    private bool _showSeparator;
    private bool _isMenuExpanded;
    private bool _isCurrent;

    internal BreadcrumbItem Item { get; private set; }

    internal Button? LocationButton { get; private set; }

    internal Button? ChildrenButton { get; private set; }

    internal BreadcrumbSegment(BreadcrumbItem item, int index)
    {
        this.Item = item;
        this._index = index;
        this.DefaultStyleKey = typeof(BreadcrumbSegment);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Button))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(FontIcon))]
    protected override void OnApplyTemplate()
    {
        if (this.LocationButton is { } oldLocation)
        {
            oldLocation.Click -= this.OnLocationClick;
        }

        if (this.ChildrenButton is { } oldChildren)
        {
            oldChildren.Click -= this.OnChildrenClick;
        }

        base.OnApplyTemplate();
        this.LocationButton = this.GetTemplateChild("PART_LocationButton") as Button;
        this.ChildrenButton = this.GetTemplateChild("PART_ChildrenButton") as Button;
        this._chevron = this.GetTemplateChild("PART_Chevron") as FontIcon;
        this._separator = this.GetTemplateChild("PART_Separator") as FontIcon;
        if (this.LocationButton is { } location)
        {
            location.Click += this.OnLocationClick;
            AutomationProperties.SetAutomationId(location, $"Breadcrumb{this._index}");
        }

        if (this.ChildrenButton is { } children)
        {
            children.Click += this.OnChildrenClick;
            AutomationProperties.SetAutomationId(children, $"BreadcrumbChildren{this._index}");
        }

        this._labelChanged = true;
        this.UpdateLocationLabel();
        this.ApplyPresentation();
        this.ApplyStrings();
    }

    internal void UpdatePresentation(
        DataTemplate? template,
        Style? itemStyle,
        Style? menuStyle,
        bool hasMenu,
        bool hasNext,
        FlowDirection flowDirection)
    {
        this._itemTemplate = template;
        this._itemStyle = itemStyle;
        this._menuStyle = menuStyle;
        this._hasMenu = hasMenu;
        this._showSeparator = hasNext && !this._hasMenu;
        this._closedGlyph = flowDirection == FlowDirection.RightToLeft ? ChevronLeft : ChevronRight;
        this.ApplyPresentation();
    }

    private void ApplyPresentation()
    {
        if (this.LocationButton is { } label)
        {
            label.Style = this._itemStyle;
            if (this._itemTemplate is { } template)
            {
                label.ContentTemplate = template;
                label.Content = this.Item;
            }
            else if (label.ContentTemplate is not null || this._labelChanged)
            {
                label.ContentTemplate = null;
                label.Content = this.CreateLabel();
            }

            this._labelChanged = false;
        }

        if (this.ChildrenButton is { } children)
        {
            children.Style = this._menuStyle;
            children.Visibility = this._hasMenu ? Visibility.Visible : Visibility.Collapsed;
        }

        if (this._separator is { } separator)
        {
            separator.Glyph = this._closedGlyph;
            separator.Visibility = this._showSeparator ? Visibility.Visible : Visibility.Collapsed;
        }

        this.SetMenuExpanded(this._isMenuExpanded);
    }

    internal void UpdateItem(BreadcrumbItem item)
    {
        if (ReferenceEquals(this.Item, item))
        {
            return;
        }

        this._labelChanged |= this.Item.Label != item.Label || !ReferenceEquals(this.Item.IconSource, item.IconSource);
        this.Item = item;
        this.UpdateLocationLabel();
    }

    private void UpdateLocationLabel()
    {
        if (this.LocationButton is { } label)
        {
            WinUIResourceStrings.SetDefaultAutomationName(label, this.Item.Label);
            ToolTipService.SetToolTip(label, this.Item.Description ?? this.Item.Label);
        }
    }

    internal void UpdateStrings(BreadcrumbsBarStrings strings, bool isCurrent)
    {
        this._strings = strings;
        this._isCurrent = isCurrent;
        this.ApplyStrings();
    }

    private void ApplyStrings()
    {
        if (this.ChildrenButton is { } children)
        {
            NavigationVisuals.SetButtonLabel(children, this._strings.FormatChildrenOf(this.Item.Label));
        }

        if (this.LocationButton is { } label)
        {
            AutomationProperties.SetItemStatus(label, this._isCurrent ? this._strings.CurrentLocation : string.Empty);
        }
    }

    internal void SetMenuExpanded(bool expanded)
    {
        this._isMenuExpanded = expanded;
        if (this._chevron is { } chevron)
        {
            chevron.Glyph = expanded ? ChevronDown : this._closedGlyph;
        }
    }

    internal bool OwnsButton(object? element)
    {
        return element is not null && (ReferenceEquals(this.LocationButton, element) || ReferenceEquals(this.ChildrenButton, element));
    }

    private void OnLocationClick(object sender, RoutedEventArgs args)
    {
        this.LocationInvoked?.Invoke(this, args);
    }

    private void OnChildrenClick(object sender, RoutedEventArgs args)
    {
        this.ChildrenInvoked?.Invoke(this, args);
    }

    private Grid CreateLabel()
    {
        var label = new Grid();
        var text = new TextBlock
        {
            Text = this.Item.Label,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            Translation = new Vector3(0, -1, 0),
        };
        if (this.Item.IconSource is { } iconSource)
        {
            var icon = new IconSourceElement
            {
                IconSource = iconSource, Width = 16, Height = 16, VerticalAlignment = VerticalAlignment.Center,
            };
            AutomationProperties.SetAccessibilityView(icon, AccessibilityView.Raw);
            label.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            label.ColumnDefinitions.Add(new ColumnDefinition());
            label.ColumnSpacing = 10;
            label.Children.Add(icon);
            Grid.SetColumn(text, 1);
        }

        label.Children.Add(text);
        return label;
    }
}
