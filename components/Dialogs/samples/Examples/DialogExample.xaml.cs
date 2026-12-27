// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class DialogExample : Page
{
    private string _presetName = "Monthly review";

    public DialogExample()
    {
        this.InitializeComponent();
    }

    private async void CreatePreset_Click(object sender, RoutedEventArgs args)
    {
        using var request = ModalRequest.TryStart(this);
        if (request is null)
        {
            return;
        }

        this.PresetName.Text = this._presetName;
        if (await this.PresetDialog.ShowAsync(this) == ContentDialogResult.Primary)
        {
            this._presetName = this.PresetName.Text.Trim();
            this.ResultText.Text = $"Created preset \"{this._presetName}\".";
        }
    }

    private void ValidateName(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (string.IsNullOrWhiteSpace(this.PresetName.Text))
        {
            args.Cancel = true;
            this.PresetDialog.ShowError("Enter a name for the preset.");
            this.PresetName.Focus(FocusState.Programmatic);
        }
    }

    private void ClearError(object sender, TextChangedEventArgs args)
    {
        this.PresetDialog.ShowError(null);
    }
}
