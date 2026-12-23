// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.Graphics.Canvas;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownMathRenderer
{
    private sealed partial class Preview : Grid, IMarkdownCodePreview
    {
        private readonly MarkdownMathRenderer _renderer;
        private readonly Image _image = new() { Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center };
        private string _source;
        private XamlRoot? _root;
        private double _scale;
        private float _fontSize = 20;
        private Color? _foreground;

        internal Preview(MarkdownMathRenderer renderer, MarkdownBlockContext context)
        {
            this._renderer = renderer;
            this._source = context.Content;
            this.Children.Add(this._image);
            AutomationProperties.SetAutomationId(this._image, "MarkdownEquation");
            ElementLifetime.Observe(this, this.Attach, this.Detach, this.RefreshAppearance);
            this.Render();
        }

        public bool HasPreview => this._image.Source is not null;

        public event EventHandler? PreviewChanged;

        public void Update(MarkdownBlockContext context)
        {
            if (context.Content != this._source)
            {
                this._source = context.Content;
                this.Render();
            }
        }

        private void Attach()
        {
            this._root = this.XamlRoot;
            this._root.Changed += this.RootChanged;
        }

        [WinRT.DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
        private void RefreshAppearance()
        {
            // The editor recreates previews when its font, foreground or theme changes.
            for (DependencyObject? parent = this; parent is not null; parent = VisualTreeHelper.GetParent(parent))
            {
                if (parent is MarkdownEditor editor)
                {
                    this._fontSize = Math.Clamp((float)editor.FontSize * 1.2f, 1, 512);
                    this._foreground = (editor.Foreground as SolidColorBrush)?.Color;
                    break;
                }
            }

            this.Render(refresh: true);
        }

        private void Detach()
        {
            if (this._root is { } root)
            {
                root.Changed -= this.RootChanged;
                this._root = null;
            }
        }

        private void RootChanged(XamlRoot sender, XamlRootChangedEventArgs args)
        {
            this.RefreshScale(sender);
        }

        private void RefreshScale(XamlRoot sender)
        {
            if (this._scale != sender.RasterizationScale)
            {
                this.Render(refresh: true);
            }
        }

        private void Render(bool refresh = false)
        {
            this._scale = this._root?.RasterizationScale ?? 1;
            if (!this.TryDraw(this._fontSize) && !(refresh && this._fontSize != 20 && this.TryDraw(20)))
            {
                if (refresh)
                {
                    return;
                }

                this._image.Source = null;
                AutomationProperties.SetName(this._image, string.Empty);
                this.Margin = default;
            }

            this.PreviewChanged?.Invoke(this, EventArgs.Empty);
        }

        private bool TryDraw(float fontSize)
        {
            try
            {
                var device = CanvasDevice.GetSharedDevice();
                using var outline = this._renderer.CreateGeometry(
                    device, this._source, new() { FontSize = fontSize, IsDisplayStyle = true });
                if (outline is null)
                {
                    return false;
                }

                var size = outline.IntrinsicSize;
                var scale = Math.Min(this._scale, 4096 / Math.Max(size.Width, size.Height));
                var dpi = (float)(96 * Math.Min(scale, Math.Sqrt(4_000_000 / (size.Width * size.Height))));
                using var target = new CanvasRenderTarget(device, (float)size.Width, (float)size.Height, dpi);
                using (var drawing = target.CreateDrawingSession())
                {
                    drawing.Clear(Colors.Transparent);
                    var color = new AccessibilitySettings().HighContrast
                        ? new UISettings().GetColorValue(UIColorType.Foreground)
                        : this._foreground ?? (this.ActualTheme == ElementTheme.Dark ? Colors.White : Colors.Black);
                    drawing.FillGeometry(outline.Outline, color);
                }

                var image = new WriteableBitmap((int)target.SizeInPixels.Width, (int)target.SizeInPixels.Height);
                target.GetPixelBytes().CopyTo(image.PixelBuffer);
                image.Invalidate();
                this.Margin = new(0, 8, 0, 8);
                this._image.MaxWidth = size.Width;
                this._image.MaxHeight = size.Height;
                this._image.Source = image;
                AutomationProperties.SetName(this._image, this._source);
                return true;
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                return false;
            }
        }
    }
}
