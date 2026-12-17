// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class DialogExample : Page
{
    private string _presetName = "Monthly review";
    private int _periodIndex;

    public DialogExample()
    {
        this.InitializeComponent();
        this.PresetSummary.Text = this._presetName;
        this.ResultText.Text = "The preset covers last month.";
    }

    public FrameworkElement TakeSampleControls()
    {
        this.SampleLayout.Children.Remove(this.SampleOptions);
        return this.SampleOptions;
    }

    private async void ShowDialog_Click(object sender, RoutedEventArgs args)
    {
        var name = new TextBox { Header = "Preset name", Text = this._presetName };
        AutomationProperties.SetAutomationId(name, "AppDialogReportName");
        var period = new ComboBox
        {
            Header = "Reporting period",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Items = { "Last month", "Last quarter", "Year to date" },
            SelectedIndex = this._periodIndex
        };
        var form = new StackPanel { MaxWidth = 280, Spacing = 16, Children = { name, period } };
        var help = new XamlUICommand();
        help.ExecuteRequested += (_, _) => new Flyout
        {
            Content = new TextBlock
            {
                Text = "The reporting period is calculated each time you use the preset.",
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 240
            }
        }.ShowAt(period);
        var dialog = new Dialog("Create report preset", form, "Create")
        {
            StretchButtons = this.RightAlignButtons.IsChecked != true,
            HelpButtonCommand = help,
            InitialFocusElement = name,
            SelectAllOnOpen = true
        };
        if (this.CompactButtonPadding.IsChecked == true)
        {
            dialog.FooterPadding = new Thickness(24, 12, 24, 12);
        }

        dialog.PrimaryButtonClick += (_, click) =>
        {
            if (string.IsNullOrWhiteSpace(name.Text))
            {
                click.Cancel = true;
                dialog.ShowError("Enter a name for the preset.");
                name.Focus(FocusState.Programmatic);
            }
        };
        name.TextChanged += (_, _) => dialog.ShowError(null);
        if (await new DialogPresenter(this).ShowAsync(dialog) == ContentDialogResult.Primary)
        {
            this._presetName = name.Text.Trim();
            this._periodIndex = period.SelectedIndex;
            this.PresetSummary.Text = this._presetName;
            this.ResultText.Text = $"Created preset for {((string)period.SelectedItem).ToLowerInvariant()}.";
        }
        else
        {
            this.ResultText.Text = "Preset creation canceled.";
        }
    }
}
