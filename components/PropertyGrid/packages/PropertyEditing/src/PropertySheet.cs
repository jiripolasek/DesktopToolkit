// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace JPSoftworks.DesktopToolkit.PropertyEditing;

/// <summary>Groups related property entries under a stable identifier and caption.</summary>
public sealed class PropertyGroup : INotifyPropertyChanged
{
    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    private string? _displayName;
    private bool _isExpanded = true;

    internal bool UsesDefaultCaption => this._displayName is null;

    /// <summary>Gets the stable category identifier used to restore view state.</summary>
    public string Id { get; }

    /// <summary>Gets or sets the category caption.</summary>
    public string DisplayName
    {
        get => this._displayName ?? "General";
        set => this.SetProperty(ref this._displayName, value);
    }

    /// <summary>Gets or sets whether the category is expanded.</summary>
    public bool IsExpanded { get => this._isExpanded; set => this.SetProperty(ref this._isExpanded, value); }

    /// <summary>Gets the ordered top-level entries in the category.</summary>
    public ObservableCollection<PropertyEntry> Entries { get; } = [];

    /// <summary>Enumerates all properties in display order, including descendants of collapsed entries.</summary>
    public IEnumerable<PropertyEntry> AllEntries => this.Entries.SelectMany(entry => entry.SelfAndDescendants());

    /// <summary>Creates a group with the grid's localized default category caption.</summary>
    public PropertyGroup(string id)
    {
        this.Id = id;
    }

    /// <summary>Creates a group with an application-supplied caption.</summary>
    public PropertyGroup(string id, string displayName)
        : this(id)
    {
        this._displayName = displayName;
    }

    private void SetProperty<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}

/// <summary>Describes the property groups and entries for one or more objects.</summary>
public sealed class PropertySheet : IDisposable
{
    private readonly List<PropertySheet> _members = [];
    private readonly List<INotifyPropertyChanged> _selectionSources = [];

    private INotifyPropertyChanged? _source;
    private INotifyDataErrorInfo? _validationSource;
    private SynchronizationContext? _notificationContext = SynchronizationContext.Current;
    private Action? _modelErrorsChanged;

    /// <summary>Identifies this view across sheets. Choose a stable, nonlocalized key for an app-defined view.</summary>
    public string? ViewKey { get; set; }

    /// <summary>Gets the ordered categories in the inspector.</summary>
    public ObservableCollection<PropertyGroup> Groups { get; } = [];

    /// <summary>Enumerates entries from all groups.</summary>
    public IEnumerable<PropertyEntry> Entries => this.Groups.SelectMany(group => group.AllEntries);

    /// <summary>Releases model subscriptions and sheets owned by a combined selection.</summary>
    public void Dispose()
    {
        if (this._source is not null)
        {
            this._source.PropertyChanged -= this.OnSourceChanged;
        }

        this._source = null;
        if (this._validationSource is not null)
        {
            this._validationSource.ErrorsChanged -= this.OnErrorsChanged;
            this._validationSource = null;
        }

        this._notificationContext = null;
        this._modelErrorsChanged = null;
        foreach (var source in this._selectionSources)
        {
            source.PropertyChanged -= this.OnSourceChanged;
        }

        this._selectionSources.Clear();
        foreach (var member in this._members)
        {
            member.Dispose();
        }

        this._members.Clear();
    }

    /// <summary>Creates and observes the model's sheet. Dispose it to detach from the model.</summary>
    public static PropertySheet? FromObject(object? selectedObject)
    {
        return FromObject(selectedObject, []);
    }

    /// <summary>Uses the first matching external descriptor, falling back to the model's own sheet.</summary>
    public static PropertySheet? FromObject(object? selectedObject, IReadOnlyList<PropertyObjectDescriptor> descriptors)
    {
        ArgumentNullException.ThrowIfNull(descriptors);
        if (GetFactory(selectedObject, descriptors) is not { } createSheet)
        {
            return null;
        }

        var sheet = createSheet();
        try
        {
            sheet.Observe(selectedObject);
            return sheet;
        }
        catch
        {
            sheet.Dispose();
            throw;
        }
    }

    /// <summary>Creates an owned sheet for properties shared by the selected models, matched by category and property ID.</summary>
    public static PropertySheet? FromObjects(IEnumerable selection)
    {
        return FromObjects(selection, []);
    }

    /// <summary>Resolves a descriptor for each selected model and combines their common properties.</summary>
    public static PropertySheet? FromObjects(IEnumerable selection, IReadOnlyList<PropertyObjectDescriptor> descriptors)
    {
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(descriptors);
        var models = selection.Cast<object?>().Distinct(ReferenceEqualityComparer.Instance).ToArray();
        if (models.Length == 0)
        {
            return null;
        }

        if (models.Length == 1)
        {
            return FromObject(models[0], descriptors);
        }

        var factories = new Func<PropertySheet>[models.Length];
        for (var i = 0; i < models.Length; i++)
        {
            if (GetFactory(models[i], descriptors) is not { } factory)
            {
                return null;
            }

            factories[i] = factory;
        }

        var sheet = new PropertySheet();
        try
        {
            for (var i = 0; i < models.Length; i++)
            {
                var member = factories[i]();
                sheet._members.Add(member);
                if (models[i] is INotifyDataErrorInfo validation)
                {
                    member.SetValidationSource(validation);
                    member.RefreshModelErrors(null);
                }

                member._modelErrorsChanged = sheet.RefreshCombinedErrors;
                if (models[i] is INotifyPropertyChanged observable)
                {
                    observable.PropertyChanged += sheet.OnSourceChanged;
                    sheet._selectionSources.Add(observable);
                }
            }

            var first = sheet._members[0];
            if (sheet._members.All(member => member.ViewKey == first.ViewKey))
            {
                sheet.ViewKey = first.ViewKey;
            }

            foreach (var category in first.Groups)
            {
                var group = category.UsesDefaultCaption
                    ? new PropertyGroup(category.Id)
                    : new PropertyGroup(category.Id, category.DisplayName);
                group.IsExpanded = category.IsExpanded;
                var groups = sheet._members.Select(member => member.Groups.FirstOrDefault(item => item.Id == group.Id)).ToArray();
                if (groups.Any(item => item is null))
                {
                    continue;
                }

                foreach (var entry in category.Entries)
                {
                    var matches = groups.Select(item => item!.Entries.FirstOrDefault(candidate =>
                        candidate.Id == entry.Id && candidate.IsVisible)).ToArray();
                    if (matches.All(item => item is not null) && PropertyEntry.Combine(matches!) is { } combined)
                    {
                        group.Entries.Add(combined);
                    }
                }

                if (group.Entries.Count > 0)
                {
                    sheet.Groups.Add(group);
                }
            }

            sheet.RefreshCombinedErrors();
            return sheet;
        }
        catch
        {
            sheet.Dispose();
            throw;
        }
    }

    private static Func<PropertySheet>? GetFactory(object? instance, IReadOnlyList<PropertyObjectDescriptor> descriptors)
    {
        if (instance is null)
        {
            return null;
        }

        foreach (var descriptor in descriptors)
        {
            if (descriptor.GetFactory(instance) is { } factory)
            {
                return factory;
            }
        }

        return instance is IPropertySheetSource source ? source.CreatePropertySheet : null;
    }

    /// <summary>Subscribes to property changes from the given source, replacing the previous subscription.</summary>
    public void Observe(INotifyPropertyChanged? source)
    {
        this.Observe((object?)source);
    }

    /// <summary>Observes values and property-level validation from the supplied model.</summary>
    public void Observe(object? source)
    {
        if (this._source is not null)
        {
            this._source.PropertyChanged -= this.OnSourceChanged;
        }

        this._source = source as INotifyPropertyChanged;
        if (this._source is not null)
        {
            this._source.PropertyChanged += this.OnSourceChanged;
        }

        this.SetValidationSource(source as INotifyDataErrorInfo);
        this.Refresh();
    }

    /// <summary>Rereads the entries and refreshes any combined selection.</summary>
    public void Refresh()
    {
        this.Refresh(readErrors: true);
    }

    private void Refresh(bool readErrors)
    {
        foreach (var member in this._members)
        {
            member.Refresh(readErrors);
        }

        foreach (var entry in this.Groups.SelectMany(group => group.Entries).ToArray())
        {
            entry.Refresh();
        }

        if (readErrors && this._validationSource is not null)
        {
            this.RefreshModelErrors(null);
        }
    }

    private void OnSourceChanged(object? sender, PropertyChangedEventArgs args)
    {
        this.OnObserverThread(() =>
        {
            if (ReferenceEquals(sender, this._source) || this._selectionSources.Any(source => ReferenceEquals(source, sender)))
            {
                this.Refresh(readErrors: false);
            }
        });
    }

    private void SetValidationSource(INotifyDataErrorInfo? source)
    {
        var clearErrors = this._validationSource is not null && source is null;
        if (this._validationSource is not null)
        {
            this._validationSource.ErrorsChanged -= this.OnErrorsChanged;
        }

        this._notificationContext = SynchronizationContext.Current;
        this._validationSource = source;
        if (source is not null)
        {
            source.ErrorsChanged += this.OnErrorsChanged;
        }
        else if (clearErrors)
        {
            this.RefreshModelErrors(null);
        }
    }

    private void OnErrorsChanged(object? sender, DataErrorsChangedEventArgs args)
    {
        this.OnObserverThread(() =>
        {
            if (this._validationSource is not null && ReferenceEquals(sender, this._validationSource))
            {
                this.RefreshModelErrors(args.PropertyName);
            }
        });
    }

    private void OnObserverThread(Action action)
    {
        if (this._notificationContext is { } context && context != SynchronizationContext.Current)
        {
            context.Post(static state => ((Action)state!).Invoke(), action);
        }
        else
        {
            action();
        }
    }

    private void RefreshModelErrors(string? changedName)
    {
        var changed = false;
        foreach (var entry in this.Entries)
        {
            changed |= entry.ReadModelErrors(this._validationSource, changedName);
        }

        if (changed)
        {
            this._modelErrorsChanged?.Invoke();
        }
    }

    private void RefreshCombinedErrors()
    {
        foreach (var entry in this.Entries)
        {
            entry.RefreshCombinedErrors();
        }
    }
}
