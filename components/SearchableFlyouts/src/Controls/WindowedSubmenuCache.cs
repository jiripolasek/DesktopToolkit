// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.Specialized;
using System.Runtime.CompilerServices;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed class WindowedSubmenuCache
{
    private static readonly ConditionalWeakTable<GroupCache, WeakReference<GroupCache>> ActiveGroups = new();
    private readonly ConditionalWeakTable<IEnumerable<SearchableFlyoutItem>, GroupCache> _sources = new();

    internal bool ContainsSource(IEnumerable<SearchableFlyoutItem> source)
    {
        return this._sources.TryGetValue(source, out _);
    }

    internal static void InvalidateGroup(SearchableFlyoutItem group)
    {
        if (group.HasCachedWindowedSubmenu)
        {
            group.HasCachedWindowedSubmenu = false;
            foreach (var cache in LiveCaches(ActiveGroups))
            {
                cache.Remove(group);
            }
        }
    }

    internal void RemoveSource(IEnumerable<SearchableFlyoutItem> source)
    {
        if (this._sources.TryGetValue(source, out var groups)
            && this._sources.Remove(source)
            && groups.Registration.TryGetTarget(out var live))
        {
            live.Clear();
        }
    }

    internal void Remember(
        IEnumerable<SearchableFlyoutItem> source,
        SearchableFlyoutItem[] snapshot,
        SearchableFlyoutItem group,
        SearchableItemsFlyout submenu)
    {
        // A non-observable source's snapshot expires when the flyout closes or refreshes.
        var changes = source as INotifyCollectionChanged;
        var groups = this._sources.GetValue(changes is null ? snapshot : source, static _ => new());
        var registration = ActiveGroups.GetValue(groups, static cache => cache.Registration);
        if (changes is not null)
        {
            SourceChanges.Observe(changes, groups, registration);
        }

        groups.Remember(group, submenu);
        group.HasCachedWindowedSubmenu = true;
    }

    private static IEnumerable<GroupCache> LiveCaches(ConditionalWeakTable<GroupCache, WeakReference<GroupCache>> registrations)
    {
        // A weak table can still enumerate keys awaiting finalization. Use a short weak reference.
        foreach (var (_, registration) in registrations)
        {
            if (registration.TryGetTarget(out var cache))
            {
                yield return cache;
            }
        }
    }

    private sealed class GroupCache
    {
        private readonly ConditionalWeakTable<SearchableFlyoutItem, SearchableItemsFlyout> _groups = new();

        internal WeakReference<GroupCache> Registration { get; }

        internal GroupCache()
        {
            this.Registration = new(this);
        }

        internal void Remember(SearchableFlyoutItem group, SearchableItemsFlyout submenu)
        {
            this._groups.AddOrUpdate(group, submenu);
        }

        internal void Remove(SearchableFlyoutItem group)
        {
            if (this._groups.TryGetValue(group, out var submenu) && this._groups.Remove(group))
            {
                submenu.ReleaseCachedDescendants(group);
            }
        }

        internal void Clear()
        {
            foreach (var (group, submenu) in this._groups)
            {
                submenu.ReleaseCachedDescendants(group);
            }

            this._groups.Clear();
        }
    }

    private sealed class SourceChanges
    {
        private static readonly ConditionalWeakTable<INotifyCollectionChanged, Lazy<SourceChanges>> Sources = new();
        private readonly ConditionalWeakTable<GroupCache, WeakReference<GroupCache>> _caches = new();

        private SourceChanges(INotifyCollectionChanged source)
        {
            source.CollectionChanged += this.OnCollectionChanged;
        }

        internal static void Observe(INotifyCollectionChanged source, GroupCache groups, WeakReference<GroupCache> registration)
        {
            var observer = Sources.GetValue(source, static items => new(() => new SourceChanges(items)));
            observer.Value._caches.AddOrUpdate(groups, registration);
        }

        private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs args)
        {
            if (args.Action == NotifyCollectionChangedAction.Reset)
            {
                foreach (var cache in LiveCaches(this._caches))
                {
                    cache.Clear();
                }
            }
            else if (args.Action is NotifyCollectionChangedAction.Remove or NotifyCollectionChangedAction.Replace
                     && args.OldItems is { } removed)
            {
                foreach (var group in removed.OfType<SearchableFlyoutItem>())
                {
                    foreach (var cache in LiveCaches(this._caches))
                    {
                        cache.Remove(group);
                    }
                }
            }
        }
    }
}
