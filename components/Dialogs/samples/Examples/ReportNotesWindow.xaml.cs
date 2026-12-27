// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

internal sealed partial class ReportNotesWindow : Window
{
    internal string? SavedNotes { get; private set; }

    internal ReportNotesWindow(string notes)
    {
        this.InitializeComponent();
        this.Notes.Text = notes;
    }

    private void Save_Click(object sender, RoutedEventArgs args)
    {
        this.SavedNotes = this.Notes.Text;
        this.Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs args)
    {
        this.Close();
    }
}
