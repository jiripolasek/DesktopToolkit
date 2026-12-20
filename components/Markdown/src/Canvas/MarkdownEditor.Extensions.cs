// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownEditor
{
    /// <summary>Identifies the ShowCodePreviews dependency property.</summary>
    public static readonly DependencyProperty ShowCodePreviewsProperty = DependencyProperty.Register(
        nameof(ShowCodePreviews), typeof(bool), typeof(MarkdownEditor),
        new PropertyMetadata(true, (o, _) => ((MarkdownEditor)o).InvalidatePreviews()));

    private readonly Dictionary<CanvasBlockPreview, Grid> _previews = [];

    private Func<MarkdownBlock, FrameworkElement?>? _viewerBlockRenderer;
    private bool _previewMeasureDirty;

    internal IEnumerable<FrameworkElement> PreviewElements =>
        this._previews.Values.SelectMany(frame => frame.Children.OfType<FrameworkElement>());

    /// <summary>Gets or sets whether to show extension previews for fenced code in the editor. Defaults to true.</summary>
    public bool ShowCodePreviews
    {
        get => (bool)this.GetValue(ShowCodePreviewsProperty);
        set => this.SetValue(ShowCodePreviewsProperty, value);
    }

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
        if (frame.Tag is CanvasBlockPreview { IsCodePreview: true } && frame.Children[0] is IMarkdownCodePreview code)
        {
            code.PreviewChanged -= this.CodePreviewChanged;
        }

        frame.SizeChanged -= this.PreviewSizeChanged;
        this._extent.Children.Remove(frame);
        frame.Children.Clear();
    }

    private void CodePreviewChanged(object? sender, EventArgs args)
    {
        this.InvalidatePreviews();
    }

    private void InvalidatePreviews()
    {
        this._previewMeasureDirty = true;
        this._canvas?.Invalidate();
    }

    private Dictionary<(int Start, int Length), Grid> FindCodePreviews(MarkdownCanvasDocument next)
    {
        var frames = new Dictionary<(int, int), Grid>();
        var prefix = -1;
        var suffix = 0;
        foreach (var (preview, frame) in this._previews)
        {
            var block = preview.Block;
            if (!preview.IsCodePreview || preview.Owner.Document == next || block.Document.EditGroup != next.Snapshot.EditGroup)
            {
                continue;
            }

            if (block.Document == next.Snapshot)
            {
                frames[(block.SourceStart, block.SourceLength)] = frame;
                continue;
            }

            var before = block.Document.Text;
            var after = next.Source;
            if (prefix < 0)
            {
                prefix = before.AsSpan().CommonPrefixLength(after);
                var limit = Math.Min(before.Length, after.Length) - prefix;
                while (suffix < limit && before[^(suffix + 1)] == after[^(suffix + 1)])
                {
                    suffix++;
                }
            }

            // Follow an unchanged fence across a shift, or an intact opener across a body edit.
            var start = block.SourceStart;
            var end = start + block.SourceLength;
            var delta = after.Length - before.Length;
            if (end <= prefix)
            {
                frames[(start, block.SourceLength)] = frame;
            }
            else if (start >= before.Length - suffix)
            {
                frames[(start + delta, block.SourceLength)] = frame;
            }

            // Appending at the end can extend an unclosed fence or leave a closed one unchanged.
            if (end >= before.Length - suffix && start + block.OpeningLine().Length < prefix)
            {
                frames[(start, block.SourceLength + delta)] = frame;
            }
        }

        return frames;
    }

    private Grid? UpdateCodePreview(MarkdownBlock block, Dictionary<(int Start, int Length), Grid> previous)
    {
        if (!previous.Remove((block.SourceStart, block.SourceLength), out var frame)
            || frame.Tag is not CanvasBlockPreview old
            || old.Block.Extension != block.Extension
            || frame.Children[0] is not IMarkdownCodePreview code)
        {
            return null;
        }

        try
        {
            code.Update(new(block, !this.IsViewerSurface));
            return frame;
        }
        catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
        {
            this.Recovery.Report(
                MarkdownFailureStage.Host, "UpdatePreview", MarkdownRecovery.Skipped, error, block.SourceStart, block.SourceLength);
            return null;
        }
    }

    private void PreviewSizeChanged(object sender, SizeChangedEventArgs args)
    {
        if (sender is not Grid { Tag: CanvasBlockPreview preview } || Math.Abs(preview.Height - args.NewSize.Height) < .5)
        {
            return;
        }

        preview.Height = (float)args.NewSize.Height;
        this.InvalidatePreviews();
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
        Dictionary<(int Start, int Length), Grid>? previous = null;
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
                var wasCodePreview = preview.IsCodePreview;
                changed |= preview.IsHostReplacement != replacement;
                preview.IsHostReplacement = replacement;
                if (!replacement && preview.Block is { IsFencedCode: true, Extension: not null } block && this._previews.Count > 0)
                {
                    frame = this.UpdateCodePreview(block, previous ??= this.FindCodePreviews(doc));
                }

                if (frame is null)
                {
                    element ??= preview.Block.CreatePreview(editor: !this.IsViewerSurface, this.Recovery);
                }

                if (this._layout != layout || this.Session.Document != doc)
                {
                    return false;
                }

                if (frame is null)
                {
                    preview.IsCodePreview = false;
                    frame = new Grid { Tag = preview };
                    if (element is not null)
                    {
                        frame.Children.Add(element);
                        if (!replacement && preview.Block.IsFencedCode && element is IMarkdownCodePreview code)
                        {
                            preview.IsCodePreview = true;
                            code.PreviewChanged += this.CodePreviewChanged;
                        }
                    }

                    frame.SizeChanged += this.PreviewSizeChanged;
                    this._extent.Children.Add(frame);
                }
                else
                {
                    this._previews.Remove((CanvasBlockPreview)frame.Tag);
                    frame.Tag = preview;
                    preview.IsCodePreview = true;
                }

                this._previews.Add(preview, frame);
                changed |= wasCodePreview != preview.IsCodePreview;
            }

            var fallback = frame.Children.Count == 0
                           || preview.IsCodePreview && frame.Children[0] is IMarkdownCodePreview { HasPreview: false };
            changed |= preview.Fallback != fallback;
            preview.Fallback = fallback;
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
