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
        this.UpdateSummary(confirmed: false);
    }

    private void UpdateSummary(bool confirmed)
    {
        var extension = this._formatIndex == 1 ? "xlsx" : "pdf";
        this.FileSummary.Text = $"{this._fileName}.{extension}";
        var notes = this._includeNotes ? "Report notes included." : "Report notes excluded.";
        this.ResultText.Text = confirmed ? $"Ready to export. {notes}" : notes;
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
        var size = new Size(428, 480);
        var layout = new DialogLayout
        {
            Title = "Export report",
            PreferredWidth = size.Width,
            Subtitle = this._fileName,
            Content = form,
            PrimaryButtonText = "Export",
            WindowTitle = "Desktop Toolkit Gallery",
            WindowIconSource = windowed && this.ShowAppIcon.IsChecked == true
                ? new BitmapIconSource { UriSource = new Uri("ms-appx:///Assets/Square44x44Logo.png"), ShowAsMonochrome = false }
                : null,
            AutoSizeWindowHeight = true,
            HelpButtonCommand = help,
            InitialFocusElement = field,
            SelectAllOnOpen = true
        };
        if (this.CompactButtonPadding.IsChecked == true)
        {
            layout.Style = (Style)this.Resources["CompactDialogLayoutStyle"];
        }

        layout.StretchButtons = this.RightAlignButtons.IsChecked != true;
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
                ? await presenter.ShowWindowAsync(layout, size)
                : await presenter.ShowAsync(layout, size.Width);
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
            this.UpdateSummary(confirmed: true);
        }
        else
        {
            this.ResultText.Text = "Export canceled.";
        }
    }
}
