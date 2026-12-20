// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;

namespace JPSoftworks.DesktopToolkit.Gallery.UI;

public interface IGalleryPageHeaderProvider
{
    GalleryPageHeader PageHeader { get; }
}

[ContentProperty(Name = nameof(Body))]
public sealed partial class GalleryPageLayout : UserControl
{
    public FrameworkElement Header { get; set; } = null!;

    public FrameworkElement? Toolbar { get; set; }

    public Panel Body { get; set; } = null!;

    public double ContentMaxWidth { get; set; } = double.PositiveInfinity;

    public HorizontalAlignment ContentAlignment { get; set; } = HorizontalAlignment.Stretch;

    public ScrollViewer Scroll => this.PageScroll;

    public FrameworkElement PreviewArea => this.Viewport;

    public GalleryPageHeader PageHeader => this.Header is IGalleryPageHeaderProvider provider
        ? provider.PageHeader
        : (GalleryPageHeader)this.Header;

    public GalleryPageLayout()
    {
        this.InitializeComponent();
    }

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        // Catalog pages and custom previews supply their own example targets.
        if (!this.PageHeader.HasExamples)
        {
            var cards = this.Body.Children.OfType<ExampleCard>().ToArray();
            this.PageHeader.SetExampleList(this.Scroll, cards.Select(card => card.Header).ToArray(), index => cards[index]);
        }

        this.UpdateHeader();
    }

    public static double GetInset(double width)
    {
        return width < 640 ? 16 : 32;
    }

    private void OnPageSizeChanged(object sender, SizeChangedEventArgs args)
    {
        var inset = GetInset(args.NewSize.Width);
        this.PageHeading.Padding = new Thickness(inset, 8, inset, 0);
        this.PageBody.Padding = new Thickness(inset, 0, inset, 40);
    }

    private void OnDescriptionSizeChanged(object sender, SizeChangedEventArgs args)
    {
        this.UpdateHeader();
    }

    private void OnPageScrollChanged(object sender, ScrollViewerViewChangedEventArgs args)
    {
        this.UpdateHeader();
    }

    private void UpdateHeader()
    {
        this.PageHeader.SetCompact(this.Scroll.VerticalOffset >= Math.Max(1, this.Description.ActualHeight));
    }

    private Visibility SurfaceVisibility(ElementTheme theme)
    {
        return theme == ElementTheme.Default ? Visibility.Collapsed : Visibility.Visible;
    }
}
