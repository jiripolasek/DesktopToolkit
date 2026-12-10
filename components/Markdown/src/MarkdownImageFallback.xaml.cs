// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownImageFallback : UserControl
{
    private MarkdownImageSource? _image;
    private string? _address;

    internal MarkdownImageFallback(MarkdownImageSource image, string? address)
    {
        this.InitializeComponent();
        this.Caption.Text = WinUIResourceStrings.Get("ImageUnavailable");
        this.Describe(image, address);
        this.SizeChanged += (_, args) => this.Fit(args.NewSize);
    }

    internal void Describe(MarkdownImageSource image, string? address)
    {
        if (this._image == image && this._address == address)
        {
            return;
        }

        this._image = image;
        this._address = address;
        this.Detail.Text = string.IsNullOrWhiteSpace(image.Label) ? address ?? "" : image.Label;
        var description = string.Join(
            "\n", new[] { this.Caption.Text, this.Detail.Text, address }.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct());
        AutomationProperties.SetName(this, description);
        ToolTipService.SetToolTip(this, description);
        if (this.ActualWidth > 0)
        {
            this.Fit(new Size(this.ActualWidth, this.ActualHeight));
        }
    }

    private void Fit(Size size)
    {
        var wide = size.Width >= 96 && size.Height >= 20;
        this.Words.Visibility = this.Plate.Visibility = wide ? Visibility.Visible : Visibility.Collapsed;
        this.Detail.Visibility = size.Height >= 36 && this.Detail.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        this.Message.ColumnSpacing = wide ? 8 : 0;
        this.Message.Margin = new Thickness(wide ? 8 : 0, 0, wide ? 8 : 0, 0);
        this.Warning.FontSize = Math.Clamp(Math.Min(size.Width, size.Height), 1, 16);
    }
}
