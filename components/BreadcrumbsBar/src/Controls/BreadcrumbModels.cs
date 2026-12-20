// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Describes a location in a breadcrumb trail or one of its menus.</summary>
/// <param name="Label">The location's display label.</param>
/// <param name="Value">The application object represented by the location.</param>
[WinRT.GeneratedBindableCustomProperty([nameof(Label), nameof(Value), nameof(Description), nameof(IconSource), nameof(HasChildren)], [])]
public sealed partial record BreadcrumbItem(string Label, object? Value = null)
{
    /// <summary>Gets an optional stable identity that lets updated items retain their segment and focus.</summary>
    public object? Key { get; init; }

    /// <summary>Gets additional text used for tooltips and menu filtering.</summary>
    public string? Description { get; init; }

    /// <summary>Gets the location's optional icon.</summary>
    public IconSource? IconSource { get; init; }

    /// <summary>Gets whether to show a child menu. Null follows the presence of a children provider.</summary>
    /// <remarks>True also allows a menu supplied by MenuOpening alone. False marks a leaf.</remarks>
    public bool? HasChildren { get; init; }

    /// <summary>Returns the display label.</summary>
    public override string ToString()
    {
        return this.Label;
    }
}

/// <summary>Identifies where a breadcrumb was invoked.</summary>
public enum BreadcrumbInvocationSource
{
    /// <summary>A visible trail segment.</summary>
    Trail,

    /// <summary>An ancestor in the overflow menu.</summary>
    Overflow,

    /// <summary>An entry in a segment's children menu.</summary>
    Children,

    /// <summary>An entry in the root locations menu.</summary>
    Root,
}

/// <summary>Describes a request to navigate to a breadcrumb location.</summary>
public sealed partial class BreadcrumbItemInvokedEventArgs : EventArgs
{
    /// <summary>Gets the invoked item.</summary>
    public BreadcrumbItem Item { get; }

    /// <summary>Gets the surface that contained the item.</summary>
    public BreadcrumbInvocationSource Source { get; }

    /// <summary>Gets the trail index of the invoked segment or the parent of a child item.</summary>
    public int? TrailIndex { get; }

    /// <summary>Gets the parent when the item was selected from a segment's children menu.</summary>
    public BreadcrumbItem? Parent { get; }

    internal BreadcrumbItemInvokedEventArgs(
        BreadcrumbItem item,
        BreadcrumbInvocationSource source,
        int? trailIndex,
        BreadcrumbItem? parent = null)
    {
        this.Item = item;
        this.Source = source;
        this.TrailIndex = trailIndex;
        this.Parent = parent;
    }
}

/// <summary>Describes a root, child, or overflow menu before the bar opens it.</summary>
public sealed class BreadcrumbMenuOpeningEventArgs : EventArgs
{
    /// <summary>Gets the requested menu, either Root, Children, or Overflow.</summary>
    public BreadcrumbInvocationSource Source { get; }

    /// <summary>Gets the parent for a child menu, or null for root and overflow menus.</summary>
    public BreadcrumbItem? Parent { get; }

    /// <summary>Gets the parent's trail index for a child menu, or null otherwise.</summary>
    public int? TrailIndex { get; }

    /// <summary>Gets the hidden ancestors in trail order, or an empty list for other menus.</summary>
    public IReadOnlyList<BreadcrumbItem> OverflowItems { get; }

    /// <summary>Gets or sets whether to skip this menu and its provider request.</summary>
    public bool Cancel { get; set; }

    /// <summary>Gets or sets the closed flyout the bar should show. Leave null for the searchable menu.</summary>
    public FlyoutBase? Flyout { get; set; }

    internal Func<BreadcrumbItemInvokedEventArgs, bool>? Invoke { get; set; }

    internal BreadcrumbMenuOpeningEventArgs(
        BreadcrumbInvocationSource source,
        BreadcrumbItem? parent,
        int? trailIndex,
        IReadOnlyList<BreadcrumbItem> overflowItems)
    {
        this.Source = source;
        this.Parent = parent;
        this.TrailIndex = trailIndex;
        this.OverflowItems = overflowItems;
    }

    /// <summary>Dismisses the supplied flyout and raises <see cref="BreadcrumbsBar.ItemInvoked"/> for a selection.</summary>
    /// <returns>False for an inactive menu, a canceled close, or an item outside this menu's <see cref="OverflowItems"/>.</returns>
    public bool TryInvokeItem(BreadcrumbItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (this.Invoke is not { } invoke)
        {
            return false;
        }

        if (this.Source != BreadcrumbInvocationSource.Overflow)
        {
            return invoke(new(item, this.Source, this.TrailIndex, this.Parent));
        }

        for (var index = 0; index < this.OverflowItems.Count; index++)
        {
            if (ReferenceEquals(this.OverflowItems[index], item))
            {
                return invoke(new(item, this.Source, index));
            }
        }

        return false;
    }
}
