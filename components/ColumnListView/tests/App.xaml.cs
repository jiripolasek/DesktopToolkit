// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text.Json;
using JPSoftworks.DesktopToolkit.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls.ColumnListViewControlTests;

public partial class App : Application
{
    private Window _window = null!;

    public App()
    {
        this.UnhandledException += (_, error) => Console.Error.WriteLine(error.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, error) => Console.Error.WriteLine(error.ExceptionObject);
        this.InitializeComponent();
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var list = (ColumnListView)((DataTemplate)this.Resources["ListContent"]).LoadContent();
        this._window = new Window { Content = list };
        list.Loaded += this.Verify;
        this._window.AppWindow.IsShownInSwitchers = false;
        this._window.AppWindow.Show(false);
    }

    private async void Verify(object sender, RoutedEventArgs args)
    {
        var list = (ColumnListView)sender;
        list.Loaded -= this.Verify;
        var previousLoader = ToolkitLocalization.StringResourceLoader;
        try
        {
            VerifyLayout();
            VerifyColumnDeclarations(list);
            VerifySelection(list);
            VerifyArrayItemsSource(list);
            VerifyDragItems(list);
            await VerifyPresentation(list);
            await VerifyVisibleItemsSubscription(list);
            await VerifyLiveTextAndEdit(list);
            await VerifyEditTarget(list);
            await VerifyColumnRowRecycling(list);
            await VerifyCompactCleanup(list);
            await this.VerifyDeferredRows(list);
            await this.VerifyCompactRetemplating(list);
            await this.VerifyCompactContainerTemplate(list);
            await this.VerifyEditWhileUnloaded(list);
            await this.VerifySelectionAfterMove(list);
            await VerifyEditCancellationDuringSourceChange(list);
            await VerifySelectionOwnedSource(list);
            await this.VerifyRetemplating(list);
            await this.VerifyScrollViewerReplacement(list);
            await this.VerifyInlineEditorLayout(roomy: false);
            await this.VerifyInlineEditorLayout(roomy: true);
            await this.VerifyHeaderAlignment();
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            Environment.ExitCode = 1;
        }
        finally
        {
            ToolkitLocalization.StringResourceLoader = previousLoader;
            this._window.Close();
        }
    }

    private static void VerifyLayout()
    {
        var columns = new List<ColumnState> { new("a", double.NaN, true), new("pinned", 80, true), new("b", 0, true) };
        ColumnSpec[] specs =
        [
            new("a", FillWeight: double.NaN),
            new("pinned", DefaultWidth: 140, MaxWidth: 120, CanResize: false, CanReorder: false),
            new("b", MinWidth: -10)
        ];
        var saved = new ColumnLayout(columns);
        columns.Clear();
        var layout = saved.Normalize(specs);
        Check(
            saved.Columns.Count == 3 && ColumnSizing.Compute(layout, specs, 400).All(double.IsFinite),
            "Layout must snapshot its input and produce finite sizes for invalid width metadata.");
        Check(ReferenceEquals(layout.Move("a", "b", specs), layout), "Programmatic reorder moved a pinned column.");
        Check(layout.Find("pinned")?.Width == 120, "An old user width overrode the clamped default of a fixed column.");
        Check(
            layout != new ColumnLayout(layout.Columns.Reverse().ToArray())
            && layout != layout.Toggle("a", specs)
            && layout != layout.Resize(specs[0], 200), "Layout equality must distinguish order, visibility, and width.");

        var json = JsonSerializer.Serialize(layout, ColumnListJsonContext.Default.ColumnLayout);
        var restored = JsonSerializer.Deserialize(json, ColumnListJsonContext.Default.ColumnLayout);
        Check(
            restored is not null
            && layout.IsEquivalentTo(restored)
            && layout == restored
            && layout.Equals((object)restored)
            && layout.GetHashCode() == restored.GetHashCode(),
            "Column layout did not round-trip as an equivalent record through the package's JSON context.");

        ColumnSpec[] fillSpecs = [new("title", MinWidth: 300), new("body", FillWeight: 2), new("status")];
        var fill = ColumnLayout.Default(fillSpecs);
        Check(
            ColumnSizing.Compute(fill, fillSpecs, 450).SequenceEqual(new double[] { 300, 100, 50 }),
            "The minimum-constrained column did not leave the correct weighted space for the other columns.");
        Check(
            ColumnSizing.Compute(fill, fillSpecs, 350).SequenceEqual(new double[] { 300, 48, 48 }),
            "The columns did not preserve their minimum widths when space was insufficient.");
        Console.WriteLine("PASS LayoutSnapshotSizingAndSerialization");
    }

    private static void VerifySelection(ColumnListView list)
    {
        var selected = new ObservableCollection<object> { "B", "Missing" };
        list.SelectedItems = selected;
        list.ItemsSource = new[] { "A", "B" };
        Check(list.ListView.SelectedItems.SequenceEqual(new object[] { "B" }), "Binding selection first lost the preselection.");

        list.SelectionMode = ListViewSelectionMode.None;
        list.RestoreSelection(selected);
        list.SelectionMode = ListViewSelectionMode.Single;
        Check(Equals(list.ListView.SelectedItem, "B"), "Single selection did not restore the available item.");

        list.ItemsSource = new[] { "B", "C" };
        Check(
            Equals(list.ListView.SelectedItem, "B") && selected.SequenceEqual(new object[] { "B", "Missing" }),
            "Replacing the source discarded the bound selection or its pending entry.");
        list.ListView.SelectedItem = "C";
        Check(selected.SequenceEqual(new object[] { "C" }), "A single selection change left a pending entry in the host list.");

        list.SelectionMode = ListViewSelectionMode.Extended;
        selected[0] = "B";
        Check(list.ListView.SelectedItems.SequenceEqual(new object[] { "B" }), "The loaded control missed an observable selection change.");
        selected.Add("Missing");
        list.ItemsSource = Enumerable.Range(0, 40).ToArray();
        Check(selected.SequenceEqual(new object[] { "B", "Missing" }), "Source replacement discarded pending items.");
        list.ListView.SelectAll();
        Check(
            selected.Count == 40 && selected.SequenceEqual(list.ListView.SelectedItems),
            "Select All and a single change must use the same host selection rule.");
        list.SelectedItems = null;
        Console.WriteLine("PASS BoundSelectionSurvivesSourceAndModeChanges");
    }

    private static void VerifyArrayItemsSource(ColumnListView list)
    {
        var first = new TestRow("First");
        var second = new TestRow("Second");
        list.ItemsSource = new[] { first, second };
        list.RestoreSelection(new[] { second });
        Check(
            ReferenceEquals(list.ListView.Items[0], first) && ReferenceEquals(list.ListView.SelectedItem, second),
            "The items source lost the identity of rows from a typed array.");

        list.ItemsSource = new[] { 10, 20 };
        Check(Equals(list.ListView.Items[1], 20), "An array of values could not be indexed.");
        Console.WriteLine("PASS ArrayItemsSourceKeepsIndexedRows");
    }

    private static void VerifyDragItems(ColumnListView list)
    {
        var rows = new[] { "A", "B", "C" };
        list.ItemsSource = rows;
        list.ListView.SelectRange(new ItemIndexRange(0, 2));
        var group = list.PrepareItemDrag(rows[1]);
        Check(group.SequenceEqual(rows.Take(2)) && list.ListView.SelectedItems.Count == 2, "Dragging a selected item lost the group.");
        Check(
            list.PrepareItemDrag(rows[2]).SequenceEqual(rows.Skip(2))
            && Equals(list.ListView.SelectedItems.Single(), rows[2])
            && group.SequenceEqual(rows.Take(2)), "Dragging an unselected item must select it alone and preserve the earlier snapshot.");
        Check(list.PrepareItemDrag("Removed").Count == 0 && list.ListView.SelectedIndex == 2, "A stale drag changed the selection.");
        list.SelectionMode = ListViewSelectionMode.None;
        Check(
            Equals(list.PrepareItemDrag(rows[0]).Single(), rows[0]) && list.ListView.SelectedIndex == -1,
            "Dragging with selection disabled must return the pressed row without selecting it.");
        list.SelectionMode = ListViewSelectionMode.Extended;
        Console.WriteLine("PASS DragItemsSnapshotAndSelection");
    }

    private static async Task VerifySelectionOwnedSource(ColumnListView list)
    {
        var first = new TestRow("First");
        var selectionOwned = new SelectionOwnedRows { first };
        for (var index = 1; index < 400; index++)
        {
            selectionOwned.Add(new TestRow($"Row {index}"));
        }

        var selection = new ObservableCollection<object>();
        list.SelectedItems = selection;
        list.ItemsSource = selectionOwned;
        list.ListView.SelectRange(new ItemIndexRange(0, 1));
        Check(
            ReferenceEquals(list.ListView.ItemsSource, selectionOwned)
            && selectionOwned.IsSelected(0)
            && selection.Count == 1
            && ReferenceEquals(selection[0], first),
            "The selection-owning source lost its native interface or failed to synchronize the selected range.");
        Check(
            ReferenceEquals(list.ListView.Items[0], first) && selectionOwned.ItemReads > 0,
            "The specialized source fixture did not observe native reads.");
        Check(ReferenceEquals(list.PrepareItemDrag(first).Single(), first), "Dragging lost a selection owned by the source.");
        var reads = selectionOwned.ItemReads;
        selection.Clear();
        Check(!selectionOwned.IsSelected(0), "Clearing the host selection did not clear the source's native range.");
        Check(selectionOwned.ItemReads - reads < 100, "Clearing an empty target selection read the virtualized source.");
        var lookups = selectionOwned.IndexLookups;
        reads = selectionOwned.ItemReads;
        list.RestoreSelection(new[] { selectionOwned[^1] });
        Check(
            selectionOwned.IsSelected(selectionOwned.Count - 1)
            && selectionOwned.IndexLookups > lookups
            && selectionOwned.ItemReads - reads < 100, "A sparse selection did not use indexed lookup.");
        lookups = selectionOwned.IndexLookups;
        list.RestoreSelection(selectionOwned);
        Check(
            selectionOwned.IsSelected(0)
            && selectionOwned.IsSelected(selectionOwned.Count - 1)
            && selectionOwned.IndexLookups - lookups < 100, "A dense selection looked up each selected item separately.");
        Console.WriteLine("PASS SelectionOwnedSourceUsesNativeRanges");

        var native = list.ListView;
        var rows = new ObservableCollection<object> { "A", "B", "C", "D" };
        list.ItemsSource = rows;
        Check(
            ReferenceEquals(list.ListView, native)
            && native.Items.Count == rows.Count
            && selection.Count == 0
            && native.SelectedIndex == -1
            && native.SelectedItem is null, "Switching to ordinary items changed the native list or used the former source's selection.");
        native.SelectRange(new ItemIndexRange(1, 2));
        Check(
            selection.SequenceEqual(new object[] { "B", "C" }) && selectionOwned.IsSelected(selectionOwned.Count - 1),
            "Selecting ordinary items changed the former owner or missed the bound selection.");

        rows.Insert(2, "Inserted");
        await WaitFor(() => native.SelectedRanges.Count == 2);
        Check(selection.SequenceEqual(new object[] { "B", "C" }), "An inserted row was incorrectly selected.");
        rows.RemoveAt(1);
        await WaitFor(() => selection.SequenceEqual(new object[] { "C" }));
        Check(native.SelectedIndex == 2 && Equals(native.SelectedItem, "C"), "The native selection did not follow the remaining row.");
        rows[2] = "Replacement";
        await WaitFor(() => selection.Count == 0 && native.SelectedIndex == -1);

        list.SelectionMode = ListViewSelectionMode.Single;
        selection.Add("D");
        Check(Equals(native.SelectedItem, "D"), "Single selection could not be restored after leaving a selection owner.");
        native.SelectedIndex = 0;
        Check(selection.SequenceEqual(new object[] { "A" }), "Changing the native selected index no longer updated the host.");
        selection.Clear();
        Check(native.SelectedIndex == -1 && native.SelectedRanges.Count == 0, "Clearing single selection left a selected range.");

        list.SelectionMode = ListViewSelectionMode.Extended;
        native.SelectRange(new ItemIndexRange(rows.Count - 1, 5));
        Check(native.SelectedRanges.Single().Length == 1, "The selection extended past the ordinary source.");
        list.ItemsSource = new[] { "New row" };
        Check(
            native.SelectedIndex == -1
            && native.SelectedItem is null
            && native.SelectedRanges.Count == 0
            && selection.SequenceEqual(new object[] { "D" }),
            "Replacing the ordinary source retained a stale native index or removed the pending host selection.");

        list.ItemsSource = selectionOwned;
        list.ItemsSource = null;
        list.ItemsSource = new[] { "Again" };
        native.SelectAll();
        Check(
            ReferenceEquals(list.ListView, native) && selection.SequenceEqual(new object[] { "Again" }),
            "A repeated transition through an empty source did not restore ordinary selection.");
        list.SelectedItems = null;
        Console.WriteLine("PASS SelectionOwnedSourceCanReturnToOrdinaryItems");
    }

    private static void VerifyColumnDeclarations(ColumnListView list)
    {
        var original = list.Columns.Single();
        try
        {
            list.Columns.Add(new ListColumn { Id = original.Id });
            throw new InvalidOperationException("The column collection accepted a duplicate ID.");
        }
        catch (ArgumentException)
        {
            Check(
                ReferenceEquals(list.Columns.Single(), original) && list.EffectiveLayout.Columns.Single().Id == original.Id,
                "Rejecting a duplicate column changed the collection or effective layout.");
        }

        Console.WriteLine("PASS InvalidColumnDoesNotChangeLayout");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ControlTemplate))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    private async Task VerifyRetemplating(ColumnListView list)
    {
        var originalTemplate = list.Template;
        var native = list.ListView;
        var header = list.HeaderRow;
        var source = native.ItemsSource;
        var selectionMode = native.SelectionMode;
        list.ShowColumns = true;
        list.Template = (ControlTemplate)this.Resources["AlternateColumnListTemplate"];
        list.ApplyTemplate();
        await WaitFor(() => Descendants(list).OfType<FrameworkElement>().Any(element => element.Name == "AlternateColumnListRoot")
                            && Descendants(list).Any(element => ReferenceEquals(element, native))
                            && Descendants(list).Any(element => ReferenceEquals(element, header))
                            && list.VisibleItems.Contains("Again"));
        Check(
            ReferenceEquals(list.ListView, native)
            && ReferenceEquals(list.HeaderRow, header)
            && ReferenceEquals(native.ItemsSource, source)
            && native.SelectionMode == selectionMode
            && Equals(native.SelectedItem, "Again"), "Changing templates replaced the list, header, source, or native selection.");

        list.Template = originalTemplate;
        list.ApplyTemplate();
        await WaitFor(() => Descendants(list).Any(element => ReferenceEquals(element, native))
                            && !Descendants(list).OfType<FrameworkElement>().Any(element => element.Name == "AlternateColumnListRoot")
                            && list.VisibleItems.Contains("Again"));
        Check(Equals(native.SelectedItem, "Again"), "Reapplying the default template lost the native selection.");
        Console.WriteLine("PASS RetemplatingKeepsListHeaderAndSelection");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ControlTemplate))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ScrollViewer))]
    private async Task VerifyScrollViewerReplacement(ColumnListView list)
    {
        list.Width = 420;
        list.ResizeColumn("name", 1000);
        var native = list.ListView;
        var originalScroll = Descendants(native).OfType<ScrollViewer>().Single(scroll => scroll.Name == "ScrollViewer");
        var headerScroll = Descendants(list).OfType<ScrollViewer>().Single(scroll => scroll.Name == "PART_HeaderScroll");
        await WaitFor(() => originalScroll.ScrollableWidth > 200 && headerScroll.ScrollableWidth > 200);
        Check(originalScroll.ChangeView(80, null, null, true), "The default native viewer declined the horizontal scroll.");
        await WaitFor(
            () => Math.Abs(headerScroll.HorizontalOffset - 80) < 1,
            () => $"Default scroll offsets were {originalScroll.HorizontalOffset} (list) and {headerScroll.HorizontalOffset} (header).");

        var originalOuterTemplate = list.Template;
        list.Template = (ControlTemplate)this.Resources["AlternateColumnListTemplate"];
        list.ApplyTemplate();
        await WaitFor(() => Descendants(list).OfType<FrameworkElement>().Any(element => element.Name == "AlternateColumnListRoot"));
        list.Template = originalOuterTemplate;
        list.ApplyTemplate();
        headerScroll = Descendants(list).OfType<ScrollViewer>().Single(scroll => scroll.Name == "PART_HeaderScroll");
        await WaitFor(
            () => Math.Abs(headerScroll.HorizontalOffset - 80) < 1 && Math.Abs(originalScroll.HorizontalOffset - 80) < 1,
            () =>
                $"Outer template replacement left offsets at {originalScroll.HorizontalOffset} (list) and {headerScroll.HorizontalOffset} (header).");

        list.Template = (ControlTemplate)this.Resources["CollapsedHeaderColumnListTemplate"];
        list.ApplyTemplate();
        headerScroll = Descendants(list).OfType<ScrollViewer>().Single(scroll => scroll.Name == "PART_HeaderScroll");
        await WaitFor(() => headerScroll.IsLoaded);
        headerScroll.Visibility = Visibility.Visible;
        await WaitFor(
            () => Math.Abs(headerScroll.HorizontalOffset - 80) < 1 && Math.Abs(originalScroll.HorizontalOffset - 80) < 1,
            () =>
                $"Revealing the new header left offsets at {originalScroll.HorizontalOffset} (list) and {headerScroll.HorizontalOffset} (header).");

        native.Template = (ControlTemplate)this.Resources["AlternateNativeListTemplate"];
        native.ApplyTemplate();
        var replacement = Descendants(native).OfType<ScrollViewer>().Single(scroll => scroll.Name == "ScrollViewer");
        Check(!ReferenceEquals(originalScroll, replacement), "The alternate native template kept the old scroll viewer.");
        await WaitFor(() => replacement.ScrollableWidth > 200);
        replacement.ChangeView(140, null, null, true);
        await WaitFor(() => Math.Abs(headerScroll.HorizontalOffset - 140) < 1);
        headerScroll.ChangeView(190, null, null, true);
        await WaitFor(() => Math.Abs(replacement.HorizontalOffset - 190) < 1);
        Console.WriteLine("PASS HeaderScrollTracksNativeTemplateReplacement");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewItem))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Thumb))]
    private static async Task VerifyPresentation(ColumnListView list)
    {
        var column = list.Columns[0];
        column.CellText = item => item as string;
        list.Columns.Add(
            new ListColumn
            {
                Id = "centered",
                Header = "Centered",
                HeaderAlignment = HorizontalAlignment.Right,
                CellAlignment = TextAlignment.Center,
                CellText = _ => "Centered cell"
            });
        list.ItemsSource = new[] { "First row", "Second row" };
        await WaitFor(() => list.VisibleItems.Contains("First row"));

        var header = Descendants(list.HeaderRow).OfType<Button>()
            .Single(button => AutomationProperties.GetAutomationId(button) == "nameSortButton");
        var grip = Descendants(list.HeaderRow).OfType<Thumb>().Single(thumb => AutomationProperties.GetAutomationId(thumb) == "nameResize");
        var selectAll = Descendants(list.HeaderRow).OfType<CheckBox>().Single();
        var row = (ListViewItem)list.ListView.ContainerFromIndex(0);
        Check(grip.Parent is not null, "The resize thumb needs a logical parent to start a drag.");
        Check(
            grip.IsTabStop
            && grip.TabIndex > header.TabIndex
            && AutomationProperties.GetName(grip).Contains("Name", StringComparison.Ordinal),
            "The templated resize grip lost its keyboard order or accessible name.");
        Check(
            header.FontSize == 17
            && row.MinHeight == 36
            && Descendants(row).OfType<TextBlock>().Any(text => text.Text == "First row" && text.FontSize == 18),
            "XAML styles did not reach the generated header, row, and text cell.");
        var centeredHeader = Descendants(list.HeaderRow).OfType<Button>()
            .Single(button => AutomationProperties.GetAutomationId(button) == "centeredHeader");
        var cells = Descendants(row).OfType<TextBlock>().ToArray();
        var name = cells.Single(text => text.Text == "First row");
        var center = cells.Single(text => text.Text == "Centered cell");
        Check(
            header.HorizontalContentAlignment == HorizontalAlignment.Left
            && name.TextAlignment == TextAlignment.Right
            && centeredHeader.HorizontalContentAlignment == HorizontalAlignment.Right
            && center.TextAlignment == TextAlignment.Center,
            "Generated cells must use their own alignment regardless of the header alignment.");
        await WaitFor(() => name.RenderSize.Width > 0 && center.RenderSize.Width > 0);
        VerifyDragSources(list, row, name, center);
        VerifyDragItemsStarting(list, row);

        var loader = new TestStrings();
        ToolkitLocalization.StringResourceLoader = loader;
        column.SetValue(ListColumn.HeaderProperty, "New header");
        Check(
            AutomationProperties.GetName(header) == "New header"
            && Descendants(header).OfType<TextBlock>().Any(text => text.Text == "New header"),
            "Updating a bindable column label did not refresh the existing header.");

        Check(list.BeginEdit("First row"), "The first row could not enter edit mode.");
        var editor = Descendants(row).OfType<TextBox>().Single();
        Check(editor.FontSize == 19, "The inline editor ignored its XAML style.");
        Check(!list.TryGetDragSource(editor, default, out _, out _), "The list claimed input from the inline editor.");
        loader.Language = "Second";
        ToolkitLocalization.InvalidateStringResources();
        Check(
            AutomationProperties.GetName(selectAll) == "Second all"
            && AutomationProperties.GetName(editor) == "Second edit New header"
            && Descendants(row).OfType<CheckBox>().Any(box => AutomationProperties.GetName(box) == "Second select First row"),
            "Invalidating shared strings did not refresh realized controls.");
        list.CancelEdit();
        Console.WriteLine("PASS XamlStylesAndLiveLocalization");

        list.ShowColumns = false;
        await WaitFor(
            () => list.VisibleItems.Contains("First row")
                  && Descendants(list.ListView).OfType<TextBlock>().Any(text => text.Text == "Compact row"),
            () => $"Compact mode visible items [{string.Join(", ", list.VisibleItems)}], "
                  + $"text [{string.Join(", ", Descendants(list.ListView).OfType<TextBlock>().Select(text => text.Text))}], "
                  + $"hosts [{string.Join(", ", Descendants(list.ListView).OfType<Border>().Select(border => border.Name))}].");
        Console.WriteLine("PASS CompactModeReportsVisibleItems");
    }

    private static void VerifyDragSources(ColumnListView list, ListViewItem row, TextBlock name, TextBlock center)
    {
        FrameworkElement? Handle(TextBlock cell, double x)
        {
            var point = cell.TransformToVisual(list.ListView).TransformPoint(new Point(x, cell.RenderSize.Height / 2));
            Check(
                list.TryGetDragSource(cell, point, out var item, out var handle) && item == row,
                "A passive cell should accept either row dragging or rectangle selection.");
            return handle;
        }

        static void Starting(object? sender, ColumnDragItemsStartingEventArgs args)
        {
            args.Cancel = true;
        }

        list.DragItemsStarting += Starting;
        var right = name.RenderSize.Width - 5;
        Check(!list.CanDragItems && Handle(name, right) is null, "Row dragging must be opt-in.");
        ColumnListView.SetIsDragHandle(name, true);
        Check(Handle(name, 5) == name, "An explicit handle must still own its full area by default.");
        ColumnListView.SetIsDragHandle(name, false);

        list.CanDragItems = true;
        Check(
            !list.ListView.CanDragItems && Handle(name, right) == row && Handle(center, center.RenderSize.Width / 2) == row,
            "Row content in any column should start a drag without enabling native list dragging.");
        Check(
            Handle(name, 5) is null && Handle(center, 5) is null && Handle(center, center.RenderSize.Width - 5) is null,
            "Blank space around aligned text must remain available for rectangle selection.");
        Check(
            !list.TryGetDragSource(Descendants(row).OfType<CheckBox>().Single(), default, out _, out _),
            "Checkboxes must keep their own gestures.");
        name.IsTextSelectionEnabled = true;
        Check(!list.TryGetDragSource(name, default, out _, out _), "Selectable text must keep its own gestures.");
        name.IsTextSelectionEnabled = false;
        list.DragItemsStarting -= Starting;
        Check(Handle(name, right) is null, "A list without a drag handler should leave rectangle selection available.");
        list.CanDragItems = false;
        Console.WriteLine("PASS RowDragContentAndWhitespace");
    }

    private static void VerifyDragItemsStarting(ColumnListView list, ListViewItem row)
    {
        var data = new DataPackage();
        var starts = 0;

        void Starting(object? sender, ColumnDragItemsStartingEventArgs args)
        {
            Check(
                ReferenceEquals(sender, list) && args.AllowedOperations == DataPackageOperation.Move,
                "The drag event lost its owner or the initial operations.");
            args.Data.Properties["Rows"] = string.Join(", ", args.Items);
            args.AllowedOperations = DataPackageOperation.Copy;
            args.Cancel = ++starts == 2;
        }

        list.ListView.SelectAll();
        list.DragItemsStarting += Starting;
        list.CanDragItems = true;
        Check(
            list.RaiseDragItemsStarting(row, "Stale", data, DataPackageOperation.Move) is null && starts == 0,
            "A recycled row started a drag.");
        var first = list.RaiseDragItemsStarting(row, row.Content, data, DataPackageOperation.Move);
        Check(
            first is { AllowedOperations: DataPackageOperation.Copy, Cancel: false }
            && Equals(data.Properties["Rows"], "First row, Second row"), "The host could not populate the selection's data package.");
        list.ListView.SelectedIndex = 1;
        var second = list.RaiseDragItemsStarting(row, row.Content, data, DataPackageOperation.Move);
        Check(
            second is { Cancel: true, Items.Count: 1 } && starts == 2 && list.ListView.SelectedIndex == 0,
            "Canceling a row drag lost the pressed row or changed the number of notifications.");
        list.CanDragItems = false;
        list.DragItemsStarting -= Starting;
        list.ListView.SelectedIndex = -1;
        Console.WriteLine("PASS DragItemsStartingDataAndCancellation");
    }

    private static async Task VerifyVisibleItemsSubscription(ColumnListView list)
    {
        var notified = false;

        void VisibleChanged(object? sender, EventArgs args)
        {
            notified = list.VisibleItems.Contains("First row");
        }

        list.VisibleItemsChanged += VisibleChanged;
        await WaitFor(() => notified);
        list.VisibleItemsChanged -= VisibleChanged;
        Console.WriteLine("PASS LateVisibleItemsSubscriberReceivesInitialSnapshot");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewItem))]
    private static async Task VerifyLiveTextAndEdit(ColumnListView list)
    {
        list.ShowColumns = true;
        var first = new ObservableTestRow("Pending");
        var second = new ObservableTestRow("Next");
        list.Columns[0].CellText = item => (item as ObservableTestRow)?.Status;
        list.ItemAutomationName = item => (item as ObservableTestRow)?.Status;
        list.ItemsSource = new[] { first, second };
        await WaitFor(() => list.VisibleItems.Contains(first) && list.VisibleItems.Contains(second));
        var row = (ListViewItem)list.ListView.ContainerFromItem(first);
        var cell = Descendants(row).OfType<TextBlock>().Single(text => text.Text == "Pending");
        first.Rename("Ready");
        Check(cell.Text == "Ready", "Changing a bound row's status left the generated text stale.");

        var ended = new List<ColumnEditEndedEventArgs>();

        void CountEnds(object? sender, ColumnEditEndedEventArgs args)
        {
            ended.Add(args);
        }

        var commits = 0;

        void ReplaceEdit(object? sender, ColumnEditCommittingEventArgs args)
        {
            commits++;
            Check(!list.CommitEdit() && !list.BeginEdit(second), "A nested commit entered the same edit.");
            list.CancelEdit();
            Check(list.BeginEdit(second), "Cancelling during commit prevented opening a different row.");
        }

        list.EditCommitting += ReplaceEdit;
        list.EditEnded += CountEnds;
        Check(list.BeginEdit(first), "The first row could not enter edit mode.");
        Descendants(row).OfType<TextBox>().Single().Text = "Accepted";
        Check(
            list.CommitEdit()
            && commits == 1
            && ended.Count == 1
            && ReferenceEquals(ended[0].Item, first)
            && !ended[0].Committed
            && ReferenceEquals(list.EditingItem, second), "The original edit ended twice or the replacement edit was lost.");
        list.CancelEdit();
        Check(ended.Count == 2 && ReferenceEquals(ended[1].Item, second), "The replacement edit did not close normally.");
        list.EditCommitting -= ReplaceEdit;

        void ChangePresentation(object? sender, ColumnEditCommittingEventArgs args)
        {
            list.ShowColumns = false;
            Check(ended.Count == 2, "Changing the presentation ended the edit before the host finished committing.");
        }

        list.EditCommitting += ChangePresentation;
        Check(list.BeginEdit(first), "The first row could not reenter edit mode.");
        Descendants(row).OfType<TextBox>().Single().Text = "Accepted while switching";
        Check(
            list.CommitEdit() && !list.IsEditing && ended.Count == 3 && ended[2].Committed,
            "Changing the presentation during commit discarded an accepted edit.");
        list.EditCommitting -= ChangePresentation;
        list.EditEnded -= CountEnds;
        Console.WriteLine("PASS LiveCellTextAndReentrantEditCommit");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewItem))]
    private static async Task VerifyEditTarget(ColumnListView list)
    {
        list.ShowColumns = true;
        var secondary = new ListColumn { Id = "secondary", Header = "Secondary", IsEditable = true };
        list.Columns.Add(secondary);
        list.MoveColumn(secondary.Id, list.Columns[0].Id);
        var first = new EqualRow("Draft");
        var second = new EqualRow("Draft");
        list.ItemsSource = new[] { first, second };
        await WaitFor(() => list.VisibleItems.Any(item => ReferenceEquals(item, first))
                            && list.VisibleItems.Any(item => ReferenceEquals(item, second)));

        var firstRow = (ListViewItem)list.ListView.ContainerFromIndex(0);
        var secondRow = (ListViewItem)list.ListView.ContainerFromIndex(1);
        Check(firstRow is not null && secondRow is not null, "The equal-valued rows were not both realized.");
        var selection = new ObservableCollection<object> { first, second };
        list.SelectedItems = selection;
        Check(list.ListView.SelectedItems.Count == 2, "Bound selection combined two distinct equal-valued rows.");
        list.ListView.DeselectRange(new ItemIndexRange(0, 1));
        Check(
            selection.Count == 1 && ReferenceEquals(selection[0], second),
            "The host selection held a different equal-valued item than the native selection.");
        list.SelectedItems = null;

        var columnId = string.Empty;

        void RecordColumn(object? sender, ColumnEditEndedEventArgs args)
        {
            columnId = args.ColumnId;
        }

        list.EditEnded += RecordColumn;
        Check(
            list.BeginEdit(second)
            && ReferenceEquals(list.EditingItem, second)
            && Descendants(secondRow!).OfType<TextBox>().Any()
            && !Descendants(firstRow!).OfType<TextBox>().Any(), "Editing an equal-valued item opened an editor on a different row.");
        list.CancelEdit();
        Check(columnId == secondary.Id, "The default editor ignored the displayed column order.");

        list.CanEditItem = (_, id) => id != secondary.Id;
        Check(list.BeginEdit(second), "An ineligible first column prevented editing an eligible column.");
        list.CancelEdit();
        Check(
            columnId == list.Columns[0].Id && !list.BeginEdit(second, secondary.Id) && !list.BeginEdit(new EqualRow("Draft")),
            "An explicit ineligible column or an equal item outside the source accepted an edit.");
        list.CanEditItem = null;
        list.EditEnded -= RecordColumn;

        var offscreen = new EqualRow("Draft");
        var distantRows = Enumerable.Range(0, 100).Select(index => (object)new EqualRow($"Row {index}")).ToArray();
        distantRows[0] = first;
        distantRows[^1] = offscreen;
        var observableRows = new ObservableCollection<object>(distantRows);
        foreach (var source in new object[] { distantRows, observableRows })
        {
            list.ItemsSource = source;
            list.ListView.ScrollIntoView(first, ScrollIntoViewAlignment.Leading);
            await WaitFor(() => list.VisibleItems.Any(item => ReferenceEquals(item, first))
                                && list.ListView.ContainerFromIndex(distantRows.Length - 1) is null);
            Check(
                list.ListView.Items.IndexOf(offscreen) == distantRows.Length - 1 && list.BeginEdit(first),
                "The exact item lookup did not locate the offscreen duplicate or realize the first item.");
            var replacementQueued = false;

            void BeginReplacement(object? sender, ColumnEditEndedEventArgs args)
            {
                replacementQueued = list.BeginEdit(offscreen);
            }

            list.EditEnded += BeginReplacement;
            var competingRequest = source is Array ? distantRows[1] : distantRows[^2];
            Check(!list.BeginEdit(competingRequest) && replacementQueued, "The initial request overwrote a reentrant pending replacement.");
            list.EditEnded -= BeginReplacement;
            await WaitFor(() => list.IsEditing);
            Check(
                ReferenceEquals(list.EditingItem, offscreen)
                && list.ListView.ContainerFromIndex(distantRows.Length - 1) is ListViewItem distantContainer
                && Descendants(distantContainer).OfType<TextBox>().Any(),
                "A duplicate value prevented the requested offscreen item from entering edit mode.");
            list.CancelEdit();
        }

        var added = new EqualRow("Added");
        observableRows.Add(added);
        Check(
            list.ListView.Items.Count == distantRows.Length + 1 && ReferenceEquals(list.ListView.Items[^1], added),
            "The indexed source stopped forwarding live collection changes.");
        Console.WriteLine("PASS EditTargetsCurrentItemAndVisibleColumnOrder");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBlock))]
    private static async Task VerifyColumnRowRecycling(ColumnListView list)
    {
        list.ShowColumns = true;
        var rows = Enumerable.Range(0, 100).Select(index => new ObservableTestRow($"Row {index}")).ToArray();
        list.ItemsSource = rows;
        var native = list.ListView;
        native.ScrollIntoView(rows[0], ScrollIntoViewAlignment.Leading);
        await WaitFor(() => list.VisibleItems.Contains(rows[0]) && rows[0].ObserverCount == 1 && list.VisibleItems.Count > 1);
        var firstPage = list.VisibleItems.OfType<ObservableTestRow>().ToArray();

        native.ScrollIntoView(rows[^1], ScrollIntoViewAlignment.Leading);
        await WaitFor(
            () => list.VisibleItems.Contains(rows[^1])
                  && rows[^1].ObserverCount == 1
                  && firstPage.Any(row => native.ContainerFromItem(row) is null),
            () =>
                $"The last page did not replace the first. Visible rows: {string.Join(", ", list.VisibleItems.OfType<ObservableTestRow>().Select(row => row.Status))}. Last row observers: {rows[^1].ObserverCount}.");
        var recycled = firstPage.Where(row => native.ContainerFromItem(row) is null).ToArray();
        Check(recycled.All(row => row.ObserverCount == 0), "A recycled column row retained its item observer.");

        var restored = recycled[0];
        restored.Rename("Updated offscreen row");
        native.ScrollIntoView(restored, ScrollIntoViewAlignment.Leading);
        await WaitFor(() => list.VisibleItems.Contains(restored) && restored.ObserverCount == 1);
        var container = native.ContainerFromItem(restored);
        Check(
            Descendants(container).OfType<TextBlock>().Any(text => text.Text == restored.Status),
            "The re-realized column row showed stale text.");
        Check(rows.All(row => row.ObserverCount < 2), "Column row reuse attached duplicate observers.");
        list.ShowColumns = false;
        Check(rows.All(row => row.ObserverCount == 0), "Switching to compact mode retained column row observers.");
        Console.WriteLine("PASS ColumnRowsDetachAndReattachAcrossRecycling");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewItem))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ScrollViewer))]
    private static async Task VerifyCompactCleanup(ColumnListView list)
    {
        list.ShowColumns = false;
        var rows = Enumerable.Range(0, 100).Select(index => new ObservableTestRow($"Row {index}")).ToArray();
        list.ItemsSource = rows;
        var native = list.ListView;
        var scroll = Descendants(native).OfType<ScrollViewer>().Single(viewer => viewer.Name == "ScrollViewer");
        ObservableTestRow[] firstPage = [];
        native.ScrollIntoView(rows[0], ScrollIntoViewAlignment.Leading);
        await WaitFor(
            () =>
            {
                // WinUI can keep the focused container realized outside the viewport.
                firstPage = list.VisibleItems.OfType<ObservableTestRow>().Where(row => row.ObserverCount > 0).ToArray();
                return firstPage.Length > 1 && firstPage.Contains(rows[0]) && scroll.ScrollableHeight > scroll.VerticalOffset;
            }, () => $"The first compact page did not realize multiple observed rows. Observed: {firstPage.Length}.");

        Check(scroll.ChangeView(null, scroll.ScrollableHeight, null, true), "The compact list declined the scroll to its last page.");
        await WaitFor(
            () => list.VisibleItems.Contains(rows[^1])
                  && rows[^1].ObserverCount > 0
                  && firstPage.Any(row => native.ContainerFromItem(row) is null),
            () => $"Compact recycling did not complete at offset {scroll.VerticalOffset} of {scroll.ScrollableHeight}. "
                  + $"Last row visible: {list.VisibleItems.Contains(rows[^1])}, observers: {rows[^1].ObserverCount}. "
                  + $"First-page containers still mapped: {firstPage.Count(row => native.ContainerFromItem(row) is not null)} of {firstPage.Length}.");
        Check(
            firstPage.Where(row => native.ContainerFromItem(row) is null).All(row => row.ObserverCount == 0),
            "A recycled compact row retained its item observer.");
        list.SelectionCheckBoxes = SelectionCheckBoxMode.Default;
        Check(rows.All(row => row.ObserverCount == 0), "Leaving checked compact mode retained item observers.");

        list.SelectionMode = ListViewSelectionMode.Single;
        await WaitFor(() => list.VisibleItems.OfType<ObservableTestRow>().Any(row => row.ObserverCount == 1));
        var current = list.VisibleItems.OfType<ObservableTestRow>().First(row => row.ObserverCount == 1);
        var container = (ListViewItem)list.ListView.ContainerFromItem(current);
        var root = (FrameworkElement)container.ContentTemplateRoot;
        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(container);
        Check(
            AutomationProperties.GetName(root) == current.Status && peer?.GetName() == current.Status,
            "The native compact row did not expose its host-supplied accessible name.");
        root.DataContext = "Template-local data context";
        list.ItemAutomationName = item => item is null ? null : ((ObservableTestRow)item).Status;
        current.Rename("Updated compact row");
        Check(
            peer!.GetName() == current.Status && current.ObserverCount == 1,
            "The compact row stopped following its item when the template replaced the root data context.");
        AutomationProperties.SetName(root, "Explicit template name");
        list.ItemAutomationName = _ => "Another fallback";
        Check(peer.GetName() == "Explicit template name", "The host callback overwrote an explicit template name.");

        list.SelectionMode = ListViewSelectionMode.Extended;
        list.SelectionCheckBoxes = SelectionCheckBoxMode.Inline;
        await WaitFor(() => list.VisibleItems.Any(item => item is ObservableTestRow { ObserverCount: 1 }));
        Check(rows.All(row => row.ObserverCount < 2), "Restoring checked compact mode attached duplicate observers.");
        Console.WriteLine("PASS CompactRowsDetachOnPresentationChange");
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            yield return child;
            foreach (var nested in Descendants(child))
            {
                yield return nested;
            }
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewItem))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ContentPresenter))]
    private async Task VerifyDeferredRows(ColumnListView list)
    {
        var originalStyle = list.ItemContainerStyle;
        var native = list.ListView;
        list.ItemContainerStyle = (Style)this.Resources["DeferredRowStyle"];
        try
        {
            foreach (var showColumns in new[] { true, false })
            {
                list.ShowColumns = showColumns;
                var item = new ObservableTestRow("Deferred row");
                list.ItemsSource = new[] { item };
                await WaitFor(() => native.ContainerFromItem(item) is ListViewItem container
                                    && Descendants(container).OfType<FrameworkElement>().Any(element => element.Name == "DeferredRowRoot"));
                var container = (ListViewItem)native.ContainerFromItem(item);
                var root = Descendants(container).OfType<FrameworkElement>().Single(element => element.Name == "DeferredRowRoot");
                await Task.Delay(80);
                Check(container.ContentTemplateRoot is null && item.ObserverCount == 0, "The deferred row loaded before it was requested.");
                Check(root.FindName("DeferredRowPresenter") is ContentPresenter, "The row presenter could not be loaded.");
                await WaitFor(
                    () => item.ObserverCount == 1 && list.VisibleItems.Contains(item),
                    () => $"The deferred row did not attach in {(showColumns ? "column" : "compact")} mode.");
                Check(ReferenceEquals(container, native.ContainerFromItem(item)), "Loading the presenter recreated the item container.");
            }
        }
        finally
        {
            list.ItemContainerStyle = originalStyle;
        }

        Console.WriteLine("PASS DeferredColumnAndCompactRowsAttachWhenLoaded");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ControlTemplate))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewItem))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(CheckBox))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    private async Task VerifyCompactRetemplating(ColumnListView list)
    {
        list.ShowColumns = false;
        var item = new ObservableTestRow("Checked compact row");
        list.ItemsSource = new[] { item };
        await WaitFor(() => list.VisibleItems.Contains(item) && item.ObserverCount == 1);
        var originalTemplate = list.Template;
        list.Template = (ControlTemplate)this.Resources["AlternateColumnListTemplate"];
        list.ApplyTemplate();
        try
        {
            await WaitFor(() => Descendants(list).OfType<FrameworkElement>().Any(element => element.Name == "AlternateColumnListRoot")
                                && list.VisibleItems.Contains(item)
                                && item.ObserverCount == 1);
            var container = (ListViewItem)list.ListView.ContainerFromItem(item);
            var checkBox = Descendants(container.ContentTemplateRoot).OfType<CheckBox>().Single();
            checkBox.IsChecked = true;
            await WaitFor(() => list.ListView.SelectedItem == item);
            checkBox.IsChecked = false;
            await WaitFor(() => list.ListView.SelectedItem is null);
            Check(item.ObserverCount == 1, "Retemplating detached the compact row observer.");
        }
        finally
        {
            list.Template = originalTemplate;
            list.ApplyTemplate();
        }

        Console.WriteLine("PASS CompactCheckboxAndObserverSurviveRetemplating");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewItem))]
    private async Task VerifyCompactContainerTemplate(ColumnListView list)
    {
        var originalTemplate = list.CompactItemTemplate;
        var originalMode = list.SelectionCheckBoxes;
        var originalName = list.ItemAutomationName;
        try
        {
            list.SelectionCheckBoxes = SelectionCheckBoxMode.Default;
            list.ItemAutomationName = item => item is null ? null : ((ObservableTestRow)item).Status;
            foreach (var template in new[] { "CompactContainerTemplate", "CompactContainerWithoutPresenterTemplate" })
            {
                list.CompactItemTemplate = (DataTemplate)this.Resources[template];
                var item = new ObservableTestRow("Compact container item");
                list.ItemsSource = new[] { item };
                await WaitFor(
                    () => list.VisibleItems.Contains(item) && item.ObserverCount == 1,
                    () => $"The compact ListViewItem template {template} did not observe its data item.");
                var container = (ListViewItem)list.ListView.ContainerFromItem(item);
                var peer = FrameworkElementAutomationPeer.CreatePeerForElement(container);
                Check(peer?.GetName() == item.Status, "The compact container did not expose its data item's name.");
                item.Rename("Renamed compact container item");
                Check(peer!.GetName() == item.Status, "The compact container name did not follow its data item.");

                list.ItemsSource = Array.Empty<ObservableTestRow>();
                Check(item.ObserverCount == 0, "Removing the compact container retained its item observer.");
            }
        }
        finally
        {
            list.ItemAutomationName = originalName;
            list.CompactItemTemplate = originalTemplate;
            list.SelectionCheckBoxes = originalMode;
        }

        Console.WriteLine("PASS CompactContainerTemplateObservesItsDataItem");
    }

    private async Task VerifySelectionAfterMove(ColumnListView list)
    {
        var selection = new ObservableCollection<object> { "First" };
        list.ItemsSource = new[] { "First", "Second" };
        list.SelectedItems = selection;
        var parent = new Grid();
        var unloaded = false;

        void OnUnloaded(object sender, RoutedEventArgs args)
        {
            unloaded = true;
        }

        list.Unloaded += OnUnloaded;
        try
        {
            this._window.Content = parent;
            parent.Children.Add(list);
            parent.UpdateLayout();
            await WaitFor(() => unloaded && list.IsLoaded);
            selection[0] = "Second";
            Check(Equals(list.ListView.SelectedItem, "Second"), "Moving the list disconnected bound selection.");
        }
        finally
        {
            list.Unloaded -= OnUnloaded;
            list.SelectedItems = null;
            parent.Children.Remove(list);
            this._window.Content = list;
        }

        await WaitFor(() => list.IsLoaded);
        Console.WriteLine("PASS BoundSelectionSurvivesReparenting");
    }

    private async Task VerifyEditWhileUnloaded(ColumnListView list)
    {
        list.ShowColumns = true;
        var item = new ObservableTestRow("Cached row");
        list.ItemsSource = new[] { item };
        await WaitFor(() => list.VisibleItems.Contains(item) && item.ObserverCount == 1);
        this._window.Content = new Grid();
        try
        {
            await WaitFor(() => !list.ListView.IsLoaded && item.ObserverCount == 0);
            Check(!list.BeginEdit(item) && !list.IsEditing && item.ObserverCount == 0, "Editing an unloaded list reattached a cached row.");
        }
        finally
        {
            this._window.Content = list;
        }

        await WaitFor(() => list.VisibleItems.Contains(item) && item.ObserverCount == 1);
        Check(list.BeginEdit(item) && list.IsEditing, "The row could not be edited after loading again.");
        list.CancelEdit();
        Console.WriteLine("PASS CachedRowsCannotBeEditedWhileUnloaded");
    }

    private static async Task VerifyEditCancellationDuringSourceChange(ColumnListView list)
    {
        list.ShowColumns = true;
        var removed = new ObservableTestRow("Removed row");
        var replacement = new ObservableTestRow("Replacement row");
        var items = new ObservableCollection<ObservableTestRow> { removed };
        list.ItemsSource = items;
        await WaitFor(() => list.VisibleItems.Contains(removed));
        Check(list.BeginEdit(removed) && list.IsEditing, "The row slated for removal could not be edited.");

        var cancelled = 0;

        void ReplaceRow(object? sender, ColumnEditEndedEventArgs args)
        {
            if (ReferenceEquals(args.Item, removed) && !args.Committed)
            {
                items.Add(replacement);
                cancelled++;
            }
        }

        list.EditEnded += ReplaceRow;
        try
        {
            items.Remove(removed);
            Check(!list.IsEditing, "Removing an edited row left the editor open.");
            await WaitFor(
                () => cancelled == 1 && list.VisibleItems.Contains(replacement),
                () => "EditEnded could not add a replacement row during cancellation.");
            Check(items.Count == 1 && list.ListView.Items.Count == 1, "Edit cancellation left the collection and list out of sync.");
        }
        finally
        {
            list.EditEnded -= ReplaceRow;
        }

        Console.WriteLine("PASS EditCancellationAllowsHostSourceChanges");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewItem))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(CheckBox))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ScrollContentPresenter))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    private async Task VerifyInlineEditorLayout(bool roomy)
    {
        var list = new ColumnListView { SelectionCheckBoxes = SelectionCheckBoxMode.Inline };
        if (roomy)
        {
            list.ItemContainerStyle = (Style)this.Resources["RoomyRowStyle"];
            list.CellTextStyle = (Style)this.Resources["CellStyle"];
        }

        list.Columns.Add(new ListColumn { Id = "name", CellText = item => item as string, IsEditable = true });
        list.Columns.Add(new ListColumn { Id = "team", CellText = _ => "Engineering" });
        list.ItemsSource = new[] { "Project 001", "Project 002" };
        this._window.Content = list;
        await WaitFor(() => list.VisibleItems.Contains("Project 002"));

        var container = (ListViewItem)list.ListView.ContainerFromIndex(0);
        var next = (ListViewItem)list.ListView.ContainerFromIndex(1);
        var row = (ColumnRow)container.ContentTemplateRoot;
        // The inline check box drops its default minimum height in Loaded.
        await WaitFor(() => row.Children.OfType<CheckBox>().Any(box => box.IsLoaded && box.MinHeight == 0));
        list.UpdateLayout();
        var team = Descendants(row).OfType<TextBlock>().Single(text => text.Text == "Engineering");
        var itemHeight = container.ActualHeight;
        var rowHeight = row.ActualHeight;
        var nextTop = next.TransformToVisual(list).TransformPoint(default).Y;

        void CheckLayout()
        {
            list.UpdateLayout();
            Check(
                container.ActualHeight == itemHeight
                && row.ActualHeight == rowHeight
                && next.TransformToVisual(list).TransformPoint(default).Y == nextTop,
                "The inline editor changed row heights or moved the next item.");
        }

        Check(list.BeginEdit("Project 001"), "The default inline editor did not open.");
        var editor = Descendants(row).OfType<TextBox>().Single();
        await WaitFor(() => editor.IsLoaded && editor.ActualHeight > 0);
        CheckLayout();
        Check(editor.FontSize == team.FontSize, "The default editor ignored the cell font size.");

        var content = Descendants(editor).OfType<ScrollContentPresenter>().Single();
        var offset = content.TransformToVisual(team).TransformPoint(default).Y;
        Check(Math.Abs(offset) <= 1, $"The editor text is vertically offset by {offset} pixels from the other cells.");
        list.MoveColumn("team", "name");
        CheckLayout();
        Check(editor.TransformToVisual(team).TransformPoint(default).X > 0, "The editor did not follow its column.");

        if (roomy)
        {
            list.InlineEditorStyle = (Style)this.Resources["EditorStyle"];
            CheckLayout();
            var top = editor.TransformToVisual(container).TransformPoint(default).Y;
            Check(
                editor.FontSize == 19 && top >= 0 && top + editor.ActualHeight <= itemHeight,
                "The custom editor ignored its own font or exceeded the reserved row height.");
            list.InlineEditorStyle = null;
            CheckLayout();
            Check(editor.FontSize == team.FontSize, "Restoring the default editor lost the cell font size.");
        }

        list.CancelEdit();
        CheckLayout();
        Console.WriteLine(roomy ? "PASS CustomInlineEditorPreservesRowLayout" : "PASS InlineEditorPreservesRowLayout");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewItem))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(CheckBox))]
    private async Task VerifyHeaderAlignment()
    {
        var list = new ColumnListView { Height = 220, Width = 320, SelectionCheckBoxes = SelectionCheckBoxMode.Inline };
        var project = new ListColumn { Id = "name", Header = "Project", CellText = item => item as string };
        list.Columns.Add(project);

        // Realize the rows below the viewport, then reveal them without resizing them.
        var native = list.ListView;
        native.Header = new Border { Height = list.Height };
        list.ItemsSource = new[] { "Project 001", "Project 002" };
        this._window.Content = list;
        await WaitFor(() => native.ContainerFromIndex(0) is ListViewItem { ContentTemplateRoot: ColumnRow first }
                            && first.Children.OfType<CheckBox>().Any(box => box.IsLoaded && box.ActualWidth > 0));
        Check(list.VisibleItems.Count == 0, "The first row should start below the viewport.");

        var row = (ColumnRow)((ListViewItem)native.ContainerFromIndex(0)).ContentTemplateRoot;
        var itemBox = row.Children.OfType<CheckBox>().Single();
        var header = list.HeaderRow.LabelFor(project)!;
        var cell = row.CellFor(project)!;

        double X(FrameworkElement element)
        {
            return element.TransformToVisual(list).TransformPoint(default).X;
        }

        Task WaitForAlignment()
        {
            return WaitFor(
                () => Math.Abs(X(list.SelectAllBox) - X(itemBox)) < 0.5 && Math.Abs(X(header) - X(cell)) < 0.5,
                () => $"Checkbox positions were {X(list.SelectAllBox)} and {X(itemBox)}, column positions were {X(header)} and {X(cell)}.");
        }

        await WaitForAlignment();
        var start = X(itemBox);
        var width = list.CurrentWidth(project.Id);
        var end = X(header) + header.ActualWidth;

        async Task CheckPadding(double left, double right)
        {
            native.Padding = new Thickness(left, 0, right, 0);
            await WaitFor(
                () => Math.Abs(X(itemBox) - start - left) < 0.5
                      && Math.Abs(list.CurrentWidth(project.Id) - (width - left - right)) < 0.5
                      && Math.Abs(X(header) + header.ActualWidth - (end - right)) < 0.5,
                () => $"Expected fill width {width - left - right} and end {end - right}, "
                      + $"got {list.CurrentWidth(project.Id)} and {X(header) + header.ActualWidth}.");
            await WaitForAlignment();
        }

        const double padding = 12;
        await CheckPadding(padding, 0);
        native.Header = null;
        await WaitFor(() => list.VisibleItems.Contains("Project 001"));
        await WaitForAlignment();

        // Move the same amount of padding to the other edge without changing the row width.
        await CheckPadding(0, padding);
        await CheckPadding(0, 0);
        Console.WriteLine("PASS HeaderTracksRealizedRowsAndPadding");
    }

    private static async Task WaitFor(Func<bool> condition, Func<string>? describeFailure = null)
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(20);
        }

        throw new TimeoutException(describeFailure?.Invoke() ?? "The column list did not finish laying out its rows.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private sealed record TestRow(string Label);

    private sealed record EqualRow(string Label);

    private sealed partial class SelectionOwnedRows : ObservableCollection<object>, IList, IList<object>, ISelectionInfo
    {
        private ItemIndexRange? _selection;

        public int ItemReads { get; private set; }

        public int IndexLookups { get; private set; }

        object? IList.this[int index]
        {
            get => this.ReadItem(index);
            set => this[index] = value!;
        }

        int IList.IndexOf(object? item)
        {
            return this.LookupIndex(item);
        }

        object IList<object>.this[int index]
        {
            get => this.ReadItem(index);
            set => this[index] = value;
        }

        int IList<object>.IndexOf(object item)
        {
            return this.LookupIndex(item);
        }

        public void SelectRange(ItemIndexRange itemIndexRange)
        {
            this._selection = itemIndexRange;
        }

        public void DeselectRange(ItemIndexRange itemIndexRange)
        {
            this._selection = null;
        }

        public bool IsSelected(int index)
        {
            return this._selection is { } range && index >= range.FirstIndex && index - range.FirstIndex < range.Length;
        }

        public IReadOnlyList<ItemIndexRange> GetSelectedRanges()
        {
            return this._selection is { } range ? new SelectionRangeList { range } : new SelectionRangeList();
        }

        private object ReadItem(int index)
        {
            this.ItemReads++;
            return this[index];
        }

        private int LookupIndex(object? item)
        {
            this.IndexLookups++;
            return this.IndexOf(item!);
        }
    }

    [WinRT.GeneratedWinRTExposedType]
    private sealed partial class SelectionRangeList : List<ItemIndexRange>, IReadOnlyList<ItemIndexRange>
    {
    }

    private sealed partial class ObservableTestRow(string status) : INotifyPropertyChanged
    {
        public string Status { get; private set; } = status;

        public int ObserverCount => this.PropertyChanged?.GetInvocationList().Length ?? 0;

        public event PropertyChangedEventHandler? PropertyChanged;

        public void Rename(string value)
        {
            this.Status = value;
            this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(this.Status)));
        }
    }

    private sealed class TestStrings : IStringResourceLoader
    {
        public string Language { get; set; } = "First";

        public string? GetString(string catalogName, string key)
        {
            return key switch
            {
                "ColumnListSelectAll" => this.Language + " all",
                "ColumnListSelectNamedItem" => this.Language + " select {0}",
                "ColumnListEditCell" => this.Language + " edit {0}",
                _ => null
            };
        }
    }
}
