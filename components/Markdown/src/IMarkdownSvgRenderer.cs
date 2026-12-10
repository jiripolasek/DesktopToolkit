// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Renders a static SVG from a stream into pixels.</summary>
public interface IMarkdownSvgRenderer
{
    /// <summary>Reads SVG data from the current stream position and returns its viewport and rendered pixels.</summary>
    /// <remarks>The caller owns the readable stream. Implementations must leave it open, support concurrent calls, and honor cancellation.</remarks>
    Task<MarkdownSvgRaster> RenderAsync(Stream source, MarkdownSvgRenderOptions options, CancellationToken cancellationToken = default);
}
