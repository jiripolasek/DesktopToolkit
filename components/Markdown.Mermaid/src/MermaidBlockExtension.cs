// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Diagnostics;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Foundation;
using Windows.UI.ViewManagement;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Provides offline Mermaid diagram previews for the Markdown editor and viewer.</summary>
public static partial class MermaidBlockExtension
{
    /// <summary>Creates a registration for Mermaid fences. Share it across controls to reuse rendered diagrams.</summary>
    /// <returns>A block extension with the identifier "mermaid" and a sample flowchart insertion template.</returns>
    public static MarkdownBlockExtension Create()
    {
        var renderer = new MermaidRenderer();
        return new(
            "mermaid", MarkdownBlockSyntax.CodeFence("mermaid"),
            context => new AccessibilitySettings().HighContrast ? null : new Preview(renderer, context))
        {
            InsertionTemplate = "```mermaid\nflowchart LR\n    Start --> Finish\n```",
        };
    }

    private sealed partial class Preview : StackPanel, IMarkdownCodePreview
    {
        private static readonly TimeSpan InvalidEditDelay = TimeSpan.FromSeconds(4);
        private readonly MermaidRenderer _renderer;
        private readonly bool _editor;
        private readonly Image _image = new() { Stretch = Stretch.Uniform, IsHitTestVisible = false };

        private readonly Button _expand = new()
        {
            Visibility = Visibility.Collapsed,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Width = 32,
            Height = 32,
            Padding = new(0),
            Content = new FontIcon { Glyph = "\uE740", FontSize = 16 },
        };

        private readonly TextBlock _error = new()
        {
            FontSize = 13, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center,
        };

        private readonly Grid _warning = new()
        {
            Visibility = Visibility.Collapsed,
            ColumnSpacing = 8,
            Padding = new(10, 6, 10, 6),
            CornerRadius = new(4),
            IsHitTestVisible = false,
        };

        private CancellationTokenSource? _pending;
        private XamlRoot? _root;
        private ScrollViewer? _viewport;
        private Size _intrinsic;
        private string? _diagramTitle;
        private MermaidRenderError? _renderError;
        private string _source;
        private double _scale;

        [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
        internal Preview(MermaidRenderer renderer, MarkdownBlockContext context)
        {
            this._renderer = renderer;
            this._source = context.Content;
            this._editor = context.IsEditor;
            AutomationProperties.SetAutomationId(this._image, "MarkdownMermaidDiagram");
            AutomationProperties.SetAutomationId(this._expand, "MarkdownMermaidExpand");
            this.RefreshStrings();
            WinUIResourceStrings.ObserveChanges(this, this.RefreshStrings);
            if (Application.Current.Resources.TryGetValue("SubtleButtonStyle", out var subtle) && subtle is Style style)
            {
                this._expand.Style = style;
            }

            this._expand.Click += (_, _) => MermaidExpandedView.Show(this._expand, this._image, this._intrinsic, this._diagramTitle);
            AutomationProperties.SetAutomationId(this._error, "MarkdownMermaidError");
            AutomationProperties.SetLiveSetting(this._error, AutomationLiveSetting.Polite);
            this._warning.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
            this._warning.ColumnDefinitions.Add(new());
            this._warning.Children.Add(new FontIcon { Glyph = "\uE7BA", FontSize = 16 });
            Grid.SetColumn(this._error, 1);
            this._warning.Children.Add(this._error);
            this.Children.Add(new Grid { Children = { this._image, this._expand } });
            this.Children.Add(this._warning);
            this.SizeChanged += this.SizePreview;
            ElementLifetime.Observe(this, this.Attach, this.Detach, this.RefreshViewport);
        }

        public bool HasPreview => this._image.Source is not null;

        public event EventHandler? PreviewChanged;

        public void Update(MarkdownBlockContext context)
        {
            if (context.Content != this._source)
            {
                this._source = context.Content;
                if (this._root is { } root)
                {
                    this.Render(root.RasterizationScale);
                }
            }
        }

        protected override AutomationPeer OnCreateAutomationPeer()
        {
            return new FrameworkElementAutomationPeer(this);
        }

        private void Attach()
        {
            this._root = this.XamlRoot;
            this._root.Changed += this.RootChanged;
            this.Render(this._root.RasterizationScale);
        }

        [WinRT.DynamicWindowsRuntimeCast(typeof(ScrollViewer))]
        private void RefreshViewport()
        {
            this.DetachViewport();
            if (this._editor)
            {
                for (var parent = VisualTreeHelper.GetParent(this); parent is not null; parent = VisualTreeHelper.GetParent(parent))
                {
                    if (parent is ScrollViewer viewport)
                    {
                        this._viewport = viewport;
                        viewport.SizeChanged += this.SizePreview;
                        break;
                    }
                }
            }

            this.FitDiagram();
        }

        private void DetachViewport()
        {
            if (this._viewport is { } viewport)
            {
                viewport.SizeChanged -= this.SizePreview;
                this._viewport = null;
            }
        }

        private void Detach()
        {
            this.DetachViewport();
            if (this._root is { } root)
            {
                root.Changed -= this.RootChanged;
                this._root = null;
            }

            this._pending?.Cancel();
        }

        private void SizePreview(object sender, SizeChangedEventArgs args)
        {
            this.FitDiagram();
        }

        private void FitDiagram()
        {
            if (this._intrinsic.Width <= 0 || this.ActualWidth <= 0)
            {
                return;
            }

            var height = this._viewport is { ActualHeight: > 0 } viewport ? viewport.ActualHeight * 0.4 : double.PositiveInfinity;
            var scale = Math.Min(1, Math.Min(this.ActualWidth / this._intrinsic.Width, height / this._intrinsic.Height));
            this._expand.Visibility = scale < 1 ? Visibility.Visible : Visibility.Collapsed;

            // Keep the button clear of wide diagrams and center narrow ones in the full column.
            var margin = scale < 1 && this.ActualWidth - this._intrinsic.Width * scale < 2 * this._expand.Width ? this._expand.Width : 0;
            scale = Math.Min(scale, Math.Max(1, this.ActualWidth - margin) / this._intrinsic.Width);
            this._image.Margin = new(0, 0, margin, 0);
            this._image.Width = this._intrinsic.Width * scale;
            this._image.Height = this._intrinsic.Height * scale;
        }

        private void RootChanged(XamlRoot sender, XamlRootChangedEventArgs args)
        {
            if (sender.RasterizationScale != this._scale)
            {
                this.Render(sender.RasterizationScale);
            }
        }

        private async void Render(double scale)
        {
            this._pending?.Cancel();
            using var request = new CancellationTokenSource();
            this._pending = request;
            this._scale = scale;
            var started = Stopwatch.GetTimestamp();
            try
            {
                var error = await this.TryRenderAsync(scale, request.Token);
                if (error is null)
                {
                    return;
                }

                // Give an incomplete edit time to resolve. Rendering already used part of the grace period.
                if (this.HasPreview && this._warning.Visibility != Visibility.Visible)
                {
                    var remaining = InvalidEditDelay - Stopwatch.GetElapsedTime(started);
                    if (remaining > TimeSpan.Zero)
                    {
                        await Task.Delay(remaining, request.Token);
                    }
                }

                request.Token.ThrowIfCancellationRequested();
                this.ShowError(error.Value);
            }
            catch (OperationCanceledException) when (request.IsCancellationRequested)
            {
            }
            finally
            {
                if (this._pending == request)
                {
                    this._pending = null;
                }
            }
        }

        private async Task<MermaidRenderError?> TryRenderAsync(double scale, CancellationToken token)
        {
            var failure = new MermaidRenderError("MermaidErrorRender");
            try
            {
                var result = await this._renderer.RenderAsync(this._source, this.ActualTheme == ElementTheme.Dark, scale, token);
                token.ThrowIfCancellationRequested();
                if (result.Diagram is not { } diagram)
                {
                    return result.Error ?? failure;
                }

                var raster = diagram.Raster;
                var bitmap = new WriteableBitmap(raster.PixelSize.Width, raster.PixelSize.Height);
                raster.Pixels.CopyTo(bitmap.PixelBuffer);
                bitmap.Invalidate();
                var first = !this.HasPreview;
                this._intrinsic = raster.IntrinsicSize;
                this.FitDiagram();
                this._diagramTitle = diagram.Title;
                this._renderError = null;
                this.RefreshStrings();
                AutomationProperties.SetHelpText(this._image, diagram.Description ?? this._source);
                this._image.Source = bitmap;
                this._image.Opacity = 1;
                this._warning.Visibility = Visibility.Collapsed;
                if (first)
                {
                    this.PreviewChanged?.Invoke(this, EventArgs.Empty);
                }

                return null;
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                token.ThrowIfCancellationRequested();
                return failure;
            }
        }

        private void RefreshStrings()
        {
            var expand = WinUIResourceStrings.Get("MermaidExpand");
            WinUIResourceStrings.SetDefaultAutomationName(this._expand, expand);
            ToolTipService.SetToolTip(this._expand, expand);
            AutomationProperties.SetName(this._image, this._diagramTitle ?? WinUIResourceStrings.Get("MermaidDiagram"));
            if (this._renderError is { } error)
            {
                var message = error.GetMessage();
                this._error.Text = this.HasPreview ? WinUIResourceStrings.FormatDefault("MermaidShowingLastValid", message) : message;
            }
            else
            {
                this._error.Text = string.Empty;
            }
        }

        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        private void ShowError(MermaidRenderError error)
        {
            this._image.Opacity = 0.5;
            this._renderError = error;
            this.RefreshStrings();
            if (Application.Current.Resources.TryGetValue("SystemFillColorCautionBackgroundBrush", out var background))
            {
                this._warning.Background = background as Brush;
            }

            this._warning.Visibility = Visibility.Visible;
        }
    }
}
