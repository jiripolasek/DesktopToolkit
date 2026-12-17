// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Controls.Samples;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.DialogsDevApp;

public sealed partial class App : Application
{
    private Window? _window;

    public App() => this.InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var builder = new DialogBuilderExample { WindowTitle = "Dialog tester" };
        var options = builder.TakeSampleControls();
        Grid.SetColumn(options, 1);
        var preview = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = new GridLength(220) } },
            ColumnSpacing = 24,
            Children = { builder, options }
        };
        var theme = new ComboBox
        {
            Header = "Theme", ItemsSource = new[] { "System", "Light", "Dark" }, SelectedIndex = 0
        };
        var panel = new StackPanel
        {
            Spacing = 16,
            Padding = new Thickness(24),
            MaxWidth = 880,
            MinWidth = 600,
            Children =
            {
                new TextBlock { Text = "Dialog tester", FontSize = 26, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold },
                theme,
                preview
            }
        };
        var viewer = new ScrollViewer
        {
            Content = panel,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollMode = ScrollMode.Auto,
            HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
        theme.SelectionChanged += (_, _) => viewer.RequestedTheme = (ElementTheme)theme.SelectedIndex;
        this._window = new Window { Title = builder.WindowTitle, Content = viewer };
        this._window.Activate();
    }
}
