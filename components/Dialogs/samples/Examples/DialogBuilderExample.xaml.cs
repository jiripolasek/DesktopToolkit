// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using WinRT;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class DialogBuilderExample : Page
{
    private const string DefaultTitle = "Replace report preset?";
    private string _suggestedTitle = DefaultTitle;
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
        this.UpdateActions();
        this.TitleInput.Text = DefaultTitle;
        this.SubjectInput.Text = string.Empty;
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
        var form = this.ContentPicker.SelectedIndex >= 3;
        this.DefaultButtonPicker.SelectedItem = primary && (form || !close) ? this.DefaultPrimary : this.DefaultClose;
        this.UpdateFocusOptions();
    }

    private void DefaultButtonPicker_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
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

    private async void Show_Click(object sender, RoutedEventArgs args)
    {
        var button = (Button)sender;
        var modeless = button == this.ModelessButton;
        var result = string.Empty;
        if (modeless)
        {
            this._modelessCount++;
        }

        try
        {
            this.ShowResult(modeless ? string.Empty : $"{button.Content} is open.");
            var choice = await this.ShowAsync(button);
            result = choice is null ? $"{button.Content} dismissed." : $"{button.Content} closed. You chose {choice}.";
        }
        catch (InvalidOperationException error)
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

    private async Task<string?> ShowAsync(Button button)
    {
        var presenter = new DialogPresenter(this);
        var severity = (DialogSeverity)this.SeverityPicker.SelectedIndex;
        var icon = severity == DialogSeverity.Custom ? new SymbolIconSource { Symbol = Symbol.Sync } : null;
        var severityLabel = severity == DialogSeverity.Custom ? "Sync" : null;
        var content = this.ContentPicker.SelectedIndex;
        var firstInput = content switch
        {
            3 => new TextBox { Header = "File name", Text = "Quarterly report" },
            4 or 5 => new TextBox { Header = "Find what" },
            _ => null
        };
        object body = content switch
        {
            1 => string.Empty,
            2 => string.Join("\n\n", Enumerable.Repeat(this.MessageInput.Text, 15)),
            3 => ExportForm(firstInput!),
            4 or 5 => this.FindForm(firstInput!, expanded: content == 5),
            _ => this.MessageInput.Text
        };
        var focus = ReferenceEquals(this.FocusPicker.SelectedItem, this.FocusInput) ? firstInput : null;
        var focusDefault = ReferenceEquals(this.FocusPicker.SelectedItem, this.FocusDefault);
        var primary = Label(this.PrimaryLabel);
        var secondary = Label(this.SecondaryLabel);
        var close = Label(this.CloseLabel);
        var defaultButton = this.DefaultButtonPicker.SelectedIndex switch
        {
            0 => ContentDialogButton.Primary,
            1 => ContentDialogButton.Secondary,
            2 => ContentDialogButton.Close,
            _ => ContentDialogButton.None
        };
        var width = this.WidthPicker.SelectedIndex switch
        {
            1 => 360,
            2 => 484,
            3 => 600,
            _ => content is 4 or 5 ? 484 : 428
        };
        var autoWidth = firstInput is null && this.WidthPicker.SelectedIndex == 0;

        string? SelectedAction(ContentDialogResult result)
        {
            return result switch
            {
                ContentDialogResult.Primary => primary,
                ContentDialogResult.Secondary => secondary,
                _ => null
            };
        }

        var stretch = this.RightAlignButtons.IsChecked != true;
        var padding = this.CompactButtonPadding.IsChecked == true ? new Thickness(24, 12, 24, 12) : new Thickness(24);
        if (button == this.NativeButton)
        {
            var dialog = new Dialog(this.TitleInput.Text, body, primary, close, defaultButton)
            {
                SecondaryButtonText = secondary,
                Severity = severity,
                SeverityLabel = severityLabel,
                HeaderIconSource = icon,
                InitialFocusElement = focus,
                SelectAllOnOpen = focus is not null,
                ShowDismissButton = this.ShowDismiss.IsChecked == true,
                StretchButtons = stretch,
                FooterPadding = padding
            };
            dialog.HelpButtonCommand = this.CreateHelpCommand(dialog);
            return SelectedAction(await this.ShowNativeAsync(presenter, dialog, width, autoWidth, focusDefault));
        }

        var height = content switch { 3 => 480, 4 or 5 => 736, _ => 320 };
        var layout = new DialogLayout
        {
            Title = this.TitleInput.Text,
            Subject = this.SubjectInput.Text.Trim(),
            Content = body,
            PreferredWidth = autoWidth ? double.NaN : width,
            AutoSizeWindowWidth = autoWidth,
            InitialFocusElement = focus,
            SelectAllOnOpen = focus is not null,
            Severity = severity,
            SeverityLabel = severityLabel,
            HeaderIconSource = icon,
            PrimaryButtonText = primary,
            SecondaryButtonText = secondary,
            CloseButtonText = close,
            DefaultButton = defaultButton,
            ShowDismissButton = this.ShowDismiss.IsChecked == true,
            StretchButtons = stretch,
            FooterPadding = padding
        };
        if (focusDefault)
        {
            layout.Loaded += SetInitialButton;
        }

        layout.HelpButtonCommand = this.CreateHelpCommand(layout);
        if (button == this.InAppButton)
        {
            return SelectedAction(await presenter.ShowAsync(layout, width));
        }

        layout.WindowTitle = this.WindowTitle;
        if (this.ShowAppIcon.IsChecked == true)
        {
            layout.WindowIconSource = new BitmapIconSource
            {
                UriSource = new Uri("ms-appx:///Assets/Square44x44Logo.png"), ShowAsMonochrome = false
            };
        }

        layout.AutoSizeWindowHeight = this.AutoHeight.IsChecked == true;
        layout.ShowSmokeOverlay = this.DimOwner.IsChecked == true;
        var mode = button == this.ModalButton ? DialogWindowMode.Modal : DialogWindowMode.Modeless;
        return SelectedAction(await presenter.ShowWindowAsync(layout, new Size(width, height), mode));
    }

    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [DynamicWindowsRuntimeCast(typeof(Button))]
    private static void SetInitialButton(object sender, RoutedEventArgs args)
    {
        var layout = (DialogLayout)sender;
        if (VisualTreeHelper.GetChild(layout, 0) is FrameworkElement root)
        {
            layout.InitialFocusElement = root.FindName($"PART_{layout.DefaultButton}Button") as Button;
        }
    }

    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [DynamicWindowsRuntimeCast(typeof(Button))]
    private async Task<ContentDialogResult> ShowNativeAsync(
        DialogPresenter presenter,
        Dialog dialog,
        double width,
        bool autoWidth,
        bool focusDefault)
    {
        var root = this.XamlRoot;
        var body = (FrameworkElement)dialog.Content;
        dialog.Resources["ContentDialogMaxWidth"] = width + 2;
        dialog.Resources["ContentDialogMinWidth"] = 0d;
        dialog.MaxBodyWidth = width - 48;

        void SizeBody(XamlRoot sender, XamlRootChangedEventArgs? args)
        {
            // Reserve the same owner margin and horizontal padding as the in-app layout.
            body.MinWidth = Math.Max(0, Math.Min(autoWidth ? 320 : width, sender.Size.Width - 32) - 48);
        }

        var focusPending = focusDefault && dialog.DefaultButton != ContentDialogButton.None;
        if (focusPending)
        {
            dialog.Opened += OnOpened;
            dialog.Closed += OnClosed;
        }

        void OnOpened(ContentDialog sender, ContentDialogOpenedEventArgs args)
        {
            // The body can finish loading after the native dialog opens.
            body.Loaded += OnBodyLoaded;
            if (body.IsLoaded)
            {
                QueueFocus();
            }
        }

        void OnBodyLoaded(object sender, RoutedEventArgs args)
        {
            QueueFocus();
        }

        void QueueFocus()
        {
            dialog.DispatcherQueue.TryEnqueue(
                DispatcherQueuePriority.Low, () =>
                {
                    if (focusPending
                        && body.IsLoaded
                        && body.XamlRoot == dialog.XamlRoot
                        && VisualTreeHelper.GetParent(body) is FrameworkElement host
                        && host.FindName($"{dialog.DefaultButton}Button") is Button action)
                    {
                        StopWaiting();
                        action.Focus(FocusState.Programmatic);
                    }
                });
        }

        void OnClosed(ContentDialog sender, ContentDialogClosedEventArgs args)
        {
            StopWaiting();
        }

        void StopWaiting()
        {
            focusPending = false;
            body.Loaded -= OnBodyLoaded;
            dialog.Opened -= OnOpened;
            dialog.Closed -= OnClosed;
        }

        SizeBody(root, null);
        root.Changed += SizeBody;
        try
        {
            return await presenter.ShowAsync(dialog);
        }
        finally
        {
            StopWaiting();
            root.Changed -= SizeBody;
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

    private static ComboBox Picker(string header, params string[] choices)
    {
        return new() { Header = header, ItemsSource = choices, SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    private static StackPanel ExportForm(TextBox name)
    {
        return new()
        {
            Spacing = 8,
            Children =
            {
                name, Picker("File format", "PDF document", "Excel workbook"), new CheckBox { Content = "Include report notes" }
            }
        };
    }

    private StackPanel FindForm(TextBox query, bool expanded)
    {
        return new()
        {
            Spacing = 12,
            Children =
            {
                query,
                Picker("Search in", "Current key and subkeys", "All hives on this computer"),
                Row(
                    new CheckBox { Content = "Key names", IsChecked = true },
                    new CheckBox { Content = "Value names", IsChecked = true }),
                Row(new CheckBox { Content = "Value data", IsChecked = true }, new CheckBox { Content = "Match case" }),
                new Expander
                {
                    Header = "More filters",
                    IsExpanded = expanded,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Content = new StackPanel
                    {
                        Spacing = 8,
                        Children =
                        {
                            new TextBox { Header = "Value types", PlaceholderText = "REG_SZ, REG_DWORD" },
                            this.FilterFields()
                        }
                    }
                }
            }
        };
    }

    private Grid FilterFields()
    {
        var row = Row(Picker("My activity", "Any activity", "Edited"), Picker("Last modified", "Any time", "Last hour"));
        row.SizeChanged += this.Fields_SizeChanged;
        return row;
    }

    private static Grid Row(FrameworkElement first, FrameworkElement second)
    {
        Grid.SetColumn(second, 1);
        return new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition() }, ColumnSpacing = 12, Children = { first, second }
        };
    }
}
