// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

internal sealed partial class FindInRegistryDialog : Dialog
{
    internal FindInRegistryDialog()
    {
        this.InitializeComponent();
    }

    internal string Query => this.Form.Query;

    internal string Scope => this.Form.Scope;
}
