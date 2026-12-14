// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class ColumnListViewOverlayExample : Page
{
    public ColumnListViewOverlayExample()
    {
        this.InitializeComponent();
        this.Folders.FindColumn("name")!.CellText = item => (item as SharedFolder)?.Name;
        this.Folders.FindColumn("owner")!.CellText = item => (item as SharedFolder)?.Owner;
        this.Folders.ItemAutomationName = item => (item as SharedFolder)?.Name;
        this.Folders.ItemsSource = new SharedFolder[]
        {
            new("Design assets", "Maya"),
            new("Meeting notes", "Alex"),
            new("Reports", "Sam"),
            new("Screenshots", "Maya"),
        };
    }

    private sealed record SharedFolder(string Name, string Owner);
}
