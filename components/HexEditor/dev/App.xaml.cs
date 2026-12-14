// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using ByteEditor = JPSoftworks.DesktopToolkit.Controls.HexEditor;

namespace JPSoftworks.DesktopToolkit.Controls.HexEditorDevApp;

public partial class App : Application
{
    private Window? _window;

    public App()
    {
        this.InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var arguments = Environment.GetCommandLineArgs().Skip(1).ToList();
        string? report = null;
        var check = arguments.IndexOf("--self-test");
        if (check >= 0)
        {
            report = arguments[check + 1];
            arguments.RemoveRange(check, 2);
        }

        Stream source = arguments.Count > 0
            ? File.OpenRead(arguments[0])
            : new MemoryStream(Enumerable.Range(0, 256).Select(i => (byte)i).ToArray());
        if (report is not null)
        {
            this.Resources["HexEditorOffsetBrush"] = new SolidColorBrush(Microsoft.UI.Colors.CornflowerBlue);
        }

        var editor = new ByteEditor { Document = new HexDocument(source), ColumnBandSize = 4 };
        AutomationProperties.SetAutomationId(editor, "SampleHexEditor");
        var host = new Grid { Padding = new Thickness(12), RowSpacing = 8 };
        host.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        host.RowDefinitions.Add(new RowDefinition());
        var options = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        var mode = new ComboBox { ItemsSource = new[] { "Editable", "Fixed length", "Read-only" }, SelectedIndex = 0 };
        AutomationProperties.SetName(mode, "Editing mode");
        mode.SelectionChanged += (_, _) =>
        {
            editor.IsFixedLength = mode.SelectedIndex == 1;
            editor.IsReadOnly = mode.SelectedIndex == 2;
        };
        var bands = new CheckBox { Content = "Column bands", IsChecked = true };
        bands.Checked += (_, _) => editor.ColumnBandSize = 4;
        bands.Unchecked += (_, _) => editor.ColumnBandSize = 0;
        var statusBar = new CheckBox { Content = "Status bar", IsChecked = true };
        statusBar.Checked += (_, _) => editor.ShowStatusBar = true;
        statusBar.Unchecked += (_, _) => editor.ShowStatusBar = false;
        var goTo = new Button { Content = "Go to offset\u2026" };
        goTo.Click += async (_, _) => await editor.GoToOffsetAsync();
        var maxLength = new TextBox { PlaceholderText = "Unlimited", Width = 120, MaxLength = 19 };
        AutomationProperties.SetName(maxLength, "Maximum length in bytes");
        ToolTipService.SetToolTip(maxLength, "Zero or empty allows any length.");
        maxLength.BeforeTextChanging += static (sender, args) =>
            args.Cancel = args.NewText.Length != 0 && !long.TryParse(args.NewText, System.Globalization.NumberStyles.None, null, out _);
        maxLength.TextChanged += (_, _) => editor.MaxLength = maxLength.Text.Length == 0 ? 0 : long.Parse(maxLength.Text);
        options.Children.Add(mode);
        options.Children.Add(bands);
        options.Children.Add(statusBar);
        options.Children.Add(new TextBlock { Text = "Max bytes", VerticalAlignment = VerticalAlignment.Center });
        options.Children.Add(maxLength);
        options.Children.Add(goTo);
        host.Children.Add(options);
        Grid.SetRow(editor, 1);
        var brush = new SolidColorBrush(Microsoft.UI.Colors.DarkOrange);
        if (report is not null)
        {
            var style = new Style { TargetType = typeof(ByteEditor), BasedOn = (Style)this.Resources["DefaultHexEditorStyle"] };
            style.Setters.Add(new Setter(ByteEditor.InactiveSelectionBorderBrushProperty, brush));
            style.Setters.Add(new Setter(Control.FontSizeProperty, 16.0));
            editor.Style = style;
        }

        host.Children.Add(editor);
        this._window = new Window { Title = "Hex editor sample", Content = host };
        this._window.AppWindow.Resize(new Windows.Graphics.SizeInt32(900, 460));
        this._window.Closed += (_, _) => source.Dispose();
        if (report is not null)
        {
            host.Loaded += async (_, _) =>
            {
                try
                {
                    await Task.Yield();
                    host.UpdateLayout();
                    await CheckEditorAsync(host, editor, brush);
                    await CheckModesAndNavigationAsync(host, editor);
                    await CheckFieldStyleAsync(host, editor);
                    await CheckSelectionChangedAsync(host);
                    await CheckSharedHistoryAsync(host);
                    await CheckPasteNotificationFailuresAsync(host);
                    await CheckDragAutoscrollAsync(host);
                    await CheckScrollToOffsetAsync(host);
                    await CheckBytesPerRowAsync(host);
                    await CheckAutoRowWidthAsync(host);
                    await CheckLargeRowOffsetsAsync(host);
                    await CheckTemplateReplacementAsync(host);
                    await CheckReentrantTemplateReplacementAsync(host);
                    await CheckTemplatePasteAsync(host);
                    await CheckCustomTemplateInputAsync(host);
                    await CheckCurrentStylingAsync(host);
                    await CheckHostHighlightsAsync(host);
                    await CheckAppendHoverAsync(host);
                    await CheckPartialBottomRowAsync(host);
                    await CheckSharedViewportAsync(host, editor);
                    CheckLocalizedText(editor);
                    File.WriteAllText(
                        report,
                        $"PASS. {editor.Document!.Length:N0} bytes. Field and plain styles, spacing, column headings and bands, caret styling and separators, partial bottom row, template replacement and input, light and dark themes, mirrored selection, selection events, shared history, notification failures on undo and paste, drag autoscroll, viewport scrolling, variable row widths, 64-bit reflow, host highlights, insertion caret and append hover, far navigation, editing modes, shared documents, localization and UI Automation.");
                }
                catch (Exception ex)
                {
                    File.WriteAllText(report, ex.ToString());
                    Environment.ExitCode = 1;
                }

                this._window.Close();
            };
        }

        this._window.Activate();
    }
}
