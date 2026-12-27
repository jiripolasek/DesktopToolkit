// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class DialogSeverityExample : Page
{
    public DialogSeverityExample()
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
        var dialog = new Dialog { MaxDialogWidth = 428, DefaultButton = ContentDialogButton.Primary };
        string helpText;
        switch (this.SeverityExamples.SelectedIndex)
        {
            case 0:
                dialog.Severity = DialogSeverity.Informational;
                dialog.Title = "Choose rows to export";
                dialog.Content = "The current filters show 38 of the 50 rows in this report.";
                dialog.PrimaryButtonText = "Visible rows";
                dialog.SecondaryButtonText = "All rows";
                helpText = "Choose All rows to include hidden rows without changing your filters.";
                break;
            case 1:
                dialog.Severity = DialogSeverity.Warning;
                dialog.Title = "Replace report preset?";
                dialog.Content = "Replacing this preset discards its previous settings.";
                dialog.PrimaryButtonText = "Replace";
                dialog.DefaultButton = ContentDialogButton.Close;
                helpText = "To keep both presets, cancel and save the new preset under a different name.";
                break;
            case 2:
                dialog.Severity = DialogSeverity.Error;
                dialog.Title = "Couldn't open report";
                dialog.Content = "Check that the file is still available and try again.";
                dialog.PrimaryButtonText = "Retry";
                dialog.CloseButtonText = "Close";
                helpText = "If the file moved, open it from its new location to update the report link.";
                break;
            case 3:
                dialog.Severity = DialogSeverity.Success;
                dialog.Title = "Publish report?";
                dialog.Content = "The report passed all checks.";
                dialog.PrimaryButtonText = "Publish";
                helpText = "Publishing makes the report available to everyone in your workspace.";
                break;
            default:
                dialog.Severity = DialogSeverity.Custom;
                dialog.HeaderIconSource = new SymbolIconSource { Symbol = Symbol.Sync };
                dialog.SeverityLabel = "Offline";
                dialog.Title = "Open offline copy?";
                dialog.Content = "The saved copy may be out of date.";
                dialog.PrimaryButtonText = "Open copy";
                helpText = "To get the latest version, cancel and reopen the report after reconnecting.";
                break;
        }

        var help = new XamlUICommand();
        help.ExecuteRequested += (_, _) => new Flyout
        {
            ShouldConstrainToRootBounds = false,
            Placement = FlyoutPlacementMode.RightEdgeAlignedTop,
            Content = new TextBlock { Text = helpText, MaxWidth = 260, TextWrapping = TextWrapping.Wrap }
        }.ShowAt(dialog);
        dialog.HelpButtonCommand = help;
        return dialog;
    }

    private void ShowResult(Dialog dialog, ContentDialogResult result)
    {
        this.ResultText.Text = result switch
        {
            ContentDialogResult.Primary => $"You chose {dialog.PrimaryButtonText}.",
            ContentDialogResult.Secondary => $"You chose {dialog.SecondaryButtonText}.",
            _ => "Dialog dismissed."
        };
    }
}
