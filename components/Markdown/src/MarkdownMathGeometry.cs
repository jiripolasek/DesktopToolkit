// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.Graphics.Canvas.Geometry;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>A typeset equation with its natural dimensions and baseline.</summary>
public sealed partial class MarkdownMathGeometry : IDisposable
{
    /// <summary>Gets the owned Win2D outline relative to its top left.</summary>
    public CanvasGeometry Outline { get; }

    /// <summary>Gets the natural dimensions in DIPs.</summary>
    public Size IntrinsicSize { get; }

    /// <summary>Gets the distance in DIPs from the top to the text baseline.</summary>
    public float Baseline { get; }

    /// <summary>Creates a result and takes ownership of the supplied outline.</summary>
    public MarkdownMathGeometry(CanvasGeometry outline, Size intrinsicSize, float baseline)
    {
        ArgumentNullException.ThrowIfNull(outline);
        if (!(intrinsicSize.Width is > 0 and <= float.MaxValue && intrinsicSize.Height is > 0 and <= float.MaxValue))
        {
            throw new ArgumentOutOfRangeException(nameof(intrinsicSize));
        }

        if (!(baseline >= 0 && baseline <= intrinsicSize.Height))
        {
            throw new ArgumentOutOfRangeException(nameof(baseline));
        }

        this.Outline = outline;
        this.IntrinsicSize = intrinsicSize;
        this.Baseline = baseline;
    }

    /// <summary>Releases the Win2D outline.</summary>
    public void Dispose()
    {
        this.Outline.Dispose();
    }
}
