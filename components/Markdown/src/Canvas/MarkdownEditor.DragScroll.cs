// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls;

// Dragging near or past the top or bottom edge scrolls the document, faster the further out the pointer is.
public sealed partial class MarkdownEditor
{
    private const double EdgeScrollZone = 36;
    private Point? _edgePointer;
    private bool _edgeArmed;

    // Starts or stops edge scrolling for a drag at this viewport point; null ends it.
    private void TrackEdgeScroll(Point? viewport)
    {
        this._edgePointer = viewport;
        if (viewport is { } point && this.EdgeScrollStep(point.Y) != 0)
        {
            this._dragScroll.Start();
        }
        else
        {
            this._dragScroll.Stop();
        }
    }

    private double EdgeScrollStep(double y)
    {
        var height = this._scroll.ViewportHeight;
        var zone = Math.Min(EdgeScrollZone, height / 4);
        var over = y < zone ? y - zone : y > height - zone ? y - (height - zone) : 0;
        return over == 0 ? 0 : Math.Sign(over) * Math.Min(60, 2 + Math.Abs(over) * .45);
    }

    private void ScrollTowardEdge()
    {
        if (this._edgePointer is not { } point || this.EdgeScrollStep(point.Y) is var step && step == 0)
        {
            this._dragScroll.Stop();
            return;
        }

        var offset = Math.Clamp(this.ScrollOffset + step, 0, this._scroll.ScrollableHeight);
        if (Math.Abs(offset - this.ScrollOffset) >= .5)
        {
            this._scroll.ChangeView(null, offset, null, true);
        }
    }

    // Past an edge, the drop or selection end stays on the visible content next to it.
    private Point ClampToViewport(Point extent)
    {
        return new(extent.X, Math.Clamp(extent.Y, this.ScrollOffset + 1, this.ScrollOffset + Math.Max(1, this._scroll.ViewportHeight - 1)));
    }
}
