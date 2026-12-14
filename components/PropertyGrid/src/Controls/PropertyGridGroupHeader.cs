// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.PropertyEditing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Displays an expandable category heading.</summary>
[TemplatePart(Name = "PART_Title", Type = typeof(TextBlock))]
[TemplatePart(Name = "PART_Chevron", Type = typeof(FontIcon))]
[TemplatePart(Name = "PART_FilterHeading", Type = typeof(TextBlock))]
[TemplatePart(Name = "PART_Button", Type = typeof(ButtonBase))]
public sealed partial class PropertyGridGroupHeader : Control
{
    private readonly PropertyGroup _group;
    private ButtonBase? _button;
    private bool _filterActive;

    internal PropertyGroup Group => this._group;

    internal bool CanNavigate => !this._filterActive;

    internal PropertyGridGroupHeader(PropertyGroup group)
    {
        this._group = group;
        this.DefaultStyleKey = typeof(PropertyGridGroupHeader);
    }

    internal bool FocusHeading()
    {
        return this.CanNavigate && this._button?.Focus(FocusState.Keyboard) == true;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(FontIcon))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBlock))]
    internal void Refresh(bool filterActive)
    {
        this._filterActive = filterActive;
        var caption = PropertyGrid.GroupCaption(this._group);
        VisualStateManager.GoToState(this, this._group.IsExpanded ? "Expanded" : "Collapsed", false);
        if (this.GetTemplateChild("PART_Title") is TextBlock title)
        {
            title.Text = caption;
        }

        if (this.GetTemplateChild("PART_Chevron") is FontIcon icon)
        {
            icon.Glyph = this._group.IsExpanded ? "\uE70E" : "\uE70D";
        }

        var heading = this.GetTemplateChild("PART_FilterHeading") as TextBlock;
        if (heading is not null)
        {
            heading.Text = caption;
            heading.Visibility = filterActive ? Visibility.Visible : Visibility.Collapsed;
            AutomationProperties.SetAutomationId(heading, $"PropertyHeading_{this._group.Id}");
        }

        if (this._button is not null)
        {
            this._button.Visibility = filterActive && heading is not null ? Visibility.Collapsed : Visibility.Visible;
            this._button.IsEnabled = !filterActive;
            AutomationProperties.SetName(
                this._button,
                WinUIResourceStrings.FormatDefault(
                    filterActive ? "ExpandedWhileFiltering" : this._group.IsExpanded ? "Collapse" : "Expand", caption));
        }
    }

    /// <inheritdoc />
    [WinRT.DynamicWindowsRuntimeCast(typeof(ButtonBase))]
    protected override void OnApplyTemplate()
    {
        if (this._button is not null)
        {
            this._button.Click -= this.OnClick;
        }

        base.OnApplyTemplate();
        this._button = this.GetTemplateChild("PART_Button") as ButtonBase;
        if (this._button is not null)
        {
            this._button.Click += this.OnClick;
            AutomationProperties.SetAutomationId(this._button, $"PropertyGroup_{this._group.Id}");
        }

        this.Refresh(this._filterActive);
    }

    private void OnClick(object sender, RoutedEventArgs args)
    {
        this._group.IsExpanded = !this._group.IsExpanded;
    }
}
