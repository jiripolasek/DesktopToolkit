// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownPad;

public sealed partial class MarkdownPadWindow
{
    // Edit

    private void UndoClick(object sender, RoutedEventArgs args)
    {
        if (this.IsSourceMode)
        {
            this.SourceEditor.Undo();
            return;
        }

        this.Editor.Undo();
        this.Editor.FocusDocument();
    }

    private void RedoClick(object sender, RoutedEventArgs args)
    {
        if (this.IsSourceMode)
        {
            this.SourceEditor.Redo();
            return;
        }

        this.Editor.Redo();
        this.Editor.FocusDocument();
    }

    private void CutClick(object sender, RoutedEventArgs args)
    {
        if (this.IsSourceMode)
        {
            this.SourceEditor.CutSelectionToClipboard();
            return;
        }

        this.Editor.Cut();
        this.Editor.FocusDocument();
    }

    private void CopyClick(object sender, RoutedEventArgs args)
    {
        if (this.IsSourceMode)
        {
            this.SourceEditor.CopySelectionToClipboard();
            return;
        }

        this.Editor.Copy();
        this.Editor.FocusDocument();
    }

    private async void PasteClick(object sender, RoutedEventArgs args)
    {
        if (this.IsSourceMode)
        {
            this.SourceEditor.PasteFromClipboard();
            return;
        }

        this.Editor.FocusDocument();
        await this.Editor.PasteAsync();
    }

    private async void PastePlainClick(object sender, RoutedEventArgs args)
    {
        if (this.IsSourceMode)
        {
            this.SourceEditor.PasteFromClipboard();
            return;
        }

        this.Editor.FocusDocument();
        await this.Editor.PastePlainTextAsync();
    }

    private void SelectAllClick(object sender, RoutedEventArgs args)
    {
        if (this.IsSourceMode)
        {
            this.SourceEditor.SelectAll();
            return;
        }

        this.Editor.SelectAll();
        this.Editor.FocusDocument();
    }

    private void ClearFormattingClick(object sender, RoutedEventArgs args)
    {
        if (this.IsSourceMode)
        {
            return;
        }

        this.Editor.ClearFormatting();
        this.Editor.FocusDocument();
    }

    private void FindClick(object sender, RoutedEventArgs args)
    {
        if (this.IsSourceMode)
        {
            this.SetSourceMode(false);
        }

        this.Editor.ShowFindBar();
    }

    private void ReplaceClick(object sender, RoutedEventArgs args)
    {
        if (this.IsSourceMode)
        {
            this.SetSourceMode(false);
        }

        this.Editor.ShowFindBar(replace: true);
    }

    private async void GoToClick(object sender, RoutedEventArgs args)
    {
        var text = this.IsSourceMode ? this.SourceEditor.Text : this.Editor.Text;
        this.LineOf(text, 0);
        var lines = this._lineStarts.Count;
        var current = this.LineOf(
                          text, this.IsSourceMode ? this.SourceEditor.SelectionStart : this.Editor.Selection.ActiveSourceOffset)
                      + 1;
        var box = new NumberBox
        {
            Header = $"Line number (1 - {lines:N0})",
            Minimum = 1,
            Maximum = lines,
            Value = current,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
            ValidationMode = NumberBoxValidationMode.InvalidInputOverwritten,
        };
        var dialog = new ContentDialog
        {
            XamlRoot = this.Root.XamlRoot,
            RequestedTheme = this.Root.ActualTheme,
            Title = "Go to line",
            Content = box,
            PrimaryButtonText = "Go to",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
        };
        box.Loaded += (_, _) => box.Focus(FocusState.Programmatic);
        if (await dialog.ShowAsync() != ContentDialogResult.Primary || double.IsNaN(box.Value))
        {
            return;
        }

        var offset = this._lineStarts[Math.Clamp((int)box.Value, 1, lines) - 1];
        if (this.IsSourceMode)
        {
            this.SourceEditor.Select(offset, 0);
            this.SourceEditor.Focus(FocusState.Programmatic);
        }
        else
        {
            this.Editor.SetCaretFromSourceOffset(offset);
            this.Editor.FocusDocument();
        }
    }

    // Insert

    private async void LinkClick(object sender, RoutedEventArgs args)
    {
        await this.Editor.EditLinkAsync();
    }

    private async void ImageClick(object sender, RoutedEventArgs args)
    {
        await this.Editor.EditImageAsync();
    }

    private void FootnoteClick(object sender, RoutedEventArgs args)
    {
        this.Editor.InsertFootnote();
    }

    private void MermaidClick(object sender, RoutedEventArgs args)
    {
        this.Editor.TryInsertBlock("mermaid");
    }

    private void DefinitionListClick(object sender, RoutedEventArgs args)
    {
        this.Editor.InsertDefinitionList();
    }

    private void DisclosureClick(object sender, RoutedEventArgs args)
    {
        this.Editor.InsertCollapsibleSection();
    }

    private async void MetadataClick(object sender, RoutedEventArgs args)
    {
        if (this.Editor.Document.UsedFeatures.HasFlag(MarkdownFeatures.FrontMatter))
        {
            await this.Editor.EditFrontMatterAsync();
        }
        else
        {
            this.Editor.InsertFrontMatter();
        }
    }

    // Format

    private void BoldClick(object sender, RoutedEventArgs args)
    {
        this.Format(this.Editor.ToggleBold);
    }

    private void ItalicClick(object sender, RoutedEventArgs args)
    {
        this.Format(this.Editor.ToggleItalic);
    }

    private void UnderlineClick(object sender, RoutedEventArgs args)
    {
        this.Format(this.Editor.ToggleUnderline);
    }

    private void StrikeClick(object sender, RoutedEventArgs args)
    {
        this.Format(this.Editor.ToggleStrikethrough);
    }

    private void CodeClick(object sender, RoutedEventArgs args)
    {
        this.Format(this.Editor.ToggleInlineCode);
    }

    private void SuperscriptClick(object sender, RoutedEventArgs args)
    {
        this.Format(this.Editor.ToggleSuperscript);
    }

    private void SubscriptClick(object sender, RoutedEventArgs args)
    {
        this.Format(this.Editor.ToggleSubscript);
    }

    private void Format(Func<bool> command)
    {
        if (command())
        {
            this.UpdateCommands();
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    private void HeadingClick(object sender, RoutedEventArgs args)
    {
        this.Editor.ExecuteCommand(
            HeadingCommand(int.Parse((string)((FrameworkElement)sender).Tag, System.Globalization.CultureInfo.InvariantCulture)));
        this.Editor.FocusDocument();
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    private void AlignClick(object sender, RoutedEventArgs args)
    {
        var tag = (string)((FrameworkElement)sender).Tag;
        this.Editor.SetBlockAlignment(tag.Length == 0 ? null : Enum.Parse<TextAlignment>(tag));
        this.Editor.FocusDocument();
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    private void CalloutClick(object sender, RoutedEventArgs args)
    {
        var tag = (string)((FrameworkElement)sender).Tag;
        this.Editor.SetAlertKind(tag.Length == 0 ? null : Enum.Parse<MarkdownAlertKind>(tag));
        this.Editor.FocusDocument();
    }

    // View

    private void ZoomInClick(object sender, RoutedEventArgs args)
    {
        this.SetZoom(this._zoom + 10);
    }

    private void ZoomOutClick(object sender, RoutedEventArgs args)
    {
        this.SetZoom(this._zoom - 10);
    }

    private void ZoomResetClick(object sender, RoutedEventArgs args)
    {
        this.SetZoom(100);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    private void ZoomPresetClick(object sender, RoutedEventArgs args)
    {
        this.SetZoom(int.Parse((string)((FrameworkElement)sender).Tag));
    }

    private void PreviewToggleClick(object sender, RoutedEventArgs args)
    {
        this.SetPreview(!Settings.ShowPreview);
    }

    private void StatusBarToggleClick(object sender, RoutedEventArgs args)
    {
        this.SetStatusBar(!Settings.ShowStatusBar);
    }

    private void SourceToggleClick(object sender, RoutedEventArgs args)
    {
        this.SetSourceMode(!this.IsSourceMode);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    private void ThemeClick(object sender, RoutedEventArgs args)
    {
        Settings.Theme = Enum.Parse<ElementTheme>((string)((FrameworkElement)sender).Tag);
        Settings.Save();
        this.ApplySettings();
    }

    /// <summary>Switches between the formatted editor and the raw Markdown text.</summary>
    private void SetSourceMode(bool source, bool apply = true)
    {
        if (source == this.IsSourceMode)
        {
            this.SourceToggle.IsChecked = source;
            this.SourceButton.IsChecked = source;
            return;
        }

        if (source)
        {
            var caret = this.Editor.Selection.ActiveSourceOffset;
            var text = this.Editor.Text;
            this.SourceEditor.Text = text.ReplaceLineEndings("\r");
            this.Editor.Visibility = Visibility.Collapsed;
            this.SourceEditor.Visibility = Visibility.Visible;
            this.SourceEditor.Select(text[..Math.Min(caret, text.Length)].ReplaceLineEndings("\r").Length, 0);
            this.SourceEditor.Focus(FocusState.Programmatic);
        }
        else
        {
            var caret = this.SourceEditor.SelectionStart;
            if (apply)
            {
                this.ApplySource();
            }

            this.SourceEditor.Visibility = Visibility.Collapsed;
            this.Editor.Visibility = Visibility.Visible;
            if (apply)
            {
                var newline = this.DocumentNewline();
                var prefix = this.SourceEditor.Text[..Math.Min(caret, this.SourceEditor.Text.Length)].ReplaceLineEndings(newline);
                this.Editor.SetCaretFromSourceOffset(prefix.Length);
            }

            this.SourceEditor.Text = string.Empty;
            this.Editor.FocusDocument();
        }

        this.SourceToggle.IsChecked = source;
        this.SourceButton.IsChecked = source;
        this.ParagraphStyles.IsEnabled = !source;
        this.UpdateCommands();
        this.UpdateStatus();
    }

    /// <summary>Commits raw text edits to the formatted editor as one undoable change.</summary>
    private void ApplySource()
    {
        var text = this.SourceEditor.Text.ReplaceLineEndings(this.DocumentNewline());
        if (!string.Equals(text, this.Editor.Text, StringComparison.Ordinal))
        {
            this.Editor.ReplaceSource(text);
        }
    }

    private void SourceTextChanged(object sender, TextChangedEventArgs args)
    {
        if (!this.IsSourceMode)
        {
            return;
        }

        this.UpdateTitle();
        this.UpdateStatus();
        this.UpdateCommands();
    }

    private void SourceSelectionChanged(object sender, RoutedEventArgs args)
    {
        if (this.IsSourceMode)
        {
            this.UpdateStatus();
        }
    }
}
