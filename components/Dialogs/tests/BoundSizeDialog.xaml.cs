// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Dialogs.ControlTests;

internal sealed partial class BoundSizeDialog : Dialog
{
    internal Border Request { get; } = new() { Width = 620, Height = 350 };

    internal BoundSizeDialog()
    {
        this.InitializeComponent();
    }
}
