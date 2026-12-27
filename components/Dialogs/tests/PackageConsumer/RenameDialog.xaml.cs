// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Controls;

namespace DialogsPackageConsumer;

internal sealed partial class RenameDialog : Dialog
{
    internal RenameDialog(string name)
    {
        this.InitializeComponent();
        this.NameInput.Text = name;
    }

    internal string ReportName => this.NameInput.Text.Trim();

    internal double RequestedWidth { get; set; } = 432;

    private bool HasName(string text) => !string.IsNullOrWhiteSpace(text);
}
