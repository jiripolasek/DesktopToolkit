// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;
using WinRT;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed record DialogFindOptions
{
    public string Query { get; set; } = string.Empty;
    public int ScopeIndex { get; set; }
    public bool KeyNames { get; set; } = true;
    public bool ValueNames { get; set; } = true;
    public bool ValueData { get; set; } = true;
    public bool Notes { get; set; }
    public bool WholeString { get; set; }
    public bool MatchCase { get; set; }
    public string ValueTypes { get; set; } = string.Empty;
    public int ActivityIndex { get; set; }
    public int ModifiedIndex { get; set; }
}

public sealed partial class DialogFindExample : Page
{
    private DialogLayout? _activeLayout;
    private DialogFindOptions _options = new();

    public DialogFindExample()
    {
        this.InitializeComponent();
        this.UpdateScope();
        this.ResultText.Text = "Expand More filters to try automatic window sizing.";
    }

    [DynamicWindowsRuntimeCast(typeof(TextBox))]
    private void Query_Loaded(object sender, RoutedEventArgs args)
    {
        if (this._activeLayout is { } layout)
        {
            layout.InitialFocusElement = (TextBox)sender;
        }
    }

    public FrameworkElement TakeSampleControls()
    {
        this.SampleLayout.Children.Remove(this.SampleOptions);
        return this.SampleOptions;
    }

    private void LaunchButtons_SizeChanged(object sender, SizeChangedEventArgs args)
    {
        this.LaunchButtons.Orientation = args.NewSize.Width < 400 ? Orientation.Vertical : Orientation.Horizontal;
    }

    [DynamicWindowsRuntimeCast(typeof(Grid))]
    [DynamicWindowsRuntimeCast(typeof(ComboBox))]
    private void Filters_SizeChanged(object sender, SizeChangedEventArgs args)
    {
        var grid = (Grid)sender;
        var stacked = args.NewSize.Width < 320;
        var activity = (ComboBox)grid.Children[0];
        var modified = (ComboBox)grid.Children[1];
        Grid.SetColumnSpan(activity, stacked ? 2 : 1);
        Grid.SetColumnSpan(modified, stacked ? 2 : 1);
        Grid.SetRow(modified, stacked ? 1 : 0);
        Grid.SetColumn(modified, stacked ? 0 : 1);
        grid.RowSpacing = stacked ? 8 : 0;
    }

    private void UpdateScope()
    {
        var scope = this._options.ScopeIndex == 0 ? "Current key and subkeys" : "All hives on this computer";
        this.ScopeSummary.Text = string.IsNullOrWhiteSpace(this._options.Query)
            ? scope
            : $"{scope} - {this._options.Query.Trim()}";
    }

    private void SetControlsEnabled(bool enabled)
    {
        this.IsEnabled = enabled;
        foreach (var option in this.SampleOptions.Children.OfType<CheckBox>())
        {
            option.IsEnabled = enabled;
        }
    }

    private async void ShowInApp_Click(object sender, RoutedEventArgs args)
    {
        await this.ShowAsync(windowMode: null);
    }

    private async void ShowWindow_Click(object sender, RoutedEventArgs args)
    {
        await this.ShowAsync(DialogWindowMode.Modal);
    }

    private async void ShowModelessWindow_Click(object sender, RoutedEventArgs args)
    {
        // Keep the rest of the Gallery available while editing this search.
        this.SetControlsEnabled(false);
        this.ResultText.Text = "Close the modeless window to start another search.";
        try
        {
            await this.ShowAsync(DialogWindowMode.Modeless);
        }
        finally
        {
            this.SetControlsEnabled(true);
        }
    }

    [DynamicWindowsRuntimeCast(typeof(DataTemplate))]
    private async Task ShowAsync(DialogWindowMode? windowMode)
    {
        var draft = this._options with { };
        var size = new Size(484, 736);
        // Give each host its own controls and automation peers.
        var layout = new DialogLayout
        {
            Title = "Find in registry",
            PreferredWidth = size.Width,
            PrimaryButtonText = "Find",
            WindowTitle = "Desktop Toolkit Gallery",
            AutoSizeWindowHeight = true,
            ContentTemplate = (DataTemplate)this.Resources["FindForm"],
            Content = draft,
            StretchButtons = this.RightAlignButtons.IsChecked != true,
            WindowIconSource = windowMode.HasValue && this.ShowAppIcon.IsChecked == true
                ? new BitmapIconSource { UriSource = new Uri("ms-appx:///Assets/Square44x44Logo.png"), ShowAsMonochrome = false }
                : null,
            ShowSmokeOverlay = this.DimOwner.IsChecked == true
        };
        if (this.CompactButtonPadding.IsChecked == true)
        {
            layout.FooterPadding = new Thickness(24, 12, 24, 12);
        }

        var presenter = new DialogPresenter(this);
        ContentDialogResult result;
        this._activeLayout = layout;
        try
        {
            result = windowMode is { } mode
                ? await presenter.ShowWindowAsync(layout, size, mode)
                : await presenter.ShowAsync(layout, size.Width);
        }
        catch (InvalidOperationException error)
        {
            this.ResultText.Text = error.Message;
            return;
        }
        finally
        {
            this._activeLayout = null;
        }

        if (result == ContentDialogResult.Primary)
        {
            this._options = draft;
            this.UpdateScope();
            this.ResultText.Text = "Search settings applied to the preview.";
        }
        else
        {
            this.ResultText.Text = "Search canceled.";
        }
    }
}
