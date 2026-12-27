// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using Windows.UI.Core;
using WinRT;

namespace JPSoftworks.DesktopToolkit.Controls;

public partial class Dialog
{
    private ScrollViewer? _bodyViewport;
    private (long Width, long Height) _bodyRangeTokens;
    private (long Width, long Height) _layoutRangeTokens;

    private static void ObserveRange(ScrollViewer? viewport, bool subscribe, ref (long Width, long Height) tokens)
    {
        if (viewport is null)
        {
            return;
        }

        if (subscribe)
        {
            tokens.Width = viewport.RegisterPropertyChangedCallback(ScrollViewer.ScrollableWidthProperty, OnRangeChanged);
            tokens.Height = viewport.RegisterPropertyChangedCallback(ScrollViewer.ScrollableHeightProperty, OnRangeChanged);
            UpdateTabStop(viewport);
        }
        else
        {
            viewport.UnregisterPropertyChangedCallback(ScrollViewer.ScrollableWidthProperty, tokens.Width);
            viewport.UnregisterPropertyChangedCallback(ScrollViewer.ScrollableHeightProperty, tokens.Height);
        }

        [DynamicWindowsRuntimeCast(typeof(ScrollViewer))]
        static void OnRangeChanged(DependencyObject sender, DependencyProperty property) => UpdateTabStop((ScrollViewer)sender);

        static void UpdateTabStop(ScrollViewer viewer) => viewer.IsTabStop = viewer.ScrollableWidth > 0 || viewer.ScrollableHeight > 0;
    }

    [DynamicWindowsRuntimeCast(typeof(Button))]
    internal void OnSectionKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.Key != VirtualKey.F6 || args.Handled || IsDown(VirtualKey.Control) || IsDown(VirtualKey.Menu)
            || IsDown(VirtualKey.LeftWindows) || IsDown(VirtualKey.RightWindows))
        {
            return;
        }

        // Header and footer events would otherwise bubble through the body handler too.
        args.Handled = true;
        var reverse = IsDown(VirtualKey.Shift);
        if (ReferenceEquals(sender, this._footer))
        {
            _ = reverse ? FocusBody() || FocusTitle() : FocusTitle() || FocusBody();
        }
        else if (ReferenceEquals(sender, this._layoutViewport))
        {
            _ = reverse ? FocusTitle() || FocusFooter() : FocusFooter() || FocusTitle();
        }
        else
        {
            _ = reverse ? FocusFooter() || FocusBody() : FocusBody() || FocusFooter();
        }

        bool FocusTitle() => DialogBody.TryFocusFirst(this._header, state: FocusState.Keyboard)
            || (this.WindowCaption?.RightHeader is Button { IsLoaded: true, IsEnabled: true, IsTabStop: true, Visibility: Visibility.Visible } captionHelp
                && captionHelp.Focus(FocusState.Keyboard));

        bool FocusBody() => DialogBody.TryFocusFirst(this._bodyContent, state: FocusState.Keyboard)
            || (this._bodyViewport is { IsTabStop: true } body && body.Focus(FocusState.Keyboard))
            || (this._layoutViewport is { IsTabStop: true, ScrollableHeight: > 0 } layout && layout.Focus(FocusState.Keyboard));

        bool FocusFooter() => DialogBody.TryFocusFirst(this._footer, state: FocusState.Keyboard);

        static bool IsDown(VirtualKey key) => (InputKeyboardSource.GetKeyStateForCurrentThread(key) & CoreVirtualKeyStates.Down) != 0;
    }
}
