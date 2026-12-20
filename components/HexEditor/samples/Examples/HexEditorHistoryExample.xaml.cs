// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class HexEditorHistoryExample : Page, IDisposable
{
    private const int StatusOffset = 8;
    private readonly MemoryStream _source = new("Status: DRAFT   Revision: 0001  "u8.ToArray(), writable: false);

    public HexEditorHistoryExample()
    {
        this.InitializeComponent();
        this.ResetDraft();
    }

    public void Dispose()
    {
        this.DetachDocument();
        this._source.Dispose();
    }

    private void ResetDraft()
    {
        this.DetachDocument();
        var document = new HexDocument(this._source, isFixedLength: true);
        this.Editor.Document = document;
        this.Preview.Document = document;
        document.Changed += this.OnDocumentChanged;
        this.UpdateHistory();
    }

    private void DetachDocument()
    {
        if (this.Editor.Document is { } document)
        {
            document.Changed -= this.OnDocumentChanged;
        }

        this.Editor.Document = null;
        this.Preview.Document = null;
    }

    private void OnSetFinal(object sender, RoutedEventArgs args)
    {
        this.Editor.Document!.Replace(StatusOffset, remove: 5, insert: "FINAL"u8);
    }

    private void OnUndo(object sender, RoutedEventArgs args)
    {
        this.Editor.Undo();
    }

    private void OnRedo(object sender, RoutedEventArgs args)
    {
        this.Editor.Redo();
    }

    private void OnReset(object sender, RoutedEventArgs args)
    {
        this.ResetDraft();
    }

    private void OnDocumentChanged(object? sender, HexDocumentChangedEventArgs args)
    {
        this.UpdateHistory();
    }

    private void UpdateHistory()
    {
        var document = this.Editor.Document!;
        Span<byte> status = stackalloc byte[5];
        document.Read(StatusOffset, status);
        this.SetFinalButton.IsEnabled = !status.SequenceEqual("FINAL"u8);
        this.UndoButton.IsEnabled = this.Editor.CanUndo;
        this.RedoButton.IsEnabled = this.Editor.CanRedo;
        this.DraftState.Text = document.IsModified ? "Read-only view (modified)" : "Read-only view (original)";
    }
}
