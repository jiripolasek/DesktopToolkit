// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class HexEditorSelectionExample : Page, IDisposable
{
    private const int RecordSize = 16;
    private readonly MemoryStream _source = new();
    private readonly HexDocument _document;

    public HexEditorSelectionExample()
    {
        this.InitializeComponent();
        for (var index = 1; index <= 32; index++)
        {
            this._source.Write(Encoding.ASCII.GetBytes($"Record {index:D2} | {index * 100:D4}"));
        }

        this._document = new HexDocument(this._source);
        this.Editor.Document = this._document;
        this.Editor.SelectionChanged += this.OnSelectionChanged;
        this.Editor.Highlight(0, RecordSize);
    }

    public void Dispose()
    {
        this.Editor.SelectionChanged -= this.OnSelectionChanged;
        this.Editor.Document = null;
        this._source.Dispose();
    }

    private void OnSelectRecord(object sender, RoutedEventArgs args)
    {
        this.Editor.Highlight(16 * RecordSize, RecordSize);
    }

    private void OnScrollToStart(object sender, RoutedEventArgs args)
    {
        this.Editor.ScrollToOffset(0);
    }

    private void OnShowSelection(object sender, RoutedEventArgs args)
    {
        this.Editor.ScrollToOffset(this.Editor.SelectionStart);
    }

    private void OnSelectionChanged(object? sender, EventArgs args)
    {
        var start = this.Editor.SelectionStart;
        var length = this.Editor.SelectionLength;
        Span<byte> preview = stackalloc byte[(int)Math.Min(length, RecordSize)];
        this._document.Read(start, preview);
        var suffix = length > preview.Length ? "..." : string.Empty;
        this.Inspector.Text = $"Offset 0x{start:X4}   Length {length}   ASCII   {Encoding.ASCII.GetString(preview)}{suffix}";
    }
}
