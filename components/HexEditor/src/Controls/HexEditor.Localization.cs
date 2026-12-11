// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls;

public partial class HexEditor
{
    private void ApplyLocalizedText()
    {
        WinUIResourceStrings.SetDefaultAutomationName(this, WinUIResourceStrings.Get("EditorName"));
        this._goToOffsetItem.Text = WinUIResourceStrings.Get("GoToOffsetMenu");
        this._copyOffsetItem.Text = WinUIResourceStrings.Get("CopyOffset");
        this._undoItem.Text = WinUIResourceStrings.Get("Undo");
        this._redoItem.Text = WinUIResourceStrings.Get("Redo");
        this._copyHexItem.Text = WinUIResourceStrings.Get("CopyHex");
        this._copyAsciiItem.Text = WinUIResourceStrings.Get("CopyAscii");
        this._pasteItem.Text = WinUIResourceStrings.Get("Paste");
        this._pasteOverwriteItem.Text = WinUIResourceStrings.Get("PasteOverwrite");

        this._copyOffsetItem.KeyboardAcceleratorTextOverride = WinUIResourceStrings.Get("CopyOffsetShortcut");
        this._undoItem.KeyboardAcceleratorTextOverride = WinUIResourceStrings.Get("UndoShortcut");
        this._redoItem.KeyboardAcceleratorTextOverride = WinUIResourceStrings.Get("RedoShortcut");
        this._pasteItem.KeyboardAcceleratorTextOverride = WinUIResourceStrings.Get("PasteShortcut");
        this._pasteOverwriteItem.KeyboardAcceleratorTextOverride = WinUIResourceStrings.Get("PasteOverwriteShortcut");
        AutomationProperties.SetAcceleratorKey(this._pasteItem, this._pasteItem.KeyboardAcceleratorTextOverride);
        AutomationProperties.SetAcceleratorKey(this._pasteOverwriteItem, this._pasteOverwriteItem.KeyboardAcceleratorTextOverride);

        if (this.OffsetLabel is { } offsetLabel)
        {
            offsetLabel.Text = WinUIResourceStrings.Get("OffsetColumn");
        }

        if (this.AsciiLabel is { } asciiLabel)
        {
            asciiLabel.Text = WinUIResourceStrings.Get("Ascii");
        }

        if (this.EmptyMessage is { } emptyMessage)
        {
            emptyMessage.Text = WinUIResourceStrings.Get("EmptyMessage");
        }

        if (this.RowScroll is { } scroll)
        {
            AutomationProperties.SetName(scroll, WinUIResourceStrings.Get("ScrollRows"));
        }

        if (this.OffsetBox is { } offsetBox)
        {
            offsetBox.Header = WinUIResourceStrings.Get("OffsetPrompt");
        }

        if (this.SubmitOffsetButton is { } submit)
        {
            submit.Content = WinUIResourceStrings.Get("Go");
            AutomationProperties.SetName(submit, WinUIResourceStrings.Get("SubmitOffsetName"));
        }

        if (this.CloseOffsetButton is { } close)
        {
            AutomationProperties.SetName(close, WinUIResourceStrings.Get("CloseOffsetName"));
            ToolTipService.SetToolTip(close, WinUIResourceStrings.Get("Close"));
        }

        if (this._offsetTip.IsOpen && this._hoverByte is { } hit)
        {
            var text = this.FormatOffsetTooltip(hit.Offset);
            this._offsetTip.Content = text;
            AutomationProperties.SetName(this._offsetTip, text);
        }

        if (this.IsLoaded)
        {
            this.UpdateStatus();
        }
    }

    private string FormatOffsetTooltip(long offset)
    {
        var text = WinUIResourceStrings.FormatDefault("OffsetToolTip", this.FormatOffset(offset), offset);
        return offset == this._buffer.Length
            ? WinUIResourceStrings.FormatDefault("StatusWithDetail", text, WinUIResourceStrings.Get("StatusAppend"))
            : text;
    }
}
