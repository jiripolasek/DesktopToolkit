// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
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
    private readonly DialogLayout _layout;
    private DialogFindOptions _options = new();

    [DynamicWindowsRuntimeCast(typeof(DataTemplate))]
    public DialogFindExample()
    {
        this.InitializeComponent();
        this._layout = new DialogLayout
        {
            Title = "Find in registry",
            PrimaryButtonText = "Find",
            WindowTitle = "Desktop Toolkit Gallery",
            ContentTemplate = (DataTemplate)this.Resources["FindForm"],
        };
    }

    [DynamicWindowsRuntimeCast(typeof(TextBox))]
    private void Query_Loaded(object sender, RoutedEventArgs args)
    {
        this._layout.InitialFocusElement = (TextBox)sender;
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
        // Only this example needs to wait before reusing its layout.
        this.IsEnabled = false;
        try
        {
            await this.ShowAsync(DialogWindowMode.Modeless);
        }
        finally
        {
            this.IsEnabled = true;
        }
    }

    private async Task ShowAsync(DialogWindowMode? windowMode)
    {
        var draft = this._options with { };
        this._layout.Content = draft;
        this._layout.ShowSmokeOverlay = this.DimOwner.IsChecked == true;
        var presenter = new DialogPresenter(this);
        ContentDialogResult result;
        try
        {
            result = windowMode is { } mode
                ? await presenter.ShowWindowAsync(this._layout, new Size(484, 680), mode)
                : await presenter.ShowAsync(this._layout);
        }
        catch (InvalidOperationException error)
        {
            this.ResultText.Text = error.Message;
            return;
        }

        if (result == ContentDialogResult.Primary)
        {
            this._options = draft;
            var scope = draft.ScopeIndex == 0 ? "the current key and subkeys" : "all hives";
            var query = string.IsNullOrWhiteSpace(draft.Query) ? "filters only" : draft.Query.Trim();
            this.ResultText.Text = $"Search configured for {scope} ({query}).";
        }
        else
        {
            this.ResultText.Text = "Search canceled.";
        }
    }
}
