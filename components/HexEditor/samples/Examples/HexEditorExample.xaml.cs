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

    public HexEditorExample()
    {
        this.InitializeComponent();
        this.Editor.Document = new HexDocument(this._source);
        this.EditingMode.SelectedIndex = 0;
        this.ApplyLocalizedText();
        WinUIResourceStrings.ObserveChanges(this, this.ApplyLocalizedText);
    }

    public FrameworkElement TakeSampleControls()
    {
        this.SampleLayout.Children.Remove(this.Options);
        return this.Options;
    }

    public void Dispose()
    {
        this.Editor.Document = null;
        this._source.Dispose();
    }

    private static int GetColumnBandSize(int selectedIndex) => selectedIndex switch
    {
        1 => 1,
        2 => 4,
        _ => 0,
    };

    private static int GetByteSeparatorInterval(double value) => value is >= 1 and < 16 ? (int)value : 0;

    private void OnEditingModeChanged(object sender, SelectionChangedEventArgs args)
    {
        this.Editor.IsFixedLength = this.EditingMode.SelectedIndex == 1;
        this.Editor.IsReadOnly = this.EditingMode.SelectedIndex == 2;
    }

    private void ApplyLocalizedText()
    {
        this.ShowHighlights.Header = WinUIResourceStrings.Get("SampleShowHighlights");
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
