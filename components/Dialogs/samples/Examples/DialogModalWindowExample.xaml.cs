// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class DialogModalWindowExample : Page
{
    private readonly Window _owner;

    public DialogModalWindowExample(Window owner)
    {
        this.InitializeComponent();
        this._owner = owner;
    }

    private async void EditNotes_Click(object sender, RoutedEventArgs args)
    {
        using var request = ModalRequest.TryStart(this);
        if (request is null)
        {
            return;
        }

        var editor = new ReportNotesWindow(this.Notes.Text);
        var scale = this.XamlRoot.RasterizationScale;
        editor.AppWindow.ResizeClient(new((int)(480 * scale), (int)(320 * scale)));

        await editor.ShowModalAsync(this._owner);

        if (editor.SavedNotes is { } notes)
        {
            this.Notes.Text = notes;
        }
    }
}
