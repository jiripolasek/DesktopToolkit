// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls;

internal static class MarkdownElementDialog
{
    internal static async Task<string?> ShowAsync(MarkdownEditor owner, Uri? baseUri, MarkdownElementKind kind, MarkdownElementEdit target)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = owner.XamlRoot,
            RequestedTheme = owner.ActualTheme,
            Title
                = WinUIResourceStrings.Get(kind == MarkdownElementKind.Image && target.Existing ? "ImageProperties" : kind.ToString()),
            PrimaryButtonText = WinUIResourceStrings.Get(target.Existing ? "Apply" : "Insert"),
            CloseButtonText = WinUIResourceStrings.Get("Cancel"),
            DefaultButton = ContentDialogButton.Primary,
        };
        var image = kind == MarkdownElementKind.Image;
        var configuration = owner.Configuration;
        var ownerId = owner.ResourceOwnerId;
        var label = Field(image ? "AltText" : "LinkText", target.Label);
        var policy = configuration?.ResourceTransfer;
        var privateAddress = policy?.Contains(target.Address) == true;
        var address = Field("Address", privateAddress ? "" : target.Address);
        if (privateAddress)
        {
            address.Header = WinUIResourceStrings.Get("ReplaceResourceAddress");
            address.PlaceholderText = WinUIResourceStrings.Get(image ? "KeepCurrentImage" : "KeepCurrentLink");
        }

        string Destination()
        {
            return privateAddress && string.IsNullOrWhiteSpace(address.Text) ? target.Address : address.Text;
        }

        var title = Field("OptionalTitle", target.Title);
        var sizing = image && owner.CanResize(target);
        var width = Field("ImageWidth", target.Picture?.Width ?? "");
        var height = Field("ImageHeight", target.Picture?.Height ?? "");
        var form = new StackPanel { Spacing = 8 };
        if (image
            && privateAddress
            && target.Picture is { } picture
            && policy!.ImageDisplayName(new(picture, target.Address, baseUri, null, ownerId), owner.Recovery) is { } name)
        {
            var file = new TextBlock { Text = name, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
            AutomationProperties.SetAutomationId(file, "ImageDisplayName");
            AutomationProperties.SetName(file, name);
            address.TextChanged += (_, _) =>
                file.Visibility = string.IsNullOrWhiteSpace(address.Text) ? Visibility.Visible : Visibility.Collapsed;
            form.Children.Add(file);
        }

        form.Children.Add(label);
        form.Children.Add(address);
        form.Children.Add(title);
        var sizeMessage = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12, Opacity = .8 };
        AutomationProperties.SetLiveSetting(sizeMessage, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        if (image)
        {
            if (sizing)
            {
                var row = new Grid { ColumnSpacing = 12 };
                row.ColumnDefinitions.Add(new ColumnDefinition());
                row.ColumnDefinitions.Add(new ColumnDefinition());
                Grid.SetColumn(height, 1);
                width.PlaceholderText = height.PlaceholderText = WinUIResourceStrings.Get("AutoImageDimension");
                row.Children.Add(width);
                row.Children.Add(height);
                form.Children.Add(row);
                form.Children.Add(sizeMessage);
            }

            var preview = new ContentControl { MaxHeight = 150, IsTabStop = false, HorizontalContentAlignment = HorizontalAlignment.Left };

            void UpdatePreview()
            {
                var url = Destination();
                var original = target.Picture ?? new(target.Address, target.Label, target.Title);
                var updated = original with
                {
                    Url = url,
                    Label = label.Text,
                    Title = title.Text,
                    Width = width.Text,
                    Height = height.Text
                };
                if (original.OriginalHtml is { } raw && updated != original)
                {
                    updated = updated with { OriginalHtml = updated.ToHtml(raw, original) };
                }

                preview.Content = string.IsNullOrWhiteSpace(url)
                    ? null
                    : MarkdownMedia.Image(
                        url, baseUri, label.Text, title.Text, dimensions: updated, previewHeight: 90, configuration: configuration,
                        ownerId: ownerId);
            }

            address.LostFocus += (_, _) => UpdatePreview();
            label.LostFocus += (_, _) => UpdatePreview();
            title.LostFocus += (_, _) => UpdatePreview();
            width.LostFocus += (_, _) => UpdatePreview();
            height.LostFocus += (_, _) => UpdatePreview();
            form.Children.Add(preview);
            UpdatePreview();
        }
        else
        {
            var open = new HyperlinkButton
            {
                Content = WinUIResourceStrings.Get("OpenLink"), HorizontalAlignment = HorizontalAlignment.Left
            };

            void UpdateLink()
            {
                var url = Destination();
                var handled = configuration?.HandleLink is not null;
                open.NavigateUri = handled ? null : MarkdownMedia.Resolve(url, baseUri, configuration: configuration, ownerId: ownerId);
                open.Visibility = open.NavigateUri is not null || handled && !string.IsNullOrWhiteSpace(url)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }

            open.Click += async (_, _) =>
            {
                if (configuration?.HandleLink is not null)
                {
                    await MarkdownMedia.ActivateLinkAsync(Destination(), baseUri, configuration, _ => { }, ownerId: ownerId);
                }
            };
            address.TextChanged += (_, _) => UpdateLink();
            form.Children.Add(open);
            UpdateLink();
        }

        bool Valid(string value, string? original, bool isWidth)
        {
            return value == original || MarkdownImageSource.ValidDimension(value, isWidth);
        }

        void Validate()
        {
            var goodSize = !sizing || Valid(width.Text, target.Picture?.Width, true) && Valid(height.Text, target.Picture?.Height, false);
            sizeMessage.Text = WinUIResourceStrings.Get(goodSize ? "ImageSizeHelp" : "ImageSizeError");
            dialog.IsPrimaryButtonEnabled = !string.IsNullOrWhiteSpace(Destination()) && goodSize;
        }

        width.TextChanged += (_, _) => Validate();
        height.TextChanged += (_, _) => Validate();
        address.TextChanged += (_, _) => Validate();
        Validate();
        dialog.PrimaryButtonClick += (_, args) =>
        {
            Validate();
            args.Cancel = !dialog.IsPrimaryButtonEnabled;
        };
        dialog.Content = new ScrollViewer
        {
            Content = form, HorizontalScrollMode = ScrollMode.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary
            || owner.ResourceOwnerId != ownerId
            || owner.Configuration?.ResourceTransfer != policy)
        {
            return null;
        }

        var destination = Destination();
        if (sizing)
        {
            string Dimension(string value, string? original)
            {
                return value == original ? value : value.Trim();
            }

            return target.ImageMarkup(
                label.Text, destination, title.Text, Dimension(width.Text, target.Picture?.Width),
                Dimension(height.Text, target.Picture?.Height));
        }

        if (target.Existing && (label.Text, destination, title.Text) == (target.Label, target.Address, target.Title))
        {
            return null;
        }

        return target.LinkMarkup(
            image, !image && !target.Existing && label.Text.Length == 0 ? destination : label.Text, destination, title.Text);
    }

    private static TextBox Field(string key, string value)
    {
        var field = new TextBox { Header = WinUIResourceStrings.Get(key), Text = value };
        AutomationProperties.SetAutomationId(field, key);
        return field;
    }
}
