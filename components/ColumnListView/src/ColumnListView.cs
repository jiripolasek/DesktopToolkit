// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.Foundation;
using Windows.Foundation.Collections;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>
///     A virtualized, multi-select list with declared columns that users can resize, auto-fit, reorder, hide and sort.
///     The control never sorts or persists anything itself: it raises <see cref="SortRequested" /> and
///     <see cref="LayoutChanged" /> and the host owns the data order and where <see cref="Layout" /> is saved.
/// </summary>
[TemplatePart(Name = ListPresenterPart, Type = typeof(ContentPresenter))]
[TemplatePart(Name = HeaderPresenterPart, Type = typeof(ContentPresenter))]
[TemplatePart(Name = HeaderScrollPart, Type = typeof(ScrollViewer))]
[TemplatePart(Name = SelectionLayerPart, Type = typeof(Canvas))]
[TemplatePart(Name = SelectionRectanglePart, Type = typeof(FrameworkElement))]
public sealed partial class ColumnListView : Control
{
    /// <summary>Raised when a sortable header is clicked; the host re-sorts and sets <see cref="SortColumnId" />.</summary>
    public event EventHandler<string>? SortRequested;

    /// <summary>Raised after widths, order or visibility change. Divider drags publish when they end.</summary>
    public event EventHandler<ColumnLayout>? LayoutChanged;

    /// <summary>
    ///     Raised at low priority after subscription to a loaded control and when <see cref="VisibleItems" /> may
    ///     have changed. Use it to load details for on-screen items lazily.
    /// </summary>
    public event EventHandler? VisibleItemsChanged
    {
        add
        {
            this._visibleItemsChanged += value;
            if (this.IsLoaded)
            {
                this.QueueVisibleChanged();
            }
        }

        remove => this._visibleItemsChanged -= value;
    }

    private const double DefaultLeadingWidth = 24;
    private const double DefaultColumnSpacing = 8;
    private const double FitPadding = 12;
    private const int FocusRetryLimit = 4;

    // Selection changes larger than this are applied in bulk (ranges, ReplaceAll) instead of item by item.
    private const int BatchThreshold = 32;

    /// <summary>Identifies the <see cref="Layout" /> dependency property.</summary>
    public static readonly DependencyProperty LayoutProperty = DependencyProperty.Register(
        nameof(Layout), typeof(object), typeof(ColumnListView),
        new PropertyMetadata(null, (owner, _) => ((ColumnListView)owner).LayoutPropertyChanged()));

    /// <summary>Identifies the <see cref="ItemsSource" /> dependency property.</summary>
    public static readonly DependencyProperty ItemsSourceProperty = DependencyProperty.Register(
        nameof(ItemsSource), typeof(object), typeof(ColumnListView),
        new PropertyMetadata(null, (owner, args) => ((ColumnListView)owner).SetItemsSource(args.NewValue)));

    /// <summary>Identifies the <see cref="SelectionMode" /> dependency property.</summary>
    [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewSelectionMode))]
    public static readonly DependencyProperty SelectionModeProperty = DependencyProperty.Register(
        nameof(SelectionMode), typeof(ListViewSelectionMode), typeof(ColumnListView),
        new PropertyMetadata(
            ListViewSelectionMode.Extended,
            (owner, args) => ((ColumnListView)owner).SetSelectionMode((ListViewSelectionMode)args.NewValue)));

    /// <summary>Identifies the <see cref="SelectedItems" /> dependency property.</summary>
    public static readonly DependencyProperty SelectedItemsProperty = DependencyProperty.Register(
        nameof(SelectedItems), typeof(object), typeof(ColumnListView),
        new PropertyMetadata(null, (owner, _) => ((ColumnListView)owner).SelectedItemsChanged()));

    /// <summary>Identifies the <see cref="SelectionCheckBoxes" /> dependency property.</summary>
    public static readonly DependencyProperty SelectionCheckBoxesProperty = DependencyProperty.Register(
        nameof(SelectionCheckBoxes), typeof(SelectionCheckBoxMode), typeof(ColumnListView),
        new PropertyMetadata(SelectionCheckBoxMode.Default, (owner, _) => ((ColumnListView)owner).UpdatePresentation()));

    /// <summary>Identifies the <see cref="SortColumnId" /> dependency property.</summary>
    public static readonly DependencyProperty SortColumnIdProperty = DependencyProperty.Register(
        nameof(SortColumnId), typeof(string), typeof(ColumnListView),
        new PropertyMetadata(null, (owner, _) => ((ColumnListView)owner).UpdateSort()));

    /// <summary>Identifies the <see cref="SortDescending" /> dependency property.</summary>
    public static readonly DependencyProperty SortDescendingProperty = DependencyProperty.Register(
        nameof(SortDescending), typeof(bool), typeof(ColumnListView),
        new PropertyMetadata(false, (owner, _) => ((ColumnListView)owner).UpdateSort()));

    /// <summary>Identifies the <see cref="ShowColumns" /> dependency property.</summary>
    public static readonly DependencyProperty ShowColumnsProperty = DependencyProperty.Register(
        nameof(ShowColumns), typeof(bool), typeof(ColumnListView),
        new PropertyMetadata(true, (owner, _) => ((ColumnListView)owner).UpdatePresentation()));

    /// <summary>Identifies the <see cref="CompactItemTemplate" /> dependency property.</summary>
    public static readonly DependencyProperty CompactItemTemplateProperty = DependencyProperty.Register(
        nameof(CompactItemTemplate), typeof(DataTemplate), typeof(ColumnListView),
        new PropertyMetadata(null, (owner, _) => ((ColumnListView)owner).UpdatePresentation()));

    /// <summary>Identifies the <see cref="ColumnSpacing" /> dependency property.</summary>
    public static readonly DependencyProperty ColumnSpacingProperty = DependencyProperty.Register(
        nameof(ColumnSpacing), typeof(double), typeof(ColumnListView),
        new PropertyMetadata(DefaultColumnSpacing, (owner, _) => ((ColumnListView)owner).Arrange()));

    private readonly HashSet<ListColumn> _declared = [];

    private readonly HashSet<ColumnRow> _rows = [];
    private ColumnArrangement _arrangement = ColumnArrangement.Empty;
    private bool _chromeQueued;
    private int _columnsVersion;
    private ColumnLayout _layout = new([]);
    private ColumnLayout? _layoutBeforeResize;
    private ListColumn? _leading;
    private ScrollViewer? _itemsScroll;
    private Func<object?, string?>? _itemAutomationName;
    private INotifyCollectionChanged? _observedSelection;
    private bool _publishing;

    // Horizontal space the list takes around each row (item margins, padding, scroll bar), refined from a real row.
    private double _rowInset;
    private ColumnSpec[] _specs = [];
    private bool _syncingSelection;
    private EventHandler? _visibleItemsChanged;
    private bool _visibleQueued;

    private XamlRoot? _focusedListRoot;

    /// <summary>Gets the column declarations in their default order.</summary>
    public ObservableCollection<ListColumn> Columns { get; }

    /// <summary>Optional fixed column before all others (for example an icon). It is not resizable or hideable.</summary>
    public ListColumn? LeadingColumn
    {
        get => this._leading;
        set
        {
            if (ReferenceEquals(this._leading, value))
            {
                return;
            }

            if (value is not null && this.Columns.Contains(value))
            {
                throw new ArgumentException("The leading column must have its own declaration.", nameof(value));
            }

            this._leading = value;
            this.RebuildColumns();
        }
    }

    /// <summary>The saved layout (a <see cref="ColumnLayout" />). Null or stale values are normalized to the columns.</summary>
    public object? Layout
    {
        get => this.GetValue(LayoutProperty);
        set => this.SetValue(LayoutProperty, value);
    }

    /// <summary>Gets or sets the collection of row items.</summary>
    public object? ItemsSource
    {
        get => this.GetValue(ItemsSourceProperty);
        set => this.SetValue(ItemsSourceProperty, value);
    }

    /// <summary>Keeps keyboard focus in the list when its items source is replaced.</summary>
    public bool KeepFocusOnItemsSourceChange { get; set; }

    /// <summary>Selects the first row during the next focus restoration if the list has no selection.</summary>
    public bool SelectFirstOnNextItemsSourceChange { get; set; }

    /// <summary>Gets or sets the selection mode of the inner list.</summary>
    public ListViewSelectionMode SelectionMode
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewSelectionMode))]
        get => (ListViewSelectionMode)this.GetValue(SelectionModeProperty);
        set => this.SetValue(SelectionModeProperty, value);
    }

    /// <summary>Gets or sets where row selection check boxes appear.</summary>
    public SelectionCheckBoxMode SelectionCheckBoxes
    {
        get => (SelectionCheckBoxMode)this.GetValue(SelectionCheckBoxesProperty);
        set => this.SetValue(SelectionCheckBoxesProperty, value);
    }

    /// <summary>
    ///     A host-owned <see cref="IList" /> kept in sync with the selection in both directions. When it implements
    ///     <see cref="INotifyCollectionChanged" />, host changes select the matching rows.
    ///     A native selection change removes pending items that are absent from the source. Reference-type rows
    ///     are matched by instance, with value equality for strings and boxed values.
    /// </summary>
    public object? SelectedItems
    {
        get => this.GetValue(SelectedItemsProperty);
        set => this.SetValue(SelectedItemsProperty, value);
    }

    /// <summary>Gets or sets the ID of the column displaying the sort indicator.</summary>
    public string? SortColumnId
    {
        get => (string?)this.GetValue(SortColumnIdProperty);
        set => this.SetValue(SortColumnIdProperty, value);
    }

    /// <summary>Gets or sets whether the sort indicator shows descending order.</summary>
    public bool SortDescending
    {
        get => (bool)this.GetValue(SortDescendingProperty);
        set => this.SetValue(SortDescendingProperty, value);
    }

    /// <summary>Gets or sets whether to show the column layout when a compact template is available.</summary>
    public bool ShowColumns
    {
        get => (bool)this.GetValue(ShowColumnsProperty);
        set => this.SetValue(ShowColumnsProperty, value);
    }

    /// <summary>Gets or sets the row template used in compact mode.</summary>
    public DataTemplate? CompactItemTemplate
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
        get => (DataTemplate?)this.GetValue(CompactItemTemplateProperty);
        set => this.SetValue(CompactItemTemplateProperty, value);
    }

    /// <summary>Gets or sets the space between columns in device-independent pixels.</summary>
    public double ColumnSpacing
    {
        get => (double)this.GetValue(ColumnSpacingProperty);
        set => this.SetValue(ColumnSpacingProperty, value);
    }

    /// <summary>The inner list, for row context menus, density, scrolling helpers and item events.</summary>
    public ListView ListView => this.Items;

    /// <summary>Gets the row that displays the column headers.</summary>
    public ColumnHeaderRow HeaderRow => this.Header;

    /// <summary>
    ///     Modifiers that, with Left/Right on a focused column header, move that column. Defaults to Ctrl+Shift;
    ///     <see cref="Windows.System.VirtualKeyModifiers.None" /> disables the shortcut. Avoid Alt: hosts commonly
    ///     use Alt+Left/Right for back and forward navigation.
    /// </summary>
    public Windows.System.VirtualKeyModifiers KeyboardReorderModifiers { get; set; }
        = Windows.System.VirtualKeyModifiers.Control | Windows.System.VirtualKeyModifiers.Shift;

    /// <summary>
    ///     Supplies an accessible name for each row in either presentation. Explicit automation names provided by
    ///     the host take precedence.
    /// </summary>
    public Func<object?, string?>? ItemAutomationName
    {
        get => this._itemAutomationName;
        set
        {
            this._itemAutomationName = value;
            foreach (var row in this._rows)
            {
                row.UpdateAutomationName();
            }

            this.CompactAutomationNameChanged?.Invoke();
        }
    }

    /// <summary>The normalized layout currently shown, even when <see cref="Layout" /> is unset.</summary>
    public ColumnLayout EffectiveLayout => this._layout;

    /// <summary>Gets the layout rules for the declared columns.</summary>
    public IReadOnlyList<ColumnSpec> Specs => Array.AsReadOnly(this._specs);

    /// <summary>
    ///     Items whose rows intersect the viewport, top to bottom. Excludes the realization buffer and recycled
    ///     containers the list keeps parked outside the viewport.
    /// </summary>
    public IReadOnlyList<object> VisibleItems
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewItem))]
        get
        {
            var visible = new List<(double Top, object Item)>();
            if (this.ShowColumns || this.CompactItemTemplate is null)
            {
                foreach (var row in this._rows)
                {
                    AddVisible(row, row.DataContext);
                }
            }
            else if (this.Items.ItemsPanelRoot is { } panel)
            {
                foreach (var child in panel.Children)
                {
                    if (child is ListViewItem container && this.Items.IndexFromContainer(container) >= 0)
                    {
                        AddVisible(container, this.Items.ItemFromContainer(container));
                    }
                }
            }

            return visible.OrderBy(entry => entry.Top).Select(entry => entry.Item).ToArray();

            void AddVisible(FrameworkElement element, object? item)
            {
                if (item is not null && this.ViewportTop(element) is { } top)
                {
                    visible.Add((top, item));
                }
            }
        }
    }

    private DataTemplate RowTemplate
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
        get => (DataTemplate)this.Resources["ColumnListViewRowTemplate"];
    }

    private int SelectedItemCount => this.Items.SelectedItems?.Count
                                     ?? (int)Math.Min(this.Items.Items.Count, this.Items.SelectedRanges.Sum(range => (long)range.Length));

    /// <summary>Initializes a column list view.</summary>
    public ColumnListView()
    {
        this.Items = new ColumnItemsList(this);
        this.Columns = new ColumnCollection(this);
        this.DefaultStyleKey = typeof(ColumnListView);
        this.Resources.MergedDictionaries.Add(
            new ResourceDictionary
            {
                Source = new Uri("ms-appx:///JPSoftworks.DesktopToolkit.Controls.ColumnListView/Themes/ColumnListViewResources.xaml"),
            });
        this.Header.Style = this.GetDefaultStyle("ColumnListViewHeaderRowStyle");
        this._rowInset = this.Header.Padding.Left + this.Header.Padding.Right;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(this.SelectAllBox, "SelectAllItems");
        this.SelectAllBox.Checked += this.SelectAllToggled;
        this.SelectAllBox.Unchecked += this.SelectAllToggled;
        this.SelectAllBox.Loaded += this.SelectionCheckBoxLoaded;
        this.Items.ItemContainerTransitions = new TransitionCollection();
        this.Columns.CollectionChanged += (_, _) => this.RebuildColumns();
        this.Items.SizeChanged += (_, _) =>
        {
            this.Arrange();
            this.QueueVisibleChanged();
        };
        this.Items.SelectionChanged += this.ItemsSelectionChanged;
        this.Items.GettingFocus += this.ItemsGettingFocus;
        // An empty list has no remembered row to restore when tabbing into it.
        this.Items.Items.VectorChanged += (_, change) =>
        {
            var index = (int)change.Index;
            this.UpdateLocalSelection(change.CollectionChange, index);
            if (change.CollectionChange != CollectionChange.ItemInserted || index != this.Items.Items.Count - 1)
            {
                this.EndSelectionDrag();
                this._selectionAnchor = change.CollectionChange switch
                {
                    CollectionChange.ItemInserted when index <= this._selectionAnchor => this._selectionAnchor + 1,
                    CollectionChange.ItemRemoved when index < this._selectionAnchor => this._selectionAnchor - 1,
                    CollectionChange.Reset => -1,
                    CollectionChange.ItemRemoved or CollectionChange.ItemChanged when index == this._selectionAnchor => -1,
                    _ => this._selectionAnchor
                };
            }

            this.InvalidateSelectionBounds();
            this.UpdateSelectAll();
            this.QueueVisibleChanged();
            this.Items.TabFocusNavigation = this.Items.Items.Count == 0 ? KeyboardNavigationMode.Local : KeyboardNavigationMode.Once;
        };
        this.Items.ItemTemplate = this.RowTemplate;
        this.Items.RegisterPropertyChangedCallback(ListView.ItemContainerStyleProperty, this.InvalidateChrome);
        this.Items.RegisterPropertyChangedCallback(PaddingProperty, this.InvalidateChrome);
        this.Loaded += (_, _) =>
        {
            this.ObserveColumnLabels(true);
            this.RefreshColumnLabels();
            this.ObserveSelection();
            this.PushSelection();
            this.QueueChromeMeasure();
            this.QueueVisibleChanged();
        };
        ElementLifetime.OnDetached(
            this, () =>
            {
                this.CompleteColumnResize();
                this.StopSlowClick();
                this.Items.LayoutUpdated -= this.ChromeLayoutUpdated;
                this.StopPendingEdit();
                this.ObserveColumnLabels(false);
                this.DetachSelectionObserver();
            });
        this.InitializeEditing();
        this.InitializeDragSelection();
        this.Items.RegisterPropertyChangedCallback(ListView.SelectionModeProperty, (_, _) => this.UpdatePresentation());
        this.RebuildColumns();
        this.UpdateStyles();
        this.UpdateLocalizedStrings();
        WinUIResourceStrings.ObserveChanges(this, this.UpdateLocalizedStrings);
    }

    /// <summary>Finds a declared column by ID.</summary>
    public ListColumn? FindColumn(string id)
    {
        return this.Columns.FirstOrDefault(column => column.Id == id);
    }

    /// <summary>The width the column is drawn at now, including widths computed for fill columns.</summary>
    public double CurrentWidth(string id)
    {
        var slot = this.FindColumn(id) is { } column ? this._arrangement.SlotOf(column) : -1;
        return slot >= 0 ? this._arrangement.Widths[slot] : this._layout.Find(id)?.Width ?? 0;
    }

    /// <summary>Returns whether the column is visible in the effective layout.</summary>
    public bool IsColumnVisible(string id)
    {
        return this._layout.Find(id)?.Visible ?? false;
    }

    /// <summary>Returns whether the column can be shown or hidden.</summary>
    public bool CanToggleColumn(string id)
    {
        return this._layout.CanToggle(id, this._specs);
    }

    /// <summary>Returns whether a column can move to its earlier (-1) or later (1) neighbor.</summary>
    public bool CanMoveColumn(string id, int direction)
    {
        return this.IsColumnVisible(id) && this._layout.Neighbour(id, direction, this._specs) is not null;
    }

    /// <summary>Sets the user width of a resizable column.</summary>
    public void ResizeColumn(string id, double width)
    {
        if (this._specs.FirstOrDefault(spec => spec.Id == id) is { } spec)
        {
            this.Commit(this._layout.Resize(spec, width));
        }
    }

    internal void PreviewColumnResize(string id, double width)
    {
        if (this._specs.FirstOrDefault(spec => spec.Id == id) is not { } spec)
        {
            return;
        }

        var next = this._layout.Resize(spec, width);
        if (ReferenceEquals(next, this._layout))
        {
            return;
        }

        this._layoutBeforeResize ??= this._layout;
        this._layout = next;
        this.Arrange();
    }

    internal void CompleteColumnResize()
    {
        if (this._layoutBeforeResize is not { } before)
        {
            return;
        }

        var next = this._layout;
        this._layoutBeforeResize = null;
        if (before != next)
        {
            this.PublishLayout(next);
        }
    }

    /// <summary>Moves a column to the slot occupied by another column.</summary>
    public void MoveColumn(string id, string targetId)
    {
        this.Commit(this._layout.Move(id, targetId, this._specs));
    }

    /// <summary>Drops a column into the gap before <paramref name="beforeId" />; null means after the last column.</summary>
    public void MoveColumnBefore(string id, string? beforeId)
    {
        this.Commit(this._layout.MoveBefore(id, beforeId, this._specs));
    }

    /// <summary>Returns whether the column can move into the specified gap.</summary>
    public bool CanMoveColumnBefore(string id, string? beforeId)
    {
        return !ReferenceEquals(this._layout.MoveBefore(id, beforeId, this._specs), this._layout);
    }

    /// <summary>Moves a column to its earlier (-1) or later (1) neighbor in column order.</summary>
    public void MoveColumnBy(string id, int direction)
    {
        this.Commit(this._layout.MoveBy(id, direction, this._specs));
    }

    /// <summary>Toggles column visibility when permitted.</summary>
    public void ToggleColumn(string id)
    {
        this.Commit(this._layout.Toggle(id, this._specs));
    }

    /// <summary>Restores the default column order, visibility, and widths.</summary>
    public void ResetLayout()
    {
        this.Commit(ColumnLayout.Default(this._specs));
    }

    /// <summary>Sizes a column to its header and the widest realized cell; off-screen rows are not measured.</summary>
    public void AutoFitColumn(string id)
    {
        if (this.FindColumn(id) is { } column && this.FitWidth(column) is { } width)
        {
            this.ResizeColumn(id, width);
        }
    }

    /// <summary>Fits resizable columns to their headers and realized cells.</summary>
    public void AutoFitAllColumns()
    {
        var layout = this._layout;
        foreach (var column in this._arrangement.Slots.OfType<ListColumn>().Where(column => !ReferenceEquals(column, this._leading)))
        {
            if (this.FitWidth(column) is { } width)
            {
                layout = layout.Resize(column.ToSpec(), width);
            }
        }

        this.Commit(layout);
    }

    internal void RequestSort(string id)
    {
        this.SortRequested?.Invoke(this, id);
    }

    private void RegisterRow(ColumnRow row, ListViewItem container)
    {
        if (!this._rows.Add(row))
        {
            return;
        }

        row.Attach(this, container);
        row.DataContextChanged += this.RowDataContextChanged;
        row.Apply(this._arrangement);
        row.RefreshText();
        row.SizeChanged += this.MeasureChrome;
        this.QueueChromeMeasure();

        this.QueueVisibleChanged();
    }

    private void UnregisterRow(ColumnRow row)
    {
        if (this._rows.Remove(row))
        {
            row.DataContextChanged -= this.RowDataContextChanged;
            row.SizeChanged -= this.MeasureChrome;
            row.Detach();
            this.AbandonEditIf(edit => ReferenceEquals(edit.Row, row), deferNotification: true);
            this.QueueVisibleChanged();
        }
    }

    private double? FitWidth(ListColumn column)
    {
        if (!column.CanResize || this._arrangement.SlotOf(column) < 0)
        {
            return null;
        }

        var unbounded = new Size(double.PositiveInfinity, double.PositiveInfinity);
        var width = 0d;
        if (this.Header.LabelFor(column) is { } label)
        {
            label.Measure(unbounded);
            width = label.DesiredSize.Width;
            label.InvalidateMeasure();
        }

        foreach (var row in this._rows)
        {
            if (row.CellFor(column) is { Visibility: Visibility.Visible } cell)
            {
                cell.Measure(unbounded);
                width = Math.Max(width, cell.DesiredSize.Width + cell.Margin.Left + cell.Margin.Right);
                cell.InvalidateMeasure();
            }
        }

        return Math.Ceiling(width + FitPadding);
    }

    private void Commit(ColumnLayout next)
    {
        if (next == this._layout)
        {
            return;
        }

        this._layoutBeforeResize = null;
        this._layout = next;
        this.PublishLayout(next);
    }

    private void PublishLayout(ColumnLayout next)
    {
        this._publishing = true;
        try
        {
            this.Layout = next;
        }
        finally
        {
            this._publishing = false;
        }

        this.Arrange();
        this.LayoutChanged?.Invoke(this, next);
    }

    private void LayoutPropertyChanged()
    {
        if (this._publishing)
        {
            return;
        }

        this._layoutBeforeResize = null;
        this._layout = (this.Layout as ColumnLayout ?? ColumnLayout.Default(this._specs)).Normalize(this._specs);
        this.Arrange();
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    private void RebuildColumns()
    {
        this.CompleteColumnResize();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var column in this.Columns)
        {
            if (string.IsNullOrWhiteSpace(column.Id) || !ids.Add(column.Id) || ReferenceEquals(column, this._leading))
            {
                throw new InvalidOperationException($"Column ids must be unique and non-empty: '{column.Id}'.");
            }
        }

        this._columnsVersion++;
        this.ObserveColumnLabels(false);
        this._declared.Clear();
        this._declared.UnionWith(this.Columns);
        if (this._leading is not null)
        {
            this._declared.Add(this._leading);
        }

        this._specs = this.Columns.Select(column => column.ToSpec()).ToArray();
        this.Header.Rebuild(
            this, this.Columns, this.EffectiveColumnHeaderStyle, (Style)this.Resources["ColumnListViewColumnHeaderSortIconStyle"]);
        this.ObserveColumnLabels(this.IsLoaded);
        this._layout = (this.Layout as ColumnLayout ?? ColumnLayout.Default(this._specs)).Normalize(this._specs);
        this.Arrange();
    }

    private void Arrange()
    {
        if (this.Header is null)
        {
            return;
        }

        var viewport = this.Items.ActualWidth;
        if (!this.ShowColumns && this.CompactItemTemplate is not null)
        {
            this.SetContentWidth(viewport > 0 ? viewport : double.NaN);
            return;
        }

        var spacing = double.IsFinite(this.ColumnSpacing) ? Math.Max(0, this.ColumnSpacing) : DefaultColumnSpacing;
        var byId = this.Columns.ToDictionary(column => column.Id, StringComparer.Ordinal);
        var slots = new List<ListColumn?>();
        var widths = new List<double>();
        if (this.EffectiveCheckBoxes == SelectionCheckBoxMode.Inline)
        {
            slots.Add(null);
            widths.Add(DefaultLeadingWidth);
        }

        if (this._leading is not null)
        {
            slots.Add(this._leading);
            var width = this._leading.DefaultWidth;
            var leadingWidth = double.IsFinite(width) && width > 0 ? width : DefaultLeadingWidth;
            widths.Add(this.EffectiveCheckBoxes == SelectionCheckBoxMode.Overlay ? Math.Max(20, leadingWidth) : leadingWidth);
        }

        var visible = this._layout.Visible.Where(column => byId.ContainsKey(column.Id)).ToArray();
        var slotCount = slots.Count + visible.Length;
        var fixedWidth = widths.Sum() + spacing * Math.Max(0, slotCount - 1);
        var computed = ColumnSizing.Compute(this._layout, this._specs, viewport - this._rowInset - fixedWidth);
        for (var index = 0; index < visible.Length; index++)
        {
            slots.Add(byId[visible[index].Id]);
            widths.Add(computed[index]);
        }

        this._arrangement = new ColumnArrangement(this._columnsVersion, this._declared.ToArray(), slots, widths, spacing);
        this.AbandonEditIf(edit => this._arrangement.SlotOf(edit.Column) < 0);
        this.Header.Apply(this._arrangement, this.SortColumnId, this.SortDescending);
        foreach (var row in this._rows)
        {
            row.Apply(this._arrangement);
        }

        this.SetContentWidth(Math.Max(viewport, widths.Sum() + spacing * Math.Max(0, slotCount - 1) + this._rowInset));
    }

    private void SetContentWidth(double width)
    {
        this.Header.Width = width;
        if (this.Items.ItemsPanelRoot is { } panel)
        {
            // The virtualizing panel supplies the scroll extent. Keep normal row measurement when the columns fit.
            var overflows = width > this.Items.ActualWidth;
            ScrollViewer.SetHorizontalScrollMode(this.Items, overflows ? ScrollMode.Enabled : ScrollMode.Disabled);
            ScrollViewer.SetHorizontalScrollBarVisibility(this.Items, overflows ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled);
            panel.Width = overflows ? Math.Max(0, width - this.Items.Padding.Left - this.Items.Padding.Right) : double.NaN;
        }
    }

    // The row's top relative to the list when it intersects the viewport, otherwise null.
    private double? ViewportTop(FrameworkElement row)
    {
        if (row.ActualHeight <= 0 || row.ActualWidth <= 0 || this.Items.ActualHeight <= 0)
        {
            return null;
        }

        Point origin;
        try
        {
            origin = row.TransformToVisual(this.Items).TransformPoint(default);
        }
        catch (ArgumentException)
        {
            // The row left the visual tree during layout.
            return null;
        }

        var inside = origin.Y + row.ActualHeight > 0
                     && origin.Y < this.Items.ActualHeight
                     && origin.X + row.ActualWidth > 0
                     && origin.X < this.Items.ActualWidth;
        return inside ? origin.Y : null;
    }

    private void UpdateSort()
    {
        this.Header.Apply(this._arrangement, this.SortColumnId, this.SortDescending);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
    private void UpdatePresentation()
    {
        this.EndSelectionDrag();
        this.UpdateCheckBoxPresentation();
        var columns = this.ShowColumns;
        if (!columns)
        {
            this.StopPendingEdit();
            this.AbandonEditIf(static _ => true);
        }

        this.Header.Visibility = columns ? Visibility.Visible : Visibility.Collapsed;
        var template = columns || this.CompactItemTemplate is null ? this.RowTemplate :
            this.EffectiveCheckBoxes == SelectionCheckBoxMode.Default ? this.CompactItemTemplate :
            (DataTemplate)this.Resources["ColumnListViewCheckedCompactTemplate"];
        if (this.Items.ItemTemplate != template)
        {
            this.Items.ItemTemplate = template;
        }

        this.Arrange();
        this.QueueChromeMeasure();
        this.QueueVisibleChanged();
    }

    private void InvalidateChrome(DependencyObject sender, DependencyProperty property)
    {
        // Padding can move a row without changing its size.
        if (this.IsLoaded && this.ShowColumns)
        {
            this.Items.LayoutUpdated -= this.ChromeLayoutUpdated;
            this.Items.LayoutUpdated += this.ChromeLayoutUpdated;
        }
    }

    private void ChromeLayoutUpdated(object? sender, object args)
    {
        this.Items.LayoutUpdated -= this.ChromeLayoutUpdated;
        this.QueueChromeMeasure();
    }

    private void MeasureChrome(object sender, SizeChangedEventArgs args)
    {
        this.QueueChromeMeasure();
    }

    private void QueueChromeMeasure()
    {
        if (this._chromeQueued || !this.ShowColumns)
        {
            return;
        }

        this._chromeQueued = this.DispatcherQueue.TryEnqueue(this.AlignHeader);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ItemsPresenter))]
    private void AlignHeader()
    {
        this._chromeQueued = false;
        if (!this.ShowColumns || this._itemsScroll?.Content is not ItemsPresenter { ActualWidth: > 0 } presenter)
        {
            return;
        }

        // A realized row can enter the viewport without another size change.
        foreach (var row in this._rows)
        {
            if (!row.IsLoaded || row.ActualWidth <= 0)
            {
                continue;
            }

            double left;
            try
            {
                left = row.TransformToVisual(presenter).TransformPoint(default).X;
            }
            catch (ArgumentException)
            {
                continue;
            }

            // A fill column can keep the row wider than its slot after padding increases.
            var width = Math.Min(row.ActualWidth, LayoutInformation.GetLayoutSlot(row).Width);
            var inset = presenter.ActualWidth - width;
            if (left < 0 || width <= 0 || inset < 0)
            {
                continue;
            }

            this.Header.Padding = new Thickness(left, 0, Math.Max(0, inset - left), 0);
            if (Math.Abs(inset - this._rowInset) > 0.5)
            {
                this._rowInset = inset;
                this.Arrange();
            }

            break;
        }
    }

    private void RowDataContextChanged(FrameworkElement sender, DataContextChangedEventArgs args)
    {
        this.AbandonEditIf(edit => ReferenceEquals(edit.Row, sender) && !IsSameItem(args.NewValue, edit.Item), deferNotification: true);
        this.QueueVisibleChanged();
    }

    private void QueueVisibleChanged()
    {
        if (this._visibleQueued || this._visibleItemsChanged is null)
        {
            return;
        }

        this._visibleQueued = this.DispatcherQueue.TryEnqueue(
            Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
            {
                this._visibleQueued = false;
                this._visibleItemsChanged?.Invoke(this, EventArgs.Empty);
            });
    }

    private void ItemsViewChanged(object? sender, ScrollViewerViewChangedEventArgs args)
    {
        this.SynchronizeHeaderScroll();
        this.InvalidateSelectionBounds();
        this.UpdateSelectionDrag();
        this.QueueVisibleChanged();
        this.DismissOffscreenEditor();
    }

    private void SelectedItemsChanged()
    {
        this.ObserveSelection();
        this.PushSelection();
    }

    private void ObserveSelection()
    {
        this.DetachSelectionObserver();
        if (this.IsLoaded && this.SelectedItems is INotifyCollectionChanged selection)
        {
            this._observedSelection = selection;
            selection.CollectionChanged += this.BoundSelectionChanged;
        }
    }

    private void DetachSelectionObserver()
    {
        if (this._observedSelection is not null)
        {
            this._observedSelection.CollectionChanged -= this.BoundSelectionChanged;
            this._observedSelection = null;
        }
    }

    private void BoundSelectionChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        if (!this._syncingSelection)
        {
            this.PushSelection();
        }
    }

    private void PushSelection()
    {
        if (this.SelectedItems is IList source)
        {
            this.RestoreSelection(source.Cast<object>());
        }
    }

    private int FindItemIndex(object item)
    {
        var items = this.Items.Items;
        var firstMatch = items.IndexOf(item);
        for (var index = firstMatch; index >= 0 && index < items.Count; index++)
        {
            if (ItemIdentityComparer.Instance.Equals(items[index], item))
            {
                return index;
            }
        }

        return -1;
    }

    private IList<object> GetSelectedItems()
    {
        if (this.Items.SelectedItems is { } selected)
        {
            return selected;
        }

        // A selection-owning source exposes selected ranges instead of a native item list.
        var items = this.Items.Items;
        var selection = new List<object>();
        foreach (var range in this.Items.SelectedRanges)
        {
            var end = Math.Min((long)range.FirstIndex + range.Length, items.Count);
            for (var index = Math.Max(0, range.FirstIndex); index < end; index++)
            {
                selection.Add(items[index]);
            }
        }

        return selection;
    }

    /// <summary>Restores the native selection without writing back to the host's selection collection.</summary>
    public void RestoreSelection(IEnumerable<object> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (this.Items.SelectionMode == ListViewSelectionMode.None)
        {
            return;
        }

        var wasSyncing = this._syncingSelection;
        this._syncingSelection = true;
        try
        {
            if (this.Items.SelectionMode == ListViewSelectionMode.Single)
            {
                this.Items.SelectedIndex = source.Where(item => item is not null).Select(this.FindItemIndex)
                    .FirstOrDefault(index => index >= 0, -1);
                return;
            }

            var wanted = source.Where(item => item is not null).ToHashSet(ItemIdentityComparer.Instance);
            var current = this.Items.SelectedItems;
            if (current is null)
            {
                this.SelectRanges(wanted);
                return;
            }

            var removals = current.Count(item => !wanted.Contains(item));
            var additions = wanted.Count - (current.Count - removals);
            if (removals + additions > BatchThreshold && this.SelectRanges(wanted))
            {
                return;
            }

            for (var index = current.Count - 1; index >= 0; index--)
            {
                if (!wanted.Remove(current[index]))
                {
                    current.RemoveAt(index);
                }
            }

            foreach (var item in wanted)
            {
                var index = this.FindItemIndex(item);
                if (index >= 0)
                {
                    this.Items.SelectRange(new ItemIndexRange(index, 1));
                }
            }
        }
        finally
        {
            this._syncingSelection = wasSyncing;
        }
    }

    // Applies a large selection as a few index ranges instead of one SelectionChanged per item.
    private bool SelectRanges(HashSet<object> wanted)
    {
        if (this.Items.SelectionMode is not (ListViewSelectionMode.Extended or ListViewSelectionMode.Multiple))
        {
            return false;
        }

        var items = this.Items.Items;
        var count = items.Count;
        if (wanted.Count == 0)
        {
            if (count > 0 && this.SelectedItemCount > 0)
            {
                this.Items.DeselectRange(new ItemIndexRange(0, (uint)count));
            }

            return true;
        }

        var useIndexLookup = wanted.Count <= BatchThreshold || (this.Items.SelectedItems is null && (long)wanted.Count * 2 < count);
        var matches = useIndexLookup
            ? wanted.Select(this.FindItemIndex).Where(index => index >= 0).Distinct().Order()
            : Enumerable.Range(0, count).Where(index => wanted.Contains(items[index]));
        var runs = new List<ItemIndexRange>();
        var matched = 0;
        var runStart = -1;
        var runEnd = -1;
        foreach (var index in matches)
        {
            if (runStart < 0 || index != runEnd)
            {
                if (runStart >= 0)
                {
                    runs.Add(new ItemIndexRange(runStart, (uint)(runEnd - runStart)));
                }

                runStart = index;
            }

            runEnd = index + 1;
            matched++;
        }

        if (runStart >= 0)
        {
            runs.Add(new ItemIndexRange(runStart, (uint)(runEnd - runStart)));
        }

        if (this.Items.SelectedRanges.Select(range => (range.FirstIndex, range.Length))
            .SequenceEqual(runs.Select(range => (range.FirstIndex, range.Length))))
        {
            return true;
        }

        if (matched == count && count > 0)
        {
            this.Items.SelectAll();
            return true;
        }

        if (this.SelectedItemCount > 0 && count > 0)
        {
            this.Items.DeselectRange(new ItemIndexRange(0, (uint)count));
        }

        foreach (var run in runs)
        {
            this.Items.SelectRange(run);
        }

        return true;
    }

    private void SetItemsSource(object? source)
    {
        this.StopPendingEdit();
        this.CaptureFocusBeforeRowsChange();
        var wasSyncing = this._syncingSelection;
        this._syncingSelection = true;
        try
        {
            this.PrepareSelectionOwner(source);
            this.Items.ItemsSource = source switch
            {
                Array { Rank: 1 } array => new IndexedItemsSource(array),
                IList items when source is not (Array or ICollectionView or ICollectionViewFactory or IItemsRangeInfo or ISelectionInfo
                    or ISupportIncrementalLoading or IObservableVector<object>) => new IndexedItemsSource(items),
                _ => source
            };
            if (this.Items.SelectedItems is not null)
            {
                this._localSelectionOwner = null;
            }
            else if (this._localSelectionOwner is { } owner)
            {
                owner.ItemCount = this.Items.Items.Count;
            }

            this.PushSelection();
            if (this._localSelectionOwner is not null
                && this.SelectedItemCount == 0
                && (this.Items.SelectedIndex >= 0 || this.Items.SelectedItem is not null))
            {
                this.RefreshLocalSelection();
            }
        }
        finally
        {
            this._syncingSelection = wasSyncing;
        }

        this.RestoreFocusAfterRowsChange();
    }

    private void SetSelectionMode(ListViewSelectionMode mode)
    {
        var wasSyncing = this._syncingSelection;
        this._syncingSelection = true;
        try
        {
            this.Items.SelectionMode = mode;
            this.PushSelection();
        }
        finally
        {
            this._syncingSelection = wasSyncing;
        }
    }

    /// <summary>Records whether the list has focus before the host updates the existing items source.</summary>
    [WinRT.DynamicWindowsRuntimeCast(typeof(DependencyObject))]
    public void CaptureFocusBeforeRowsChange()
    {
        var root = this.KeepFocusOnItemsSourceChange ? this.Items.XamlRoot : null;
        var previous = root is not null ? FocusManager.GetFocusedElement(root) as DependencyObject : null;
        this._focusedListRoot = previous == this.Items || this.IsFocusInRow(previous) ? root : null;
    }

    /// <summary>Restores focus after the host updates the existing items source.</summary>
    [WinRT.DynamicWindowsRuntimeCast(typeof(UIElement))]
    public void RestoreFocusAfterRowsChange()
    {
        var root = this._focusedListRoot;
        this._focusedListRoot = null;
        var selectFirst = this.SelectFirstOnNextItemsSourceChange;
        this.SelectFirstOnNextItemsSourceChange = false;
        if (root is null || FocusManager.GetFocusedElement(root) is not UIElement fallback)
        {
            return;
        }

        var focusStayedInList = fallback == this.Items || this.IsFocusInRow(fallback);
        if (focusStayedInList && !selectFirst)
        {
            return;
        }

        // Navigation can restore a selection after replacing the rows, so wait before choosing the focus target.
        var focusMoved = false;

        void LosingFallbackFocus(UIElement sender, LosingFocusEventArgs args)
        {
            focusMoved = true;
        }

        fallback.LosingFocus += LosingFallbackFocus;
        if (!this.DispatcherQueue.TryEnqueue(() =>
            {
                fallback.LosingFocus -= LosingFallbackFocus;
                if (!focusMoved
                    && this.Items.IsLoaded
                    && this.Items.XamlRoot == root
                    && ReferenceEquals(FocusManager.GetFocusedElement(root), fallback))
                {
                    if (selectFirst && this.Items.SelectedIndex < 0 && this.Items.Items.Count > 0)
                    {
                        this.Items.SelectedIndex = 0;
                    }

                    if (!focusStayedInList)
                    {
                        this.Items.Focus(FocusState.Keyboard);
                    }
                    else if (this.Items.SelectedItem is { } item
                             && this.RealizeFocusRow(item) is { } row
                             && ReferenceEquals(FocusManager.GetFocusedElement(root), fallback))
                    {
                        row.Focus(FocusState.Keyboard);
                    }
                }
            }))
        {
            fallback.LosingFocus -= LosingFallbackFocus;
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewItem))]
    private bool IsFocusInRow(DependencyObject? element)
    {
        for (; element is not null && element != this.Items; element = VisualTreeHelper.GetParent(element))
        {
            if (element is ListViewItem item && this.Items.IndexFromContainer(item) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewItem))]
    private ListViewItem? RealizeFocusRow(object item)
    {
        this.Items.ScrollIntoView(item);
        this.Items.UpdateLayout();
        return this.Items.ContainerFromItem(item) as ListViewItem;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewItem))]
    private void ItemsGettingFocus(UIElement sender, GettingFocusEventArgs args)
    {
        if (args.FocusState == FocusState.Keyboard && args.NewFocusedElement is ListViewItem focused && !ModifierDown())
        {
            this._selectionAnchor = this.Items.IndexFromContainer(focused);
        }

        if (args.NewFocusedElement != this.Items || args.FocusState != FocusState.Keyboard || this.Items.Items.Count == 0)
        {
            return;
        }

        // Redirect before focus is drawn, retaining the list itself as the empty-list tab stop.
        var item = this.Items.SelectedItem ?? this.Items.Items[0];
        if (this.Items.ContainerFromItem(item) is ListViewItem container && args.TrySetNewFocusedElement(container))
        {
            return;
        }

        if (args.TryCancel())
        {
            // Virtualized rows may need a layout pass; keep the old focus until the row exists.
            var previous = args.OldFocusedElement;
            var attempts = 0;

            [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewItem))]
            void FocusRow()
            {
                if (this.Items.IsLoaded
                    && this.XamlRoot is { } root
                    && this.Items.Items.Contains(item)
                    && ReferenceEquals(FocusManager.GetFocusedElement(root), previous))
                {
                    if (attempts == 0)
                    {
                        this.Items.ScrollIntoView(item);
                    }

                    this.Items.UpdateLayout();
                    if (this.Items.ContainerFromItem(item) is ListViewItem realized)
                    {
                        realized.Focus(FocusState.Keyboard);
                    }
                    else if (++attempts < FocusRetryLimit)
                    {
                        this.DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, FocusRow);
                    }
                }
            }

            this.DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, FocusRow);
        }
    }

    private void ItemsSelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        var added = args.AddedItems?.Count ?? 0;
        if (this._selectionDrag is null && added == 1 && this.SelectedItemCount == 1 && !ModifierDown())
        {
            this._selectionAnchor = this.Items.SelectedIndex;
        }

        this.UpdateSelectAll();
        if (this._syncingSelection || this.SelectedItems is not IList { IsReadOnly: false, IsFixedSize: false } target)
        {
            return;
        }

        this._syncingSelection = true;
        try
        {
            var selection = this.GetSelectedItems();
            if (added + (args.RemovedItems?.Count ?? 0) > BatchThreshold || Math.Abs(target.Count - selection.Count) > BatchThreshold)
            {
                // One notification for select all, range selection and large deselection.
                if (target is IRangeList range)
                {
                    range.ReplaceAll(selection);
                    return;
                }

                target.Clear();
                foreach (var item in selection)
                {
                    target.Add(item);
                }

                return;
            }

            var comparer = ItemIdentityComparer.Instance;
            var selected = selection.ToHashSet(comparer);
            for (var index = target.Count - 1; index >= 0; index--)
            {
                if (!selected.Contains(target[index]!))
                {
                    target.RemoveAt(index);
                }
            }

            for (var index = 0; index < selection.Count; index++)
            {
                var item = selection[index];
                if (index < target.Count && comparer.Equals(target[index], item))
                {
                    continue;
                }

                for (var oldIndex = index + 1; oldIndex < target.Count; oldIndex++)
                {
                    if (comparer.Equals(target[oldIndex], item))
                    {
                        target.RemoveAt(oldIndex);
                        break;
                    }
                }

                target.Insert(index, item);
            }

            while (target.Count > selection.Count)
            {
                target.RemoveAt(target.Count - 1);
            }
        }
        finally
        {
            this._syncingSelection = false;
        }
    }

    private sealed partial class ColumnCollection(ColumnListView owner) : ObservableCollection<ListColumn>
    {
        protected override void InsertItem(int index, ListColumn item)
        {
            this.Validate(item, -1);
            base.InsertItem(index, item);
        }

        protected override void SetItem(int index, ListColumn item)
        {
            this.Validate(item, index);
            base.SetItem(index, item);
        }

        private void Validate(ListColumn item, int replacedIndex)
        {
            ArgumentNullException.ThrowIfNull(item);
            if (ReferenceEquals(item, owner.LeadingColumn))
            {
                throw new ArgumentException("The leading column must have its own declaration.", nameof(item));
            }

            if (string.IsNullOrWhiteSpace(item.Id)
                || this.Items.Where((_, index) => index != replacedIndex).Any(column => column.Id == item.Id))
            {
                throw new ArgumentException("Column IDs must be unique and non-empty.", nameof(item));
            }
        }
    }
}
