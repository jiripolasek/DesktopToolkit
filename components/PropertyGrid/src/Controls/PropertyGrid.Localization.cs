// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.PropertyEditing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class PropertyGrid
{
    private readonly List<Action> _templateLabels = [];

    internal static string GroupCaption(PropertyGroup group)
    {
        return group.UsesDefaultCaption ? WinUIResourceStrings.Get("General") : group.DisplayName;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBlock))]
    private void AttachLocalizedLabels()
    {
        this._templateLabels.Clear();
        Add(this._search, TextBox.PlaceholderTextProperty, "FilterProperties");
        Add(this.GetTemplateChild("PART_PropertyHeading") as TextBlock, TextBlock.TextProperty, "PropertyHeader");
        Add(this.GetTemplateChild("PART_ValueHeading") as TextBlock, TextBlock.TextProperty, "ValueHeader");
        Add(this._divider, ToolTipService.ToolTipProperty, "ResizeColumn");
        Add(this._helpButton, ToolTipService.ToolTipProperty, "HelpTooltip");
        this.RefreshLanguage();

        void Add(FrameworkElement? element, DependencyProperty property, string key)
        {
            if (DefaultLabel(element, property, key) is { } update)
            {
                this._templateLabels.Add(update);
            }
        }
    }

    internal static Action? DefaultLabel(FrameworkElement? element, DependencyProperty property, string key)
    {
        if (element is null
            || element.ReadLocalValue(property) != DependencyProperty.UnsetValue
            || element.GetValue(property) is not (null or ""))
        {
            return null;
        }

        Binding? owned = null;
        return () =>
        {
            if (element.GetBindingExpression(property)?.ParentBinding != owned
                || (owned is null && element.ReadLocalValue(property) != DependencyProperty.UnsetValue))
            {
                return;
            }

            var value = WinUIResourceStrings.Get(key);
            if (!Equals(value, owned?.Source))
            {
                owned = new Binding { Source = value, Mode = BindingMode.OneTime };
                element.SetBinding(property, owned);
            }
        };
    }

    private void RefreshLanguage()
    {
        foreach (var update in this._templateLabels)
        {
            update();
        }

        if (this._list is not null)
        {
            WinUIResourceStrings.SetDefaultAutomationName(this._list, WinUIResourceStrings.Get("Properties"));
        }

        if (this._search is not null)
        {
            WinUIResourceStrings.SetDefaultAutomationName(this._search, WinUIResourceStrings.Get("FilterProperties"));
        }

        if (this._divider is not null)
        {
            WinUIResourceStrings.SetDefaultAutomationName(this._divider, WinUIResourceStrings.Get("ColumnWidth"));
        }

        foreach (var row in this._rows.Values)
        {
            row.RefreshLanguage();
        }

        this.Rebuild();
    }
}
