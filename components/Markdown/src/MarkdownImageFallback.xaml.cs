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
    private const double RetryInset = 4;
    private readonly bool _canRetry;
    private readonly bool _linked;
    private bool _retryClipped;
    private string? _address;

    internal MarkdownImageSource? Image { get; private set; }

    internal MarkdownImageFallback(
        MarkdownImageSource image, string? address, bool canRetry = false, DataTemplate? template = null, Style? retryStyle = null,
        bool linked = false)
    {
        this.InitializeComponent();
        this.Custom.ContentTemplate = template;
        if (retryStyle?.TargetType == typeof(Button))
        {
            this.RetryButton.Style = retryStyle;
        }

        this._canRetry = canRetry;
        this._linked = linked;
        this.Describe(image, address);
        WinUIResourceStrings.ObserveChanges(this, this.RefreshStrings);
        this.SizeChanged += (_, args) => this.Fit(args.NewSize);
    }

    internal static bool HasMessageSpace(Size size) => size.Width >= 96 && size.Height >= 20;

    private static double RetrySide(Size size) => Math.Min(28, Math.Min(size.Width, size.Height));

    internal static Rect RetryBounds(Rect bounds)
    {
        var size = new Size(bounds.Width, bounds.Height);
        var side = RetrySide(size);
        var left = HasMessageSpace(size) ? bounds.Right - RetryInset - side : bounds.Left + (bounds.Width - side) / 2;
        return new(left, bounds.Top + (bounds.Height - side) / 2, side, side);
    }

    internal void SetRetryClipped(bool clipped)
    {
        this._retryClipped = clipped;
        this.RetryButton.Visibility = this._canRetry && this.IsHitTestVisible && !clipped ? Visibility.Visible : Visibility.Collapsed;
    }

    internal void Describe(MarkdownImageSource image, string? address)
    {
        if (this.Image == image && this._address == address)
        {
            return;
        }

        this.Image = image;
        this._address = address;
        this.Detail.Text = string.IsNullOrWhiteSpace(image.Label) ? address ?? "" : image.Label;
        this.RefreshStrings();
        if (this.ActualWidth > 0)
        {
            this.Fit(new Size(this.ActualWidth, this.ActualHeight));
        }
    }

    private void RefreshStrings()
    {
        this.Caption.Text = WinUIResourceStrings.Get("ImageUnavailable");
        var description = string.Join(
            "\n", new[] { this.Caption.Text, this.Detail.Text, this._address }.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct());
        AutomationProperties.SetName(this, description);
        ToolTipService.SetToolTip(this, description);
        if (this._canRetry)
        {
            var retry = WinUIResourceStrings.Get("RecoveryRetry");
            var name = this.Detail.Text.Length == 0 ? retry : $"{retry}, {this.Detail.Text}";
            WinUIResourceStrings.SetDefaultAutomationName(this.RetryButton, name);
            ToolTipService.SetToolTip(this.RetryButton, name);
        }
    }

    private void Fit(Size size)
    {
        var wide = HasMessageSpace(size);
        var custom = wide && this.Custom.ContentTemplate is not null;
        this.Custom.Content = custom ? this.Image : null;
        this.Custom.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
        this.Message.Visibility = custom ? Visibility.Collapsed : Visibility.Visible;
        this.Words.Visibility = this.Plate.Visibility = wide && !custom ? Visibility.Visible : Visibility.Collapsed;
        this.Detail.Visibility = size.Height >= 36 && this.Detail.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        this.Message.ColumnSpacing = wide ? 8 : 0;
        // A compact linked badge needs its whole hit area for the link.
        this.IsHitTestVisible = wide || !this._linked;
        var canRetry = this._canRetry && this.IsHitTestVisible;
        this.SetRetryClipped(this._retryClipped);
        this.Message.Margin = wide ? new Thickness(8, 0, canRetry ? 36 : 8, 0) : new Thickness(0);
        this.Warning.FontSize = Math.Clamp(Math.Min(size.Width, size.Height), 1, 16);
        if (canRetry)
        {
            // On inline images the warning itself is the retry target.
            this.RetryIcon.Visibility = wide ? Visibility.Visible : Visibility.Collapsed;
            this.RetryButton.Width = this.RetryButton.Height = RetrySide(size);
            this.RetryButton.HorizontalAlignment = wide ? HorizontalAlignment.Right : HorizontalAlignment.Center;
            this.RetryButton.Margin = new Thickness(0, 0, wide ? RetryInset : 0, 0);
        }
    }
}
