// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class ColumnListView
{
    private const string ListPresenterPart = "PART_ListPresenter";
    private const string HeaderPresenterPart = "PART_HeaderPresenter";
    private const string HeaderScrollPart = "PART_HeaderScroll";
    private const string SelectionLayerPart = "PART_SelectionLayer";
    private const string SelectionRectanglePart = "PART_SelectionRectangle";

    private readonly ColumnItemsList Items;
    private readonly ColumnHeaderRow Header = new();
    private ContentPresenter? _listPresenter;
    private ContentPresenter? _headerPresenter;
    private Canvas? _selectionLayer;
    private FrameworkElement? _selectionRectangle;
    private bool _headerScrollPending;

    internal CheckBox SelectAllBox { get; } = new() { TabIndex = 0, Visibility = Visibility.Collapsed };

    internal ScrollViewer? HeaderScroll { get; private set; }

    /// <inheritdoc />
    [WinRT.DynamicWindowsRuntimeCast(typeof(ContentPresenter))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ScrollViewer))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Canvas))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    protected override void OnApplyTemplate()
    {
        this.EndSelectionDrag();
        if (this._listPresenter is not null)
        {
            this._listPresenter.Content = null;
        }

        if (this._headerPresenter is not null)
        {
            this._headerPresenter.Content = null;
        }

        if (this.HeaderScroll is { } oldScroll)
        {
            oldScroll.Loaded -= this.HeaderScrollLoaded;
            oldScroll.LayoutUpdated -= this.HeaderScrollLayoutUpdated;
            oldScroll.ViewChanged -= this.HeaderViewChanged;
        }

        if (this._selectionLayer is { } oldLayer)
        {
            oldLayer.PointerCanceled -= this.SelectionCanceled;
            oldLayer.PointerMoved -= this.SelectionMoved;
            oldLayer.PointerReleased -= this.SelectionReleased;
        }

        base.OnApplyTemplate();

        this._listPresenter = this.GetTemplateChild(ListPresenterPart) as ContentPresenter;
        this._headerPresenter = this.GetTemplateChild(HeaderPresenterPart) as ContentPresenter;
        this.HeaderScroll = this.GetTemplateChild(HeaderScrollPart) as ScrollViewer;
        this._selectionLayer = this.GetTemplateChild(SelectionLayerPart) as Canvas;
        this._selectionRectangle = this.GetTemplateChild(SelectionRectanglePart) as FrameworkElement;

        if (this._listPresenter is { } listPresenter)
        {
            listPresenter.Content = this.Items;
        }

        if (this._headerPresenter is { } headerPresenter)
        {
            headerPresenter.Content = this.Header;
        }

        if (this._selectionLayer is { } selectionLayer)
        {
            selectionLayer.PointerCanceled += this.SelectionCanceled;
            selectionLayer.PointerMoved += this.SelectionMoved;
            selectionLayer.PointerReleased += this.SelectionReleased;
        }

        this.Arrange();
        this._headerScrollPending = this.HeaderScroll is not null;
        if (this.HeaderScroll is { } headerScroll)
        {
            headerScroll.Loaded += this.HeaderScrollLoaded;
            headerScroll.LayoutUpdated += this.HeaderScrollLayoutUpdated;
            this.ConnectHeaderScroll();
        }

        this.QueueVisibleChanged();
    }

    private void HeaderScrollLoaded(object sender, RoutedEventArgs args)
    {
        this.ConnectHeaderScroll();
    }

    private void HeaderScrollLayoutUpdated(object? sender, object args)
    {
        this.ConnectHeaderScroll();
    }

    private void ConnectHeaderScroll()
    {
        // A collapsed header can load before it has a horizontal scroll range.
        if (!this._headerScrollPending
            || this.HeaderScroll is not { IsLoaded: true, Visibility: Visibility.Visible, ActualWidth: > 0 } scroll
            || (this._itemsScroll is { HorizontalOffset: > 0 } && scroll.ScrollableWidth <= 0))
        {
            return;
        }

        this._headerScrollPending = false;
        scroll.Loaded -= this.HeaderScrollLoaded;
        scroll.LayoutUpdated -= this.HeaderScrollLayoutUpdated;
        this.SynchronizeHeaderScroll();
        scroll.ViewChanged += this.HeaderViewChanged;
    }

    private void SetItemsScrollViewer(ScrollViewer? scroll)
    {
        if (ReferenceEquals(this._itemsScroll, scroll))
        {
            return;
        }

        if (this._itemsScroll is { } oldScroll)
        {
            oldScroll.ViewChanged -= this.ItemsViewChanged;
        }

        this._itemsScroll = scroll;
        if (scroll is not null)
        {
            scroll.ViewChanged += this.ItemsViewChanged;
            this.Arrange();
            this.SynchronizeHeaderScroll();
            this.QueueChromeMeasure();
        }
    }

    private void SynchronizeHeaderScroll()
    {
        if (this._itemsScroll is { } scroll
            && this.HeaderScroll is { } headerScroll
            && headerScroll.HorizontalOffset != scroll.HorizontalOffset)
        {
            headerScroll.ChangeView(scroll.HorizontalOffset, null, null, true);
        }
    }

    private void HeaderViewChanged(object? sender, ScrollViewerViewChangedEventArgs args)
    {
        if (this.HeaderScroll is { } headerScroll
            && this._itemsScroll is { } itemsScroll
            && itemsScroll.HorizontalOffset != headerScroll.HorizontalOffset)
        {
            itemsScroll.ChangeView(headerScroll.HorizontalOffset, null, null, true);
        }
    }
}
