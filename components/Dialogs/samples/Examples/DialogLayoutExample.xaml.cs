// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class DialogLayoutExample : Page
{
    private string _fileName = "Quarterly report";
    private int _formatIndex;
    private bool _includeNotes = true;

    public DialogLayoutExample()
    {
        this.InitializeComponent();
    }

    private async void ShowInApp_Click(object sender, RoutedEventArgs args)
    {
        await this.ShowAsync(windowed: false);
    }

    private async void ShowWindow_Click(object sender, RoutedEventArgs args)
    {
        await this.ShowAsync(windowed: true);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    private async Task ShowAsync(bool windowed)
    {
        var field = new TextBox { Header = "File name", Text = this._fileName };
        AutomationProperties.SetAutomationId(field, "DialogLayoutFileName");
        var format = new ComboBox
        {
            Header = "File format",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Items = { "PDF document (.pdf)", "Excel workbook (.xlsx)" },
            SelectedIndex = this._formatIndex
        };
        var notes = new CheckBox { Content = "Include report notes", IsChecked = this._includeNotes };
        var form = new StackPanel { Spacing = 8, Children = { field, format, notes } };
        var help = new XamlUICommand();
        help.ExecuteRequested += (_, _) => new Flyout
        {
            Content = new TextBlock
            {
                Text = "Enter a file name without an extension. The selected format adds .pdf or .xlsx.",
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 240
            }
        }.ShowAt(field);
        var layout = new DialogLayout
        {
            Title = "Export report",
            Subtitle = this._fileName,
            Content = form,
            PrimaryButtonText = "Export",
            WindowTitle = "Desktop Toolkit Gallery",
            HelpButtonCommand = help,
            InitialFocusElement = field,
            SelectAllOnOpen = true
        };
        if (this.StretchButtons.IsChecked == true)
        {
            layout.Style = (Style)this.Resources["StretchedButtonsDialogLayoutStyle"];
        }

        field.TextChanged += (_, _) => layout.ShowError(null);
        layout.ValidatePrimaryAsync = _ =>
        {
            if (string.IsNullOrWhiteSpace(field.Text))
            {
                layout.ShowError("Enter a file name.");
                field.Focus(FocusState.Programmatic);
                return Task.FromResult(false);
            }

            return Task.FromResult(true);
        };

        var presenter = new DialogPresenter(this);
        ContentDialogResult result;
        try
        {
            result = windowed
                ? await presenter.ShowWindowAsync(layout, new Size(420, 416))
                : await presenter.ShowAsync(layout, maxWidth: 420);
        }
        catch (InvalidOperationException error)
        {
            this.ResultText.Text = error.Message;
            return;
        }

        if (result == ContentDialogResult.Primary)
        {
            this._fileName = field.Text.Trim();
            this._formatIndex = format.SelectedIndex;
            this._includeNotes = notes.IsChecked == true;
            var extension = this._formatIndex == 1 ? "xlsx" : "pdf";
            var options = this._includeNotes ? "including notes" : "without notes";
            this.ResultText.Text = $"Ready to export {this._fileName}.{extension} {options}.";
        }
        else
        {
            this.ResultText.Text = "Export canceled.";
        }
    }
}
