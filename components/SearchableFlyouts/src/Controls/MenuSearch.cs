// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.XamlTypeInfo;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls;

internal static class MenuSearch
{
    private static readonly ConditionalWeakTable<Border, BackdropTarget> _backdrops = new();

    internal static string[] Tokenize(string query)
    {
        return query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
    }

    internal static bool Matches(string text, string keywords, string[] tokens)
    {
        return tokens.All(token =>
            text.Contains(token, StringComparison.OrdinalIgnoreCase) || keywords.Contains(token, StringComparison.OrdinalIgnoreCase));
    }

    internal static List<T> Filter<T>(IEnumerable<T> source, Func<T, bool> visible, Func<T, bool> separator, Func<T, bool> matches)
        where T : class
    {
        List<T> result = [];
        T? pendingSeparator = null;
        foreach (var item in source.Where(visible))
        {
            if (separator(item))
            {
                if (result.Count > 0)
                {
                    pendingSeparator = item;
                }
            }
            else if (matches(item))
            {
                if (pendingSeparator is not null)
                {
                    result.Add(pendingSeparator);
                    pendingSeparator = null;
                }

                result.Add(item);
            }
        }

        return result;
    }

    internal static int FindChoiceIndex(IReadOnlyList<SearchableFlyoutItem> choices, object? value, int preferredIndex)
    {
        if (value is null)
        {
            return -1;
        }

        var hasPreferred = preferredIndex >= 0 && preferredIndex < choices.Count;
        if (hasPreferred && ReferenceEquals(choices[preferredIndex].Tag, value))
        {
            return preferredIndex;
        }

        var equalIndex = hasPreferred && Equals(choices[preferredIndex].Tag, value) ? preferredIndex : -1;
        for (var index = 0; index < choices.Count; index++)
        {
            var candidate = choices[index].Tag;
            if (ReferenceEquals(candidate, value))
            {
                return index;
            }

            if (equalIndex < 0 && Equals(candidate, value))
            {
                equalIndex = index;
            }
        }

        return equalIndex;
    }

    internal static int FindInvokableIndex(IReadOnlyList<SearchableFlyoutItem> items, int start, int direction)
    {
        var count = items.Count;
        for (var offset = 0; offset < count; offset++)
        {
            var index = (int)((start + (long)offset * direction) % count);
            if (index < 0)
            {
                index += count;
            }

            if (items[index].CanInvoke)
            {
                return index;
            }
        }

        return -1;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(UIElement))]
    internal static void SetAcrylicBackdrop(Border host, Border? themedBackground, bool enabled, bool rounded = false)
    {
        host.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
        if (themedBackground is not null)
        {
            themedBackground.Visibility = enabled ? Visibility.Collapsed : Visibility.Visible;
        }

        var child = host.Child;
        if (_backdrops.TryGetValue(host, out var target) && (!enabled || !ReferenceEquals(target.Element, child)))
        {
            target.Member.SetValue(target.Element, null);
            // Unloaded can release WinUI's backdrop link before it detaches the child visual.
            ElementCompositionPreview.SetElementChildVisual(target.Element, null);
            _backdrops.Remove(host);
        }

        if (!enabled)
        {
            host.Child = null;
            return;
        }

        if (child is not null)
        {
            return;
        }

        // The WinUI 1.8 reference assembly does not include SystemBackdropElement.
        var type = new XamlControlsXamlMetaDataProvider().GetXamlType("Microsoft.UI.Xaml.Controls.SystemBackdropElement");
        if (type?.GetMember("SystemBackdrop") is not { } backdropMember)
        {
            return;
        }

        var corners = rounded ? " CornerRadius='{ThemeResource OverlayCornerRadius}'" : string.Empty;
        var backdrop = (UIElement)XamlReader.Load(
            "<SystemBackdropElement xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'"
            + " SystemBackdrop='{StaticResource MenuFlyoutSystemBackdrop}' IsHitTestVisible='False'"
            + " AutomationProperties.AccessibilityView='Raw'"
            + corners
            + " />");
        _backdrops.Add(host, new BackdropTarget(backdrop, backdropMember));
        host.Child = backdrop;
        host.ClearValue(Border.BackgroundProperty);
    }

    internal static Popup? FindPopup(FrameworkElement presenter)
    {
        return VisualTreeHelper.GetOpenPopupsForXamlRoot(presenter.XamlRoot).FirstOrDefault(popup => Equals(popup.Child, presenter));
    }

    internal static FilterBoxPlacement ResolvePlacement(Popup? popup, FrameworkElement surface, FrameworkElement anchor)
    {
        var placement = popup?.ActualPlacement;
        if (placement is PopupPlacementMode.Top or PopupPlacementMode.TopEdgeAlignedLeft or PopupPlacementMode.TopEdgeAlignedRight
            or PopupPlacementMode.LeftEdgeAlignedBottom or PopupPlacementMode.RightEdgeAlignedBottom)
        {
            return FilterBoxPlacement.Bottom;
        }

        if (placement is PopupPlacementMode.Bottom or PopupPlacementMode.BottomEdgeAlignedLeft or PopupPlacementMode.BottomEdgeAlignedRight
            or PopupPlacementMode.LeftEdgeAlignedTop or PopupPlacementMode.RightEdgeAlignedTop)
        {
            return FilterBoxPlacement.Top;
        }

        var origin = surface.TransformToVisual(anchor).TransformPoint(new Point());
        var middle = anchor.ActualHeight / 2;
        return Math.Abs(origin.Y - middle) <= Math.Abs(origin.Y + surface.ActualHeight - middle)
            ? FilterBoxPlacement.Top
            : FilterBoxPlacement.Bottom;
    }

    private sealed record BackdropTarget(UIElement Element, IXamlMember Member);
}
