// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Markdig.Extensions.Yaml;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownEditor
{
    /// <summary>Opens the complete YAML mapping for editing. Applying valid YAML creates one undo step.</summary>
    /// <returns>A task that completes when the dialog closes, or immediately if editing is unavailable.</returns>
    public async Task EditFrontMatterAsync()
    {
        if (!this.Session.Document.ShowFrontMatter
            || this.IsReadOnly
            || this._elementDialogOpen
            || this.XamlRoot is null
            || !this.Session.CanAuthor(MarkdownFeatures.FrontMatter))
        {
            return;
        }

        this.FlushInput();
        var doc = this.Session.Document;
        if (doc.Snapshot.SyntaxTree?.FirstOrDefault() is not YamlFrontMatterBlock block)
        {
            return;
        }

        var (start, end) = MarkdownFrontMatter.Body(block, doc.Source);
        var input = new TextBox
        {
            AcceptsReturn = true,
            TextWrapping = TextWrapping.NoWrap,
            Text = doc.Source[start..end],
            MinHeight = 160,
            MaxHeight = 400,
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            IsSpellCheckEnabled = false,
            IsTextPredictionEnabled = false,
        };
        ScrollViewer.SetHorizontalScrollBarVisibility(input, ScrollBarVisibility.Auto);
        ScrollViewer.SetVerticalScrollBarVisibility(input, ScrollBarVisibility.Auto);
        AutomationProperties.SetName(input, WinUIResourceStrings.Get("MetadataYaml"));
        var error = new TextBlock
        {
            Visibility = Visibility.Collapsed, TextWrapping = TextWrapping.Wrap, Text = WinUIResourceStrings.Get("InvalidMetadata")
        };
        AutomationProperties.SetLiveSetting(error, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        var dialog = new ContentDialog
        {
            XamlRoot = this.XamlRoot,
            RequestedTheme = this.ActualTheme,
            Title = WinUIResourceStrings.Get("EditMetadataSource"),
            PrimaryButtonText = WinUIResourceStrings.Get("Apply"),
            CloseButtonText = WinUIResourceStrings.Get("Cancel"),
            Content = new StackPanel { Spacing = 8, Children = { input, error } },
        };
        dialog.PrimaryButtonClick += (_, args) =>
        {
            if (!this.IsLoaded || this.IsReadOnly || this.Session.Document != doc || !this.Session.CanAuthor(MarkdownFeatures.FrontMatter))
            {
                return;
            }

            if (!this.Session.ReplaceFrontMatter(input.Text))
            {
                args.Cancel = true;
                error.Visibility = Visibility.Visible;
                input.Focus(FocusState.Programmatic);
            }
        };
        this._elementDialogOpen = true;
        try
        {
            await dialog.ShowAsync();
        }
        finally
        {
            this._elementDialogOpen = false;
            if (this.IsLoaded)
            {
                this.FocusDocument();
            }
        }
    }
}
