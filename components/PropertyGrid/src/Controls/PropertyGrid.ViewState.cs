// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections;
using System.Collections.Specialized;
using System.Runtime.CompilerServices;
using JPSoftworks.DesktopToolkit.PropertyEditing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class PropertyGrid
{
    /// <summary>Identifies the <see cref="ViewKey"/> dependency property.</summary>
    public static readonly DependencyProperty ViewKeyProperty = Register(nameof(ViewKey), typeof(string), null);

    /// <summary>Identifies the <see cref="SelectedObjects"/> dependency property.</summary>
    public static readonly DependencyProperty SelectedObjectsProperty = Register(nameof(SelectedObjects), typeof(object), null);

    private readonly Dictionary<(Type Type, string Key), PropertySheetViewState> _views = [];
    private readonly ConditionalWeakTable<PropertySheet, PropertySheetViewState> _manualViews = new();
    private readonly ConditionalWeakTable<PropertySheet, PropertySheetViewState> _initialExpansion = new();
    private int _activation;
    private PropertySheetViewState? _place;
    private INotifyCollectionChanged? _selectionCollection;
    private ScrollViewer? _scroll;
    private double? _pendingOffset;
    private Type? _selectionType;
    private bool _hasDisplayedView;
    private bool _changingSheet;
    private int _generation;

    /// <summary>Optional host-defined view identity. A nonempty key overrides the sheet's ViewKey.</summary>
    public string? ViewKey { get => (string?)this.GetValue(ViewKeyProperty); set => this.SetValue(ViewKeyProperty, value); }

    /// <summary>Inspects common properties of a selection. Use null to return to SelectedObject.</summary>
    public IEnumerable? SelectedObjects
    {
        get => (IEnumerable?)this.GetValue(SelectedObjectsProperty);
        set => this.SetValue(SelectedObjectsProperty, value);
    }

    /// <summary>Captures expansion, filter, selected path, and scroll offset without retaining the source.</summary>
    public PropertySheetViewState CaptureViewState()
    {
        var state = new PropertySheetViewState();
        this.Capture(state);
        return state;
    }

    /// <summary>Applies matching IDs to the current sheet without moving keyboard focus.</summary>
    public void RestoreViewState(PropertySheetViewState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        this.ApplyState(state, true);
        this.Rebuild();
        this.RestoreScroll();
    }

    private void Capture(PropertySheetViewState state)
    {
        if (this.ActiveSheet is not { } sheet)
        {
            return;
        }

        state.CaptureExpansion(sheet);
        state.SelectedPropertyId = this.SelectedProperty?.Id;
        state.SelectedCategoryId = this.SelectedProperty is { } selected
            ? sheet.Groups.FirstOrDefault(group => group.AllEntries.Contains(selected))?.Id
            : null;
        state.FilterText = this.FilterText;
        state.VerticalOffset = this._pendingOffset ?? this.GetScroll()?.VerticalOffset ?? 0;
    }

    private void SavePlace()
    {
        if (this._place is not null)
        {
            this.Capture(this._place);
        }

        this._place = null;
        this._pendingOffset = null;
        this._generation++;
    }

    private void RestorePlace()
    {
        if (this.ActiveSheet is not { } sheet)
        {
            return;
        }

        var viewKey = string.IsNullOrEmpty(this.ViewKey) ? sheet.ViewKey : this.ViewKey;
        var keyed = !string.IsNullOrEmpty(viewKey);
        if (keyed && this.Properties is not null)
        {
            var baseline = this._initialExpansion.GetValue(
                sheet, static source =>
                {
                    var state = new PropertySheetViewState();
                    state.CaptureExpansion(source);
                    return state;
                });
            baseline.RestoreExpansion(sheet);
        }

        if (!keyed && this.Properties is not null)
        {
            if (this._manualViews.TryGetValue(sheet, out this._place))
            {
                this.ApplyState(this._place, false);
            }
            else
            {
                this._manualViews.Add(sheet, this._place = new PropertySheetViewState());
            }

            this._hasDisplayedView = true;
            return;
        }

        var type = keyed ? typeof(PropertySheet) :
            this.SelectedObjects is not null ? this._selectionType ?? typeof(IEnumerable) : this.SelectedObject!.GetType();
        var key = (type, viewKey ?? string.Empty);
        if (this._views.TryGetValue(key, out this._place))
        {
            this.ApplyState(this._place, keyed);
        }
        else
        {
            this._views.Add(key, this._place = new PropertySheetViewState());
            this._pendingOffset = 0;
            if (keyed && this._hasDisplayedView)
            {
                this.ApplyState(this._place, true);
            }
        }

        this._hasDisplayedView = true;
    }

    private void ApplyState(PropertySheetViewState state, bool restoreFilter)
    {
        if (this.ActiveSheet is not { } sheet)
        {
            return;
        }

        this._generation++;
        this._changingSheet = true;
        try
        {
            state.RestoreExpansion(sheet);
            if (restoreFilter)
            {
                this.FilterText = state.FilterText;
            }

            var group = sheet.Groups.FirstOrDefault(item => item.Id == state.SelectedCategoryId);
            this.SelectedProperty = group?.AllEntries.FirstOrDefault(entry => entry.Id == state.SelectedPropertyId);
            this._pendingOffset = double.IsFinite(state.VerticalOffset) ? Math.Max(0, state.VerticalOffset) : 0;
        }
        finally
        {
            this._changingSheet = false;
        }
    }

    private void RestoreScroll()
    {
        if (this._pendingOffset is not { } offset || this._list is null || !this.IsLoaded)
        {
            return;
        }

        var generation = this._generation;
        this.DispatcherQueue.TryEnqueue(
            Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
            {
                if (generation != this._generation || !this.IsLoaded || this._list is null)
                {
                    return;
                }

                this._list.UpdateLayout();
                this.GetScroll()?.ChangeView(null, offset, null, true);
                this._pendingOffset = null;
            });
    }

    private ScrollViewer? GetScroll()
    {
        return this._scroll ??= FindScroll(this._list);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ScrollViewer))]
    private static ScrollViewer? FindScroll(DependencyObject? item)
    {
        if (item is null)
        {
            return null;
        }

        if (item is ScrollViewer scroll)
        {
            return scroll;
        }

        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(item); i++)
        {
            if (FindScroll(VisualTreeHelper.GetChild(item, i)) is { } child)
            {
                return child;
            }
        }

        return null;
    }

    private void AttachSelection()
    {
        if (this.Properties is not null)
        {
            return;
        }

        this.ObjectDescriptors.CollectionChanged += this.OnSelectionChanged;
        this._selectionCollection = this.SelectedObjects as INotifyCollectionChanged;
        if (this._selectionCollection is not null)
        {
            this._selectionCollection.CollectionChanged += this.OnSelectionChanged;
        }
    }

    private void DetachSelection()
    {
        this.ObjectDescriptors.CollectionChanged -= this.OnSelectionChanged;
        if (this._selectionCollection is not null)
        {
            this._selectionCollection.CollectionChanged -= this.OnSelectionChanged;
        }

        this._selectionCollection = null;
    }

    private void OnSelectionChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        this.QueueSourceChange();
    }
}
