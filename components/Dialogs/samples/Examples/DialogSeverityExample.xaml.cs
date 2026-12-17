// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class DialogSeverityExample : Page
{
    private const string HelpHint = "Use the ? button to see help for this message.";

    public DialogSeverityExample()
    {
        this.InitializeComponent();
        this.SeverityPicker.SelectionChanged += (_, _) => this.ResultText.Text = HelpHint;
        this.ResultText.Text = HelpHint;
    }

    public FrameworkElement TakeSampleControls()
    {
        this.SampleLayout.Children.Remove(this.SampleOptions);
        return this.SampleOptions;
    }

    private async void ShowInApp_Click(object sender, RoutedEventArgs args)
    {
        await this.ShowAsync(windowed: false);
    }

    private async void ShowWindow_Click(object sender, RoutedEventArgs args)
    {
        await this.ShowAsync(windowed: true);
    }

    private async Task ShowAsync(bool windowed)
    {
        var layout = this.SeverityPicker.SelectedIndex switch
        {
            0 => new DialogLayout
            {
                Title = "Choose rows to export",
                Content = "The current filters show 38 of the 50 rows in this report.",
                HelpButtonCommandParameter = "Choose All rows to include rows hidden by filters. Your filters will stay in place.",
                Severity = DialogSeverity.Informational,
                PrimaryButtonText = "Visible rows",
                SecondaryButtonText = "All rows",
            },
            1 => new DialogLayout
            {
                Title = "Replace report preset?",
                Content = "Replacing the preset discards its previous settings.",
                HelpButtonCommandParameter = "To keep both presets, cancel and save the new preset under a different name.",
                Severity = DialogSeverity.Warning,
                PrimaryButtonText = "Replace",
            },
            2 => new DialogLayout
            {
                Title = "Couldn't open report",
                Content = "Check that the file is still available and try again.",
                HelpButtonCommandParameter = "If the file moved, open it from its new location to update the report link.",
                Severity = DialogSeverity.Error,
                PrimaryButtonText = "Retry",
                CloseButtonText = "Close",
            },
            3 => new DialogLayout
            {
                Title = "Publish report?",
                Content = "The report passed all checks.",
                HelpButtonCommandParameter = "Publishing makes the report available to everyone in your workspace.",
                Severity = DialogSeverity.Success,
                PrimaryButtonText = "Publish",
            },
            _ => new DialogLayout
            {
                Title = "Open offline copy?",
                Content = "The saved copy may be out of date.",
                HelpButtonCommandParameter = "The server is offline. To get the latest version, cancel and reopen the report after reconnecting.",
                Severity = DialogSeverity.Custom,
                HeaderIconSource = new SymbolIconSource { Symbol = Symbol.Sync },
                SeverityLabel = "Offline",
                PrimaryButtonText = "Open copy",
            },
        };
        layout.DefaultButton = ContentDialogButton.Close;
        layout.StretchButtons = this.RightAlignButtons.IsChecked != true;
        if (this.CompactButtonPadding.IsChecked == true)
        {
            layout.FooterPadding = new Thickness(24, 12, 24, 12);
        }

        layout.WindowTitle = "Desktop Toolkit Gallery";
        layout.WindowIconSource = windowed && this.ShowAppIcon.IsChecked == true
            ? new BitmapIconSource { UriSource = new Uri("ms-appx:///Assets/Square44x44Logo.png"), ShowAsMonochrome = false }
            : null;
        layout.AutoSizeWindowHeight = true;
        layout.AutoSizeWindowWidth = true;
        var help = new XamlUICommand();
        help.ExecuteRequested += (_, request) => new Flyout
        {
            Content = new TextBlock
            {
                Text = (string)request.Parameter,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 240
            }
        }.ShowAt(layout);
        layout.HelpButtonCommand = help;

        var presenter = new DialogPresenter(this);
        try
        {
            var result = windowed
                ? await presenter.ShowWindowAsync(layout, new Size(428, 320))
                : await presenter.ShowAsync(layout, maxWidth: 428);
            this.ResultText.Text = result switch
            {
                ContentDialogResult.Primary => $"You chose {layout.PrimaryButtonText}.",
                ContentDialogResult.Secondary => $"You chose {layout.SecondaryButtonText}.",
                _ => "Dialog dismissed."
            };
        }
        catch (InvalidOperationException error)
        {
            this.ResultText.Text = error.Message;
        }
    }
}
