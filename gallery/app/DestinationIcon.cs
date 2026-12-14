// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Gallery;

internal sealed partial class DestinationIcon : ContentControl
{
    private GalleryDestination? _destination;

    public GalleryDestination? Destination
    {
        get => this._destination;
        set
        {
            this._destination = value;
            if (this.IsLoaded)
            {
                this.UpdateIcon();
            }
        }
    }

    public DestinationIcon()
    {
        this.IsTabStop = false;
        AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
        this.Loaded += (_, _) =>
        {
            GalleryPreferences.ContrastChanged += this.UpdateIcon;
            this.UpdateIcon();
        };
        this.Unloaded += (_, _) => GalleryPreferences.ContrastChanged -= this.UpdateIcon;
    }

    private void UpdateIcon()
    {
        this.Content = this.Destination?.CreateIcon(this.Width, GalleryPreferences.HighContrast);
    }
}
