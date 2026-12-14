// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class HexEditorHighlightsExample : Page, IDisposable
{
    // A mono WAVE file with 32 unsigned 8-bit samples.
    private readonly MemoryStream _source = new(
        [
            0x52, 0x49, 0x46, 0x46, 0x44, 0, 0, 0, 0x57, 0x41, 0x56, 0x45,
            0x66, 0x6D, 0x74, 0x20, 16, 0, 0, 0, 1, 0, 1, 0,
            0x40, 0x1F, 0, 0, 0x40, 0x1F, 0, 0, 1, 0, 8, 0,
            0x64, 0x61, 0x74, 0x61, 32, 0, 0, 0,
            128, 152, 173, 187, 192, 187, 173, 152, 128, 104, 83, 69, 64, 69, 83, 104,
            128, 152, 173, 187, 192, 187, 173, 152, 128, 104, 83, 69, 64, 69, 83, 104,
        ], writable: false);

    public HexEditorHighlightsExample()
    {
        this.InitializeComponent();
        this.Editor.Document = new HexDocument(this._source);
        this.ShowFields();
    }

    public void Dispose()
    {
        this.Editor.Document = null;
        this._source.Dispose();
    }

    private void ShowFields()
    {
        this.Editor.Highlights.Clear();
        this.Editor.Highlights.Add(new HexEditorHighlight(0x0C, 24));
        var samples = new SolidColorBrush(Colors.Goldenrod) { Opacity = 0.32 };
        this.Editor.Highlights.Add(new HexEditorHighlight(0x2C, 32, samples));
        this.Ranges.Text = "Format chunk (0x0C-0x23) and audio samples (0x2C-0x4B)";
    }

    private void OnMarkSelection(object sender, RoutedEventArgs args)
    {
        var start = this.Editor.SelectionStart;
        var length = this.Editor.SelectionLength;
        this.Editor.Highlights.Clear();
        this.Editor.Highlights.Add(new HexEditorHighlight(start, length));
        this.Ranges.Text = $"Highlighted range (0x{start:X2}-0x{start + length - 1:X2})";
    }

    private void OnClear(object sender, RoutedEventArgs args)
    {
        this.Editor.Highlights.Clear();
        this.Ranges.Text = "No highlighted ranges";
    }

    private void OnRestore(object sender, RoutedEventArgs args) => this.ShowFields();
}
