// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Selects an anchor within a notification host's own bounds.</summary>
public enum NotificationPosition
{
    /// <summary>Anchors the stack at the bottom-right corner.</summary>
    BottomRight,

    /// <summary>Centers the stack along the bottom edge.</summary>
    BottomCenter,

    /// <summary>Anchors the stack at the bottom-left corner.</summary>
    BottomLeft,

    /// <summary>Anchors the stack at the top-right corner.</summary>
    TopRight,

    /// <summary>Centers the stack along the top edge.</summary>
    TopCenter,

    /// <summary>Anchors the stack at the top-left corner.</summary>
    TopLeft
}
