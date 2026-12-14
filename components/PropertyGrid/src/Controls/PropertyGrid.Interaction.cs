// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.PropertyEditing;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using Windows.UI.Core;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Specifies when a text editor commits input to the model.</summary>
public enum PropertyTextCommitMode
{
    /// <summary>Commit each change to the editor text.</summary>
    Immediate,

    /// <summary>Commit the draft when Enter is pressed or the editor loses focus.</summary>
    OnEnterOrLostFocus,
}

/// <summary>Provides the active property to the host when contextual help is requested.</summary>
public sealed class PropertyHelpRequestedEventArgs(PropertyEntry entry) : EventArgs
{
    /// <summary>Gets the entry for which help was requested.</summary>
    public PropertyEntry Entry { get; } = entry;

    /// <summary>Set to true when the application has presented its own help.</summary>
    public bool Handled { get; set; }
}

public sealed partial class PropertyGrid
{
    /// <summary>Raised by F1 or the help button before the built-in flyout opens.</summary>
    public event EventHandler<PropertyHelpRequestedEventArgs>? PropertyHelpRequested
    {
        add
        {
            this._helpRequested += value;
            this.UpdateDescription();
        }
        remove
        {
            this._helpRequested -= value;
            this.UpdateDescription();
        }
    }

    /// <summary>Reports one completed edit gesture, including each affected model's previous and final value.</summary>
    public event EventHandler<PropertyEditEventArgs>? PropertyEditCompleted;

    private event EventHandler<PropertyHelpRequestedEventArgs>? _helpRequested;

    /// <summary>Identifies the <see cref="IsCompact"/> dependency property.</summary>
    public static readonly DependencyProperty IsCompactProperty = Register(nameof(IsCompact), typeof(bool), false);

    /// <summary>Identifies the <see cref="TextCommitMode"/> dependency property.</summary>
    public static readonly DependencyProperty TextCommitModeProperty = Register(
        nameof(TextCommitMode), typeof(PropertyTextCommitMode), PropertyTextCommitMode.Immediate);

    /// <summary>Identifies the <see cref="HelpContentTemplate"/> dependency property.</summary>
    public static readonly DependencyProperty HelpContentTemplateProperty = Register(
        nameof(HelpContentTemplate), typeof(DataTemplate), null);

    private ButtonBase? _helpButton;
    private UIElement? _helpFooter;
    private Flyout? _openHelp;
    private Grid? _columnHeader;
    private Thumb? _divider;

    /// <summary>Reduces the vertical spacing between rows.</summary>
    public bool IsCompact { get => (bool)this.GetValue(IsCompactProperty); set => this.SetValue(IsCompactProperty, value); }

    /// <summary>Specifies when a built-in text editor writes its draft to the model.</summary>
    public PropertyTextCommitMode TextCommitMode
    {
        get => (PropertyTextCommitMode)this.GetValue(TextCommitModeProperty);
        set => this.SetValue(TextCommitModeProperty, value);
    }

    /// <summary>Presents an entry's HelpContent in the standard help flyout.</summary>
    public DataTemplate? HelpContentTemplate
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
        get => (DataTemplate?)this.GetValue(HelpContentTemplateProperty);
        set => this.SetValue(HelpContentTemplateProperty, value);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ButtonBase))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Grid))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Thumb))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(UIElement))]
    private void AttachTemplateParts()
    {
        this._columnHeader = this.GetTemplateChild("PART_ColumnHeader") as Grid;
        this._divider = this.GetTemplateChild("PART_Divider") as Thumb;
        this._helpButton = this.GetTemplateChild("PART_Help") as ButtonBase;
        this._helpFooter = this.GetTemplateChild("PART_HelpFooter") as UIElement;
        if (this._divider is not null)
        {
            this._divider.DragDelta += this.OnResize;
            this._divider.KeyDown += this.OnDividerKey;
        }

        if (this._helpButton is not null)
        {
            this._helpButton.Click += this.OnHelpClick;
        }
    }

    private void DetachTemplateParts()
    {
        if (this._divider is not null)
        {
            this._divider.DragDelta -= this.OnResize;
            this._divider.KeyDown -= this.OnDividerKey;
        }

        if (this._helpButton is not null)
        {
            this._helpButton.Click -= this.OnHelpClick;
        }

        this._openHelp?.Hide();
        this._scroll = null;
    }

    private void UpdateHelpButton(PropertyEntry? entry)
    {
        var visible = entry is not null
                      && (this._helpRequested is not null || entry.HelpContent is not null || entry.Description.Length > 0);
        if (this._helpFooter is not null)
        {
            this._helpFooter.Visibility = (this._helpButton is not null && visible) || this._description?.Visibility == Visibility.Visible
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        if (this._helpButton is null)
        {
            return;
        }

        this._helpButton.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        if (visible && this._rows.TryGetValue(entry!, out var row))
        {
            AutomationProperties.SetName(this._helpButton, WinUIResourceStrings.FormatDefault("HelpFor", row.AccessibleName));
        }
    }

    private void OnHelpClick(object sender, RoutedEventArgs args)
    {
        this.ShowHelp(this._helpButton);
    }

    /// <summary>Requests help for the selected property and returns whether help was shown or handled.</summary>
    public bool ShowPropertyHelp()
    {
        return this.ShowHelp(null);
    }

    private bool ShowHelp(FrameworkElement? anchor)
    {
        if (this.SelectedProperty is not { } entry
            || !this._rows.TryGetValue(entry, out var row)
            || this._list?.Items.Contains(row) != true)
        {
            return false;
        }

        var request = new PropertyHelpRequestedEventArgs(entry);
        this._helpRequested?.Invoke(this, request);
        if (request.Handled)
        {
            return true;
        }

        if (!ReferenceEquals(this.SelectedProperty, entry) || !row.IsLoaded)
        {
            return false;
        }

        if (entry.HelpContent is null && entry.Description.Length == 0)
        {
            return false;
        }

        this._openHelp?.Hide();
        var panel = new StackPanel { Spacing = 12, MaxWidth = 320 };
        var heading = new StackPanel { Spacing = 4 };
        var title = HelpText(row.AccessibleName, "PropertyHelpTitle");
        title.FontSize = 18;
        title.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
        AutomationProperties.SetHeadingLevel(title, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level2);
        heading.Children.Add(title);
        if (entry.Description.Length > 0)
        {
            var description = HelpText(entry.Description, "PropertyHelpDescription");
            if (entry.HelpContent is not null)
            {
                description.FontSize = 13;
            }

            heading.Children.Add(description);
        }

        panel.Children.Add(heading);
        if (entry.HelpContent is { } content)
        {
            if (content is string text && this.HelpContentTemplate is null)
            {
                panel.Children.Add(HelpText(text, "PropertyHelpBody"));
            }
            else
            {
                panel.Children.Add(new ContentPresenter { Content = content, ContentTemplate = this.HelpContentTemplate });
            }
        }

        var flyout = new Flyout { Content = panel };
        flyout.Closed += (_, _) =>
        {
            if (ReferenceEquals(this._openHelp, flyout))
            {
                this._openHelp = null;
            }
        };
        this._openHelp = flyout;
        flyout.ShowAt(anchor ?? row.HelpAnchor);
        return true;
    }

    private static TextBlock HelpText(string text, string id)
    {
        var block = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
        AutomationProperties.SetAutomationId(block, id);
        return block;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(DependencyObject))]
    private void OnGridKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.Key is VirtualKey.Up or VirtualKey.Down or VirtualKey.Left or VirtualKey.Right)
        {
            this.NavigateRows(args);
            return;
        }

        if (args.Key == VirtualKey.F1)
        {
            for (var source = args.OriginalSource as DependencyObject;
                 source is not null && source != this;
                 source = VisualTreeHelper.GetParent(source))
            {
                if (source is not PropertyGridRow row)
                {
                    continue;
                }

                this.SelectedProperty = row.Entry;
                break;
            }

            if (this.ShowPropertyHelp())
            {
                args.Handled = true;
            }

            return;
        }

        if (args.Key == VirtualKey.F
            && this.IsSearchVisible
            && this._search is not null
            && (InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control) & CoreVirtualKeyStates.Down) != 0)
        {
            this._search.Focus(FocusState.Keyboard);
            this._search.SelectAll();
            args.Handled = true;
        }
        else if (this._search?.FocusState != FocusState.Unfocused && this._search is not null)
        {
            if (args.Key == VirtualKey.Escape && this.FilterText.Length != 0)
            {
                this.FilterText = string.Empty;
                args.Handled = true;
            }
            else if (args.Key == VirtualKey.Enter && this._firstMatch is { } match && this._list is not null)
            {
                this._list.ScrollIntoView(match);
                this._list.UpdateLayout();
                match.FocusEditor();
                args.Handled = true;
            }
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(DependencyObject))]
    private void NavigateRows(KeyRoutedEventArgs args)
    {
        if (args.Handled || this._list is null || IsKeyDown(VirtualKey.Shift) || IsKeyDown(VirtualKey.Menu))
        {
            return;
        }

        var item = args.OriginalSource as DependencyObject;
        while (item is not null and not PropertyGridRow and not PropertyGridGroupHeader and not PropertyGrid)
        {
            item = VisualTreeHelper.GetParent(item);
        }

        var row = item as PropertyGridRow;
        var header = item as PropertyGridGroupHeader;
        if (row is null && header is null)
        {
            return;
        }

        var vertical = args.Key is VirtualKey.Up or VirtualKey.Down;
        var controlPressed = IsKeyDown(VirtualKey.Control);
        if (vertical && !controlPressed && header is null && row?.IsRowActionFocused != true)
        {
            return;
        }

        if (!vertical && (controlPressed || (header is null && row?.IsDisclosureFocused != true)))
        {
            return;
        }

        var index = this._list.Items.IndexOf(item!);
        if (index < 0)
        {
            return;
        }

        args.Handled = true;
        if (vertical)
        {
            this.FocusAdjacentRow(index, args.Key == VirtualKey.Down ? 1 : -1);
            return;
        }

        var expand = args.Key == (this.FlowDirection == FlowDirection.RightToLeft ? VirtualKey.Left : VirtualKey.Right);
        var expanded = header?.Group.IsExpanded ?? row!.Entry.IsExpanded;
        if (expanded != expand)
        {
            if (header is not null)
            {
                header.Group.IsExpanded = expand;
            }
            else
            {
                row!.Entry.IsExpanded = expand;
            }
        }
        else if (expand)
        {
            this.FocusAdjacentRow(index, 1);
        }
        else if (row?.Entry.Parent is { } parent && this._rows.TryGetValue(parent, out var parentRow))
        {
            this.FocusListItem(parentRow);
        }
        else if (row is not null && this.IsGrouped)
        {
            for (var i = index - 1; i >= 0; i--)
            {
                if (this._list.Items[i] is PropertyGridGroupHeader group)
                {
                    this.FocusListItem(group);
                    break;
                }
            }
        }
    }

    private static bool IsKeyDown(VirtualKey key)
    {
        return (InputKeyboardSource.GetKeyStateForCurrentThread(key) & CoreVirtualKeyStates.Down) != 0;
    }

    private void FocusAdjacentRow(int index, int step)
    {
        for (var i = index + step; i >= 0 && i < this._list!.Items.Count; i += step)
        {
            if (this.FocusListItem(this._list.Items[i]))
            {
                break;
            }
        }
    }

    private bool FocusListItem(object item)
    {
        if (item is PropertyGridGroupHeader { CanNavigate: false })
        {
            return false;
        }

        this._list!.ScrollIntoView(item);
        this._list.UpdateLayout();
        return item switch
        {
            PropertyGridGroupHeader header => header.FocusHeading(),
            PropertyGridRow row => row.FocusDisclosure() || row.FocusEditor(),
            _ => false
        };
    }

    private void UpdateDivider()
    {
        if (this._columnHeader is null)
        {
            return;
        }

        var rowWidth = Math.Max(0, this.ActualWidth - 24);
        this._columnHeader.Visibility = this.IsColumnHeaderVisible && rowWidth >= 300 ? Visibility.Visible : Visibility.Collapsed;
        if (this._columnHeader.ColumnDefinitions.Count > 0)
        {
            this._columnHeader.ColumnDefinitions[0].Width = new GridLength(EffectiveLabelWidth(rowWidth, this.LabelWidth));
        }
    }

    internal static double EffectiveLabelWidth(double width, double requested)
    {
        return Math.Min(Math.Max(0, width) * 0.45, double.IsFinite(requested) ? Math.Max(64, requested) : 124);
    }

    private void Resize(double delta)
    {
        var width = Math.Max(0, this.ActualWidth - 24);
        if (this.FlowDirection == FlowDirection.RightToLeft)
        {
            delta = -delta;
        }

        this.LabelWidth = EffectiveLabelWidth(width, EffectiveLabelWidth(width, this.LabelWidth) + delta);
    }

    private void OnResize(object sender, DragDeltaEventArgs args)
    {
        this.Resize(args.HorizontalChange);
    }

    private void OnDividerKey(object sender, KeyRoutedEventArgs args)
    {
        if (args.Key is not (VirtualKey.Left or VirtualKey.Right))
        {
            return;
        }

        this.Resize(args.Key == VirtualKey.Left ? -8 : 8);
        args.Handled = true;
    }
}
