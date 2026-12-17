// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class DialogSubjectExample : Page
{
    public DialogSubjectExample() => this.InitializeComponent();

    public FrameworkElement TakeSampleControls()
    {
        this.SampleLayout.Children.Remove(this.SubjectInput);
        return this.SubjectInput;
    }

    private async void Show_Click(object sender, RoutedEventArgs args)
    {
        var layout = new DialogLayout
        {
            Title = "Review",
            Subject = this.SubjectInput.Text.Trim(),
            Content = "Check the summary before continuing.",
            PrimaryButtonText = "Continue",
            WindowTitle = "Desktop Toolkit Gallery",
            AutoSizeWindowHeight = true,
            AutoSizeWindowWidth = true
        };

        var presenter = new DialogPresenter(this);
        try
        {
            var result = ReferenceEquals(sender, this.WindowButton)
                ? await presenter.ShowWindowAsync(layout, new Size(428, 320))
                : await presenter.ShowAsync(layout, maxWidth: 428);
            this.ResultText.Text = result == ContentDialogResult.Primary
                ? "You chose Continue."
                : "Dialog dismissed.";
        }
        catch (InvalidOperationException error)
        {
            this.ResultText.Text = error.Message;
        }
    }
}
