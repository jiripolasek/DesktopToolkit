// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;
using JPSoftworks.DesktopToolkit.PropertyEditing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls;

[TemplatePart(Name = "PART_Layout", Type = typeof(Grid))]
[TemplatePart(Name = "PART_BranchGuides", Type = typeof(Grid))]
[TemplatePart(Name = "PART_LabelPanel", Type = typeof(Grid))]
[TemplatePart(Name = "PART_Expand", Type = typeof(ButtonBase))]
[TemplatePart(Name = "PART_ExpandGlyph", Type = typeof(FontIcon))]
[TemplatePart(Name = "PART_Label", Type = typeof(TextBlock))]
[TemplatePart(Name = "PART_ExpandLabel", Type = typeof(TextBlock))]
[TemplatePart(Name = "PART_Error", Type = typeof(TextBlock))]
[TemplatePart(Name = "PART_Editor", Type = typeof(ContentControl))]
[TemplatePart(Name = "PART_Reset", Type = typeof(ButtonBase))]
public sealed partial class PropertyGridRow : Control
{
    private readonly PropertyEntry _entry;
    private readonly List<Action> _editorLabels = [];
    private readonly int _depth;
    private Action? _resetTooltip;
    private Grid? _layout;
    private Grid? _labelPanel;
    private ButtonBase? _expand;
    private FontIcon? _expandGlyph;
    private TextBlock? _label;
    private TextBlock? _expandLabel;
    private TextBlock? _error;
    private ButtonBase? _reset;
    private ContentControl? _host;
    private FrameworkElement? _editor;
    private bool _updating;
    private DataTemplate? _editorTemplate;
    private bool _readOnly;
    private bool _showPath;
    private bool _compact;
    private bool _selected;
    private bool _draft;
    private bool _applyingParentText;
    private bool _detached;
    private PropertyTextCommitMode _commitMode;
    private IDisposable? _gesture;

    private bool _filterActive;
    private double _labelWidth = 124;

    internal PropertyEntry Entry => this._entry;

    internal FrameworkElement HelpAnchor =>
        this._expand?.Visibility == Visibility.Visible ? this._expand : (FrameworkElement?)this._label ?? this;

    internal string AccessibleName => NamePath(this._entry, " ");

    private string DisplayText => this._entry.HasMixedValue ? WinUIResourceStrings.Get("MultipleValues") : this._entry.DisplayValue;

    internal bool IsDisclosureFocused => this._expand is { FocusState: not FocusState.Unfocused };

    internal bool IsRowActionFocused => this.IsDisclosureFocused
                                        || this.FocusState != FocusState.Unfocused
                                        || this._reset is { FocusState: not FocusState.Unfocused }
                                        || this._clear is { FocusState: not FocusState.Unfocused };

    internal PropertyGridRow(PropertyEntry entry)
    {
        this._entry = entry;
        for (var parent = entry.Parent; parent is not null; parent = parent.Parent)
        {
            this._depth++;
        }

        this.DefaultStyleKey = typeof(PropertyGridRow);
        AutomationProperties.SetAutomationId(this, $"Property_{entry.Id}");
        // The grid retains this row when sorting recycles its list container.
        this._entry.PropertyChanged += this.OnEntryChanged;
        this.Loaded += (_, _) =>
        {
            this.UpdateMetadata();
            this.SyncEditor();
        };
        ElementLifetime.OnDetached(this, this.EndGesture);
        this.AddHandler(PointerPressedEvent, new PointerEventHandler((_, _) => this.StartGesture()), true);
        this.AddHandler(PointerReleasedEvent, new PointerEventHandler((_, _) => this.EndGesture()), true);
        this.AddHandler(PointerCaptureLostEvent, new PointerEventHandler((_, _) => this.EndGesture()), true);
        this.AddHandler(
            PreviewKeyDownEvent, new KeyEventHandler((_, args) =>
            {
                if (args.Key is VirtualKey.Left or VirtualKey.Right or VirtualKey.Up or VirtualKey.Down or VirtualKey.Home
                    or VirtualKey.End)
                {
                    this.StartGesture();
                }
            }), false);
        this.AddHandler(KeyUpEvent, new KeyEventHandler((_, _) => this.EndGesture()), true);
        this.SizeChanged += (_, _) => this.UpdateColumns();
        this.AddHandler(KeyDownEvent, new KeyEventHandler(this.OnKeyDown), true);
    }

    private static string ChoiceLabel(PropertyChoice choice)
    {
        return choice.ResourceKey is { } key ? WinUIResourceStrings.Get(key) : choice.DisplayName;
    }

    private void AddEditorLabel(Action update)
    {
        update();
        this._editorLabels.Add(update);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBox))]
    internal void RefreshLanguage()
    {
        this._resetTooltip?.Invoke();
        foreach (var update in this._editorLabels)
        {
            update();
        }

        if ((this._draft || this._entry.HasEditError) && this._editor is TextBox input)
        {
            input.PlaceholderText = this.ScalarPlaceholder();
        }
        else
        {
            this.SyncEditor();
        }

        this.UpdateMetadata();
    }

    private static string NamePath(PropertyEntry entry, string separator)
    {
        return entry.Parent is { } parent ? NamePath(parent, separator) + separator + entry.DisplayName : entry.DisplayName;
    }

    internal void Configure(
        DataTemplate? template,
        bool readOnly,
        double labelWidth,
        bool filterActive,
        bool compact,
        PropertyTextCommitMode commitMode,
        bool showPath)
    {
        var changed = !ReferenceEquals(template, this._editorTemplate);
        this._editorTemplate = template;
        this._readOnly = readOnly;
        this._labelWidth = labelWidth;
        this._showPath = showPath;
        this._compact = compact;
        if (this._draft && (this._commitMode != commitMode || readOnly))
        {
            this.CancelDraft();
        }

        this._commitMode = commitMode;
        this._filterActive = filterActive;
        if (changed)
        {
            this.CreateEditor();
        }

        this.UpdateMetadata();
    }

    /// <inheritdoc />
    [WinRT.DynamicWindowsRuntimeCast(typeof(ButtonBase))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ContentControl))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(FontIcon))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Grid))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBlock))]
    protected override void OnApplyTemplate()
    {
        if (this._reset is not null)
        {
            this._reset.Click -= this.OnReset;
        }

        if (this._expand is not null)
        {
            this._expand.Click -= this.OnExpand;
        }

        if (this._labelPanel is not null)
        {
            this._labelPanel.SizeChanged -= this.OnGuideSizeChanged;
        }

        base.OnApplyTemplate();
        this._layout = this.GetTemplateChild("PART_Layout") as Grid;
        this._branchGrid = this.GetTemplateChild("PART_BranchGuides") as Grid;
        this._guideLayout = null;
        this._labelPanel = this.GetTemplateChild("PART_LabelPanel") as Grid;
        if (this._labelPanel is not null)
        {
            this._labelPanel.SizeChanged += this.OnGuideSizeChanged;
        }

        this._expand = this.GetTemplateChild("PART_Expand") as ButtonBase;
        this._expandGlyph = this.GetTemplateChild("PART_ExpandGlyph") as FontIcon;
        if (this._expand is not null)
        {
            this._expand.Click += this.OnExpand;
            AutomationProperties.SetAutomationId(this._expand, $"PropertyExpand_{this._entry.Id}");
        }

        this._label = this.GetTemplateChild("PART_Label") as TextBlock;
        this._expandLabel = this.GetTemplateChild("PART_ExpandLabel") as TextBlock;
        if (this._label is not null)
        {
            AutomationProperties.SetAutomationId(this._label, $"PropertyLabel_{this._entry.Id}");
        }

        if (this._expandLabel is not null)
        {
            AutomationProperties.SetAutomationId(this._expandLabel, $"PropertyExpandLabel_{this._entry.Id}");
        }

        this._error = this.GetTemplateChild("PART_Error") as TextBlock;
        this._host = this.GetTemplateChild("PART_Editor") as ContentControl;
        this._reset = this.GetTemplateChild("PART_Reset") as ButtonBase;
        this._resetTooltip = PropertyGrid.DefaultLabel(this._reset, ToolTipService.ToolTipProperty, "ResetToDefault");
        this._resetTooltip?.Invoke();
        if (this._reset is not null)
        {
            this._reset.Click += this.OnReset;
            AutomationProperties.SetAutomationId(this._reset, $"PropertyReset_{this._entry.Id}");
        }

        this.CreateEditor();
        this.UpdateMetadata();
        this.UpdateSelectionState();
    }

    internal void SetSelected(bool selected)
    {
        if (this._selected != selected)
        {
            this._selected = selected;
            this.UpdateSelectionState();
        }
    }

    private void UpdateSelectionState()
    {
        VisualStateManager.GoToState(this, this._selected ? "Selected" : "Unselected", false);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(NumberBox))]
    internal void DetachEditor()
    {
        this._entry.PropertyChanged -= this.OnEntryChanged;
        this._detached = true;
        this._draft = false;
        if (this._editor is NumberBox number)
        {
            // A queued GotFocus can open the compact popup after the row loses its XamlRoot.
            number.SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Hidden;
        }

        this.EndGesture();
    }

    private void StartGesture()
    {
        if (!this._detached && (this._editorTemplate is not null || this._entry.EditorKind == PropertyEditorKind.Numeric))
        {
            this._gesture ??= this._entry.BeginEdit();
        }
    }

    private void EndGesture()
    {
        var edit = this._gesture;
        this._gesture = null;
        edit?.Dispose();
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Control))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(UIElement))]
    internal bool FocusEditor()
    {
        if (this._host is { IsEnabled: true } host)
        {
            if (this._editor is Control control && control.Focus(FocusState.Keyboard))
            {
                return true;
            }

            if (FocusManager.FindFirstFocusableElement(host) is UIElement target && target.Focus(FocusState.Keyboard))
            {
                return true;
            }
        }

        return this.FocusDisclosure() || (this.IsTabStop && this.Focus(FocusState.Keyboard));
    }

    internal bool FocusDisclosure()
    {
        return this._expand is { Visibility: Visibility.Visible } expand && expand.Focus(FocusState.Keyboard);
    }

    private void CancelDraft()
    {
        this._draft = false;
        this._entry.CancelEdit();
        this.SyncEditor();
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBox))]
    private void CommitDraft()
    {
        if (!this._draft || this._detached || this._editor is not TextBox text)
        {
            return;
        }

        if (this._entry.IsReadOnly || !this._entry.IsEnabled || this._readOnly)
        {
            this.CancelDraft();
            return;
        }

        this._draft = !this._entry.TrySetText(text.Text);
        if (!this._draft)
        {
            this.SyncEditor();
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBlock))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBox))]
    private void OnEntryChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(PropertyEntry.EditorKind))
        {
            this._draft = false;
            this.CreateEditor();
        }
        else if (args.PropertyName == nameof(PropertyEntry.Value) && !this._applyingParentText)
        {
            this._draft = false;
            this.SyncEditor();
        }
        else if (args.PropertyName == nameof(PropertyEntry.DisplayValue) && this._editor is TextBlock summary)
        {
            summary.Text = this.DisplayText;
        }
        else if (args.PropertyName == nameof(PropertyEntry.DisplayValue)
                 && this._editor is TextBox
                 && this._entry.Children.Count > 0
                 && !this._applyingParentText
                 && !this._draft
                 && !this._entry.HasEditError)
        {
            this.SyncEditor();
        }

        if (this._draft && (this._entry.IsReadOnly || !this._entry.IsEnabled))
        {
            this.CancelDraft();
        }

        this.UpdateMetadata();
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBox))]
    private void CreateEditor()
    {
        if (this._host is null)
        {
            return;
        }

        this._host.Content = null;
        this._editorLabels.Clear();
        this._host.ContentTemplate = this._editorTemplate;
        this._clear = null;
        this._editor = null;
        var displayText = this._editorTemplate is null && this._entry.EditorKind == PropertyEditorKind.ReadOnly;
        VisualStateManager.GoToState(this, displayText ? "DisplayText" : "ValueEditor", false);
        if (this._editorTemplate is not null)
        {
            this._host.Content = this._entry;
            this.UpdateMetadata();
            return;
        }

        switch (this._entry.EditorKind)
        {
            case PropertyEditorKind.Numeric:
            case PropertyEditorKind.Text:
                var text = new TextBox { MinWidth = 0, FontSize = 13 };
                text.TextChanging += (_, args) =>
                {
                    if (!args.IsContentChanging || !this.CanEditScalar(text))
                    {
                        return;
                    }

                    if (this._commitMode == PropertyTextCommitMode.Immediate)
                    {
                        this._applyingParentText = this._entry.Children.Count > 0;
                        try
                        {
                            this._entry.TrySetText(text.Text);
                        }
                        finally
                        {
                            this._applyingParentText = false;
                        }
                    }
                    else
                    {
                        this._draft = this._entry.HasMixedValue || text.Text != this._entry.TextValue || this._entry.HasEditError;
                    }
                };
                text.LostFocus += (_, _) =>
                {
                    if (this._detached || !ReferenceEquals(this._editor, text))
                    {
                        return;
                    }

                    this.CommitDraft();
                    if (this._entry.Children.Count > 0 && !this._entry.HasEditError)
                    {
                        this.SyncEditor();
                    }
                };
                this._editor = text;
                break;
            case PropertyEditorKind.Flags:
                this._editor = this.CreateFlagsEditor();
                break;
            case PropertyEditorKind.Number:
                var number = new NumberBox
                {
                    MinWidth = 0,
                    FontSize = 13,
                    SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
                    Minimum = Math.Max(double.MinValue, this._entry.Minimum),
                    Maximum = Math.Min(double.MaxValue, this._entry.Maximum),
                    SmallChange = this._entry.SmallChange,
                };
                number.ValueChanged += (_, args) =>
                {
                    if (!this._updating && !this._detached && ReferenceEquals(number, this._editor))
                    {
                        this._entry.TrySetValue(args.NewValue);
                    }
                };
                this._editor = number;
                break;
            case PropertyEditorKind.Boolean when this._entry.IsMultipleSelection:
                var check = new CheckBox { MinWidth = 0 };
                check.Click += (_, _) =>
                {
                    if (!this._updating && check.IsChecked is bool value)
                    {
                        this._entry.TrySetValue(value);
                    }
                };
                this._editor = check;
                break;
            case PropertyEditorKind.Boolean:
                var toggle = new ToggleSwitch { MinWidth = 0, OnContent = string.Empty, OffContent = string.Empty };
                toggle.Toggled += (_, _) =>
                {
                    if (!this._updating)
                    {
                        this._entry.TrySetValue(toggle.IsOn);
                    }
                };
                this._editor = toggle;
                break;
            case PropertyEditorKind.Choice:
                var choice = new ComboBox { MinWidth = 0, FontSize = 13, HorizontalAlignment = HorizontalAlignment.Stretch };
                for (var index = 0; index < this._entry.Choices.Count; index++)
                {
                    var option = this._entry.Choices[index];
                    var item = new ComboBoxItem { Content = option.DisplayName, Tag = option };
                    if (option.ResourceKey is not null)
                    {
                        this.AddEditorLabel(() => item.Content = ChoiceLabel(option));
                    }

                    AutomationProperties.SetAutomationId(item, $"PropertyChoice_{this._entry.Id}_{index}");
                    choice.Items.Add(item);
                }

                choice.SelectionChanged += (_, _) =>
                {
                    if (!this._updating
                        && !this._detached
                        && ReferenceEquals(choice, this._editor)
                        && choice.SelectedItem is ComboBoxItem { Tag: PropertyChoice option })
                    {
                        this._entry.TrySetValue(option.Value);
                    }
                };
                this._editor = choice;
                break;
            case PropertyEditorKind.Date:
                var date = new CalendarDatePicker { MinWidth = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
                date.DateChanged += (_, _) =>
                {
                    if (!this._updating)
                    {
                        this._entry.TrySetValue(date.Date);
                    }
                };
                this._editor = date;
                break;
            default:
                this._editor = new TextBlock
                {
                    FontSize = 13,
                    TextWrapping = TextWrapping.Wrap,
                    IsTextSelectionEnabled = true,
                    VerticalAlignment = VerticalAlignment.Center
                };
                break;
        }

        AutomationProperties.SetAutomationId(this._editor, $"PropertyEditor_{this._entry.Id}");
        this._host.Content
            = this._editor is TextBox input && (this._entry.EditorKind == PropertyEditorKind.Numeric || this._entry.AllowsNull)
                ? this.WrapScalarEditor(input)
                : this._editor;
        this.SyncEditor();
        this.UpdateMetadata();
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(CalendarDatePicker))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ComboBox))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(DropDownButton))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(CheckBox))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(NumberBox))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBlock))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBox))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ToggleSwitch))]
    private void SyncEditor()
    {
        this._updating = true;
        try
        {
            if (this._editor is not null && (this._entry.AllowsNull || this._entry.IsMultipleSelection))
            {
                var status = this.ScalarPlaceholder();
                AutomationProperties.SetItemStatus(this._editor, status);
            }

            switch (this._editor)
            {
                case TextBox text:
                    text.PlaceholderText = this.ScalarPlaceholder();
                    var value = this._entry.HasMixedValue ? string.Empty : this._entry.TextValue;
                    if (text.Text != value)
                    {
                        text.Text = value;
                    }

                    break;
                case DropDownButton flags when this._entry.EditorKind == PropertyEditorKind.Flags:
                    this.SyncFlagsEditor(flags);
                    break;
                case NumberBox number:
                    number.PlaceholderText = this._entry.HasMixedValue ? this.DisplayText : string.Empty;
                    number.Value = this._entry.NumberValue;
                    break;
                case CheckBox check:
                    check.IsChecked = this._entry.HasMixedValue ? null : this._entry.BooleanValue;
                    check.Content = this._entry.HasMixedValue ? this.DisplayText : null;
                    break;
                case ToggleSwitch toggle: toggle.IsOn = this._entry.BooleanValue; break;
                case ComboBox choice:
                    choice.PlaceholderText = this._entry.HasMixedValue ? this.DisplayText : string.Empty;
                    choice.SelectedItem = this._entry.HasMixedValue
                        ? null
                        : choice.Items.OfType<ComboBoxItem>().FirstOrDefault(item =>
                            item.Tag is PropertyChoice option && Equals(option.Value, this._entry.Value));
                    break;
                case CalendarDatePicker date:
                    if (this._entry.HasMixedValue)
                    {
                        date.PlaceholderText = this.DisplayText;
                    }
                    else
                    {
                        date.ClearValue(CalendarDatePicker.PlaceholderTextProperty);
                    }

                    date.Date = this._entry.DateValue;
                    break;
                case TextBlock text: text.Text = this.DisplayText; break;
            }
        }
        finally
        {
            this._updating = false;
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBlock))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBox))]
    private void UpdateMetadata()
    {
        var canExpand = this._expand is not null && this._entry.Children.Count > 0 && !this._filterActive;
        if (this._expand is not null)
        {
            this._expand.Visibility = canExpand ? Visibility.Visible : Visibility.Collapsed;
            if (canExpand)
            {
                AutomationProperties.SetName(
                    this._expand, WinUIResourceStrings.FormatDefault(this._entry.IsExpanded ? "Collapse" : "Expand", this.AccessibleName));
                if (this._expandGlyph is not null)
                {
                    this._expandGlyph.Glyph = this._entry.IsExpanded ? "\uE70D" : "\uE76C";
                }
            }
        }

        var label = canExpand ? this._expandLabel ?? this._label : this._label;
        if (this._label is not null && this._expandLabel is not null)
        {
            this._label.Visibility = canExpand ? Visibility.Collapsed : Visibility.Visible;
        }

        if (label is not null)
        {
            label.Text = this._showPath ? NamePath(this._entry, " > ") : this._entry.DisplayName;
            ToolTipService.SetToolTip(
                canExpand ? this._expand! : label,
                string.IsNullOrEmpty(this._entry.Description) ? this._entry.DisplayName : this._entry.Description);
        }

        var errorText = this._entry.GetErrorText(WinUIResourceStrings.FormatDefault);
        if (this._error is not null)
        {
            this._error.Text = errorText;
            this._error.Visibility = this._entry.HasErrors ? Visibility.Visible : Visibility.Collapsed;
            AutomationProperties.SetAutomationId(this._error, $"PropertyError_{this._entry.Id}");
        }

        var editable = !this._readOnly && !this._entry.IsReadOnly && this._entry.IsEnabled;
        if (this._host is not null)
        {
            this._host.IsEnabled = this._entry.IsEnabled && (this._editor is TextBox or TextBlock || editable);
        }

        if (this._editor is TextBox text)
        {
            text.IsReadOnly = !editable;
            this.UpdateScalarActions(editable);
        }

        if (this._editor is not null)
        {
            AutomationProperties.SetName(this._editor, this.AccessibleName);
            AutomationProperties.SetHelpText(this._editor, this._entry.HasErrors ? errorText : this._entry.Description);
            AutomationProperties.SetLabeledBy(this._editor, this._depth == 0 ? label : null);
        }

        if (this._reset is not null)
        {
            this._reset.Visibility = this._entry.SupportsReset ? Visibility.Visible : Visibility.Collapsed;
            this._reset.IsEnabled = editable && this._entry.CanReset;
            this._reset.Opacity = this._reset.IsEnabled ? 1 : 0;
            AutomationProperties.SetName(this._reset, WinUIResourceStrings.FormatDefault("ResetProperty", this._entry.DisplayName));
        }

        VisualStateManager.GoToState(this, this._compact ? "Compact" : "Standard", false);
        VisualStateManager.GoToState(this, this._depth == 0 ? "TopLevel" : "Nested", false);
        VisualStateManager.GoToState(this, this._entry.IsExpanded ? "Expanded" : "Collapsed", false);
        this.IsTabStop = !canExpand && (this._editor is TextBlock || this._host?.IsEnabled == false);
        if (this.IsTabStop)
        {
            AutomationProperties.SetName(this, this.AccessibleName);
            AutomationProperties.SetItemStatus(this, this.DisplayText);
        }

        this.UpdateColumns();
    }

    private void UpdateColumns()
    {
        if (this._layout?.ColumnDefinitions.Count != 3 || this._label is null || this._host is null)
        {
            return;
        }

        var stacked = this.ActualWidth < 300;
        VisualStateManager.GoToState(this, stacked ? "Stacked" : "SideBySide", false);
        var indent = this._depth * LevelIndent;
        var gutter = this._labelPanel?.ColumnDefinitions.FirstOrDefault()?.Width ?? GridLength.Auto;
        var labelStart = indent + (gutter.IsAbsolute ? gutter.Value : 0);
        var columnWidth = stacked
            ? Math.Max(0, labelStart - this._layout.ColumnSpacing)
            : PropertyGrid.EffectiveLabelWidth(this.ActualWidth, this._labelWidth);
        this._layout.ColumnDefinitions[0].Width = new GridLength(columnWidth);
        var labelContainer = (FrameworkElement?)this._labelPanel ?? this._label;
        Grid.SetColumnSpan(labelContainer, stacked ? 3 : 1);
        Grid.SetRow(this._host, stacked ? 1 : 0);
        if (this._reset is not null)
        {
            Grid.SetRow(this._reset, stacked ? 1 : 0);
        }

        if (this._error is not null)
        {
            Grid.SetRow(this._error, stacked ? 2 : 1);
        }

        labelContainer.Margin = new Thickness(indent, 0, stacked ? 0 : 8, stacked ? 4 : 0);
        this.UpdateBranchGuides();
    }

    private void OnReset(object sender, RoutedEventArgs args)
    {
        var hadKeyboardFocus = this._reset?.FocusState == FocusState.Keyboard;
        this._entry.Reset();
        if (hadKeyboardFocus && this.IsLoaded && this._reset is { IsEnabled: false })
        {
            this.FocusEditor();
        }
    }

    private void OnExpand(object sender, RoutedEventArgs args)
    {
        this._entry.IsExpanded = !this._entry.IsExpanded;
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.Key == VirtualKey.Escape && (this._draft || this._entry.HasEditError))
        {
            this.CancelDraft();
            args.Handled = true;
        }
        else if (args.Key == VirtualKey.Enter && this._draft)
        {
            this.CommitDraft();
            args.Handled = true;
        }
    }
}
