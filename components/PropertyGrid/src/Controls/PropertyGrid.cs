// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using JPSoftworks.DesktopToolkit.PropertyEditing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Displays a searchable inspector for a property sheet or a selection of objects.</summary>
[TemplatePart(Name = "PART_List", Type = typeof(ListView))]
[TemplatePart(Name = "PART_Search", Type = typeof(TextBox))]
[TemplatePart(Name = "PART_Empty", Type = typeof(TextBlock))]
[TemplatePart(Name = "PART_Description", Type = typeof(TextBlock))]
[TemplatePart(Name = "PART_ColumnHeader", Type = typeof(Grid))]
[TemplatePart(Name = "PART_Divider", Type = typeof(Thumb))]
[TemplatePart(Name = "PART_Help", Type = typeof(ButtonBase))]
[TemplatePart(Name = "PART_HelpFooter", Type = typeof(UIElement))]
[TemplatePart(Name = "PART_PropertyHeading", Type = typeof(TextBlock))]
[TemplatePart(Name = "PART_ValueHeading", Type = typeof(TextBlock))]
public sealed partial class PropertyGrid : Control
{
    /// <summary>Occurs when a property value is committed.</summary>
    public event EventHandler<PropertyValueChangedEventArgs>? PropertyValueChanged;

    /// <summary>Identifies the <see cref="Properties"/> dependency property.</summary>
    public static readonly DependencyProperty PropertiesProperty = Register(nameof(Properties), typeof(PropertySheet), null);

    /// <summary>Identifies the <see cref="SelectedObject"/> dependency property.</summary>
    public static readonly DependencyProperty SelectedObjectProperty = Register(nameof(SelectedObject), typeof(object), null);

    /// <summary>Identifies the <see cref="FilterText"/> dependency property.</summary>
    public static readonly DependencyProperty FilterTextProperty = Register(nameof(FilterText), typeof(string), string.Empty);

    /// <summary>Identifies the <see cref="IsSearchVisible"/> dependency property.</summary>
    public static readonly DependencyProperty IsSearchVisibleProperty = Register(nameof(IsSearchVisible), typeof(bool), true);

    /// <summary>Identifies the <see cref="IsColumnHeaderVisible"/> dependency property.</summary>
    public static readonly DependencyProperty IsColumnHeaderVisibleProperty = Register(nameof(IsColumnHeaderVisible), typeof(bool), true);

    /// <summary>Identifies the attached property for editor templates that handle mixed selections.</summary>
    public static readonly DependencyProperty SupportsMixedValuesProperty = DependencyProperty.RegisterAttached(
        "SupportsMixedValues", typeof(bool), typeof(PropertyGrid), new PropertyMetadata(false));

    /// <summary>Identifies the <see cref="IsDescriptionPaneVisible"/> dependency property.</summary>
    public static readonly DependencyProperty IsDescriptionPaneVisibleProperty = Register(
        nameof(IsDescriptionPaneVisible), typeof(bool), true);

    /// <summary>Identifies the <see cref="IsGrouped"/> dependency property.</summary>
    public static readonly DependencyProperty IsGroupedProperty = Register(nameof(IsGrouped), typeof(bool), true);

    /// <summary>Identifies the <see cref="IsReadOnly"/> dependency property.</summary>
    public static readonly DependencyProperty IsReadOnlyProperty = Register(nameof(IsReadOnly), typeof(bool), false);

    /// <summary>Identifies the <see cref="LabelWidth"/> dependency property.</summary>
    public static readonly DependencyProperty LabelWidthProperty = Register(nameof(LabelWidth), typeof(double), 124d);

    /// <summary>Identifies the <see cref="EditorTemplateSelector"/> dependency property.</summary>
    public static readonly DependencyProperty EditorTemplateSelectorProperty = Register(
        nameof(EditorTemplateSelector), typeof(DataTemplateSelector), null);

    /// <summary>Identifies the <see cref="SelectedProperty"/> dependency property.</summary>
    public static readonly DependencyProperty SelectedPropertyProperty = Register(nameof(SelectedProperty), typeof(PropertyEntry), null);

    private readonly Dictionary<PropertyEntry, PropertyGridRow> _rows = [];
    private readonly Dictionary<PropertyGroup, PropertyGridGroupHeader> _headers = [];
    private readonly List<Action> _unsubscribe = [];

    private ListView? _list;
    private TextBox? _search;
    private TextBlock? _empty;
    private TextBlock? _description;
    private bool _rebuilding;
    private bool _sourceAttached;
    private PropertySheet? _objectSheet;
    private PropertyGridRow? _firstMatch;

    private PropertySheet? ActiveSheet { get; set; }

    /// <summary>Caller-owned sheet. Takes precedence over object selection.</summary>
    public PropertySheet? Properties
    {
        get => (PropertySheet?)this.GetValue(PropertiesProperty);
        set => this.SetValue(PropertiesProperty, value);
    }

    /// <summary>Inspects a model with generated or manually supplied descriptors.</summary>
    public object? SelectedObject { get => this.GetValue(SelectedObjectProperty); set => this.SetValue(SelectedObjectProperty, value); }

    /// <summary>Gets or sets the text used to filter visible properties.</summary>
    public string FilterText
    {
        get => (string?)this.GetValue(FilterTextProperty) ?? string.Empty;
        set => this.SetValue(FilterTextProperty, value);
    }

    /// <summary>Gets or sets whether the built-in filter box is shown.</summary>
    public bool IsSearchVisible
    {
        get => (bool)this.GetValue(IsSearchVisibleProperty);
        set => this.SetValue(IsSearchVisibleProperty, value);
    }

    /// <summary>Shows the column headings and resize handle when the layout has room for columns.</summary>
    public bool IsColumnHeaderVisible
    {
        get => (bool)this.GetValue(IsColumnHeaderVisibleProperty);
        set => this.SetValue(IsColumnHeaderVisibleProperty, value);
    }

    /// <summary>Gets or sets whether the description and help button can appear below the property list. The default is true.</summary>
    public bool IsDescriptionPaneVisible
    {
        get => (bool)this.GetValue(IsDescriptionPaneVisibleProperty);
        set => this.SetValue(IsDescriptionPaneVisibleProperty, value);
    }

    /// <summary>Gets or sets whether properties are displayed under category headings.</summary>
    public bool IsGrouped { get => (bool)this.GetValue(IsGroupedProperty); set => this.SetValue(IsGroupedProperty, value); }

    /// <summary>Gets or sets whether editing is disabled throughout the inspector.</summary>
    public bool IsReadOnly { get => (bool)this.GetValue(IsReadOnlyProperty); set => this.SetValue(IsReadOnlyProperty, value); }

    /// <summary>Gets or sets the preferred width of the label column.</summary>
    public double LabelWidth { get => (double)this.GetValue(LabelWidthProperty); set => this.SetValue(LabelWidthProperty, value); }

    /// <summary>Gets or sets the selector consulted when choosing an editor for an entry.</summary>
    public DataTemplateSelector? EditorTemplateSelector
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplateSelector))]
        get => (DataTemplateSelector?)this.GetValue(EditorTemplateSelectorProperty);
        set => this.SetValue(EditorTemplateSelectorProperty, value);
    }

    /// <summary>Gets or sets the selected entry.</summary>
    public PropertyEntry? SelectedProperty
    {
        get => (PropertyEntry?)this.GetValue(SelectedPropertyProperty);
        set => this.SetValue(SelectedPropertyProperty, value);
    }

    /// <summary>Gets the custom editor definitions available to this grid.</summary>
    public ObservableCollection<PropertyEditorDefinition> Editors { get; } = [];

    /// <summary>External descriptors for this grid. The first match takes precedence over the selected object's own sheet.</summary>
    public ObservableCollection<PropertyObjectDescriptor> ObjectDescriptors { get; } = [];

    /// <summary>Initializes a property grid.</summary>
    public PropertyGrid()
    {
        this.DefaultStyleKey = typeof(PropertyGrid);
        WinUIResourceStrings.ObserveChanges(this, this.RefreshLanguage);
        this.Loaded += (_, _) =>
        {
            if (!this._sourceAttached)
            {
                this._activation++;
                this.LoadSheet();
            }
        };
        ElementLifetime.OnDetached(
            this, () =>
            {
                this._activation++;
                this.ClearSheet();
            });
        this.AddHandler(PreviewKeyDownEvent, new Microsoft.UI.Xaml.Input.KeyEventHandler(this.OnGridKeyDown), true);
        this.SizeChanged += (_, _) => this.UpdateDivider();
    }

    /// <summary>Gets whether this editor template can present and edit mixed values.</summary>
    public static bool GetSupportsMixedValues(DataTemplate template)
    {
        return (bool)template.GetValue(SupportsMixedValuesProperty);
    }

    /// <summary>Opts this editor template into editing entries with different values across the selection.</summary>
    public static void SetSupportsMixedValues(DataTemplate template, bool value)
    {
        template.SetValue(SupportsMixedValuesProperty, value);
    }

    /// <summary>Rereads the displayed values after a model changes without raising property notifications.</summary>
    public void Refresh()
    {
        this.ActiveSheet?.Refresh();
    }

    private static DependencyProperty Register(string name, Type type, object? value)
    {
        return DependencyProperty.Register(
            name, type, typeof(PropertyGrid), new PropertyMetadata(
                value, (sender, args) =>
                {
                    var grid = (PropertyGrid)sender;
                    if (args.Property == PropertiesProperty
                        || args.Property == SelectedObjectProperty
                        || args.Property == SelectedObjectsProperty
                        || args.Property == ViewKeyProperty)
                    {
                        if ((args.Property == SelectedObjectProperty || args.Property == SelectedObjectsProperty)
                            && grid.Properties is not null)
                        {
                            return;
                        }

                        if (args.Property == SelectedObjectProperty && grid.SelectedObjects is not null)
                        {
                            return;
                        }

                        grid.QueueSourceChange();
                        return;
                    }

                    if (args.Property == SelectedPropertyProperty)
                    {
                        grid.SetRowSelected(args.OldValue, false);
                        grid.SetRowSelected(args.NewValue, true);
                    }

                    if (grid._changingSheet)
                    {
                        return;
                    }

                    if (args.Property == SelectedPropertyProperty || args.Property == IsDescriptionPaneVisibleProperty)
                    {
                        grid.UpdateDescription();
                    }
                    else
                    {
                        grid.Rebuild();
                    }
                }));
    }

    private void QueueSourceChange()
    {
        var version = ++this._activation;
        this.ClearSheet();
        if (this.IsLoaded)
        {
            this.DispatcherQueue.TryEnqueue(() =>
            {
                if (version == this._activation && this.IsLoaded)
                {
                    this.LoadSheet();
                }
            });
        }
    }

    private void LoadSheet()
    {
        // An empty selection still has subscriptions even when it produces no sheet.
        this._sourceAttached = true;
        this.AttachSelection();
        if (this.Properties is null && this.SelectedObjects is { } source)
        {
            var selection = source.Cast<object?>().ToArray();
            this._selectionType = selection.FirstOrDefault()?.GetType();
            if (selection.Any(item => item?.GetType() != this._selectionType))
            {
                this._selectionType = null;
            }

            this._objectSheet = PropertySheet.FromObjects(selection, this.ObjectDescriptors);
        }
        else if (this.Properties is null)
        {
            this._objectSheet = PropertySheet.FromObject(this.SelectedObject, this.ObjectDescriptors);
        }

        this.ActiveSheet = this.Properties ?? this._objectSheet;
        this.RestorePlace();
        this.Subscribe();
        this.Rebuild();
        this.RestoreScroll();
    }

    private void ClearSheet()
    {
        this.SavePlace();
        this._changingSheet = true;
        try
        {
            this._sourceAttached = false;
            this.DetachSelection();
            foreach (var row in this._rows.Values)
            {
                row.DetachEditor();
            }

            this.Unsubscribe();
            this._openHelp?.Hide();
            this._list?.Items.Clear();
            this._rows.Clear();
            this._headers.Clear();
            this._firstMatch = null;
            this.ActiveSheet = null;
            this._objectSheet?.Dispose();
            this._objectSheet = null;
            this.SelectedProperty = null;
        }
        finally
        {
            this._changingSheet = false;
        }
    }

    /// <inheritdoc />
    [WinRT.DynamicWindowsRuntimeCast(typeof(ListView))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBlock))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBox))]
    protected override void OnApplyTemplate()
    {
        this.DetachTemplateParts();
        if (this._search is not null)
        {
            this._search.TextChanged -= this.OnSearchChanged;
        }

        this._list?.Items.Clear();
        base.OnApplyTemplate();
        this._list = this.GetTemplateChild("PART_List") as ListView;
        this._search = this.GetTemplateChild("PART_Search") as TextBox;
        this._empty = this.GetTemplateChild("PART_Empty") as TextBlock;
        this._description = this.GetTemplateChild("PART_Description") as TextBlock;
        if (this._search is not null)
        {
            this._search.TextChanged += this.OnSearchChanged;
        }

        this.AttachTemplateParts();
        this.AttachLocalizedLabels();
        this.RestoreScroll();
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs args)
    {
        if (!this._rebuilding && this._search is not null)
        {
            this.FilterText = this._search.Text;
        }
    }

    private void Subscribe()
    {
        this.Unsubscribe();
        this.Editors.CollectionChanged += this.OnCollectionChanged;
        this._unsubscribe.Add(() => this.Editors.CollectionChanged -= this.OnCollectionChanged);
        foreach (var editor in this.Editors)
        {
            editor.Changed += this.OnEditorChanged;
            this._unsubscribe.Add(() => editor.Changed -= this.OnEditorChanged);
        }

        if (this.ActiveSheet is not { } sheet)
        {
            return;
        }

        sheet.Groups.CollectionChanged += this.OnCollectionChanged;
        this._unsubscribe.Add(() => sheet.Groups.CollectionChanged -= this.OnCollectionChanged);
        foreach (var group in sheet.Groups.Distinct())
        {
            group.Entries.CollectionChanged += this.OnCollectionChanged;
            group.PropertyChanged += this.OnGroupChanged;
            this._unsubscribe.Add(() =>
            {
                group.Entries.CollectionChanged -= this.OnCollectionChanged;
                group.PropertyChanged -= this.OnGroupChanged;
            });
        }

        foreach (var entry in sheet.Entries.Distinct())
        {
            entry.PropertyChanged += this.OnEntryChanged;
            entry.ValueCommitted += this.OnValueCommitted;
            entry.EditCompleted += this.OnEditCompleted;
            this._unsubscribe.Add(() =>
            {
                entry.PropertyChanged -= this.OnEntryChanged;
                entry.ValueCommitted -= this.OnValueCommitted;
                entry.EditCompleted -= this.OnEditCompleted;
            });
        }
    }

    private void Unsubscribe()
    {
        foreach (var action in this._unsubscribe)
        {
            action();
        }

        this._unsubscribe.Clear();
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        this.Subscribe();
        this.Rebuild();
    }

    private void OnGroupChanged(object? sender, PropertyChangedEventArgs args)
    {
        this.Rebuild();
    }

    private void OnEditorChanged(object? sender, EventArgs args)
    {
        this.Rebuild();
    }

    private void OnValueCommitted(object? sender, PropertyValueChangedEventArgs args)
    {
        this.PropertyValueChanged?.Invoke(this, args);
    }

    private void OnEditCompleted(object? sender, PropertyEditEventArgs args)
    {
        this.PropertyEditCompleted?.Invoke(this, args);
    }

    private void OnEntryChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is nameof(PropertyEntry.IsVisible) or nameof(PropertyEntry.IsExpanded) or nameof(PropertyEntry.DisplayName)
            or nameof(PropertyEntry.Description) or nameof(PropertyEntry.HelpContent) or nameof(PropertyEntry.EditorKey)
            or nameof(PropertyEntry.HasMixedValue))
        {
            this.Rebuild();
        }
    }

    private void Rebuild()
    {
        if (this._list is null || this._rebuilding || this._changingSheet)
        {
            return;
        }

        this._rebuilding = true;
        try
        {
            var filter = this.FilterText.Trim();
            var query = new PropertyFilter(filter);
            this._firstMatch = null;
            this.UpdateDivider();
            if (this._search is not null)
            {
                this._search.Visibility = this.IsSearchVisible ? Visibility.Visible : Visibility.Collapsed;
                if (this._search.Text != this.FilterText)
                {
                    this._search.Text = this.FilterText;
                }
            }

            var groups = this.ActiveSheet?.Groups.Distinct().ToArray() ?? [];
            var all = this.ActiveSheet?.Entries.ToHashSet() ?? [];
            foreach (var removed in this._rows.Keys.Except(all).ToArray())
            {
                this._rows[removed].DetachEditor();
                this._rows.Remove(removed);
            }

            foreach (var removed in this._headers.Keys.Except(groups).ToArray())
            {
                this._headers.Remove(removed);
            }

            if (this.SelectedProperty is not null && !all.Contains(this.SelectedProperty))
            {
                this.SelectedProperty = null;
            }

            var expected = new List<FrameworkElement>();
            var seen = new HashSet<PropertyEntry>();
            var filterMatches = new Dictionary<PropertyEntry, bool>();
            var followingSiblings = new List<bool>();
            var matching = new List<PropertyEntry>();
            foreach (var group in groups)
            {
                var entries = group.Entries.Where(entry => MatchesBranch(entry, group) && seen.Add(entry)).ToArray();
                matching.AddRange(entries);
                if (!this.IsGrouped || entries.Length == 0)
                {
                    continue;
                }

                if (!this._headers.TryGetValue(group, out var header))
                {
                    this._headers.Add(group, header = new PropertyGridGroupHeader(group));
                }

                header.Refresh(filter.Length > 0);
                expected.Add(header);
                if (group.IsExpanded || filter.Length > 0)
                {
                    foreach (var entry in entries)
                    {
                        AddEntry(entry);
                    }
                }
            }

            if (!this.IsGrouped)
            {
                foreach (var entry in matching.OrderBy(entry => entry.DisplayName, StringComparer.CurrentCultureIgnoreCase))
                {
                    AddEntry(entry);
                }
            }

            foreach (var obsolete in this._list.Items.Cast<FrameworkElement>().Except(expected).ToArray())
            {
                this._list.Items.Remove(obsolete);
            }

            for (var index = 0; index < expected.Count; index++)
            {
                if (index < this._list.Items.Count && ReferenceEquals(this._list.Items[index], expected[index]))
                {
                    continue;
                }

                this._list.Items.Remove(expected[index]);
                this._list.Items.Insert(index, expected[index]);
            }

            if (this._empty is not null)
            {
                this._empty.Text = filter.Length > 0
                    ? WinUIResourceStrings.Get("NoMatches")
                    :
                    this.SelectedObjects is null && this.SelectedObject is not null && this.ActiveSheet is null
                        ?
                        WinUIResourceStrings.Get("NoDescriptor")
                        : WinUIResourceStrings.Get("NoProperties");
                this._empty.Visibility = matching.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            }

            this.UpdateDescription();

            bool MatchesBranch(PropertyEntry entry, PropertyGroup group)
            {
                if (!entry.IsVisible)
                {
                    return false;
                }

                if (filter.Length == 0)
                {
                    return true;
                }

                var directMatch = query.Matches(entry, GroupCaption(group));
                var matches = directMatch;
                foreach (var child in entry.Children)
                {
                    matches |= MatchesBranch(child, group);
                }

                if (matches)
                {
                    filterMatches[entry] = directMatch;
                }

                return matches;
            }

            void AddEntry(PropertyEntry entry, bool includeAll = false)
            {
                var revealMatch = filterMatches.TryGetValue(entry, out var directMatch) && !directMatch;
                var row = this.GetRow(entry, revealMatch);
                expected.Add(row);
                if (filter.Length == 0 || directMatch)
                {
                    this._firstMatch ??= row;
                }

                var showChildren = includeAll || filter.Length == 0 || directMatch;
                var children = entry.IsExpanded || revealMatch
                    ? entry.Children.Where(child => child.IsVisible && (showChildren || filterMatches.ContainsKey(child))).ToArray()
                    : [];
                row.SetBranchGuides(followingSiblings, children.Length != 0);
                for (var i = 0; i < children.Length; i++)
                {
                    followingSiblings.Add(i + 1 < children.Length);
                    AddEntry(children[i], showChildren);
                    followingSiblings.RemoveAt(followingSiblings.Count - 1);
                }
            }
        }
        finally
        {
            this._rebuilding = false;
        }
    }

    private void UpdateDescription()
    {
        var shown = this.IsDescriptionPaneVisible
                    && this.SelectedProperty is { } entry
                    && this._rows.TryGetValue(entry, out var row)
                    && this._list?.Items.Contains(row) == true;
        if (this._description is not null)
        {
            this._description.Text = shown ? this.SelectedProperty!.Description : string.Empty;
            this._description.Visibility = string.IsNullOrEmpty(this._description.Text) ? Visibility.Collapsed : Visibility.Visible;
        }

        this.UpdateHelpButton(shown ? this.SelectedProperty : null);
    }

    private PropertyGridRow GetRow(PropertyEntry entry, bool filterActive)
    {
        if (!this._rows.TryGetValue(entry, out var row))
        {
            row = new PropertyGridRow(entry);
            row.GotFocus += (_, _) => this.SelectedProperty = entry;
            row.Tapped += (_, _) => this.SelectedProperty = entry;
            row.SetSelected(ReferenceEquals(entry, this.SelectedProperty));
            this._rows.Add(entry, row);
        }

        var template = this.EditorTemplateSelector?.SelectTemplate(entry, row)
                       ?? this.Editors.FirstOrDefault(editor => entry.EditorKey is not null && editor.Key == entry.EditorKey)
                           ?.EditorTemplate;
        row.Configure(
            entry.HasMixedValue && template is not null && !GetSupportsMixedValues(template) ? null : template, this.IsReadOnly,
            this.LabelWidth, filterActive, this.IsCompact, this.TextCommitMode, this.FilterText.Length != 0);
        return row;
    }

    private void SetRowSelected(object? value, bool selected)
    {
        if (value is PropertyEntry entry && this._rows.TryGetValue(entry, out var row))
        {
            row.SetSelected(selected);
        }
    }
}
