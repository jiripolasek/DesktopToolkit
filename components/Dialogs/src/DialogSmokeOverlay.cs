// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed class DialogSmokeOverlay(XamlRoot root)
{
    private readonly Border _shade = new() { IsHitTestVisible = false };
    private Popup? _popup;

    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    internal void Show(Brush? brush)
    {
        if (brush is not null)
        {
            this._shade.Background = brush;
        }
        else
        {
            this._shade.ClearValue(Border.BackgroundProperty);
            this._shade.Style ??= (Style)DialogStyles.CreateSurfaceResources()["DialogWindowSmokeOverlayStyle"];
        }

        if (this._popup is not null)
        {
            return;
        }

        // A root-level popup leaves the owner's layout and focus unchanged.
        this._popup = new Popup
        {
            XamlRoot = root,
            Child = this._shade,
            IsHitTestVisible = false,
            IsLightDismissEnabled = false,
            LightDismissOverlayMode = LightDismissOverlayMode.Off
        };
        this.Resize(root, null);
        root.Changed += this.Resize;
        this._popup.IsOpen = true;
    }

    internal void Hide()
    {
        if (this._popup is not { } popup)
        {
            return;
        }

        root.Changed -= this.Resize;
        this._popup = null;
        popup.IsOpen = false;
        popup.Child = null;
    }

    private void Resize(XamlRoot sender, XamlRootChangedEventArgs? args)
    {
        this._shade.Width = sender.Size.Width;
        this._shade.Height = sender.Size.Height;
    }
}
