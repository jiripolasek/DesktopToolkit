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
        this.GoToOffsetItem.Text = WinUIResourceStrings.Get("GoToOffsetMenu");
        this.CopyOffsetItem.Text = WinUIResourceStrings.Get("CopyOffset");
        this.UndoItem.Text = WinUIResourceStrings.Get("Undo");
        this.RedoItem.Text = WinUIResourceStrings.Get("Redo");
        this.CopyHexItem.Text = WinUIResourceStrings.Get("CopyHex");
        this.CopyAsciiItem.Text = WinUIResourceStrings.Get("CopyAscii");
        this.PasteItem.Text = WinUIResourceStrings.Get("Paste");
        this.PasteOverwriteItem.Text = WinUIResourceStrings.Get("PasteOverwrite");

        this.CopyOffsetItem.KeyboardAcceleratorTextOverride = WinUIResourceStrings.Get("CopyOffsetShortcut");
        this.UndoItem.KeyboardAcceleratorTextOverride = WinUIResourceStrings.Get("UndoShortcut");
        this.RedoItem.KeyboardAcceleratorTextOverride = WinUIResourceStrings.Get("RedoShortcut");
        this.PasteItem.KeyboardAcceleratorTextOverride = WinUIResourceStrings.Get("PasteShortcut");
        this.PasteOverwriteItem.KeyboardAcceleratorTextOverride = WinUIResourceStrings.Get("PasteOverwriteShortcut");
        AutomationProperties.SetAcceleratorKey(this.PasteItem, this.PasteItem.KeyboardAcceleratorTextOverride);
        AutomationProperties.SetAcceleratorKey(this.PasteOverwriteItem, this.PasteOverwriteItem.KeyboardAcceleratorTextOverride);

        this.OffsetLabel.Text = WinUIResourceStrings.Get("OffsetColumn");
        this.AsciiLabel.Text = WinUIResourceStrings.Get("Ascii");
        this.EmptyMessage.Text = WinUIResourceStrings.Get("EmptyMessage");
        AutomationProperties.SetName(this.RowScroll, WinUIResourceStrings.Get("ScrollRows"));
        this.OffsetBox.Header = WinUIResourceStrings.Get("OffsetPrompt");
        this.SubmitOffsetButton.Content = WinUIResourceStrings.Get("Go");
        AutomationProperties.SetName(this.SubmitOffsetButton, WinUIResourceStrings.Get("SubmitOffsetName"));
        AutomationProperties.SetName(this.CloseOffsetButton, WinUIResourceStrings.Get("CloseOffsetName"));
        ToolTipService.SetToolTip(this.CloseOffsetButton, WinUIResourceStrings.Get("Close"));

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
