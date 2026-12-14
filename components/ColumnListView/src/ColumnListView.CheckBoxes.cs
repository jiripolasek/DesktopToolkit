// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class ColumnListView
{
    private event Action? CompactAutomationNameChanged;

    private readonly Dictionary<ListViewItem, Action> _compactRows = [];

    private bool? _nativeMultiSelectCheckBoxes;
    private bool _updatingSelectAll;

    internal ControlTemplate IdleOverlayCheckBoxTemplate
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(ControlTemplate))]
        get => (ControlTemplate)this.Resources["ColumnListViewIdleOverlayCheckBoxTemplate"];
    }

    private bool SupportsMultipleSelection => this.Items.SelectionMode is ListViewSelectionMode.Extended or ListViewSelectionMode.Multiple;

    internal SelectionCheckBoxMode EffectiveCheckBoxes
    {
        get
        {
            if (!this.SupportsMultipleSelection)
            {
                return SelectionCheckBoxMode.Default;
            }

            var hasLeadingCell = this.LeadingColumn is not null && (this.ShowColumns || this.CompactItemTemplate is null);
            return this.SelectionCheckBoxes == SelectionCheckBoxMode.Overlay && !hasLeadingCell
                ? SelectionCheckBoxMode.Inline
                : this.SelectionCheckBoxes;
        }
    }

    private void UpdateCheckBoxPresentation()
    {
        var enabled = this.EffectiveCheckBoxes != SelectionCheckBoxMode.Default;
        if (enabled && this._nativeMultiSelectCheckBoxes is null)
        {
            this._nativeMultiSelectCheckBoxes = this.Items.IsMultiSelectCheckBoxEnabled;
            this.Items.IsMultiSelectCheckBoxEnabled = false;
        }
        else if (!enabled && this._nativeMultiSelectCheckBoxes is { } nativeCheckBoxes)
        {
            this.Items.IsMultiSelectCheckBoxEnabled = nativeCheckBoxes;
            this._nativeMultiSelectCheckBoxes = null;
        }

        this.SelectAllBox.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
        this.UpdateSelectAll();
    }

    private void UpdateSelectAll()
    {
        if (this.SelectAllBox.Visibility != Visibility.Visible)
        {
            return;
        }

        var count = this.Items.Items.Count;
        var selected = this.SelectedItemCount;
        this._updatingSelectAll = true;
        try
        {
            this.SelectAllBox.IsEnabled = count > 0;
            this.SelectAllBox.IsChecked = selected == 0 ? false : selected == count ? true : null;
        }
        finally
        {
            this._updatingSelectAll = false;
        }
    }

    private void SelectAllToggled(object sender, RoutedEventArgs args)
    {
        if (this._updatingSelectAll || !this.SupportsMultipleSelection || this.Items.Items.Count == 0)
        {
            return;
        }

        if (this.SelectedItemCount == this.Items.Items.Count)
        {
            this.Items.DeselectRange(new ItemIndexRange(0, (uint)this.Items.Items.Count));
        }
        else
        {
            this.Items.SelectAll();
        }
    }

    internal CheckBox CreateRowCheckBox()
    {
        var box = new CheckBox { IsTabStop = false };
        box.Loaded += this.SelectionCheckBoxLoaded;
        box.Click += this.RowCheckBoxClicked;
        box.DoubleTapped += this.RowCheckBoxDoubleTapped;
        return box;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(CheckBox))]
    private void RowCheckBoxClicked(object sender, RoutedEventArgs args)
    {
        if (FindRowContainer((CheckBox)sender) is { } container)
        {
            this._selectionAnchor = this.Items.IndexFromContainer(container);
        }
    }

    private void RowCheckBoxDoubleTapped(object sender, DoubleTappedRoutedEventArgs args)
    {
        args.Handled = true;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(CheckBox))]
    private void SelectionCheckBoxLoaded(object sender, RoutedEventArgs args)
    {
        this.ConfigureSelectionCheckBox((CheckBox)sender);
    }

    private void ConfigureSelectionCheckBox(CheckBox box)
    {
        // Keep the host's implicit CheckBox style and fit its unlabeled glyph into the cell.
        box.MinWidth = 0;
        box.MinHeight = 0;
        box.Padding = default;
        box.HorizontalAlignment = HorizontalAlignment.Center;
        box.VerticalAlignment = VerticalAlignment.Center;
        if (box != this.SelectAllBox && FindRowContainer(box) is { } container)
        {
            if (string.IsNullOrEmpty(AutomationProperties.GetName(box)))
            {
                AutomationProperties.SetName(box, WinUIResourceStrings.Get("ColumnListSelectItem"));
            }

            box.SetBinding(
                ToggleButton.IsCheckedProperty,
                new Binding { Source = container, Path = new PropertyPath(nameof(ListViewItem.IsSelected)), Mode = BindingMode.TwoWay });
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewItem))]
    private static ListViewItem? FindRowContainer(CheckBox box)
    {
        for (var parent = VisualTreeHelper.GetParent(box); parent is not null; parent = VisualTreeHelper.GetParent(parent))
        {
            if (parent is ListViewItem container)
            {
                return container;
            }
        }

        return null;
    }

    private void DetachCompactRow(ListViewItem container)
    {
        if (this._compactRows.TryGetValue(container, out var detach))
        {
            detach();
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Grid))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Border))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(CheckBox))]
    private void AttachCompactRow(ListViewItem container, FrameworkElement row)
    {
        if (this._compactRows.ContainsKey(container))
        {
            return;
        }

        // A ListViewItem template can keep its own content while representing a data item.
        var item = this.Items.ItemFromContainer(container);
        if (this.EffectiveCheckBoxes != SelectionCheckBoxMode.Default)
        {
            if (row is not Grid { Children.Count: 2 } grid
                || grid.Children[0] is not CheckBox box
                || grid.Children[1] is not Border { Name: "PART_CheckedCompactContent" } host)
            {
                return;
            }

            this.AttachCheckedCompactRow(container, item, grid, box, host);
            return;
        }

        this.ObserveCompactRow(
            container, item, row, () =>
            {
                var name = this.ItemAutomationName?.Invoke(item);
                WinUIResourceStrings.SetDefaultAutomationName(row, string.IsNullOrEmpty(name) ? null : name);
            }, () => WinUIResourceStrings.SetDefaultAutomationName(row, null));
    }

    private void AttachCheckedCompactRow(ListViewItem container, object? item, Grid row, CheckBox box, Border host)
    {
        this.ConfigureSelectionCheckBox(box);
        box.Click += this.RowCheckBoxClicked;
        box.DoubleTapped += this.RowCheckBoxDoubleTapped;
        FrameworkElement? content = null;
        long nameToken = 0;

        void UpdateName()
        {
            var name = content is null ? null : AutomationProperties.GetName(content);
            if (string.IsNullOrEmpty(name))
            {
                name = this.ItemAutomationName?.Invoke(item) ?? item?.ToString();
            }

            AutomationProperties.SetName(row, name ?? string.Empty);
            AutomationProperties.SetName(
                box,
                string.IsNullOrEmpty(name)
                    ? WinUIResourceStrings.Get("ColumnListSelectItem")
                    : WinUIResourceStrings.FormatDefault("ColumnListSelectNamedItem", name));
        }

        [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
        void LoadTemplate(DependencyObject owner, DependencyProperty property)
        {
            content?.UnregisterPropertyChangedCallback(AutomationProperties.NameProperty, nameToken);
            var template = this.CompactItemTemplate;
            if (!ReferenceEquals(host.Tag, template))
            {
                host.Child = template?.LoadContent() as FrameworkElement;
                host.Tag = template;
            }

            content = host.Child as FrameworkElement;
            if (content is not null)
            {
                nameToken = content.RegisterPropertyChangedCallback(AutomationProperties.NameProperty, (_, _) => UpdateName());
            }

            UpdateName();
        }

        var templateToken = this.RegisterPropertyChangedCallback(CompactItemTemplateProperty, LoadTemplate);
        this.ObserveCompactRow(
            container, item, row, UpdateName, () =>
            {
                box.Click -= this.RowCheckBoxClicked;
                box.DoubleTapped -= this.RowCheckBoxDoubleTapped;
                box.ClearValue(ToggleButton.IsCheckedProperty);
                this.UnregisterPropertyChangedCallback(CompactItemTemplateProperty, templateToken);
                content?.UnregisterPropertyChangedCallback(AutomationProperties.NameProperty, nameToken);
            });
        LoadTemplate(this, CompactItemTemplateProperty);
    }

    private void ObserveCompactRow(ListViewItem container, object? item, FrameworkElement row, Action updateName, Action detachContent)
    {
        var observedItem = item as INotifyPropertyChanged;

        void ItemChanged(object? source, PropertyChangedEventArgs change)
        {
            updateName();
        }

        if (observedItem is not null)
        {
            observedItem.PropertyChanged += ItemChanged;
        }

        this.CompactAutomationNameChanged += updateName;
        this._compactRows.Add(container, Detach);
        row.Unloaded += Unloaded;
        updateName();

        void Unloaded(object source, RoutedEventArgs e)
        {
            if (!ElementLifetime.IsConnected(row))
            {
                Detach();
                this.Items.QueueRefresh();
            }
        }

        void Detach()
        {
            if (!this._compactRows.Remove(container))
            {
                return;
            }

            row.Unloaded -= Unloaded;
            this.CompactAutomationNameChanged -= updateName;
            if (observedItem is not null)
            {
                observedItem.PropertyChanged -= ItemChanged;
            }

            detachContent();
        }
    }
}
