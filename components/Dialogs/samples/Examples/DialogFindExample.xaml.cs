// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class DialogFindExample : Page
{
    private FindInRegistryDialog? _modelessDialog;

    public DialogFindExample()
    {
        this.InitializeComponent();
    }

    private async void ShowInApp_Click(object sender, RoutedEventArgs args)
    {
        using var request = ModalRequest.TryStart(this);
        if (request is null)
        {
            return;
        }

        var dialog = new FindInRegistryDialog();
        if (await dialog.ShowAsync(this) == ContentDialogResult.Primary)
        {
            this.ShowResult(dialog);
        }
    }

    private async void ShowWindow_Click(object sender, RoutedEventArgs args)
    {
        using var request = ModalRequest.TryStart(this);
        if (request is null)
        {
            return;
        }

        var dialog = new FindInRegistryDialog();
        if (await dialog.ShowWindowAsync(this) == ContentDialogResult.Primary)
        {
            this.ShowResult(dialog);
        }
    }

    private async void ShowModelessWindow_Click(object sender, RoutedEventArgs args)
    {
        if (this._modelessDialog is { } openDialog)
        {
            _ = openDialog.ShowWindowAsync(this, DialogWindowMode.Modeless);
            return;
        }

        var dialog = new FindInRegistryDialog { CloseButtonText = "Close" };
        dialog.PrimaryButtonClick += (source, click) =>
        {
            click.Cancel = true;
            this.ShowResult((FindInRegistryDialog)source);
        };

        this._modelessDialog = dialog;
        try
        {
            await dialog.ShowWindowAsync(this, DialogWindowMode.Modeless);
        }
        finally
        {
            this._modelessDialog = null;
        }
    }

    private void ShowResult(FindInRegistryDialog dialog)
    {
        this.ResultText.Text = dialog.Query.Length == 0
            ? $"{dialog.Scope} - filters only"
            : $"{dialog.Scope} - {dialog.Query}";
    }
}
