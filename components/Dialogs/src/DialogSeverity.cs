// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Specifies the meaning conveyed by a dialog heading.</summary>
public enum DialogSeverity
{
    /// <summary>A standard dialog.</summary>
    None,

    /// <summary>An informational dialog.</summary>
    Informational,

    /// <summary>A successful operation.</summary>
    Success,

    /// <summary>A caution or warning dialog.</summary>
    Warning,

    /// <summary>An error dialog.</summary>
    Error,

    /// <summary>An app-defined meaning and icon.</summary>
    Custom,
}
