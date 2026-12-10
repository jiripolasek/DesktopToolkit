// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownEditor
{
    /// <summary>Occurs when the visible part of the document scrolls.</summary>
    public event EventHandler? ViewportChanged;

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
            this._scroll.ChangeView(null, this._scroll.ScrollableHeight, null, true);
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

        var offset = target.Bounds.Top + Math.Clamp(anchor.Progress, 0, 1) * target.Bounds.Height;
        this._scroll.ChangeView(null, Math.Clamp(offset, 0, this._scroll.ScrollableHeight), null, true);
        return true;
    }

    private void NotifyViewportChanged()
    {
        this.ViewportChanged?.Invoke(this, EventArgs.Empty);
    }
}
