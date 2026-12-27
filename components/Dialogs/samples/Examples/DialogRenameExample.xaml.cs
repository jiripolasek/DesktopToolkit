// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class DialogRenameExample : Page
{
    public DialogRenameExample()
    {
        this.InitializeComponent();
    }

    private async void RenameInApp_Click(object sender, RoutedEventArgs args)
    {
        using var request = ModalRequest.TryStart(this);
        if (request is null)
        {
            return;
        }

        var dialog = new RenameReportDialog(this.ReportName.Text);
        if (await dialog.ShowAsync(this) == ContentDialogResult.Primary)
        {
            this.ReportName.Text = dialog.ReportName;
        }
    }

    private async void RenameInWindow_Click(object sender, RoutedEventArgs args)
    {
        using var request = ModalRequest.TryStart(this);
        if (request is null)
        {
            return;
        }

        var dialog = new RenameReportDialog(this.ReportName.Text);
        if (await dialog.ShowWindowAsync(this) == ContentDialogResult.Primary)
        {
            this.ReportName.Text = dialog.ReportName;
        }
    }
}
