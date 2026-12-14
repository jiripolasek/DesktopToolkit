// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.NotificationsControlTests;

public sealed partial class ExpansionBindingPage : Page
{
    public ExpansionBindingPage()
    {
        this.InitializeComponent();
    }

    internal NotificationHost Host => this.BoundHost;

    internal ToggleSwitch Source => this.ExpansionSource;
}
