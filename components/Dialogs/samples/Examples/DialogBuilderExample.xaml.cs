// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using WinRT;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class DialogBuilderExample : Page
{
    private const string DefaultTitle = "Replace report preset?";
    private string _suggestedTitle = DefaultTitle;
    private bool _defaultButtonEdited;
    private int _modelessCount;

    public string WindowTitle { get; set; } = "Desktop Toolkit Gallery";

    public DialogBuilderExample()
    {
        this.InitializeComponent();
        this.SeverityPicker.ItemsSource = Enum.GetNames<DialogSeverity>();
        this.Reset();
    }

    public FrameworkElement TakeSampleControls()
    {
        this.SampleLayout.Children.Remove(this.SampleOptions);
        return this.SampleOptions;
    }

    private void Reset_Click(object sender, RoutedEventArgs args)
    {
        this.Reset();
    }

    [DynamicWindowsRuntimeCast(typeof(Grid))]
    private void Fields_SizeChanged(object sender, SizeChangedEventArgs args)
    {
        if (args.NewSize.Width != args.PreviousSize.Width)
        {
            ArrangeFields((Grid)sender);
        }
    }

    private static void ArrangeFields(Grid grid)
    {
        var fields = grid.Children.OfType<FrameworkElement>().Where(child => child.Visibility == Visibility.Visible).ToArray();
        var stacked = grid.ActualWidth < fields.Length * 160;
        var columns = stacked ? 1 : fields.Length;
        var rows = stacked ? fields.Length : 1;
        if (grid.ColumnDefinitions.Count != columns || grid.RowDefinitions.Count != rows)
        {
            grid.ColumnDefinitions.Clear();
            grid.RowDefinitions.Clear();
            for (var i = 0; i < columns; i++)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition());
            }

            for (var i = 0; i < rows; i++)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }

            grid.RowSpacing = 8;
        }

        for (var i = 0; i < fields.Length; i++)
        {
            Grid.SetColumn(fields[i], stacked ? 0 : i);
            Grid.SetRow(fields[i], stacked ? i : 0);
        }
    }

    private void Reset()
    {
        this.ContentPicker.SelectedIndex = 0;
        this.SeverityPicker.SelectedIndex = (int)DialogSeverity.Warning;
        this.ButtonPicker.SelectedIndex = 2;
        this.WidthPicker.SelectedIndex = 0;
        this.FocusPicker.SelectedItem = this.FocusAutomatic;
        this.PrimaryLabel.Text = string.Empty;
        this.SecondaryLabel.Text = string.Empty;
        this.CloseLabel.Text = string.Empty;
        this._defaultButtonEdited = false;
        this.UpdateActions();
        this.TitleInput.Text = DefaultTitle;
        this.SubjectInput.Text = string.Empty;
        this.SubtitleInput.Text = string.Empty;
        this.MessageInput.Text = "Replacing the preset discards its previous settings.";
        this.RightAlignButtons.IsChecked = false;
        this.CompactButtonPadding.IsChecked = false;
        this.ShowHelp.IsChecked = true;
        this.ShowDismiss.IsChecked = true;
        this.AutoHeight.IsChecked = true;
        this.ShowAppIcon.IsChecked = false;
        this.DimOwner.IsChecked = true;
        this.ShowResult(string.Empty);
    }

    private void ContentPicker_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        var content = this.ContentPicker.SelectedIndex;
        this.MessageInput.Visibility = content is 0 or 2 ? Visibility.Visible : Visibility.Collapsed;
        var suggestion = content switch
        {
            3 => "Export report",
            4 or 5 => "Find in registry",
            _ => DefaultTitle
        };
        if (this.TitleInput.Text == this._suggestedTitle)
        {
            this.TitleInput.Text = suggestion;
        }

        this._suggestedTitle = suggestion;
        this.PrimaryLabel.PlaceholderText = content switch
        {
            3 => "Export",
            4 or 5 => "Find",
            _ => "Replace"
        };
        this.UpdateActions();
    }

    private void ButtonPicker_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        this.UpdateActions();
    }

    [DynamicWindowsRuntimeCast(typeof(ComboBoxItem))]
    private void UpdateActions()
    {
        var buttons = this.ButtonPicker.SelectedIndex;
        var primary = buttons is 1 or 2 or 4 or 5;
        var secondary = buttons is 3 or 4 or 5;
        var close = buttons is 0 or 2 or 3 or 5;
        this.PrimaryLabel.Visibility = primary ? Visibility.Visible : Visibility.Collapsed;
        this.SecondaryLabel.Visibility = secondary ? Visibility.Visible : Visibility.Collapsed;
        this.CloseLabel.Visibility = close ? Visibility.Visible : Visibility.Collapsed;
        this.CloseLabel.PlaceholderText = buttons == 0 ? "Close" : "Cancel";
        ArrangeFields(this.LabelFields);

        this.DefaultPrimary.IsEnabled = primary;
        this.DefaultSecondary.IsEnabled = secondary;
        this.DefaultClose.IsEnabled = close;
        if (!this._defaultButtonEdited || this.DefaultButtonPicker.SelectedItem is not ComboBoxItem { IsEnabled: true })
        {
            var form = this.ContentPicker.SelectedIndex >= 3;
            this.DefaultButtonPicker.SelectedItem = primary && (form || !close) ? this.DefaultPrimary : this.DefaultClose;
            this._defaultButtonEdited = false;
        }

        this.UpdateFocusOptions();
    }

    private void DefaultButtonPicker_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        this._defaultButtonEdited = true;
        this.UpdateFocusOptions();
    }

    [DynamicWindowsRuntimeCast(typeof(ComboBoxItem))]
    private void UpdateFocusOptions()
    {
        var form = this.ContentPicker.SelectedIndex >= 3;
        var hasDefault = this.DefaultButtonPicker.SelectedIndex is 0 or 1 or 2;
        this.FocusInput.IsEnabled = form;
        this.FocusDefault.IsEnabled = hasDefault;
        this.FocusPicker.IsEnabled = form || hasDefault;
        if (this.FocusPicker.SelectedItem is not ComboBoxItem { IsEnabled: true })
        {
            this.FocusPicker.SelectedItem = this.FocusAutomatic;
        }
    }

    private void ShowResult(string message)
    {
        var status = this._modelessCount switch
        {
            0 => string.Empty,
            1 => "1 modeless window open.",
            _ => $"{this._modelessCount} modeless windows open."
        };
        this.ResultText.Text = $"{message} {status}".Trim();
    }

    private async void NativeButton_Click(object sender, RoutedEventArgs args)
    {
        using var request = ModalRequest.TryStart(this);
        if (request is null)
        {
            return;
        }

        var dialog = new ContentDialog
        {
            Title = this.TitleInput.Text,
            Content = this.CreateContent().Content,
            PrimaryButtonText = Label(this.PrimaryLabel),
            SecondaryButtonText = Label(this.SecondaryLabel),
            CloseButtonText = Label(this.CloseLabel),
            DefaultButton = this.SelectedDefaultButton
        };
        await this.TrackPreviewAsync(this.NativeButton, dialog.ShowAsync(this));
    }

    private async void InAppButton_Click(object sender, RoutedEventArgs args)
    {
        using var request = ModalRequest.TryStart(this);
        if (request is null)
        {
            return;
        }

        await this.TrackPreviewAsync(this.InAppButton, this.CreateDialog().ShowAsync(this));
    }

    private async void ModalButton_Click(object sender, RoutedEventArgs args)
    {
        using var request = ModalRequest.TryStart(this);
        if (request is null)
        {
            return;
        }

        await this.TrackPreviewAsync(this.ModalButton, this.CreateWindowDialog().ShowWindowAsync(this));
    }

    private async void ModelessButton_Click(object sender, RoutedEventArgs args)
    {
        var preview = this.CreateWindowDialog().ShowWindowAsync(this, DialogWindowMode.Modeless);
        await this.TrackPreviewAsync(this.ModelessButton, preview);
    }

    private async Task TrackPreviewAsync(Button button, Task<ContentDialogResult> preview)
    {
        // A modeless preview keeps its labels while the builder is edited.
        var primary = Label(this.PrimaryLabel);
        var secondary = Label(this.SecondaryLabel);
        var modeless = button == this.ModelessButton;
        var result = string.Empty;
        if (modeless)
        {
            this._modelessCount++;
        }

        try
        {
            this.ShowResult(modeless ? string.Empty : $"{button.Content} is open.");
            var choice = (await preview) switch
            {
                ContentDialogResult.Primary => primary,
                ContentDialogResult.Secondary => secondary,
                _ => null
            };
            result = choice is null ? $"{button.Content} dismissed." : $"{button.Content} closed. You chose {choice}.";
        }
        catch (Exception error) when (error is InvalidOperationException or Win32Exception)
        {
            result = error.Message;
        }
        finally
        {
            if (modeless)
            {
                this._modelessCount--;
            }

            this.ShowResult(result);
        }
    }

    private static string Label(TextBox field)
    {
        return field.Visibility != Visibility.Visible ? string.Empty :
            string.IsNullOrWhiteSpace(field.Text) ? field.PlaceholderText : field.Text.Trim();
    }

    private ContentDialogButton SelectedDefaultButton => this.DefaultButtonPicker.SelectedIndex switch
    {
        0 => ContentDialogButton.Primary,
        1 => ContentDialogButton.Secondary,
        2 => ContentDialogButton.Close,
        _ => ContentDialogButton.None
    };

    private (object Content, TextBox? FirstInput) CreateContent()
    {
        var content = this.ContentPicker.SelectedIndex;
        switch (content)
        {
            case 1:
                return (string.Empty, null);
            case 2:
                return (string.Join("\n\n", Enumerable.Repeat(this.MessageInput.Text, 15)), null);
            case 3:
                var fileName = new TextBox { Header = "File name", Text = "Quarterly report" };
                return (ExportForm(fileName), fileName);
            case 4 or 5:
                var find = new FindInRegistryForm(expanded: content == 5);
                return (find, find.FirstInput);
            default:
                return (this.MessageInput.Text, null);
        }
    }

    private Dialog CreateDialog()
    {
        var (body, firstInput) = this.CreateContent();
        var severity = (DialogSeverity)this.SeverityPicker.SelectedIndex;
        var icon = severity == DialogSeverity.Custom ? new SymbolIconSource { Symbol = Symbol.Sync } : null;
        var severityLabel = severity == DialogSeverity.Custom ? "Sync" : null;
        var content = this.ContentPicker.SelectedIndex;
        var focus = ReferenceEquals(this.FocusPicker.SelectedItem, this.FocusInput) ? firstInput : null;
        var (defaultWidth, maxHeight) = content switch
        {
            2 or 4 or 5 => (484, 736),
            3 => (428, 480),
            _ => (428, 320)
        };
        var width = this.WidthPicker.SelectedIndex switch
        {
            1 => 360,
            2 => 484,
            3 => 600,
            _ => content is 0 or 1 ? double.NaN : defaultWidth
        };

        var dialog = new Dialog
        {
            Title = this.TitleInput.Text,
            Subject = this.SubjectInput.Text.Trim(),
            Subtitle = this.SubtitleInput.Text.Trim(),
            Content = body,
            DialogWidth = width,
            MaxDialogWidth = double.IsNaN(width) ? defaultWidth : double.PositiveInfinity,
            MaxDialogHeight = maxHeight,
            InitialFocusElement = focus,
            SelectAllOnOpen = focus is not null,
            Severity = severity,
            SeverityLabel = severityLabel,
            HeaderIconSource = icon,
            PrimaryButtonText = Label(this.PrimaryLabel),
            SecondaryButtonText = Label(this.SecondaryLabel),
            CloseButtonText = Label(this.CloseLabel),
            DefaultButton = this.SelectedDefaultButton,
            ShowDismissButton = this.ShowDismiss.IsChecked == true,
            StretchButtons = this.RightAlignButtons.IsChecked != true,
            FooterPadding = this.CompactButtonPadding.IsChecked == true ? new Thickness(24, 12, 24, 12) : new Thickness(24)
        };
        if (ReferenceEquals(this.FocusPicker.SelectedItem, this.FocusDefault))
        {
            dialog.Opened += SetInitialButton;
        }

        dialog.HelpButtonCommand = this.CreateHelpCommand(dialog);
        return dialog;
    }

    private Dialog CreateWindowDialog()
    {
        var dialog = this.CreateDialog();
        dialog.WindowTitle = this.WindowTitle;
        if (this.ShowAppIcon.IsChecked == true)
        {
            dialog.WindowIconSource = new BitmapIconSource
            {
                UriSource = new Uri("ms-appx:///Assets/Square44x44Logo.png"), ShowAsMonochrome = false
            };
        }

        dialog.DialogHeight = this.AutoHeight.IsChecked == true ? double.NaN : dialog.MaxDialogHeight;
        dialog.ShowSmokeOverlay = this.DimOwner.IsChecked == true;
        return dialog;
    }

    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [DynamicWindowsRuntimeCast(typeof(Button))]
    private static void SetInitialButton(ContentDialog sender, ContentDialogOpenedEventArgs args)
    {
        if (VisualTreeHelper.GetChildrenCount(sender) > 0 && VisualTreeHelper.GetChild(sender, 0) is FrameworkElement root
            && root.FindName($"{sender.DefaultButton}Button") is Button action)
        {
            action.Focus(FocusState.Programmatic);
        }
    }

    private XamlUICommand? CreateHelpCommand(FrameworkElement anchor)
    {
        if (this.ShowHelp.IsChecked != true)
        {
            return null;
        }

        var help = new XamlUICommand();
        help.ExecuteRequested += (_, _) => new Flyout
        {
            Content = new TextBlock
            {
                Text = "This is a preview. No files or registry keys are changed.", TextWrapping = TextWrapping.Wrap, MaxWidth = 240
            }
        }.ShowAt(anchor);
        return help;
    }

    private static StackPanel ExportForm(TextBox name)
    {
        return new()
        {
            Spacing = 8,
            Children =
            {
                name,
                new ComboBox
                {
                    Header = "File format", ItemsSource = new[] { "PDF document", "Excel workbook" },
                    SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch
                },
                new CheckBox { Content = "Include report notes" }
            }
        };
    }
}
