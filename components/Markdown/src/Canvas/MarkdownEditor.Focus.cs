// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownEditor
{
    /// <summary>Identifies the editor whose focused background is shown while a flyout or command bar overflow is open.</summary>
    public static readonly DependencyProperty MenuOwnerProperty = DependencyProperty.RegisterAttached(
        "MenuOwner", typeof(MarkdownEditor), typeof(MarkdownEditor), new PropertyMetadata(null, OnMenuOwnerChanged));

    private readonly HashSet<DependencyObject> _openMenus = [];
    private bool _returnFocusAfterMenu;
    private bool _hasFieldChrome;
    private bool _pointerOver;

    /// <summary>Gets the editor associated with a flyout or command bar overflow.</summary>
    /// <param name="menu">The flyout or command bar associated with the editor.</param>
    /// <returns>The associated editor, or null if no editor was assigned.</returns>
    public static MarkdownEditor? GetMenuOwner(DependencyObject menu)
    {
        return (MarkdownEditor?)menu.GetValue(MenuOwnerProperty);
    }

    /// <summary>Associates a flyout or command bar overflow with the editor it operates on.</summary>
    /// <param name="menu">The flyout or command bar associated with the editor.</param>
    /// <param name="editor">Editor to retain the focused appearance, or null to remove the association.</param>
    public static void SetMenuOwner(DependencyObject menu, MarkdownEditor? editor)
    {
        menu.SetValue(MenuOwnerProperty, editor);
    }

    private MenuFlyout CreateEditorMenu()
    {
        var menu = new MenuFlyout();
        SetMenuOwner(menu, this);
        return menu;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(FlyoutBase))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(CommandBar))]
    private static void OnMenuOwnerChanged(DependencyObject menu, DependencyPropertyChangedEventArgs args)
    {
        if (args.OldValue is MarkdownEditor previous)
        {
            if (menu is FlyoutBase flyout)
            {
                flyout.Opening -= previous.MenuOpening;
                flyout.Closed -= previous.MenuClosed;
            }
            else if (menu is CommandBar bar)
            {
                bar.Opening -= previous.MenuOpening;
                bar.Closed -= previous.MenuClosed;
            }

            previous.MenuClosed(menu, null);
        }

        if (args.NewValue is MarkdownEditor owner)
        {
            if (menu is FlyoutBase flyout)
            {
                flyout.Opening += owner.MenuOpening;
                flyout.Closed += owner.MenuClosed;
            }
            else if (menu is CommandBar bar)
            {
                bar.Opening += owner.MenuOpening;
                bar.Closed += owner.MenuClosed;
            }

            if (menu is FlyoutBase { IsOpen: true } or CommandBar { IsOpen: true })
            {
                owner.MenuOpening(menu, null);
            }
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(DependencyObject))]
    private void MenuOpening(object? sender, object? args)
    {
        if (sender is DependencyObject menu && this.IsLoaded && this._openMenus.Add(menu))
        {
            this.ShowDocumentFocus(true);
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(DependencyObject))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(MenuFlyoutItemBase))]
    private void MenuClosed(object? sender, object? args)
    {
        if (sender is not DependencyObject menu || !this._openMenus.Remove(menu))
        {
            return;
        }

        if (this._openMenus.Count == 0 && this._returnFocusAfterMenu)
        {
            this._returnFocusAfterMenu = false;
            this.DispatcherQueue.TryEnqueue(
                Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
                {
                    if (this.IsLoaded
                        && this._openMenus.Count == 0
                        && this.Visibility == Visibility.Visible
                        && this.XamlRoot is { } root
                        && FocusManager.GetFocusedElement(root) is null or MenuFlyoutItemBase)
                    {
                        this.FocusDocument();
                    }

                    this.UpdateDocumentFocus();
                });
        }
        else
        {
            this.DispatcherQueue.TryEnqueue(this.UpdateDocumentFocus);
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(UIElement))]
    private void UpdateDocumentFocus()
    {
        var focused = this._openMenus.Count > 0;
        if (!focused && this.IsLoaded && this.XamlRoot is { } root)
        {
            var element = FocusManager.GetFocusedElement(root) as UIElement;
            while (element is not null && element != this)
            {
                element = VisualTreeHelper.GetParent(element) as UIElement;
            }

            focused = element == this;
        }

        this.ShowDocumentFocus(focused);
    }

    private void SetFieldChrome(bool enabled)
    {
        if (this._hasFieldChrome == enabled)
        {
            return;
        }

        this._hasFieldChrome = enabled;
        if (enabled)
        {
            this.PointerEntered += this.FieldPointerEntered;
            this.PointerExited += this.FieldPointerExited;
            this.IsEnabledChanged += this.FieldEnabledChanged;
        }
        else
        {
            this.PointerEntered -= this.FieldPointerEntered;
            this.PointerExited -= this.FieldPointerExited;
            this.IsEnabledChanged -= this.FieldEnabledChanged;
            this._pointerOver = false;
        }
    }

    private void FieldPointerEntered(object sender, PointerRoutedEventArgs args)
    {
        this._pointerOver = true;
        this.UpdateDocumentFocus();
    }

    private void FieldPointerExited(object sender, PointerRoutedEventArgs args)
    {
        this._pointerOver = false;
        this.UpdateDocumentFocus();
    }

    private void FieldEnabledChanged(object sender, DependencyPropertyChangedEventArgs args)
    {
        this.UpdateDocumentFocus();
    }

    private void ShowDocumentFocus(bool focused)
    {
        var state = this._hasFieldChrome && !this.IsEnabled ? "DocumentDisabled" :
            focused && !this.IsViewerSurface ? "DocumentFocused" :
            this._hasFieldChrome && this._pointerOver ? "DocumentPointerOver" : "DocumentUnfocused";
        VisualStateManager.GoToState(this, state, false);
    }
}
