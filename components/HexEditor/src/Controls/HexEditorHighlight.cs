// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>A host-defined range of bytes with an optional background override.</summary>
public sealed class HexEditorHighlight
{
    /// <summary>Creates a highlight at a zero-based byte offset.</summary>
    /// <param name="offset">The offset of the first highlighted byte.</param>
    /// <param name="length">The number of bytes to highlight.</param>
    /// <param name="background">The background brush, or null to use the editor's default.</param>
    public HexEditorHighlight(long offset, long length, Brush? background = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(length);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(length, long.MaxValue - offset);
        this.Offset = offset;
        this.Length = length;
        this.Background = background;
    }

    /// <summary>Gets the zero-based start of the highlighted range.</summary>
    public long Offset { get; }

    /// <summary>Gets the length of the range in bytes.</summary>
    public long Length { get; }

    /// <summary>Gets the range background, or null to use the editor's default.</summary>
    public Brush? Background { get; }
}
