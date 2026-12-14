// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Specifies how a <see cref="HexEditor"/> chooses its row width.</summary>
public enum HexEditorBytesPerRowMode
{
    /// <summary>Use <see cref="HexEditor.BytesPerRow"/> regardless of the viewport width.</summary>
    Fixed,

    /// <summary>Fit as many whole bytes as possible, from 1 through 256.</summary>
    Auto,

    /// <summary>Fit the largest power of two from 1 through 256.</summary>
    PowerOfTwo,

    /// <summary>Fit the largest multiple of eight from 8 through 256, scrolling if eight bytes do not fit.</summary>
    MultipleOfEight
}
