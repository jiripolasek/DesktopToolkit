// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownEditor
{
    private readonly Dictionary<(CanvasParagraph Part, int Start), MarkdownImageFallback> _imageFallbacks = [];
    private ImageViewport? _imageFallbackViewport;
    private bool _positioningImageFallbacks;
    private bool _imageFallbacksInvalidated;
    private bool _focusRestoredFromImage;
    private readonly List<ContentPresenter> _imagePlaceholders = [];
    private DataTemplate? _imageLoadingTemplate;
    private DataTemplate? _imageFailedTemplate;
    private Style? _imageRetryButtonStyle;
    private readonly Border _imageOutline = new() { BorderThickness = new(1.5), CornerRadius = new(2), IsHitTestVisible = false };
    private readonly Button _imageProperties = new() { MinWidth = 28, MinHeight = 24, Padding = new(0) };

    private readonly ImageGrip _imageGrip
        = new() { Width = 22, Height = 22, Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };

    private readonly Border _gripMark = new() { Width = 10, Height = 10, BorderThickness = new(1.5), CornerRadius = new(2) };
    private readonly ContentPresenter _imageSizeFeedback = new() { IsHitTestVisible = false };
    private ImageResize? _resize;
    private Size? _previewSize;
    private Point _resizeOrigin;
    private uint? _resizePointer;

    internal Button ImagePropertiesButton => this._imageProperties;

    internal IEnumerable<Button> ImageRetryButtons => this._extent.Children.OfType<MarkdownImageFallback>()
        .Select(fallback => fallback.RetryButton)
        .Where(button => button.Visibility == Visibility.Visible);

    private ImageViewport ImageFallbackViewport => !this.IsViewerSurface
        ? new(this.ScrollOffset, this._scroll.ViewportHeight)
        : this.HasImageViewport ? this.ViewerImageViewport : default;

    internal bool IsImageUnavailable(MarkdownImageSource image)
    {
        return this.CurrentImage(image)?.ShowFailure == true;
    }

    internal string ImageItemStatus(MarkdownImageSource image)
    {
        if (this.IsImageUnavailable(image))
        {
            return WinUIResourceStrings.Get("ImageUnavailable");
        }

        var loading = this.IsViewerSurface
            ? this._viewerImages.ContainsKey(image) && this.LoadedImage(image) is null
            : this._images.GetValueOrDefault(image) is { Loading: not null, Bitmap: null };
        return loading && image.EmojiShortcode is null ? WinUIResourceStrings.Get("ImageLoading") : string.Empty;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    private void ResolveImageTemplates()
    {
        if (this.IsViewerSurface)
        {
            this._imageLoadingTemplate = this.RenderValue("ImageLoadingTemplate") as DataTemplate;
            this._imageFailedTemplate = this.RenderValue("ImageFailedTemplate") as DataTemplate;
            this._imageRetryButtonStyle = this.RenderValue("ImageRetryButtonStyle") as Style;
        }
    }

    private bool UseLoadingTemplate(Size size) => this._imageLoadingTemplate is not null && MarkdownImageFallback.HasMessageSpace(size);

    private bool ShowImagePlaceholder(MarkdownImageSource image, Size size)
    {
        return !this.UseLoadingTemplate(size) && !this.IsImageUnavailable(image);
    }

    private void OnImageRetryClicked(object sender, RoutedEventArgs args)
    {
        var fallback = this._imageFallbacks.Values.FirstOrDefault(item => ReferenceEquals(item.RetryButton, sender));
        if (fallback?.Image is { } image)
        {
            this.RetryImage(image);
        }
    }

    private void RetryImage(MarkdownImageSource image)
    {
        if (this.CurrentImage(image) is not { Unavailable: true, Loading: null })
        {
            return;
        }

        this.RemoveImage(this._images, image);
        this._viewerImageWindow = null;
        this._resizedPictures.Add(image);
        this._canvas?.Invalidate();
    }

    private void PositionImageFallbacks()
    {
        // Focus and visibility callbacks can synchronously replace the layout.
        if (this._positioningImageFallbacks)
        {
            this._imageFallbacksInvalidated = true;
            return;
        }

        this._positioningImageFallbacks = true;
        try
        {
            var focusAttempted = false;
            do
            {
                this._imageFallbacksInvalidated = false;
                this.PositionImageFallbacksCore(ref focusAttempted);
            }
            while (this._imageFallbacksInvalidated);
        }
        finally
        {
            this._positioningImageFallbacks = false;
        }
    }

    private void PositionImageFallbacksCore(ref bool focusAttempted)
    {
        var viewport = this.ImageFallbackViewport;
        this._imageFallbackViewport = viewport;
        HashSet<(CanvasParagraph Part, int Start)>? present = null;
        var loading = 0;
        if (viewport.Height > 0 && this._layout is { } layout
            && (this._imageLoadingTemplate is not null || this._images.Values.Any(entry => entry.ShowFailure)))
        {
            MarkdownImageFallback? previous = null;
            foreach (var box in layout.VisibleBoxes(viewport.Top, viewport.Top + viewport.Height))
            {
                if (box.IsReplacement || !box.Part.HasPictures)
                {
                    continue;
                }

                foreach (var picture in box.Pictures)
                {
                    var entry = this.CurrentImage(picture.Image);
                    var templated = entry?.Bitmap is null && picture.Image.EmojiShortcode is null && this.UseLoadingTemplate(picture.Size);
                    if (entry?.ShowFailure != true && !templated
                        || layout.ImageBounds(box.Part, picture.Start) is not { Width: > 0, Height: > 0 } bounds
                        || !viewport.Intersects(bounds))
                    {
                        continue;
                    }

                    if (entry is not { ShowFailure: true })
                    {
                        this.PositionImagePlaceholder(loading++, picture.Image, bounds);
                        if (this._imageFallbacksInvalidated)
                        {
                            return;
                        }

                        continue;
                    }

                    var detail = this.Configuration?.ResourceTransfer?.Contains(entry.Address) == true ? null : entry.Address;
                    var key = (box.Part, picture.Start);
                    (present ??= []).Add(key);
                    if (!this._imageFallbacks.TryGetValue(key, out var fallback))
                    {
                        var linked = this.IsViewerSurface
                                     && LinkMarkupAt(box.Part, box.Part.Start + picture.Start, false).ActivationAddress is not null;
                        fallback = new(
                            picture.Image, detail, this.IsViewerSurface, this._imageFailedTemplate, this._imageRetryButtonStyle, linked);
                        if (this.IsViewerSurface)
                        {
                            fallback.RetryButton.Click += this.OnImageRetryClicked;
                        }

                        // Keep tab order in document order without moving an already focused button.
                        var index = previous is null ? 0 : this._extent.Children.IndexOf(previous) + 1;
                        this._extent.Children.Insert(index, fallback);
                        this._imageFallbacks.Add(key, fallback);
                    }

                    previous = fallback;
                    fallback.Describe(picture.Image, detail);
                    if (this._imageFallbacksInvalidated)
                    {
                        return;
                    }

                    if (this.IsViewerSurface)
                    {
                        var clipped = !viewport.Intersects(MarkdownImageFallback.RetryBounds(bounds));
                        if (clipped && !this.RestoreImageFocus(fallback, ref focusAttempted))
                        {
                            return;
                        }

                        fallback.SetRetryClipped(clipped);
                        if (this._imageFallbacksInvalidated)
                        {
                            return;
                        }
                    }

                    fallback.Width = bounds.Width;
                    fallback.Height = bounds.Height;
                    Canvas.SetLeft(fallback, bounds.X);
                    Canvas.SetTop(fallback, bounds.Y);
                    if (this._imageFallbacksInvalidated)
                    {
                        return;
                    }
                }
            }
        }

        while (this._imagePlaceholders.Count > loading)
        {
            this._extent.Children.Remove(this._imagePlaceholders[^1]);
            this._imagePlaceholders.RemoveAt(this._imagePlaceholders.Count - 1);
        }

        if (this._imageFallbacks.Count > (present?.Count ?? 0))
        {
            foreach (var key in this._imageFallbacks.Keys.Where(key => present?.Contains(key) != true).ToArray())
            {
                var fallback = this._imageFallbacks[key];
                if (!this.RestoreImageFocus(fallback, ref focusAttempted))
                {
                    return;
                }

                fallback.RetryButton.Click -= this.OnImageRetryClicked;
                this._extent.Children.Remove(fallback);
                this._imageFallbacks.Remove(key);
            }
        }
    }

    private bool RestoreImageFocus(MarkdownImageFallback fallback, ref bool focusAttempted)
    {
        if (!focusAttempted && fallback.RetryButton.FocusState != FocusState.Unfocused)
        {
            focusAttempted = true;
            this._focusRestoredFromImage = true;
            if (!this.FocusDocument())
            {
                this._focusRestoredFromImage = false;
            }
        }

        return !this._imageFallbacksInvalidated;
    }

    private void PositionImagePlaceholder(int index, MarkdownImageSource image, Rect bounds)
    {
        if (index == this._imagePlaceholders.Count)
        {
            var created = new ContentPresenter
            {
                ContentTemplate = this._imageLoadingTemplate,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch,
                IsHitTestVisible = false,
            };
            AutomationProperties.SetAccessibilityView(created, AccessibilityView.Raw);
            this._extent.Children.Insert(0, created);
            this._imagePlaceholders.Add(created);
        }

        var presenter = this._imagePlaceholders[index];
        presenter.Content = image;
        presenter.Width = bounds.Width;
        presenter.Height = bounds.Height;
        Canvas.SetLeft(presenter, bounds.X);
        Canvas.SetTop(presenter, bounds.Y);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    private void ConnectImageAdorner()
    {
        WinUIResourceStrings.ObserveChanges(this, () =>
        {
            this.QueueImageAutomation();
            this._canvas?.Invalidate();
        });
        this._imageGrip.Children.Add(this._gripMark);
        this._imageProperties.Style = (Style)this.Resources["MarkdownEditorGripStyle"];
        this._imageProperties.Content = ((DataTemplate)this.Resources["MarkdownEditorEllipsisGripTemplate"]).LoadContent();
        this._imageSizeFeedback.ContentTemplate = (DataTemplate)this.Resources["MarkdownEditorImageSizeFeedbackTemplate"];
        AutomationProperties.SetAccessibilityView(this._imageSizeFeedback, AccessibilityView.Raw);
        foreach (var element in new FrameworkElement[]
                 {
                     this._imageOutline, this._imageProperties, this._imageSizeFeedback, this._imageGrip
                 })
        {
            element.Visibility = Visibility.Collapsed;
            this._extent.Children.Add(element);
        }

        AutomationProperties.SetAccessibilityView(this._imageOutline, AccessibilityView.Raw);
        AutomationProperties.SetName(this._imageProperties, WinUIResourceStrings.Get("ImageProperties"));
        AutomationProperties.SetAutomationId(this._imageProperties, "ImagePropertiesAdorner");
        ToolTipService.SetToolTip(this._imageProperties, WinUIResourceStrings.Get("ImageProperties"));
        AutomationProperties.SetName(this._imageGrip, WinUIResourceStrings.Get("ResizeImage"));
        AutomationProperties.SetAutomationId(this._imageGrip, "ImageResizeGrip");
        ToolTipService.SetToolTip(this._imageGrip, WinUIResourceStrings.Get("ResizeImageHelp"));
        this._imageProperties.Click += (_, _) => _ = this.EditImageAsync();
        this._imageGrip.PointerPressed += (_, e) =>
        {
            var pointer = e.GetCurrentPoint(this._extent);
            if (!pointer.Properties.IsLeftButtonPressed || !this.StartImageResize())
            {
                return;
            }

            if (!this._imageGrip.CapturePointer(e.Pointer))
            {
                this.EndImageResize(false);
                return;
            }

            this._resizeOrigin = pointer.Position;
            this._resizePointer = e.Pointer.PointerId;
            this.FocusDocument();
            e.Handled = true;
        };
        this._imageGrip.PointerMoved += (_, e) =>
        {
            if (this._resizePointer != e.Pointer.PointerId)
            {
                return;
            }

            var p = e.GetCurrentPoint(this._extent).Position;
            this.PreviewImageResize(p.X - this._resizeOrigin.X, p.Y - this._resizeOrigin.Y);
            e.Handled = true;
        };
        this._imageGrip.PointerReleased += (_, e) =>
        {
            if (this._resizePointer != e.Pointer.PointerId)
            {
                return;
            }

            var p = e.GetCurrentPoint(this._extent).Position;
            this.PreviewImageResize(p.X - this._resizeOrigin.X, p.Y - this._resizeOrigin.Y);
            this.EndImageResize(true);
            e.Handled = true;
        };
        this._imageGrip.PointerCaptureLost += (_, _) =>
        {
            if (this._resizePointer is not null)
            {
                this.EndImageResize(false);
            }
        };
        this._imageGrip.PointerCanceled += (_, _) => this.EndImageResize(false);
    }

    internal Rect? SelectedImageBounds()
    {
        var selected = this.Session.Selection;
        if (selected.End - selected.Start != 1 || this._arranged != this.Session.Document)
        {
            return null;
        }

        var part = this.Session.Document.PartAt(selected.Start);
        return this._layout?.ImageBounds(part, selected.Start - part.Start);
    }

    private void PositionImageAdorner()
    {
        var rect = this.IsReadOnly ? null : this.SelectedImageBounds();
        // A late image can replace a placeholder while the pointer is captured.
        if (this._resize is { } drag
            && (rect is not { } current || current.Width != drag.Original.Width || current.Height != drag.Original.Height
                || this.Session.Document != drag.Document
                || this.Session.Selection != drag.Selection
                || !this.CanResize(drag.Target)))
        {
            this.EndImageResize(false);
            return;
        }

        var visibility = rect is { Width: > 0, Height: > 0 } ? Visibility.Visible : Visibility.Collapsed;
        this._imageOutline.Visibility = this._imageGrip.Visibility = visibility;
        this._imageProperties.Visibility = this._previewSize is null ? visibility : Visibility.Collapsed;
        this._imageSizeFeedback.Visibility = this._previewSize is not null ? visibility : Visibility.Collapsed;
        if (rect is not { } r || visibility == Visibility.Collapsed)
        {
            return;
        }

        if (!this.CanResize(MarkdownElementEdit.ForCanvas(MarkdownElementKind.Image, this.Session)))
        {
            this._imageGrip.Visibility = Visibility.Collapsed;
        }

        FrameworkElement tag = this._imageProperties;
        if (this._previewSize is { } size)
        {
            r.Width = size.Width;
            r.Height = size.Height;
            this._imageSizeFeedback.Content = string.Format(
                CultureInfo.CurrentCulture, WinUIResourceStrings.Get("ImageDimensionsFormat"), size.Width, size.Height);
            tag = this._imageSizeFeedback;
        }

        var ink = this._layout!.Ink;
        this._imageOutline.BorderBrush = this._gripMark.Background = new SolidColorBrush(ink.Link);
        this._gripMark.BorderBrush = new SolidColorBrush(ink.Text);
        this._imageOutline.Width = r.Width + 2;
        this._imageOutline.Height = r.Height + 2;
        Canvas.SetLeft(this._imageOutline, r.X - 1);
        Canvas.SetTop(this._imageOutline, r.Y - 1);
        Canvas.SetLeft(this._imageGrip, r.Right - 11);
        Canvas.SetTop(this._imageGrip, r.Bottom - 11);
        tag.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var target = tag.DesiredSize;
        var left = r.Right - target.Width;
        var top = r.Top - target.Height / 2;
        if (r.Width < target.Width || r.Height < (target.Height + this._imageGrip.Height) / 2)
        {
            top = r.Top - target.Height - 2;
            if (top < 0)
            {
                left = r.Right + this._imageGrip.Width / 2 + 2;
                top = r.Top;
                if (left + target.Width > this._width)
                {
                    left = Math.Min(r.Left, r.Right - this._imageGrip.Width / 2) - target.Width - 2;
                }

                if (left < 0)
                {
                    left = r.Right - target.Width;
                    top = r.Bottom + this._imageGrip.Height / 2 + 2;
                }
            }
        }

        Canvas.SetLeft(tag, Math.Clamp(left, 0, Math.Max(0, this._width - target.Width)));
        Canvas.SetTop(tag, Math.Max(0, top));
    }

    internal bool StartImageResize()
    {
        if (this.IsReadOnly || this.SelectedImageBounds() is not { Width: > 0, Height: > 0 } rect)
        {
            return false;
        }

        var target = MarkdownElementEdit.ForCanvas(MarkdownElementKind.Image, this.Session);
        if (!this.CanResize(target))
        {
            return false;
        }

        this._resize = new(this.Session.Document, this.Session.Selection, target, rect);
        this._previewSize = null;
        return true;
    }

    internal void PreviewImageResize(double dx, double dy)
    {
        if (this._resize is not { } drag)
        {
            return;
        }

        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) < 3)
        {
            this._previewSize = null;
        }
        else
        {
            var r = drag.Original;
            var factor = Math.Abs(dx) >= Math.Abs(dy) ? 1 + dx / r.Width : 1 + dy / r.Height;
            if (this._layout is not { } layout
                || this._arranged != drag.Document
                || this.Session.Document != drag.Document
                || this.Session.Selection != drag.Selection
                || layout.Boxes.FirstOrDefault(b => b.Part == drag.Document.PartAt(drag.Selection.Start)) is not { } box)
            {
                this.EndImageResize(false);
                return;
            }

            var available = box.Layout.RequestedSize.Width;
            var scale = Math.Clamp(factor, 0, Math.Min(available / r.Width, 32768 / r.Height));
            this._previewSize = new(Math.Max(1, Math.Round(r.Width * scale)), Math.Max(1, Math.Round(r.Height * scale)));
        }

        this.PositionImageAdorner();
    }

    internal void EndImageResize(bool commit)
    {
        var drag = this._resize;
        var preview = this._previewSize;
        this._resize = null;
        this._previewSize = null;
        this._resizePointer = null;
        this._imageGrip.ReleasePointerCaptures();
        if (commit
            && !this.IsReadOnly
            && drag is not null
            && drag.Document == this.Session.Document
            && drag.Selection == this.Session.Selection
            && preview is { } size
            && (size.Width != Math.Round(drag.Original.Width) || size.Height != Math.Round(drag.Original.Height)))
        {
            var target = drag.Target;
            var width = size.Width.ToString(CultureInfo.InvariantCulture);
            var height = target.Picture is { Height.Length: > 0, Width.Length: > 0 }
                ? size.Height.ToString(CultureInfo.InvariantCulture)
                : "";
            this.Session.ApplyElement(target, target.ImageMarkup(target.Label, target.Address, target.Title, width, height));
        }

        this.PositionImageAdorner();
    }

    internal bool CanResize(MarkdownElementEdit target)
    {
        return target.IsHtmlImage
               || this.Session.CanAuthor(MarkdownFeatures.Html)
               || target.IsToolkitSized && this.Session.CanAuthor(MarkdownFeatures.ToolkitExtensions);
    }

    private void ResetImageSize()
    {
        if (this.IsReadOnly || this.SelectedImageBounds() is null)
        {
            return;
        }

        var target = MarkdownElementEdit.ForCanvas(MarkdownElementKind.Image, this.Session);
        this.Session.ApplyElement(target, target.ImageMarkup(target.Label, target.Address, target.Title, "", ""));
        this.FocusDocument();
    }

    private sealed record ImageResize(
        MarkdownCanvasDocument Document,
        CanvasSelection Selection,
        MarkdownElementEdit Target,
        Rect Original);

    private sealed partial class ImageGrip : Grid
    {
        internal ImageGrip()
        {
            this.ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.SizeNorthwestSoutheast);
        }
    }
}
