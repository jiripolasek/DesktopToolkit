// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Charts;

internal sealed class ChartLabelLayout
{
    private readonly List<Rect> _labels = [];

    public void Reset()
    {
        this._labels.Clear();
    }

    public void Reserve(Rect area)
    {
        this._labels.Add(area);
    }

    public Rect? Place(
        Rect mark,
        Rect bounds,
        Size size,
        ChartLabelPosition position,
        ChartLabelPosition preferred,
        bool inside = false,
        bool adjustEdges = true)
    {
        const double gap = 3;
        var width = size.Width;
        var height = size.Height;
        if (width <= 0
            || height <= 0
            || width > bounds.Width
            || height > bounds.Height
            || position == ChartLabelPosition.None
            || (inside && (width + 2 * gap > mark.Width || height + 2 * gap > mark.Height)))
        {
            return null;
        }

        if (position != ChartLabelPosition.Auto)
        {
            return TryPlace(position);
        }

        return TryPlace(preferred)
               ?? (inside
                   ? null
                   : TryPlace(ChartLabelPosition.Above)
                     ?? TryPlace(ChartLabelPosition.Below) ?? TryPlace(ChartLabelPosition.Right) ?? TryPlace(ChartLabelPosition.Left));

        Rect? TryPlace(ChartLabelPosition candidate)
        {
            if (candidate == ChartLabelPosition.Center
                && position == ChartLabelPosition.Auto
                && mark.Width > 0
                && (width > mark.Width || height > mark.Height))
            {
                return null;
            }

            var x = candidate switch
            {
                ChartLabelPosition.Left => inside ? mark.Left + gap : mark.Left - width - gap,
                ChartLabelPosition.Right => inside ? mark.Right - width - gap : mark.Right + gap,
                _ => mark.Left + (mark.Width - width) / 2,
            };
            var y = candidate switch
            {
                ChartLabelPosition.Above => inside ? mark.Top + gap : mark.Top - height - gap,
                ChartLabelPosition.Below => inside ? mark.Bottom - height - gap : mark.Bottom + gap,
                _ => mark.Top + (mark.Height - height) / 2,
            };
            if (adjustEdges && !inside)
            {
                if (candidate is not (ChartLabelPosition.Left or ChartLabelPosition.Right)
                    || mark.Width == 0 && position != ChartLabelPosition.Auto)
                {
                    x = Math.Clamp(x, bounds.Left, Math.Max(bounds.Left, bounds.Right - width));
                }

                if (candidate is not (ChartLabelPosition.Above or ChartLabelPosition.Below)
                    || mark.Height == 0 && position != ChartLabelPosition.Auto)
                {
                    y = Math.Clamp(y, bounds.Top, Math.Max(bounds.Top, bounds.Bottom - height));
                }
            }

            if (x < bounds.Left || x + width > bounds.Right || y < bounds.Top || y + height > bounds.Bottom)
            {
                return null;
            }

            foreach (var rect in this._labels)
            {
                if (rect.Left < x + width && rect.Right > x && rect.Top < y + height && rect.Bottom > y)
                {
                    return null;
                }
            }

            var area = new Rect(x, y, width, height);
            this._labels.Add(area);
            return area;
        }
    }
}
