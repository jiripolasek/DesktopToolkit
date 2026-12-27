// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class DialogSubjectExample : Page
{
    public DialogSubjectExample()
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

        var dialog = this.CreateDialog();
        this.ShowResult(dialog, await dialog.ShowAsync(this));
    }

    private async void ShowWindow_Click(object sender, RoutedEventArgs args)
    {
        using var request = ModalRequest.TryStart(this);
        if (request is null)
        {
            return;
        }

        var dialog = this.CreateDialog();
        this.ShowResult(dialog, await dialog.ShowWindowAsync(this));
    }

    private Dialog CreateDialog()
    {
        return new Dialog("Review", "Have you checked the figures in this report?", "Mark reviewed")
        {
            Subject = this.SubjectInput.Text.Trim(),
            Subtitle = this.SubtitleInput.Text.Trim(),
            ShowDismissButton = true
        };
    }

    private void ShowResult(Dialog dialog, ContentDialogResult result)
    {
        this.ResultText.Text = result != ContentDialogResult.Primary ? "Review dismissed."
            : string.IsNullOrEmpty(dialog.Subject) ? "Report marked as reviewed."
            : $"{dialog.Subject} marked as reviewed.";
    }
}
