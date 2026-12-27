// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownEditor
{
    /// <summary>Occurs when the visible part of the document scrolls.</summary>
    public event EventHandler? ViewportChanged;

    private Action<BringIntoViewOptions, bool>? _viewerScrollHost;
    private bool _viewerVisibleInParent;
    private double _viewerParentHeight;

    /// <summary>Gets the block at the top of the viewport and how far it is scrolled past.</summary>
    public MarkdownScrollAnchor ScrollAnchor
    {
        get
        {
            var top = this.ScrollOffset;
            if (this._scroll.ScrollableHeight > 0 && top >= this._scroll.ScrollableHeight - 1)
            {
                return new(this.Document.Text.Length, 1, true);
            }

            if (this._layout is not { } layout)
            {
                return default;
            }

            // Scan a full viewport so a gap between blocks still finds the next block.
            MarkdownCanvasLayout.Box? next = null;
            foreach (var box in layout.VisibleBoxes(top, top + Math.Max(1, this._scroll.ViewportHeight)))
            {
                var bounds = box.Bounds;
                if (bounds.Bottom <= top)
                {
                    continue;
                }

                if (bounds.Top > top)
                {
                    if (next is null || bounds.Top < next.Bounds.Top)
                    {
                        next = box;
                    }

                    continue;
                }

                var progress = bounds.Height > 0 ? Math.Clamp((top - bounds.Top) / bounds.Height, 0, 1) : 0;
                return new(box.Part.From, progress);
            }

            return next is null ? default : new(next.Part.From, 0);
        }
    }

    /// <summary>Restores a block-relative position in the viewport.</summary>
    /// <param name="anchor">The source offset and fractional scroll position captured by a host or editor.</param>
    /// <returns>True if the editor could apply the requested scroll position.</returns>
    public bool ScrollToAnchor(MarkdownScrollAnchor anchor)
    {
        if (anchor.IsAtEnd)
        {
            if (this._viewerScrollHost is null)
            {
                this.ChangeScrollOffset(this._scroll.ScrollableHeight);
            }
            else
            {
                this.BringDocumentRectIntoView(new(0, Math.Max(0, this._extent.Height - 1), 1, 1), 1, verticalOnly: true);
            }

            return true;
        }

        if (this._layout is not { } layout)
        {
            return false;
        }

        MarkdownCanvasLayout.Box? target = null;
        foreach (var box in layout.Boxes)
        {
            if (box.Part.From <= anchor.SourceOffset && (target is null || box.Part.From >= target.Part.From))
            {
                target = box;
            }
        }

        if (target is null)
        {
            return false;
        }

        var progress = Math.Clamp(anchor.Progress, 0, 1);
        var offset = target.Bounds.Top + progress * target.Bounds.Height;
        if (this._viewerScrollHost is null)
        {
            this.ChangeScrollOffset(Math.Clamp(offset, 0, this._scroll.ScrollableHeight));
        }
        else
        {
            var destination = new ScrollDestination(offset, offset - target.Bounds.Top, Part: target.Part);
            if (!this.RealizeScrollTarget(layout, destination, 1))
            {
                return false;
            }

            var bounds = layout.Bounds(target.Part);
            this.ChangeScrollOffset(bounds.Top + progress * bounds.Height);
        }

        return true;
    }

    private bool RealizeScrollTarget(MarkdownCanvasLayout layout, ScrollDestination destination, double height)
    {
        var document = this.Session.Document;
        if (this._arranged != document)
        {
            return false;
        }

        if (!layout.Covers(destination.Top, height))
        {
            this.ArrangeDocument(destination, changeScrollOffset: false);
        }

        return this._layout == layout && this._arranged == document && this.Session.Document == document;
    }

    internal void SetViewerScrollHost(Action<BringIntoViewOptions, bool>? scrollHost)
    {
        this._viewerScrollHost = scrollHost;
        this._scroll.VerticalScrollBarVisibility = scrollHost is null ? ScrollBarVisibility.Auto : ScrollBarVisibility.Hidden;
        if (scrollHost is null)
        {
            this._extent.BringIntoViewRequested -= this.ForwardViewerBringIntoView;
            this._scroll.ClearValue(ScrollViewer.VerticalScrollModeProperty);
            this._viewerVisibleInParent = false;
            this._viewerParentHeight = 0;
        }
        else
        {
            this._extent.BringIntoViewRequested += this.ForwardViewerBringIntoView;
            this._scroll.VerticalScrollMode = ScrollMode.Disabled;
        }
    }

    internal void SyncViewerScrollOffset(double offset, bool visible, double parentHeight)
    {
        var viewportChanged = this._viewerVisibleInParent != visible || this._viewerParentHeight != parentHeight;
        this._viewerParentHeight = parentHeight;
        this._viewerVisibleInParent = visible;
        if (Math.Abs(offset - this.ScrollOffset) >= .5)
        {
            this._scroll.ChangeView(null, offset, null, true);
        }

        if (this._viewerScrollHost is not null && !this._viewerVisibleInParent)
        {
            this.ClearLinkIconImages();
            this.CancelViewerImages();
        }
        else if (viewportChanged)
        {
            this._canvas?.Invalidate();
        }
    }

    private void ChangeScrollOffset(double offset)
    {
        if (this._viewerScrollHost is not null)
        {
            this.BringDocumentRectIntoView(new(0, Math.Max(0, offset), 1, 1), 0, verticalOnly: true);
        }
        else
        {
            this._scroll.ChangeView(null, offset, null, true);
        }
    }

    private void BringDocumentRectIntoView(Rect target, double alignment, bool verticalOnly)
    {
        if (verticalOnly)
        {
            target.X = 0;
            target.Width = Math.Max(1, this._extent.ActualWidth);
        }

        this._viewerScrollHost?.Invoke(new() { TargetRect = target, VerticalAlignmentRatio = alignment, AnimationDesired = false }, true);
    }

    private void ForwardViewerBringIntoView(UIElement sender, BringIntoViewRequestedEventArgs args)
    {
        if (!args.Handled && this._viewerScrollHost is { } scrollHost)
        {
            args.Handled = true;
            scrollHost(
                new()
                {
                    TargetRect = args.TargetElement.TransformToVisual(this._extent).TransformBounds(args.TargetRect),
                    AnimationDesired = args.AnimationDesired,
                    HorizontalAlignmentRatio = args.HorizontalAlignmentRatio,
                    VerticalAlignmentRatio = args.VerticalAlignmentRatio,
                    HorizontalOffset = args.HorizontalOffset,
                    VerticalOffset = args.VerticalOffset,
                }, false);
        }
    }

    private void NotifyViewportChanged()
    {
        this.ViewportChanged?.Invoke(this, EventArgs.Empty);
    }
}
