// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownEditor
{
    private readonly Dictionary<CanvasBlockPreview, Grid> _previews = [];

    private Func<MarkdownBlock, FrameworkElement?>? _viewerBlockRenderer;
    private bool _previewMeasureDirty;

    internal IEnumerable<FrameworkElement> PreviewElements =>
        this._previews.Values.SelectMany(frame => frame.Children.OfType<FrameworkElement>());

    /// <summary>Inserts the registered template as one undoable edit. Returns false when unavailable in this context.</summary>
    /// <param name="extensionId">Identifier of a registered extension with an insertion template.</param>
    /// <returns>True if a matching block was inserted at the selection.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="extensionId"/> is null.</exception>
    /// <exception cref="ArgumentException">The identifier is empty or only whitespace.</exception>
    public bool TryInsertBlock(string extensionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(extensionId);
        if (this.IsReadOnly)
        {
            return false;
        }

        this.FlushInput();
        if (!this.Session.TryInsertBlock(extensionId))
        {
            return false;
        }

        this.FocusDocument();
        return true;
    }

    internal void SetViewerBlockRenderer(Func<MarkdownBlock, FrameworkElement?>? renderer)
    {
        this._viewerBlockRenderer = renderer;
        this.ResetLayout();
    }

    private void ClearPreviews()
    {
        foreach (var frame in this._previews.Values)
        {
            this.RemovePreview(frame);
        }

        this._previews.Clear();
    }

    private void RemovePreview(Grid frame)
    {
        frame.SizeChanged -= this.PreviewSizeChanged;
        this._extent.Children.Remove(frame);
        frame.Children.Clear();
    }

    private void PreviewSizeChanged(object sender, SizeChangedEventArgs args)
    {
        if (sender is not Grid { Tag: CanvasBlockPreview preview } || Math.Abs(preview.Height - args.NewSize.Height) < .5)
        {
            return;
        }

        preview.Height = (float)args.NewSize.Height;
        this._previewMeasureDirty = true;
        this._canvas?.Invalidate();
    }

    private bool PositionPreviews(MarkdownCanvasLayout layout, MarkdownCanvasDocument doc)
    {
        if (layout.BlockPreviews.Count == 0)
        {
            if (this._previews.Count != 0)
            {
                this.ClearPreviews();
            }

            return false;
        }

        var active = new HashSet<CanvasBlockPreview>();
        var changed = false;
        foreach (var (preview, bounds) in layout.BlockPreviews)
        {
            active.Add(preview);
            if (!this._previews.TryGetValue(preview, out var frame))
            {
                var element = this._viewerBlockRenderer?.Invoke(preview.Block);
                if (this._layout != layout || this.Session.Document != doc)
                {
                    return false;
                }

                var replacement = element is not null;
                changed |= preview.IsHostReplacement != replacement;
                preview.IsHostReplacement = replacement;
                element ??= preview.Block.CreatePreview(editor: !this.IsViewerSurface, this.Recovery);
                if (this._layout != layout || this.Session.Document != doc)
                {
                    return false;
                }

                var fallback = element is null;
                changed |= preview.Fallback != fallback;
                preview.Fallback = fallback;
                frame = new Grid { Tag = preview };
                if (element is not null)
                {
                    frame.Children.Add(element);
                }

                frame.SizeChanged += this.PreviewSizeChanged;
                this._previews.Add(preview, frame);
                this._extent.Children.Add(frame);
            }

            Canvas.SetLeft(frame, bounds.X);
            Canvas.SetTop(frame, bounds.Y);
            frame.Width = bounds.Width;
            frame.Measure(new Size(bounds.Width, double.PositiveInfinity));
            if (this._layout != layout || this.Session.Document != doc)
            {
                return false;
            }

            if (Math.Abs(preview.Height - frame.DesiredSize.Height) < .5)
            {
                continue;
            }

            preview.Height = (float)frame.DesiredSize.Height;
            changed = true;
        }

        foreach (var key in this._previews.Keys.Where(key => !active.Contains(key)).ToArray())
        {
            this.RemovePreview(this._previews[key]);
            this._previews.Remove(key);
        }

        return changed;
    }
}
