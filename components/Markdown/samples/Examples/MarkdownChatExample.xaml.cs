// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed record MarkdownChatMessage(string Author, MarkdownDocumentSnapshot Document, HorizontalAlignment Alignment);

public sealed partial class MarkdownChatExample : Page
{
    private readonly ObservableCollection<MarkdownChatMessage> _messages = [];

    public MarkdownChatExample()
    {
        this.InitializeComponent();
        this.Composer.Configuration = new()
        {
            FormattingPolicy
                = new(
                    MarkdownTextFormat.Bold | MarkdownTextFormat.Italic | MarkdownTextFormat.InlineCode,
                    MarkdownBlockFormatOptions.BulletedLists | MarkdownBlockFormatOptions.OrderedLists),
            WriteFeatures = MarkdownFeatures.None,
            PasteOptions = MarkdownPasteOptions.BrowserFormatting,
        };
        this._messages.Add(
            new(
                "Assistant", MarkdownDocumentSnapshot.Parse("## Test the change\n\nRun `dotnet test`, then paste the **result** here."),
                HorizontalAlignment.Left));
        this.Conversation.ItemsSource = this._messages;
        this.Composer.FormattingChanged += (_, _) => this.RefreshFormats();
        this.RefreshFormats();
        this.Composer.DocumentChanged += (_, _) => this.Send.IsEnabled = !string.IsNullOrWhiteSpace(this.Composer.Text);
    }

    private void RefreshFormats()
    {
        var state = this.Composer.Formatting;
        this.Bold.IsChecked = state.ActiveFormats.HasFlag(MarkdownTextFormat.Bold);
        this.Italic.IsChecked = state.ActiveFormats.HasFlag(MarkdownTextFormat.Italic);
        this.Code.IsChecked = state.ActiveFormats.HasFlag(MarkdownTextFormat.InlineCode);
        this.Bold.IsEnabled = state.AvailableFormats.HasFlag(MarkdownTextFormat.Bold);
        this.Italic.IsEnabled = state.AvailableFormats.HasFlag(MarkdownTextFormat.Italic);
        this.Code.IsEnabled = state.AvailableFormats.HasFlag(MarkdownTextFormat.InlineCode);
    }

    private void ToggleBold(object sender, RoutedEventArgs args)
    {
        this.Composer.ToggleBold();
    }

    private void ToggleItalic(object sender, RoutedEventArgs args)
    {
        this.Composer.ToggleItalic();
    }

    private void ToggleCode(object sender, RoutedEventArgs args)
    {
        this.Composer.ToggleInlineCode();
    }

    private void SendClick(object sender, RoutedEventArgs args)
    {
        var document = this.Composer.Document;
        if (string.IsNullOrWhiteSpace(document.Text))
        {
            return;
        }

        var message = new MarkdownChatMessage("You", document, HorizontalAlignment.Right);
        this._messages.Add(message);
        this.Conversation.ScrollIntoView(message);
        this.Composer.LoadSource(string.Empty);
        this.Composer.FocusDocument();
    }
}
