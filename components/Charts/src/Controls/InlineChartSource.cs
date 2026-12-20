// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Globalization;
using Microsoft.UI.Xaml;

namespace JPSoftworks.DesktopToolkit.Charts;

internal enum InlineChange
{
    Appearance,
    Value,
    Coordinates,
    Structure,
}

internal interface IInlineChartElement
{
    Action<InlineChange>? Changed { get; set; }

    string? Key => null;

    object? Identity => this.Key;

    void ObserveChildren(InlineChartSource source) { }

    internal static void OnChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((IInlineChartElement)sender).Changed?.Invoke(InlineChange.Structure);
    }

    internal static void OnCoordinatesChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((IInlineChartElement)sender).Changed?.Invoke(InlineChange.Coordinates);
    }

    internal static void OnValueChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((IInlineChartElement)sender).Changed?.Invoke(InlineChange.Value);
    }

    internal static void OnAppearanceChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((IInlineChartElement)sender).Changed?.Invoke(InlineChange.Appearance);
    }
}

// Fail at the mutation instead of dereferencing a null item on a later dispatcher turn.
internal sealed class InlineChartCollection<T> : ObservableCollection<T>
    where T : class, IInlineChartElement
{
    protected override void InsertItem(int index, T item)
    {
        ArgumentNullException.ThrowIfNull(item);
        base.InsertItem(index, item);
    }

    protected override void SetItem(int index, T item)
    {
        ArgumentNullException.ThrowIfNull(item);
        base.SetItem(index, item);
    }
}

// Live columns also need to be ready for producers before the chart loads.
internal sealed class InlineChartSource
{
    private readonly FrameworkElement _owner;
    private readonly Action<InlineChange> _refresh;
    private readonly bool _liveColumns;
    private readonly Action<InlineChange> _elementChanged;
    private readonly NotifyCollectionChangedEventHandler _structureChanged;
    private readonly List<INotifyCollectionChanged> _collections = [];
    private readonly HashSet<IInlineChartElement> _elements = new(ReferenceEqualityComparer.Instance);
    private readonly List<(IInlineChartElement Element, object? Identity, int Parent)> _order = [];
    private Action? _observeRoots;
    private bool _enabled;
    private bool _queued;
    private InlineChange? _pending;

    internal InlineChartSource(
        FrameworkElement owner,
        bool enabled,
        Action<InlineChange> refresh,
        bool usesPalette = false,
        bool liveColumns = false)
    {
        this._owner = owner;
        this._refresh = refresh;
        this._enabled = enabled;
        this._liveColumns = liveColumns;
        owner.Loaded += this.OnLoaded;
        if (liveColumns)
        {
            // A trace retained by the app must not keep an unloaded graph alive.
            var weak = new WeakReference<InlineChartSource>(this);

            void Publish(InlineChange change)
            {
                if (weak.TryGetTarget(out var source) && source._enabled)
                {
                    source.ApplyChange(change);
                }
            }

            this._elementChanged = Publish;
            this._structureChanged = (_, _) => Publish(InlineChange.Structure);
        }
        else
        {
            this._elementChanged = this.QueueRefresh;
            this._structureChanged = (_, _) => this.QueueRefresh(InlineChange.Structure);
            owner.Unloaded += this.OnUnloaded;
        }

        if (usesPalette)
        {
            owner.ActualThemeChanged += (_, _) => this.RefreshPalette();
            owner.RegisterPropertyChangedCallback(ChartPalette.ColorsProperty, (_, _) => this.RefreshPalette());
            owner.RegisterPropertyChangedCallback(ChartPalette.AppearanceProperty, (_, _) => this.RefreshPalette());
        }
    }

    private void RefreshPalette()
    {
        this.Invalidate(InlineChange.Appearance);
    }

    internal void Invalidate(InlineChange change)
    {
        if (this._enabled && this._owner.IsLoaded && this._order.Count > 0)
        {
            this.QueueRefresh(change);
        }
    }

    internal static ChartAppearance? WithColor(ChartAppearance? style, Windows.UI.Color? color)
    {
        return color is null ? style : (style ?? ChartAppearance.Empty) with { Fill = null, FillColor = color };
    }

    internal static string Title(string? name, int index)
    {
        return string.IsNullOrWhiteSpace(name) ? (index + 1).ToString(CultureInfo.CurrentCulture) : name;
    }

    // Several bindings can temporarily describe an incomplete or invalid snapshot.
    internal static T? Snapshot<T>(Func<T?> create)
        where T : class
    {
        try
        {
            return create();
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    internal ObservableCollection<T> Create<T>()
        where T : class, IInlineChartElement
    {
        var collection = new InlineChartCollection<T>();
        this._observeRoots += () => this.Observe(collection);
        if (this._enabled && (this._liveColumns || this._owner.IsLoaded))
        {
            this.Observe(collection);
        }

        return collection;
    }

    internal void SetEnabled(bool enabled)
    {
        this.StopObserving();
        this._enabled = enabled;
        if (enabled && (this._liveColumns || this._owner.IsLoaded))
        {
            this._observeRoots?.Invoke();
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        if (!this._enabled)
        {
            return;
        }

        var previous = this._order.ToArray();
        this.StopObserving();
        this._observeRoots?.Invoke();
        if (previous.Length > 0 || this._order.Count > 0)
        {
            this._refresh(this._order.SequenceEqual(previous) ? InlineChange.Value : InlineChange.Structure);
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        if (!this._owner.IsLoaded)
        {
            this.StopObserving(keepOrder: true);
        }
    }

    internal void Observe<T>(ObservableCollection<T> collection)
        where T : class, IInlineChartElement
    {
        var parent = this._collections.Count;
        this._collections.Add(collection);
        collection.CollectionChanged += this._structureChanged;
        foreach (var item in collection)
        {
            this._order.Add((item, item.Identity, parent));
            if (this._elements.Add(item))
            {
                item.Changed += this._elementChanged;
                item.ObserveChildren(this);
            }
        }
    }

    private void StopObserving(bool keepOrder = false)
    {
        this._pending = null;
        foreach (var collection in this._collections)
        {
            collection.CollectionChanged -= this._structureChanged;
        }

        foreach (var item in this._elements)
        {
            item.Changed -= this._elementChanged;
        }

        this._collections.Clear();
        this._elements.Clear();
        if (!keepOrder)
        {
            this._order.Clear();
        }
    }

    private void QueueRefresh(InlineChange change)
    {
        if (this._pending is null || change > this._pending)
        {
            this._pending = change;
        }

        if (!this._queued)
        {
            this._queued = this._owner.DispatcherQueue.TryEnqueue(this.Refresh);
        }
    }

    private void Refresh()
    {
        this._queued = false;
        if (!this._enabled || !this._owner.IsLoaded || this._pending is not { } change)
        {
            return;
        }

        this._pending = null;
        this.ApplyChange(change);
    }

    private void ApplyChange(InlineChange change)
    {
        if (change == InlineChange.Structure)
        {
            this.StopObserving();
            this._observeRoots?.Invoke();
        }

        this._refresh(change);
    }
}
