// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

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

    Brush? Fill => null;

    Brush? Stroke => null;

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

// Shared axes have no Loaded event. Live columns must be ready before the chart loads.
internal sealed class InlineChartSource
{
    private static readonly DependencyProperty InlineMarksProperty = DependencyProperty.RegisterAttached(
        "InlineMarks", typeof(DependencyObjectCollection), typeof(InlineChartSource), new PropertyMetadata(null));

    private static readonly DependencyProperty InlineBrushOwnersProperty = DependencyProperty.RegisterAttached(
        "InlineBrushOwners", typeof(DependencyObjectCollection), typeof(InlineChartSource), new PropertyMetadata(null));

    private readonly FrameworkElement? _owner;
    private readonly Action<InlineChange> _refresh;
    private readonly WeakReference<InlineChartSource>? _immediateSource;
    private readonly Action<InlineChange> _queueRefresh;
    private readonly NotifyCollectionChangedEventHandler _structureChanged;
    private readonly List<INotifyCollectionChanged> _collections = [];
    private readonly Dictionary<IInlineChartElement, Action<InlineChange>> _elements = new(ReferenceEqualityComparer.Instance);
    private readonly List<(IInlineChartElement Element, object? Identity, int Parent)> _order = [];
    private Action? _observeRoots;
    private DependencyObject? _markOwner;
    private DependencyObjectCollection? _brushOwners;
    private bool _enabled;
    private bool _queued;
    private InlineChange? _pending;

    internal InlineChartSource(
        FrameworkElement? owner,
        bool enabled,
        Action<InlineChange> refresh,
        bool usesPalette = false,
        bool liveColumns = false)
    {
        this._owner = owner;
        this._refresh = refresh;
        this._enabled = enabled;
        this._queueRefresh = this.QueueRefresh;
        if (liveColumns || owner is null)
        {
            // Retaining a mark or trace must not keep its owner alive.
            this._immediateSource = new(this);
            this._structureChanged = CreateWeakCollectionHandler(this._immediateSource);
        }
        else
        {
            this._structureChanged = (_, _) => this.QueueRefresh(InlineChange.Structure);
        }

        if (owner is null)
        {
            return;
        }

        owner.Loaded += this.OnLoaded;
        if (this._immediateSource is null)
        {
            owner.Unloaded += this.OnUnloaded;
        }

        if (usesPalette)
        {
            owner.ActualThemeChanged += (_, _) => this.RefreshPalette();
            owner.RegisterPropertyChangedCallback(ChartPalette.ColorsProperty, (_, _) => this.RefreshPalette());
            owner.RegisterPropertyChangedCallback(ChartPalette.CycleModeProperty, (_, _) => this.RefreshPalette());
            owner.RegisterPropertyChangedCallback(ChartPalette.MapProperty, (_, _) => this.RefreshPalette());
            owner.RegisterPropertyChangedCallback(ChartPalette.AppearanceProperty, (_, _) => this.RefreshPalette());
        }
    }

    private void RefreshPalette()
    {
        this.Invalidate(InlineChange.Appearance);
    }

    internal void Invalidate(InlineChange change)
    {
        if (this._enabled && this._owner?.IsLoaded == true && this._order.Count > 0)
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

    internal ObservableCollection<T> Create<T>(DependencyObject? markOwner = null)
        where T : DependencyObject, IInlineChartElement
    {
        var collection = new InlineChartCollection<T>();
        this._observeRoots += ObserveRoot;
        if (this._enabled && (this._immediateSource is not null || this._owner?.IsLoaded == true))
        {
            ObserveRoot();
        }

        return collection;

        void ObserveRoot()
        {
            if (markOwner is not null && collection.Count > 0)
            {
                // Assign a populated native collection so WinUI also themes marks added after load.
                DependencyObjectCollection marks = [.. collection];
                markOwner.SetValue(InlineMarksProperty, marks);
                this._markOwner = markOwner;
            }

            this.Observe(collection);
        }
    }

    internal void SetEnabled(bool enabled)
    {
        this.StopObserving();
        this._enabled = enabled;
        if (enabled && (this._immediateSource is not null || this._owner?.IsLoaded == true))
        {
            this.ObserveRoots();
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
        this.ObserveRoots();
        if (previous.Length > 0 || this._order.Count > 0)
        {
            this._refresh(this._order.SequenceEqual(previous) ? InlineChange.Value : InlineChange.Structure);
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        if (this._owner?.IsLoaded == false)
        {
            this.StopObserving(keepOrder: true);
        }
    }

    private void ObserveRoots()
    {
        this._observeRoots?.Invoke();
        if (this._brushOwners is not null)
        {
            // Data and milestones can change independently on the same chart.
            this._owner?.SetValue(InlineBrushOwnersProperty, this._brushOwners);
        }
    }

    internal void Observe<T>(ObservableCollection<T> collection)
        where T : DependencyObject, IInlineChartElement
    {
        var parent = this._collections.Count;
        this._collections.Add(collection);
        collection.CollectionChanged += this._structureChanged;
        foreach (var item in collection)
        {
            this._order.Add((item, item.Identity, parent));
            var handler = this._immediateSource is { } source ? WeakSubscription.Create(item, source) : this._queueRefresh;
            if (this._elements.TryAdd(item, handler))
            {
                item.Changed += handler;
                item.ObserveChildren(this);
                if (this._markOwner is null && (item.Fill is not null || item.Stroke is not null))
                {
                    (this._brushOwners ??= []).Add(item);
                }
            }
        }
    }

    private static NotifyCollectionChangedEventHandler CreateWeakCollectionHandler(WeakReference<InlineChartSource> weak)
    {
        void OnChanged(object? sender, NotifyCollectionChangedEventArgs args)
        {
            if (!weak.TryGetTarget(out var source))
            {
                if (sender is INotifyCollectionChanged collection)
                {
                    collection.CollectionChanged -= OnChanged;
                }
            }
            else if (source._enabled)
            {
                source.ApplyChange(InlineChange.Structure);
            }
        }

        return OnChanged;
    }

    private void StopObserving(bool keepOrder = false)
    {
        this._pending = null;
        foreach (var collection in this._collections)
        {
            collection.CollectionChanged -= this._structureChanged;
        }

        foreach (var (item, handler) in this._elements)
        {
            item.Changed -= handler;
        }

        this._markOwner?.ClearValue(InlineMarksProperty);
        this._markOwner = null;
        if (this._brushOwners is not null)
        {
            this._owner?.ClearValue(InlineBrushOwnersProperty);
            this._brushOwners = null;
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

        if (!this._queued && this._owner is not null)
        {
            this._queued = this._owner.DispatcherQueue.TryEnqueue(this.Refresh);
        }
    }

    private void Refresh()
    {
        this._queued = false;
        if (!this._enabled || this._owner?.IsLoaded != true || this._pending is not { } change)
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
            this.ObserveRoots();
        }

        this._refresh(change);
    }

    private sealed class WeakSubscription(IInlineChartElement item, WeakReference<InlineChartSource> source)
    {
        private bool IsAlive => source.TryGetTarget(out _);

        internal static Action<InlineChange> Create(IInlineChartElement item, WeakReference<InlineChartSource> source)
        {
            // Shared marks can outlive many axes without being edited.
            if (item.Changed is { } handlers)
            {
                foreach (Action<InlineChange> handler in handlers.GetInvocationList())
                {
                    if (handler.Target is WeakSubscription subscription && !subscription.IsAlive)
                    {
                        item.Changed -= handler;
                    }
                }
            }

            return new WeakSubscription(item, source).OnChanged;
        }

        private void OnChanged(InlineChange change)
        {
            if (!source.TryGetTarget(out var target))
            {
                item.Changed -= this.OnChanged;
            }
            else if (target._enabled)
            {
                target.ApplyChange(change);
            }
        }
    }
}
