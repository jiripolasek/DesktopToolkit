// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Runtime.InteropServices;
using Microsoft.UI.Content;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class Omnibox
{
    /// <summary>Identifies the <see cref="IsWindowedEditorEnabled"/> dependency property.</summary>
    public static readonly DependencyProperty IsWindowedEditorEnabledProperty = DependencyProperty.Register(
        nameof(IsWindowedEditorEnabled), typeof(bool), typeof(Omnibox),
        new PropertyMetadata(false, (sender, _) => ((Omnibox)sender).OnEditorPresentationChanged()));

    /// <summary>Identifies the <see cref="LeadingIconSource"/> dependency property.</summary>
    public static readonly DependencyProperty LeadingIconSourceProperty = DependencyProperty.Register(
        nameof(LeadingIconSource), typeof(IconSource), typeof(Omnibox),
        new PropertyMetadata(null, (sender, _) => ((Omnibox)sender).UpdateLeadingIcons()));

    /// <summary>Identifies the <see cref="ScopeButtonStyle"/> dependency property.</summary>
    public static readonly DependencyProperty ScopeButtonStyleProperty = DependencyProperty.Register(
        nameof(ScopeButtonStyle), typeof(Style), typeof(Omnibox), new PropertyMetadata(null));

    /// <summary>Identifies the <see cref="IsEditTargetExpanded"/> dependency property.</summary>
    public static readonly DependencyProperty IsEditTargetExpandedProperty = DependencyProperty.Register(
        nameof(IsEditTargetExpanded), typeof(bool), typeof(Omnibox),
        new PropertyMetadata(false, (sender, _) => ((Omnibox)sender).UpdateEditTarget()));

    private static readonly DependencyProperty EditorPopupProperty = DependencyProperty.RegisterAttached(
        "EditorPopup", typeof(Popup), typeof(Omnibox), new PropertyMetadata(null));

    private Grid? _addressRow;
    private Grid? _editorSlot;
    private FrameworkElement? _editorAccessories;
    private UIElement? _displayFrame;
    private ContentPresenter? _trailingPresenter;
    private Popup? _editorPopup;
    private long _popupLanguageToken;
    private long _popupDirectionToken;
    private Border? _suggestionPanel;
    private TextBox? _input;
    private UIElement? _editorLabel;
    private Thickness _inputMargin;
    private ContentPresenter? _displayIcon;
    private ContentPresenter? _editorIcon;
    private ButtonBase? _clearButton;
    private MenuFlyout? _displayMenu;
    private MenuFlyoutItem? _copyCommand;
    private MenuFlyoutItem? _editCommand;
    private Action? _detachInputLayout;
    private OmniboxEditorResources? _presentationResources;
    private OmniboxSuggestionTemplateSelector? _richSelector;
    private KeyboardAccelerator? _rowActionsAccelerator;
    private KeyboardAccelerator? _contextKeyAccelerator;
    private bool _windowedTemplateApplied;
    private object? _editContent;
    private double _editWidth;
    private bool _editTargetExpanded;
    private bool _trailingInPopup;

    private Grid? _inputRow;
    private Border? _inputChrome;

    /// <summary>Gets or sets whether to show the display-mode editor in a windowed popup.</summary>
    public bool IsWindowedEditorEnabled
    {
        get => (bool)this.GetValue(IsWindowedEditorEnabledProperty);
        set => this.SetValue(IsWindowedEditorEnabledProperty, value);
    }

    /// <summary>Gets or sets the leading icon visible beside the committed text and draft.</summary>
    public IconSource? LeadingIconSource
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(IconSource))]
        get => (IconSource?)this.GetValue(LeadingIconSourceProperty);
        set => this.SetValue(LeadingIconSourceProperty, value);
    }

    /// <summary>Gets or sets the style of the button that displays and clears the active scope.</summary>
    public Style? ScopeButtonStyle
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
        get => (Style?)this.GetValue(ScopeButtonStyleProperty);
        set => this.SetValue(ScopeButtonStyleProperty, value);
    }

    /// <summary>Gets or sets whether empty space in the display row acts as the edit button.</summary>
    public bool IsEditTargetExpanded
    {
        get => (bool)this.GetValue(IsEditTargetExpandedProperty);
        set => this.SetValue(IsEditTargetExpandedProperty, value);
    }

    private bool UseWindowedPresentation =>
        this.IsDisplayModeEnabled
        && this.IsWindowedEditorEnabled
        && this._editorSlot is { } slot
        && this._editorHost is { } host
        && (ReferenceEquals(this._editorPopup?.Child, host) || slot.Children.Contains(host));

    [WinRT.DynamicWindowsRuntimeCast(typeof(Grid))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(UIElement))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ContentPresenter))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ButtonBase))]
    private void ConnectPresentation()
    {
        this._addressRow = this.GetTemplateChild("PART_AddressRow") as Grid;
        this._editorSlot = this.GetTemplateChild("PART_EditorSlot") as Grid;
        this._editorAccessories = this.GetTemplateChild("PART_EditorAccessories") as FrameworkElement;
        this._displayFrame = this.GetTemplateChild("PART_DisplayFrame") as UIElement;
        this._trailingPresenter = this.GetTemplateChild("PART_TrailingPresenter") as ContentPresenter;
        this._displayIcon = this.GetTemplateChild("PART_DisplayIcon") as ContentPresenter;
        this._editorIcon = this.GetTemplateChild("PART_EditorIcon") as ContentPresenter;
        this._clearButton = this.GetTemplateChild("PART_ClearButton") as ButtonBase;
        if (this._editorHost is { } host)
        {
            host.Tag = this;
        }

        if (this._clearButton is { } clear)
        {
            clear.Click += this.OnClearClick;
        }

        if (this._scopeButton is { } scope)
        {
            scope.SizeChanged += this.OnAccessorySizeChanged;
        }

        if ((this._addressRow ?? this._editorSlot) is { } row)
        {
            row.SizeChanged += this.OnEditorSlotSizeChanged;
        }

        if (this._trailingPresenter is { } trailing)
        {
            trailing.SizeChanged += this.OnAccessorySizeChanged;
        }

        if (this._displayHost is { ContextFlyout: null } display)
        {
            this._copyCommand = new MenuFlyoutItem { Icon = new SymbolIcon(Symbol.Copy) };
            this._copyCommand.Click += this.OnCopyClick;
            this._editCommand = new MenuFlyoutItem { Icon = new SymbolIcon(Symbol.Edit) };
            this._editCommand.Click += this.OnEditClick;
            this._displayMenu = new MenuFlyout { Items = { this._copyCommand, this._editCommand } };
            display.ContextFlyout = this._displayMenu;
        }

        if (this._editor is { } editor)
        {
            this._rowActionsAccelerator
                = new KeyboardAccelerator { Key = VirtualKey.F10, Modifiers = VirtualKeyModifiers.Shift, ScopeOwner = editor };
            this._contextKeyAccelerator = new KeyboardAccelerator { Key = VirtualKey.Application, ScopeOwner = editor };
            this._rowActionsAccelerator.Invoked += this.OnActionAccelerator;
            this._contextKeyAccelerator.Invoked += this.OnActionAccelerator;
            editor.KeyboardAccelerators.Add(this._rowActionsAccelerator);
            editor.KeyboardAccelerators.Add(this._contextKeyAccelerator);
        }

        this.ApplyEditorPresentation();
        this.UpdateLeadingIcons();
        if (this._editButton is { } editButton)
        {
            this._editWidth = editButton.Width;
            this._editContent = editButton.Content;
            this.UpdateEditTarget();
        }
    }

    private void DisconnectPresentation()
    {
        this.CloseSuggestionActions();
        this._detachInputLayout?.Invoke();
        this.CloseEditorPopup();
        if ((this._addressRow ?? this._editorSlot) is { } row)
        {
            row.SizeChanged -= this.OnEditorSlotSizeChanged;
        }

        if (this._trailingPresenter is { } trailing)
        {
            trailing.SizeChanged -= this.OnAccessorySizeChanged;
        }

        if (this._clearButton is { } clear)
        {
            clear.Click -= this.OnClearClick;
        }

        if (this._scopeButton is { } scope)
        {
            scope.SizeChanged -= this.OnAccessorySizeChanged;
        }

        if (this._displayHost is { } display && ReferenceEquals(display.ContextFlyout, this._displayMenu))
        {
            display.ContextFlyout = null;
        }

        if (this._copyCommand is { } copy)
        {
            copy.Click -= this.OnCopyClick;
        }

        if (this._editCommand is { } edit)
        {
            edit.Click -= this.OnEditClick;
        }

        if (this._editor is { } editor && this._rowActionsAccelerator is { } shortcut && this._contextKeyAccelerator is { } context)
        {
            shortcut.Invoked -= this.OnActionAccelerator;
            context.Invoked -= this.OnActionAccelerator;
            editor.KeyboardAccelerators.Remove(shortcut);
            editor.KeyboardAccelerators.Remove(context);
        }
    }

    private void OnEditorPresentationChanged()
    {
        this.ResetEditor(restoreFocus: false);
        this.ApplyEditorPresentation();
        this.UpdateLeadingIcons();
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ControlTemplate))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
    private void ApplyEditorPresentation()
    {
        if (this._editor is not { } editor)
        {
            return;
        }

        this._detachInputLayout?.Invoke();
        this._presentationResources ??= new OmniboxEditorResources();
        this._richSelector = new OmniboxSuggestionTemplateSelector
        {
            Result = (DataTemplate)this._presentationResources["OmniboxSuggestionResultTemplate"],
            PreviewHeader = (DataTemplate)this._presentationResources["OmniboxSuggestionPreviewHeaderTemplate"],
            Override = this.SuggestionItemTemplate,
        };
        editor.ItemTemplateSelector = this._richSelector;
        if (this.UseWindowedPresentation)
        {
            this._windowedTemplateApplied = true;
            editor.Template = (ControlTemplate)this._presentationResources["OmniboxSuggestionEditorTemplate"];
            editor.ItemContainerStyle = (Style)this._presentationResources["OmniboxSuggestionItemStyle"];
            this.UpdateSuggestionHint();
            AutomationProperties.SetAutomationId(editor, "OmniboxEditor");
        }
        else if (this._windowedTemplateApplied)
        {
            this._windowedTemplateApplied = false;
            editor.ClearValue(TemplateProperty);
            editor.ClearValue(ItemsControl.ItemContainerStyleProperty);
            editor.Description = null;
            AutomationProperties.SetAutomationId(editor, "OmniboxInput");
            if (this._editorAccessories is { } accessories)
            {
                accessories.ClearValue(HeightProperty);
                accessories.ClearValue(VerticalAlignmentProperty);
            }
        }
    }

    private void OnCopyClick(object sender, RoutedEventArgs args)
    {
        var data = new DataPackage();
        data.SetText(this.Text);
        try
        {
            Clipboard.SetContent(data);
        }
        catch (COMException error)
        {
            this.InteractionFailed?.Invoke(this, error);
        }
    }

    private void UpdateEditTarget()
    {
        if (this._editButton is not { } edit || this._editorSlot is null || !this.IsEditTargetExpanded && !this._editTargetExpanded)
        {
            return;
        }

        var expanded = this.IsEditTargetExpanded;
        this._editTargetExpanded = expanded;
        edit.Width = expanded ? double.NaN : this._editWidth;
        edit.Content = expanded ? null : this._editContent;
        Grid.SetColumn(edit, expanded ? 0 : 2);
        Grid.SetColumnSpan(edit, expanded ? 3 : 1);
        Canvas.SetZIndex(edit, expanded ? -1 : 0);
        edit.HorizontalAlignment = HorizontalAlignment.Stretch;
    }

    private void OnClearClick(object sender, RoutedEventArgs args)
    {
        if (this._input is { } input)
        {
            input.Focus(FocusState.Keyboard);
            input.Text = string.Empty;
        }
    }

    private void UpdateContextLabels()
    {
        if (this._copyCommand is { } copy)
        {
            copy.Text = this.Strings.CopyText;
        }

        if (this._editCommand is { } edit)
        {
            edit.Text = this.Strings.EditText;
        }

        if (this._clearButton is { } clear)
        {
            NavigationVisuals.SetButtonLabel(clear, this.Strings.ClearText);
        }

        if (this._richSelector is { } selector)
        {
            selector.Override = this.SuggestionItemTemplate;
        }
    }

    private void UpdateLeadingIcons()
    {
        if (this._displayIcon is { } display)
        {
            display.Content = this.CreateLeadingIcon();
            display.Visibility = display.Content is null ? Visibility.Collapsed : Visibility.Visible;
        }

        if (this._editorIcon is { } editor)
        {
            var width = this.UseWindowedPresentation ? this._presentationResources!.IconWidth : 16;
            editor.Content = this.CreateLeadingIcon(width);
            if (this._editorAccessories is not null)
            {
                editor.Margin = new Thickness(this.UseWindowedPresentation ? this._presentationResources!.IconInset : 16, 0, 0, 0);
            }
        }

        this.UpdateEditorAccessories();
    }

    private IconSourceElement? CreateLeadingIcon(double width = 16)
    {
        return this.LeadingIconSource is { } icon ? new IconSourceElement { IconSource = icon, Width = width, Height = width } : null;
    }

    private void UpdateEditorAccessories()
    {
        var windowed = this.UseWindowedPresentation;
        var hasScope = this._activeScope is not null;
        var showIcon = !hasScope && this._editorIcon?.Content is not null;
        var accessoryWidth = this._trailingInPopup ? this._trailingPresenter?.ActualWidth ?? 0 : 0;
        if (this._editorIcon is { } icon)
        {
            icon.Visibility = showIcon ? Visibility.Visible : Visibility.Collapsed;
        }

        if (this._clearButton is { } clear)
        {
            clear.Visibility = windowed && this.InputText.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            clear.Margin = new Thickness(0, 2, accessoryWidth + (this._editor?.QueryIcon is null ? 0 : 32), 2);
        }

        if (this._input is { } input)
        {
            input.ClearValue(PaddingProperty);
            var padding = input.Padding;
            var inset = padding.Left;
            if (hasScope && this._scopeButton is { ActualWidth: > 0 } scope)
            {
                inset = scope.Margin.Left + scope.ActualWidth + 7;
            }
            else if (showIcon)
            {
                inset = windowed ? this._presentationResources!.TextInset : 42;
            }

            if (windowed && (hasScope || showIcon))
            {
                inset = Math.Max(0, inset - input.BorderThickness.Left);
            }

            var right = this._clearButton?.Visibility == Visibility.Visible ? padding.Right + 32 : padding.Right;
            input.Padding = new Thickness(inset, padding.Top, right, padding.Bottom);
            input.Margin = new Thickness(
                this._inputMargin.Left, this._inputMargin.Top, this._inputMargin.Right + accessoryWidth, this._inputMargin.Bottom);
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(DependencyObject))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ButtonBase))]
    private static bool IsDisplayBackground(object sender, object source)
    {
        for (var node = source as DependencyObject; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (node is ButtonBase)
            {
                return false;
            }

            if (ReferenceEquals(node, sender))
            {
                return true;
            }
        }

        return false;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Panel))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Popup))]
    private void UpdateWindowedPresentation()
    {
        if (!this.UseWindowedPresentation
            || this._editorSlot is not { } slot
            || this._editorHost is not { } host
            || this.XamlRoot is not { Content: { } content } root)
        {
            this.CloseEditorPopup();
            return;
        }

        var popup = content.GetValue(EditorPopupProperty) as Popup;
        if (this._editorPopup is not null && !ReferenceEquals(this._editorPopup, popup))
        {
            this.CloseEditorPopup();
        }

        if (!this.IsEditing)
        {
            this.SuspendEditorPopup();
            return;
        }

        if (popup is null)
        {
            popup = new Popup { ShouldConstrainToRootBounds = false };
            if (content is Panel panel)
            {
                panel.Children.Add(popup);
            }
            else
            {
                popup.XamlRoot = root;
            }

            content.SetValue(EditorPopupProperty, popup);
        }

        if (popup.Child is FrameworkElement { Tag: Omnibox owner } && !ReferenceEquals(owner, this))
        {
            owner.ResetEditor(restoreFocus: false);
            owner.CloseEditorPopup();
        }

        if (!ReferenceEquals(popup.Child, host))
        {
            slot.Children.Remove(host);
            popup.Child = host;
            popup.PlacementTarget = this._addressRow ?? slot;
            popup.ActualPlacementChanged += this.OnPopupPlacementChanged;
            this._editorPopup = popup;
            this.ActualThemeChanged += this.OnPopupThemeChanged;
            this._popupLanguageToken = this.RegisterPropertyChangedCallback(LanguageProperty, this.OnPopupContextChanged);
            this._popupDirectionToken = this.RegisterPropertyChangedCallback(FlowDirectionProperty, this.OnPopupContextChanged);
        }

        this.UpdatePopupContext();
        this.MoveTrailingContentToPopup();
        this.UpdatePopupPlacement();
        popup.IsOpen = true;
    }

    private void OnPopupThemeChanged(FrameworkElement sender, object args)
    {
        this.UpdatePopupContext();
    }

    private void OnPopupContextChanged(DependencyObject sender, DependencyProperty property)
    {
        this.UpdatePopupContext();
    }

    private void UpdatePopupContext()
    {
        if (this._editorPopup is { } popup)
        {
            popup.RequestedTheme = this.ActualTheme;
            popup.FlowDirection = this.FlowDirection;
            popup.Language = this.Language;
        }
    }

    private void SuspendEditorPopup()
    {
        if (this._editorPopup is { } popup)
        {
            popup.IsOpen = false;
        }

        this.RestoreTrailingContent();
    }

    private void CloseEditorPopup()
    {
        var popup = this._editorPopup;
        this._editorPopup = null;
        if (popup is null)
        {
            return;
        }

        this.ActualThemeChanged -= this.OnPopupThemeChanged;
        this.UnregisterPropertyChangedCallback(LanguageProperty, this._popupLanguageToken);
        this.UnregisterPropertyChangedCallback(FlowDirectionProperty, this._popupDirectionToken);
        popup.ActualPlacementChanged -= this.OnPopupPlacementChanged;
        popup.IsOpen = false;
        this.RestoreTrailingContent();
        popup.Child = null;
        popup.PlacementTarget = null;
        if (this._editorHost is { } host && this._editorSlot is { } slot)
        {
            host.ClearValue(WidthProperty);
            slot.Children.Add(host);
        }
    }

    private void OnEditorSlotSizeChanged(object sender, SizeChangedEventArgs args)
    {
        this.UpdatePopupPlacement();
    }

    private void OnAccessorySizeChanged(object sender, SizeChangedEventArgs args)
    {
        this.UpdateEditorAccessories();
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Panel))]
    private void MoveTrailingContentToPopup()
    {
        if (this._trailingInPopup
            || this._addressRow is not { } address
            || this._editorHost is not Panel editor
            || this._trailingPresenter is not { } trailing
            || !address.Children.Contains(trailing))
        {
            return;
        }

        address.Children.Remove(trailing);
        this._trailingInPopup = true;
        Grid.SetColumn(trailing, 0);
        trailing.HorizontalAlignment = HorizontalAlignment.Right;
        editor.Children.Add(trailing);
        this.UpdateEditorAccessories();
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Panel))]
    private void RestoreTrailingContent()
    {
        if (!this._trailingInPopup
            || this._addressRow is not { } address
            || this._editorHost is not Panel editor
            || this._trailingPresenter is not { } trailing)
        {
            return;
        }

        editor.Children.Remove(trailing);
        this._trailingInPopup = false;
        Grid.SetColumn(trailing, 1);
        trailing.HorizontalAlignment = HorizontalAlignment.Stretch;
        trailing.VerticalAlignment = VerticalAlignment.Center;
        trailing.MinHeight = 0;
        address.Children.Add(trailing);
        this.UpdateEditorAccessories();
    }

    private void OnPopupPlacementChanged(object? sender, object args)
    {
        // Changing the offset during WinUI's placement pass can reenter popup layout.
        this.DispatcherQueue.TryEnqueue(() =>
        {
            if (this._editorPopup is { IsOpen: true } popup && ReferenceEquals(popup, sender) && this._editor is { } editor)
            {
                var offset = IsAbove(popup.ActualPlacement) ? editor.MinHeight : 0;
                if (popup.VerticalOffset != offset)
                {
                    popup.VerticalOffset = offset;
                }

                this.UpdatePopupFrame();
            }
        });
    }

    private static bool IsAbove(PopupPlacementMode placement)
    {
        return placement is PopupPlacementMode.Top or PopupPlacementMode.TopEdgeAlignedLeft or PopupPlacementMode.TopEdgeAlignedRight;
    }

    private void UpdatePopupPlacement()
    {
        if (this._editorPopup is not { } popup
            || this._editorSlot is not { } slot
            || this._editorHost is not { } host
            || this._editor is not { } editor
            || this.XamlRoot is not { } root)
        {
            return;
        }

        var row = this._addressRow ?? slot;
        host.Width = Math.Max(1, row.ActualWidth - row.Padding.Left - row.Padding.Right);
        editor.MinHeight = Math.Max(32, row.ActualHeight - row.Padding.Top - row.Padding.Bottom);
        var bounds = row.TransformToVisual(null).TransformBounds(new Rect(0, 0, host.Width, editor.MinHeight));
        var converter = ContentCoordinateConverter.CreateForWindowId(root.ContentIslandEnvironment.AppWindowId);
        var anchor = converter.ConvertLocalToScreen(bounds);
        var display = DisplayArea.GetFromRect(anchor, DisplayAreaFallback.Nearest);
        var work = display.WorkArea;
        var workTop = display.OuterBounds.Y + work.Y;
        var above = (anchor.Y - workTop) / root.RasterizationScale;
        var below = (workTop + work.Height - anchor.Y - anchor.Height) / root.RasterizationScale;
        const double maxHeight = 560;
        var opensAbove = below < maxHeight && above > below;
        popup.DesiredPlacement = opensAbove ? PopupPlacementMode.TopEdgeAlignedLeft : PopupPlacementMode.BottomEdgeAlignedLeft;
        popup.VerticalOffset = opensAbove ? editor.MinHeight : 0;
        editor.MaxSuggestionListHeight = Math.Clamp(opensAbove ? above : below, 0, maxHeight);
        this.UpdatePopupFrame();
    }

    private void UpdatePopupFrame()
    {
        if (this._editorPopup is not { } popup || this._editor is not { } editor)
        {
            return;
        }

        var above = IsAbove(popup.IsOpen ? popup.ActualPlacement : popup.DesiredPlacement);
        var alignment = above ? VerticalAlignment.Bottom : VerticalAlignment.Top;
        if (this._inputRow is { } row && this._inputChrome is { } chrome && this._suggestionPanel is { } panel)
        {
            Grid.SetRow(row, above ? 1 : 0);
            Grid.SetRow(panel, above ? 0 : 1);
            var rounded = editor.CornerRadius;
            var top = new CornerRadius(rounded.TopLeft, rounded.TopRight, 0, 0);
            var bottom = new CornerRadius(0, 0, rounded.BottomRight, rounded.BottomLeft);
            var open = panel.Visibility == Visibility.Visible;
            chrome.CornerRadius = open ? above ? bottom : top : rounded;
            panel.CornerRadius = open ? above ? top : bottom : rounded;
        }

        if (this._editorAccessories is { } accessories)
        {
            accessories.VerticalAlignment = alignment;
            accessories.Height = editor.MinHeight;
        }
        else
        {
            if (this._scopeButton is { } scope)
            {
                scope.VerticalAlignment = alignment;
            }

            if (this._clearButton is { } clear)
            {
                clear.VerticalAlignment = alignment;
            }

            if (this._editorIcon is { } icon)
            {
                icon.VerticalAlignment = alignment;
                icon.Margin = new Thickness(this._presentationResources!.IconInset, 8, 0, 8);
            }
        }

        if (this._trailingInPopup && this._trailingPresenter is { } trailing)
        {
            trailing.VerticalAlignment = alignment;
            trailing.MinHeight = editor.MinHeight;
        }
    }

    private void UpdateEditorAutomation(AutoSuggestBox editor)
    {
        var label = AutomationProperties.GetLabeledBy(this);
        var name = AutomationProperties.GetName(this);
        if (string.IsNullOrWhiteSpace(name))
        {
            name = label is null ? this._activeScope?.PlaceholderText ?? this.Strings.QueryInput : null;
        }

        var previousName = AutomationProperties.GetName(editor);
        UpdateLabel(editor, name);
        if (this._input is { } input)
        {
            // AutoSuggestBox can copy its initial name to the text box as a local value.
            if (previousName != AutomationProperties.GetName(editor)
                && AutomationProperties.GetName(input) == previousName
                && input.GetBindingExpression(AutomationProperties.NameProperty) is null)
            {
                input.ClearValue(AutomationProperties.NameProperty);
            }

            UpdateLabel(input, AutomationProperties.GetName(editor) is { Length: > 0 } editorName ? editorName : name);
        }

        this._editorLabel = label;
        if (this._suggestionsList is { } list)
        {
            WinUIResourceStrings.SetDefaultAutomationName(list, this.Strings.Suggestions);
        }

        void UpdateLabel(FrameworkElement element, string? value)
        {
            var current = AutomationProperties.GetLabeledBy(element);
            if (current != label && (current is null || current == this._editorLabel))
            {
                AutomationProperties.SetLabeledBy(element, label);
            }

            WinUIResourceStrings.SetDefaultAutomationName(element, value);
        }
    }

    private void AnnounceSuggestions(string message)
    {
        if (this._input is { } input && this.HasEditorFocus)
        {
            FrameworkElementAutomationPeer.CreatePeerForElement(input)?.RaiseNotificationEvent(
                AutomationNotificationKind.Other, AutomationNotificationProcessing.MostRecent, message, "OmniboxSuggestions");
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Border))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Grid))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ListView))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Button))]
    private void AttachSuggestionLayout()
    {
        if (this._editor is not { } editor || NavigationVisuals.FindTextBox(editor) is not { } input || ReferenceEquals(this._input, input))
        {
            return;
        }

        this._detachInputLayout?.Invoke();
        this._input = input;
        this._inputMargin = input.Margin;
        AutomationProperties.SetAutomationId(input, "OmniboxInput");
        this._suggestionsList = FindEditorPart<ListView>(editor, "SuggestionsList");
        this.UpdateEditorAutomation(editor);
        this._suggestionPanel = FindEditorPart<Border>(editor, "SuggestionsContainer");
        this._inputRow = FindEditorPart<Grid>(editor, "PART_InputRow");
        this._inputChrome = FindEditorPart<Border>(editor, "PART_InputChrome");
        if (this.UseWindowedPresentation && this._clearButton is not null)
        {
            input.ApplyTemplate();
            if (FindEditorPart<Button>(input, "DeleteButton") is { } delete)
            {
                delete.MinWidth = 0;
                delete.Width = 0;
                delete.Opacity = 0;
                delete.IsHitTestVisible = false;
            }
        }

        if (this._suggestionsList is { } list)
        {
            // Collection currency is not a user selection.
            list.IsSynchronizedWithCurrentItem = false;
            list.SingleSelectionFollowsFocus = false;
            list.Tag = this;
            AutomationProperties.SetAutomationId(list, "SuggestionsList");
            list.ContainerContentChanging += this.OnSuggestionContainerChanging;
            list.ItemClick += this.OnSuggestionItemClick;
            list.LostFocus += this.OnEditorLostFocus;
        }

        input.BeforeTextChanging += this.BeforeChanging;
        input.ContextMenuOpening += this.OnContextMenuOpening;
        input.TextChanged += this.OnInputTextChanged;
        var openToken = editor.RegisterPropertyChangedCallback(
            AutoSuggestBox.IsSuggestionListOpenProperty, this.OnSuggestionVisibilityChanged);
        var panelToken = this._suggestionPanel?.RegisterPropertyChangedCallback(VisibilityProperty, (_, _) => this.UpdatePopupFrame());
        this._detachInputLayout = Detach;
        this.UpdateEditorAccessories();
        this.UpdateSuggestionRows();
        this.UpdatePopupFrame();

        void Detach()
        {
            input.BeforeTextChanging -= this.BeforeChanging;
            input.ContextMenuOpening -= this.OnContextMenuOpening;
            input.TextChanged -= this.OnInputTextChanged;
            input.Margin = this._inputMargin;
            editor.UnregisterPropertyChangedCallback(AutoSuggestBox.IsSuggestionListOpenProperty, openToken);
            if (panelToken is { } token)
            {
                this._suggestionPanel?.UnregisterPropertyChangedCallback(VisibilityProperty, token);
            }

            if (this._suggestionsList is { } oldList)
            {
                oldList.Tag = null;
                oldList.ContainerContentChanging -= this.OnSuggestionContainerChanging;
                oldList.ItemClick -= this.OnSuggestionItemClick;
                oldList.LostFocus -= this.OnEditorLostFocus;
            }

            this._suggestionsList = null;
            this._suggestionPanel = null;
            this._input = null;
            this._inputRow = null;
            this._inputChrome = null;
            this._detachInputLayout = null;
        }
    }

    private void BeforeChanging(TextBox sender, TextBoxBeforeTextChangingEventArgs args)
    {
        if (this._pendingTab is { } pending && args.NewText != pending.Draft)
        {
            this._pendingTab = null;
        }
    }

    private void OnContextMenuOpening(object sender, ContextMenuEventArgs args)
    {
        args.Handled = this._actionKey is not null;
    }

    private async void OnInputTextChanged(object sender, TextChangedEventArgs args)
    {
        this.UpdateEditorAccessories();
        if (this._suggestionsList is { SelectedIndex: -1 } list
            && this._preview is { } preview
            && this.InputText == this.PreviewText
            && this.InputText != this._draft
            && this.IsResultListOpen
            && list.Items.Contains(preview))
        {
            list.SelectedItem = preview;
        }

        if (this.UseWindowedPresentation && this.HasFocus(this._input))
        {
            await this.ProcessInputAsync(this.InputText);
        }
    }

    private void OnSuggestionContainerChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        args.ItemContainer.IsEnabled = args.InRecycleQueue || args.Item is not OmniboxSuggestion item || this.IsSelectable(item);
        args.ItemContainer.IsTabStop = args.Item is not OmniboxSuggestion { FirstHiddenResult: not null };
    }

    private void OnSuggestionVisibilityChanged(DependencyObject sender, DependencyProperty property)
    {
        if (this._editor is { } editor
            && this._suggestionPanel is { } panel
            && (editor.IsSuggestionListOpen
                || this._actionMenu is null
                && this._suggestionsRequest is null
                && !this.HasFocus(this._suggestionsList)
                && !(this._activeScope is not null && this._draft.Length == 0 && this._results.Count > 0 && this.HasFocus(this._input))))
        {
            panel.Visibility = editor.IsSuggestionListOpen ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Popup))]
    private static T? FindEditorPart<T>(DependencyObject root, string name)
        where T : FrameworkElement
    {
        if (root is T element && element.Name == name)
        {
            return element;
        }

        if (root is Popup { Child: { } child } && FindEditorPart<T>(child, name) is { } popupPart)
        {
            return popupPart;
        }

        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            if (FindEditorPart<T>(VisualTreeHelper.GetChild(root, index), name) is { } part)
            {
                return part;
            }
        }

        return null;
    }
}
