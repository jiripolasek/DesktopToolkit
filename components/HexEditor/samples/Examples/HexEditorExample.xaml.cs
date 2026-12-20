// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class HexEditorExample : Page, IDisposable
{
    private readonly MemoryStream _source = new(Enumerable.Range(0, 512).Select(value => (byte)(value % 256)).ToArray(), writable: false);
    private readonly long _widthToken;

    public HexEditorExample()
    {
        this.InitializeComponent();
        this.Editor.Document = new HexDocument(this._source);
        this.EditingMode.SelectedIndex = 0;
        this.RowWidth.SelectedIndex = 1;
        this._widthToken = this.Editor.RegisterPropertyChangedCallback(
            HexEditor.ActualBytesPerRowProperty, (_, _) => this.UpdateRowWidthHeader());
        this.ApplyLocalizedText();
        WinUIResourceStrings.ObserveChanges(this, this.ApplyLocalizedText);
    }

    public void Dispose()
    {
        this.Editor.UnregisterPropertyChangedCallback(HexEditor.ActualBytesPerRowProperty, this._widthToken);
        this.Editor.Document = null;
        this._source.Dispose();
    }

    public FrameworkElement TakeSampleControls()
    {
        this.SampleLayout.Children.Remove(this.Options);
        return this.Options;
    }

    private static int GetColumnBandSize(int selectedIndex)
    {
        return selectedIndex switch
        {
            1 => 1,
            2 => 4,
            _ => 0,
        };
    }

    private void OnRowWidthChanged(object sender, SelectionChangedEventArgs args)
    {
        var index = this.RowWidth.SelectedIndex;
        if (index is >= 0 and <= 2)
        {
            this.Editor.BytesPerRow = index switch { 0 => 8, 2 => 32, _ => 16 };
        }

        this.Editor.BytesPerRowMode = index switch
        {
            3 => HexEditorBytesPerRowMode.Auto,
            4 => HexEditorBytesPerRowMode.PowerOfTwo,
            5 => HexEditorBytesPerRowMode.MultipleOfEight,
            _ => HexEditorBytesPerRowMode.Fixed
        };
        this.UpdateRowWidthHeader();
    }

    private void UpdateRowWidthHeader()
    {
        this.RowWidth.Header = this.Editor.BytesPerRowMode == HexEditorBytesPerRowMode.Fixed
            ? WinUIResourceStrings.Get("SampleBytesPerRow")
            : WinUIResourceStrings.FormatDefault("SampleActualBytesPerRow", this.Editor.ActualBytesPerRow);
    }

    private static double GetMaximumSeparatorInterval(int bytesPerRow)
    {
        return bytesPerRow - 1;
    }

    private static int GetByteSeparatorInterval(double value)
    {
        return value >= 1 ? (int)value : 0;
    }

    private void OnEditingModeChanged(object sender, SelectionChangedEventArgs args)
    {
        this.Editor.IsFixedLength = this.EditingMode.SelectedIndex == 1;
        this.Editor.IsReadOnly = this.EditingMode.SelectedIndex == 2;
    }

    private void ApplyLocalizedText()
    {
        this.ShowHighlights.Header = WinUIResourceStrings.Get("SampleShowHighlights");
        this.UpdateRowWidthHeader();
        this.FitWidth.Content = WinUIResourceStrings.Get("SampleFitWidth");
        this.PowerOfTwo.Content = WinUIResourceStrings.Get("SamplePowerOfTwo");
        this.MultipleOfEight.Content = WinUIResourceStrings.Get("SampleMultipleOfEight");
        this.ColumnBands.Header = WinUIResourceStrings.Get("SampleColumnBands");
        this.BandsOff.Content = WinUIResourceStrings.Get("SampleBandsOff");
        this.BandsByByte.Content = WinUIResourceStrings.Get("SampleBandsByByte");
        this.BandsByFour.Content = WinUIResourceStrings.Get("SampleBandsByFour");
        this.SeparatorInterval.Header = WinUIResourceStrings.Get("SampleSeparatorInterval");
        this.ShowCurrentPosition.Header = WinUIResourceStrings.Get("SampleShowCurrentPosition");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    private void OnShowCurrentPositionToggled(object sender, RoutedEventArgs args)
    {
        if (this.ShowCurrentPosition.IsOn)
        {
            this.Editor.Style = (Style)this.Resources["CurrentPositionExampleStyle"];
        }
        else
        {
            this.Editor.ClearValue(StyleProperty);
        }
    }

    private void OnShowHighlightsToggled(object sender, RoutedEventArgs args)
    {
        this.Editor.Highlights.Clear();
        if (this.ShowHighlights.IsOn)
        {
            this.Editor.Highlights.Add(new HexEditorHighlight(4, 8));
            var fieldBackground = new SolidColorBrush(Colors.Goldenrod) { Opacity = 0.32 };
            this.Editor.Highlights.Add(new HexEditorHighlight(0x1C, 16, fieldBackground));
        }
    }

    private async void OnGoToOffset(object sender, RoutedEventArgs args)
    {
        await this.Editor.GoToOffsetAsync();
    }
}
