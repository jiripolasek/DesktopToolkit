// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.Specialized;
using System.Numerics;
using System.Runtime.CompilerServices;
using JPSoftworks.DesktopToolkit.Controls;
using JPSoftworks.DesktopToolkit.Localization;
using JPSoftworks.DesktopToolkit.PropertyEditing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.Windows.Globalization;

namespace PackageConsumer;

public sealed partial class SwatchButton : Button
{
    public SwatchButton()
    {
        this.Click += (_, _) =>
        {
            if (this.DataContext is PropertyEntry entry)
                entry.TrySetValue(new Swatch(3));
        };
    }
}

public partial class App : Application
{
    private readonly Document _document = new();
    private readonly Stack<PropertyEditEventArgs> _undo = new();
    private bool _replaying;
    private Window _window = null!;

    public App()
    {
        ApplicationLanguages.PrimaryLanguageOverride = "en-US";
        InitializeComponent();
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var grid = (PropertyGrid)((DataTemplate)Resources["Inspector"]).LoadContent();
        grid.SelectedObject = this._document;
        grid.PropertyEditCompleted += this.RecordEdit;
        grid.Loaded += this.VerifyEditor;
        this._window = new Window { Content = grid };
        this._window.AppWindow.IsShownInSwitchers = false;
        this._window.AppWindow.Show(false);
    }

    private void RecordEdit(object? sender, PropertyEditEventArgs edit)
    {
        if (!this._replaying)
            this._undo.Push(edit);
    }

    private bool Undo()
    {
        this._replaying = true;
        try
        {
            if (!this._undo.TryPeek(out var edit) || !edit.TryUndo())
                return false;
            this._undo.Pop();
            return true;
        }
        finally
        {
            this._replaying = false;
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(NumberBox))]
    private async void VerifyEditor(object sender, RoutedEventArgs args)
    {
        var grid = (PropertyGrid)sender;
        grid.Loaded -= this.VerifyEditor;
        try
        {
            if (RuntimeFeature.IsDynamicCodeSupported)
                throw new InvalidOperationException("The consumer must run as Native AOT.");

            var original = this._document.Position;
            await WaitFor(grid, "PropertyEditor_position.X");
            var parent = new Grid();
            var unloaded = false;
            grid.Unloaded += (_, _) => unloaded = true;
            this._window.Content = parent;
            parent.Children.Add(grid);
            parent.UpdateLayout();
            await WaitFor(grid, "PropertyEditor_position.X", element => unloaded && ((NumberBox)element).Value == original.X);

            var selection = new EmptySelection();
            grid.SelectedObjects = selection;
            await WaitFor(grid, "PART_List", _ => selection.Observers == 1);
            unloaded = false;
            parent.Children.Remove(grid);
            parent.Children.Add(grid);
            parent.UpdateLayout();
            await WaitFor(grid, "PART_List", _ => unloaded);
            if (selection.Observers != 1)
                throw new InvalidOperationException("Moving an empty grid changed its selection subscription count.");
            grid.SelectedObjects = null;
            if (selection.Observers != 0)
                throw new InvalidOperationException("The grid retained an empty selection after replacement.");
            Console.WriteLine("PASS Moving a grid preserves property rows and a single selection subscription.");

            var editor = (NumberBox)await WaitFor(grid, "PropertyEditor_position.X", element => ((NumberBox)element).Value == original.X);
            editor.Value = 12;
            if (this._document.Position != new Vector3(12, original.Y, original.Z) || this._undo.Count != 1)
                throw new InvalidOperationException("The editor did not commit one X change to the document.");

            var edit = this._undo.Peek();
            if (!this.Undo() || this._document.Position != original)
                throw new InvalidOperationException(
                    $"Undo of {edit.Entry.Id} left Position at {this._document.Position}, expected {original}.");
            await WaitFor(grid, "PropertyEditor_position.X", element => ((NumberBox)element).Value == original.X);

            Console.WriteLine(
                $"PASS SelectedObject: {original} -> <12, {original.Y}, {original.Z}> -> {this._document.Position} using application undo.");
            await this.VerifyMixedEditorAndNullableEnum(grid, editor);
            await VerifyColumnHeadersAndLocalization(grid);
            await this.VerifyModelValidation(grid);
            await this.VerifyBackgroundSelectionChanges(grid);
            await VerifyLocalizedValidation(grid);
            await this.VerifyRestoredRowHighlight(grid);
            await this.VerifyParentText(grid);
#if CONTROLS_BUNDLE
            await VerifyDialogsAsync(grid);
            await this.VerifyNavigationAsync();
            await this.VerifyShortcutsAsync();
#endif
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            Environment.ExitCode = 1;
        }
        finally
        {
            this._window.Close();
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBox))]
    private async Task VerifyParentText(PropertyGrid grid)
    {
        var original = new Note("First");
        var note = original;
        var child = PropertyEntry.Text("text", "Text", () => note.Text, value => note.Text = value);
        PropertyEntry[] children = [child];
        var parent = PropertyEntry.Expandable("note", "Note", () => note, value => note = value, children,
            value => value.Text, (string text, out Note value) =>
            {
                value = new Note(text);
                return text.Length > 0;
            });
        parent.IsExpanded = true;
        using var sheet = new PropertySheet { Groups = { new PropertyGroup("content", "Content") { Entries = { parent } } } };
        grid.Properties = sheet;
        var editor = (TextBox)await WaitFor(grid, "PropertyEditor_note");
        var leaf = (TextBox)await WaitFor(grid, "PropertyEditor_note.text");
        var history = this._undo.Count;
        editor.Text = "";
        if (!parent.HasErrors || note != original || this._undo.Count != history)
            throw new InvalidOperationException("Invalid parent text changed the model or undo history.");
        editor.Text = "Second";
        if (note.Text != "Second" || leaf.Text != "Second" || this._undo.Count != history + 1 || !this.Undo() || note != original)
            throw new InvalidOperationException("The whole-object text edit did not update its child and undo as one edit.");
        leaf.Text = "From child";
        if (note != original || editor.Text != "From child" || !this.Undo() || editor.Text != "First")
            throw new InvalidOperationException("The parent text did not follow an in-place child edit and undo.");

        grid.TextCommitMode = PropertyTextCommitMode.OnEnterOrLostFocus;
        var parentGotFocus = false;
        editor.GotFocus += (_, _) => parentGotFocus = true;
        if (!editor.Focus(FocusState.Programmatic))
            throw new InvalidOperationException("Could not focus the parent editor.");
        // Focus can return before WinUI finishes focusing the editor.
        await WaitFor(grid, "PropertyEditor_note", element => parentGotFocus && ReferenceEquals(element, editor));
        editor.Text = "Draft";
        grid.Refresh();
        if (note != original || note.Text != "First" || editor.Text != "Draft" || !leaf.Focus(FocusState.Programmatic))
            throw new InvalidOperationException("Refreshing the sheet committed or replaced an active parent draft.");
        await WaitFor(grid, "PropertyEditor_note.text", element => ((TextBox)element).Text == "Draft");
        if (note.Text != "Draft" || this._undo.Count != history + 1 || !this.Undo() || note != original || editor.Text != "First")
            throw new InvalidOperationException("The deferred parent edit did not commit on focus loss and undo.");
        Console.WriteLine("PASS Expandable parent text, validation, child refresh, deferred commit and application undo.");
    }

    private sealed class Note(string text)
    {
        public string Text { get; set; } = text;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Button))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ComboBox))]
    private async Task VerifyMixedEditorAndNullableEnum(PropertyGrid grid, NumberBox previousEditor)
    {
        var other = new Document { Accent = new(2), Priority = DayOfWeek.Friday };
        var position = this._document.Position;
        if (!previousEditor.Focus(FocusState.Programmatic))
            throw new InvalidOperationException("The numeric editor could not receive focus before switching sources.");
        grid.SelectedObjects = new[] { this._document, other };
        previousEditor.Value = position.X + 1;
        if (this._document.Position != position)
            throw new InvalidOperationException("The detached numeric editor wrote to its previous document.");
        var combo = (ComboBox)await WaitFor(grid, "PropertyEditor_priority", element => ((ComboBox)element).SelectedIndex == -1);
        if (Find(grid, "SingleSwatch") is not null)
            throw new InvalidOperationException("The single-value editor was shown for different swatches.");
        if (this._undo.Count != 0)
            throw new InvalidOperationException($"Opening the selection recorded an unexpected edit to {this._undo.Peek().Entry.Id}.");
        if (combo.PlaceholderText != "Multiple values")
            throw new InvalidOperationException($"The mixed nullable enum placeholder was '{combo.PlaceholderText}'.");
        grid.Editors[0].EditorTemplate = (DataTemplate)this.Resources["MixedSwatchEditor"];
        var button = (Button)await WaitFor(grid, "MixedSwatch");
        button.Focus(FocusState.Programmatic);
        if (!button.IsEnabled || this._undo.Count != 0 || this._document.Accent.Code != 1 || other.Accent.Code != 2)
            throw new InvalidOperationException("Focusing the custom editor changed the mixed swatches.");
        ((IInvokeProvider)new ButtonAutomationPeer(button)).Invoke();
        await WaitFor(grid, "MixedSwatch", _ => this._undo.Count == 1);
        if (this._document.Accent.Code != 3
            || other.Accent.Code != 3
            || !this.Undo()
            || this._document.Accent.Code != 1
            || other.Accent.Code != 2)
            throw new InvalidOperationException("The custom editor failed to write and undo both swatches.");
        combo.SelectedIndex = 0;
        if (this._document.Priority is not null || other.Priority is not null || this._undo.Count != 1 || !this.Undo())
            throw new InvalidOperationException("Choosing the explicit null failed to produce one undoable edit.");
        await WaitFor(grid, "PropertyEditor_priority", element => ((ComboBox)element).SelectedIndex == -1);
        if (other.Priority != DayOfWeek.Friday || this._document.Priority is not null)
            throw new InvalidOperationException("Nullable enum undo lost the original per-object values.");
        Console.WriteLine("PASS Mixed custom editor and nullable enum picker through application undo.");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBlock))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBox))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ComboBox))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ComboBoxItem))]
    private static async Task VerifyColumnHeadersAndLocalization(PropertyGrid grid)
    {
        var header = await WaitFor(grid, "PART_ColumnHeader");
        var property = (TextBlock)await WaitFor(grid, "PART_PropertyHeading");
        var filter = (TextBox)await WaitFor(grid, "PropertyFilter");
        if (header.Visibility != Visibility.Visible || property.Text != "Property")
            throw new InvalidOperationException("Default column headers are missing.");
        grid.IsColumnHeaderVisible = false;
        await WaitFor(grid, "PART_ColumnHeader", element => element.Visibility == Visibility.Collapsed);
        grid.Width = 240;
        grid.IsColumnHeaderVisible = true;
        await WaitFor(grid, "PART_ColumnHeader", element => grid.ActualWidth == 240 && element.Visibility == Visibility.Collapsed);
        grid.Width = 560;
        await WaitFor(grid, "PART_ColumnHeader", element => element.Visibility == Visibility.Visible);
        try
        {
            ToolkitLocalization.StringResourceLoader = new TestStrings();
            await WaitFor(grid, "PART_PropertyHeading", element => ((TextBlock)element).Text == "Setting");
            await WaitFor(grid, "PropertyGroup_general", element => AutomationProperties.GetName(element).Contains("Common settings"));
            var combo = (ComboBox)await WaitFor(grid, "PropertyEditor_priority");
            var reset = await WaitFor(grid, "PropertyReset_priority");
            if (filter.PlaceholderText != "Find a setting"
                || AutomationProperties.GetName(filter) != "Find a setting"
                || combo.PlaceholderText != "Different values"
                || (string)((ComboBoxItem)combo.Items[0]).Content != "Unset"
                || !Equals(ToolTipService.GetToolTip(reset), "Restore value"))
                throw new InvalidOperationException("Existing filter and picker did not update their localized strings.");
            property.Text = "Host heading";
        }
        finally
        {
            ToolkitLocalization.StringResourceLoader = null;
        }

        if (property.Text != "Host heading" || filter.PlaceholderText != "Filter properties")
            throw new InvalidOperationException("Resource invalidation replaced host text or failed to restore defaults.");
        Console.WriteLine("PASS Responsive column headers, live localization and host overrides.");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBlock))]
    private async Task VerifyModelValidation(PropertyGrid grid)
    {
        await Task.Run(() => this._document.ReportPriorityError("Server rejected this day"));
        await WaitFor(
            grid, "PropertyError_priority",
            element => element is TextBlock { Text: "Server rejected this day", Visibility: Visibility.Visible });
        await Task.Run(() => this._document.ReportPriorityError(null));
        await WaitFor(grid, "PropertyError_priority", element => element.Visibility == Visibility.Collapsed);
        if (this._undo.Count != 0)
            throw new InvalidOperationException("A background validation result was recorded as an edit.");
        Console.WriteLine("PASS Background model validation and clearing on a multi-object row.");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ComboBox))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ComboBoxItem))]
    private async Task VerifyBackgroundSelectionChanges(PropertyGrid grid)
    {
        await Task.Run(() => this._document.Priority = DayOfWeek.Friday);
        await WaitFor(
            grid, "PropertyEditor_priority",
            element => ((ComboBox)element).SelectedItem is ComboBoxItem { Tag: PropertyChoice { Value: DayOfWeek.Friday } });
        await Task.Run(() => this._document.Priority = null);
        await WaitFor(
            grid, "PropertyEditor_priority", element => element is ComboBox { SelectedIndex: -1, PlaceholderText: "Multiple values" });
        if (this._undo.Count != 0)
            throw new InvalidOperationException("A background property change added an undo record.");
        Console.WriteLine("PASS Background PropertyChanged on a multi-object selection.");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBox))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBlock))]
    private static async Task VerifyLocalizedValidation(PropertyGrid grid)
    {
        const string invalid = "Enter a valid value.";
        var model = new Document { Priority = DayOfWeek.Monday };
        var entry = PropertyEntry.Numeric("priority", "Priority", () => (int)model.Priority!.Value,
            value => model.Priority = (DayOfWeek)value, minimum: 1, maximum: 5);
        entry.ValidationPropertyName = nameof(Document.Priority);
        entry.Description = "Weekday";
        using var sheet = new PropertySheet { Groups = { new PropertyGroup("group") { Entries = { entry } } } };
        sheet.Observe(model);
        grid.Properties = sheet;
        var editor = (TextBox)await WaitFor(grid, "PropertyEditor_priority", element => element is TextBox);
        editor.Text = "bad";
        var error = (TextBlock)await WaitFor(grid, "PropertyError_priority", element => element.Visibility == Visibility.Visible);

        void Check(string expected)
        {
            var help = AutomationProperties.GetHelpText(editor);
            if (error.Text != expected || help != expected)
                throw new InvalidOperationException($"Expected '{expected}' in the row and editor help, got '{error.Text}' and '{help}'.");
        }

        Check(invalid);
        try
        {
            ApplicationLanguages.PrimaryLanguageOverride = "cs-CZ";
            ToolkitLocalization.InvalidateStringResources();
            Check("Zadejte platnou hodnotu.");
            if (editor.Text != "bad" || entry.ErrorText != invalid)
                throw new InvalidOperationException("Changing language replaced the rejected input or changed the model error.");

            model.ReportPriorityError(invalid);
            Check($"Zadejte platnou hodnotu.{Environment.NewLine}{invalid}");
            model.ReportPriorityError(null);
            Check("Zadejte platnou hodnotu.");

            ApplicationLanguages.PrimaryLanguageOverride = "en-US";
            ToolkitLocalization.StringResourceLoader = new TestStrings();
            Check("Check the input.");
            editor.Text = "0";
            Check("Minimum is 1.");
            editor.Text = "6";
            Check("Enter a number less than or equal to 5.");
            entry.CancelEdit();
            if (error.Visibility != Visibility.Collapsed || AutomationProperties.GetHelpText(editor) != entry.Description)
                throw new InvalidOperationException("Cancel did not restore the editor description.");
        }
        finally
        {
            ApplicationLanguages.PrimaryLanguageOverride = "en-US";
            ToolkitLocalization.StringResourceLoader = null;
            ToolkitLocalization.InvalidateStringResources();
        }

        Console.WriteLine("PASS Localized validation, editor help, model messages and malformed format fallback.");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ControlTemplate))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Grid))]
    private async Task VerifyRestoredRowHighlight(PropertyGrid grid)
    {
        var first = PropertyEntry.Text("first", "First", () => "A");
        var second = PropertyEntry.Text("second", "Second", () => "B");
        using var sheet = new PropertySheet { Groups = { new PropertyGroup("group") { Entries = { first, second } } } };
        grid.Properties = sheet;
        var firstRow = (PropertyGridRow)await WaitFor(grid, "Property_first");
        var secondRow = (PropertyGridRow)await WaitFor(grid, "Property_second");
        var template = (ControlTemplate)this.Resources["SelectionTemplate"];
        firstRow.Template = template;
        secondRow.Template = template;
        firstRow.ApplyTemplate();
        secondRow.ApplyTemplate();
        var layout = (Grid?)Find(firstRow, "PART_Layout");
        if (layout is null || !layout.ColumnDefinitions[0].Width.IsAbsolute)
            throw new InvalidOperationException("The row skipped layout without optional reset and error parts.");

        var firstMark = Find(firstRow, "SelectionMark") ?? throw new InvalidOperationException("Missing first row highlight.");
        var secondMark = Find(secondRow, "SelectionMark") ?? throw new InvalidOperationException("Missing second row highlight.");

        grid.SelectedProperty = first;
        var saved = grid.CaptureViewState();
        grid.SelectedProperty = second;
        if (firstMark.Opacity != 0 || secondMark.Opacity != 1)
            throw new InvalidOperationException("Selecting the second row did not update its visual state.");
        grid.RestoreViewState(saved);
        if (grid.SelectedProperty != first || firstMark.Opacity != 1 || secondMark.Opacity != 0)
            throw new InvalidOperationException("Restoring the first selection left the wrong row highlighted.");
        grid.RestoreViewState(new PropertySheetViewState());
        if (grid.SelectedProperty is not null || firstMark.Opacity != 0 || secondMark.Opacity != 0)
            throw new InvalidOperationException("Restoring an empty selection left a row highlighted.");
        Console.WriteLine("PASS Restored selection updates the highlight on existing rows.");

        var simple = new PropertyGrid { Template = (ControlTemplate)this.Resources["SimpleHeaderTemplate"] };
        simple.ApplyTemplate();
        simple.Measure(new Windows.Foundation.Size(500, 300));
        simple.Arrange(new Windows.Foundation.Rect(0, 0, 500, 300));
        simple.IsColumnHeaderVisible = false;
        Console.WriteLine("PASS A custom header can omit column definitions.");
    }

    private static async Task<FrameworkElement> WaitFor(FrameworkElement owner, string id, Func<FrameworkElement, bool>? ready = null)
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            await Task.Delay(30);
            owner.UpdateLayout();
            if (Find(owner, id) is { IsLoaded: true } element && (ready is null || ready(element)))
                return element;
        }

        throw new InvalidOperationException($"The expected state of {id} did not appear.");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    private static FrameworkElement? Find(DependencyObject parent, string id)
    {
        if (parent is FrameworkElement element && (element.Name == id || AutomationProperties.GetAutomationId(element) == id))
            return element;
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            if (Find(VisualTreeHelper.GetChild(parent, index), id) is { } editor)
                return editor;
        }

        return null;
    }

    private sealed partial class EmptySelection : List<object>, INotifyCollectionChanged
    {
        public int Observers { get; private set; }

        public event NotifyCollectionChangedEventHandler? CollectionChanged
        {
            add => this.Observers++;
            remove => this.Observers--;
        }
    }

    private sealed class TestStrings : IStringResourceLoader
    {
        public string? GetString(string catalogName, string key) => catalogName == "JPSoftworks.DesktopToolkit.PropertyGrid"
            ? key switch
            {
                "PropertyHeader" => "Setting",
                "General" => "Common settings",
                "FilterProperties" => "Find a setting",
                "ResetToDefault" => "Restore value",
                "MultipleValues" => "Different values",
                "NotSet" => "Unset",
                "InvalidValue" => "Check the input.",
                "NumberMinimum" => "Minimum is {0}.",
                "NumberMaximum" => "Invalid format {9}",
                _ => null
            }
            : null;
    }
}
