// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class OmniboxEditorResources : ResourceDictionary
{
    private event Action? ActionLabelsChanged;

    internal double IconInset => ((Thickness)this["OmniboxSuggestionPopupBorderThickness"]).Left
                                 + ((Thickness)this["OmniboxSuggestionListMargin"]).Left
                                 + ((Thickness)this["OmniboxSuggestionRowPadding"]).Left;

    internal double IconWidth => (double)this["OmniboxSuggestionIconWidth"];

    internal double TextInset => this.IconInset + this.IconWidth + ((Thickness)this["OmniboxSuggestionIconMargin"]).Right;

    internal DataTemplate DefaultSuggestionTemplate
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
        get => (DataTemplate)this["OmniboxSuggestionTemplate"];
    }

    public OmniboxEditorResources()
    {
        this.InitializeComponent();
    }

    internal void RefreshActionLabels()
    {
        this.ActionLabelsChanged?.Invoke();
    }

    internal void UpdateIconColumn(bool visible)
    {
        ((OmniboxSuggestionLayout)this["OmniboxSuggestionLayout"]).IconVisibility = visible ? Visibility.Visible : Visibility.Collapsed;
    }

    internal static Visibility DescriptionVisibility(string? text)
    {
        return string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
    }

    internal static string InlineDetail(string? text)
    {
        return string.IsNullOrEmpty(text) ? string.Empty : "  \u00b7  " + text;
    }

    internal static string SuggestionToolTip(string label, string? detail)
    {
        return string.IsNullOrEmpty(detail) ? label : $"{label}\n{detail}";
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Button))]
    private void ShowMore_Click(object sender, RoutedEventArgs args)
    {
        if (sender is Button { Tag: OmniboxSuggestion header } button)
        {
            FindOwner(button)?.ExpandSuggestionGroup(header);
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(DependencyObject))]
    private void SuggestionActions_Click(object sender, RoutedEventArgs args)
    {
        if (sender is DependencyObject element)
        {
            TryShowSuggestionActions(element);
        }
    }

    private void SuggestionResult_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
    {
        if (args.TryGetPosition(sender, out _) && TryShowSuggestionActions(sender))
        {
            args.Handled = true;
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(DependencyObject))]
    private void SuggestionResult_Holding(object sender, HoldingRoutedEventArgs args)
    {
        if (args.PointerDeviceType == PointerDeviceType.Touch
            && args.HoldingState == HoldingState.Completed
            && sender is DependencyObject element
            && TryShowSuggestionActions(element))
        {
            args.Handled = true;
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Button))]
    private void SuggestionActions_Loaded(object sender, RoutedEventArgs args)
    {
        var button = (Button)sender;
        button.Loaded -= this.SuggestionActions_Loaded;
        var stop = this.WatchSuggestionActions(button);
        button.Loaded += (_, _) =>
        {
            stop?.Invoke();
            stop = this.WatchSuggestionActions(button);
        };
        ElementLifetime.OnDetached(
            button, () =>
            {
                stop?.Invoke();
                stop = null;
            });
    }

    private Action? WatchSuggestionActions(Button button)
    {
        if (FindSuggestionRow(button) is not { } row)
        {
            return null;
        }

        var hovered = false;

        void UpdateLabel()
        {
            if (row.Content is OmniboxSuggestion item && FindOwner(row) is { } owner)
            {
                NavigationVisuals.SetButtonLabel(button, owner.Strings.FormatMoreActions(item.Label));
            }
        }

        void Update()
        {
            button.Visibility = hovered || row.IsSelected ? Visibility.Visible : Visibility.Collapsed;
        }

        void Entered(object sender, PointerRoutedEventArgs args)
        {
            hovered = true;
            Update();
        }

        void Exited(object sender, PointerRoutedEventArgs args)
        {
            hovered = false;
            Update();
        }

        var token = row.RegisterPropertyChangedCallback(SelectorItem.IsSelectedProperty, (_, _) => Update());
        var contentToken = row.RegisterPropertyChangedCallback(ContentControl.ContentProperty, (_, _) => UpdateLabel());
        this.ActionLabelsChanged += UpdateLabel;
        row.PointerEntered += Entered;
        row.PointerExited += Exited;
        UpdateLabel();
        Update();
        return Detach;

        void Detach()
        {
            row.PointerEntered -= Entered;
            row.PointerExited -= Exited;
            row.UnregisterPropertyChangedCallback(SelectorItem.IsSelectedProperty, token);
            row.UnregisterPropertyChangedCallback(ContentControl.ContentProperty, contentToken);
            this.ActionLabelsChanged -= UpdateLabel;
        }
    }

    private static bool TryShowSuggestionActions(DependencyObject element)
    {
        return FindSuggestionRow(element) is { Content: OmniboxSuggestion { HasActions: true } item } row
               && FindOwner(row)?.ShowSuggestionActions(row, item) == true;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ListViewItem))]
    internal static ListViewItem? FindSuggestionRow(DependencyObject element)
    {
        for (DependencyObject? node = element; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (node is ListViewItem row)
            {
                return row;
            }
        }

        return null;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    private static Omnibox? FindOwner(DependencyObject element)
    {
        for (DependencyObject? node = element; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (node is FrameworkElement { Tag: Omnibox owner })
            {
                return owner;
            }
        }

        return null;
    }
}

// Each editor shares one column across its realized and recycled suggestion rows.
[WinRT.GeneratedBindableCustomProperty([nameof(IconVisibility)], [])]
internal sealed partial class OmniboxSuggestionLayout : DependencyObject
{
    public static readonly DependencyProperty IconVisibilityProperty = DependencyProperty.Register(
        nameof(IconVisibility), typeof(Visibility), typeof(OmniboxSuggestionLayout), new PropertyMetadata(Visibility.Collapsed));

    public Visibility IconVisibility
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Visibility))]
        get => (Visibility)this.GetValue(IconVisibilityProperty);
        set => this.SetValue(IconVisibilityProperty, value);
    }
}
